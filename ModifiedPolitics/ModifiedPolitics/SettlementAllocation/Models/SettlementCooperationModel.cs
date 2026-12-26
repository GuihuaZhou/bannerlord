// Fief cooperation owns only calculation-local intentions. Native clans own influence; resolution alone writes resources.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.ClanCooperation.Models;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal sealed class SettlementCooperationModel
    {
        internal const int MaxRounds = 3;
        internal const double SwitchThreshold = 1;

        /// <summary>Shuffles only this round's private ordinary-AI order using an exclusive upper bound.</summary>
        internal static void Shuffle(Clan[] voters, Func<int, int> nextExclusive)
        {
            for (int index = voters.Length - 1; index > 0; index--)
            {
                int other = nextExclusive(index + 1);
                if (other < 0 || other > index) throw new InvalidOperationException("InvalidCooperationShuffleIndex");
                var voter = voters[index]; voters[index] = voters[other]; voters[other] = voter;
            }
        }

        /// <summary>Captures each native input once at formal entry and delegates to the same pure multi-round algorithm.</summary>
        internal static SettlementCooperationResult Run(SettlementClaimantDecision decision, Clan[] voters,
            Clan[] candidates, ClanPoliticalPowerSnapshot power, ClanVote[] seeds,
            Func<int, int> nextExclusive)
        {
            var saturation = candidates.ToDictionary(c => c, c => SettlementFiefSaturationModel.Evaluate(power, c));
            return Run(voters, candidates, seeds, voter =>
            {
                var leader = voter.Leader;
                int authoritarian = leader.GetTraitLevel(DefaultTraits.Authoritarian);
                int oligarchic = leader.GetTraitLevel(DefaultTraits.Oligarchic);
                int egalitarian = leader.GetTraitLevel(DefaultTraits.Egalitarian);
                return new CooperationVoter(power.GetInputs(voter).Influence,
                    leader.GetTraitLevel(DefaultTraits.Generosity), leader.GetTraitLevel(DefaultTraits.Calculating),
                    authoritarian, oligarchic, egalitarian, candidate =>
                    {
                        int relation = Math.Max(-100, Math.Min(100, FactionManager.GetRelationBetweenClans(voter, candidate)));
                        double ideology = ClanCooperationModel.IdeologyFactor(candidate == decision.Kingdom.RulingClan,
                            authoritarian, oligarchic, egalitarian);
                        return new CooperationThreat(power.Relative(voter, candidate), power.Relative(candidate, candidate), relation, ideology);
                    }, weight => SettlementVoteQuoteModel.QuoteForCommitment(decision, voter, weight),
                    candidate => saturation[candidate], power.GetInputs(voter).Holdings == 0);
            }, nextExclusive);
        }

        private sealed class Strategy
        {
            internal ClanVote Vote;
            internal double Utility, Benefit, Limit, PoliticalBenefit, Cost;
            internal SettlementFiefSaturation Saturation;
            internal SettlementVoteProjection Projection;
        }

        // Only candidate membership, tally and the resulting budget can change during the three rounds.
        private sealed class FrozenVoter
        {
            internal readonly CooperationVoter Input;
            internal readonly Dictionary<Clan, double> Threats;
            internal readonly Dictionary<Clan, SettlementFiefSaturation> Saturation;
            internal readonly int[] Quotes = new int[5];
            internal readonly string QuoteText;

            internal FrozenVoter(CooperationVoter input, Clan[] candidates)
            {
                Input = input;
                Threats = candidates.ToDictionary(c => c, c => input.Threat(c).Value);
                Saturation = candidates.ToDictionary(c => c, input.Saturation);
                if (Threats.Values.Any(t => !Finite(t) || t < 0) || Saturation.Values.Any(s => !Finite(s.Adjustment)))
                    throw new InvalidOperationException("InvalidCooperationInputs");
                for (int weight = 1; weight <= 4; weight++) Quotes[weight] = input.Quote(weight);
                QuoteText = string.Join(",", Enumerable.Range(1, 4).Select(w => $"{w}:{Quotes[w]}"));
            }
        }

        /// <summary>Replaces local ballots in shuffled order. Removing a candidate from totals is irreversible.
        /// Fixed ballots are never scheduled. Only surviving candidates and final votes reach resolution.</summary>
        internal static SettlementCooperationResult Run(Clan[] ordinary, Clan[] candidates, ClanVote[] seeds,
            Func<Clan, CooperationVoter> inputs, Func<int, int> nextExclusive)
        {
            if (ordinary.Distinct().Count() != ordinary.Length || candidates.Distinct().Count() != candidates.Length)
                throw new InvalidOperationException("DuplicateCooperationIdentity");
            var targetSet = new HashSet<Clan>(candidates);
            var current = new Dictionary<Clan, ClanVote>();
            foreach (var seed in seeds)
            {
                SettlementVoteTierModel.Investment(seed.VoteWeight);
                if (seed.Voter == null || current.ContainsKey(seed.Voter) ||
                    (seed.VoteWeight > 0 && (!targetSet.Contains(seed.Target) || seed.Influence <= 0)) ||
                    (seed.VoteWeight == 0 && seed.Influence != 0)) throw new InvalidOperationException("InvalidCooperationSeed");
                current.Add(seed.Voter, seed.VoteWeight == 0 ? Abstain(seed.Voter) : seed);
            }
            if (ordinary.Any(voter => !current.ContainsKey(voter))) throw new InvalidOperationException("MissingCooperationSeed");
            if (current.Keys.Any(clan => string.IsNullOrEmpty(clan.StringId)) ||
                current.Keys.Select(clan => clan.StringId).Distinct(StringComparer.Ordinal).Count() != current.Count ||
                candidates.Any(clan => !current.ContainsKey(clan))) throw new InvalidOperationException("InvalidCooperationIdentity");
            var sortedCandidates = candidates.OrderBy(clan => clan.StringId, StringComparer.Ordinal).ToArray();
            var totals = sortedCandidates.ToDictionary(clan => clan, clan => 0);
            foreach (var vote in current.Values.Where(vote => vote.VoteWeight > 0))
                totals[vote.Target] = checked(totals[vote.Target] + vote.VoteWeight);
            var decisions = new List<SettlementCooperation>();
            var rounds = new List<SettlementCooperationRound>();
            int[] Tally() => sortedCandidates.Select(c => totals.TryGetValue(c, out int count) ? count : 0).ToArray();
            SettlementCooperationResult Finish(string reason) => new SettlementCooperationResult(
                current.Values.OrderBy(vote => vote.Voter.StringId, StringComparer.Ordinal), decisions, rounds, reason,
                sortedCandidates, candidates.Where(totals.ContainsKey).ToArray());
            if (candidates.Length == 0) return Finish("NoClaimants");
            if (ordinary.Length == 0) return Finish("NoAdjustableVoters");

            var captured = ordinary.ToDictionary(voter => voter, voter => new FrozenVoter(inputs(voter), sortedCandidates));
            var sortedVoters = ordinary.OrderBy(c => c.StringId, StringComparer.Ordinal).ToArray();
            for (int round = 1; round <= MaxRounds; round++)
            {
                var order = (Clan[])sortedVoters.Clone();
                Shuffle(order, nextExclusive);
                int[] before = Tally();
                int changed = 0;
                for (int index = 0; index < order.Length; index++)
                {
                    var voter = order[index];
                    var data = captured[voter];
                    var old = current[voter];
                    if (old.VoteWeight > 0) totals[old.Target] -= old.VoteWeight;
                    SettlementVoteProjection? self = null;
                    Clan[] revoked = Array.Empty<Clan>();
                    if (totals.TryGetValue(voter, out int external))
                    {
                        if (old.VoteWeight > 0 && old.Target != voter)
                            throw new InvalidOperationException("ApplicantCannotSupportRival");
                        self = new SettlementVoteViabilityModel(round, totals.Values).Project(external + old.VoteWeight);
                        if (data.Input.Landless || self.Value.Allowed)
                        {
                            totals[voter] += old.VoteWeight;
                            decisions.Add(new SettlementCooperation(round, index + 1, old, old, null,
                                0, 0, 0, null, 0, 0, data.Input.Landless ? "LandlessClaim" : "RetainClaim",
                                data.Input.Influence, 0, data.QuoteText, 0, default, self, revoked, 0));
                            continue;
                        }

                        // Revoked supporters wait for their own next turn, including when none remain.
                        totals.Remove(voter);
                        revoked = sortedVoters.Where(other => other != voter && current[other].Target == voter).ToArray();
                        foreach (var other in revoked) current[other] = Abstain(other);
                        changed += revoked.Length;
                    }

                    var step = Cooperate(round, index + 1, old, data, sortedCandidates, totals, self, revoked);
                    current[voter] = step.Vote;
                    if (!Same(old, step.Vote)) changed++;
                    if (step.Vote.VoteWeight > 0)
                        totals[step.Vote.Target] = checked(totals[step.Vote.Target] + step.Vote.VoteWeight);
                    decisions.Add(step);
                }
                rounds.Add(new SettlementCooperationRound(round, order, before, Tally(), changed));
            }
            if (current.Values.Any(vote => vote.VoteWeight > 0 && !totals.ContainsKey(vote.Target)))
                throw new InvalidOperationException("WithdrawnCooperationTarget");
            return Finish("ThreeRounds");
        }

        /// <summary>Recompute the threat baseline among survivors and project each affordable vote independently.
        /// The rank gate filters strategies, never scales their political utility.</summary>
        private static SettlementCooperation Cooperate(int round, int order, ClanVote old, FrozenVoter data,
            Clan[] candidates, Dictionary<Clan, int> totals, SettlementVoteProjection? self, Clan[] revoked)
        {
            var standings = new SettlementVoteViabilityModel(round, totals.Values);
            double maximum = totals.Keys.Select(c => data.Threats[c]).DefaultIfEmpty().Max();
            double stock = data.Input.Influence;
            Strategy best = null, incumbent = null;
            int rejected = 0;
            foreach (var candidate in candidates)
            {
                if (!totals.TryGetValue(candidate, out int existing) || stock <= 0) continue;
                double political = Math.Max(0, maximum - data.Threats[candidate]);
                var saturation = data.Saturation[candidate];
                double benefit = Math.Max(0, political + saturation.Adjustment);
                if (benefit <= 0) continue;
                double limit = InvestmentLimit(stock, benefit, data.Input.Personality);
                int desired = SettlementVoteTierModel.TierForLimit(limit);
                if (desired == 0) continue;
                var payable = PayableTier(desired, stock, w => data.Quotes[w]);
                if (payable.Weight == 0) continue;
                var projection = standings.Project(existing + payable.Weight);
                if (!projection.Allowed) { rejected++; continue; }
                double cost = 20d * payable.Cost / stock;
                double utility = benefit - cost;
                var option = new Strategy
                {
                    Vote = new ClanVote(old.Voter, candidate, payable.Cost, payable.Weight, (float)utility),
                    Utility = utility, Benefit = benefit, Limit = limit, PoliticalBenefit = political,
                    Cost = cost, Saturation = saturation, Projection = projection
                };
                bool prior = Same(old, option.Vote);
                if (prior) incumbent = option;
                if (utility > 0 && (best == null || utility > best.Utility || (prior && utility == best.Utility)))
                    best = option;
            }

            // A disqualified or unprofitable prior ballot has no right to block a positive replacement.
            double oldUtility = incumbent?.Utility ?? 0;
            bool invalid = old.VoteWeight > 0 && (incumbent == null || oldUtility <= 0);
            var selected = best;
            if (best != null && !invalid && best.Utility - oldUtility < SwitchThreshold) selected = incumbent;
            var chosen = selected?.Vote ?? Abstain(old.Voter);
            string reason = best == null ? (data.Quotes.Skip(1).All(q => q <= 0) ? "InvalidQuote" : "NoViableSupport")
                : selected != best ? "BelowSwitchThreshold" : Same(old, chosen) ? "KeepIncumbent" : "CooperationSupport";
            if (self.HasValue) reason = "WithdrawClaim/" + reason;
            return new SettlementCooperation(round, order, old, chosen, best?.Vote,
                oldUtility, best?.Utility ?? 0, best?.Benefit ?? 0, best?.Projection, best?.Cost ?? 0,
                best?.Limit ?? 0, reason, stock, maximum, data.QuoteText, best?.PoliticalBenefit ?? 0,
                best?.Saturation ?? default, self, revoked, rejected);
        }

        private static ClanVote Abstain(Clan voter) => new ClanVote(voter, null, 0, 0);

        private static bool Same(ClanVote first, ClanVote second) => first.Target == second.Target &&
            first.VoteWeight == second.VoteWeight && first.Influence == second.Influence;
        private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);


        /// <summary>Applies the minimum nominal budget at benefit 30, still subject to actual affordability.</summary>
        internal static double InvestmentLimit(double influence, double score, double personality)
        {
            if (!Finite(influence) || !Finite(score) || !Finite(personality) || influence < 0 || score < 0 || personality < 0)
                throw new ArgumentException("InvalidCooperationBudget");
            double raw = influence * Math.Min(0.15, score / 250) * personality;
            return Math.Min(SettlementVoteTierModel.MaxInvestment, score >= 30 ? Math.Max(20, raw) : raw);
        }

        /// <summary>Checks actual quotes only at or below the nominal ceiling, retaining failed attempts.</summary>
        internal static (int Weight, int Cost, bool Invalid, SettlementClaimQuoteAttempt[] Attempts) PayableTier(int desired, double influence, Func<int, int> quote)
        {
            SettlementVoteTierModel.Investment(desired);
            if (!Finite(influence) || influence < 0) throw new ArgumentOutOfRangeException(nameof(influence));
            bool invalid = false;
            var attempts = new List<SettlementClaimQuoteAttempt>();
            for (int weight = desired; weight > 0; weight--)
            {
                int cost = quote(weight);
                attempts.Add(new SettlementClaimQuoteAttempt(weight, cost, cost <= 0 ? ClaimQuoteResult.InvalidQuote :
                    cost > influence ? ClaimQuoteResult.Unaffordable : ClaimQuoteResult.Accepted));
                if (cost <= 0) invalid = true;
                else if (cost <= influence) return (weight, cost, invalid, attempts.ToArray());
            }
            return (0, 0, invalid, attempts.ToArray());
        }
    }
}
