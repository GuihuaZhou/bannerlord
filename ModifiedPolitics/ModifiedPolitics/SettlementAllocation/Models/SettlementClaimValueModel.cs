// Claim valuation reads native settlements and clan ownership during election preparation.
using System;
using System.Collections.Generic;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal sealed class SettlementClaimValueModel
    {
        /// <summary>Values a bound village using its native industry and raid state.</summary>
        internal float CalculateVillageEconomicValue(Village village)
        {
            var type = village.VillageType;
            float production = 1f;
            if (type != null)
            {
                if (type == DefaultVillageTypes.WheatFarm)
                    production = 1.3f;
                else if (type == DefaultVillageTypes.EuropeHorseRanch ||
                    type == DefaultVillageTypes.BattanianHorseRanch ||
                    type == DefaultVillageTypes.SturgianHorseRanch ||
                    type == DefaultVillageTypes.VlandianHorseRanch ||
                    type == DefaultVillageTypes.SteppeHorseRanch ||
                    type == DefaultVillageTypes.DesertHorseRanch)
                    production = 1.5f;
            }

            float state;
            switch (village.VillageState)
            {
                case Village.VillageStates.Looted:
                    state = 0.8f;
                    break;
                case Village.VillageStates.BeingRaided:
                    state = 0.85f;
                    break;
                default:
                    float health = Math.Min(1f, NonNegativeFinite(village.Settlement.SettlementHitPoints));
                    state = 0.8f + (0.667f + 0.333f * health) * 0.2f;
                    break;
            }

            return (10f + 0.025f * NonNegativeFinite(village.Hearth)) * production * state;
        }

        /// <summary>Computes the shared economic value once per prepared election.</summary>
        internal float CalculateSettlementEconomicValue(Settlement settlement)
        {
            if (settlement == null || !(settlement.IsTown || settlement.IsCastle) || settlement.Town == null)
                throw new ArgumentException("A town or castle is required.", nameof(settlement));

            float total = (settlement.IsCastle ? 25f : 100f) + 0.1f * NonNegativeFinite(settlement.Town.Prosperity);
            var seen = new HashSet<Village>();
            foreach (var village in settlement.BoundVillages)
                if (seen.Add(village))
                    total += CalculateVillageEconomicValue(village);

            return NonNegativeFinite(total * (settlement.IsCastle ? 0.5f : settlement.HasPort ? 1.3f : 1f));
        }

        /// <summary>Applies culture and proximity using the same holdings that define landlessness.</summary>
        internal SettlementClaimValue CalculateSettlementValueForClan(Settlement settlement, Clan clan, float economicValue, Func<Settlement, float> evaluateEconomy)
        {
            var campaign = Campaign.Current;
            int holdings = 0;
            double holdingsEconomy = 0;
            var seen = new HashSet<Settlement>();
            int reachable = 0;
            float nearest = float.PositiveInfinity;
            float second = float.PositiveInfinity;
            foreach (var owned in clan.Settlements)
            {
                if (owned == null || owned == settlement || owned.OwnerClan != clan || !owned.IsFortification || !seen.Add(owned))
                    continue;

                holdings++;
                holdingsEconomy += evaluateEconomy(owned);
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
            return new SettlementClaimValue(economicValue, culture, proximity, days, holdings, reachable,
                NonNegativeFinite(economicValue * culture * proximity), holdingsEconomy);
        }

        /// <summary>Rejects invalid numeric inputs through the existing preparation failure path.</summary>
        internal static float NonNegativeFinite(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new InvalidOperationException("A settlement claim input or result is not finite.");
            return Math.Max(0f, value);
        }
    }
}
