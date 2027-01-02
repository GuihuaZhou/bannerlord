// Campaign negotiation execution. NegotiationJournal owns contracts and derived reservations;
// native decisions own meetings and native heroes own balances. No global campaign references or escrow.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using ModifiedPolitics.SettlementAllocation.Behaviors;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Models;
using ModifiedPolitics.SettlementAllocation.Persistence;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Library;
using TaleWorlds.Core;

namespace ModifiedPolitics.SettlementAllocation.Services
{
    internal sealed class FiefAgreementService
    {
        private readonly SettlementAllocationBehavior _behavior;
        // Derived snapshots live only in this campaign and are discarded on decision completion or load.
        private readonly Dictionary<SettlementClaimantDecision, KingdomFactionMandateModel> _kingdomMandates =
            new Dictionary<SettlementClaimantDecision, KingdomFactionMandateModel>();
        /// <summary>Reuse the exact completed-ballot policy used by the kingdom iterator; this is not saved state.</summary>
        internal void BindKingdom(SettlementClaimantDecision d, KingdomFactionMandateModel mandates) => _kingdomMandates[d] = mandates;
        /// <summary>Load must not retain native clan/decision references captured before deserialization.</summary>
        internal void ResetKingdom() => _kingdomMandates.Clear();
        private readonly NegotiationPaymentService _payments = new NegotiationPaymentService();
        internal NegotiationJournal Journal { get; } = new NegotiationJournal();
        internal FiefAgreementService(SettlementAllocationBehavior behavior) { _behavior = behavior; }

        /// <summary>Use a saved admission identity and explicit phase; different faction meetings do not share votes.</summary>
        internal string Meeting(SettlementClaimantDecision d, NegotiationPhase phase, Clan member, bool required = true)
        {
            string chair = phase == NegotiationPhase.Kingdom ? "kingdom" :
                (string)_behavior.Schedule.ForMember(d, member)?.Attribute("chair") ??
                _behavior.Coordinator.Meetings.Rosters(d).FirstOrDefault(r => r.Contains(member))?[0].StringId;
            if (chair == null)
            {
                if (required) throw new InvalidOperationException("NegotiationRosterUnavailable");
                return null;
            }
            return Journal.Issue(d.Kingdom.StringId, d.Settlement.StringId) + ":" + phase + ":" + chair;
        }

        /// <summary>Read-only availability is derived from live contracts, not from a second gold balance.</summary>
        internal int Available(Clan payer) => payer?.Leader == null ? 0 :
            (int)Math.Max(0, payer.Leader.Gold - Journal.Reserved("gold:" + payer.Leader.StringId));
        /// <summary>Unpaid promises count against the whole AI budget, as well as actual funds.</summary>
        internal int RemainingBudget(Clan payer, int budget) => CouncilNegotiationModel.UncommittedBudget(
            budget, Journal.Reserved("gold:" + payer.Leader.StringId), Available(payer));
        private Hero HeroById(string id) => Hero.AllAliveHeroes.FirstOrDefault(h => h.StringId == id);
        private Clan ClanById(string id) => Clan.All.FirstOrDefault(c => c.StringId == id);
        private long Capacity(string resource) => resource.StartsWith("gold:", StringComparison.Ordinal)
            ? Math.Max(0, HeroById(resource.Substring(5))?.Gold ?? 0) : 0;

        /// <summary>Rebind saved completed faction results after load. Missing/expired/non-recommending meetings
        /// create no restriction; transient interactive calculations bind their exact snapshots before offering.</summary>
        private KingdomFactionMandateModel Mandates(SettlementClaimantDecision d)
        {
            if (_kingdomMandates.TryGetValue(d, out var found)) return found;
            var model = new SettlementAllocationModel();
            var voters = model.GetEligibleVoters(d).ToArray();
            var eligible = model.GetEligibleClans(d).ToArray();
            var power = model.CapturePower(d, voters);
            var councils = _behavior.Coordinator.Meetings.Rosters(d)
                .Select(r => _behavior.Schedule.Meeting(d, r[0].StringId, eligible, voters, power))
                .Where(m => m != null).ToArray();
            return _kingdomMandates[d] = new KingdomFactionMandateModel(councils);
        }

