// Fief-only pricing adapter. Native APIs price old tiers; the service alone spends clan influence.
using System;
using System.Collections.Generic;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal static class SettlementVoteCostModel
    {
        internal const int MaxWeight = 4;
        internal const int NormalInvestment = 100;
        internal const int MaxInvestment = 150;

        /// <summary>Returns standard political investment, independently of actual discounted payment.</summary>
        internal static int Investment(int weight) => weight switch
        {
            0 => 0, 1 => 20, 2 => 60, 3 => 100, 4 => 150,
            _ => throw new ArgumentOutOfRangeException(nameof(weight))
        };

        /// <summary>Chooses only tiers within a finite nominal budget; discounts cannot raise this ceiling.</summary>
        internal static int TierForLimit(double limit)
        {
            if (double.IsNaN(limit) || double.IsInfinity(limit))
                throw new ArgumentOutOfRangeException(nameof(limit));
            return limit >= 150 ? 4 : limit >= 100 ? 3 : limit >= 60 ? 2 : limit >= 20 ? 1 : 0;
        }

        /// <summary>Maps one real ballot to one defined native supporter, never to an undefined enum.</summary>
        internal static Supporter.SupportWeights ToNativeCompatibilityWeight(int weight) => weight switch
        {
            0 => Supporter.SupportWeights.StayNeutral,
            1 => Supporter.SupportWeights.SlightlyFavor,
            2 => Supporter.SupportWeights.StronglyFavor,
            3 => Supporter.SupportWeights.FullyPush,
            4 => Supporter.SupportWeights.FullyPush,
            _ => throw new ArgumentOutOfRangeException(nameof(weight))
        };

        /// <summary>Chooses the player's fixed self intent from actual prices, without an AI nominal budget or writes.</summary>
        internal static ClanVote HighestPayablePlayerVote(Clan player, double stock, Func<int, int> quote)
        {
            var paid = PayableTier(MaxWeight, stock, quote);
            return new ClanVote(player, paid.Weight > 0 ? player : null, paid.Cost, paid.Weight);
        }

        /// <summary>Quotes a commitment without mutating the voter or decision.</summary>
        internal static int QuoteForCommitment(SettlementClaimantDecision decision, Clan voter, int weight)
        {
            try
            {
                return weight == MaxWeight ? Fourth(voter) :
                    decision.GetInfluenceCostOfSupport(voter, ToNativeCompatibilityWeight(weight));
            }
            catch (InvalidOperationException)
            {
                // An unavailable estimate cannot authorize a ballot. Settlement still requires a fresh valid quote.
                return -1;
            }
        }

        /// <summary>Requotes at settlement; fourth-tier payment must never use the native three-tier adapter.</summary>
        internal static int QuoteForSettlement(SettlementClaimantDecision decision, DecisionOutcome outcome, Clan voter, int weight) =>
            weight == 4 ? Fourth(voter) : decision.GetInfluenceCost(outcome, voter,
                ToNativeCompatibilityWeight(weight));

        /// <summary>Uses only the native three-tier price to infer royalty discounts; fourth tier is never a factor quote.</summary>
        internal static int QuoteRoyalFactor(SettlementClaimantDecision decision, Clan ruler)
        {
            int quote = decision.GetInfluenceCostOfSupport(ruler, Supporter.SupportWeights.FullyPush);
            if (quote <= 0 || quote > NormalInvestment)
                throw new InvalidOperationException("InvalidRoyalFactorQuote");
            return quote;
        }

        private static int Fourth(Clan voter) => PriceFourth(voter.Leader.GetPerkValue(DefaultPerks.Charm.FlexibleEthics)
            ? DefaultPerks.Charm.FlexibleEthics.PrimaryBonus : 0f);

        /// <summary>Matches native float multiplication and truncation, without intermediate rounded quotes.</summary>
        internal static int PriceFourth(float bonus)
        {
            float raw = Investment(4) * (1f + bonus);
            if (float.IsNaN(raw) || float.IsInfinity(raw) || raw < 1 || raw >= int.MaxValue)
                throw new InvalidOperationException("InvalidFourthTierQuote");
            return (int)raw;
        }

        /// <summary>Only claim diagnostics need a list of attempts. Cooperating voters need the outcome and last price.</summary>
        internal static (int Weight, int Cost, bool Invalid, SupportFailure Failure, int LastPrice) PayableTier(
            int desired, double influence, Func<int, int> quote, List<SettlementClaimQuoteAttempt> attempts = null)
        {
            Investment(desired);
            if (double.IsNaN(influence) || double.IsInfinity(influence) || influence < 0) throw new ArgumentOutOfRangeException(nameof(influence));
            bool invalid = false;
            int lastPrice = 0;
            for (int weight = desired; weight > 0; weight--)
            {
                int cost = quote(weight);
                lastPrice = cost;
                attempts?.Add(new SettlementClaimQuoteAttempt(weight, cost, cost <= 0 ? ClaimQuoteResult.InvalidQuote :
                    cost > influence ? ClaimQuoteResult.Unaffordable : ClaimQuoteResult.Accepted));
                if (cost <= 0) invalid = true;
                else if (cost <= influence) return (weight, cost, invalid, SupportFailure.None, cost);
            }
            var failure = influence <= 0 ? SupportFailure.NoInfluence : desired == 0 ? SupportFailure.LowInterest :
                invalid ? SupportFailure.InvalidQuote : SupportFailure.Unaffordable;
            return (0, 0, invalid, failure, lastPrice);
        }
    }
}
