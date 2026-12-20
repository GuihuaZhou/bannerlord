// AI application policy reads native influence and quotes without spending influence.
using System;
using System.Collections.Generic;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal sealed class SettlementClaimApplicationModel
    {
        /// <summary>Evaluates willingness and commits to the highest permitted payable tier once.</summary>
        internal SettlementClaimEvaluation Evaluate(SettlementClaimantDecision decision, Clan clan, SettlementClaimValue value, int adults) =>
            Evaluate(clan, value, clan.Influence, clan.Leader.GetTraitLevel(DefaultTraits.Calculating), adults,
                weight => SettlementVoteQuoteModel.QuoteForCommitment(decision, clan, weight));

        /// <summary>Evaluates explicit inputs with a native or fixture tier quote provider.</summary>
        internal SettlementClaimEvaluation Evaluate(Clan clan, SettlementClaimValue value, float influence, int calculating, int adults,
            Func<int, int> quote)
        {
            influence = SettlementClaimValueModel.NonNegativeFinite(influence);
            calculating = Math.Max(-2, Math.Min(2, calculating));
            bool landless = value.Holdings == 0;
            var threshold = CalculateThreshold(value.ExistingHoldingsEconomicValue, value.Holdings, adults, influence, calculating);
            if (threshold != null && value.ClanValue < threshold.Final)
                return new SettlementClaimEvaluation(clan, value, influence, calculating, threshold, 0, 0,
                    SettlementClaimReason.ValueBelowThreshold, null, 0);

            double limit = landless ? SettlementVoteTierModel.MaxInvestment : Math.Min(SettlementVoteTierModel.MaxInvestment, Math.Max(20, influence * Math.Min(0.5, value.ClanValue / 2000.0)));
            int desired = SettlementVoteTierModel.TierForLimit(limit);
            var attempts = new List<SettlementClaimQuoteAttempt>(desired);
            for (int weight = desired; weight > 0; weight--)
            {
                int cost = quote(weight);
                var result = cost <= 0 ? ClaimQuoteResult.InvalidQuote :
                    cost > influence ? ClaimQuoteResult.Unaffordable : ClaimQuoteResult.Accepted;
                attempts.Add(new SettlementClaimQuoteAttempt(weight, cost, result));
                if (result == ClaimQuoteResult.Accepted)
                    return new SettlementClaimEvaluation(clan, value, influence, calculating, threshold, weight, cost,
                        landless ? SettlementClaimReason.Landless : SettlementClaimReason.ValueMeetsThreshold, limit, desired, attempts);
            }

            return new SettlementClaimEvaluation(clan, value, influence, calculating, threshold, 0, 0,
                landless ? SettlementClaimReason.Landless : SettlementClaimReason.NoPayablePositiveTier, limit, desired, attempts);
        }

        /// <summary>Computes the held-land threshold in double precision. Landless clans bypass it.</summary>
        internal static SettlementClaimThreshold CalculateThreshold(double economy, int holdings, int adults, double influence, int calculating)
        {
            if (economy < 0 || double.IsNaN(economy) || double.IsInfinity(economy) || holdings < 0 ||
                adults < 0 || double.IsNaN(influence) || double.IsInfinity(influence))
                throw new ArgumentException("Invalid inputs to the settlement claim threshold.");
            if (holdings == 0)
                return null;

            influence = Math.Max(0, influence);
            int effectiveAdults = Math.Max(2, adults);
            double perAdultEconomy = economy / effectiveAdults;
            double density = 2d * holdings / effectiveAdults;
            double valueThreshold = 25 + 300 * perAdultEconomy / (perAdultEconomy + 600);
            double countThreshold = 25 + 300 * density / (density + 6);
            return new SettlementClaimThreshold(adults, effectiveAdults, holdings, economy, perAdultEconomy, density,
                valueThreshold, countThreshold, 1 + 0.2 * (influence / (influence + 500)),
                1 + 0.1 * Math.Max(-2, Math.Min(2, calculating)));
        }
    }
}
