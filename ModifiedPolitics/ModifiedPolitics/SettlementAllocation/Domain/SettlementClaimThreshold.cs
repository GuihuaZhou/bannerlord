// Immutable threshold and quote details from a single application evaluation.
namespace ModifiedPolitics.SettlementAllocation.Domain
{
    internal sealed class SettlementClaimThreshold
    {
        internal SettlementClaimThreshold(double basis, double influence, double calculating, double holdings)
        {
            Base = basis;
            InfluenceMultiplier = influence;
            CalculatingMultiplier = calculating;
            HoldingsMultiplier = holdings;
        }

        internal double Base { get; }
        internal double InfluenceMultiplier { get; }
        internal double CalculatingMultiplier { get; }
        internal double HoldingsMultiplier { get; }
        internal double BeforeHoldings => Base * InfluenceMultiplier * CalculatingMultiplier;
        internal double Final => BeforeHoldings * HoldingsMultiplier;
    }

    internal enum ClaimQuoteResult { InvalidQuote, Unaffordable, Accepted }

    internal readonly struct SettlementClaimQuoteAttempt
    {
        internal SettlementClaimQuoteAttempt(int weight, int cost, ClaimQuoteResult result)
        {
            Weight = weight;
            Cost = cost;
            Result = result;
        }

        internal int Weight { get; }
        internal int Cost { get; }
        internal ClaimQuoteResult Result { get; }
    }
}
