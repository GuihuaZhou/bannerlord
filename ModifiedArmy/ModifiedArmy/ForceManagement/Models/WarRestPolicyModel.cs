// Fiscal route approval uses exact detached-roster previews. It owns no resources;
// existing unified tasks/journals execute named fief batches and ordinary transfers.
using ModifiedArmy.ForceManagement.Contracts;
using ModifiedArmy.ForceManagement.Services;
using ModifiedArmy.ForceManagement.Models;
using ModifiedArmy.PartyManagement.Finance.Services;
using System;
using System.Collections.Generic;
using System.Linq;
namespace ModifiedArmy.ForceManagement.Models
{
    public sealed class WarRestPolicyModel : IWarRestPolicyModel
    {
        /// <summary>Approves one currently useful batch; arrival must re-evaluate remaining demand.
        /// Missing campaign services and incomplete candidates produce no approval or resource writes.</summary>
        public WarRestDecision Evaluate(WarRestContext context)
        {
            var result = new WarRestDecision { DestinationOptions = context?.DestinationOptions ?? Array.Empty<PartyForceCandidate>(),
                ReasonCode = "NoEligibleFinancialFiefReturn" };
            var party = context?.Party;
            var campaign = TaleWorlds.CampaignSystem.Campaign.Current;
            var wageModel = campaign?.Models?.PartyWageModel;
            if (party?.IsActive != true || party.ActualClan == null || party.MemberRoster == null ||
                wageModel == null || !context.IsOwnerValid || context.IsMilitaryPriority ||
                !ClanFinancialOptimizationCoordinator.CanOperate(party.ActualClan,party,false) || context.Finance?.RequiresOptimization != true) return result;
            int d0=Math.Max(0,(int)context.Finance.RequiredActualSaving), d7=Math.Max(0,(int)context.Finance.RequiredForecastSaving);
            if (d0 == 0 && d7 == 0) return result;
            // Only a coordinator-authorized selection or an existing task may evaluate fiscal routing.
            var task = campaign.GetCampaignBehavior<ModifiedArmy.ForceManagement.Behaviors.AiForcePlanningBehavior>()?.GetTaskForDiagnostics(party);
            bool continuing = task?.Intent == PartyForceIntent.WarRest;
            if (!continuing && !ClanFinancialEvaluationService.IsDailyAuthorized(party.ActualClan)) return result;
            int maximum = continuing ? Math.Max(0, task.RequestedCount-task.Progress) : int.MaxValue;
            if (maximum <= 0) return result;
            foreach (var batch in (context.FiefBatches ?? Array.Empty<WarRestFiefBatchCandidate>()).Where(x=>x != null && x.Troops != null &&
                x.SourceFief?.OwnerClan == party.ActualClan && !string.IsNullOrEmpty(x.BatchId) && x.IsSafe && (long)x.ServiceDays+7>=x.FreeWageDays &&
                (!continuing || task.SourceKind == PartyForceSourceKind.Fief && task.SourceBatchId == x.BatchId))
                .OrderByDescending(x=>x.ServiceDays>=x.FreeWageDays).ThenBy(x=>x.Distance).ThenBy(x=>x.BatchId,StringComparer.Ordinal))
            {
                foreach (var troop in batch.Troops.Where(x=>x.Key!=null && !x.Key.IsHero && x.Value>0)
                    .OrderBy(x=>(decimal)FieldTroopQualityModel.GetTierScore(x.Key)/Math.Max(1,wageModel.GetCharacterWage(x.Key))))
                {
                    var selected=FiscalRosterPreview.Fief(party,batch.BatchId,troop.Key,Math.Min(maximum,troop.Value),d0,d7);
                    if(selected==null)continue;
                    if (!continuing && FiscalRosterPreview.OrderedOrdinary(party).Any(row =>
                        wageModel.GetCharacterWage(row.Character) ==
                        wageModel.GetCharacterWage(troop.Key) &&
                        FiscalRosterPreview.Ordinary(party,row.Character,int.MaxValue,d0,d7) != null)) continue;
                    var approval=new FiefBatchTransferApproval { SourceFief=batch.SourceFief,SourceVillage=batch.SourceVillage,BatchId=batch.BatchId,ApprovedCount=selected.Count };
                    approval.Troops.Troops[troop.Key]=new TroopExchangeAmount {Count=selected.Count,WoundedCount=0};
                    result.CandidateFiefBatches=new[]{approval}; result.ApprovedReturnCount=selected.Count;
                    result.IsApproved=true; result.ReasonCode="FinancialFiefReturnApproved"; return result;
                }
            }
            if(continuing && task.SourceKind!=PartyForceSourceKind.Professional)return result;
            foreach(var option in result.DestinationOptions.Where(x=>x != null && x.IsSafe && x.SourceKind==PartyForceSourceKind.Professional &&
                x.Settlement?.Town?.GarrisonParty?.IsActive==true && (!continuing || x.Settlement==task.TargetSettlement)))
            {
                foreach(var row in FiscalRosterPreview.OrderedOrdinary(party))
                {
                    var selected=FiscalRosterPreview.Ordinary(party,row.Character,Math.Min(maximum,option.AvailableCount),d0,d7,option.Settlement.Town.GarrisonParty);
                    if(selected==null)continue;
                    result.ApprovedRegularDonationCount=selected.Count; result.IsApproved=true;
                    result.DestinationOptions=new[]{option}; result.ReasonCode="FinancialGarrisonTransferApproved"; return result;
                }
            }
            return result;
        }
    }
}
