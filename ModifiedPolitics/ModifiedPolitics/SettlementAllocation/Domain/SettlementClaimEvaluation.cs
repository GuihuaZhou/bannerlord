// Runtime AI application outcome. Native clans retain ownership of influence.
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.SettlementAllocation.Domain
{
    internal enum SettlementClaimReason
    {
        Landless,
        ValueBelowThreshold,
        NoPayablePositiveTier,
        ValueMeetsThreshold
    }

    internal sealed class SettlementClaimEvaluation
    {
        internal SettlementClaimEvaluation(Clan clan, SettlementClaimValue value, float influence, int calculating,
            float? threshold, int weight, int cost, SettlementClaimReason reason, bool invalidQuote)
        {
            Clan = clan;
            Value = value;
            Influence = influence;
            Calculating = calculating;
            Threshold = threshold;
            Weight = weight;
            Cost = cost;
            Reason = reason;
            InvalidQuote = invalidQuote;
        }

        internal Clan Clan { get; }
        internal SettlementClaimValue Value { get; }
        internal float Influence { get; }
        internal int Calculating { get; }
        internal float? Threshold { get; }
        internal int Weight { get; }
        internal int Cost { get; }
        internal SettlementClaimReason Reason { get; }
        internal bool InvalidQuote { get; }
        internal bool ShouldApply => Reason == SettlementClaimReason.Landless || Reason == SettlementClaimReason.ValueMeetsThreshold;

        /// <summary>Retains self as the target even when a landless claimant has zero vote weight.</summary>
        internal ClanVote ToSelfVote() => new ClanVote(Clan, Clan, Cost, Weight);
    }
}
