// Financial fief-return policy. The historical WarRest contract is retained
// for save compatibility, but approval is now driven only by unified wage
// pressure and real service batches, never war disposition or a daily quota.
using ModifiedArmy.ForceManagement.Contracts;
using ModifiedArmy.PartyManagement.Finance.Models;
using ModifiedArmy.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace ModifiedArmy.ForceManagement.Models
{
    public sealed class WarRestPolicyModel : IWarRestPolicyModel
    {
        public WarRestDecision Evaluate(WarRestContext context)
        {
            var result = new WarRestDecision
            {
                DestinationOptions = context?.DestinationOptions ??
                    Array.Empty<PartyForceCandidate>()
            };
            string rejection = GetRejection(context);
            if (rejection != null)
            {
                result.ReasonCode = rejection;
                return result;
            }

            int actualNeed = Math.Max(0,
                (int)(context.Finance?.RequiredActualSaving ?? 0));
            int forecastNeed = Math.Max(0,
                (int)(context.Finance?.RequiredForecastSaving ?? 0));
            var approvals = new List<FiefBatchTransferApproval>();
            foreach (WarRestFiefBatchCandidate batch in context.FiefBatches
                .Where(item => item?.IsSafe == true &&
                    item.AvailableCount > 0 && item.SourceFief != null &&
                    item.ServiceDays + 7 >= item.FreeWageDays)
                .OrderByDescending(item => item.ServiceDays >= item.FreeWageDays)
                .ThenByDescending(item => item.ServiceDays)
                .ThenBy(item => item.Distance)
                .ThenBy(item => item.BatchId, StringComparer.Ordinal))
            {
                bool chargedNow = batch.ServiceDays >= batch.FreeWageDays;
                FiefBatchTransferApproval approval = BuildApproval(batch,
                    actualNeed, forecastNeed, chargedNow, context.Party);
                if (approval.ApprovedCount <= 0) continue;
                approvals.Add(approval);
                int approximate = ApproximateWage(approval.Troops.Troops,
                    context.Party);
                if (chargedNow) actualNeed = Math.Max(0, actualNeed - approximate);
                forecastNeed = Math.Max(0, forecastNeed - approximate);
                if (actualNeed <= 0 && forecastNeed <= 0) break;
            }
            result.CandidateFiefBatches = approvals;
            result.ApprovedReturnCount = approvals.Sum(item => item.ApprovedCount);
            if (actualNeed > 0 && context.IsAtFormalWar)
            {
                PartyForceCandidate destination = result.DestinationOptions
                    .Where(item => item?.IsSafe == true &&
                        item.SourceKind == PartyForceSourceKind.Professional &&
                        item.AvailableCount > 0)
                    .OrderByDescending(item => item.Score).FirstOrDefault();
                int regulars = context.Party.MemberRoster.TotalRegulars;
                float average = regulars <= 0 ? 0f :
                    context.Party.TotalWage / (float)regulars;
                float multiplier = NewPartyWageModel
                    .GetWarWageMultiplier(context.Party);
                float savingPerTroop = multiplier <= 1f ? 0f :
                    average * (multiplier - 1f) / multiplier;
                if (destination != null && savingPerTroop > 0f)
                    result.ApprovedRegularDonationCount = Math.Min(
                        destination.AvailableCount,
                        Math.Max(1, (int)Math.Ceiling(
                            actualNeed / savingPerTroop)));
            }
            result.IsApproved = result.ApprovedReturnCount > 0;
            result.IsApproved = result.IsApproved ||
                result.ApprovedRegularDonationCount > 0;
            result.ReasonCode = result.IsApproved
                ? "FinancialFiefReturnApproved"
                : "NoEligibleFinancialFiefReturn";
            return result;
        }

        private static string GetRejection(WarRestContext context)
        {
            if (context?.Party?.IsActive != true) return "InvalidParty";
            if (!context.IsOwnerValid || context.Party.ActualClan == null)
                return "InvalidOwner";
            if (context.IsMilitaryPriority || context.Party.Army != null ||
                context.Party.MapEvent != null || context.Party.TargetParty != null ||
                context.Party.ShortTermTargetParty != null)
                return "HigherPriorityMilitaryTask";
            if (context.Finance?.RequiresOptimization != true)
                return "NoUnifiedWagePressure";
            return null;
        }

        private static FiefBatchTransferApproval BuildApproval(
            WarRestFiefBatchCandidate batch, int actualNeed, int forecastNeed,
            bool chargedNow, TaleWorlds.CampaignSystem.Party.MobileParty party)
        {
            var result = new FiefBatchTransferApproval
            {
                SourceFief = batch.SourceFief,
                SourceVillage = batch.SourceVillage,
                BatchId = batch.BatchId
            };
            int remainingNeed = Math.Max(forecastNeed,
                chargedNow ? actualNeed : 0);
            foreach (var pair in (batch.Troops ??
                new Dictionary<CharacterObject, int>())
                .Where(item => item.Key != null && item.Value > 0)
                .OrderBy(item => FieldTroopQualityModel.GetTierScore(item.Key) /
                    Math.Max(1f, GetUnitWage(item.Key, party)))
                .ThenBy(item => item.Key.StringId, StringComparer.Ordinal))
            {
                float unit = Math.Max(1f, GetUnitWage(pair.Key, party));
                int wanted = remainingNeed <= 0 ? 0 : Math.Min(pair.Value,
                    Math.Max(1, (int)Math.Ceiling(remainingNeed / unit)));
                if (wanted <= 0) continue;
                result.Troops.Troops[pair.Key] = new TroopExchangeAmount
                {
                    Count = wanted,
                    WoundedCount = 0
                };
                remainingNeed -= (int)Math.Ceiling(unit * wanted);
                if (remainingNeed <= 0) break;
            }
            result.ApprovedCount = result.Troops.TotalCount;
            return result;
        }

        private static int ApproximateWage(
            IReadOnlyDictionary<CharacterObject, TroopExchangeAmount> troops,
            TaleWorlds.CampaignSystem.Party.MobileParty party) => troops.Sum(pair =>
                (int)Math.Ceiling(GetUnitWage(pair.Key, party) *
                    Math.Max(0, pair.Value?.Count ?? 0)));

        private static float GetUnitWage(CharacterObject troop,
            TaleWorlds.CampaignSystem.Party.MobileParty party) =>
            Campaign.Current.Models.PartyWageModel.GetCharacterWage(troop) *
            NewPartyWageModel.GetWarWageMultiplier(party);
    }
}
