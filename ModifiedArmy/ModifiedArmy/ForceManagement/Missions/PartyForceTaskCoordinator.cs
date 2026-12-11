// Unified force tasks: this coordinator owns task identity/version and movement intent; fiscal authorization comes only from native daily finance.
using ModifiedArmy.ForceManagement.Behaviors;
using ModifiedArmy.ForceManagement.Contracts;
using ModifiedArmy.ForceManagement.Diagnostics;
using ModifiedArmy.ForceManagement.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using ModifiedArmy.PartyManagement.Bindings;
using ModifiedArmy.Garrison.Models;
using ModifiedArmy.Models.Fief;
using ModifiedArmy.PartyManagement.Models;

namespace ModifiedArmy.ForceManagement.Missions
{
    /// <summary>Owns runtime task selection and pruning.</summary>
    public sealed class PartyForceTaskCoordinator
    {
        private readonly Func<List<PartyForceTask>> _tasks;
        private readonly PartyForceCandidateService _candidates;

        public PartyForceTaskCoordinator(
            Func<List<PartyForceTask>> tasks,
            PartyForceCandidateService candidates)
        {
            _tasks = tasks;
            _candidates = candidates;
        }

        public PartyForcePlan EvaluateParty(
            MobileParty party,
            bool randomGateOpen)
        {
            PartyForceTask current = FindTask(party);
            if (current?.Intent == PartyForceIntent.WarRest)
            {
                // Fiscal tasks are selected only by the native daily coordinator.
                // Arrival revalidates their remaining count and exact live benefit.
                if (!PartyForceCandidateService.IsProtected(party))
                {
                    var rest = ForceManagementFacade.Current.WarRest.Evaluate(ForceManagementFacade.Current.WarRestPlanning.BuildContext(
                        party, ForceManagementFacade.Current.GetPartyTarget(party), false));
                    if (!rest.IsApproved)
                    {
                        ReleaseOwnedMovementOrder(party, current);
                        current.Status = PartyForceTaskStatus.Cancelled;
                        current.ReasonCode = "FinancialPressureRecoveredOrNoBenefit";
                    }
                }
                return new PartyForcePlan { Task = current, ReasonCode = "ContinueApprovedFinancialTask" };
            }
            if (current?.Status == PartyForceTaskStatus.Suspended)
            {
                if (current != null)
                {
                    ForceRecruitmentDiagnostics.LogTaskRouteDecision(
                        party,
                        current,
                        false,
                        "Task is currently suspended");
                    ReleaseOwnedMovementOrder(party, current);
                    current.Status = PartyForceTaskStatus.Suspended;
                    current.ReasonCode = current.ReasonCode ?? "TaskSuspended";
                    current.LastValidatedDay = (int)CampaignTime.Now.ToDays;
                }
                return new PartyForcePlan
                {
                    Task = current,
                    ReasonCode = current?.ReasonCode ?? "TaskSuspended"
                };
            }
            PartyForcePlanningContext context = _candidates.BuildContext(
                party, current,
                randomGateOpen);
            PartyForcePlan plan = ForceManagementFacade.Current.ForcePlanning
                .BuildDailyPlan(context);
            ApplyLivePlan(party, current, plan, context.Today);
            AiForcePlanningBehavior.LogPlan(party, plan, context);
            return plan;
        }

        public void PruneTerminalTasks()
        {
            int today = (int)CampaignTime.Now.ToDays;
            _tasks().RemoveAll(task => task == null || task.Party == null ||
                !task.Party.IsActive ||
                task.Status == PartyForceTaskStatus.Completed ||
                task.Status == PartyForceTaskStatus.Cancelled ||
                (task.Status != PartyForceTaskStatus.Suspended &&
                    today - task.LastValidatedDay > 7));
        }

        /// <summary>Registers a daily-approved fiscal intent through the existing task owner/version path.</summary>
        internal bool TryRegisterApprovedFinancialTask(MobileParty party, WarRestDecision decision)
        {
            if (!ModifiedArmy.PartyManagement.Finance.Services.ClanFinancialEvaluationService.IsDailyAuthorized(party?.ActualClan) ||
                decision?.IsApproved != true || PartyForceCandidateService.IsProtected(party)) return false;
            var current = FindTask(party);
            if (current?.Intent == PartyForceIntent.WarRest) return true;
            var context = _candidates.BuildContext(party, current, false);
            context.WarRest = decision;
            var plan = ForceManagementFacade.Current.ForcePlanning.BuildDailyPlan(context);
            if (plan?.Task?.Intent != PartyForceIntent.WarRest) return false;
            ApplyLivePlan(party, current, plan, context.Today);
            return true;
        }

