using ModifiedArmy.ForceManagement.Contracts;
using ModifiedArmy.ForceManagement.Behaviors;
using ModifiedArmy.ForceManagement.Transport;
using ModifiedArmy.Models.Fief;
using ModifiedArmy.PartyManagement.Finance.Models;
using ModifiedArmy.PartyManagement.Finance.Services;
using ModifiedArmy.PartyManagement.Finance.Contracts;
using ModifiedArmy.PartyManagement.Bindings;
using ModifiedArmy.Garrison.Models;
using ModifiedArmy.Recruitment.Models;
using ModifiedArmy.common;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedArmy.ForceManagement.Services
{
    /// <summary>
    /// Captures authoritative wartime-rest inputs and runtime daily accounting.
    /// It does not issue routes or execute returns.
    /// </summary>
    public sealed class WarRestPlanningService
    {
        /// <summary>Builds a pure policy context from real service batches.</summary>
        public WarRestContext BuildContext(
            MobileParty party,
            PartyForceTargetResult target,
            bool isMilitaryPriority)
        {
            int today = CurrentDay();
            FiefPartyManager manager = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>();
            ClanMilitaryManagementPlan military =
                ClanFinancialEvaluationService.GetCurrentPlan(party?.ActualClan);
            WageLimitAllocation partyAllocation = military?.Allocations?
                .FirstOrDefault(item => item.Input?.Party == party);
            bool hasLocalPressure = military?.LocalPressureParties?
                .Any(item => item.Party == party) == true;
            bool ownsGlobalOptimization =
                military?.RequiresGlobalOptimization == true &&
                IsGlobalOptimizationOwner(party, manager);
            int localSafe = Math.Max(0,
                (partyAllocation?.ApprovedLimit ?? 0) * 9 / 10);
            int requiredActual = ownsGlobalOptimization
                ? military.RequiredActualSaving
                : hasLocalPressure
                    ? Math.Max(0, (party?.TotalWage ?? 0) - localSafe)
                    : 0;
            int partyForecast = partyAllocation?.Input?.ForecastWage7 ??
                (party?.TotalWage ?? 0);
            int requiredForecast = ownsGlobalOptimization
                ? military.RequiredForecastSaving
                : hasLocalPressure
                    ? Math.Max(0, partyForecast - localSafe)
                    : 0;
            Settlement binding = Campaign.Current?
                .GetCampaignBehavior<PartySettlementBindingBehavior>()?
                .GetBoundSettlements(party)
                .FirstOrDefault(item => item?.IsFortification == true &&
                    item.OwnerClan == party?.ActualClan && !item.IsUnderSiege);
            List<WarRestFiefBatchCandidate> batches = manager == null
                ? new List<WarRestFiefBatchCandidate>()
                : manager.GetServingDetachments(party)
                    .Where(item => item.Detachment != null &&
                        !item.Detachment.IsEmpty())
                    .Select(item => BuildBatchCandidate(party, item))
                    .ToList();
            return new WarRestContext
            {
                Party = party,
                ForceTarget = target,
                IsAtFormalWar = ForceManagementFacade.IsAtFormalWar(
                    party?.ActualClan),
                IsOwnerValid = party?.ActualClan != null &&
                    party.LeaderHero?.Clan == party.ActualClan,
                IsMilitaryPriority = isMilitaryPriority,
                Finance = new ClanFinanceSnapshot
                {
                    Clan = party?.ActualClan,
                    OperatingFunds = RecruitmentBudget.GetOperatingFunds(party),
                    CurrentDailyWage = party?.TotalWage ?? 0f,
                    AvailableRecruitmentBudget = party == null
                        ? 0f
                        : AiRecruitmentFinancialModel
                            .GetAvailableAdditionalDailyWage(party),
                    WageBudget = military?.Budget ?? 0,
                    ForecastDailyWage7 = military?.ForecastWage7 ?? 0,
                    RequiredActualSaving = requiredActual,
                    RequiredForecastSaving = requiredForecast,
                    RequiresOptimization = ownsGlobalOptimization ||
                        hasLocalPressure
                },
                FiefBatches = batches,
                DestinationOptions = (binding == null
                    ? Enumerable.Empty<PartyForceCandidate>()
                    : new[]
                    {
                        new PartyForceCandidate
                        {
                            Settlement = binding,
                            SourceKind = PartyForceSourceKind.Professional,
                            AvailableCount = GarrisonRecruitmentCapacity
                                .GetHardFreeSlots(binding),
                            GapCovered = GarrisonRecruitmentCapacity
                                .GetHardFreeSlots(binding),
                            Distance = party == null ? float.MaxValue :
                                party.Position.Distance(binding.GatePosition),
                            IsSafe = !binding.IsUnderSiege,
                            ReasonCode = "FinancialGarrisonTransfer",
                            Score = 1000f
                        }
                    }).Concat(batches
                    .Where(item => item.IsSafe && binding != null)
                    .Select(item => new PartyForceCandidate
                    {
                        Settlement = binding,
                        SourceKind = PartyForceSourceKind.Fief,
                        SourceBatchId = item.BatchId,
                        AvailableCount = item.AvailableCount,
                        GapCovered = item.AvailableCount,
                        Distance = item.Distance,
                        IsSafe = true,
                        ReasonCode = "RealFiefBatchSource",
                        Score = GetBatchDestinationScore(item)
                    }))
                    .ToList(),
                CompletedToday = 0,
                Today = today
            };
        }

        /// <summary>Reports whether a successful return blocks same-day recruitment.</summary>
        public bool ShouldSuppressRecruitment(MobileParty party)
        {
            PartyForceTask task = Campaign.Current?
                .GetCampaignBehavior<AiForcePlanningBehavior>()?
                .GetTaskForDiagnostics(party);
            return task?.Intent == PartyForceIntent.WarRest &&
                task.Status != PartyForceTaskStatus.Completed &&
                task.Status != PartyForceTaskStatus.Cancelled;
        }

        /// <summary>
        /// Cancels route intent only. Completed daily work remains recorded so
        /// peace and same-day renewed war cannot reset the quota.
        /// </summary>
        public void Cancel(MobileParty party) { }

        /// <summary>
        /// Creates an exact phase-two return request only at the real source
        /// fief; callers still must ask PartyExchangeModel for final approval.
        /// </summary>
        public PartyExchangeContext BuildReturnExchangeContext(
            MobileParty party,
            WarRestDecision decision,
            FiefBatchTransferApproval approval,
            string operationId)
        {
            if (party == null || decision?.IsApproved != true ||
                approval?.SourceFief == null)
                return null;
            Settlement interaction = decision.DestinationOptions?
                .FirstOrDefault(item => item?.SourceBatchId ==
                    approval.BatchId && item.IsSafe)?.Settlement;
            if (interaction == null || party.CurrentSettlement != interaction)
                return null;
            FiefPartyManager manager = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>();
            if (manager == null) return null;
            PartyTroopSource source = new PartyTroopSource
            {
                Kind = PartyTroopSourceKind.Mobile,
                Party = party,
                Settlement = interaction,
                BatchId = approval.BatchId,
                Roster = party.MemberRoster
            };
            PartyTroopSource destination = new PartyTroopSource
            {
                Kind = PartyTroopSourceKind.Fief,
                Settlement = approval.SourceFief,
                Roster = manager.GetFiefTroopRoster(approval.SourceFief)
            };
            PartyExchangeService runner = ForceManagementFacade.Current
                .PartyExchangeRunner;
            return new PartyExchangeContext
            {
                OperationId = operationId,
                Initiator = party,
                Operation = PartyExchangeOperation.FiefReturn,
                Intent = PartyForceIntent.WarRest,
                Purpose = PartyExchangePurpose.FinancialOptimization,
                Source = source,
                Destination = destination,
                TargetSettlement = interaction,
                SourceSnapshot = runner.CaptureSnapshot(source),
                DestinationSnapshot = runner.CaptureSnapshot(destination),
                RequestedCount = approval.ApprovedCount,
                Today = CurrentDay()
            };
        }

        /// <summary>Creates one candidate bound to its true source fief.</summary>
        private static WarRestFiefBatchCandidate BuildBatchCandidate(
            MobileParty party,
            ServingDetachmentRef item)
        {
            bool sameClan = item.SourceFief?.OwnerClan != null &&
                item.SourceFief.OwnerClan == party?.ActualClan;
            bool threatened = sameClan &&
                (TransportThreatModel.HasSuperiorEnemy(
                    party,
                    party.Position,
                    party.MapFaction) ||
                 TransportThreatModel.HasSuperiorEnemy(
                    party,
                    item.SourceFief.GatePosition,
                    party.MapFaction));
            bool safe = sameClan && !item.SourceFief.IsUnderSiege &&
                !threatened;
            return new WarRestFiefBatchCandidate
            {
                SourceFief = item.SourceFief,
                SourceVillage = item.SourceVillage,
                BatchId = item.Detachment.BatchId,
                AvailableCount = item.Detachment.GetTotalCount(),
                ServiceDays = item.Detachment.ServiceDays,
                FreeWageDays = item.Detachment.FreeWageDays,
                Troops = new Dictionary<CharacterObject, int>(
                    item.Detachment.Troops),
                Distance = item.SourceFief == null || party == null
                    ? float.MaxValue
                    : party.Position.Distance(item.SourceFief.GatePosition),
                IsSafe = safe,
                ReasonCode = !sameClan
                    ? "SourceFiefOwnershipChanged"
                    : threatened
                        ? "SuperiorEnemyOnRoute"
                        : safe
                        ? "SafeSourceFief"
                        : "SourceFiefUnderSiege"
            };
        }

        /// <summary>Ranks overdue nearby batches without merging destinations.</summary>
        private static float GetBatchDestinationScore(
            WarRestFiefBatchCandidate item)
        {
            float overdue = item.ServiceDays >= item.FreeWageDays ? 100f : 0f;
            return overdue + item.ServiceDays - item.Distance * 0.05f;
        }

        /// <summary>
        /// Selects one stable field party to own the clan-wide saving target.
        /// Local over-limit parties remain independently eligible, but the
        /// global deficit must not be charged in full to every party.
        /// </summary>
        private static bool IsGlobalOptimizationOwner(
            MobileParty party,
            FiefPartyManager manager)
        {
            Clan clan = party?.ActualClan;
            if (clan == null) return false;
            PartySettlementBindingBehavior bindingBehavior = Campaign.Current?
                .GetCampaignBehavior<PartySettlementBindingBehavior>();
            MobileParty owner = clan.WarPartyComponents
                .Select(component => component?.MobileParty)
                .Where(candidate => candidate != null &&
                    ManagedPartyPolicy.IsModManagedAiParty(candidate) &&
                    HasFinancialOptimizationAction(
                        candidate,
                        manager,
                        bindingBehavior))
                .OrderBy(candidate => candidate.StringId,
                    StringComparer.Ordinal)
                .FirstOrDefault();
            return owner == party;
        }

        /// <summary>
        /// Checks only authoritative, executable return/transfer sources so a
        /// clan-wide target is not assigned to a party that cannot act on it.
        /// </summary>
        private static bool HasFinancialOptimizationAction(
            MobileParty party,
            FiefPartyManager manager,
            PartySettlementBindingBehavior bindingBehavior)
        {
            if (party?.Army != null || party.MapEvent != null)
                return false;
            bool hasReturnableBatch = manager != null &&
                manager.GetServingDetachments(party).Any(item =>
                    item.Detachment != null &&
                    !item.Detachment.IsEmpty() &&
                    item.SourceFief?.OwnerClan == party.ActualClan &&
                    !item.SourceFief.IsUnderSiege);
            if (hasReturnableBatch) return true;
            if (!ForceManagementFacade.IsAtFormalWar(party.ActualClan))
                return false;
            Settlement binding = bindingBehavior?
                .GetBoundSettlements(party)
                .FirstOrDefault(item => item?.IsFortification == true &&
                    item.OwnerClan == party.ActualClan &&
                    !item.IsUnderSiege);
            return binding != null &&
                GarrisonRecruitmentCapacity.GetHardFreeSlots(binding) > 0;
        }

        /// <summary>Returns the current campaign day.</summary>
        private static int CurrentDay() => Campaign.Current == null
            ? 0
            : (int)Math.Floor(CampaignTime.Now.ToDays);

    }
}
