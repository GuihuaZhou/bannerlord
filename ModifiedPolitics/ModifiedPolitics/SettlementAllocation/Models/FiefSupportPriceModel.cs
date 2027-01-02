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
            int wealth = voter.Gold;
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
            trace?.Invoke(CouncilDiagnostics.T("{=MP_QuoteOpening}Recipient {V0}, requested candidate {V1}. Current stance: {V2}; self-claim/abstention baseline before alternatives: {V3}. Native gold {V4}, influence {V5}, spending personality factor {V6}; one through four votes cost {V7}, {V8}, {V9}, {V10} influence. Maximum candidate threat is {V11}. The following alternatives are evaluated without payment; existing agreement rewards are compared separately as whole packages.",
                voter.Name, from.Name, CouncilDiagnostics.OfferChoice(old, candidates.Contains(voter)), baseline,
                wealth, input.Influence, input.Personality, quotes[1], quotes[2], quotes[3], quotes[4], maximum));
            foreach (var other in candidates.Where(c => c != voter && c != from))
            {
                var result = Support(other, 0);
                trace?.Invoke(CouncilDiagnostics.OfferFactors(other, threats[other], saturation[other], maximum, 0, result));
                if (result.Weight > 0) baseline = Math.Max(baseline, result.Utility);
            }
            int amount = Minimum(cap, wealth, baseline, bonus => Support(from, bonus));
            if (trace != null)
            {
                trace(CouncilDiagnostics.T("{=MP_QuoteComparison}After alternatives, the best existing score is {V0}; support must strictly exceed {V1} and permit a payable vote. The minimum-price search covers 0 through {V2} denars. Minimum: {V3}. Samples below explain the same captured factors at distinct amounts; actual submission checks the minimum and then compares whole agreements, without splitting a package reward across fiefs.",
                    baseline, Math.Max(0, baseline), cap, CouncilDiagnostics.OfferMinimumText(amount)));
                // Amounts can serve several diagnostic roles. Render that same calculation once and retain every role label.
                var samples = new List<(int Amount, List<string> Roles)>();
                void Sample(int price, string role)
                {
                    int index = samples.FindIndex(s => s.Amount == price);
                    if (index < 0) samples.Add((price, new List<string> { role }));
                    else samples[index].Roles.Add(role);
                }
                Sample(cap, CouncilDiagnostics.T("{=MP_QuoteSampleCap}search ceiling"));
                if (amount >= 0) Sample(amount, CouncilDiagnostics.T("{=MP_QuoteSampleMinimum}minimum acceptable amount"));
                if (submittedGift.HasValue) Sample(submittedGift.Value, CouncilDiagnostics.T("{=MP_QuoteSampleSubmitted}submitted amount"));
                foreach (var sample in samples)
                {
                    double bonus = CouncilNegotiationModel.Bonus(sample.Amount, wealth, false);
                    trace(CouncilDiagnostics.T("{=MP_QuoteSample}At {V0}, {V1} denars: {V2}", string.Join(", ", sample.Roles), sample.Amount,
                        CouncilDiagnostics.OfferFactors(from, threats[from], saturation[from], maximum, bonus, Support(from, bonus))));
                }
                if (amount < 0) trace(CouncilDiagnostics.T("{=MP_QuoteHigherUnknown}Failure within this range does not prove that every higher offer fails; inspect the vote limits and alternatives above."));
            }
            if (amount < 0) return (-1, null);
            var choice = Support(from, CouncilNegotiationModel.Bonus(amount, wealth, false));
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