        /// <summary>Check native membership, meeting status and current candidates before any effective submission.</summary>
        internal bool Open(SettlementClaimantDecision d, NegotiationPhase phase, Clan from, Clan to)
        {
            if (d == null || from == null || to == null || to == Clan.PlayerClan || from == to || from.Kingdom != d.Kingdom || to.Kingdom != d.Kingdom ||
                from.IsEliminated || to.IsEliminated || from.IsUnderMercenaryService || to.IsUnderMercenaryService ||
                from.Leader?.IsDead != false || to.Leader?.IsDead != false || d.ClanToExclude == from ||
                !d.Kingdom.UnresolvedDecisions.Contains(d) || _behavior.Coordinator.GetCancellationReason(d) != null) return false;
            if (phase == NegotiationPhase.Kingdom) return _behavior.Schedule.Ready(d);
            var m = _behavior.Schedule.ForMember(d, to);
            return (!_behavior.Schedule.Has(d) || (string)_behavior.Schedule.Find(d).Attribute("phase") == "councils" &&
                m != null && !FiefSchedule.Terminal(m)) &&
                _behavior.Coordinator.Meetings.Rosters(d).Any(r => r.Contains(from) && r.Contains(to));
        }

        /// <summary>Publish a whole effective proposal, reserving its full money promise until response or termination.
        /// No native callback or payment occurs. Nonmoney resources require a future validated executor.</summary>
        internal string Propose(Clan from, Clan to, NegotiationPhase phase,
            IReadOnlyDictionary<SettlementClaimantDecision, ClanVote> votes, int[] prices, int amount, bool periodic, NegotiationLogContext log = null)
        {
            PruneIneligible();
            var decisions = votes.Keys.ToArray();
            if (phase == NegotiationPhase.Kingdom && from != null && to != null)
                foreach (var d in decisions.Where(d => d != null))
                    if (!Mandates(d).Accepts(to, from))
                        throw new InvalidOperationException(Mandates(d).Committed(to) ? "FactionPromiseBinding" : "FactionAbstentionConstraint");
            if (decisions.Length == 0 || prices.Length != decisions.Length || amount < 0)
                throw new InvalidOperationException("NegotiationInvalidSubmission");
            if (decisions.Any(d => !Open(d, phase, from, to))) throw new InvalidOperationException("MeetingUnavailable");
            foreach (var decision in decisions) _behavior.Stances.Ensure(decision);
            if (prices.Any(p => p < 0)) throw new InvalidOperationException("NoFeasibleQuoteWithinBudgetOrIneligible");
            if (votes.Values.Any(v => v == null || v.Voter != to || v.Target != from || v.VoteWeight <= 0 || v.Influence <= 0))
                throw new InvalidOperationException("NegotiationInvalidSubmission");
            if (from != Clan.PlayerClan)
                foreach (var d in decisions)
                {
                    var model = new SettlementAllocationModel();
                    var power = model.CapturePower(d, model.GetEligibleVoters(d).ToArray());
                    int budget = CouncilNegotiationModel.Budget(SettlementInterestModel.CalculateClaimWillingness(from, d, power), from.Gold);
                    if (amount > RemainingBudget(from, budget)) throw new InvalidOperationException("NegotiationBudgetExceeded");
                }
            long minimum = prices.Sum(p => (long)p);
            if (amount < minimum)
            {
                if (log != null) log.Issue("GiftBelowMinimum");
                else CouncilDiagnostics.AgreementRejected(from, to, string.Join(", ", decisions.Select(d => d.Settlement.Name)), amount, "GiftBelowMinimum");
                return null;
            }
            var agreement = new NegotiationAgreement
            {
                Realm = from.Kingdom.StringId, Payer = from.StringId, Payee = to.StringId,
                FromHero = from.Leader.StringId, ToHero = to.Leader.StringId,
                Context = string.Join(", ", decisions.Select(d => d.Settlement.Name.ToString())), Phase = phase,
                Amount = amount, Periodic = periodic, Resources = Array.Empty<NegotiationResourceClause>(),
                Support = decisions.Select((d, i) => new NegotiationSupportClause(Meeting(d, phase, to), to.StringId,
                    from.StringId, prices[i], votes[d].Influence, votes[d].VoteWeight) { Context = d.Settlement.Name.ToString() }).ToArray()
            };
            string id = Journal.Propose(agreement, Capacity);
            CouncilDiagnostics.Agreement(Journal.Find(id), from, to, null);
            return id;
        }

