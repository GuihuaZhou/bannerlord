// AI application policy reads native influence and quotes without spending influence.
using System;
using System.Collections.Generic;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.ClanCooperation.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal sealed class SettlementClaimApplicationModel
    {
        /// <summary>Evaluates willingness and commits to the highest permitted payable tier once.</summary>
        internal SettlementClaimEvaluation Evaluate(SettlementClaimantDecision decision, Clan clan,
            ClanPoliticalPowerSnapshot power)
        {
            double willingness = SettlementClaimWillingnessModel.CalculateClaimWillingness(clan, decision, power);
            return Evaluate(clan, power.GetInputs(clan), willingness,
                weight => SettlementVoteQuoteModel.QuoteForCommitment(decision, clan, weight));
        }

        /// <summary>Affordable tiers constrain actual votes. Landless applicants can stand without a paid ballot.</summary>
        internal SettlementClaimEvaluation Evaluate(Clan clan, ClanPoliticalPower inputs, double willingness,
            Func<int, int> quote)
        {
            if (willingness <= 0)
                return new SettlementClaimEvaluation(clan, 0, 0, 0, SettlementClaimReason.Unwilling);

            double influence = inputs.Influence;
            bool landless = inputs.Holdings == 0;
            double limit = Math.Min(SettlementVoteTierModel.MaxInvestment,
                Math.Max(20, influence * Math.Min(0.5, willingness / 1000)));
            int desired = SettlementVoteTierModel.TierForLimit(limit);
            var attempts = new List<SettlementClaimQuoteAttempt>(desired);
            for (int weight = desired; weight > 0; weight--)
            {
                int cost = quote(weight);
                var result = cost <= 0 ? ClaimQuoteResult.InvalidQuote :
                    cost > influence ? ClaimQuoteResult.Unaffordable : ClaimQuoteResult.Accepted;
                attempts.Add(new SettlementClaimQuoteAttempt(weight, cost, result));
                if (result == ClaimQuoteResult.Accepted)
                    return new SettlementClaimEvaluation(clan, willingness, weight, cost,
                        landless ? SettlementClaimReason.Landless : SettlementClaimReason.Applied, attempts);
            }

            return new SettlementClaimEvaluation(clan, willingness, 0, 0,
                landless ? SettlementClaimReason.Landless : SettlementClaimReason.NoPayablePositiveTier, attempts);
        }
    }
}
