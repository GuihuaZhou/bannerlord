// Fief resolution calculates native-compatible outcomes, costs and relations without changing campaign state.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Core;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal sealed class SettlementResolutionModel
    {
        private static readonly MethodInfo SupportSetter =
            AccessTools.PropertySetter(typeof(DecisionOutcome), nameof(DecisionOutcome.TotalSupportPoints));
        private static readonly MethodInfo WinChanceSetter =
            AccessTools.PropertySetter(typeof(DecisionOutcome), nameof(DecisionOutcome.WinChance));

        internal static bool IsReady => SupportSetter != null && WinChanceSetter != null;

        /// <summary>Uses current legal recipients, scores each once, and draws at most one override decision.</summary>
        internal SettlementResolutionResult Calculate(SettlementElectionResult election, Clan ruler, Clan explicitRecipient = null)
        {
            var decision = election.Decision;
            var outcomes = election.EligibleClans.OrderBy(clan => clan.StringId, StringComparer.Ordinal)
                .ToDictionary(clan => clan, clan => CreateOutcome(election, clan));
            var votes = election.Votes.Where(vote => vote.VoteWeight > 0 && vote.Target != null).ToArray();
            foreach (var vote in votes)
                outcomes[vote.Target].AddSupport(new Supporter(vote.Voter) { SupportWeight = Weight(vote.VoteWeight) });

            var scores = outcomes.ToDictionary(pair => pair.Key, pair => decision.DetermineSupport(ruler, pair.Value));
            var ranked = outcomes.Keys.OrderByDescending(clan => scores[clan]).ThenBy(clan => clan.StringId, StringComparer.Ordinal).ToArray();
            var preferred = ranked.First();
            var recommended = ranked.FirstOrDefault(clan => election.HighestVoteClans.Contains(clan));
            var recipient = recommended ?? preferred;
            int overrideCost = 0;
            if (explicitRecipient != null)
            {
                bool overridesCouncil = recommended != null && !election.HighestVoteClans.Contains(explicitRecipient);
                if (overridesCouncil && !decision.IsKingsVoteAllowed)
                    return null;

                recipient = explicitRecipient;
                if (overridesCouncil)
                    overrideCost = OverrideCost(decision, outcomes[recommended], outcomes[recipient]);
            }
            else if (recommended != null && preferred != recommended && decision.IsKingsVoteAllowed)
            {
                int cost = OverrideCost(decision, outcomes[recommended], outcomes[preferred]);
                var rulerVote = votes.FirstOrDefault(vote => vote.Voter == ruler);
                int ordinary = rulerVote == null ? 0 : GetOrdinaryCost(election, outcomes[rulerVote.Target], rulerVote, preferred);
                float available = ruler.Influence - ordinary;
                float difference = Math.Min(scores[preferred] - scores[recommended], available);
                float threshold = 300f + cost;
                if (available >= cost && difference > 10f && difference > threshold &&
                    MBRandom.RandomFloat > threshold / difference)
                {
                    recipient = preferred;
                    overrideCost = cost;
                }
            }

            var costs = votes.ToDictionary(vote => vote.Voter,
                vote => GetOrdinaryCost(election, outcomes[vote.Target], vote, recipient));
            if (overrideCost > 0)
            {
                costs.TryGetValue(ruler, out int ordinary);
                costs[ruler] = ordinary + overrideCost;
            }

            var relations = CalculateRelations(election, votes);
            return new SettlementResolutionResult(election, ruler, recommended, recipient, overrideCost,
                outcomes.Values.Cast<DecisionOutcome>().ToArray(), outcomes[recipient], scores, costs, relations);
        }

        private static int OverrideCost(SettlementClaimantDecision decision, DecisionOutcome recommended, DecisionOutcome recipient) =>
            Math.Max(0, Campaign.Current.Models.ClanPoliticsModel
                .GetInfluenceRequiredToOverrideKingdomDecision(recommended, recipient, decision));

        private static DecisionOutcome CreateOutcome(SettlementElectionResult election, Clan clan)
        {
            var outcome = new SettlementClaimantDecision.ClanAsDecisionOutcome(clan);
            outcome.InitialMerit = election.Decision.CalculateMeritOfOutcome(outcome);
            outcome.SetSponsor(clan);
            SupportSetter.Invoke(outcome, new object[] { election.GetVoteCount(clan) / (election.TotalVotes + 0.001f) });
            WinChanceSetter.Invoke(outcome, new object[] { election.GetSupportRate(clan) / 100f });
            return outcome;
        }

        private static int GetOrdinaryCost(SettlementElectionResult election, DecisionOutcome outcome, ClanVote vote, Clan recipient)
        {
            if (election.EligibleVoters.Count == 1)
                return 0;

            int cost = Math.Max(0, election.Decision.GetInfluenceCost(outcome, vote.Voter, Weight(vote.VoteWeight)));
            if (vote.Target == recipient)
                return cost;

            return vote.Voter.Leader.GetPerkValue(DefaultPerks.Charm.GoodNatured) ? 0 : cost / 2;
        }

        /// <summary>Preserves each independent vote's relations in candidate order, including opposition to every other claimant.</summary>
        private static IReadOnlyList<(Hero Voter, Hero Candidate, int Delta)> CalculateRelations(
            SettlementElectionResult election, IReadOnlyList<ClanVote> votes)
        {
            var changes = new List<(Hero, Hero, int)>();
            foreach (var candidate in election.ClaimantClans)
            {
                foreach (var vote in votes.OrderByDescending(vote => vote.Target == candidate))
                {
                    var voter = vote.Voter.Leader;
                    if (voter == candidate.Leader)
                        continue;

                    int basis = election.Decision.GetInfluenceCostOfSupport(vote.Voter, Weight(vote.VoteWeight)) / 20;
                    int delta = vote.Target == candidate ? basis * (election.ClaimantClans.Count > 2 ? 4 : 2) : -basis;
                    if (delta < 0 && voter.Culture.HasFeat(DefaultCulturalFeats.SturgianDecisionPenaltyFeat))
                        delta += (int)(delta * DefaultCulturalFeats.SturgianDecisionPenaltyFeat.EffectBonus);
                    if (delta != 0)
                        changes.Add((voter, candidate.Leader, delta));
                }
            }

            return changes;
        }

        internal static Supporter.SupportWeights Weight(int weight) => weight switch
        {
            1 => Supporter.SupportWeights.SlightlyFavor,
            2 => Supporter.SupportWeights.StronglyFavor,
            3 => Supporter.SupportWeights.FullyPush,
            _ => Supporter.SupportWeights.StayNeutral
        };
    }
}
