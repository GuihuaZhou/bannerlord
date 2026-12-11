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
        internal SettlementClaimEvaluation Evaluate(SettlementClaimantDecision decision, Clan clan, SettlementClaimValue value) =>
            Evaluate(clan, value, clan.Influence, clan.Leader.GetTraitLevel(DefaultTraits.Calculating),
                weight => SettlementVoteQuoteModel.QuoteForCommitment(decision, clan, weight));

        /// <summary>Evaluates explicit inputs with a native or fixture tier quote provider.</summary>
        internal SettlementClaimEvaluation Evaluate(Clan clan, SettlementClaimValue value, float influence, int calculating,
            Func<int, int> quote)
        {
            influence = SettlementClaimValueModel.NonNegativeFinite(influence);
            calculating = Math.Max(-2, Math.Min(2, calculating));
            bool landless = value.Holdings == 0;
            var threshold = CalculateThreshold(value.ExistingHoldingsEconomicValue, value.Holdings, influence, calculating);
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
        internal static SettlementClaimThreshold CalculateThreshold(double economy, int holdings, double influence, int calculating)
        {
            if (economy < 0 || double.IsNaN(economy) || double.IsInfinity(economy) || holdings < 0 ||
                double.IsNaN(influence) || double.IsInfinity(influence))
                throw new ArgumentException("Invalid inputs to the settlement claim threshold.");
            if (holdings == 0)
                return null;

            influence = Math.Max(0, influence);
            var multiplier = holdings switch
            {
                1 => 0.70,
                2 => 0.85,
                3 => 1.00,
                4 => 1.05,
                5 => 1.10,
                _ => 1.15
            };
            return new SettlementClaimThreshold(25 + 300 * (economy / (economy + 3000)),
                1 + 0.2 * (influence / (influence + 500)), 1 + 0.1 * Math.Max(-2, Math.Min(2, calculating)), multiplier);
        }
    }
}
