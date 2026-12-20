// Immutable threshold and quote details from a single application evaluation.
namespace ModifiedPolitics.SettlementAllocation.Domain
{
    internal sealed class SettlementClaimThreshold
    {
        internal SettlementClaimThreshold(int adults, int effectiveAdults, int holdings, double economy,
            double perAdultEconomy, double density, double valueThreshold, double countThreshold,
            double influence, double calculating)
        {
            Adults = adults; EffectiveAdults = effectiveAdults; Holdings = holdings; ExistingEconomy = economy;
            PerAdultEconomy = perAdultEconomy; FiefDensity = density; ValueThreshold = valueThreshold;
            CountThreshold = countThreshold;
            SelectedThreshold = System.Math.Max(valueThreshold, countThreshold);
            SelectedSource = valueThreshold > countThreshold ? "Value" : countThreshold > valueThreshold ? "Count" : "Equal";
            InfluenceMultiplier = influence;
            CalculatingMultiplier = calculating;
        }
        internal int Adults { get; }
        internal int EffectiveAdults { get; }
        internal int Holdings { get; }
        internal double ExistingEconomy { get; }
        internal double PerAdultEconomy { get; }
        internal double FiefDensity { get; }
        internal double ValueThreshold { get; }
        internal double CountThreshold { get; }
        internal double SelectedThreshold { get; }
        internal string SelectedSource { get; }
        internal double InfluenceMultiplier { get; }
        internal double CalculatingMultiplier { get; }
        internal double Final => SelectedThreshold * InfluenceMultiplier * CalculatingMultiplier;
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