        /// <summary>Player recipients require an explicit answer; all AI recipients use the same combination policy.</summary>
        internal bool Resolve(string id, bool? playerChoice = null)
        {
            if (id == null) return false;
            PruneIneligible();
            var row = Journal.Find(id);
            if (NegotiationJournal.State(row) != AgreementState.Proposed) return NegotiationJournal.State(row) == AgreementState.Accepted;
            var to = ClanById((string)row.Attribute("payee"));
            if (to == Clan.PlayerClan && playerChoice == null) return false;
            var before = Journal.Entries.ToDictionary(e => (string)e.Attribute("id"), e => NegotiationJournal.State(e));
            var previous = Journal.Entries.Where(e => NegotiationJournal.Mutable(e) &&
                (string)e.Attribute("payee") == (string)row.Attribute("payee") &&
                (string)e.Attribute("realm") == (string)row.Attribute("realm") &&
                (string)e.Attribute("phase") == (string)row.Attribute("phase")).ToArray();
            int wealth = to.Gold;
            NegotiationPackageAccumulator accumulator = null;
            var metrics = new NegotiationSearchMetrics();
            bool accepted;
            using (CouncilActionDiagnostics.Measure(CouncilWork.Search))
                accepted = Journal.Resolve(id, Capacity, rows => NegotiationPackageModel.Value(rows, wealth), playerChoice,
                    pool => accumulator = new NegotiationPackageAccumulator(pool, wealth, row), metrics);
            var priorAssessment = accumulator?.PriorAssessment;
            var bestAssessment = accumulator?.BestAssessment;
            if (!accepted) bestAssessment = priorAssessment;
            CouncilDiagnostics.NegotiationPerformance(row, ClanById((string)row.Attribute("payer")), to, metrics);
            var selected = previous.Append(row).Where(e => NegotiationJournal.State(e) == AgreementState.Accepted).ToArray();
            CouncilDiagnostics.AgreementComparison(row, ClanById((string)row.Attribute("payer")), to, previous, selected,
                priorAssessment?.Value ?? double.NaN, bestAssessment?.Value ?? double.NaN,
                Available(ClanById((string)row.Attribute("payer"))), priorAssessment, bestAssessment);
            foreach (var e in Journal.Entries.Where(e => before[(string)e.Attribute("id")] != NegotiationJournal.State(e)))
                CouncilDiagnostics.Agreement(e, ClanById((string)e.Attribute("payer")), ClanById((string)e.Attribute("payee")), null);
            return accepted;
        }

