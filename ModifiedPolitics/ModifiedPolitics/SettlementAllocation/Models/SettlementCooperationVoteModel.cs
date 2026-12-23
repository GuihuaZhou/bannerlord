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
    internal sealed class SettlementCooperationVoteModel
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
            IReadOnlyDictionary<Clan, SettlementClaimEvaluation> applications, Func<int, int> nextExclusive)
        {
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
                    }, weight => SettlementVoteQuoteModel.QuoteForCommitment(decision, voter, weight), candidate =>
                    {
                        double kingdom = power.KingdomProjectedAdultsPerFief();
                        double relative = ClanPoliticalPowerSnapshot.RelativeCapacity(power.ProjectedAdultsPerFief(candidate), kingdom);
                        return ClanPoliticalPowerSnapshot.CooperationCapacityAdjustment(relative);
                    },
                    applications.TryGetValue(voter, out var application) ? application.Willingness : 0);
            }, nextExclusive);
        }

        private sealed class Strategy
        {
            internal ClanVote Vote;
            internal double Benefit, Limit, PoliticalBenefit, CapacityAdjustment;
        }

        /// <summary>Replaces one local ballot per turn, excluding its old weight before comparing all strategies.</summary>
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
                current.Add(seed.Voter, seed.VoteWeight == 0 ? new ClanVote(seed.Voter, null, 0, 0) : seed);
            }
            if (ordinary.Any(voter => !current.ContainsKey(voter))) throw new InvalidOperationException("MissingCooperationSeed");
            if (current.Keys.Any(clan => string.IsNullOrEmpty(clan.StringId)) ||
                current.Keys.Select(clan => clan.StringId).Distinct(StringComparer.Ordinal).Count() != current.Count ||
                candidates.Any(clan => !current.ContainsKey(clan))) throw new InvalidOperationException("InvalidCooperationIdentity");
            var sortedCandidates = candidates.OrderBy(clan => clan.StringId, StringComparer.Ordinal).ToArray();
            var totals = sortedCandidates.ToDictionary(clan => clan, clan => 0);
            foreach (var vote in current.Values.Where(vote => vote.VoteWeight > 0))
                totals[vote.Target] = checked(totals[vote.Target] + vote.VoteWeight);
            var decisions = new List<SettlementCooperationVote>();
            var rounds = new List<SettlementCooperationRound>();
            SettlementCooperationResult Finish(string reason) => new SettlementCooperationResult(
                current.Values.OrderBy(vote => vote.Voter.StringId, StringComparer.Ordinal), decisions, rounds, reason);
            if (candidates.Length == 0) return Finish("NoClaimants");
            if (ordinary.Length == 0) return Finish("NoAdjustableVoters");

            // Every cost/threat/strategy is frozen before the first shuffle; no campaign reads inside a turn.
            var captured = ordinary.ToDictionary(voter => voter, inputs);
            var choices = new Dictionary<Clan, Strategy[]>();
            var quoteSnapshots = new Dictionary<Clan, int[]>();
            var maxThreats = new Dictionary<Clan, double>();
            foreach (var voter in ordinary)
            {
                var input = captured[voter];
                var threats = sortedCandidates.Select(input.Threat).ToArray();
                if (threats.Any(threat => !Finite(threat.Value) || threat.Value < 0)) throw new InvalidOperationException("InvalidCooperationThreat");
                double maxThreat = threats.Max(threat => threat.Value);
                int[] quotes = new int[5];
                for (int weight = 1; weight <= 4; weight++) quotes[weight] = input.Quote(weight);
                quoteSnapshots.Add(voter, quotes);
                maxThreats.Add(voter, maxThreat);
                var initial = current[voter];
                var options = new List<Strategy>();
                for (int index = 0; index < sortedCandidates.Length; index++)
                {
                    var candidate = sortedCandidates[index];
                    double political = candidate == voter ? input.ClaimWillingness : Math.Max(0, maxThreat - threats[index].Value);
                    double adjustment = candidate == voter ? 0 : input.CapacityAdjustment(candidate);
                    if (!Finite(adjustment)) throw new InvalidOperationException("InvalidCooperationCapacityAdjustment");
                    double benefit = candidate == voter ? political : Math.Max(0, political + adjustment);
                    double limit = candidate == voter ? SettlementVoteTierModel.Investment(initial.Target == voter ? initial.VoteWeight : 0)
                        : InvestmentLimit(input.Influence, benefit, input.Personality);
                    int desired = SettlementVoteTierModel.TierForLimit(limit);
                    var payable = PayableTier(desired, input.Influence, weight => quotes[weight]);
                    if (input.Influence > 0 && benefit > 0 && payable.Weight > 0)
                        options.Add(new Strategy { Vote = new ClanVote(voter, candidate, payable.Cost, payable.Weight), Benefit = benefit,
                            Limit = limit, PoliticalBenefit = political, CapacityAdjustment = adjustment });
                }
                // Preserve a valid lower incumbent as an additional strategy, never inflate its original self budget.
                if (initial.VoteWeight > 0 && input.Influence >= initial.Influence && quotes[initial.VoteWeight] == initial.Influence &&
                    options.All(option => !Same(option.Vote, initial)))
                {
                    int index = Array.IndexOf(sortedCandidates, initial.Target);
                    double political = initial.Target == voter ? input.ClaimWillingness : Math.Max(0, maxThreat - threats[index].Value);
                    double adjustment = initial.Target == voter ? 0 : input.CapacityAdjustment(initial.Target);
                    double benefit = initial.Target == voter ? political : Math.Max(0, political + adjustment);
                    options.Add(new Strategy { Vote = initial, Benefit = benefit, Limit = SettlementVoteTierModel.Investment(initial.VoteWeight),
                        PoliticalBenefit = political, CapacityAdjustment = adjustment });
                }
                choices.Add(voter, options.ToArray());
            }
            var seen = new HashSet<string>(StringComparer.Ordinal) { State(current.Values) };
            for (int round = 1; round <= MaxRounds; round++)
            {
                var order = ordinary.OrderBy(clan => clan.StringId, StringComparer.Ordinal).ToArray();
                Shuffle(order, nextExclusive);
                int[] before = sortedCandidates.Select(clan => totals[clan]).ToArray();
                int changed = 0;
                for (int index = 0; index < order.Length; index++)
                {
                    var voter = order[index]; var old = current[voter]; var input = captured[voter];
                    if (old.VoteWeight > 0) totals[old.Target] -= old.VoteWeight;
                    int maximum = totals.Values.DefaultIfEmpty().Max();
                    if (totals.Values.Any(value => value < 0)) throw new InvalidOperationException("NegativeCooperationTally");
                    var incumbent = choices[voter].FirstOrDefault(option => Same(option.Vote, old));
                    double Utility(Strategy option) => option == null ? 0 : NetUtility(option.Benefit,
                        totals[option.Vote.Target], option.Vote.VoteWeight, maximum, option.Vote.Influence, input.Influence,
                        option.Vote.Target == voter);
                    double oldUtility = Utility(incumbent);
                    Strategy best = incumbent != null && oldUtility > 0 ? incumbent : null;
                    double bestUtility = best == null ? 0 : oldUtility;
                    foreach (var option in choices[voter])
                    {
                        double value = Utility(option);
                        if (value > bestUtility) { best = option; bestUtility = value; }
                    }
                    bool oldValid = old.VoteWeight == 0 || incumbent != null;
                    var selected = best == null ? null : !oldValid || (old.VoteWeight > 0 && oldUtility <= 0) || bestUtility - oldUtility >= SwitchThreshold
                        ? best : incumbent;
                    var chosen = selected == null ? new ClanVote(voter, null, 0, 0) : new ClanVote(voter,
                        selected.Vote.Target, selected.Vote.Influence, selected.Vote.VoteWeight, (float)Utility(selected));
                    string reason = best == null ? (quoteSnapshots[voter].Skip(1).All(quote => quote <= 0) ? "InvalidQuote" : "WithdrawNoPositiveUtility") : Same(old, chosen) ?
                        Same(best.Vote, old) ? "KeepIncumbent" : "BelowSwitchThreshold" : chosen.Target == voter ? "SelfSupport" :
                        chosen.VoteWeight == 0 ? "BelowSwitchThreshold" : "CooperationSupport";
                    if (!Same(old, chosen)) changed++;
                    current[voter] = chosen;
                    if (chosen.VoteWeight > 0) totals[chosen.Target] = checked(totals[chosen.Target] + chosen.VoteWeight);
                    decisions.Add(new SettlementCooperationVote(round, index + 1, old, chosen, best?.Vote,
                        oldUtility, bestUtility, best?.Benefit ?? 0, best == null ? 0 : Competitiveness(
                            totals[best.Vote.Target] - (chosen.Target == best.Vote.Target ? chosen.VoteWeight : 0), best.Vote.VoteWeight, maximum, best.Vote.Target == voter),
                        best == null ? 0 : 20d * best.Vote.Influence / input.Influence, best?.Limit ?? 0, reason,
                        input.Influence, maxThreats[voter], string.Join(",", Enumerable.Range(1, 4).Select(weight => $"{weight}:{quoteSnapshots[voter][weight]}")),
                        best?.PoliticalBenefit ?? 0, best?.CapacityAdjustment ?? 0));
                }
                rounds.Add(new SettlementCooperationRound(round, order, before, sortedCandidates.Select(clan => totals[clan]).ToArray(), changed));
                if (changed == 0) return Finish("NoChanges");
                if (!seen.Add(State(current.Values))) return Finish("RepeatedState");
            }
            return Finish("RoundLimit");
        }

        /// <summary>Freezes identity as well as target, weight and price; equal tallies can still represent different coalitions.</summary>
        internal static string State(IEnumerable<ClanVote> votes) => string.Join("|", votes.OrderBy(vote => vote.Voter.StringId, StringComparer.Ordinal)
            .Select(vote => $"{vote.Voter.StringId.Length}:{vote.Voter.StringId}:{vote.Target?.StringId?.Length ?? 0}:{vote.Target?.StringId}:{vote.VoteWeight}:{vote.Influence}"));

        private static bool Same(ClanVote first, ClanVote second) => first != null && second != null && first.Target == second.Target &&
            first.VoteWeight == second.VoteWeight && first.Influence == second.Influence;
        private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        /// <summary>Uses the common tally excluding the voter's previous ballot.</summary>
        internal static double Competitiveness(int targetVotes, int weight, int maximum, bool self)
        {
            if (targetVotes < 0 || weight < 1 || weight > 4 || maximum < 0 || targetVotes > maximum)
                throw new ArgumentOutOfRangeException(nameof(targetVotes));
            double relative = Math.Min(1, (targetVotes + (double)weight) / Math.Max(1, maximum));
            // Self-claims retain a linear chance of competing. Allies still need credible support.
            return self ? relative : relative * relative;
        }

        /// <summary>Evaluates real quote burden without consuming influence.</summary>
        internal static double NetUtility(double benefit, int targetVotes, int weight, int maximum, int quote, double stock, bool self)
        {
            if (!Finite(benefit) || benefit < 0 || !Finite(stock) || stock <= 0 || quote <= 0 || quote > stock)
                throw new ArgumentException("InvalidCooperationUtility");
            return benefit * Competitiveness(targetVotes, weight, maximum, self) - 20d * quote / stock;
        }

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
