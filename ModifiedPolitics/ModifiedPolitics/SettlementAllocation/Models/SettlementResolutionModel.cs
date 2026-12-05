// Fief resolution calculates native-compatible outcomes, costs and relations without changing campaign state.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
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

            var scores = outcomes.ToDictionary(pair => pair.Key, pair => ScoreRulerSupport(decision, ruler, (SettlementClaimantDecision.ClanAsDecisionOutcome)pair.Value));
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

        /// <summary>Mirrors the native fief merit formula and preserves iteration order.</summary>
        private static float ScoreCandidateMerit(SettlementClaimantDecision decision, SettlementClaimantDecision.ClanAsDecisionOutcome clanAsDecisionOutcome)
        {
            Clan clan = clanAsDecisionOutcome.Clan;
            float num = 0f;
            int num2 = 0;
            float num3 = Campaign.MapDiagonal + 1f;
            float num4 = Campaign.MapDiagonal + 1f;
            foreach (Settlement settlement in Settlement.All)
            {
                if (settlement.OwnerClan == clanAsDecisionOutcome.Clan && settlement.IsFortification && decision.Settlement != settlement)
                {
                    num += settlement.GetSettlementValueForFaction(clanAsDecisionOutcome.Clan.Kingdom);
                    float distance = Campaign.Current.Models.MapDistanceModel.GetDistance(settlement, decision.Settlement, false, false, MobileParty.NavigationType.All);
                    if (distance < num4)
                    {
                        if (distance < num3)
                        {
                            num4 = num3;
                            num3 = distance;
                        }
                        else if (distance < num4)
                        {
                            num4 = distance;
                        }
                    }
                    num2++;
                }
            }
            float num5 = 1f;
            float a = num5 * 0.25f;
            float num6 = num5;
            if (num4 < Campaign.MapDiagonal)
            {
                num6 = (num4 + num3) / 2f;
            }
            else if (num3 < Campaign.MapDiagonal)
            {
                num6 = num3;
            }
            float b = num6 / (Campaign.Current.EstimatedAverageLordPartySpeed * (float)CampaignTime.HoursInDay);
            float num7 = MathF.Pow(num5 / MathF.Max(a, MathF.Min(2.5f, b)), Campaign.Current.GetAverageDistanceBetweenClosestTwoTownsWithNavigationType(MobileParty.NavigationType.All) * 0.0076f);
            float num8 = clan.CurrentTotalStrength;
            if (decision.Settlement.OwnerClan == clan && decision.Settlement.Town != null && decision.Settlement.Town.GarrisonParty != null)
            {
                num8 -= decision.Settlement.Town.GarrisonParty.Party.CalculateCurrentStrength();
                if (num8 < 0f)
                {
                    num8 = 0f;
                }
            }
            float settlementValueForFaction = decision.Settlement.GetSettlementValueForFaction(clanAsDecisionOutcome.Clan.Kingdom);
            bool flag = clanAsDecisionOutcome.Clan.Leader == clanAsDecisionOutcome.Clan.Kingdom.Leader;
            float num9 = (num2 == 0) ? 30f : 0f;
            float num10 = flag ? 60f : 0f;
            float num11 = (decision.Settlement.Town != null && decision.Settlement.Town.LastCapturedBy == clanAsDecisionOutcome.Clan) ? 30f : 0f;
            float num12 = (clanAsDecisionOutcome.Clan.Leader == Hero.MainHero) ? 30f : 0f;
            float num13 = (clanAsDecisionOutcome.Clan.Leader.Gold < 30000) ? MathF.Min(30f, 30f - (float)clanAsDecisionOutcome.Clan.Leader.Gold / 1000f) : 0f;
            return ((float)clan.Tier * 30f + num8 / 10f + num9 + num11 + num10 + num13 + num12) / (num + settlementValueForFaction) * num7 * 200000f;
        }

        /// <summary>Mirrors the native chooser support score without creating an election.</summary>
        private static float ScoreRulerSupport(SettlementClaimantDecision decision, Clan clan, SettlementClaimantDecision.ClanAsDecisionOutcome clanAsDecisionOutcome)
        {
            float num = clanAsDecisionOutcome.InitialMerit;
            int traitLevel = clan.Leader.GetTraitLevel(DefaultTraits.Honor);
            num *= MathF.Clamp(1f + (float)traitLevel, 0f, 2f);
            if (clanAsDecisionOutcome.Clan == clan)
            {
                float settlementValueForFaction = decision.Settlement.GetSettlementValueForFaction(clan);
                num += 0.2f * settlementValueForFaction * Campaign.Current.Models.DiplomacyModel.DenarsToInfluence();
            }
            else
            {
                float num2 = (clanAsDecisionOutcome.Clan != clan) ? ((float)FactionManager.GetRelationBetweenClans(clanAsDecisionOutcome.Clan, clan)) : 100f;
                int traitLevel2 = clan.Leader.GetTraitLevel(DefaultTraits.Calculating);
                num *= MathF.Clamp(1f + (float)traitLevel2, 0f, 2f);
                float num3 = num2 * 0.2f * (float)traitLevel2;
                num += num3;
            }
            int traitLevel3 = clan.Leader.GetTraitLevel(DefaultTraits.Calculating);
            float num4 = (traitLevel3 > 0) ? (0.4f - (float)MathF.Min(2, traitLevel3) * 0.1f) : (0.4f + (float)MathF.Min(2, MathF.Abs(traitLevel3)) * 0.1f);
            float num5 = 1f - num4 * 1.5f;
            num *= num5;
            float num6 = (clan == clanAsDecisionOutcome.Clan) ? 2f : 1f;
            return num * num6;
        }

        private static int OverrideCost(SettlementClaimantDecision decision, DecisionOutcome recommended, DecisionOutcome recipient) =>
            Math.Max(0, Campaign.Current.Models.ClanPoliticsModel
                .GetInfluenceRequiredToOverrideKingdomDecision(recommended, recipient, decision));

        private static DecisionOutcome CreateOutcome(SettlementElectionResult election, Clan clan)
        {
            var outcome = new SettlementClaimantDecision.ClanAsDecisionOutcome(clan);
            outcome.InitialMerit = ScoreCandidateMerit(election.Decision, outcome);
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
        internal static IReadOnlyList<(Hero Voter, Hero Candidate, int Delta)> CalculateRelations(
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