        /// <summary>One public submission entry is used by UI packages and AI single-meeting offers.</summary>
        internal bool Submit(Clan from, Clan to, NegotiationPhase phase,
            IReadOnlyDictionary<SettlementClaimantDecision, ClanVote> votes, int[] prices, int amount, bool periodic, bool? playerChoice = null, NegotiationLogContext log = null)
        {
            try
            {
                string proposalId = Propose(from, to, phase, votes, prices, amount, periodic, log);
                bool accepted = Resolve(proposalId, playerChoice);
                if (!accepted && proposalId != null && Journal.Find(proposalId).Attribute("reason")?.Value is string reason)
                    log?.Issue(reason);
                if (proposalId != null) log?.Detail(CouncilDiagnostics.T("{=MP_NegotiationAgreementLink}This evaluation corresponds to agreement reference {V0}; the recorded outcome is {V1}.",
                    proposalId, CouncilDiagnostics.T(accepted ? "{=MP_NegotiationAccepted}accepted" : "{=MP_NegotiationDeclined}declined")));
                if (accepted)
                    foreach (var d in from.Kingdom.UnresolvedDecisions.OfType<SettlementClaimantDecision>().ToArray())
                    {
                        _behavior.Coordinator.Meetings.RefreshAgreementVotes(d);
                        _behavior.Coordinator.RefreshKingdomAgreements(d);
                    }
                return accepted;
            }
            catch (InvalidOperationException ex)
            {
                if (log != null) log.Issue(ex.Message);
                else CouncilDiagnostics.AgreementRejected(from, to, string.Join(", ", votes.Keys.Select(d => d.Settlement.Name)), amount, ex.Message);
                return false;
            }
        }

        /// <summary>Read the selected compatible ballot; identical support can fulfill several agreements.</summary>
        internal ClanVote Vote(SettlementClaimantDecision d, NegotiationPhase phase, Clan voter)
        {

            string meeting = Meeting(d, phase, voter, false);
            if (meeting == null) return null;
            var clauses = Journal.Entries.Where(e => NegotiationJournal.State(e) == AgreementState.Accepted)
                .SelectMany(e => e.Elements("support")).Where(s => (string)s.Attribute("meeting") == meeting &&
                    (string)s.Attribute("voter") == voter.StringId && s.Attribute("met") == null).ToArray();
            if (clauses.Length == 0) return null;
            var target = ClanById((string)clauses[0].Attribute("candidate"));
            if (target?.Kingdom != d.Kingdom || phase == NegotiationPhase.Kingdom && !Mandates(d).Accepts(voter, target)) return null;
            int weight = clauses.Max(s => (int)s.Attribute("weight"));
            var quote = SettlementVoteCostModel.PayableTier(weight, Math.Max(0, voter.Influence),
                w => SettlementVoteCostModel.QuoteForCommitment(d, voter, w));
            return new ClanVote(voter, quote.Weight > 0 ? target : null, quote.Cost, quote.Weight);
        }

        /// <summary>Bind a faction model to campaign contracts. The model still owns local temporary ballots.</summary>
        internal void Bind(SettlementClaimantDecision d, FiefCouncilModel model, FiefCouncil council)
        {
            model.OfferLog = offer => new NegotiationLogContext(offer.From, offer.To, d.Settlement.Name.ToString(),
                CouncilDiagnostics.T("{=MP_MeetingTitle}Faction meeting"), council.Rounds, offer.Amount, false, offer.Periodic);
            model.NegotiatedVote = c => Vote(d, NegotiationPhase.Faction, c);
            model.CommittedGold = c => Journal.Reserved("gold:" + c.Leader.StringId);
            model.SubmitAgreement = (offer, vote, minimum, manual, log) => Submit(offer.From, offer.To, NegotiationPhase.Faction,
                new Dictionary<SettlementClaimantDecision, ClanVote> { [d] = vote }, new[] { minimum }, offer.Amount, offer.Periodic,
                offer.To == Clan.PlayerClan ? (bool?)manual : null, log);
            model.ValidateAgreements = () => ValidateMeeting(d, NegotiationPhase.Faction, council.Applicants, council.Chair);
            model.RevokeAgreement = voter => CancelSupport(d, NegotiationPhase.Faction, voter);
            model.ProposePlayerAgreement = (offer, vote) =>
            {
                try { return Propose(offer.From, offer.To, NegotiationPhase.Faction,
                    new Dictionary<SettlementClaimantDecision, ClanVote> { [d] = vote }, new[] { 0 }, offer.Amount, offer.Periodic); }
                catch (InvalidOperationException ex)
                { CouncilDiagnostics.AgreementRejected(offer.From, offer.To, d.Settlement.Name.ToString(), offer.Amount, ex.Message); return null; }
            };
            model.AnswerPlayerAgreement = AnswerPlayer;
            if (model.HasManualPlayer && council.Votes.Any(v => v.Voter == Clan.PlayerClan))
                model.ResumePlayerAgreements = () => ResumePlayer(d, NegotiationPhase.Faction, council.Applicants, council.Votes);
        }

