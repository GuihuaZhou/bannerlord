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
