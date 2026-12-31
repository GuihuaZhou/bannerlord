// Fief support pricing is read-only. The campaign owns claims, ballots and gold.
// Evaluate the same opening choices as the council without running a round or drawing random numbers.
using System;
using System.Linq;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal static class FiefSupportPriceModel
    {
        /// <summary>Find the least whole-denar offer beating abstention, self-interest and every unpaid alternative.
        /// Influence costs can jump when the voter moves up a tier, so only search within fixed tiers.</summary>
        internal static int Minimum(int cap, int wealth, double baseline, Func<double, SettlementSupport> evaluate)
        {
            if (cap < 0 || double.IsNaN(baseline)) return -1;
            SettlementSupport At(int amount) => evaluate(CouncilNegotiationModel.Bonus(amount, wealth, false));
            bool Wins(int amount)
            {
                var choice = At(amount);
                return choice.Weight > 0 && choice.Utility > Math.Max(0, baseline);
            }
            int start = 0;
            while (true)
            {
                if (Wins(start)) return start;
                if (start == cap) return -1;
                int tier = SettlementVoteCostModel.TierForLimit(At(start).Limit);
                int end = cap;
                if (SettlementVoteCostModel.TierForLimit(At(cap).Limit) != tier)
                    end = First(start, cap, n => SettlementVoteCostModel.TierForLimit(At(n).Limit) > tier) - 1;
                if (Wins(end)) return First(start, end, Wins);
                if (end == cap) return -1;
                start = end + 1;
            }
        }

        private static int First(int low, int high, Func<int, bool> matches)
        {
            while (low < high)
            {
                int middle = low + (high - low) / 2;
                if (matches(middle)) high = middle;
                else low = middle + 1;
            }
            return low;
        }

        /// <summary>Price a single pending settlement against a fixed set of eligible bloc members.
        /// Signed support removes an applicant from the pool before later negotiations.</summary>
        internal static (int Amount, ClanVote Vote) Quote(SettlementClaimantDecision decision, Clan target,
            Clan[] roster, Func<Clan, ClanVote> pledged)
        {
            var model = new SettlementAllocationModel();
            var player = Clan.PlayerClan;
            var voters = model.GetEligibleVoters(decision).Distinct().ToArray();
            var eligible = model.GetEligibleClans(decision).Intersect(roster).ToArray();
            if (!eligible.Contains(player) || !voters.Contains(target) || !roster.Contains(target) ||
                target == player || pledged(target) != null) return (-1, null);

            var power = model.CapturePower(decision, voters);
            var claims = eligible.Where(c => c != player && pledged(c) == null)
                .ToDictionary(c => c, c => SettlementInterestModel.EvaluateClaim(decision, c, power));
            var candidates = eligible.Where(c => c == player || claims.TryGetValue(c, out var claim) && claim.ShouldApply).ToArray();
            var input = SettlementCooperationModel.Capture(decision, candidates, power)(target);
            var threats = candidates.ToDictionary(c => c, c => input.Threat(c).Value);
            double max = threats.Values.Max();
            var quotes = new int[SettlementVoteCostModel.MaxWeight + 1];
            for (int i = 1; i < quotes.Length; i++) quotes[i] = input.Quote(i);
            SettlementSupport Evaluate(Clan candidate, double bonus) =>
                SettlementInterestModel.EvaluateSupport(input, max, threats[candidate], input.Saturation(candidate),
                    bonus, weight => quotes[weight]);

            double baseline = 0;
            if (candidates.Contains(target))
            {
                int Total(Clan c) => c == player ? roster.Sum(v => pledged(v)?.VoteWeight ?? 0) : claims[c].Weight;
                var self = claims[target];
                baseline = SettlementInterestModel.EvaluateSelf(self.Willingness, input.Influence,
                    self.Weight, candidates.Max(Total)).Score -
                    SettlementInterestModel.InfluenceCost(self.Weight > 0 ? self.Cost : 0, input.Influence);
            }
            foreach (var candidate in candidates.Where(c => c != target && c != player))
            {
                var alternative = Evaluate(candidate, 0);
                if (alternative.Weight > 0) baseline = Math.Max(baseline, alternative.Utility);
            }
            int wealth = target.Gold;
            int cap = CouncilNegotiationModel.Budget(
                SettlementInterestModel.CalculateClaimWillingness(player, decision, power), player.Gold);
            int amount = Minimum(cap, wealth, baseline, bonus => Evaluate(player, bonus));
            if (amount < 0) return (-1, null);
            var support = Evaluate(player, CouncilNegotiationModel.Bonus(amount, wealth, false));
            return (amount, new ClanVote(target, player, support.Price, support.Weight, (float)support.Utility));
        }
    }
}
