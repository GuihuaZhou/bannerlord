using System;
using System.Linq;
using System.Collections.Generic;
using ModifiedArmy.PartyManagement.Finance.Contracts;
using ModifiedArmy.PartyManagement.Finance.Models;
using ModifiedArmy.ForceManagement.Models;
internal static class Program
{
    static int count;
    static void Equal<T>(T expected,T actual) { if(!Equals(expected,actual))throw new Exception("expected="+expected+" actual="+actual); count++; }
    static PartyWageInput P(int w,int f,int l,bool g=false,bool leader=false,bool init=false)=>new PartyWageInput {
        ActualWage=w,ForecastWage7=f,ExistingLimit=l,HardWageLimit=g?3000:6000,IsGarrison=g,IsLeaderParty=leader,InitializationRequired=init };
    static ClanMilitaryManagementPlan Plan(int budget, params PartyWageInput[] p)=>ClanMilitaryManagementModel.Plan(p,
        new ClanFiscalSnapshot{IsValid=true,MilitaryWageBudget=budget},0,null,true);
    static void Near(double expected, double actual) { Equal(true, Math.Abs(expected-actual)<0.01); }
    static void TestWageBudget()
    {
        Near(1, FiscalSmoothingModel.Next(0,14,14));
        Near(1, FiscalSmoothingModel.Next(0,21,21));
        Near(10, FiscalSmoothingModel.Next(0,140,14));
        Near(10, FiscalSmoothingModel.Next(0,210,21));
        Near(100, FiscalSmoothingModel.Next(100,100,14));
        Near(100d*20/21, FiscalSmoothingModel.Next(100,0,21));
        Near(float.MaxValue, FiscalSmoothingModel.Next(float.MaxValue,float.MaxValue,21));
        bool rejected=false; try { FiscalSmoothingModel.Next(0,0,0); } catch(ArgumentOutOfRangeException) { rejected=true; } Equal(true,rejected);
        foreach(var entry in new[]{Tuple.Create(30000d,0d),Tuple.Create(45511d,775.55d),Tuple.Create(50000d,1000d),Tuple.Create(75000d,2250d),Tuple.Create(100000d,3000d),Tuple.Create(200000d,6000d),Tuple.Create(500000d,15000d),Tuple.Create(1000000d,30000d)})
            Near(entry.Item2,MilitaryWageBudgetModel.Evaluate(entry.Item1,0).WealthBudget);
        Equal(775,MilitaryWageBudgetModel.Evaluate(45511,0).Budget);
        Equal(4800,MilitaryWageBudgetModel.Evaluate(10000,5000).Budget);
        Equal(6000,MilitaryWageBudgetModel.Evaluate(200000,5000).Budget);
        var lowCash=MilitaryWageBudgetModel.Evaluate(45511,4700);
        Near(30000,lowCash.MilitaryWealthReserve); Near(775.55,lowCash.WealthBudget);
        Near(4512,lowCash.IncomeSupportBudget); Equal(4512,lowCash.Budget);
        Equal(MilitaryWageBudgetBasis.IncomeSupport,lowCash.BudgetBasis);
        Equal(3000,MilitaryWageBudgetModel.Evaluate(100000,2000).Budget);
        Equal(3000,MilitaryWageBudgetModel.Evaluate(100000,-5000).Budget);
        Equal(4800,MilitaryWageBudgetModel.Evaluate(30000,5000).Budget);
        Near(40000,MilitaryWageBudgetModel.Evaluate(100000,0).MilitaryWealthReserve);
        Equal(MilitaryWageBudgetBasis.Wealth,MilitaryWageBudgetModel.Evaluate(100000,3125).BudgetBasis);
        Equal(MilitaryWageBudgetBasis.IncomeSupport,MilitaryWageBudgetModel.Evaluate(10000,5000).BudgetBasis);
        Equal(MilitaryWageBudgetBasis.Wealth,MilitaryWageBudgetModel.Evaluate(0,0).BudgetBasis);
        Equal(0,MilitaryWageBudgetModel.Evaluate(-100,-100).Budget);
        Equal(int.MaxValue,MilitaryWageBudgetModel.Evaluate(float.MaxValue,float.MaxValue).Budget);
        foreach(double bad in new[]{double.NaN,double.PositiveInfinity,double.NegativeInfinity}) {
            rejected=false; try { MilitaryWageBudgetModel.Evaluate(bad,1); } catch(ArgumentException) { rejected=true; } Equal(true,rejected);
            rejected=false; try { MilitaryWageBudgetModel.Evaluate(1,bad); } catch(ArgumentException) { rejected=true; } Equal(true,rejected);
        }
        float gold=0, surplus=0, raw; int day=0;
        Equal(true,FiscalSmoothingModel.TrySampleWage(50000,-1000,3000,500,true,10,false,false,ref gold,ref surplus,ref day,out raw));
        Equal(50000f,gold); Equal(3500f,surplus); Equal(2000f,raw); Equal(10,day);
        Equal(true,FiscalSmoothingModel.TrySampleWage(64000,-3000,3000,0,false,10,true,true,ref gold,ref surplus,ref day,out raw));
        Equal(50000f,gold); Equal(3500f,surplus);
        Equal(true,FiscalSmoothingModel.TrySampleWage(64000,-3000,3000,0,false,11,false,true,ref gold,ref surplus,ref day,out raw));
        Equal(10,day); Equal(50000f,gold);
        Equal(true,FiscalSmoothingModel.TrySampleWage(64000,-3000,3000,0,false,20,true,true,ref gold,ref surplus,ref day,out raw));
        Equal(51000f,gold); Near(3500d*20/21,surplus); Equal(20,day);
        float previous=surplus;
        Equal(false,FiscalSmoothingModel.TrySampleWage(float.NaN,0,3000,0,false,21,true,true,ref gold,ref surplus,ref day,out raw));
        Equal(20,day); Equal(previous,surplus); Equal(51000f,gold);
        Equal(false,FiscalSmoothingModel.TrySampleWage(1,float.PositiveInfinity,3000,0,false,21,true,true,ref gold,ref surplus,ref day,out raw));
        Equal(20,day);
        day=99;
        Equal(true,FiscalSmoothingModel.TrySampleWage(100,200,300,0,false,21,false,true,ref gold,ref surplus,ref day,out raw));
        Equal(100f,gold); Equal(500f,surplus); Equal(21,day);
        surplus=float.NaN;
        Equal(true,FiscalSmoothingModel.TrySampleWage(200,300,400,float.NaN,true,22,false,true,ref gold,ref surplus,ref day,out raw));
        Equal(700f,surplus); Equal(22,day);
        // Equal pre-wage surplus despite a different current wage must give equal support.
        float g2=0,s2=0; int d2=0;
        FiscalSmoothingModel.TrySampleWage(200,-700,1400,0,false,22,false,false,ref g2,ref s2,ref d2,out raw);
        Equal(surplus,s2);
        Equal(true,FiscalSmoothingModel.TrySampleWage(45511,-922,2587,0,false,1,false,false,ref g2,ref s2,ref d2,out raw));
        Equal(1665f,raw); Equal(1665f,s2);
        Equal(true,FiscalSmoothingModel.TrySampleWage(30000,1767,4418,0,false,1,false,false,ref g2,ref s2,ref d2,out raw));
        Equal(6185f,raw); Equal(6185f,s2);
    }
    static void TestRosterLookup()
    {
        var troop = (TaleWorlds.CampaignSystem.CharacterObject)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(TaleWorlds.CampaignSystem.CharacterObject));
        var other = (TaleWorlds.CampaignSystem.CharacterObject)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(TaleWorlds.CampaignSystem.CharacterObject));
        var row = new TaleWorlds.CampaignSystem.Roster.TroopRosterElement(troop) { Number=12, WoundedNumber=3 };
        TaleWorlds.CampaignSystem.Roster.TroopRosterElement found;
        Equal(false, ModifiedArmy.ForceManagement.Services.TroopRosterLookup.TryGet(null, troop, out found));
        Equal(false, ModifiedArmy.ForceManagement.Services.TroopRosterLookup.TryGet(new[]{row}, null, out found));
        Equal(false, ModifiedArmy.ForceManagement.Services.TroopRosterLookup.TryGet(Array.Empty<TaleWorlds.CampaignSystem.Roster.TroopRosterElement>(), troop, out found));
        // Reproduces the dump: serving batch names a troop missing from the live roster.
        Equal(false, ModifiedArmy.ForceManagement.Services.TroopRosterLookup.TryGet(new[]{default(TaleWorlds.CampaignSystem.Roster.TroopRosterElement),row}, other, out found));
        Equal(true, found.Character==null);
        Equal(true, ModifiedArmy.ForceManagement.Services.TroopRosterLookup.TryGet(new[]{default(TaleWorlds.CampaignSystem.Roster.TroopRosterElement),row}, troop, out found));
        Equal(12,found.Number); Equal(3,found.WoundedNumber);
        Equal(12,row.Number); Equal(3,row.WoundedNumber);
    }
    static void Main()
    {
        Equal(4950,Plan(20000,P(4500,4500,0,init:true)).Allocations[0].ApprovedLimit);
        Equal(2750,Plan(20000,P(2500,2500,0,g:true,init:true)).Allocations[0].ApprovedLimit);
        Equal(0,ClanMilitaryManagementModel.Plan(new[]{P(0,0,0,init:true)},new ClanFiscalSnapshot{IsValid=true,MilitaryWageBudget=1000},0,null,false).Allocations[0].ApprovedLimit);
        Equal(2500,Plan(2500,P(1000,1000,2500)).Allocations[0].ApprovedLimit);
        Equal(3000,Plan(3000,P(3500,3500,4000,g:true)).Allocations[0].ApprovedLimit);
        Equal(1500,Plan(2000,P(801,801,1000)).Allocations[0].ApprovedLimit);
        Equal(1000,Plan(2000,P(800,800,1000)).Allocations[0].ApprovedLimit);
        Equal(500,Plan(2000,P(0,0,0)).Allocations[0].ApprovedLimit);
        var proportional=Plan(2500,P(900,900,1000,g:true),P(900,900,1000,g:true),P(0,0,0,leader:true));
        Equal(1250,proportional.Allocations[0].ApprovedLimit);Equal(1250,proportional.Allocations[1].ApprovedLimit);Equal(0,proportional.Allocations[2].ApprovedLimit);
        Equal(1800,ClanMilitaryManagementModel.Plan(new[]{P(1800,1800,1000,g:true)},new ClanFiscalSnapshot{IsValid=true,MilitaryWageBudget=1800},0,null,false).Allocations[0].ApprovedLimit);
        var reclaim=ClanMilitaryManagementModel.Plan(new[]{P(1000,1500,3000)},new ClanFiscalSnapshot{IsValid=true,MilitaryWageBudget=1000},0,null,false);
        Equal(1650,reclaim.Allocations[0].ApprovedLimit);Equal(true,reclaim.RequiresGlobalOptimization);
        var onlyLimits=Plan(2000,P(900,900,3000));Equal(false,onlyLimits.RequiresGlobalOptimization);
        Equal(2000,onlyLimits.Allocations[0].ApprovedLimit);
        var noShrink=Plan(6000,P(1000,1000,3000));Equal(3000,noShrink.Allocations[0].ApprovedLimit);
        Equal(false,ClanMilitaryManagementModel.Pressure(false,9500,9500,10000));
        Equal(true,ClanMilitaryManagementModel.Pressure(false,10100,10500,10000));
        Equal(true,ClanMilitaryManagementModel.Pressure(true,9500,9800,10000));
        Equal(true,ClanMilitaryManagementModel.Pressure(true,8900,9100,10000));
        Equal(false,ClanMilitaryManagementModel.Pressure(true,8900,9000,10000));
        Equal(false,ClanMilitaryManagementModel.Pressure(false,0,0,0));Equal(true,ClanMilitaryManagementModel.Pressure(false,1,0,0));
        Equal(1932735282,ClanMilitaryManagementModel.SafeTarget(int.MaxValue));
        Equal(false,Plan(10000,P(8000,8000,6000)).RecruitmentBudgetClosed);Equal(true,Plan(10000,P(8001,8001,6000)).RecruitmentBudgetClosed);
        var grown=ClanMilitaryManagementModel.Plan(new[]{P(801,801,1000)},new ClanFiscalSnapshot{IsValid=true,MilitaryWageBudget=2000},0,new HashSet<string>{"field:"},true);
        Equal(1000,grown.Allocations[0].ApprovedLimit);
        Equal(0,ClanMilitaryManagementModel.Plan(new[]{P(1000,1000,1000)},new ClanFiscalSnapshot{IsValid=false},0,null,true).Allocations.Count);
        var blockedGrowth=ClanMilitaryManagementModel.Plan(new[]{P(950,950,1000)},new ClanFiscalSnapshot{IsValid=true,MilitaryWageBudget=1000},0,null,true,true);
        Equal(1000,blockedGrowth.Allocations[0].ApprovedLimit);
        Equal(5,FinancialPersonnelPolicy.Removable(80,false));Equal(0,FinancialPersonnelPolicy.Removable(75,false));Equal(0,FinancialPersonnelPolicy.Removable(50,false));Equal(50,FinancialPersonnelPolicy.Removable(50,true));
        Equal(50,FinancialPersonnelPolicy.SelectCount(100,480,480,n=>Tuple.Create(n*960/100,n*960/100)));
        Equal(17,FinancialPersonnelPolicy.SelectCount(100,480,480,n=>Tuple.Create(n*2880/100,n*2880/100)));
        Equal(5,FinancialPersonnelPolicy.SelectCount(5,20,20,n=>Tuple.Create(n*2,n*2)));
        Equal(0,FinancialPersonnelPolicy.SelectCount(100,0,100,n=>Tuple.Create(0,0)));
        Equal(10,FinancialPersonnelPolicy.SelectCount(100,0,100,n=>Tuple.Create(0,n*10)));
        Equal(0L,FinancialPersonnelPolicy.EffectiveSaving(100,100,-1,200));
        Equal(200L,FinancialPersonnelPolicy.EffectiveSaving(100,100,1000,1000));
        Equal(false,FinancialPersonnelPolicy.CanDisband(true,true,true,10000,10000,false,false));
        Equal(false,FinancialPersonnelPolicy.CanDisband(true,true,true,9500,10000,false,false));
        Equal(true,FinancialPersonnelPolicy.CanDisband(true,true,true,10001,10000,false,false));
        Equal(false,FinancialPersonnelPolicy.CanDisband(true,true,true,10001,10000,true,false));
        Equal(false,FinancialPersonnelPolicy.CanDisband(true,true,true,10001,10000,false,true));
        Equal(-1,FinancialPersonnelPolicy.CompareLoss(25*85,1500,75*85,1500));
        Equal(7f,FiscalSmoothingModel.Next(0f,49f));
        TestWageBudget();
        TestRosterLookup();
        Equal(false,ClanMilitaryManagementModel.CanStartDaily(false,true,false,5,null));
        Equal(false,ClanMilitaryManagementModel.CanStartDaily(true,false,false,5,null));
        Equal(false,ClanMilitaryManagementModel.CanStartDaily(true,true,true,5,null));
        Equal(true,ClanMilitaryManagementModel.CanStartDaily(true,true,false,5,null));
        var persisted=new Dictionary<string,int>{{"clan",5}};
        var reloaded=new Dictionary<string,int>(persisted);
        Equal(false,ClanMilitaryManagementModel.CanStartDaily(true,true,false,5,reloaded["clan"]));
        Equal(true,ClanMilitaryManagementModel.CanStartDaily(true,true,false,6,reloaded["clan"]));
        Console.WriteLine("PASS: "+count+" production policy assertions (not campaign/save acceptance)");
    }
}
