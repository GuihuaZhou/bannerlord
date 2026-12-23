// Runtime AI application outcome. Native clans retain ownership of influence.
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.SettlementAllocation.Domain
{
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

    internal enum SettlementClaimReason
    {
        Landless,
        Unwilling,
        NoPayablePositiveTier,
        Applied
    }

    internal sealed class SettlementClaimEvaluation
    {
        internal SettlementClaimEvaluation(Clan clan, double willingness, int weight, int cost,
            SettlementClaimReason reason, List<SettlementClaimQuoteAttempt> attempts = null)
        {
            Clan = clan;
            Willingness = willingness;
            Weight = weight;
            Cost = cost;
            Reason = reason;
            QuoteAttempts = Array.AsReadOnly(attempts?.ToArray() ?? Array.Empty<SettlementClaimQuoteAttempt>());
        }

        internal Clan Clan { get; }
        internal double Willingness { get; }
        internal IReadOnlyList<SettlementClaimQuoteAttempt> QuoteAttempts { get; }
        internal int Weight { get; }
        internal int Cost { get; }
        internal SettlementClaimReason Reason { get; }
        internal bool InvalidQuote => QuoteAttempts.Any(attempt => attempt.Result == ClaimQuoteResult.InvalidQuote);
        internal bool ShouldApply => Reason == SettlementClaimReason.Landless || Reason == SettlementClaimReason.Applied;

        /// <summary>Retains self as the target even when a landless claimant has zero vote weight.</summary>
        internal ClanVote ToSelfVote() => new ClanVote(Clan, Clan, Cost, Weight);
    }
}
