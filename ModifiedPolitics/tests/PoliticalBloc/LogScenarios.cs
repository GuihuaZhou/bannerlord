// Exercise the weekly reporter with actual localization data and side-effect-free offline output.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ModifiedPolitics.PoliticalBloc.Coordinators;
using ModifiedPolitics.PoliticalBloc.Diagnostics;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Models;
using ModifiedPolitics.PoliticalBloc.Persistence;
using ModifiedPolitics.PoliticalBloc.Services;

internal static partial class Program
{
    static void LogScenarios(string translation)
    {
        var labels = XDocument.Load(translation).Descendants("string")
            .Where(x => ((string)x.Attribute("id"))?.StartsWith("MP_PBV2_") == true)
            .ToDictionary(x => (string)x.Attribute("id"), x => (string)x.Attribute("text"));
        var events = new List<string>();
        var lines = new List<string>();
        string Translate(string key, params string[] args)
        {
            events.Add(key);
            string text = labels["MP_PBV2_" + key];
            for (int i = 0; i < args.Length; i += 2)
                text = text.Replace("{" + args[i] + "}", args[i + 1]);
            Check(!Regex.IsMatch(text, @"[{}=;；()（）\r\n]"), "broken template " + key);
            return text;
        }
        string Name(string id) => id switch
        {
            "A" => "洛瓦家族", "B" => "戴伊家族", "R" => "王室", _ => "莫兰家族"
        };
        BlocWeekDiagnostics Report(Action<string> sink, Action<Exception> errors, bool detailed = true) =>
            new BlocWeekDiagnostics(Translate, Name, id => "阿塞莱", "瓦兰迪亚", sink, errors, detailed);
        void Write(string body) => lines.Add(Translate("Entry", "TEXT", body));
        Check(Translate("Week", "K", "K", "TEXT", "message") == "K，message", "unexpected time prefix");
        var log = Report(Write, ex => throw ex);
        var world = World("A","B","C");
        var a = world.Clans["A"];
        var b = world.Clans["B"];
        world.Clans["R"].Power = 36;
        world.Clans["C"].Power = 30;
        world.Clans["C"].Player = true;
        world.Clans["C"].Holdings = 1;
        foreach (var c in world.Clans.Values)
        {
            c.Culture = "default";
            c.Age = 25;
            c.Adults = 5;
            c.Attitudes["foreign"] = ClanDiplomaticAttitudeModel.Classify(40, Rules.Scores);
        }
        a.Power = 4;
        a.Influence = 600;
        a.Tier = 2;
        b.Power = 30;
        b.Calculating = 2;
        b.Valor = 1;
        b.Holdings = 2;
        b.Economy = 1000;
        b.Charm = b.Leadership = b.Tactics = b.Steward = 150;
        world.Relation = (x,y) => x=="R" || y=="R" ? -51 : 0;
        world.LineageDistance = (x,y) => 1;
        PoliticalInputs.Prepare(world);

        var facts = new DiplomaticContext { DomesticValue=100, ForeignValue=100, DomesticStrength=100,
            ForeignStrength=100, Allied=true, Trading=true, Tribute=1000 };
        var attitude = ClanDiplomaticAttitudeModel.Assess(a, facts, .25, Rules);
        Check(attitude.Score == -21 && attitude.Treaty == -40 && attitude.Tribute == 4 &&
            attitude.Safety == -15 && attitude.Opportunity == 30, "diplomacy contributions");
        a.Attitudes["foreign"] = ClanDiplomaticAttitudeModel.Classify(attitude.Score, Rules.Scores);
        string Simulate(BlocWeekDiagnostics reporter)
        {
            reporter?.RecordDiplomacy(a.Id, "foreign", facts, .25, attitude);
            reporter?.RecordPower(a.Id, (0, 1, 2, 1), 100);
            reporter?.RecordPower(b.Id, (20, 5, 4, 1), 100);
            var ledger = new BlocLedger();
            var store = new PoliticalBlocService(ledger, Rules);
            ledger.TryBegin(6);
            store.Settle("k","R",default);
            store.Drain();
            new BlocWeeklyEngine(world,store,BlocPolicies.Campaign(),ids=>{},diagnostics:reporter).Run(default);
            Check(store.Find("A")?.LeaderClanId == "B", "logged founding");
            return string.Join(",", store.Drain().Select(row=>row.Kind + "-" + row.Clan));
        }
        string original = Simulate(null);
        Check(original == Simulate(Report(Write, ex=>throw ex, false)), "normal logging changed events");
        Check(events.Contains("WeeklyFlow") && events.Contains("Network") && events.Contains("RankScore") &&
            events.Contains("Voices") && !events.Contains("JoinPair") && !events.Contains("Temper") &&
            !events.Contains("PairNetwork") && !events.Contains("ProtectDetail"), "wrong normal detail level");
        Check(events.Contains("PowerDetail") && !events.Contains("ForeignRules") && !events.Contains("ForeignDetail") &&
            lines.Any(line=>line.Contains("3对敌人")) && lines.Any(line=>line.Contains("王室") && line.Contains("-51")),
            "ordinary report must retain power and the same social contacts");
        int regular = lines.Count;
        events.Clear();
        lines.Clear();
        Check(original == Simulate(log) && original.Contains("Founded"), "report changed ledger events");
        Check(lines.Any(x => x.StartsWith("[王国派系] 瓦兰迪亚的洛瓦家族")) &&
            lines.Any(x => x.StartsWith("[王国派系] 瓦兰迪亚，本周")) &&
            !lines.Any(x => x.Contains("瓦兰迪亚的本周") || x.Contains("瓦兰迪亚，洛瓦家族")), "clan and realm prefixes");
        Check(lines.Count > regular && events.Count(k=>k=="PairNetwork")==1 &&
            events.Count(k=>k=="JoinPair")==1 && events.Count(k=>k=="AdmitPair")==1 &&
            events.Count(k=>k=="SharedTies")==1 && events.Count(k=>k=="Counted")==1, "duplicate evidence");
        Console.WriteLine($"PASS regular {regular} vs detailed {lines.Count} lines for the same weekly fixture");
        var target = new BlocTarget("B",new[]{"B"},true);
        var ctx = new BlocContext(world,a,target,Rules,.1);
        var normal = new BlocRelation(-20,-10,null);
        var team = new BlocContext(world, a, new BlocTarget("B",new[]{"A","B","C"},false),Rules,.1);
        log.Review(team, new BlocRelation(0,0,null));
        Check(lines.Last().Contains("60%") && lines.Last().Contains("40%"), "incorrect review weights");
        log.Review(ctx, normal);
        log.Review(ctx, new BlocRelation(-51,null,BlocDecisionResult.Block("HostileLeader")));
        log.Decision("Confirm",ctx,normal,new BlocDecisionResult(Assessment.Declined,"Declined",7.5,
            factors:new Dictionary<string,double>{{"Adults",10},{"Threat",-2.5},{"Threshold",10}}));
        Check(lines.Last().Contains("2.5") && lines.Last().Contains("7.5"),"missing gap");
        log.Choice(a,BlocPreferenceModel.Intent(new IntentContext(a,false,.1,Rules)),Rules,false);
        foreach (var key in new[]{"LowTier","LowInfluence","NoRoom","FoundScore","Choice","AdmitScore","Gain","Loss",
            "Short","Profile","Attitudes","Foreign","Pool","FirstKin","OneTarget","SameReview","InviteYes","JoinInvitationYes","ConfirmYes",
            "LeaderVeto","Stay","Leave","FormedWith","WeeklyIntent","WeeklyResults","WeeklyRoster"})
            Check(events.Contains(key),"missing evidence "+key);
        foreach (var key in new[]{"ForeignRules","ForeignDetail","Allied","Paying","DemandParts","DemandFull",
            "PowerDetail","Temper","Beliefs","Disposition","SeekParts","CreateParts","SoftLimit",
            "AdmitDetail","ProtectDetail","SharedTies","WeightDetail"})
            Check(events.Contains(key),"missing tuning detail "+key);
        Check(!events.Contains("Trading") && events.Count(k => k=="ForeignRules")==1, "treaty stacking");
        Check(!lines.Any(x => x.Contains("。。") || x.Contains("..")), "repeated punctuation");
        int failures = 0;
        Check(original == Simulate(Report(_=>throw new IOException(),ex=>failures++)) && failures==1,
            "failed logger affected decisions");
        var report = Report(Write,ex=>throw ex);
        Competition(false,true,report);
        Check(events.Contains("LostSeat") && events.Contains("SlotsTaken") && events.Contains("Retry"),
            "incorrect last-seat explanation");
        if (Environment.GetEnvironmentVariable("SHOW_BLOC_TEST_LOG") == "1")
            foreach (var line in lines) Console.WriteLine(line);
        Console.WriteLine("PASS localized weekly diagnostics, actual admissions, hostile relations and sink isolation");
    }
}
