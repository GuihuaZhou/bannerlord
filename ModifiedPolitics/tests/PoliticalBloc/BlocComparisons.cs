// Black-box checks for the same pairwise scores used by campaign AI, independent of game sessions.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Diagnostics;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Models;
using ModifiedPolitics.PoliticalBloc.Services;

internal static partial class Program
{
    static void VerifyComparisons()
    {
        void Near(double actual, double expected) =>
            Check(Math.Abs(actual - expected) < 1e-8, $"expected {expected}, got {actual}");
        var s = Rules.Scores;
        var power = new Dictionary<string,double>{{"A",16},{"B",9},{"C",4},{"D",1}};
        var w = BlocMemberWeightModel.GetMemberWeights(power,"A",false);
        Near(w.Values.Sum(),1);
        Near(BlocMemberWeightModel.GetMemberWeight(w,"A"),.5);
        Near(BlocMemberWeightModel.EvaluateWeighted(w,k=>k=="B"?20:0).Value,5);
        Near(BlocMemberWeightModel.GetMemberWeights(power,"A",true,"B")["A"],7.2/10.2);
        Near(BlocMemberWeightModel.GetMemberWeights(power,"A",false,"A")["B"],.5);
        Check(BlocMemberWeightModel.GetMemberWeights(power,"D",true)["A"] >
            BlocMemberWeightModel.GetMemberWeights(power,"D",true)["D"], "member cannot outweigh leader");
        power["A"]=power["B"]=power["C"]=power["D"]=0;
        Near(BlocMemberWeightModel.GetMemberWeights(power,"A",false)["A"],1.5/4.5);
        Near(BlocMemberWeightModel.GetMemberWeights(new Dictionary<string,double>{{"A",0}},"A",true)["A"],1);
        var realm = World("A","B","C","D");
        var a=realm.Clans["A"];
        var b=realm.Clans["B"];
        var c=realm.Clans["C"];
        DiplomaticAttitudeResult At(double v) => ClanDiplomaticAttitudeModel.Classify(v,s);
        foreach (var raw in new[]{-20,0,20})
            Check(At(raw).Stance == DiplomaticStance.Neutral && At(raw).Intensity==0,"neutral interval");
        Check(At(-21).Stance==DiplomaticStance.Peace && At(21).Stance==DiplomaticStance.War,"stance sign");
        Near(At(21).Intensity,1.25);
        Near(At(-100).Intensity,100);
        Near(At(100).Intensity,100);
        a.Attitudes["one"]=At(60);
        b.Attitudes["one"]=At(60);
        a.Attitudes["two"]=At(-100);
        b.Attitudes["two"]=At(-20);
        Near(ClanDiplomaticAttitudeModel.Compare(a,b,s,false).Score,8.5);
        Near(ClanDiplomaticAttitudeModel.Compare(a,b,s,true).Score,4.5);
        b.Attitudes["two"]=At(32.8);
        a.Attitudes["three"]=At(44);
        b.Attitudes["three"]=At(-44);
        var d=ClanDiplomaticAttitudeModel.Compare(a,b,s,false);
        Check(d.Conflicts==2 && d.Matches==1,"conflict count");
        Near(d.Strength,50);
        Near(d.Score,-17);
        c.Attitudes["one"]=At(60);
        var policies=BlocPolicies.Campaign();
        b.Power=4;
        c.Power=9;
        a.Culture=b.Culture="battania";
        c.Culture="empire";
        var target=new BlocTarget("B",new[]{"B","C"},false);
        var context=new BlocContext(realm,a,target,Rules,.2);
        var ready=context.WithRelation(policies.Relations.Evaluate(context));
        var join=policies.Join.Evaluate(ready);
        Near(join.Factors["Culture"],1);
        Near(join.Factors["Diplomacy"],(-17+8.5)/2);
        Near(policies.Admission.Evaluate(ready).Factors["Culture"],9);
        Near(policies.Admission.Evaluate(ready).Factors["Diplomacy"],-9);
        Near(PoliticalInputs.Culture(c,a,Rules,true),-3);
        Near(PoliticalInputs.Culture(a,c,Rules,true),-8);
        foreach (int n in new[]{-50,50})
            Check(ClanSocialRelationModel.Classify(n,realm.Enemy,s.FriendAbove)==SocialTie.Ordinary,"strict ties");
        realm.Relation=(x,y)=>y=="C"?-51:y=="D"?51:y=="R"?(x=="A"?-51:51):0;
        var ties=ClanSocialRelationModel.Compare(a,b,context,null);
        Near(ties.Enemies,9);
        Near(ties.Friends,20);
        Near(ties.Conflict,20);
        var admission=policies.Admission.Evaluate(ready);
        Near(admission.Factors["Enemies"],3.6);
        Near(admission.Factors["Friends"],4);
        Near(admission.Factors["Rivalries"],-11);
        var weighted=policies.Join.Evaluate(ready);
        Near(weighted.Factors["Enemies"],3.6);
        Near(weighted.Factors["Friends"],7);
        Near(weighted.Factors["Rivalries"],-20);
        realm.Relation=(x,y)=>y=="C"?-100:-10;
        Check(policies.Relations.Evaluate(context).Veto?.Reason=="HostileBloc","applicant considers all");
        var direct=policies.Relations.Evaluate(context,true);
        Check(direct.Veto==null,"leader considers only direct relation");
        Near(policies.Admission.Evaluate(context.WithRelation(direct)).Factors["Resistance"],-5);
        realm.Relation=(x,y)=>-51;
        Check(policies.Relations.Evaluate(context,true).Veto?.Reason=="HostileLeader","admission leader veto");
        Check(PoliticalBlocDiagnostics.EventKey(new BlocChange{Kind=Change.Dissolved},null)=="VacantDissolved" &&
            PoliticalBlocDiagnostics.EventKey(new BlocChange{Kind=Change.Removed, Clan="B"},null)=="VacantRemoved",
            "vacant throne should not name an unknown clan");
        Console.WriteLine("PASS voice, diplomacy, mixed membership, strict social ties, internal enemies and direct consent");
    }
}
