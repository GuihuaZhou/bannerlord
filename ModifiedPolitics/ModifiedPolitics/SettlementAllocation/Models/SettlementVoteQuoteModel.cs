// Fief-only pricing adapter. Native APIs price old tiers; the service alone spends clan influence.
using System;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal static class SettlementVoteQuoteModel
    {
        /// <summary>Chooses the player's fixed self intent from actual prices, without an AI nominal budget or writes.</summary>
        internal static ClanVote HighestPayablePlayerVote(Clan player, double stock, Func<int, int> quote)
        {
            if (double.IsNaN(stock) || double.IsInfinity(stock)) throw new ArgumentOutOfRangeException(nameof(stock));
            for (int weight = SettlementVoteTierModel.MaxWeight; weight > 0; weight--)
            {
                int price = quote(weight);
                if (price > 0 && price <= stock) return new ClanVote(player, player, price, weight);
            }
            return new ClanVote(player, null, 0, 0);
        }

        /// <summary>Quotes a commitment without mutating the voter or decision.</summary>
        internal static int QuoteForCommitment(SettlementClaimantDecision decision, Clan voter, int weight)
        {
            if (weight != 4)
                return decision.GetInfluenceCostOfSupport(voter, SettlementVoteTierModel.ToNativeCompatibilityWeight(weight));
            try { return Fourth(voter); }
            catch (InvalidOperationException) { return -1; }
        }

        /// <summary>Requotes at settlement; fourth-tier payment must never use the native three-tier adapter.</summary>
        internal static int QuoteForSettlement(SettlementClaimantDecision decision, DecisionOutcome outcome, Clan voter, int weight) =>
            weight == 4 ? Fourth(voter) : decision.GetInfluenceCost(outcome, voter,
                SettlementVoteTierModel.ToNativeCompatibilityWeight(weight));

        /// <summary>Uses only the native three-tier price to infer royalty discounts; fourth tier is never a factor quote.</summary>
        internal static int QuoteRoyalFactor(SettlementClaimantDecision decision, Clan ruler)
        {
            int quote = decision.GetInfluenceCostOfSupport(ruler, Supporter.SupportWeights.FullyPush);
            if (quote <= 0 || quote > SettlementVoteTierModel.NormalInvestment)
                throw new InvalidOperationException("InvalidRoyalFactorQuote");
            return quote;
        }

        private static int Fourth(Clan voter) => PriceFourth(voter.Leader.GetPerkValue(DefaultPerks.Charm.FlexibleEthics)
            ? DefaultPerks.Charm.FlexibleEthics.PrimaryBonus : 0f);

        /// <summary>Matches native float multiplication and truncation, without intermediate rounded quotes.</summary>
        internal static int PriceFourth(float bonus)
        {
            float raw = SettlementVoteTierModel.Investment(4) * (1f + bonus);
            if (float.IsNaN(raw) || float.IsInfinity(raw) || raw < 1 || raw >= int.MaxValue)
                throw new InvalidOperationException("InvalidFourthTierQuote");
            return (int)raw;
        }
    }
}
