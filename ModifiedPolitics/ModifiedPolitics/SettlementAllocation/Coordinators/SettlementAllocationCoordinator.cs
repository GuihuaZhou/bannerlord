// Settlement allocation workflow. The kingdom owns pending decisions and the behavior owns claims.
using System;
using System.Linq;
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
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Coordinators
{
    internal sealed class SettlementAllocationCoordinator
    {
        // Controlled development builds only, until formal elections can finish.
#if SETTLEMENT_ALLOCATION_PHASE_ONE_TEST
        private static readonly bool EnablePhaseOneTakeover = true;
#else
        private static readonly bool EnablePhaseOneTakeover = false;
#endif
        private readonly HashSet<Settlement> _adding = new HashSet<Settlement>();
        private readonly Dictionary<SettlementClaimantDecision, SettlementElectionResult> _elections = new Dictionary<SettlementClaimantDecision, SettlementElectionResult>();
        private readonly SettlementAllocationBehavior _behavior;
        private readonly SettlementAllocationModel _model = new SettlementAllocationModel();
        private readonly HashSet<SettlementClaimantDecision> _preparing = new HashSet<SettlementClaimantDecision>();
        private readonly HashSet<SettlementClaimantDecision> _failedPreparation = new HashSet<SettlementClaimantDecision>();
        private readonly HashSet<SettlementClaimantDecision> _failedAutomaticResolution = new HashSet<SettlementClaimantDecision>();
        private readonly HashSet<SettlementClaimantDecision> _resolutionAttempts = new HashSet<SettlementClaimantDecision>();
        private readonly HashSet<SettlementClaimantDecision> _dismissedElectionNotices = new HashSet<SettlementClaimantDecision>();
        private readonly HashSet<SettlementClaimantDecision> _resolving = new HashSet<SettlementClaimantDecision>();
        private readonly SettlementResolutionModel _resolutionModel = new SettlementResolutionModel();
        private readonly SettlementResolutionService _resolutionService = new SettlementResolutionService();
        private readonly SettlementAllocationService _service = new SettlementAllocationService();

        internal SettlementAllocationCoordinator(SettlementAllocationBehavior behavior)
        {
            _behavior = behavior;
        }

        internal static SettlementAllocationCoordinator Current =>
            Campaign.Current?.GetCampaignBehavior<SettlementAllocationBehavior>()?.Coordinator;

        internal event Action<SettlementResolutionResult> ElectionResolved;

        internal bool IsEnabled => EnablePhaseOneTakeover && SettlementAllocationPatches.IsReady && SettlementResolutionModel.IsReady && SettlementElectionPrefabExtension.IsReady;

        /// <summary>Recognizes the exact native allocation decision in a controlled campaign.</summary>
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

            SettlementAllocationDiagnostics.Queued(decision);
            if (GetCancellationReason(decision) != null)
                return;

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

        /// <summary>Opens a claim inquiry on explicit inspection and revalidates its callback.</summary>
        internal void OpenClaimInquiry(SettlementClaimMapNotification notice)
        {
            if (!IsClaimNoticeValid(notice.Settlement) || InformationManager.IsAnyInquiryActive())
                return;

            var expected = FindPendingClaim(notice.Settlement);
            _service.ShowClaimInquiry(notice,
                () => Respond(expected, PlayerClaimState.Claim, "Claim"),
                () => Respond(expected, PlayerClaimState.NotClaim, "Declined"));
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
            if (!_service.TrySetTriggerTime(decision, _model.GetElectionTime()))
                return;

            if (state.HasValue)
                _behavior.SetClaimState(decision.Settlement, state.Value);

            SettlementAllocationDiagnostics.ClaimStage(decision, reason);
            if (state.HasValue)
                EndNotice(decision.Settlement);
            PublishElectionNotice(decision);
        }

        /// <summary>Advances native queued decisions. Existing dates survive load unchanged.</summary>
        internal void Tick()
        {
            if (!IsEnabled)
                return;

            _behavior.PruneOrphanedClaims();
            _failedAutomaticResolution.RemoveWhere(decision => !decision.Kingdom.UnresolvedDecisions.Contains(decision));
            _failedPreparation.RemoveWhere(decision => !decision.Kingdom.UnresolvedDecisions.Contains(decision));
            _dismissedElectionNotices.RemoveWhere(decision => !decision.Kingdom.UnresolvedDecisions.Contains(decision));
            _service.PruneElectionNotices(_behavior.NotifyElectionNoticeEnded);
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

                    if (TryGetElection(decision, out var existing))
                    {
                        if (existing.RequiresPlayerVote && !CanOpenElection(decision))
                            CheckSnapshot(existing);
                        continue;
                    }

                    if (decision.TriggerTime.IsFuture)
                        PublishElectionNotice(decision);
                    else if (!RequiresRulerDecision(decision) && !_failedAutomaticResolution.Contains(decision))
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
            decision.DetermineChooser() == Clan.PlayerClan && CanOpenElection(decision);

        /// <summary>Checks whether a formal notice is useful without consulting a vote snapshot.</summary>
        internal bool IsElectionNoticeValid(SettlementClaimantDecision decision) =>
            Handles(decision) && Clan.PlayerClan != null && decision.Kingdom == Clan.PlayerClan.Kingdom &&
            decision.Kingdom.UnresolvedDecisions.Contains(decision) && decision.TriggerTime.IsFuture &&
            !IsClaimPending(decision) && !_resolutionAttempts.Contains(decision) &&
            GetCancellationReason(decision) == null &&
            (decision.DetermineChooser() == Clan.PlayerClan || _model.GetEligibleVoters(decision).Contains(Clan.PlayerClan));

        private void PublishElectionNotice(SettlementClaimantDecision decision)
        {
            if (decision.TriggerTime.IsFuture && CanOpenElection(decision) &&
                !_dismissedElectionNotices.Contains(decision) && _service.EnsureElectionNotice(decision))
                SettlementAllocationDiagnostics.PlayerElectionAction(decision, "ElectionNoticeCreated", null, 0, 0);
        }

        /// <summary>Captures live votes at actual UI entry or automatic resolution, never for a notice.</summary>
        private void PrepareElection(SettlementClaimantDecision decision, bool interactive)
        {
            if (!Handles(decision) || !decision.Kingdom.UnresolvedDecisions.Contains(decision) ||
                GetCancellationReason(decision) != null || IsClaimPending(decision) ||
                _elections.ContainsKey(decision) || !_preparing.Add(decision))
                return;

            try
            {
                PlayerClaimState? choice = null;
                if (decision.Kingdom == Clan.PlayerClan?.Kingdom &&
                    _behavior.TryGetClaimState(decision.Settlement, out var state))
                    choice = state;

                var result = _model.CalculateElection(decision, choice, interactive);
                _elections.Add(decision, result);
                SettlementAllocationDiagnostics.ElectionPrepared(result);
                SettlementAllocationDiagnostics.PlayerElectionAction(decision,
                    !interactive ? "AutomaticDeadline" : RequiresRulerDecision(decision) ? "ForcedEntry" : "Opened", null, 0, 0);
            }
            catch (Exception exception)
            {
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
                _dismissedElectionNotices.Remove(decision);
                _failedPreparation.Remove(decision);
                _failedAutomaticResolution.Remove(decision);
                _service.PruneElectionNotices(_behavior.NotifyElectionNoticeEnded);
            }
        }

        /// <summary>Remembers explicit notice dismissal independently of the player's vote.</summary>
        internal void DismissElectionNotice(SettlementClaimantDecision decision)
        {
            if (CanOpenElection(decision))
                _dismissedElectionNotices.Add(decision);
        }

        /// <summary>Checks live ownership, timing, and authorization before displaying interactive options.</summary>
        internal bool CanOpenElection(SettlementClaimantDecision decision)
        {
            var player = Clan.PlayerClan;
            if (!Handles(decision) || player == null || player.Kingdom != decision.Kingdom ||
                !decision.Kingdom.UnresolvedDecisions.Contains(decision) ||
                GetCancellationReason(decision) != null || _resolutionAttempts.Contains(decision) ||
                (_behavior.TryGetClaimState(decision.Settlement, out var state) && state == PlayerClaimState.Pending))
                return false;

            bool ruler = decision.DetermineChooser() == player;
            if (!ruler && !decision.TriggerTime.IsFuture && !_elections.ContainsKey(decision))
                return false;

            return ruler ||
                (_model.GetEligibleVoters(decision).Contains(player) &&
                    (!_elections.TryGetValue(decision, out var election) || election?.RequiresPlayerVote == true));
        }

        /// <summary>Starts interactive calculation only after the interface has accepted entry.</summary>
        internal SettlementElectionResult OpenElection(SettlementClaimantDecision decision)
        {
            if (!CanOpenElection(decision))
                return null;

            PrepareElection(decision, true);
            if (!TryGetElection(decision, out var election))
                return null;
            if (election.EligibleClans.Count > 0)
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

            if (weight == 0)
                return target == null ? 0 : -1;

            if (weight < 1 || weight > 3 || !election.ClaimantClans.Contains(target) ||
                !_model.GetEligibleClans(election.Decision).Contains(target) ||
                (election.ClaimantClans.Contains(player) && target != player))
                return -1;

            return election.Decision.GetInfluenceCostOfSupport(player, SettlementResolutionModel.Weight(weight));
        }

        /// <summary>Replaces the immutable tally once without changing or rerolling AI votes.</summary>
        internal bool SubmitPlayerVote(SettlementElectionResult election, Clan target, int weight)
        {
            if (!CanOpenElection(election.Decision) || !TryGetElection(election.Decision, out var cached) ||
                !ReferenceEquals(election, cached) || !CheckSnapshot(election))
                return false;

            int cost = GetPlayerVoteCost(election, target, weight);
            if (cost < 0 || (cost > 0 && !(Clan.PlayerClan.Influence >= cost)))
                return false;

            var complete = election.WithPlayerVote(new ClanVote(Clan.PlayerClan, target, cost, weight));
            _elections[election.Decision] = complete;
            SettlementAllocationDiagnostics.PlayerElectionAction(election.Decision, "PlayerVoteConfirmed", target, cost, weight);
            if (election.Decision.DetermineChooser() == Clan.PlayerClan)
                return true;

            bool resolved = TryResolveElection(complete);
            if (!resolved && !_resolutionAttempts.Contains(election.Decision))
                _elections[election.Decision] = election;
            return resolved;
        }

        /// <summary>Prices an explicit royal choice without consuming an AI random draw.</summary>
        internal SettlementResolutionResult PreviewPlayerRuling(SettlementElectionResult election, Clan recipient)
        {
            if (!CanOpenElection(election.Decision) || election.RequiresPlayerVote ||
                election.Decision.DetermineChooser() != Clan.PlayerClan ||
                !election.EligibleClans.Contains(recipient) || !_model.GetEligibleClans(election.Decision).Contains(recipient))
                return null;

            return _resolutionModel.Calculate(election, Clan.PlayerClan, recipient);
        }

        /// <summary>Submits an explicit royal choice through the common resolution path.</summary>
        internal bool SubmitPlayerRuling(SettlementElectionResult election, Clan recipient) =>
            recipient != null && TryResolveElection(election, recipient);

        private bool CheckSnapshot(SettlementElectionResult election)
        {
            var decision = election.Decision;
            if (new HashSet<Clan>(_model.GetEligibleClans(decision)).SetEquals(election.EligibleClans) &&
                new HashSet<Clan>(_model.GetEligibleVoters(decision)).SetEquals(election.EligibleVoters))
                return true;

            _elections.Remove(decision);
            SettlementAllocationDiagnostics.ResolutionRejected(decision, "EligibilityChanged");
            return false;
        }


        /// <summary>Resolves complete ordinary voting once. Interactive choices remain pending until supplied explicitly.</summary>
        internal bool TryResolveElection(SettlementElectionResult election, Clan playerRecipient = null)
        {
            var decision = election.Decision;
            if (!Handles(decision) || !decision.Kingdom.UnresolvedDecisions.Contains(decision) ||
                election.RequiresPlayerVote || !_elections.TryGetValue(decision, out var cached) ||
                !ReferenceEquals(election, cached))
                return false;

            var ruler = decision.DetermineChooser();
            if ((ruler != null && ruler == Clan.PlayerClan) != (playerRecipient != null))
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

                if (election.EligibleClans.Count == 0)
                {
                    return RejectResolution(decision, "NoEligibleRecipients");
                }

                if (!CheckSnapshot(election))
                    return false;

                if (playerRecipient != null && (!CanOpenElection(decision) || !election.EligibleClans.Contains(playerRecipient)))
                    return false;

                var plan = _resolutionModel.Calculate(election, ruler, playerRecipient);
                if (plan == null)
                    return RejectResolution(decision, "RulingNotAllowed");

                if (!Handles(decision) || !decision.Kingdom.UnresolvedDecisions.Contains(decision) ||
                    decision.DetermineChooser() != ruler || GetCancellationReason(decision) != null ||
                    !_model.GetEligibleClans(decision).Contains(plan.Recipient))
                    return RejectResolution(decision, "PreflightChanged");

                if (playerRecipient != null && plan.Costs.TryGetValue(ruler, out int playerCost) && playerCost > 0 && !(ruler.Influence >= playerCost))
                    return RejectResolution(decision, "InsufficientInfluence");

                SettlementAllocationDiagnostics.ResolutionPlanned(plan);
                if (!_resolutionService.Execute(plan, playerRecipient != null || election.Votes.Any(vote => vote.Voter == Clan.PlayerClan),
                    () => _resolutionAttempts.Add(decision)))
                    return false;

                _service.PruneElectionNotices(_behavior.NotifyElectionNoticeEnded);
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
