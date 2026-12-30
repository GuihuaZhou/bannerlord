// Controlled inputs exercise the real invitation, ranking, exit and write paths.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Coordinators;
using ModifiedPolitics.PoliticalBloc.Diagnostics;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Models;
using ModifiedPolitics.PoliticalBloc.Persistence;
using ModifiedPolitics.PoliticalBloc.Services;

internal static partial class Program
{
    static RealmObservation World(params string[] ids)
    {
        var realm = new RealmObservation { Kingdom = "k", Ruler = "R", Enemy = -50, Relation = (a,b) => 0 };
        foreach (var id in ids.Prepend("R"))
            realm.Clans.Add(id, new ClanObservation { Id = id, Tier = 3, Influence = 601,
                Player = id == "R", Power = 100d / (ids.Length+1) });
        return realm;
    }

    static BlocDecisionResult Yes(double score = 0, Intention? intent = null) =>
        new BlocDecisionResult(Assessment.Willing, "Willing", score, intent);

    static BlocPolicies Models(Func<IntentContext, Intention> intent, Func<BlocContext, double?> relation,
        Func<BlocContext, BlocDecisionResult> join, Func<BlocContext, BlocDecisionResult> admit) =>
        new BlocPolicies(c => Yes(0,intent(c)), relation, join,
            new LeaderAdmissionDecisionModel(new BlocAdmissionWillingnessModel((c,voter) =>
            {
                Check(voter == c.Target.Leader, "only the leader votes");
                return admit(c);
            })));

    static void Weekly(string fixture)
    {
        var rows = File.ReadAllLines(fixture).Skip(1).Where(x => x.Length != 0).ToArray();
        Check(rows.Length == 122, "fixture coverage");
        var gate = new ClanBlocRelationModel(c => throw new Exception("single leader needs no weights"));
        var realm = World("A","B","C");
        var applicant = realm.Clans["A"];
        var context = new BlocContext(realm,applicant,new BlocTarget("R", new[]{"R"},false),Rules,1);
        foreach (var line in rows)
        {
            var cells = line.Split(',');
            int relation = int.Parse(cells[8], CultureInfo.InvariantCulture);
            realm.Relation = (a,b) => relation;
            applicant.Power = double.Parse(cells[4], CultureInfo.InvariantCulture);
            realm.Clans["R"].Power = double.Parse(cells[5], CultureInfo.InvariantCulture);
            Check((gate.Check(context) == null) == (relation >= -50), "relation replay");
            Check(Math.Abs(context.ProjectedFraction - (applicant.Power + realm.Clans["R"].Power)/100) < 1e-9, "projected replay");
        }
        realm.Relation = (a,b) => -51;
        Check(gate.Check(context)?.Reason == "HostileLeader", "leader veto");
        realm.Relation = (a,b) => -50;
        Check(gate.Check(context) == null, "strict neutral");
        var all = new BlocContext(realm,applicant,new BlocTarget("R", new[]{"R","A","C"},false),Rules,1);
        Check(new ClanBlocRelationModel(c => { Check(!c.Target.Members.Contains("A"),"self included"); return -51; })
            .Check(all)?.Reason == "HostileBloc", "aggregate veto");
        Check(new ClanBlocRelationModel(c=>-50).Check(all) == null, "neutral aggregate");
        Check(BlocExpansionModel.IndependentFraction(0,0)==0 && BlocExpansionModel.IndependentFraction(3,5)==.6, "independent share");
        Check(BlocPolicies.Campaign().Relations.Check(all) == null, "neutral member boundary");
        realm.Relation = (a,b) => b == "C" ? null : -50;
        Check(BlocPolicies.Campaign().Relations.Check(all)?.State == Assessment.NotEvaluated, "no fake relation");
        realm.Relation = (a,b) => -50;
        foreach (var v in new[]{(2,701,false),(3,600,false),(3,601,true)})
        {
            applicant.Tier=v.Item1; applicant.Influence=v.Item2;
            Check(PoliticalBlocEligibilityModel.Founder(applicant,Rules,true)==v.Item3 &&
                !PoliticalBlocEligibilityModel.Founder(applicant,Rules,false),"exclusive gate");
        }

        foreach (var power in new[]{59,60,61})
        {
            realm.Clans["R"].Power=power-10;
            applicant.Power=10;
            Check(Math.Abs(context.ProjectedFraction-power/100d)<1e-9 && gate.Check(context)==null, "soft threshold");
        }
        var data = new BlocLedger();
        data.TryBegin(4);
        var s = new PoliticalBlocService(data,Rules);
        s.Settle("k","R",default);
        s.TryAdmit("k","R","B",s.Find("R"),default,()=>true);
        s.TryAdmit("k","R","C",s.Find("R"),default,()=>true);
        realm.Relation = (a,b) => a=="B" ? -70 : 0;
        PoliticalInputs.Prepare(realm);
        new BlocWeeklyEngine(realm,s,BlocPolicies.Campaign(), order=>{}).Run(default);
        Check(s.Cooling("B") && s.Find("C") != null && s.Free("A"),"leader veto and low join score");
        data.TryBegin(8); s.Expire();
        s.TryAdmit("k","R","B",s.Find("R"),default,()=>true);
        realm.Relation=(a,b)=>0;
        var exit = Models(c=>Intention.Independent, c=>c.Target.Members.Length>1 ? -55 : 0,c=>Yes(),c=>Yes());
        new BlocWeeklyEngine(realm,s,exit, order=>{}).Run(default);
        Check(s.Cooling("B") && s.Find("C")!=null,"live review after first exit");
        realm.Clans["A"].Player = true;
        var player = Models(c => { Check(!c.Clan.Player, "player given AI intent"); return Intention.SeekMembership; },
            c=>0,c=>Yes(),c=>Yes());
        new BlocWeeklyEngine(realm,s,player,order=>{}).Run(default);
        Check(s.Free("A"), "player initiated application");
        Check(Competition(false,false) == Competition(false,true), "trace changes outcomes");
        Competition(true,true);
        var independent = World("L","M","I","N","U");
        independent.Clans["U"].Player = true;
        var ledger = new BlocLedger();
        ledger.TryBegin(1);
        var clubs = new PoliticalBlocService(ledger, Rules);
        clubs.Settle("k","R",default);
        clubs.TryAdmit("k","L","M",null,default,()=>true);
        int approached = 0;
        var recruit = Models(c=>Intention.Independent,c=>0,
            c=>c.Applicant.Id=="I" ? Yes() : new BlocDecisionResult(Assessment.Declined,"Declined",0),c=>Yes());
        new BlocWeeklyEngine(independent,clubs,recruit,ids=>{},(stage,id,leader,result)=>{
            if(stage!="Invite") return;
            Check(leader=="L" && (id=="I" || id=="N"),"player involved in automatic invitation");
            approached++;
        }).Run(default);
        Check(approached==2 && clubs.Find("I")==clubs.Find("L") && clubs.Free("N") && clubs.Free("U"),
            "existing bloc recruitment and independent refusal");
        BatchInvitations();
        Simulate();
    }

