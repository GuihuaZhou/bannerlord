// Exercise the real campaign models on deterministic weekly observations, without native object writes.
using System;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Coordinators;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Models;
using ModifiedPolitics.PoliticalBloc.Persistence;
using ModifiedPolitics.PoliticalBloc.Services;

internal static partial class Program
{
    static void PhaseThree()
    {
        void Near(double actual, double expected) => Check(Math.Abs(actual - expected) < 1e-8,
            $"expected {expected}, got {actual}");
        var realm = World("A", "B", "C");
        var a = realm.Clans["A"];
        var b = realm.Clans["B"];
        var r = realm.Clans["R"];
        var third = realm.Clans["C"];
        foreach (var clan in realm.Clans.Values)
        {
            clan.Culture = "default";
            clan.Age = 25;
            clan.Adults = 5;
            clan.Leadership = clan.Charm = clan.Tactics = clan.Steward = 150;
        }
        a.Power = 4;
        b.Power = 6;
        third.Power = 30;
        r.Power = 60;
        PoliticalInputs.Prepare(realm);
        Near(a.RelativePower, .16);
        Near(a.FiefDemand, 1);
        var policies = BlocPolicies.Campaign();
        var invite = new BlocContext(realm, a, new BlocTarget("B", new[]{"B"}, true), Rules, .1);
        BlocContext Ready(BlocContext ctx) => ctx.WithRelation(policies.Relations.Evaluate(ctx));
        var ctx = Ready(invite);
        var join = policies.Join.Evaluate(ctx);
        var admit = policies.Admission.Evaluate(ctx);
        Near(join.Score.Value, 38.8);
        Near(admit.Score.Value, 25 * Math.Sqrt(.1) + 7.5);
        Check(join.IsWilling && admit.IsWilling, "ordinary invitation");
        a.Calculating = 2;
        Near(policies.Admission.Evaluate(ctx).Score.Value, 25 * Math.Sqrt(.1) + 3.9);
        a.Calculating = 0;
        a.Leadership = 0;
        Near(PoliticalInputs.Ambition(a, Rules.Scores), 50);

        realm.Relation = (x,y) => y=="C" ? -51 : 0;
        Near(policies.Join.Evaluate(ctx).Factors["Enemies"], 12);
        Near(policies.Admission.Evaluate(ctx).Factors["Enemies"], 12 * 8d / 14);
        realm.Relation = (x,y) => y=="C" ? 30 : -10;
        var members = new BlocContext(realm,a,new BlocTarget("B",new[]{"B","C"},false),Rules,.1);
        Near(policies.Relations.Evaluate(members).Overall.Value, -10 + 40 * .5 * 30 / 36);
        Near(policies.Join.Evaluate(Ready(members)).Factors["Resistance"], -5);
        realm.LineageDistance = (x,y) => x=="C" || y=="C" ? 1 : null;
        Check(policies.Join.Evaluate(Ready(members)).Factors["Kinship"] > 0, "joiner sees ordinary members");
        Near(policies.Admission.Evaluate(Ready(members)).Factors["Kinship"], 0);
        realm.LineageDistance = (x,y) => 2;
        Near(policies.Admission.Evaluate(ctx).Factors["Kinship"], 22.5);
        realm.LineageDistance = null;
        a.Culture = "aserai";
        b.Culture = "nord";
        Near(PoliticalInputs.Culture(a,b,Rules), -2.7);
        Near(PoliticalInputs.Culture(b,a,Rules), -4.2);
        a.Culture = "sturgia";
        Near(PoliticalInputs.Culture(a,b,Rules), -3);
        a.Culture = b.Culture = "default";
        a.Authoritarian = 2;
        b.Oligarchic = 2;
        Near(policies.Admission.Evaluate(ctx).Factors["Ideology"], -12);
        a.Authoritarian = b.Oligarchic = 0;

        var d = new DiplomaticContext { DomesticStrength=100, ForeignStrength=100, DomesticValue=100, ForeignValue=100 };
        double Attitude(double exposure) => ClanDiplomaticAttitudeModel.Evaluate(a,d,exposure,Rules);
        Near(Attitude(0),30);
        Near(Attitude(1),-30);
        d.Trading = true;
        Near(Attitude(0),15);
        d.Allied = true;
        Near(Attitude(0),-10);
        d.Tribute = 1000;
        Near(Attitude(0),-6);
        d.Tribute = -1000;
        Near(Attitude(0),-16);
        d.ForeignStrength = 300;
        Near(Attitude(1),-100);
        a.Attitudes["k2"] = 40;
        b.Attitudes["k2"] = -80;
        Near(ClanDiplomaticAttitudeModel.Agreement(a,b),-40);
        a.Attitudes.Clear();
        b.Attitudes.Clear();
        b.Power = 56;
        Near(BlocExpansionModel.Evaluate(ctx),.4);
        b.Power = 86;
        Near(BlocExpansionModel.Evaluate(ctx),.05);

        // Founding, joining, relationship failure and disbandment use actual production decisions.
        r.Power = 36;
        b.Power = 30;
        third.Power = 30;
        third.Player = true;
        b.Calculating = 2;
        b.Valor = 1;
        b.Holdings = 2;
        b.Economy = 1000;
        realm.Relation = (x,y) => y == "R" ? -51 : 0;
        PoliticalInputs.Prepare(realm);
        var ledger = new BlocLedger();
        var service = new PoliticalBlocService(ledger, Rules);
        ledger.TryBegin(1);
        service.Settle("k","R",default);
        void Run() => new BlocWeeklyEngine(realm,service,BlocPolicies.Campaign(),ids=>{}).Run(default);
        Run();
        Check(service.Find("A")?.LeaderClanId == "B", "campaign creation");
        ledger.TryBegin(2);
        realm.Relation = (x,y) => -51;
        Run();
        Check(service.Cooling("A") && service.Find("B")==null && service.All.Length==1, "campaign exit");
        Console.WriteLine("PASS production intent, diplomacy, kinship, weights, scoring and founding lifecycle");
    }
}