        public PartyForceTask FindTask(MobileParty party) => _tasks()
            .Where(task => task != null &&
                (task.Party == party || task.PartyId == party?.StringId) &&
                task.Status != PartyForceTaskStatus.Completed &&
                task.Status != PartyForceTaskStatus.Cancelled)
            .OrderByDescending(task => task.Version)
            .FirstOrDefault();

        public PartyForceTask FindLatestTask(MobileParty party) => _tasks()
            .Where(task => task != null &&
                (task.Party == party || task.PartyId == party?.StringId))
            .OrderByDescending(task => task.Version)
            .FirstOrDefault();

        public bool TryRegisterInitialRecruitTask(MobileParty party,
            Settlement boundSettlement, PartyForceSourceKind preferredSource,
            string creationAttemptId = null, bool requireExactSource = false)
        {
            if (!ManagedPartyPolicy.IsModManagedAiParty(party))
            {
                ForceRecruitmentDiagnostics.LogInitialTask(party,
                    boundSettlement, preferredSource, null, "Rejected",
                    "PartyNotManaged");
                return false;
            }
            if (boundSettlement == null)
            {
                ForceRecruitmentDiagnostics.LogInitialTask(party, null,
                    preferredSource, null, "Rejected",
                    "MissingBoundSettlement");
                return false;
            }
            if (preferredSource != PartyForceSourceKind.Fief &&
                preferredSource != PartyForceSourceKind.Professional)
            {
                ForceRecruitmentDiagnostics.LogInitialTask(party,
                    boundSettlement, preferredSource, null, "Rejected",
                    "InvalidPreferredSource");
                return false;
            }
            if (Campaign.Current?.GetCampaignBehavior<
                    PartySettlementBindingBehavior>()?.IsBoundSettlement(
                        party, boundSettlement) != true)
            {
                ForceRecruitmentDiagnostics.LogInitialTask(party,
                    boundSettlement, preferredSource, null, "Rejected",
                    "RecruitmentSettlementBindingInvalid");
                return false;
            }
            PartyForceTask current = FindTask(party);
            if (current != null)
            {
                bool matches = current.Intent == PartyForceIntent.Recruit &&
                    current.TargetSettlement == boundSettlement &&
                    current.SourceKind == preferredSource;
                ForceRecruitmentDiagnostics.LogInitialTask(party,
                    boundSettlement, preferredSource, current,
                    matches ? "Continued" : "Rejected",
                    matches ? "ExistingTaskMatches" :
                        "ExistingTaskConflicts");
                return matches;
            }

            PartyForceSourceKind source = requireExactSource
                ? SelectExactAvailableSource(boundSettlement, preferredSource)
                : SelectAvailableSource(boundSettlement, preferredSource);
            if (source != PartyForceSourceKind.Fief &&
                source != PartyForceSourceKind.Professional)
            {
                ForceRecruitmentDiagnostics.LogInitialTask(party,
                    boundSettlement, preferredSource, null, "Rejected",
                    "NoFeasibleRecruitmentSource");
                return false;
            }
            int today = (int)CampaignTime.Now.ToDays;
            int version = NextVersion(party);
            PartyForceTask created = new PartyForceTask
            {
                TaskId = Guid.NewGuid().ToString("N"),
                CreationAttemptId = creationAttemptId,
                Party = party,
                PartyId = party.StringId,
                ClanId = party.ActualClan.StringId,
                OwnerKey = "ModifiedArmy.AiForcePlanning",
                Intent = PartyForceIntent.Recruit,
                SourceKind = source,
                TargetSettlement = boundSettlement,
                Status = PartyForceTaskStatus.Planned,
                ReasonCode = "InitialPartyRecruitment",
                CreatedDay = today,
                LastValidatedDay = today,
                Version = version,
                OwnsMovementOrder = false
            };
            _tasks().Add(created);
            if (party.Ai != null) party.Ai.RethinkAtNextHourlyTick = true;
            ForceRecruitmentDiagnostics.LogInitialTask(party,
                boundSettlement, source, created, "Created",
                "InitialPartyRecruitment");
            return true;
        }