    static void BatchInvitations()
    {
        foreach (bool decline in new[]{true,false})
        {
            var realm = World("L","M","A","U");
            realm.Clans["R"].Player = false;
            realm.Clans["U"].Player = true;
            var data = new BlocLedger();
            data.TryBegin(1);
            var store = new PoliticalBlocService(data,Rules);
            store.Settle("k","R",default);
            store.TryAdmit("k","L","M",null,default,()=>true);
            var scores = new List<string>();
            int offers = 0, prompts = 0;
            var models = Models(c=>Intention.Independent,c=>0,c=>{
                Check(c.Applicant.Id=="A" && store.Free("A"),"premature settlement or automatic player score");
                scores.Add(c.Target.Leader);
                return Yes(scores.Count);
            },c=>Yes());
            new BlocWeeklyEngine(realm,store,models,ids=>{},(stage,id,leader,r)=>{
                if(stage=="Invite") offers++;
                if(stage=="Confirm") Check(offers==4 && scores.Count==2,"settled before batch was complete");
            }).Run(default,(id,choices,accept)=>{
                prompts++;
                Check(id=="U" && store.Free(id) && choices.Select(t=>t.Leader).ToHashSet().SetEquals(new[]{"L","R"}),
                    "missing player invitation");
                if(!decline) Check(accept("L",default) && !accept("R",default),"player consent must be single use");
            });
            Check(prompts==1 && scores.Count==2 && store.Find("A")==store.Find(scores.Last()),"best late offer");
            Check(decline ? store.Free("U") : store.Find("U")==store.Find("L"),"player choice");
        }
    }