        /// <summary>Only an explicit player answer may choose vote strength and accept a pending player-addressed proposal.</summary>
        internal bool AnswerPlayer(string id, ClanVote vote)
        {
            var row = Journal.Find(id);
            if (NegotiationJournal.State(row) != AgreementState.Proposed || (string)row.Attribute("payee") != Clan.PlayerClan.StringId) return false;
            if (vote == null) return Resolve(id, false);
            if (vote.Voter != Clan.PlayerClan || vote.Target?.StringId != (string)row.Attribute("payer") ||
                vote.VoteWeight <= 0 || vote.Influence <= 0 || vote.Influence > vote.Voter.Influence) return false;
            foreach (var s in row.Elements("support"))
            { s.SetAttributeValue("cost", vote.Influence); s.SetAttributeValue("weight", vote.VoteWeight); }
            return Resolve(id, true);
        }

        /// <summary>AI solicitation of the player is disabled. Retire saved unanswered offers without payment.</summary>
        private IEnumerable<CouncilPrompt> ResumePlayer(SettlementClaimantDecision d, NegotiationPhase phase, Clan[] candidates, ClanVote[] votes)
        {
            PruneIneligible();
            yield break;
        }

        /// <summary>An explicit withdrawal terminates the player's whole unperformed agreement; no prior result or reward is reversed.</summary>
        internal void CancelSupport(SettlementClaimantDecision d, NegotiationPhase phase, Clan voter)
        {
            string key = Meeting(d, phase, voter);
            foreach (var row in Journal.Entries.Where(NegotiationJournal.Live).Where(e => e.Elements("support").Any(s =>
                (string)s.Attribute("meeting") == key && (string)s.Attribute("voter") == voter.StringId && s.Attribute("met") == null)).ToArray())
            {
                Journal.Cancel((string)row.Attribute("id"), "PlayerWithdrewSupport");
                CouncilDiagnostics.Agreement(row, ClanById((string)row.Attribute("payer")), ClanById((string)row.Attribute("payee")), null);
            }
        }

        /// <summary>Release whole contracts when a pending candidate leaves; never rewrite completed clauses.</summary>
        internal void ValidateMeeting(SettlementClaimantDecision d, NegotiationPhase phase, Clan[] candidates, Clan chair = null)
        {
            string key = Meeting(d, phase, chair ?? d.ProposerClan);
            foreach (var e in Journal.Entries.Where(NegotiationJournal.Live).ToArray())
                if (e.Elements("support").Any(s => s.Attribute("met") == null &&
                    (string)s.Attribute("meeting") == key &&
                    !candidates.Any(c => c.StringId == (string)s.Attribute("candidate"))))
                {
                    Journal.End((string)e.Attribute("id"), AgreementState.Cancelled, "CandidateWithdrawn");
                    CouncilDiagnostics.Agreement(e, ClanById((string)e.Attribute("payer")), ClanById((string)e.Attribute("payee")), null);
                }
        }