        private static PartyForceSourceKind SelectExactAvailableSource(
            Settlement settlement, PartyForceSourceKind source)
        {
            FiefPartyManager fiefs = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>();
            int minimumFiefBatch = ModifiedArmy.common.MilitaryConfigManager
                .Instance.RequireActiveConfig().AiRecruitment.ForceManagement
                .MinimumFiefRecruitBatch;
            if (source == PartyForceSourceKind.Fief &&
                PartyCreationSettlementModel.GetEligibleFiefRegulars(
                    fiefs, settlement) >= Math.Max(1, minimumFiefBatch))
                return source;
            if (source == PartyForceSourceKind.Professional &&
                GarrisonTransferPolicyModel
                    .GetTransferableGarrisonTroopCount(settlement) > 0)
                return source;
            return PartyForceSourceKind.None;
        }

        private static PartyForceSourceKind SelectAvailableSource(
            Settlement settlement, PartyForceSourceKind preferred)
        {
            FiefPartyManager fiefs = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>();
            int minimumFiefBatch = ModifiedArmy.common.MilitaryConfigManager
                .Instance.RequireActiveConfig().AiRecruitment.ForceManagement
                .MinimumFiefRecruitBatch;
            bool hasFief = PartyCreationSettlementModel.GetEligibleFiefRegulars(
                    fiefs, settlement) >=
                Math.Max(1, minimumFiefBatch);
            bool hasGarrison = GarrisonTransferPolicyModel
                .GetTransferableGarrisonTroopCount(settlement) > 0;
            if (preferred == PartyForceSourceKind.Fief && hasFief ||
                preferred == PartyForceSourceKind.Professional && hasGarrison)
                return preferred;
            if (hasFief) return PartyForceSourceKind.Fief;
            if (hasGarrison) return PartyForceSourceKind.Professional;
            return PartyForceSourceKind.None;
        }

        public void CancelTask(MobileParty party, string reason)
        {
            PartyForceTask task = FindTask(party);
            if (task == null) return;
            task.Status = PartyForceTaskStatus.Cancelled;
            task.OwnsMovementOrder = false;
            task.ReasonCode = reason ?? "CancelledByCaller";
            ForceRecruitmentDiagnostics.LogInitialTask(party,
                task.TargetSettlement, task.SourceKind, task, "Cancelled",
                task.ReasonCode);
        }

        private void ApplyLivePlan(
            MobileParty party,
            PartyForceTask current,
            PartyForcePlan plan,
            int today)
        {
            PartyForceTask next = plan?.Task;
            if (next == current)
            {
                ForceRecruitmentDiagnostics.LogTaskContinuation(party, current);
                current.LastValidatedDay = today;
                if (current.Status == PartyForceTaskStatus.Completed ||
                    current.Status == PartyForceTaskStatus.Cancelled ||
                    current.TargetSettlement == null)
                    ReleaseOwnedMovementOrder(party, current);
                return;
            }
            if (current != null)
            {
                ReleaseOwnedMovementOrder(party, current);
                current.Status = PartyForceTaskStatus.Cancelled;
                current.ReasonCode = "ReplacedByDailyPlan";
                ForceRecruitmentDiagnostics.LogInitialTask(party,
                    current.TargetSettlement, current.SourceKind, current,
                    "Replaced", current.ReasonCode);
            }
            if (next == null ||
                next.Status == PartyForceTaskStatus.Completed ||
                next.TargetSettlement == null)
                return;
            next.Party = party;
            next.TaskId = Guid.NewGuid().ToString("N");
            next.UsesLegacyOperationId = false;
            next.Version = NextVersion(party);
            next.PartyId = party?.StringId;
            next.ClanId = party?.ActualClan?.StringId;
            next.LastValidatedDay = today;
            next.OwnsMovementOrder = false;
            next.Status = PartyForceTaskStatus.Planned;
            _tasks().Add(next);
            ForceRecruitmentDiagnostics.LogInitialTask(party,
                next.TargetSettlement, next.SourceKind, next, "Created",
                plan?.ReasonCode ?? next.ReasonCode);
            if (party?.Ai != null)
                party.Ai.RethinkAtNextHourlyTick = true;
        }

        private int NextVersion(MobileParty party) => _tasks()
            .Where(task => task != null &&
                (task.Party == party || task.PartyId == party?.StringId))
            .Select(task => task.Version)
            .DefaultIfEmpty(0)
            .Max() + 1;

        private static void ReleaseOwnedMovementOrder(
            MobileParty party,
            PartyForceTask task)
        {
            if (task == null) return;
            task.OwnsMovementOrder = false;
            if (party?.Ai != null)
                party.Ai.RethinkAtNextHourlyTick = true;
        }
    }
}
