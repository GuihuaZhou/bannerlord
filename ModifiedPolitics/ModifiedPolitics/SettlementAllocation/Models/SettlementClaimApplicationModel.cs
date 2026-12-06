// AI application policy reads native influence and quotes without spending influence.
using System;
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
                weight => decision.GetInfluenceCostOfSupport(clan, SettlementResolutionModel.Weight(weight)));

        /// <summary>Evaluates explicit inputs with a native or fixture tier quote provider.</summary>
        internal SettlementClaimEvaluation Evaluate(Clan clan, SettlementClaimValue value, float influence, int calculating,
            Func<int, int> quote)
        {
            influence = SettlementClaimValueModel.NonNegativeFinite(influence);
            calculating = Math.Max(-2, Math.Min(2, calculating));
            bool landless = value.Holdings == 0;
            float? threshold = landless ? (float?)null : 100f + 500f * (influence / (influence + 500f)) + 50f * calculating;
            if (threshold.HasValue && value.ClanValue < threshold.Value)
                return new SettlementClaimEvaluation(clan, value, influence, calculating, threshold, 0, 0,
                    SettlementClaimReason.ValueBelowThreshold, false);

            double limit = landless ? 100 : Math.Min(100, Math.Max(20, influence * Math.Min(0.5, value.ClanValue / 2000.0)));
            int desired = limit >= 100 ? 3 : limit >= 60 ? 2 : 1;
            bool invalidQuote = false;
            for (int weight = desired; weight > 0; weight--)
            {
                int cost = quote(weight);
                if (cost <= 0)
                    invalidQuote = true;
                else if (cost <= influence)
                    return new SettlementClaimEvaluation(clan, value, influence, calculating, threshold, weight, cost,
                        landless ? SettlementClaimReason.Landless : SettlementClaimReason.ValueMeetsThreshold, invalidQuote);
            }

            return new SettlementClaimEvaluation(clan, value, influence, calculating, threshold, 0, 0,
                landless ? SettlementClaimReason.Landless : SettlementClaimReason.NoPayablePositiveTier, invalidQuote);
        }
    }
}