        /// <summary>Record only the related faction's result. Other meetings in the package remain pending.</summary>
        internal void CompleteFaction(SettlementClaimantDecision d, Clan chair, ClanVote[] votes)
        {
            Journal.Complete(Meeting(d, NegotiationPhase.Faction, chair),
                (v, c) => votes.Any(x => x.Voter.StringId == v && x.Target?.StringId == c && x.VoteWeight > 0));
            Process();
        }
        /// <summary>Use the actual kingdom ballot, independently of the ruler's fief award.</summary>
        internal void CompleteKingdom(SettlementClaimantDecision d, IEnumerable<ClanVote> votes)
        {
            var final = votes.ToArray();
            Journal.Complete(Meeting(d, NegotiationPhase.Kingdom, d.ProposerClan),
                (v, c) => final.Any(x => x.Voter.StringId == v && x.Target?.StringId == c && x.VoteWeight > 0));
            Process();
        }

        /// <summary>Price kingdom support using the same opportunity calculator as faction and UI proposals.</summary>
        internal (int Amount, ClanVote Vote) QuoteKingdom(SettlementClaimantDecision d, KingdomCooperationControl control, Clan from, Clan to, int? submittedGift = null, Action<string> trace = null)
            => QuoteKingdomCore(d, control, from, to, submittedGift, trace, null);

        /// <summary>Only synchronous AI batches pass shared inputs; UI quotes always capture fresh native state.</summary>
        private (int Amount, ClanVote Vote) QuoteKingdomCore(SettlementClaimantDecision d, KingdomCooperationControl control,
            Clan from, Clan to, int? submittedGift, Action<string> trace, KingdomOfferInputs batch)
        {
            using var timing = CouncilActionDiagnostics.Measure(CouncilWork.Quote);
            var state = control?.Snapshot?.Invoke();
            if (state == null || !Open(d, NegotiationPhase.Kingdom, from, to))
            { trace?.Invoke(CouncilDiagnostics.OfferReason("MeetingUnavailable")); return (-1, null); }
            var mandates = Mandates(d);
            if (!mandates.Accepts(to, from))
            {
                trace?.Invoke(CouncilDiagnostics.FactionOfferReason(mandates.Nominee(to), mandates.Committed(to)));
                return (-1, null);
            }
            var candidates = state.RemainingCandidates.ToArray();
            var voters = new SettlementAllocationModel().GetEligibleVoters(d).ToArray();
            var power = batch?.Power(voters) ?? new SettlementAllocationModel().CapturePower(d, voters);
            var input = batch == null ? SettlementCooperationModel.Capture(d, candidates, power)(to)
                : batch.Input(candidates, power, to, () => SettlementCooperationModel.Capture(d, candidates, power));
            double Willingness(Clan c) => batch?.Willingness(power, c, () => SettlementInterestModel.CalculateClaimWillingness(c, d, power))
                ?? SettlementInterestModel.CalculateClaimWillingness(c, d, power);
            double own = candidates.Contains(to) ? Willingness(to) : 0;
            int budget = CouncilNegotiationModel.Budget(Willingness(from), from.Gold);
            return FiefSupportPriceModel.QuoteState(from, to, candidates, state.Votes.ToArray(), input, own,
                Math.Max(RemainingBudget(from, budget), submittedGift ?? 0), submittedGift, trace);
        }

