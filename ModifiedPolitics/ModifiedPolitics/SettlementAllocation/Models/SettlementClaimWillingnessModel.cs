// AI fief claims use the election snapshot. Only the final score leaves this policy.
// No campaign writes, influence quotes or persisted state belong to valuation.
using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using ModifiedPolitics.ClanCooperation.Models;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal static class SettlementClaimWillingnessModel
    {
        /// <summary>Zero declines the claim. A positive score values self-support and royal acquisition alike.</summary>
        internal static double CalculateClaimWillingness(Clan clan, SettlementClaimantDecision decision,
            ClanPoliticalPowerSnapshot power)
        {
            float value = CalculateSettlementValueForClan(decision.Settlement, clan, (float)power.TargetEconomy);
            return Score(value, power.GetInputs(clan), power.CurrentFiefsPerAdult,
                clan.Leader.GetTraitLevel(DefaultTraits.Calculating), clan == decision.Kingdom.RulingClan);
        }

        /// <summary>Applies culture and proximity to the cached economic value. Holdings totals belong to the power snapshot.</summary>
        private static float CalculateSettlementValueForClan(Settlement settlement, Clan clan, float economicValue)
        {
            var campaign = Campaign.Current;
            var seen = new HashSet<Settlement>();
            int reachable = 0;
            float nearest = float.PositiveInfinity;
            float second = float.PositiveInfinity;
            foreach (var owned in clan.Settlements)
            {
                if (owned == null || owned == settlement || owned.OwnerClan != clan || !owned.IsFortification || !seen.Add(owned))
                    continue;

                float distance = campaign.Models.MapDistanceModel.GetDistance(owned, settlement, false, false, MobileParty.NavigationType.All);
                if (float.IsNaN(distance) || float.IsInfinity(distance) || distance < 0f || distance >= Campaign.MapDiagonal)
                    continue;

                reachable++;
                if (distance < nearest)
                {
                    second = nearest;
                    nearest = distance;
                }
                else if (distance < second)
                    second = distance;
            }

            float speed = campaign.EstimatedAverageLordPartySpeed;
            float? days = null;
            if (reachable > 0 && speed > 0f && !float.IsInfinity(speed))
            {
                double distance = reachable == 1 ? nearest : ((double)nearest + second) / 2;
                double travel = distance / ((double)speed * CampaignTime.HoursInDay);
                if (travel <= float.MaxValue)
                    days = (float)travel;
            }

            float proximity = days.HasValue ? 1f + 0.3f * Math.Max(0f, 1f - days.Value) : 1f;
            float culture = settlement.Culture != null && settlement.Culture == clan.Culture ? 1.2f : 1f;
            return SettlementClaimValueModel.NonNegativeFinite(economicValue * culture * proximity);
        }

        /// <summary>Scores one snapshot without reading or mutating live campaign state.</summary>
        private static double Score(double value, ClanPoliticalPower clan,
            double kingdomFiefsPerAdult, int calculating, bool ruler)
        {
            if (!Valid(value) || !Valid(kingdomFiefsPerAdult) || !Valid(clan.Economy) ||
                !Valid(clan.Influence) || clan.Holdings < 0 || clan.Adults < 0)
                throw new ArgumentException("Invalid settlement willingness inputs.");

            if (value == 0) return 0;
            double scale = ruler ? 1.0 : 0.75;
            if (clan.Holdings == 0) return value * scale;

            int adults = Math.Max(2, clan.Adults);
            double wealth = clan.Economy / adults;
            double density = 2d * clan.Holdings / adults;
            double relative = density / Math.Max(1, 2 * kingdomFiefsPerAdult);

            // Preserve the early-game curves. Rich estates and excessive land counts
            // must still deter new claims after the original curves have flattened.
            double byValue = Math.Max(25 + 300 * wealth / (wealth + 600),
                Math.Min(wealth, Math.Max(0, 2 * wealth - 300)));
            double byCount = Math.Max(25 + 300 * density / (density + 6), 125 * relative * relative);
            double threshold = Math.Max(byValue, byCount)
                * (1 + 0.2 * (clan.Influence / (clan.Influence + 500)))
                * (1 + 0.1 * Math.Max(-2, Math.Min(2, calculating)));
            if (value <= threshold) return 0;

            double ratio = threshold / value;
            return value * (1 - ratio * ratio) * scale;
        }

        private static bool Valid(double value) => value >= 0 && !double.IsInfinity(value);
    }
}
