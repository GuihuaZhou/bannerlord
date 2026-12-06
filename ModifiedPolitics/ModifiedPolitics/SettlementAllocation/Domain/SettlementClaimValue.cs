// Runtime claim values derived from native settlement and ownership data.
namespace ModifiedPolitics.SettlementAllocation.Domain
{
    internal sealed class SettlementClaimValue
    {
        internal SettlementClaimValue(float economicValue, float cultureMultiplier, float distanceMultiplier,
            float? travelDays, int holdings, int reachableHoldings, float clanValue, double existingHoldingsEconomicValue)
        {
            EconomicValue = economicValue;
            ExistingHoldingsEconomicValue = existingHoldingsEconomicValue;
            CultureMultiplier = cultureMultiplier;
            DistanceMultiplier = distanceMultiplier;
            TravelDays = travelDays;
            Holdings = holdings;
            ReachableHoldings = reachableHoldings;
            ClanValue = clanValue;
        }

        internal double ExistingHoldingsEconomicValue { get; }
        internal float EconomicValue { get; }
        internal float CultureMultiplier { get; }
        internal float DistanceMultiplier { get; }
        internal float? TravelDays { get; }
        internal int Holdings { get; }
        internal int ReachableHoldings { get; }
        internal float ClanValue { get; }
    }
}
