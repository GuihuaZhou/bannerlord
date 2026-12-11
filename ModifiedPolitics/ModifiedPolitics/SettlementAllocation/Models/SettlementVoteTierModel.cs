// Fief vote tiers own nominal investment; native supporters remain a three-tier compatibility view.
using System;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal static class SettlementVoteTierModel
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
    }
}
