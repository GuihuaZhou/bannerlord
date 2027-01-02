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
    /// <summary>Session-local access to paused kingdom ballots; the iterator remains the sole tally owner.</summary>
    internal sealed class KingdomCooperationControl
    {
        internal Func<SettlementCooperationResult> Snapshot;
        internal Func<ClanVote, bool> Replace;
        internal Func<bool> Withdraw;
        internal Func<ClanVote, bool> ApplyAgreement;
        internal Func<Clan, ClanVote> Negotiated;
        // Completed recommendations constrain recipients, while bidders may still submit offers.
        internal Func<Clan, bool> CanNegotiate;
        internal Func<ClanVote, bool> AcceptNegotiatedVote;
    }

    internal readonly struct SettlementVoteProjection
    {
        internal SettlementVoteProjection(int votes, int rank, int gap, int limit)
        {
            Votes = votes;
            Rank = rank;
            Gap = gap;
            Limit = limit;
        }

        internal int Votes { get; }
        internal int Rank { get; }
        internal int Gap { get; }
        internal int Limit { get; }
        internal bool Allowed => Votes > 0 && Rank <= 4 && Gap <= Limit;
    }

    internal sealed class SettlementCooperationModel
    {
        internal sealed class Standings
        {
            // Only four distinct higher scores matter. Rank 5 represents fifth or worse.
            private readonly int[] _leaders = new int[4];
            private readonly int _round;

            /// <summary>Build once after removing the old ballot. Tied camps occupy a single rank.</summary>
            internal Standings(int round, IEnumerable<int> totals)
            {
                if (round < 1 || round > 3) throw new ArgumentOutOfRangeException(nameof(round));
                _round = round;
                foreach (int score in totals)
                {
                    if (score < 0) throw new InvalidOperationException("NegativeCooperationTally");
                    int next = score;
                    for (int i = 0; i < _leaders.Length && next > 0; i++)
                    {
                        if (next == _leaders[i]) break;
                        if (next > _leaders[i]) (next, _leaders[i]) = (_leaders[i], next);
                    }
                }
            }

            /// <summary>The target's old tally cannot outrank its own projection after a positive addition.</summary>
            internal SettlementVoteProjection Project(int projectedVotes)
            {
                int rank = 1;
                foreach (int score in _leaders)
                    if (score > projectedVotes) rank++;
                int gap = Math.Max(0, _leaders[0] - projectedVotes);
                int basis = rank switch
                {
                    2 => _round == 1 ? 3 : 2,
                    3 => _round == 3 ? 1 : 2,
                    4 => _round == 1 ? 1 : 0,
                    _ => 0
                };
                int limit = rank == 5 ? -1 : rank == 1 ? 0 : basis + projectedVotes / 4;
                return new SettlementVoteProjection(projectedVotes, rank, gap, limit);
            }
        }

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
            Func<int, int> nextExclusive, HashSet<Clan> nominees = null, IReadOnlyDictionary<Clan, Clan> restricted = null)
        {
            return RunKingdom(voters, candidates, seeds, Capture(decision, candidates, power), nextExclusive, nominees, restricted);
        }

        /// <summary>Use the same native political, saturation and influence inputs in both voting stages.</summary>
        internal static Func<Clan, CooperationVoter> Capture(SettlementClaimantDecision decision,
            Clan[] candidates, ClanPoliticalPowerSnapshot power)
        {
            var saturation = candidates.ToDictionary(c => c, c => SettlementInterestModel.EvaluateSaturation(power, c));
            return voter =>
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
                    }, weight => SettlementVoteCostModel.QuoteForCommitment(decision, voter, weight),
                    candidate => saturation[candidate], power.GetInputs(voter).Holdings == 0);
            };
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
            Func<Clan, CooperationVoter> inputs, Func<int, int> nextExclusive) =>
            RunKingdom(ordinary, candidates, seeds, inputs, nextExclusive, null);

        /// <summary>Nominees can withdraw but never enter cooperation. Revoke even fixed supporters on withdrawal.</summary>
        internal static SettlementCooperationResult RunKingdom(Clan[] ordinary, Clan[] candidates, ClanVote[] seeds,
            Func<Clan, CooperationVoter> inputs, Func<int, int> nextExclusive, HashSet<Clan> nominees,
            IReadOnlyDictionary<Clan, Clan> restricted = null)
        {
            SettlementCooperationResult result = null;
            foreach (var ignored in RunKingdomRounds(ordinary, candidates, seeds, inputs, nextExclusive, nominees, restricted,
                value => result = value)) { }
            return result ?? throw new InvalidOperationException("MissingCooperationResult");
        }

        /// <summary>Expose completed round snapshots without changing the calculation or committing campaign state.</summary>
        internal static IEnumerable<SettlementCooperationResult> RunKingdomRounds(Clan[] ordinary, Clan[] candidates, ClanVote[] seeds,
            Func<Clan, CooperationVoter> inputs, Func<int, int> nextExclusive, HashSet<Clan> nominees,
            IReadOnlyDictionary<Clan, Clan> restricted, Action<SettlementCooperationResult> complete)
            => RunKingdomCore(ordinary, candidates, seeds, inputs, nextExclusive, nominees, restricted, complete, null, null);

        /// <summary>Expose an opening and each completed AI round while retaining temporary ballots in this iterator.</summary>
        internal static IEnumerable<SettlementCooperationResult> RunKingdomInteractiveRounds(Clan[] ordinary, Clan[] candidates, ClanVote[] seeds,
            Func<Clan, CooperationVoter> inputs, Func<int, int> nextExclusive, HashSet<Clan> nominees,
            IReadOnlyDictionary<Clan, Clan> restricted, Action<SettlementCooperationResult> complete,
            Clan player, KingdomCooperationControl control) =>
            RunKingdomCore(ordinary, candidates, seeds, inputs, nextExclusive, nominees, restricted, complete, player, control);

        /// <summary>Keep native cooperation rules while exposing phase-specific money proposals at round boundaries.</summary>
        internal static IEnumerable<SettlementCooperationResult> RunKingdomNegotiatedRounds(Clan[] ordinary, Clan[] candidates, ClanVote[] seeds,
            Func<Clan, CooperationVoter> inputs, Func<int, int> nextExclusive, HashSet<Clan> nominees,
            IReadOnlyDictionary<Clan, Clan> restricted, Action<SettlementCooperationResult> complete,
            Clan player, KingdomCooperationControl control) =>
            RunKingdomCore(ordinary, candidates, seeds, inputs, nextExclusive, nominees, restricted, complete, player, control);

        private static IEnumerable<SettlementCooperationResult> RunKingdomCore(Clan[] ordinary, Clan[] candidates, ClanVote[] seeds,
            Func<Clan, CooperationVoter> inputs, Func<int, int> nextExclusive, HashSet<Clan> nominees,
            IReadOnlyDictionary<Clan, Clan> restricted, Action<SettlementCooperationResult> complete,
            Clan player, KingdomCooperationControl control)
        {
            if (ordinary.Distinct().Count() != ordinary.Length || candidates.Distinct().Count() != candidates.Length)
                throw new InvalidOperationException("DuplicateCooperationIdentity");
            var targetSet = new HashSet<Clan>(candidates);
            var current = new Dictionary<Clan, ClanVote>();
            foreach (var seed in seeds)
            {
                SettlementVoteCostModel.Investment(seed.VoteWeight);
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
            if (control != null)
            {
                if (player != null && (!current.ContainsKey(player) || ordinary.Contains(player)))
                    throw new InvalidOperationException("InvalidInteractivePlayer");
                control.Snapshot = () => Finish("RoundBoundary");
                control.ApplyAgreement = vote =>
                {
                    if (vote?.Voter == null || control.CanNegotiate?.Invoke(vote.Voter) == false || control.AcceptNegotiatedVote?.Invoke(vote) == false) return false;
                    if (vote?.Target == null || vote.VoteWeight <= 0 || vote.Influence <= 0 ||
                        !current.ContainsKey(vote.Voter) || !totals.ContainsKey(vote.Target)) return false;
                    var old = current[vote.Voter];
                    if (old.VoteWeight > 0 && totals.ContainsKey(old.Target)) totals[old.Target] -= old.VoteWeight;
                    if (vote.Target != vote.Voter && totals.ContainsKey(vote.Voter))
                    {
                        totals.Remove(vote.Voter);
                        foreach (var other in current.Keys.Where(c => c != vote.Voter && current[c].Target == vote.Voter).ToArray())
                            current[other] = Abstain(other);
                    }
                    current[vote.Voter] = vote;
                    totals[vote.Target] = checked(totals[vote.Target] + vote.VoteWeight);
                    return true;
                };
                control.Replace = vote =>
                {
                    if (vote == null || vote.Voter != player || vote.VoteWeight < 0 || vote.VoteWeight > 4 ||
                        (vote.VoteWeight == 0 && (vote.Target != null || vote.Influence != 0)) ||
                        (vote.VoteWeight > 0 && (vote.Target == null || !totals.ContainsKey(vote.Target) || vote.Influence <= 0)) ||
                        (totals.ContainsKey(player) && vote.Target != player)) return false;
                    var old = current[player];
                    if (old.VoteWeight > 0) totals[old.Target] -= old.VoteWeight;
                    current[player] = vote;
                    if (vote.VoteWeight > 0) totals[vote.Target] = checked(totals[vote.Target] + vote.VoteWeight);
                    return true;
                };
                control.Withdraw = () =>
                {
                    if (!totals.ContainsKey(player)) return false;
                    totals.Remove(player);
                    foreach (var voter in current.Keys.Where(c => current[c].Target == player).ToArray())
                        current[voter] = Abstain(voter);
                    current[player] = Abstain(player);
                    return true;
                };
                yield return Finish("Opening");
            }
            if (totals.Count == 0) { complete(Finish("NoClaimants")); yield break; }
            if (totals.Count == 1) { complete(Finish("SoleCandidate")); yield break; }
            if (ordinary.Length == 0) { complete(Finish("NoAdjustableVoters")); yield break; }

            var captured = ordinary.Where(c => nominees?.Contains(c) != true)
                .ToDictionary(voter => voter, voter => new FrozenVoter(inputs(voter), sortedCandidates));
            var nominated = ordinary.Where(c => nominees?.Contains(c) == true).ToDictionary(c => c, inputs);
            var sortedVoters = ordinary.OrderBy(c => c.StringId, StringComparer.Ordinal).ToArray();
            for (int round = 1; round <= MaxRounds; round++)
            {
                if (control?.Negotiated != null)
                    foreach (var voter in current.Keys.ToArray())
                    {
                        var commitment = control.Negotiated(voter);
                        if (commitment != null) control.ApplyAgreement(commitment);
                    }
                var order = (Clan[])sortedVoters.Clone();
                Shuffle(order, nextExclusive);
                int[] before = Tally();
                int changed = 0;
                // Complete the withdrawal and its replacement ballot, then freeze all surviving commitments.
                int index = 0;
                for (; index < order.Length && totals.Count > 1; index++)
                {
                    var voter = order[index];
                    if (control?.Negotiated?.Invoke(voter) != null) continue;
                    bool nominee = nominees?.Contains(voter) == true;
                    if (nominee && !totals.ContainsKey(voter)) continue;
                    Clan required = null;
                    if (restricted != null && restricted.TryGetValue(voter, out required) && !totals.ContainsKey(required))
                        continue; // Withdrawal already revoked all ballots for this nominee.
                    var data = nominee ? null : captured[voter];
                    var input = nominee ? nominated[voter] : data.Input;
                    var old = current[voter];
                    if (old.VoteWeight > 0) totals[old.Target] -= old.VoteWeight;
                    SettlementVoteProjection? self = null;
                    Clan[] revoked = Array.Empty<Clan>();
                    if (totals.TryGetValue(voter, out int external))
                    {
                        if (old.VoteWeight > 0 && old.Target != voter)
                            throw new InvalidOperationException("ApplicantCannotSupportRival");
                        self = new Standings(round, totals.Values).Project(external + old.VoteWeight);
                        if (input.Landless || self.Value.Allowed)
                        {
                            totals[voter] += old.VoteWeight;
                            decisions.Add(new SettlementCooperation(round, index + 1, old, old, null,
                                0, 0, 0, null, 0, 0, input.Landless ? "LandlessClaim" : "RetainClaim",
                                input.Influence, 0, data?.QuoteText ?? "", 0, default, self, revoked, 0));
                            continue;
                        }

                        // Revoked supporters wait for their own next turn, including when none remain.
                        totals.Remove(voter);
                        revoked = current.Keys.Where(other => other != voter && current[other].Target == voter)
                            .OrderBy(c => c.StringId, StringComparer.Ordinal).ToArray();
                        foreach (var other in revoked) current[other] = Abstain(other);
                        changed += revoked.Length;
                        if (nominee)
                        {
                            var abstain = Abstain(voter);
                            current[voter] = abstain;
                            changed++;
                            decisions.Add(new SettlementCooperation(round, index + 1, old, abstain, null,
                                0, 0, 0, null, 0, 0, "BlocWithdrawal", input.Influence, 0, "",
                                0, default, self, revoked, 0));
                            continue;
                        }
                    }

                    var step = Cooperate(round, index + 1, old, data, sortedCandidates, totals, self, revoked, required);
                    current[voter] = step.Vote;
                    if (!Same(old, step.Vote)) changed++;
                    if (step.Vote.VoteWeight > 0)
                        totals[step.Vote.Target] = checked(totals[step.Vote.Target] + step.Vote.VoteWeight);
                    decisions.Add(step);
                }
                rounds.Add(new SettlementCooperationRound(round, order.Take(index).ToArray(), before, Tally(), changed));
                yield return Finish("RoundBoundary");
                if (totals.Count <= 1) break;
            }
            if (current.Values.Any(vote => vote.VoteWeight > 0 && !totals.ContainsKey(vote.Target)))
                throw new InvalidOperationException("WithdrawnCooperationTarget");
            complete(Finish(totals.Count == 0 ? "NoClaimants" : totals.Count == 1 ? "SoleCandidate" : "ThreeRounds"));
        }

        /// <summary>Recompute the threat baseline among survivors and project each affordable vote independently.
        /// The rank gate filters strategies, never scales their political utility.</summary>
        private static SettlementCooperation Cooperate(int round, int order, ClanVote old, FrozenVoter data,
            Clan[] candidates, Dictionary<Clan, int> totals, SettlementVoteProjection? self, Clan[] revoked, Clan required)
        {
            var standings = new Standings(round, totals.Values);
            double maximum = totals.Keys.Select(c => data.Threats[c]).DefaultIfEmpty().Max();
            double stock = data.Input.Influence;
            Strategy best = null, incumbent = null;
            int rejected = 0;
            foreach (var candidate in candidates)
            {
                if (!totals.TryGetValue(candidate, out int existing) || stock <= 0) continue;
                var saturation = data.Saturation[candidate];
                var result = SettlementInterestModel.EvaluateSupport(data.Input, maximum, data.Threats[candidate],
                    saturation, 0, weight => data.Quotes[weight]);
                if (result.Weight == 0) continue;
                var projection = standings.Project(existing + result.Weight);
                if (!projection.Allowed) { rejected++; continue; }
                double utility = result.Utility;
                var option = new Strategy
                {
                    Vote = new ClanVote(old.Voter, candidate, result.Price, result.Weight, (float)utility),
                    Utility = utility, Benefit = result.Benefit, Limit = result.Limit, PoliticalBenefit = result.Political,
                    Cost = result.Cost, Saturation = saturation, Projection = projection
                };
                bool prior = Same(old, option.Vote);
                if (prior) incumbent = option;
                // An equally good outside option rules out voluntary bloc support, independent of iteration order.
                bool preferTie = required == null ? prior : candidate != required && best?.Vote.Target == required;
                if (utility > 0 && (best == null || utility > best.Utility || (preferTie && utility == best.Utility)))
                    best = option;
            }

            // A disqualified or unprofitable prior ballot has no right to block a positive replacement.
            double oldUtility = incumbent?.Utility ?? 0;
            bool invalid = old.VoteWeight > 0 && (incumbent == null || oldUtility <= 0);
            var selected = best;
            if (best != null && !invalid && best.Utility - oldUtility < SwitchThreshold) selected = incumbent;
            bool outside = required != null && best != null && best.Vote.Target != required;
            if (outside) selected = null;
            var chosen = selected?.Vote ?? Abstain(old.Voter);
            string reason = best == null ? (data.Quotes.Skip(1).All(q => q <= 0) ? "InvalidQuote" : "NoViableSupport")
                : outside ? "BlocOutside" : selected != best ? "BelowSwitchThreshold"
                : Same(old, chosen) ? "KeepIncumbent" : required != null ? "BlocSupport" : "CooperationSupport";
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
    }
}