        /// <summary>AI and UI proposals share this phase's journal and evaluator. Player recipients answer explicitly;
        /// unattended simulation never accepts for them. Ordinary cooperation remains owned by its original iterator.</summary>
        internal IEnumerable<CouncilPrompt> KingdomOffers(SettlementClaimantDecision d, KingdomCooperationControl control, bool interactive)
        {
            int attempted = 0, accepted = 0, declined = 0;
            var state = control.Snapshot();
            ValidateMeeting(d, NegotiationPhase.Kingdom, state.RemainingCandidates.ToArray());
            if (interactive)
                foreach (var prompt in ResumePlayer(d, NegotiationPhase.Kingdom, state.RemainingCandidates.ToArray(), state.Votes.ToArray())) yield return prompt;
            foreach (var voter in state.Votes.Select(v => v.Voter))
            {
                var signed = Vote(d, NegotiationPhase.Kingdom, voter);
                if (signed != null) control.ApplyAgreement(signed);
            }
            var candidates = control.Snapshot().RemainingCandidates.Where(c => c != Clan.PlayerClan).ToArray();
            // This iterator cannot solicit the player; all remaining work is synchronous until the round boundary.
            // Accepted agreements change local ballots/reservations, not native wealth, influence, holdings or traits.
            var model = new SettlementAllocationModel();
            var inputs = new KingdomOfferInputs(voters => model.CapturePower(d, voters));
            SettlementCooperationModel.Shuffle(candidates, n => MBRandom.RandomInt(n));
            foreach (var from in candidates)
            {
                if (!control.Snapshot().RemainingCandidates.Contains(from)) continue;
                var targets = control.Snapshot().Votes.Where(v => v.Voter != from && v.Voter != Clan.PlayerClan)
                    .Select(v => v.Voter).ToArray();
                SettlementCooperationModel.Shuffle(targets, n => MBRandom.RandomInt(n));
                foreach (var to in targets)
                {
                    state = control.Snapshot();
                    if (!state.RemainingCandidates.Contains(from)) break;
                    var old = state.Votes.Single(v => v.Voter == to);
                    if (old.Target == from) continue;
                    var power = inputs.Power(state.Votes.Select(v => v.Voter).ToArray());
                    int budget = CouncilNegotiationModel.Budget(inputs.Willingness(power, from,
                        () => SettlementInterestModel.CalculateClaimWillingness(from, d, power)), from.Gold);
                    int amount = CouncilNegotiationModel.Bid(RemainingBudget(from, budget), budget, old.VoteWeight, 0,
                        FactionManager.GetRelationBetweenClans(from, to), FiefCouncilModel.Related(from, to),
                        Math.Max(1, state.Rounds.Count + 1), MBRandom.RandomInt(10000));
                    if (amount == 0) continue;
                    attempted++;
                    using var log = new NegotiationLogContext(from, to, d.Settlement.Name.ToString(),
                        CouncilDiagnostics.T("{=MP_ElectionVoting}Council vote"), Math.Max(1, state.Rounds.Count), amount, false);
                    var mandates = Mandates(d);
                    if (!mandates.Accepts(to, from))
                    {
                        declined++;
                        log.Reject(mandates.Committed(to) ? "FactionPromiseBinding" : "FactionAbstentionConstraint",
                            CouncilDiagnostics.FactionRefusal(mandates.Nominee(to), mandates.Committed(to)));
                        continue;
                    }
                    var quote = QuoteKingdomCore(d, control, from, to, amount, log.DetailsEnabled ? log.Detail : (Action<string>)null, inputs);
                    if (quote.Amount < 0 || quote.Vote == null)
                    {
                        declined++;
                        log.Reject("NoFeasibleQuoteWithinBudgetOrIneligible");
                        continue;
                    }
                    bool signedOffer = Submit(from, to, NegotiationPhase.Kingdom, new Dictionary<SettlementClaimantDecision, ClanVote> { [d] = quote.Vote },
                        new[] { quote.Amount }, amount, false, null, log);
                    if (signedOffer) accepted++; else declined++;
                    log.Complete(CouncilDiagnostics.T("{=MP_NegotiationDecision}The whole offer was {V0}. Quoted minimum: {V1}; offered amount: {V2}. Existing commitments and resources were checked separately; no payment is made at this point.",
                        CouncilDiagnostics.T(signedOffer ? "{=MP_NegotiationAccepted}accepted" : "{=MP_NegotiationDeclined}declined"), CouncilDiagnostics.OfferMinimumText(quote.Amount), amount));
                    if (signedOffer)
                        foreach (var voter in control.Snapshot().Votes.Select(v => v.Voter).ToArray())
                        {
                            var signed = Vote(d, NegotiationPhase.Kingdom, voter);
                            if (signed != null) control.ApplyAgreement(signed);
                        }
                }
            }
            CouncilDiagnostics.NegotiationRound(d, control.Snapshot().Rounds.Count, attempted, accepted, declined);
        }

