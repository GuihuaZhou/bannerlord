// Fiscal exchange approval reads current pressure, bindings, serving identity and exact
// two-party wages. Existing PartyExchangeService remains the sole transaction executor.
using ModifiedArmy.ForceManagement.Contracts;
using ModifiedArmy.PartyManagement.Bindings;
using ModifiedArmy.PartyManagement.Finance.Services;
using ModifiedArmy.PartyManagement.Finance.Models;
using ModifiedArmy.ForceManagement.Models;
using ModifiedArmy.Garrison.Models;
using System;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
namespace ModifiedArmy.ForceManagement.Services
{
    internal static class FiscalExchangeApproval
    {
        internal static Tuple<int,int> Needs(MobileParty party)
        {
            if (party == null) return Tuple.Create(0,0);
            var plan=ClanFinancialEvaluationService.GetCurrentPlan(party?.ActualClan);
            if (plan==null || ClanFinancialEvaluationService.TryReadFiscal(party.ActualClan)?.IsValid!=true) return Tuple.Create(0,0);
            if(plan.RequiresGlobalOptimization)
            {
                var w=ClanFinancialOptimizationCoordinator.ReadClan(party.ActualClan);
                int safe=ClanMilitaryManagementModel.SafeTarget(plan.Budget);
                return Tuple.Create(Math.Max(0,w.Actual-safe),Math.Max(0,w.Forecast-safe));
            }
            if(plan.LocalPressureParties.Any(x=>x.Party==party) && FiscalRosterPreview.TryRead(party,out var own))
            {
                int safe=ClanMilitaryManagementModel.SafeTarget(party.PaymentLimit);
                return Tuple.Create(Math.Max(0,own.Actual-safe),Math.Max(0,own.Forecast-safe));
            }
            return Tuple.Create(0,0);
        }
        internal static bool SafeDestination(MobileParty source, Settlement settlement) =>
            ClanFinancialOptimizationCoordinator.CanOperate(source?.ActualClan,source) &&
            settlement?.OwnerClan==source.ActualClan && settlement.IsFortification && !settlement.IsUnderSiege &&
            Campaign.Current.GetCampaignBehavior<PartySettlementBindingBehavior>()?.IsBoundSettlement(source,settlement)==true;
        /// <summary>Builds one exact ordinary batch; no recruitment purchase/soft capacity model participates.</summary>
        internal static FiscalPersonnelBatch Transfer(MobileParty source, Settlement settlement, int maximum)
        {
            if(!SafeDestination(source,settlement) || settlement.Town?.GarrisonParty?.IsActive!=true)return null;
            var need=Needs(source);
            maximum=Math.Min(maximum,GarrisonRecruitmentCapacity.GetHardFreeSlots(settlement));
            foreach(var row in FiscalRosterPreview.OrderedOrdinary(source))
            {
                var selected=FiscalRosterPreview.Ordinary(source,row.Character,maximum,need.Item1,need.Item2,settlement.Town.GarrisonParty);
                if(selected!=null)return selected;
            }
            return null;
        }
        /// <summary>Revalidates the identical single-troop manifest, never substitutes a different troop during execution.</summary>
        internal static bool Validate(PartyExchangePlan plan)
        {
            var source=plan.Source?.Party;
            if(!SafeDestination(source,plan.TargetSettlement) || source.CurrentSettlement != plan.TargetSettlement || plan.SourceToDestination.Troops.Count!=1)return false;
            var row=plan.SourceToDestination.Troops.Single();
            if(row.Value.WoundedCount!=0)return false;
            var need=Needs(source);
            FiscalPersonnelBatch batch;
            if(plan.Executor==PartyExchangeExecutorKind.FiefReturn)
                batch=FiscalRosterPreview.Fief(source,plan.Source.BatchId,row.Key,row.Value.Count,need.Item1,need.Item2);
            else
            {
                if(plan.TargetSettlement.Town?.GarrisonParty!=plan.Destination?.Party ||
                    GarrisonRecruitmentCapacity.GetHardFreeSlots(plan.TargetSettlement)<row.Value.Count)return false;
                batch=FiscalRosterPreview.Ordinary(source,row.Key,row.Value.Count,need.Item1,need.Item2,plan.Destination.Party);
            }
            return batch!=null && batch.Count==row.Value.Count;
        }
    }
}
