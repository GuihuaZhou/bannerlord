// Runtime claim values derived from native settlement and ownership data.
namespace ModifiedPolitics.SettlementAllocation.Domain
{
    internal sealed class SettlementClaimValue
    {
        internal SettlementClaimValue(float economicValue, float cultureMultiplier, float distanceMultiplier,
            float? travelDays, int holdings, int reachableHoldings, float clanValue)
        {
            EconomicValue = economicValue;
            CultureMultiplier = cultureMultiplier;
            DistanceMultiplier = distanceMultiplier;
            TravelDays = travelDays;
            Holdings = holdings;
            ReachableHoldings = reachableHoldings;
            ClanValue = clanValue;
        }

        internal float EconomicValue { get; }
        internal float CultureMultiplier { get; }
        internal float DistanceMultiplier { get; }
        internal float? TravelDays { get; }
        internal int Holdings { get; }
        internal int ReachableHoldings { get; }
        internal float ClanValue { get; }
    }
}
