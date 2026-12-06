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

        /// <summary>Only claimants may receive the fief, with a sole fallback for a legal ruler.</summary>
        internal static IReadOnlyList<Clan> GetLegalRecipients(SettlementElectionResult election, Clan ruler)
        {
            if (ruler == null || !election.EligibleVoters.Contains(ruler))
                return Array.Empty<Clan>();

            if (election.ClaimantClans.Count == 0)
                return new[] { ruler };

            return election.ClaimantClans.Where(election.EligibleClans.Contains).Distinct().ToArray();
        }

        /// <summary>Returns one batch of current player quotes, including unavailable options for display.</summary>
        internal IReadOnlyList<SettlementRulingEvaluation> Preview(SettlementElectionResult election, Clan ruler) =>
            Evaluate(election, ruler, true).Rows;

        /// <summary>Rechecks permission and payment with current ruler stock before execution.</summary>
        internal static string CheckPayment(SettlementClaimantDecision decision, Clan ruler, SettlementRulingEvaluation row, bool player) =>
            SettlementOverrideCostModel.Blocked(row.IsOverride, decision.IsKingsVoteAllowed, player,
                row.OverrideCost, row.OrdinaryCost, SettlementClaimValueModel.NonNegativeFinite(ruler.Influence));

        /// <summary>Chooses a payable outcome and assembles ordinary charges and the one selected override charge.</summary>
        internal SettlementResolutionResult Calculate(SettlementElectionResult election, Clan ruler, Clan explicitRecipient = null)
        {
            bool player = ruler != null && ruler == Clan.PlayerClan;
            if (election.RequiresPlayerVote || player != (explicitRecipient != null))
                return null;

            var evaluation = Evaluate(election, ruler, player);
            var selected = player ? evaluation.Rows.FirstOrDefault(row => row.Candidate == explicitRecipient && row.Blocked == null)
                : SelectAi(election, evaluation.Rows);
            if (selected == null)
                return null;

            var outcomes = evaluation.Outcomes;
            if (election.ClaimantClans.Count > 0)
                foreach (var outcome in outcomes.Values.Cast<SettlementClaimantDecision.ClanAsDecisionOutcome>())
                    outcome.InitialMerit = ScoreCandidateMerit(election.Decision, outcome);

            foreach (var vote in evaluation.Votes)
                outcomes[vote.Target].AddSupport(new Supporter(vote.Voter) { SupportWeight = Weight(vote.VoteWeight) });

            var costs = evaluation.Votes.ToDictionary(vote => vote.Voter,
                vote => vote.Voter == ruler ? selected.OrdinaryCost : GetOrdinaryCost(election, outcomes[vote.Target], vote, selected.Candidate));
            if (selected.OverrideCost > 0)
            {
                costs.TryGetValue(ruler, out int ordinary);
                costs[ruler] = checked(ordinary + selected.OverrideCost);
            }

            string kind = election.ClaimantClans.Count == 0 ? "NoApplicantsFallback" :
                evaluation.Recommended == null ? "NoEffectiveVotes" : selected.IsOverride ? "Override" : "CouncilChoice";
            return new SettlementResolutionResult(election, ruler, evaluation.Recommended, selected.Candidate,
                selected.OverrideCost, outcomes.Values.ToArray(), outcomes[selected.Candidate], evaluation.Rows, selected,
                evaluation.TotalInvestment, kind, costs, CalculateRelations(election, evaluation.Votes));
        }

        /// <summary>Ranks payable choices deterministically by net interest, council status, and votes.</summary>
        internal static SettlementRulingEvaluation SelectAi(SettlementElectionResult election, IEnumerable<SettlementRulingEvaluation> rows) =>
            rows.Where(row => row.Blocked == null).OrderByDescending(row => row.Net)
                .ThenByDescending(row => election.HighestVoteClans.Contains(row.Candidate))
                .ThenByDescending(row => election.GetVoteCount(row.Candidate))
                .ThenBy(row => row.Candidate.StringId, StringComparer.Ordinal).FirstOrDefault();

        private static (SettlementRulingEvaluation[] Rows, Dictionary<Clan, DecisionOutcome> Outcomes,
            ClanVote[] Votes, Clan Recommended, long TotalInvestment) Evaluate(SettlementElectionResult election, Clan ruler, bool player)
        {
            var recipients = GetLegalRecipients(election, ruler);
            var outcomes = recipients.OrderBy(clan => clan.StringId, StringComparer.Ordinal)
                .ToDictionary(clan => clan, clan => CreateOutcome(election, clan));
            if (outcomes.Count == 0 || election.RequiresPlayerVote)
                return (Array.Empty<SettlementRulingEvaluation>(), outcomes, Array.Empty<ClanVote>(), null, 0);

            var investments = recipients.ToDictionary(clan => clan, clan => 0L);
            var votes = new List<ClanVote>();
            var voters = new HashSet<Clan>(election.EligibleVoters);
            var recorded = new HashSet<Clan>();
            foreach (var vote in election.Votes)
            {
                int nominal = SettlementOverrideCostModel.Investment(vote.VoteWeight);
                if (!voters.Contains(vote.Voter) || !recorded.Add(vote.Voter) ||
                    (vote.Target != null && !election.ClaimantClans.Contains(vote.Target)) ||
                    (nominal > 0 && (vote.Target == null || !investments.ContainsKey(vote.Target) || vote.Influence <= 0)) ||
                    (nominal == 0 && vote.Influence != 0))
                    throw new InvalidOperationException("Invalid settlement election vote.");

                if (nominal == 0)
                    continue;
                investments[vote.Target] += nominal;
                votes.Add(vote);
            }

            long total = investments.Values.Sum();
            var recommended = election.HighestVoteClans.OrderByDescending(clan => investments[clan])
                .ThenBy(clan => clan.StringId, StringComparer.Ordinal).FirstOrDefault();
            var decision = election.Decision;
            bool privilege = total > 0 && decision.Kingdom.ActivePolicies.Contains(DefaultPolicies.RoyalPrivilege);
            bool allowed = decision.IsKingsVoteAllowed;
            int? quote = null;
            var rulerVote = votes.FirstOrDefault(vote => vote.Voter == ruler);
            double stock = SettlementClaimValueModel.NonNegativeFinite(ruler.Influence);
            var leader = ruler.Leader;
            double selfValue = election.AiClaimEvaluations.FirstOrDefault(row => row.Clan == ruler)?.Value.ClanValue ?? 0;
            bool scorePolitics = !player && election.ClaimantClans.Count != 0;
            bool authoritarian = scorePolitics && leader.GetTraitLevel(DefaultTraits.Authoritarian) > 0;
            bool oligarchic = scorePolitics && leader.GetTraitLevel(DefaultTraits.Oligarchic) > 0;
            bool egalitarian = scorePolitics && leader.GetTraitLevel(DefaultTraits.Egalitarian) > 0;
            int honor = scorePolitics ? leader.GetTraitLevel(DefaultTraits.Honor) : 0;
            int valor = scorePolitics ? leader.GetTraitLevel(DefaultTraits.Valor) : 0;
            int calculating = scorePolitics ? leader.GetTraitLevel(DefaultTraits.Calculating) : 0;
            var rows = new List<SettlementRulingEvaluation>();
            foreach (var candidate in outcomes.Keys)
            {
                bool overriding = recommended != null && !election.HighestVoteClans.Contains(candidate);
                double raw = overriding ? SettlementOverrideCostModel.Raw(voters.Count, total, investments[recommended], investments[candidate]) : 0;
                if (raw > 0 && !quote.HasValue)
                    quote = decision.GetInfluenceCostOfSupport(ruler, Weight(3));
                int extra = SettlementOverrideCostModel.Price(raw, quote.GetValueOrDefault(), privilege);
                int ordinary = rulerVote == null ? 0 : GetOrdinaryCost(election, outcomes[rulerVote.Target], rulerVote, candidate);
                string blocked = SettlementOverrideCostModel.Blocked(overriding, allowed, player, extra, ordinary, stock);
                var interest = scorePolitics ? RulerPoliticalInterestModel.Evaluate(election, ruler, candidate, selfValue,
                    authoritarian, oligarchic, egalitarian, FactionManager.GetRelationBetweenClans) : null;
                double subjective = !player && blocked == null ?
                    SettlementOverrideCostModel.SubjectiveCost(extra, stock, honor, valor, calculating) : 0;
                rows.Add(new SettlementRulingEvaluation(candidate, overriding, investments[candidate], raw,
                    extra, ordinary, stock, blocked, interest, subjective));
            }

            return (rows.ToArray(), outcomes, votes.ToArray(), recommended, total);
        }

        /// <summary>Preserves legacy merit for native outcome consumers. Royal ranking uses political interest.</summary>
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

        private static DecisionOutcome CreateOutcome(SettlementElectionResult election, Clan clan)
        {
            var outcome = new SettlementClaimantDecision.ClanAsDecisionOutcome(clan);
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
