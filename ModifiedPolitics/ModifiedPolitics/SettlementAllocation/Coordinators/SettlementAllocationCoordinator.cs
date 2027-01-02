// Settlement allocation workflow. The kingdom owns pending decisions and the behavior owns claims.
using System;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Behaviors;
using ModifiedPolitics.SettlementAllocation.Persistence;
using ModifiedPolitics.SettlementAllocation.UI;
using TaleWorlds.Library;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Notifications;
using System.Collections.Generic;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using TaleWorlds.CampaignSystem.Settlements;
using ModifiedPolitics.SettlementAllocation.Behaviors;
using ModifiedPolitics.SettlementAllocation.Models;
using ModifiedPolitics.SettlementAllocation.Patches;
using ModifiedPolitics.SettlementAllocation.Services;
using ModifiedPolitics.SettlementAllocation.Presentation;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Coordinators
{
    internal sealed class SettlementAllocationCoordinator
    {
        private readonly HashSet<Settlement> _adding = new HashSet<Settlement>();
        private readonly Dictionary<SettlementClaimantDecision, SettlementElectionResult> _elections = new Dictionary<SettlementClaimantDecision, SettlementElectionResult>();
        private readonly SettlementAllocationBehavior _behavior;
        private readonly SettlementAllocationModel _model = new SettlementAllocationModel();
        private readonly HashSet<SettlementClaimantDecision> _preparing = new HashSet<SettlementClaimantDecision>();
        private readonly HashSet<SettlementClaimantDecision> _failedPreparation = new HashSet<SettlementClaimantDecision>();
        private readonly HashSet<SettlementClaimantDecision> _failedAutomaticResolution = new HashSet<SettlementClaimantDecision>();
        private readonly HashSet<SettlementClaimantDecision> _resolutionAttempts = new HashSet<SettlementClaimantDecision>();
        private readonly HashSet<SettlementClaimantDecision> _resolving = new HashSet<SettlementClaimantDecision>();
        private readonly SettlementResolutionModel _resolutionModel = new SettlementResolutionModel();
        private readonly SettlementResolutionService _resolutionService = new SettlementResolutionService();
        private readonly SettlementAllocationService _service = new SettlementAllocationService();
        private readonly Dictionary<SettlementClaimantDecision, CouncilRoundSession> _kingdomSessions = new Dictionary<SettlementClaimantDecision, CouncilRoundSession>();
        private readonly Dictionary<SettlementClaimantDecision, KingdomCooperationControl> _kingdomControls = new Dictionary<SettlementClaimantDecision, KingdomCooperationControl>();
        private readonly HashSet<SettlementClaimantDecision> _kingdomNoticeChecked = new HashSet<SettlementClaimantDecision>();

        internal SettlementAllocationCoordinator(SettlementAllocationBehavior behavior)
        {
            _behavior = behavior;
            Meetings = new FiefMeetingCoordinator(behavior, _service);
        }

        internal FiefMeetingCoordinator Meetings { get; }
        /// <summary>Loading cannot retain iterators, native references or cached ballots from the previous campaign state.</summary>
        internal void ResetSessions()
        {
            Meetings.Reset();
            foreach (var session in _kingdomSessions.Values.ToArray()) session.Dispose();
            _kingdomSessions.Clear();
            _kingdomControls.Clear();
            _elections.Clear();
            _adding.Clear();
            _preparing.Clear();
            _failedPreparation.Clear();
            _failedAutomaticResolution.Clear();
            _resolutionAttempts.Clear();
            _resolving.Clear();
            _kingdomNoticeChecked.Clear();
        }
        private Clan[][] Rosters(SettlementClaimantDecision d) => Meetings.Rosters(d);
        private void BeginMeetings(SettlementClaimantDecision d, PlayerClaimState? state, string reason)
        {
            if (state.HasValue) _behavior.SetClaimState(d.Settlement, state.Value);
            Meetings.Begin(d);
            SettlementAllocationDiagnostics.ClaimStage(d, reason);
            EndNotice(d.Settlement);
        }

        /// <summary>Daily event alone advances scheduled council dates. Hourly election checks cannot start meetings.</summary>
        internal void DailyMeetings() => Meetings.Tick();

        internal static SettlementAllocationCoordinator Current =>
            Campaign.Current?.GetCampaignBehavior<SettlementAllocationBehavior>()?.Coordinator;

        internal event Action<SettlementResolutionResult> ElectionResolved;

        internal bool IsEnabled =>
            SettlementAllocationPatches.IsReady
            && SettlementResolutionModel.IsReady
            && SettlementElectionPrefabExtension.IsReady;

        /// <summary>Recognizes the exact native allocation decision when takeover is ready.</summary>
        internal bool Handles(KingdomDecision decision)
        {
            return IsEnabled && decision?.GetType() == typeof(SettlementClaimantDecision);
        }


        /// <summary>Prevents duplicate proposals before the native charge and during proposal callbacks.</summary>
        internal bool TryBeginAddition(Kingdom kingdom, SettlementClaimantDecision decision)
        {
            if (kingdom.UnresolvedDecisions.OfType<SettlementClaimantDecision>()
                .Any(existing => existing.Settlement == decision.Settlement))
                return false;

            return _adding.Add(decision.Settlement);
        }

        /// <summary>Releases admission, initializing only a successful new native queue insertion.</summary>
        internal void EndAddition(Kingdom kingdom, SettlementClaimantDecision decision, bool completed)
        {
            _adding.Remove(decision.Settlement);
            if (!completed || !kingdom.UnresolvedDecisions.Contains(decision))
                return;

            _behavior.Councils.ClearPledges(decision);
            _behavior.Schedule.Create(decision, Rosters(decision), FiefSchedule.Now);
            SettlementAllocationDiagnostics.Queued(decision);
            if (GetCancellationReason(decision) != null)
                return;

            _behavior.Stances.Ensure(decision);
            if (_model.RequiresPlayerClaimInquiry(decision))
            {
                if (!_service.TrySetTriggerTime(decision, _model.GetClaimDeadline()))
                    return;

                _behavior.SetClaimState(decision.Settlement, PlayerClaimState.Pending);
                SettlementAllocationDiagnostics.ClaimStage(decision, "Pending");
                _service.EnsureNotice(decision);
            }
            else
                ScheduleElection(decision, null, "NoPlayerInquiry");
        }

        /// <summary>Checks whether the saved notice still represents a current, eligible claim window.</summary>
        internal bool IsClaimNoticeValid(Settlement settlement)
        {
            var decision = FindPendingClaim(settlement);
            return decision != null && decision.TriggerTime.IsFuture;
        }

        /// <summary>Open a claim inquiry from the map and enter an available player-led meeting after either answer.</summary>
        internal void OpenClaimInquiry(SettlementClaimMapNotification notice)
        {
            if (!IsClaimNoticeValid(notice.Settlement) || InformationManager.IsAnyInquiryActive())
                return;

            var expected = FindPendingClaim(notice.Settlement);
            void Answer(PlayerClaimState state, string reason)
            {
                Respond(expected, state, reason);
                // A player chair can convene immediately. Other members continue
                // to wait until their own faction leader calls the meeting.
                if (expected != null && Meetings.CanConvene(expected)) FactionCouncilScreen.Show(expected);
            }
            _service.ShowClaimInquiry(notice,
                () => Answer(PlayerClaimState.Claim, "Claim"),
                () => Answer(PlayerClaimState.NotClaim, "Declined"));
        }

        /// <summary>Reuse the map notice inquiry and response path before opening the player chair's council.</summary>
        internal void OpenClaimInquiryForCouncil(SettlementClaimantDecision decision)
        {
            if (InformationManager.IsAnyInquiryActive() || !Meetings.CanAnswerAndConvene(decision)) return;
            var notice = new SettlementClaimMapNotification(decision.Settlement, decision.Kingdom);
            void Answer(PlayerClaimState state, string reason)
            {
                if (!Meetings.CanAnswerAndConvene(decision)) return;
                Respond(decision, state, reason);
                if (Meetings.CanConvene(decision)) FactionCouncilScreen.Show(decision);
            }
            _service.ShowClaimInquiry(notice,
                () => Answer(PlayerClaimState.Claim, "Claim"),
                () => Answer(PlayerClaimState.NotClaim, "Declined"));
        }

        /// <summary>Uses the same response path for a manual map notice dismissal.</summary>
        internal void DeclineClaim(SettlementClaimMapNotification notice) =>
            Respond(FindPendingClaim(notice.Settlement), PlayerClaimState.NotClaim, "Dismissed");

        private SettlementClaimantDecision FindPendingClaim(Settlement settlement)
        {
            if (!IsEnabled || settlement == null ||
                !_behavior.TryGetClaimState(settlement, out var state) || state != PlayerClaimState.Pending)
                return null;

            var decision = Clan.PlayerClan?.Kingdom?.UnresolvedDecisions
                .OfType<SettlementClaimantDecision>()
                .FirstOrDefault(candidate => candidate.Settlement == settlement && Handles(candidate));
            return decision != null && GetCancellationReason(decision) == null &&
                _model.RequiresPlayerClaimInquiry(decision) ? decision : null;
        }

        private void Respond(SettlementClaimantDecision expected, PlayerClaimState state, string reason)
        {
            if (expected == null || !ReferenceEquals(expected, FindPendingClaim(expected.Settlement)) ||
                !expected.TriggerTime.IsFuture)
                return;

            ScheduleElection(expected, state, reason);
        }

        /// <summary>Commits the native date before the choice, then retires the saved notice.</summary>
        private void ScheduleElection(SettlementClaimantDecision decision, PlayerClaimState? state, string reason)
        {
            if (_behavior.Schedule.Has(decision))
            {
                BeginMeetings(decision, state, reason);
                return;
            }
            if (!_service.TrySetTriggerTime(decision, _model.GetElectionTime()))
                return;

            if (state.HasValue)
                _behavior.SetClaimState(decision.Settlement, state.Value);

            SettlementAllocationDiagnostics.ClaimStage(decision, reason);
            if (state.HasValue)
                EndNotice(decision.Settlement);
        }

        /// <summary>Advances native queued decisions. Existing dates survive load unchanged.</summary>
        internal void Tick()
        {
            if (!IsEnabled)
                return;

            _behavior.PruneOrphanedClaims();
            _failedAutomaticResolution.RemoveWhere(decision => !decision.Kingdom.UnresolvedDecisions.Contains(decision));
            _failedPreparation.RemoveWhere(decision => !decision.Kingdom.UnresolvedDecisions.Contains(decision));
            _kingdomNoticeChecked.RemoveWhere(decision => !decision.Kingdom.UnresolvedDecisions.Contains(decision));
            _service.PruneElectionNotices();
            foreach (var decision in _elections.Keys.Where(item => !item.Kingdom.UnresolvedDecisions.Contains(item)).ToArray())
                ForgetElection(decision);
            foreach (var kingdom in Kingdom.All)
            {
                CancelInvalidDecisions(kingdom);
                foreach (var decision in kingdom.UnresolvedDecisions.OfType<SettlementClaimantDecision>().ToArray())
                {
                    if (!Handles(decision) || !kingdom.UnresolvedDecisions.Contains(decision))
                        continue;

                    if (kingdom == Clan.PlayerClan?.Kingdom &&
                        _behavior.TryGetClaimState(decision.Settlement, out var state) &&
                        state == PlayerClaimState.Pending)
                    {
                        if (!decision.TriggerTime.IsFuture)
                            ScheduleElection(decision, PlayerClaimState.NotClaim, "TimedOut");
                        else if (!_model.RequiresPlayerClaimInquiry(decision))
                            ScheduleElection(decision, PlayerClaimState.NotClaim, "EligibilityLost");
                        else
                            _service.EnsureNotice(decision);

                        continue;
                    }

                    if (!_behavior.Schedule.Ready(decision)) continue;

                    // Restore missing pre-existing phase notifications once per loaded campaign; a manual dismissal
                    // is not recreated on every tick. Native saved notices are deduplicated by decision identity.
                    if (_behavior.Schedule.Has(decision) && decision.TriggerTime.IsFuture &&
                        kingdom == Clan.PlayerClan?.Kingdom && CanOpenElection(decision) && _kingdomNoticeChecked.Add(decision))
                        _service.EnsureKingdomVoteNotice(decision);

                    if (TryGetElection(decision, out var existing))
                    {
                        if (existing.PreparedRuler != kingdom.RulingClan ||
                            (existing.RequiresPlayerVote && !CanOpenElection(decision)))
                            CheckSnapshot(existing);
                        continue;
                    }

                    if (!decision.TriggerTime.IsFuture && !RequiresRulerDecision(decision) && !_failedAutomaticResolution.Contains(decision))
                    {
                        PrepareElection(decision, false);
                        if (!TryGetElection(decision, out var automatic) || !TryResolveElection(automatic))
                        {
                            _failedAutomaticResolution.Add(decision);
                            _elections.Remove(decision);
                        }
                    }
                }
            }
        }

        /// <summary>Reports the non-replayable native write boundary to the active interface.</summary>
        internal bool HasStartedWriting(SettlementClaimantDecision decision) => _resolutionAttempts.Contains(decision);

        private bool IsClaimPending(SettlementClaimantDecision decision) =>
            decision.Kingdom == Clan.PlayerClan?.Kingdom &&
            _behavior.TryGetClaimState(decision.Settlement, out var state) && state == PlayerClaimState.Pending;

        /// <summary>Allows the native map screen to require the ruler's decision after the formal deadline.</summary>
        internal bool RequiresRulerDecision(SettlementClaimantDecision decision) =>
            !decision.TriggerTime.IsFuture && Clan.PlayerClan != null &&
            decision.Kingdom.RulingClan == Clan.PlayerClan && CanOpenElection(decision);

        /// <summary>Captures live votes at actual UI entry or automatic resolution, never for a notice.</summary>
        private void PrepareElection(SettlementClaimantDecision decision, bool interactive, SettlementElectionResult prepared = null)
        {
            if (!_behavior.Schedule.Ready(decision) || !Handles(decision) || !decision.Kingdom.UnresolvedDecisions.Contains(decision) ||
                GetCancellationReason(decision) != null || IsClaimPending(decision) ||
                _failedPreparation.Contains(decision) || _failedAutomaticResolution.Contains(decision) ||
                _elections.ContainsKey(decision) || !_preparing.Add(decision))
                return;

            try
            {
                PlayerClaimState? choice = null;
                if (decision.Kingdom == Clan.PlayerClan?.Kingdom &&
                    _behavior.TryGetClaimState(decision.Settlement, out var state))
                    choice = state;

                _behavior.Stances.Ensure(decision);
                var result = SettlementElectionPreparationModel.PrepareOnce(interactive, !decision.TriggerTime.IsFuture,
                    RequiresRulerDecision(decision), IsClaimPending(decision), false, _elections, decision,
                    () => prepared ?? _model.CalculateElection(decision, choice, interactive, _behavior.Councils.Read(decision)));
                if (result == null) return;
                // This is a formal vote, never a notice or preview. Store its outcome before any native event.
                if (result.Councils.Length > 0 && !_behavior.Councils.Contains(decision))
                {
                    if (!SnapshotMatches(result))
                    {
                        _elections.Remove(decision);
                        return;
                    }
                    if (_behavior.Schedule.Has(decision)) _behavior.Councils.Record(result);
                    else CouncilSettlementService.Confirm(_behavior.Councils, result);
                }
                SettlementAllocationDiagnostics.ElectionPrepared(result, choice == PlayerClaimState.Claim);
                SettlementAllocationDiagnostics.PlayerElectionAction(decision,
                    !interactive ? "AutomaticDeadline" : RequiresRulerDecision(decision) ? "ForcedEntry" : "Opened", null, 0, 0);
            }
            catch (Exception exception)
            {
                _elections.Remove(decision);
                if (_failedPreparation.Add(decision))
                    SettlementAllocationDiagnostics.ElectionFailed(decision, exception);
            }
            finally
            {
                _preparing.Remove(decision);
            }
        }


        /// <summary>Returns the cached snapshot without re-running randomized preparation.</summary>
        internal bool TryGetElection(SettlementClaimantDecision decision, out SettlementElectionResult result)
        {
            result = null;
            return Handles(decision) && decision.Kingdom.UnresolvedDecisions.Contains(decision) &&
                _elections.TryGetValue(decision, out result) && result != null;
        }

        /// <summary>Drops runtime data when the native decision ends.</summary>
        internal void ForgetElection(SettlementClaimantDecision decision)
        {
            if (_resolving.Contains(decision))
                return;

            _elections.Remove(decision);
            _resolutionAttempts.Remove(decision);
            if (!decision.Kingdom.UnresolvedDecisions.Contains(decision))
            {
                _failedPreparation.Remove(decision);
                _failedAutomaticResolution.Remove(decision);
                _service.PruneElectionNotices();
            }
        }

        /// <summary>Checks live ownership, timing, and authorization before displaying interactive options.</summary>
        internal bool CanOpenElection(SettlementClaimantDecision decision)
        {
            var player = Clan.PlayerClan;
            if (!_behavior.Schedule.Ready(decision) || !Handles(decision) || player == null || player.Kingdom != decision.Kingdom ||
                !decision.Kingdom.UnresolvedDecisions.Contains(decision) ||
                GetCancellationReason(decision) != null || _resolutionAttempts.Contains(decision) ||
                (_behavior.TryGetClaimState(decision.Settlement, out var state) && state == PlayerClaimState.Pending))
                return false;

            bool ruler = decision.Kingdom.RulingClan == player;
            if (!_behavior.Schedule.Has(decision) && !ruler && !decision.TriggerTime.IsFuture && !_elections.ContainsKey(decision))
                return false;

            return ruler ||
                (_model.GetEligibleVoters(decision).Contains(player) &&
                    (!_elections.TryGetValue(decision, out var election) || election?.RequiresPlayerVote == true));
        }

        /// <summary>Open a single campaign-local interactive kingdom session and commit only its final outcome.</summary>
        internal CouncilRoundSession OpenKingdomSession(SettlementClaimantDecision decision)
        {
            if (_kingdomSessions.TryGetValue(decision, out var existing)) return existing;
            if (!CanOpenElection(decision) || _elections.ContainsKey(decision)) return null;
            var control = new KingdomCooperationControl();
            SettlementElectionResult completed = null;
            Clan recipient = null;
            PlayerClaimState? claim = _behavior.TryGetClaimState(decision.Settlement, out var state) ? state : (PlayerClaimState?)null;
            _behavior.Stances.Ensure(decision);
            var source = _model.PrepareKingdom(decision, claim, value => completed = value, control, value => recipient = value);
            var session = new CouncilRoundSession(source, () =>
            {
                var election = OpenElection(decision, completed) ?? throw new InvalidOperationException("KingdomElectionUnavailable");
                bool resolved;
                if (decision.Kingdom.RulingClan == Clan.PlayerClan)
                {
                    var choice = PreviewPlayerRuling(election).FirstOrDefault(row => row.Candidate == recipient && row.Blocked == null);
                    resolved = choice != null && SubmitPlayerRuling(election, choice);
                }
                else resolved = TryResolveElection(election, playerParticipated: true);
                if (!resolved) throw new InvalidOperationException("KingdomResolutionFailed");
            }, () => { _kingdomSessions.Remove(decision); _kingdomControls.Remove(decision); });
            session.IsValid = () => CanOpenElection(decision);
            _kingdomSessions.Add(decision, session);
            _kingdomControls.Add(decision, control);
            Campaign.Current.TimeControlMode = CampaignTimeControlMode.Stop;
            try { session.Start(); }
            catch { session.Dispose(); throw; }
            return session;
        }

        internal bool HasKingdomSession(SettlementClaimantDecision d) => _kingdomSessions.ContainsKey(d);
        /// <summary>Expose the common quote to the player package UI only during a paused kingdom session.</summary>
        internal (int Amount, ClanVote Vote) QuoteKingdomOffer(SettlementClaimantDecision d, Clan from, Clan to, int? gift = null, Action<string> trace = null) =>
            _kingdomSessions.TryGetValue(d, out var session) && session.CanInteract && _kingdomControls.TryGetValue(d, out var control)
                ? _behavior.Negotiations.QuoteKingdom(d, control, from, to, gift, trace) : (-1, null);

        /// <summary>Refresh all selected contracts after a package submission without advancing a round.</summary>
        internal void RefreshKingdomAgreements(SettlementClaimantDecision d)
        {
            if (!_kingdomControls.TryGetValue(d, out var control) || control.Snapshot == null) return;
            foreach (var voter in control.Snapshot().Votes.Select(v => v.Voter).ToArray())
            {
                var vote = _behavior.Negotiations.Vote(d, NegotiationPhase.Kingdom, voter);
                if (vote != null) control.ApplyAgreement(vote);
            }
        }
        internal bool IsScheduledKingdomVote(SettlementClaimantDecision d) => _behavior.Schedule.Has(d) && _behavior.Schedule.Ready(d);
        internal CouncilPrompt KingdomState(SettlementClaimantDecision d)
        {
            if (!_kingdomControls.TryGetValue(d, out var control) || control.Snapshot == null) return null;
            var state = control.Snapshot();
            return new CouncilPrompt { Question = CouncilQuestion.RoundBoundary, Round = state.Rounds.Count,
                PublicVotes = state.Votes.ToArray(), Candidates = state.RemainingCandidates.ToArray(),
                Published = Array.Empty<CouncilOffer>(), Options = Array.Empty<object>() };
        }

        internal ClanVote[] QuoteKingdomSupport(SettlementClaimantDecision d, Clan target)
        {
            if (!_kingdomSessions.TryGetValue(d, out var session) || !session.CanInteract ||
                !_kingdomControls.TryGetValue(d, out var control) || control.Snapshot == null) return Array.Empty<ClanVote>();
            var state = control.Snapshot();
            var player = Clan.PlayerClan;
            if (!state.RemainingCandidates.Contains(target) || target == player || state.RemainingCandidates.Contains(player))
                return Array.Empty<ClanVote>();
            return Enumerable.Range(1, 4).Select(weight => new ClanVote(player, target,
                SettlementVoteCostModel.QuoteForCommitment(d, player, weight), weight))
                .Where(vote => vote.Influence > 0 && vote.Influence <= player.Influence).ToArray();
        }

        internal bool ApplyKingdomSupport(SettlementClaimantDecision d, Clan target, int weight, int cost) =>
            QuoteKingdomSupport(d, target).Any(v => v.VoteWeight == weight && v.Influence == cost) &&
            _kingdomControls[d].Replace(new ClanVote(Clan.PlayerClan, target, cost, weight));

        internal bool CanRevokeKingdomSupport(SettlementClaimantDecision d) =>
            _kingdomSessions.TryGetValue(d, out var session) && session.CanInteract &&
            _kingdomControls.TryGetValue(d, out var control) && control.Snapshot != null &&
            !control.Snapshot().RemainingCandidates.Contains(Clan.PlayerClan) &&
            control.Snapshot().Votes.Any(v => v.Voter == Clan.PlayerClan && v.VoteWeight > 0);
        /// <summary>Explicit withdrawal also terminates the related unperformed whole agreement.</summary>
        internal bool RevokeKingdomSupport(SettlementClaimantDecision d)
        {
            if (!CanRevokeKingdomSupport(d)) return false;
            _behavior.Negotiations.CancelSupport(d, NegotiationPhase.Kingdom, Clan.PlayerClan);
            return _kingdomControls[d].Replace(new ClanVote(Clan.PlayerClan, null, 0, 0));
        }
        /// <summary>Candidate withdrawal releases incompatible promises without rewriting faction results.</summary>
        internal bool WithdrawKingdomCandidacy(SettlementClaimantDecision d)
        {
            if (!_kingdomSessions.TryGetValue(d, out var session) || !session.CanInteract ||
                !_kingdomControls.TryGetValue(d, out var control) || control.Withdraw?.Invoke() != true) return false;
            _behavior.Negotiations.ValidateMeeting(d, NegotiationPhase.Kingdom, control.Snapshot().RemainingCandidates.ToArray());
            return true;
        }

        /// <summary>Only an accepted interactive entry may ask questions. Never create a duplicate simulation on refresh.</summary>
        internal IEnumerable<CouncilPrompt> Questions(SettlementClaimantDecision decision, Action<SettlementElectionResult> finish)
        {
            if (!CanOpenElection(decision)) yield break;
            if (_elections.TryGetValue(decision, out var cached) && CheckSnapshot(cached))
            {
                finish(cached);
                yield break;
            }
            PlayerClaimState? choice = _behavior.TryGetClaimState(decision.Settlement, out var state)
                ? state : (PlayerClaimState?)null;
            _behavior.Stances.Ensure(decision);
            foreach (var question in _model.Prepare(decision, choice, true, _behavior.Councils.Read(decision), finish))
                yield return question;
        }

        /// <summary>Ruling refreshes must reuse a live result without reopening the council.</summary>
        internal SettlementElectionResult OpenElection(SettlementClaimantDecision decision) =>
            CanOpenElection(decision) && TryGetElection(decision, out var existing) && CheckSnapshot(existing)
                ? existing : null;

        /// <summary>Publish the fully answered meeting only while its native decision remains actionable.</summary>
        internal SettlementElectionResult OpenElection(SettlementClaimantDecision decision, SettlementElectionResult prepared)
        {
            if (!CanOpenElection(decision) || prepared == null || prepared.Decision != decision || !SnapshotMatches(prepared))
                return null;

            PrepareElection(decision, true, prepared);
            if (!TryGetElection(decision, out var election))
                return null;
            if (election.RequiresPlayerVote || SettlementResolutionModel.GetLegalRecipients(election, decision.Kingdom.RulingClan).Count > 0)
                return election;

            _elections.Remove(decision);
            return null;
        }

        /// <summary>Prices a permitted ordinary vote through the native perk-aware API.</summary>
        internal int GetPlayerVoteCost(SettlementElectionResult election, Clan target, int weight)
        {
            var player = Clan.PlayerClan;
            if (!election.RequiresPlayerVote || !election.EligibleVoters.Contains(player) ||
                !_model.GetEligibleVoters(election.Decision).Contains(player))
                return -1;

            if (election.PreparedPlayerVote != null && (!FixedIntentMatches(election) ||
                election.PreparedPlayerVote.Target != target || election.PreparedPlayerVote.VoteWeight != weight))
                return -1;

            if (weight == 0)
                return target == null ? 0 : -1;

            if (weight < 1 || weight > SettlementVoteCostModel.MaxWeight || !election.ClaimantClans.Contains(target) ||
                !_model.GetEligibleClans(election.Decision).Contains(target) ||
                (election.ClaimantClans.Contains(player) && target != player))
                return -1;

            int quote = SettlementVoteCostModel.QuoteForCommitment(election.Decision, player, weight); return quote > 0 ? quote : -1;
        }

        /// <summary>Replaces the immutable tally once without changing or rerolling AI votes.</summary>
        internal bool SubmitPlayerVote(SettlementElectionResult election, Clan target, int weight)
        {
            if (election.Decision.Kingdom.RulingClan == Clan.PlayerClan || !CanOpenElection(election.Decision) || !TryGetElection(election.Decision, out var cached) ||
                !ReferenceEquals(election, cached) || !CheckSnapshot(election))
                return false;

            int cost = GetPlayerVoteCost(election, target, weight);
            if (cost < 0 || (cost > 0 && !(Clan.PlayerClan.Influence >= cost)))
                return false;

            var complete = election.WithPlayerVote(new ClanVote(Clan.PlayerClan, target, cost, weight));
            _elections[election.Decision] = complete;
            SettlementAllocationDiagnostics.PlayerElectionAction(election.Decision, "PlayerVoteConfirmed", target, cost, weight);

            bool resolved = TryResolveElection(complete, playerParticipated: true);
            if (!resolved && !_resolutionAttempts.Contains(election.Decision))
                _elections[election.Decision] = election;
            return resolved;
        }

        /// <summary>Quotes the current cached election without changing votes or executing a ruling.</summary>
        internal IReadOnlyList<SettlementRulingEvaluation> PreviewPlayerRuling(SettlementElectionResult election)
        {
            if (!CanOpenElection(election.Decision) || election.RequiresPlayerVote ||
                election.Decision.Kingdom.RulingClan != Clan.PlayerClan ||
                !_elections.TryGetValue(election.Decision, out var cached) || !ReferenceEquals(election, cached) ||
                !SnapshotMatches(election))
                return Array.Empty<SettlementRulingEvaluation>();

            return _resolutionModel.Preview(election, Clan.PlayerClan);
        }

        /// <summary>Submits the displayed quote through the same preflight as an automatic ruling.</summary>
        internal bool SubmitPlayerRuling(SettlementElectionResult election, SettlementRulingEvaluation shown) =>
            shown != null && TryResolveElection(election, shown);

        private bool SnapshotMatches(SettlementElectionResult election) => SnapshotProblem(election) == null;

        /// <summary>Checks structural identities before requoting a possibly departed or dead player's leader.</summary>
        private string SnapshotProblem(SettlementElectionResult election)
        {
            var decision = election.Decision;
            if (election.PreparedRuler != decision.Kingdom.RulingClan) return "RulerChanged";
            if (!new HashSet<Clan>(_model.GetEligibleClans(decision)).SetEquals(election.EligibleClans) ||
                !new HashSet<Clan>(_model.GetEligibleVoters(decision)).SetEquals(election.EligibleVoters)) return "EligibilityChanged";
            return FixedIntentMatches(election) ? null : "FixedIntentChanged";
        }

        /// <summary>Requotes only the fixed seed; a genuine price/affordability change requires explicit re-entry, never a silent ballot replacement.</summary>
        private static bool FixedIntentMatches(SettlementElectionResult election)
        {
            var prepared = election.PreparedPlayerVote;
            if (prepared == null) return true;
            if (election.HasCouncilVote(prepared.Voter))
                return prepared.VoteWeight == 0 ? prepared.Target == null && prepared.Influence == 0 :
                    prepared.Target != null && election.ClaimantClans.Contains(prepared.Target) &&
                    prepared.Influence <= prepared.Voter.Influence &&
                    prepared.Influence == SettlementVoteCostModel.QuoteForCommitment(election.Decision, prepared.Voter, prepared.VoteWeight);
            var current = SettlementVoteCostModel.HighestPayablePlayerVote(prepared.Voter, prepared.Voter.Influence,
                weight => SettlementVoteCostModel.QuoteForCommitment(election.Decision, prepared.Voter, weight));
            return election.MatchesPreparedVote(current.Target, current.VoteWeight, current.Influence);
        }

        /// <summary>Invalidates only a real live condition change; UI refresh never prepares another simulation.</summary>
        internal bool ValidateOpenSnapshot(SettlementElectionResult election) =>
            _elections.TryGetValue(election.Decision, out var cached) && ReferenceEquals(cached, election) && CheckSnapshot(election);

        private bool CheckSnapshot(SettlementElectionResult election)
        {
            string problem = SnapshotProblem(election);
            if (problem == null)
                return true;

            var decision = election.Decision;
            _elections.Remove(decision);
            SettlementAllocationDiagnostics.ResolutionRejected(decision, problem);
            return false;
        }

        /// <summary>Resolves complete ordinary voting once. Interactive choices remain pending until supplied explicitly.</summary>
        internal bool TryResolveElection(SettlementElectionResult election, SettlementRulingEvaluation shown = null,
            bool playerParticipated = false)
        {
            var decision = election.Decision;
            if (!_behavior.Schedule.Ready(decision) || !Handles(decision) || !decision.Kingdom.UnresolvedDecisions.Contains(decision) ||
                election.RequiresPlayerVote || !_elections.TryGetValue(decision, out var cached) ||
                !ReferenceEquals(election, cached))
                return false;

            var ruler = decision.Kingdom.RulingClan;
            var playerRecipient = shown?.Candidate;
            bool playerRuling = shown != null;
            if ((ruler != null && ruler == Clan.PlayerClan) != playerRuling)
                return false;

            if (_resolutionAttempts.Contains(decision) || !_resolving.Add(decision))
                return false;

            try
            {
                if (GetCancellationReason(decision) != null || ruler == null ||
                    !_model.GetEligibleVoters(decision).Contains(ruler))
                {
                    return RejectResolution(decision, "InvalidDecisionOrRuler");
                }

                if (!CheckSnapshot(election))
                    return false;

                if (playerRuling && (!CanOpenElection(decision) || !SettlementResolutionModel.GetLegalRecipients(election, ruler).Contains(playerRecipient)))
                    return false;

                var plan = _resolutionModel.Calculate(election, ruler, playerRecipient, out string failure);
                if (plan == null)
                    return RejectResolution(decision, failure);

                if (!_behavior.Schedule.Ready(decision) || !Handles(decision) || !decision.Kingdom.UnresolvedDecisions.Contains(decision) ||
                    decision.Kingdom.RulingClan != ruler || GetCancellationReason(decision) != null ||
                    (!_model.GetEligibleVoters(decision).Contains(ruler) || !CheckSnapshot(election) ||
                    !SettlementResolutionModel.GetLegalRecipients(election, ruler).Contains(plan.Recipient)))
                    return RejectResolution(decision, "PreflightChanged");

                if (playerRuling && !plan.Selected.MatchesQuote(shown))
                    return false;

                string paymentProblem = SettlementResolutionModel.CheckPayment(election, ruler, plan.Selected, playerRuling);
                if (paymentProblem != null)
                    return RejectResolution(decision, paymentProblem);

                SettlementAllocationDiagnostics.ResolutionPlanned(plan);
                if (!_resolutionService.Execute(plan, playerRuling || playerParticipated,
                    () => _resolutionAttempts.Add(decision)))
                    return false;

                _service.PruneElectionNotices();
                ElectionResolved?.Invoke(plan);
                SettlementAllocationDiagnostics.ResolutionCompleted(plan);
                return true;
            }
            catch (Exception exception)
            {
                SettlementAllocationDiagnostics.ResolutionFailed(decision, "Preparation", exception);
                return false;
            }
            finally
            {
                _resolving.Remove(decision);
                if (!decision.Kingdom.UnresolvedDecisions.Contains(decision))
                    ForgetElection(decision);
            }
        }

        private static bool RejectResolution(SettlementClaimantDecision decision, string reason)
        {
            SettlementAllocationDiagnostics.ResolutionRejected(decision, reason);
            return false;
        }




        /// <summary>Retires the notice for a settlement whose player claim has ended.</summary>
        internal void EndNotice(Settlement settlement) =>
            _service.RemoveNotice(settlement, _behavior.NotifyClaimNoticeEnded);


        /// <summary>Returns a stable objective reason without invoking native election scoring.</summary>
        internal string GetCancellationReason(SettlementClaimantDecision decision)
        {
            return _model.GetCancellationReason(decision);
        }

        /// <summary>Cancels invalid decisions from a snapshot because native callbacks can change the list.</summary>
        internal void CancelInvalidDecisions(Kingdom kingdom)
        {
            if (!IsEnabled)
                return;

            foreach (var decision in kingdom.UnresolvedDecisions.OfType<SettlementClaimantDecision>().ToArray())
            {
                if (!Handles(decision) || _resolving.Contains(decision) || !kingdom.UnresolvedDecisions.Contains(decision))
                    continue;

                var reason = GetCancellationReason(decision);
                if (reason == null)
                    continue;

                _service.Cancel(decision, () => _behavior.ClearClaimStateIfNoDecision(decision));
                SettlementAllocationDiagnostics.Cancelled(decision, reason);
            }
        }
    }
}
