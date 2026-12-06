// Runtime AI application outcome. Native clans retain ownership of influence.
using System;
using System.Collections.Generic;
using System.Linq;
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
            SettlementClaimThreshold threshold, int weight, int cost, SettlementClaimReason reason,
            double? investmentLimit, int nominalWeight, List<SettlementClaimQuoteAttempt> attempts = null)
        {
            Clan = clan;
            Value = value;
            Influence = influence;
            Calculating = calculating;
            ThresholdDetails = threshold;
            Weight = weight;
            Cost = cost;
            Reason = reason;
            InvestmentLimit = investmentLimit;
            NominalWeight = nominalWeight;
            QuoteAttempts = Array.AsReadOnly(attempts?.ToArray() ?? Array.Empty<SettlementClaimQuoteAttempt>());
        }

        internal Clan Clan { get; }
        internal SettlementClaimValue Value { get; }
        internal float Influence { get; }
        internal int Calculating { get; }
        internal SettlementClaimThreshold ThresholdDetails { get; }
        internal double? Threshold => ThresholdDetails?.Final;
        internal double? Margin => Value.ClanValue - Threshold;
        internal double? InvestmentLimit { get; }
        internal int NominalWeight { get; }
        internal IReadOnlyList<SettlementClaimQuoteAttempt> QuoteAttempts { get; }
        internal int Weight { get; }
        internal int Cost { get; }
        internal SettlementClaimReason Reason { get; }
        internal bool InvalidQuote => QuoteAttempts.Any(attempt => attempt.Result == ClaimQuoteResult.InvalidQuote);
        internal bool ShouldApply => Reason == SettlementClaimReason.Landless || Reason == SettlementClaimReason.ValueMeetsThreshold;

        /// <summary>Retains self as the target even when a landless claimant has zero vote weight.</summary>
        internal ClanVote ToSelfVote() => new ClanVote(Clan, Clan, Cost, Weight);
    }
}
