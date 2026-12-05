// Settlement allocation workflow. The kingdom owns pending decisions and the behavior owns claims.
using System;
using System.Linq;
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
        private readonly HashSet<SettlementClaimantDecision> _resolutionAttempts = new HashSet<SettlementClaimantDecision>();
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

        internal bool IsEnabled => EnablePhaseOneTakeover && SettlementAllocationPatches.IsReady && SettlementResolutionModel.IsReady;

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
        }

        /// <summary>Advances native queued decisions. Existing dates survive load unchanged.</summary>
        internal void Tick()
        {
            if (!IsEnabled)
                return;

            _behavior.PruneOrphanedClaims();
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

                    if (!decision.TriggerTime.IsFuture)
                        PrepareElection(decision);
                }
            }
        }

        /// <summary>Calculates one complete snapshot for a due, valid native decision.</summary>
        private void PrepareElection(SettlementClaimantDecision decision)
        {
            if (!Handles(decision) || decision.TriggerTime.IsFuture ||
                !decision.Kingdom.UnresolvedDecisions.Contains(decision) ||
                GetCancellationReason(decision) != null || _elections.ContainsKey(decision))
                return;

            PlayerClaimState? choice = null;
            if (decision.Kingdom == Clan.PlayerClan?.Kingdom &&
                _behavior.TryGetClaimState(decision.Settlement, out var state))
            {
                if (state == PlayerClaimState.Pending)
                    return;
                choice = state;
            }

            SettlementElectionResult result;
            try
            {
                result = _model.CalculateElection(decision, choice);
            }
            catch (Exception exception)
            {
                // Suppress repeated random draws after an exceptional attempt in this campaign session.
                _elections.Add(decision, null);
                SettlementAllocationDiagnostics.ElectionFailed(decision, exception);
                return;
            }

            _elections.Add(decision, result);
            SettlementAllocationDiagnostics.ElectionPrepared(result);
            TryResolveElection(result);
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
        }

        /// <summary>Resolves complete ordinary voting once. Interactive choices remain pending until supplied explicitly.</summary>
        internal bool TryResolveElection(SettlementElectionResult election)
        {
            var decision = election.Decision;
            if (!Handles(decision) || !decision.Kingdom.UnresolvedDecisions.Contains(decision) ||
                election.RequiresPlayerVote || !_elections.TryGetValue(decision, out var cached) ||
                !ReferenceEquals(election, cached))
                return false;

            var ruler = decision.DetermineChooser();
            if (ruler != null && ruler == Clan.PlayerClan)
                return false;

            if (!_resolutionAttempts.Add(decision))
                return false;

            _resolving.Add(decision);
            try
            {
                if (GetCancellationReason(decision) != null || ruler == null ||
                    !_model.GetEligibleVoters(decision).Contains(ruler))
                    return RejectResolution(decision, "InvalidDecisionOrRuler");

                if (election.EligibleClans.Count == 0)
                    return RejectResolution(decision, "NoEligibleRecipients");

                if (!new HashSet<Clan>(_model.GetEligibleClans(decision)).SetEquals(election.EligibleClans) ||
                    !new HashSet<Clan>(_model.GetEligibleVoters(decision)).SetEquals(election.EligibleVoters))
                    return RejectResolution(decision, "EligibilityChanged");

                var plan = _resolutionModel.Calculate(election, ruler);
                if (!Handles(decision) || !decision.Kingdom.UnresolvedDecisions.Contains(decision) ||
                    decision.DetermineChooser() != ruler || GetCancellationReason(decision) != null ||
                    !_model.GetEligibleClans(decision).Contains(plan.Recipient))
                    return RejectResolution(decision, "PreflightChanged");

                if (plan.Costs.Any(cost => cost.Value > 0 && !(cost.Key.Influence >= cost.Value)))
                    return RejectResolution(decision, "InsufficientInfluence");

                SettlementAllocationDiagnostics.ResolutionPlanned(plan);
                if (!_resolutionService.Execute(plan, election.Votes.Any(vote => vote.Voter == Clan.PlayerClan)))
                    return false;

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
