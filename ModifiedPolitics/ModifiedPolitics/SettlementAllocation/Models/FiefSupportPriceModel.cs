// Fief support pricing is read-only. The campaign owns claims, ballots and gold.
// Evaluate the same opening choices as the council without running a round or drawing random numbers.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal static class FiefSupportPriceModel
    {
        /// <summary>Shared AI/UI opportunity quote against a live ballot. Rewards from existing agreements are
        /// compared by the whole-package selector, so they are excluded from this support-action cost.</summary>
        internal static (int Amount, ClanVote Vote) QuoteState(Clan from, Clan voter, Clan[] candidates,
            ClanVote[] votes, CooperationVoter input, double selfWillingness, int cap, int? submittedGift = null, Action<string> trace = null)
        {
            if (from == voter || !candidates.Contains(from) || input == null || candidates.Length == 0)
            { trace?.Invoke(CouncilDiagnostics.OfferReason("IneligibleOrAlreadyPledged")); return (-1, null); }
            var quotes = Enumerable.Range(0, 5).Select(w => w == 0 ? 0 : input.Quote(w)).ToArray();
            // Capture game-dependent factors once regardless of logging. All diagnostic samples reuse these values.
            var threats = candidates.ToDictionary(c => c, input.Threat);
            var saturation = candidates.ToDictionary(c => c, input.Saturation);
            double maximum = threats.Values.Max(t => t.Value);
            var evaluated = new Dictionary<(Clan, double), SettlementSupport>();
            SettlementSupport Support(Clan c, double bonus)
            {
                if (!evaluated.TryGetValue((c, bonus), out var result))
                {
                    result = SettlementInterestModel.EvaluateSupport(input, maximum, threats[c].Value, saturation[c], bonus, weight => quotes[weight]);
                    evaluated.Add((c, bonus), result);
                }
                return result;
            }
            var old = votes.SingleOrDefault(v => v.Voter == voter);
            double baseline = 0;
            if (candidates.Contains(voter))
            {
                int Total(Clan c) => votes.Where(v => v.Target == c).Sum(v => v.VoteWeight);
                baseline = SettlementInterestModel.EvaluateSelf(selfWillingness, input.Influence,
                    Total(voter), candidates.Max(Total)).Score -
                    SettlementInterestModel.InfluenceCost(old?.Influence ?? 0, input.Influence);
            }
            trace?.Invoke(CouncilDiagnostics.T("{=MP_QuoteBaseline}The current stance is {V0}. Before comparing alternatives, the self-claim score after influence cost is {V1}; a non-applicant starts from abstention at zero. This opportunity-cost assessment excludes rewards from existing agreements, which are compared separately as complete packages.",
                CouncilDiagnostics.OfferChoice(old, candidates.Contains(voter)), baseline));
            trace?.Invoke(CouncilDiagnostics.OfferIncumbent(CouncilDiagnostics.T("{=MP_QuoteOpportunity}the starting opportunity-cost baseline"), baseline, quotes, input.Personality));
            foreach (var other in candidates.Where(c => c != voter && c != from))
            {
                var result = Support(other, 0);
                trace?.Invoke(CouncilDiagnostics.OfferAlternative(other, result));
                trace?.Invoke(CouncilDiagnostics.OfferFactors(other, threats[other], saturation[other], maximum, 0, result));
                if (result.Weight > 0) baseline = Math.Max(baseline, result.Utility);
            }
            int amount = Minimum(cap, voter.Gold, baseline, bonus => Support(from, bonus));
            if (trace != null)
            {
                var atCap = Support(from, CouncilNegotiationModel.Bonus(cap, voter.Gold, false));
                trace(CouncilDiagnostics.T("{=MP_QuoteContext}The recipient is {V0}; the requested candidate is {V1}. Maximum threat is {V2}; the requested candidate's threat is {V3}. The search covers zero through {V4} denars.", voter.Name, from.Name, maximum, threats[from].Value, cap));
                trace(CouncilDiagnostics.OfferFactors(from, threats[from], saturation[from], maximum, CouncilNegotiationModel.Bonus(cap, voter.Gold, false), atCap));
                trace(CouncilDiagnostics.OfferCalculation(true, 0, cap, voter.Gold, input.Influence, baseline,
                    CouncilNegotiationModel.Bonus(cap, voter.Gold, false), atCap, amount));
                if (amount >= 0) trace(CouncilDiagnostics.OfferMinimumScore(amount,
                    CouncilNegotiationModel.Bonus(amount, voter.Gold, false), Support(from, CouncilNegotiationModel.Bonus(amount, voter.Gold, false))));
                if (submittedGift.HasValue)
                {
                    double bonus = CouncilNegotiationModel.Bonus(submittedGift.Value, voter.Gold, false);
                    var submitted = Support(from, bonus);
                    trace(CouncilDiagnostics.OfferSubmittedScore(submittedGift.Value, baseline, bonus, submitted));
                    trace(CouncilDiagnostics.OfferFactors(from, threats[from], saturation[from], maximum, bonus, submitted));
                }
                if (amount < 0) trace(CouncilDiagnostics.T("{=MP_QuoteBoundedFailure}No acceptable price was found within this search range. This does not prove that every higher offer would be rejected. Check the influence tiers, alternatives and score at the search limit above."));
            }
            if (amount < 0) return (-1, null);
            var choice = Support(from, CouncilNegotiationModel.Bonus(amount, voter.Gold, false));
            return (amount, new ClanVote(voter, from, choice.Price, choice.Weight, (float)choice.Utility));
        }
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
            => QuoteDetailed(decision, target, roster, pledged, null, null);

        /// <summary>Capture pricing inputs without changing the quote or campaign state.</summary>
        internal static (int Amount, ClanVote Vote) QuoteDetailed(SettlementClaimantDecision decision, Clan target,
            Clan[] roster, Func<Clan, ClanVote> pledged, int? submittedGift, Action<string> trace)
        {
            using var timing = CouncilActionDiagnostics.Measure(CouncilWork.Quote);
            var model = new SettlementAllocationModel();
            var player = Clan.PlayerClan;
            var voters = model.GetEligibleVoters(decision).Distinct().ToArray();
            var eligible = model.GetEligibleClans(decision).Intersect(roster).ToArray();
            if (!eligible.Contains(player) || !voters.Contains(target) || !roster.Contains(target) ||
                target == player || pledged(target) != null) { trace?.Invoke(CouncilDiagnostics.OfferReason("IneligibleOrAlreadyPledged")); return (-1, null); }

            var power = model.CapturePower(decision, voters);
            var claims = eligible.Where(c => c != player && pledged(c) == null)
                .ToDictionary(c => c, c => SettlementInterestModel.EvaluateClaim(decision, c, power));
            var candidates = eligible.Where(c => c == player || claims.TryGetValue(c, out var claim) && claim.ShouldApply).ToArray();
            var input = SettlementCooperationModel.Capture(decision, candidates, power)(target);
            var opening = roster.Select(c => c == player ? SettlementVoteCostModel.HighestPayablePlayerVote(player,
                player.Influence, weight => SettlementVoteCostModel.QuoteForCommitment(decision, player, weight)) :
                candidates.Contains(c) && claims.TryGetValue(c, out var openingClaim) ? openingClaim.ToSelfVote() : new ClanVote(c, null, 0, 0)).ToArray();
            double willingness = SettlementInterestModel.CalculateClaimWillingness(player, decision, power);
            int budget = CouncilNegotiationModel.Budget(willingness, player.Gold);
            int cap = Math.Max(budget, submittedGift ?? Math.Max(0, player.Gold));
            trace?.Invoke(CouncilDiagnostics.T("{=MP_QuoteBudget}The automatic bidding budget remaining is {V0} denars. This voluntary player offer is assessed over a range of {V1} denars; the submitted amount is {V2}. Existing promises are still checked before signing.",
                budget, cap, submittedGift?.ToString() ?? CouncilDiagnostics.T("{=MP_QuoteBundle}one whole package, not allocated per fief")));
            return QuoteState(player, target, candidates, opening, input,
                claims.TryGetValue(target, out var targetClaim) ? targetClaim.Willingness : 0, cap, submittedGift, trace);
        }
    }
}