    static string Competition(bool reverse, bool trace, BlocWeekDiagnostics report = null)
    {
        var realm = World("A","E","B","C","D","H","X","Y","P","Q","F");
        var data = new BlocLedger();
        data.TryBegin(4);
        var s = new PoliticalBlocService(data,Rules);
        s.Settle("k","R",default);
        s.TryAdmit("k","P","Q",null,default,()=>true);
        s.TryAdmit("k","X","Y",null,default,()=>true);
        int invitations=0, intents=0, shuffle=0, fresh=0, traces=0;
        var models = Models(c=>
        {
            intents++;
            Check(c.CanFound && Math.Abs(c.IndependentFraction - 1d/7)<1e-9, "independent pool");
            return c.Clan.Id switch { "B"=>Intention.Independent, "A" or "E"=>Intention.FoundBloc, _=>Intention.SeekMembership };
        },c=>0,c=>
        {
            if (c.Applicant.Id is "A" or "E" or "B") return new BlocDecisionResult(Assessment.Declined,"Declined",0);
            if (c.Target.Leader=="X") return new BlocDecisionResult(Assessment.Declined,"Declined",1000);
            string first = c.Applicant.Id switch { "H" or "D"=>"E", "F"=>"P", _=>"A" };
            return Yes(c.Target.Leader==first ? 4 : c.Target.Leader=="R" ? -10 : -100);
        },c=>
        {
            Check(c.Relation?.Leader == 0 && c.Relation.Overall == 0, "gate inputs lost");
            Check(!c.Target.Invitation || c.Applicant.Id!="B", "founder invited independent");
            if (c.Target.Invitation && shuffle==1) invitations++;
            if (!c.Target.Invitation && c.Target.Leader=="E")
            {
                Check(c.Target.Members.Contains("D") && c.IndependentFraction>1d/7, "stale roster or denominator");
                fresh++;
            }
            if (c.Target.Leader=="P" || c.Target.Leader=="X")
                return new BlocDecisionResult(Assessment.Declined,"Declined",10);
            return Yes();
        });
        void Order(string[] ids)
        {
            if (++shuffle==2)
            {
                string[] order=reverse ? new[]{"C","H","F","D"} : new[]{"D","H","C","F"};
                Check(ids.OrderBy(x=>x).SequenceEqual(order.OrderBy(x=>x)), "wrong applicant set");
                order.CopyTo(ids,0);
            }
        }
        new BlocWeeklyEngine(realm,s,models,Order,trace ? (stage,a,b,result)=>traces++ : null,report).Run(default);
        Check(shuffle==2 && intents==7 && invitations==8 && s.All.Length==4 && s.Free("B"),"week structure");
        Check((traces>0)==trace && s.Find("F")==s.Find("R"),"declined first choice fallback");
        Check(reverse ? s.Free("E") && s.Find("C")==s.Find("A") && s.Find("D")==s.Find("R")
                      : s.Free("A") && s.Find("C")==s.Find("R") && s.Find("D")==s.Find("E") && fresh==1,
            "seat race or late response");
        return string.Join(";",s.All.Select(b=>string.Join(",",s.Members(b))));
    }

    static void Simulate()
    {
        for(int seed=0;seed<20;seed++)
        {
            var rng=new Random(seed);
            var world=World(Enumerable.Range(1,24).Select(i=>"C"+i).ToArray());
            var data=new BlocLedger();
            var store=new PoliticalBlocService(data,Rules);
            store.Settle("k","R",default);
            for(int week=0;week<50;week++)
            {
                Check(data.TryBegin(week),"week guard");
                store.Expire();
                var relation=world.Clans.Keys.ToDictionary(id=>id,id=>rng.Next(-70,71));
                world.Relation=(a,b)=>relation[a];
                var models=Models(c=> c.CanFound && rng.Next(3)==0 ? Intention.FoundBloc :
                    rng.Next(3)==0 ? Intention.Independent : Intention.SeekMembership,
                    c=>0,c=>Yes(c.Leader.Power),c=>Yes());
                new BlocWeeklyEngine(world,store,models,ids=>rng.Shuffle(ids)).Run(default);
                store=new PoliticalBlocService(data,Rules);
                Check(store.All.Length<=4 && store.Find("R")?.LeaderClanId=="R" &&
                    store.All.All(b=>b.LeaderClanId=="R"||store.Members(b).Length>=2) &&
                    !data.Members.Any(m=>store.Cooling(m.ClanId)), "simulation invariant");
            }
        }
        Console.WriteLine("PASS 122 relation/power replays and 20 worlds x 50 weeks");
    }
}
