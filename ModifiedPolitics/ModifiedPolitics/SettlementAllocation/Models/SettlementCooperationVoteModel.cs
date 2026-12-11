// Cooperation votes are commitments. The native decision owns pricing and the resolution service owns writes.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.ClanCooperation.Domain;
using ModifiedPolitics.ClanCooperation.Models;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal sealed class SettlementCooperationVoteModel
    {
        /// <summary>Shuffles a private array using an exclusive-upper-bound random source.</summary>
        internal static void Shuffle(Clan[] voters, Func<int, int> nextExclusive)
        {
            for (int index = voters.Length - 1; index > 0; index--)
            {
                int other = nextExclusive(index + 1);
                if (other < 0 || other > index)
                    throw new InvalidOperationException("Invalid cooperation shuffle index.");
                var voter = voters[index];
                voters[index] = voters[other];
                voters[other] = voter;
            }
        }

        /// <summary>Samples the native inputs and runs the same single pass used by deterministic fixtures.</summary>
        internal static SettlementCooperationVote[] Run(SettlementClaimantDecision decision, Clan[] voters,
            Clan[] candidates, ClanPoliticalPowerSnapshot power, List<ClanVote> votes)
        {
            return Run(voters, candidates, votes, voter =>
            {
                var leader = voter.Leader;
                int authoritarian = leader.GetTraitLevel(DefaultTraits.Authoritarian);
                int oligarchic = leader.GetTraitLevel(DefaultTraits.Oligarchic);
                int egalitarian = leader.GetTraitLevel(DefaultTraits.Egalitarian);
                return new CooperationVoter(
                    power.GetInputs(voter).Influence, leader.GetTraitLevel(DefaultTraits.Generosity),
                    leader.GetTraitLevel(DefaultTraits.Calculating), authoritarian, oligarchic, egalitarian,
                    candidate =>
                    {
                        double observer = power.Relative(voter, candidate);
                        double recipient = power.Relative(candidate, candidate);
                        int relation = Math.Max(-100, Math.Min(100, FactionManager.GetRelationBetweenClans(voter, candidate)));
                        double ideology = ClanCooperationModel.IdeologyFactor(candidate == decision.Kingdom.RulingClan,
                            authoritarian, oligarchic, egalitarian);
                        return new CooperationThreat(observer, recipient, relation, ideology);
                    },
                    weight => SettlementVoteQuoteModel.QuoteForCommitment(decision, voter, weight));
            });
        }

        /// <summary>Appends each vote immediately so later voters see precisely the earlier positive votes.</summary>
        internal static SettlementCooperationVote[] Run(Clan[] voters, Clan[] candidates, List<ClanVote> votes,
            Func<Clan, CooperationVoter> inputs)
        {
            var prior = candidates.ToDictionary(candidate => candidate, candidate => (
                Self: votes.FirstOrDefault(vote => vote.Voter == candidate && vote.Target == candidate)?.VoteWeight ?? 0,
                Count: 0, Weight: 0));
            var results = new SettlementCooperationVote[voters.Length];
            for (int index = 0; index < voters.Length; index++)
            {
                var voter = voters[index];
                var input = inputs(voter);
                var threats = candidates.Select(candidate => input.Threat(candidate)).ToArray();
                int highest = -1;
                for (int i = 0; i < candidates.Length; i++)
                {
                    if (highest < 0 || threats[i].Value > threats[highest].Value ||
                        (threats[i].Value == threats[highest].Value && ComesFirst(candidates[i], candidates[highest])))
                        highest = i;
                }

                double maxThreat = highest < 0 ? 0 : threats[highest].Value;
                double score = 0;
                int best = -1;
                for (int i = 0; i < candidates.Length; i++)
                {
                    var state = prior[candidates[i]];
                    double benefit = ClanCooperationModel.CalculateCooperationScore(ClanCooperationType.SettlementAllocation,
                        maxThreat, threats[i].Value, state.Self, state.Weight);
                    if (benefit > score || (best >= 0 && benefit == score && ComesFirst(candidates[i], candidates[best])))
                    {
                        best = i;
                        score = benefit;
                    }
                }

                var target = best < 0 ? null : candidates[best];
                var known = best < 0 ? default : prior[target];
                double limit = InvestmentLimit(input.Influence, score, input.Personality);
                int desired = SettlementVoteTierModel.TierForLimit(limit);
                var price = PayableTier(desired, input.Influence, input.Quote);
                var vote = new ClanVote(voter, price.Weight > 0 ? target : null, price.Cost, price.Weight, (float)score);
                string reason = highest < 0 ? "NoClaimants" : best < 0 ? "NoPositivePoliticalBenefit" :
                    desired == 0 ? "BelowMinimumTier" : price.Weight == 0 ? "NoPayablePositiveTier" : "SupportCommitted";
                results[index] = new SettlementCooperationVote(vote, target, highest < 0 ? null : candidates[highest],
                    best < 0 ? null : threats[best], maxThreat, known.Self, known.Count, known.Weight,
                    score, input, limit, desired, price.Invalid, reason, price.Attempts);
                votes.Add(vote);
                if (vote.VoteWeight > 0)
                    prior[target] = (known.Self, known.Count + 1, known.Weight + vote.VoteWeight);
            }
            return results;
        }

        /// <summary>Scales the nominal investment ceiling with political benefit and available influence, applying personality to the resource term.</summary>
        internal static double InvestmentLimit(double influence, double score, double personality) =>
            Math.Min(SettlementVoteTierModel.MaxInvestment, influence * Math.Min(0.15, score / 250) * personality);

        /// <summary>Checks discounted native quotes without considering tiers above the nominal ceiling.</summary>
        internal static (int Weight, int Cost, bool Invalid, SettlementClaimQuoteAttempt[] Attempts) PayableTier(int desired, double influence, Func<int, int> quote)
        {
            SettlementVoteTierModel.Investment(desired);
            bool invalid = false;
            var attempts = new List<SettlementClaimQuoteAttempt>();
            for (int weight = desired; weight > 0; weight--)
            {
                int cost = quote(weight);
                attempts.Add(new SettlementClaimQuoteAttempt(weight, cost, cost <= 0 ? ClaimQuoteResult.InvalidQuote :
                    cost > influence ? ClaimQuoteResult.Unaffordable : ClaimQuoteResult.Accepted));
                if (cost <= 0)
                    invalid = true;
                else if (cost <= influence)
                    return (weight, cost, invalid, attempts.ToArray());
            }
            return (0, 0, invalid, attempts.ToArray());
        }

        private static bool ComesFirst(Clan candidate, Clan incumbent) =>
            string.CompareOrdinal(candidate.StringId, incumbent.StringId) < 0;
    }
}
