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
                return Campaign.Current != null && ruler == Clan.PlayerClan ? new[] { ruler } : election.EligibleClans.Distinct().ToArray();

            return election.ClaimantClans.Where(election.EligibleClans.Contains).Distinct().ToArray();
        }

        /// <summary>Returns one batch of current player quotes, including unavailable options for display.</summary>
        internal IReadOnlyList<SettlementRulingEvaluation> Preview(SettlementElectionResult election, Clan ruler) =>
            Evaluate(election, ruler, true).Rows;

        /// <summary>Rechecks permission and payment with current ruler stock before execution.</summary>
        internal static string CheckPayment(SettlementElectionResult election, Clan ruler, SettlementRulingEvaluation row, bool player)
        {
            var current = Evaluate(election, ruler, player, false).Rows.FirstOrDefault(item => item.Candidate == row.Candidate);
            return current == null ? "NoLegalRecipient" : current.Blocked ??
                (current.MatchesQuote(row) ? null : "RulingQuoteChanged");
        }

        /// <summary>Chooses a payable outcome and assembles ordinary charges and the one selected override charge.</summary>
        internal SettlementResolutionResult Calculate(SettlementElectionResult election, Clan ruler, Clan explicitRecipient, out string failure)
        {
            failure = null;
            bool player = ruler != null && ruler == Clan.PlayerClan;
            if (election.RequiresPlayerVote || player != (explicitRecipient != null))
            {
                failure = "IncompletePlayerChoice";
                return null;
            }

            var evaluation = Evaluate(election, ruler, player);
            var selected = player ? evaluation.Rows.FirstOrDefault(row => row.Candidate == explicitRecipient && row.Blocked == null)
                : election.ClaimantClans.Count == 0 ? SelectCapacityFallback(election, evaluation.Rows) : SelectAi(election, evaluation.Rows);
            if (selected == null)
            {
                failure = evaluation.Rows.Length == 0 ? "NoLegalRecipient" : "NoSelectableRuling: " +
                    string.Join("; ", evaluation.Rows.Select(row => $"{row.Candidate.Name}={row.Blocked ?? "NotSelected"}"));
                return null;
            }

            var outcomes = evaluation.Outcomes;
            if (election.ClaimantClans.Count > 0)
                foreach (var outcome in outcomes.Values.Cast<SettlementClaimantDecision.ClanAsDecisionOutcome>())
                    outcome.InitialMerit = ScoreCandidateMerit(election.Decision, outcome);

            foreach (var vote in evaluation.Votes)
                outcomes[vote.Target].AddSupport(new Supporter(vote.Voter) { SupportWeight = SettlementVoteTierModel.ToNativeCompatibilityWeight(vote.VoteWeight) });

            var charges = evaluation.Votes.ToDictionary(vote => vote.Voter,
                vote => vote.Voter == ruler ? evaluation.RulerCharges[selected.Candidate] : GetOrdinaryCost(election, outcomes[vote.Target], vote, selected.Candidate));
            if (charges.TryGetValue(ruler, out var rulerCharge))
                charges[ruler] = (selected.PayableOrdinaryCost, rulerCharge.BaseCost,
                    selected.OrdinaryRelief > 0 ? "LowInfluenceOrdinaryRelief" : rulerCharge.Reason);
            var costs = BuildCosts(charges.ToDictionary(charge => charge.Key, charge => charge.Value.Amount), ruler, selected);

            string kind = election.ClaimantClans.Count == 0 ? "NoApplicantsCapacityFallback" :
                evaluation.Recommended == null ? "NoEffectiveVotes" : selected.IsOverride ? "Override" : "CouncilChoice";
            return new SettlementResolutionResult(election, ruler, evaluation.Recommended, selected.Candidate,
                outcomes.Values.ToArray(), outcomes[selected.Candidate], evaluation.Rows, selected,
                evaluation.TotalInvestment, kind, costs, charges, SettlementRelationModel.Calculate(election, evaluation.Votes, ruler, selected.Candidate, selected.IsOverride));
        }

        /// <summary>Ranks payable choices deterministically by net interest, council status, and votes.</summary>
        internal static SettlementRulingEvaluation SelectAi(SettlementElectionResult election, IEnumerable<SettlementRulingEvaluation> rows) =>
            rows.Where(row => row.Blocked == null).OrderByDescending(row => row.Net)
                .ThenByDescending(row => election.HighestVoteClans.Contains(row.Candidate))
                .ThenByDescending(row => election.GetVoteCount(row.Candidate))
                .ThenBy(row => row.Candidate.StringId, StringComparer.Ordinal).FirstOrDefault();

        /// <summary>Ranks administrative recipients without inventing ballots, charges, or opposition.</summary>
        internal static SettlementRulingEvaluation SelectCapacityFallback(SettlementElectionResult election, IEnumerable<SettlementRulingEvaluation> rows) =>
            rows.Where(row => row.Blocked == null).OrderByDescending(row => election.Power.ProjectedAdultsPerFief(row.Candidate))
                .ThenBy(row => election.Power.GetInputs(row.Candidate).Holdings)
                .ThenBy(row => election.Power.GetInputs(row.Candidate).Economy)
                .ThenBy(row => row.Candidate.StringId, StringComparer.Ordinal).FirstOrDefault();

        private static (SettlementRulingEvaluation[] Rows, Dictionary<Clan, DecisionOutcome> Outcomes,
            ClanVote[] Votes, Clan Recommended, long TotalInvestment, Dictionary<Clan, (int Amount, int? BaseCost, string Reason)> RulerCharges) Evaluate(SettlementElectionResult election, Clan ruler, bool player, bool assessRelations = true)
        {
            var recipients = GetLegalRecipients(election, ruler);
            var outcomes = recipients.OrderBy(clan => clan.StringId, StringComparer.Ordinal)
                .ToDictionary(clan => clan, clan => CreateOutcome(election, clan));
            if (outcomes.Count == 0 || election.RequiresPlayerVote)
                return (Array.Empty<SettlementRulingEvaluation>(), outcomes, Array.Empty<ClanVote>(), null, 0, null);

            var ballots = ValidateVotes(election.EligibleVoters, election.ClaimantClans, recipients, election.Votes);
            var investments = ballots.Investments;
            var votes = ballots.Votes;

            long total = investments.Values.Sum();
            var candidates = outcomes.Keys.ToArray();
            var resistance = SettlementOverrideCostModel.Resistance(ballots.Voters, candidates.Select(clan => investments[clan]).ToArray());
            var contributions = candidates.Select((clan, index) => new { Clan = clan, Value = resistance[index] })
                .ToDictionary(item => item.Clan, item => item.Value);
            double allResistance = resistance.Sum();
            var rawCosts = candidates.Select((clan, index) => new { Clan = clan, Raw = Math.Max(0, allResistance - resistance[index]) })
                .ToDictionary(item => item.Clan, item => item.Raw);
            var recommended = election.HighestVoteClans.OrderByDescending(clan => investments[clan])
                .ThenBy(clan => clan.StringId, StringComparer.Ordinal).FirstOrDefault();
            var decision = election.Decision;
            bool privilege = total > 0 && decision.Kingdom.ActivePolicies.Contains(DefaultPolicies.RoyalPrivilege);
            bool allowed = decision.IsKingsVoteAllowed;
            int quote = rawCosts.Values.Any(value => value > 0) ?
                SettlementVoteQuoteModel.QuoteRoyalFactor(decision, ruler) : 0;
            var listedCosts = rawCosts.ToDictionary(item => item.Key,
                item => SettlementOverrideCostModel.Price(item.Value, quote, privilege));
            int baseline = recommended == null ? 0 : listedCosts[recommended];
            var rulerVote = votes.FirstOrDefault(vote => vote.Voter == ruler);
            double stock = SettlementClaimValueModel.NonNegativeFinite(ruler.Influence);
            var leader = ruler.Leader;
            bool scorePolitics = !player && election.ClaimantClans.Count != 0;
            var relations = scorePolitics && assessRelations
                ? SettlementRulerRelationCostModel.Evaluate(election.EligibleVoters, election.ClaimantClans, votes, ruler, candidates,
                    recommended, election.HighestVoteClans, decision.Settlement.IsTown,
                    clan => SettlementRelationshipReader.Read(ruler.Leader, clan.Leader, ruler, clan, decision),
                    clan => election.Power.Relative(clan)) : null;
            bool authoritarian = scorePolitics && leader.GetTraitLevel(DefaultTraits.Authoritarian) > 0;
            bool oligarchic = scorePolitics && leader.GetTraitLevel(DefaultTraits.Oligarchic) > 0;
            bool egalitarian = scorePolitics && leader.GetTraitLevel(DefaultTraits.Egalitarian) > 0;
            int honor = scorePolitics ? leader.GetTraitLevel(DefaultTraits.Honor) : 0;
            int valor = scorePolitics ? leader.GetTraitLevel(DefaultTraits.Valor) : 0;
            int calculating = scorePolitics ? leader.GetTraitLevel(DefaultTraits.Calculating) : 0;
            var rows = new List<SettlementRulingEvaluation>();
            var rulerCharges = new Dictionary<Clan, (int Amount, int? BaseCost, string Reason)>();
            foreach (var candidate in outcomes.Keys)
            {
                bool overriding = recommended != null && !election.HighestVoteClans.Contains(candidate);
                double raw = rawCosts[candidate];
                int extra = listedCosts[candidate];
                int increment = Math.Max(0, extra - baseline);
                var charge = rulerVote == null ? (0, (int?)null, "NoOrdinaryVote") :
                    GetOrdinaryCost(election, outcomes[rulerVote.Target], rulerVote, candidate);
                rulerCharges.Add(candidate, charge);
                int ordinary = charge.Item1;
                string blocked = SettlementOverrideCostModel.Blocked(overriding, allowed, player, extra, ordinary, stock, increment);
                var interest = scorePolitics ? RulerPoliticalInterestModel.Evaluate(election, ruler, candidate,
                    authoritarian, oligarchic, egalitarian, FactionManager.GetRelationBetweenClans) : null;
                double subjective = !player && blocked == null ?
                    SettlementOverrideCostModel.SubjectiveCost(increment, stock, honor, valor, calculating) : 0;
                rows.Add(new SettlementRulingEvaluation(candidate, overriding, investments[candidate], raw,
                    extra, ordinary, stock, blocked, interest, subjective, baseline,
                    royalQuote: quote, privilege: privilege, resistanceContribution: contributions[candidate],
                    relationAssessment: relations == null ? null : relations[candidate]));
            }

            ApplyLowInfluenceFallback(rows, election.HighestVoteClans);

            return (rows.ToArray(), outcomes, votes.ToArray(), recommended, total, rulerCharges);
        }

        /// <summary>Validates immutable ballots before any native quote or campaign write, preserving one ballot per voter.</summary>
        internal static (Dictionary<Clan, long> Investments, ClanVote[] Votes, int Voters) ValidateVotes(
            IReadOnlyList<Clan> eligible, IReadOnlyList<Clan> claimants, IEnumerable<Clan> recipients, IReadOnlyList<ClanVote> ballots)
        {
            var investments = recipients.ToDictionary(clan => clan, clan => 0L);
            var votes = new List<ClanVote>();
            var voters = new HashSet<Clan>(eligible);
            var targets = new HashSet<Clan>(claimants);
            var recorded = new HashSet<Clan>();
            foreach (var vote in ballots)
            {
                int nominal = SettlementVoteTierModel.Investment(vote.VoteWeight);
                if (vote.Voter == null || !voters.Contains(vote.Voter) || !recorded.Add(vote.Voter) ||
                    (vote.Target != null && !targets.Contains(vote.Target)) ||
                    (nominal > 0 && (vote.Target == null || !investments.ContainsKey(vote.Target) || vote.Influence <= 0)) ||
                    (nominal == 0 && vote.Influence != 0))
                    throw new InvalidOperationException("InvalidSettlementElectionVote");
                if (nominal == 0)
                    continue;
                investments[vote.Target] = checked(investments[vote.Target] + nominal);
                votes.Add(vote);
            }
            return (investments, votes.ToArray(), voters.Count);
        }

        /// <summary>Combines the ruler's two actual charges into the sole execution ledger, without adding baseline or increment.</summary>
        internal static Dictionary<Clan, int> BuildCosts(Dictionary<Clan, int> ordinary, Clan ruler, SettlementRulingEvaluation selected)
        {
            var costs = new Dictionary<Clan, int>(ordinary);
            costs.TryGetValue(ruler, out int rulerOrdinary);
            if (rulerOrdinary != selected.PayableOrdinaryCost || costs.Values.Any(value => value < 0))
                throw new InvalidOperationException("InvalidOrdinaryPaymentPlan");
            if (selected.PayableRulingCost > 0)
                costs[ruler] = checked(rulerOrdinary + selected.PayableRulingCost);
            return costs;
        }

        /// <summary>Only a deterministic council recipient may receive relief, and only when no full-price option exists.</summary>
        internal static void ApplyLowInfluenceFallback(List<SettlementRulingEvaluation> rows, IReadOnlyList<Clan> highest)
        {
            if (rows.Any(row => row.Blocked == null))
                return;
            var council = rows.Where(row => highest.Contains(row.Candidate) && !row.IsOverride).ToArray();
            if (council.Length == 0 || !council.Any(row => row.Blocked == "InsufficientInfluence") ||
                council.Any(row => row.Blocked != "InsufficientInfluence" && row.Blocked != "AiRelativeLimit" && row.Blocked != "AiAbsoluteLimit"))
                return;
            var selected = council.OrderBy(row => (long)row.ListedOrdinaryCost + row.ListedRulingCost)
                .ThenByDescending(row => row.Investment).ThenBy(row => row.Candidate.StringId, StringComparer.Ordinal).First();
            var paid = FallbackPayment(selected.ListedOrdinaryCost, selected.ListedRulingCost, selected.Stock);
            rows[rows.IndexOf(selected)] = new SettlementRulingEvaluation(selected.Candidate, false, selected.Investment,
                selected.Raw, selected.ListedRulingCost, selected.ListedOrdinaryCost, selected.Stock, null, selected.Interest,
                0, selected.BaselineRulingCost, paid.Ruling, paid.Ordinary, true,
                selected.RoyalQuote, selected.RoyalPrivilege, selected.ResistanceContribution, selected.RelationAssessment);
        }

        /// <summary>Spends only whole available influence, ordinary fee first; fractional stock is preserved.</summary>
        internal static (int Ordinary, int Ruling) FallbackPayment(int ordinary, int ruling, double stock)
        {
            if (ordinary < 0 || ruling < 0 || double.IsNaN(stock) || double.IsInfinity(stock))
                throw new ArgumentException("InvalidFallbackPayment");
            long total = (long)ordinary + ruling;
            long available = stock >= total ? total : (long)Math.Floor(Math.Max(0, stock));
            int paidOrdinary = (int)Math.Min(ordinary, available);
            return (paidOrdinary, (int)Math.Min(ruling, available - paidOrdinary));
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

        private static (int Amount, int? BaseCost, string Reason) GetOrdinaryCost(SettlementElectionResult election, DecisionOutcome outcome, ClanVote vote, Clan recipient)
        {
            if (election.EligibleVoters.Count == 1)
                return (0, null, "SingleEligibleVoter");

            int cost = Math.Max(0, SettlementVoteQuoteModel.QuoteForSettlement(election.Decision, outcome, vote.Voter, vote.VoteWeight));
            if (vote.VoteWeight == 4 && cost <= 0)
                throw new InvalidOperationException("InvalidSettlementVoteQuote");
            bool winner = vote.Target == recipient;
            bool exempt = !winner && vote.Voter.Leader.GetPerkValue(DefaultPerks.Charm.GoodNatured);
            return (OrdinaryPayment(cost, winner, exempt), cost, winner ? "WinnerFull" : exempt ? "LoserGoodNaturedExempt" : "LoserHalf");
        }

        /// <summary>Applies the existing winner/full, loser/half and GoodNatured exemption after tier pricing.</summary>
        internal static int OrdinaryPayment(int baseCost, bool winner, bool goodNatured) =>
            winner ? baseCost : goodNatured ? 0 : baseCost / 2;

    }
}