        /// <summary>Decision cleanup preserves contracts and recorded outcomes until every related meeting ends.</summary>
        internal void EndIssue(SettlementClaimantDecision d, string reason = "DecisionCancelled")
        { Journal.EndIssue(d.Kingdom.StringId, d.Settlement.StringId, reason); _kingdomMandates.Remove(d); Process(); }

        /// <summary>Contracts bind the original leaders and realm. A succession or loss of voter eligibility releases unfinished obligations.</summary>
        internal bool Valid(XElement e)
        {
            var from = ClanById((string)e.Attribute("payer"));
            var to = ClanById((string)e.Attribute("payee"));
            return from?.IsEliminated == false && to?.IsEliminated == false && from.Kingdom != null &&
                !from.IsUnderMercenaryService && !to.IsUnderMercenaryService &&
                from.Kingdom == to.Kingdom && from.Kingdom.StringId == (string)e.Attribute("realm") &&
                from.Leader?.IsDead == false && to.Leader?.IsDead == false &&
                from.Leader.StringId == (string)e.Attribute("fromHero") && to.Leader.StringId == (string)e.Attribute("toHero");
        }

        /// <summary>Discard ineligible commitments before comparing or reserving, without dispatching a payment callback.</summary>
        private void PruneIneligible()
        {
            foreach (var row in Journal.Entries.Where(NegotiationJournal.Live).Where(e => !Valid(e) || NegotiationJournal.State(e) == AgreementState.Proposed &&
                (string)e.Attribute("payee") == Clan.PlayerClan?.StringId).ToArray())
            {
                Journal.Cancel((string)row.Attribute("id"), "ParticipantIneligible");
                CouncilDiagnostics.Agreement(row, ClanById((string)row.Attribute("payer")), ClanById((string)row.Attribute("payee")), null);
            }
        }

        /// <summary>Daily validation also reconciles missing/cancelled decisions after load, without replaying payments.</summary>
        internal void Process()
        {
            PruneIneligible();
            // Load reconciliation uses native queue identity and saved meeting results, never stale iterator objects.
            foreach (var issue in Journal.ActiveIssues.ToArray())
            {
                string realm = (string)issue.Attribute("realm"), site = (string)issue.Attribute("site");
                var kingdom = Kingdom.All.FirstOrDefault(k => k.StringId == realm);
                var d = kingdom?.UnresolvedDecisions.OfType<SettlementClaimantDecision>().FirstOrDefault(x => x.Settlement.StringId == site);
                if (d == null) { Journal.EndIssue(realm, site, "DecisionMissingOnReconciliation"); continue; }
                foreach (var m in _behavior.Schedule.Find(d)?.Elements("meeting").Where(FiefSchedule.Terminal) ?? Enumerable.Empty<XElement>())
                {
                    var votes = m.Element("session")?.Elements("bloc").Elements("vote").ToArray() ?? Array.Empty<XElement>();
                    Journal.Complete((string)issue.Attribute("id") + ":Faction:" + (string)m.Attribute("chair"),
                        (v, c) => votes.Any(x => (string)x.Attribute("by") == v && (string)x.Attribute("for") == c && (int)x.Attribute("weight") > 0),
                        FiefSchedule.Done(m) ? "MeetingCompleted" : "MeetingExpired");
                }
            }
            _payments.Process(Journal, CouncilArchive.Day, Valid, id => HeroById(id)?.Gold ?? 0,
                (from, to, amount) => GiveGoldAction.ApplyBetweenCharacters(HeroById(from), HeroById(to), amount, true),
                (e, error) => CouncilDiagnostics.Agreement(e, ClanById((string)e.Attribute("payer")), ClanById((string)e.Attribute("payee")), error));
        }
    }
}
