// Party transfer execution domain. Live rosters remain authoritative and each
// stable troop unit is committed once; Harmony/planning callers receive a
// truthful partial result instead of reverse roster compensation.
using ModifiedArmy.ForceManagement.Contracts;
using ModifiedArmy.ForceManagement.Behaviors;
using ModifiedArmy.Garrison.Models;
using ModifiedArmy.Models.Fief;
using ModifiedArmy.PartyManagement.Finance.Models;
using ModifiedArmy.Recruitment.Diagnostics;
using ModifiedArmy.Tool;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ModifiedArmy.ForceManagement.Services
{
    /// <summary>
    /// Revalidates and executes unified one-way exchange plans. This service
    /// has no event subscriptions; phase five decides when it becomes live.
    /// </summary>
    public sealed class PartyExchangeService
    {
        private readonly HashSet<string> _completedOperationIds =
            new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Revalidates a plan without changing any campaign state.</summary>
        public PartyExchangeExecutionResult DryRun(PartyExchangePlan plan)
        {
            string reason = Validate(plan);
            PartyExchangeExecutionResult result = Result(false, reason, 0);
            CompleteResultMetadata(plan, result);
            return result;
        }

        /// <summary>Captures the live constraints used to detect stale plans.</summary>
        public PartyRosterSnapshot CaptureSnapshot(PartyTroopSource source)
        {
            TroopRoster roster = source?.Party?.MemberRoster ?? source?.Roster;
            if (roster == null) return null;
            return new PartyRosterSnapshot
            {
                Fingerprint = source.Party != null
                    ? TroopTransferService.GetRosterFingerprint(source.Party)
                    : GetFingerprint(roster),
                RegularCount = Math.Max(0, roster.TotalRegulars),
                WoundedCount = roster.GetTroopRoster()
                    .Where(item => item.Character != null &&
                        !item.Character.IsHero)
                    .Sum(item => Math.Max(0, item.WoundedNumber)),
                HardLimit = Math.Max(0,
                    source.Party?.Party?.PartySizeLimit ?? int.MaxValue),
                DailyWage = source.Party == null
                    ? 0f
                    : ModifiedArmy.PartyManagement.Finance.Models
                        .AiRecruitmentFinancialModel
                        .GetLongTermDailyWage(source.Party)
            };
        }

        /// <summary>
        /// Performs the mutable fief-identity reconciliation before planning,
        /// then refreshes both fingerprints. Models remain side-effect free and
        /// execution can reliably reject any later roster change.
        /// </summary>
        public void PrepareContext(PartyExchangeContext context)
        {
            if (context == null) return;
            FiefPartyManager manager = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>();
            if (context.Source?.Party != null)
                manager?.ReconcilePartyFiefTroops(context.Source.Party);
            if (context.Destination?.Party != null &&
                context.Destination.Party != context.Source?.Party)
                manager?.ReconcilePartyFiefTroops(context.Destination.Party);
            context.SourceSnapshot = CaptureSnapshot(context.Source);
            context.DestinationSnapshot = CaptureSnapshot(context.Destination);
        }

        /// <summary>Executes an approved plan once, with stale-state checks.</summary>
        public PartyExchangeExecutionResult Execute(PartyExchangePlan plan)
        {
            string validation = Validate(plan);
            if (validation != "Valid")
            {
                PartyExchangeExecutionResult rejected = Result(
                    false, validation, 0);
                CompleteResultMetadata(plan, rejected);
                Log(plan, rejected);
                return rejected;
            }

            PartyExchangeExecutionResult result;
            switch (plan.Executor)
            {
                case PartyExchangeExecutorKind.MobileRosterTransfer:
                    result = ExecuteRosterTransfer(plan);
                    break;
                case PartyExchangeExecutorKind.FiefMobilization:
                    result = ExecuteFiefMobilization(plan);
                    break;
                case PartyExchangeExecutorKind.FiefReturn:
                    result = ExecuteFiefReturn(plan);
                    break;
                default:
                    result = Result(false, "UnsupportedExecutor", 0);
                    break;
            }
            CompleteResultMetadata(plan, result);
            if (result.HasCommittedChanges)
            {
                _completedOperationIds.Add(plan.OperationId);
                Campaign.Current?
                    .GetCampaignBehavior<TransferOperationJournalBehavior>()?
                    .Record(result, (int)CampaignTime.Now.ToDays);
            }
            Log(plan, result);
            return result;
        }

        /// <summary>Rejects replayed, empty, or stale plans before any mutation.</summary>
        private string Validate(PartyExchangePlan plan)
        {
            if (!CampaignRecoveryCoordinator.CanMutateCampaignState())
                return "CampaignRecoveryNotReady";
            if (plan == null || string.IsNullOrWhiteSpace(plan.OperationId))
                return "MissingApprovedPlan";
            if (!plan.ShouldExecute)
                return string.IsNullOrWhiteSpace(plan.ReasonCode)
                    ? "PlanRejected"
                    : plan.ReasonCode;
            TransferOperationJournalBehavior journal = Campaign.Current?
                .GetCampaignBehavior<TransferOperationJournalBehavior>();
            if (_completedOperationIds.Contains(plan.OperationId) ||
                journal?.Contains(plan.OperationId) == true)
                return "OperationAlreadyCompleted";
            if (plan.Operation == PartyExchangeOperation.BidirectionalSwap)
                return "BidirectionalSwapDisabled";
            if (plan.SourceToDestination.TotalCount <= 0)
                return "EmptyManifest";
            if (plan.Purpose == PartyExchangePurpose.FinancialOptimization && !FiscalExchangeApproval.Validate(plan))
                return "FinancialBenefitOrSafetyChanged";
            string boundary = ValidateRosterBoundaries(plan);
            if (boundary != "Valid") return boundary;
            return "Valid";
        }

        /// <summary>Rechecks ownership, locality, capacity, and garrison floors.</summary>
        private static string ValidateRosterBoundaries(PartyExchangePlan plan)
        {
            if (plan.Executor != PartyExchangeExecutorKind.MobileRosterTransfer)
                return "Valid";
            Settlement settlement = plan.TargetSettlement;
            MobileParty source = plan.Source?.Party;
            MobileParty destination = plan.Destination?.Party;
            MobileParty garrison = settlement?.Town?.GarrisonParty;
            MobileParty field = plan.Operation == PartyExchangeOperation
                    .FieldToGarrison
                ? source
                : destination;
            if (source == null || destination == null || garrison == null ||
                field?.CurrentSettlement != settlement || settlement.IsUnderSiege ||
                !IsAuthorizedRosterPair(plan, source, destination, settlement))
                return "UnsafeAtExecution";
            int count = plan.SourceToDestination.TotalCount;
            if (plan.Operation == PartyExchangeOperation.FieldToGarrison)
            {
                bool financial = plan.Purpose ==
                    PartyExchangePurpose.FinancialOptimization;
                int safeFieldContribution = financial
                    ? GetUnprotectedRegularCount(source)
                    : plan.Purpose ==
                        PartyExchangePurpose.NewlyCapturedSettlement
                    ? GarrisonTransferPolicyModel
                        .GetAllowedCaptureContributionCount(source, count)
                    : ForceManagementFacade.Current
                        .GetSafeFieldSurplus(source);
                if (destination != garrison ||
                    safeFieldContribution < count ||
                    (financial
                        ? GarrisonRecruitmentCapacity.GetHardFreeSlots(settlement)
                        : GarrisonRecruitmentCapacity
                            .GetTransferFreeSlots(destination)) < count)
                    return "CapacityChanged";
                if (financial && GetProjectedWage(destination,
                        plan.SourceToDestination) >
                        ClanMilitaryManagementModel.GarrisonHardWageLimit)
                    return "GarrisonHardWageExceeded";
            }
            else if (plan.Operation == PartyExchangeOperation.GarrisonToField)
            {
                GarrisonDefenseSnapshot defense = ForceManagementFacade.Current
                    .GarrisonDefense.Evaluate(settlement);
                if (source != garrison || destination.Party.NumberOfAllMembers +
                        count > destination.Party.PartySizeLimit ||
                    ForceManagementFacade.Current.GarrisonDefense
                        .GetSafeTransferOutCount(defense, source.MemberRoster) < count)
                    return "CapacityChanged";
            }
            else
            {
                return "OperationKindMismatch";
            }
            return "Valid";
        }

        /// <summary>
        /// Moves stable troop units after live validation. Completed units are
        /// retained when a later unit fails; no reverse roster mutation occurs.
        /// </summary>
        private static PartyExchangeExecutionResult ExecuteRosterTransfer(
            PartyExchangePlan plan)
        {
            MobileParty source = plan.Source?.Party;
            MobileParty destination = plan.Destination?.Party;
            if (source == null || destination == null || !source.IsActive ||
                !destination.IsActive ||
                !IsAuthorizedRosterPair(
                    plan, source, destination, plan.TargetSettlement) ||
                source.MapEvent != null || destination.MapEvent != null)
                return Result(false, "UnsafeAtExecution", 0);

            FiefPartyManager manager = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>();
            Dictionary<CharacterObject, int> protectedCounts = manager?
                .GetServingTroopCounts(source) ?? new Dictionary<CharacterObject, int>();
            int capacity = plan.Operation ==
                    PartyExchangeOperation.FieldToGarrison
                ? plan.Purpose == PartyExchangePurpose.FinancialOptimization
                    ? GarrisonRecruitmentCapacity.GetHardFreeSlots(
                        plan.TargetSettlement)
                    : GarrisonRecruitmentCapacity.GetTransferFreeSlots(destination)
                : Math.Max(0, destination.Party.PartySizeLimit -
                    destination.Party.NumberOfAllMembers);
            int moved = 0;
            string failure = null;
            bool fiscal = plan.Purpose == PartyExchangePurpose.FinancialOptimization;
            bool recoveryRequired = false;
            int observedPlaced = 0;
            foreach (var pair in plan.SourceToDestination.Troops
                .OrderBy(item => item.Key.StringId, StringComparer.Ordinal))
            {
                CharacterObject troop = pair.Key;
                if (pair.Value == null || !TroopRosterLookup.TryGet(
                    source.MemberRoster.GetTroopRoster(), troop, out var current))
                {
                    failure = "LiveSourceTroopMissing";
                    break;
                }
                int protectedCount = protectedCounts.TryGetValue(troop,
                    out int protectedTroops) ? protectedTroops : 0;
                int available = Math.Max(0, current.Number - protectedCount);
                int count = Math.Min(pair.Value.Count,
                    Math.Min(available, capacity - moved));
                int wounded = Math.Min(pair.Value.WoundedCount,
                    Math.Min(current.WoundedNumber, count));
                if (count <= 0)
                {
                    failure = "LiveCapacityOrSourceInsufficient";
                    break;
                }
                int sourceBefore = current.Number;
                int destinationBefore = destination.MemberRoster
                    .GetTroopRoster().FirstOrDefault(item =>
                        item.Character == troop).Number;
                try
                {
                    source.MemberRoster.AddToCounts(
                        troop, -count, false, -wounded, 0, true, -1);
                    destination.MemberRoster.AddToCounts(
                        troop, count, false, wounded, 0, true, -1);
                    int sourceAfter = source.MemberRoster.GetTroopRoster()
                        .FirstOrDefault(item => item.Character == troop).Number;
                    int destinationAfter = destination.MemberRoster
                        .GetTroopRoster().FirstOrDefault(item =>
                            item.Character == troop).Number;
                    if (sourceBefore - sourceAfter != count ||
                        destinationAfter - destinationBefore != count)
                    {
                        if (fiscal)
                        {
                            moved += Math.Max(0, sourceBefore - sourceAfter);
                            observedPlaced += Math.Max(0, destinationAfter - destinationBefore);
                            recoveryRequired = true;
                        }
                        failure = "RosterConservationMismatch";
                        if (!fiscal || RecruitmentLogFilter.ShouldLog(source)) ModLogger.FileError(string.Format(
                            "Party transfer stopped after an inconsistent " +
                            "unit: troop={0}, requested={1}, sourceDelta={2}, " +
                            "destinationDelta={3}, operation={4}.", troop.Name,
                            count, sourceBefore - sourceAfter,
                            destinationAfter - destinationBefore,
                            plan.OperationId));
                        break;
                    }
                    moved += count;
                    if (fiscal) observedPlaced += count;
                }
                catch (Exception exception)
                {
                    if (fiscal)
                    {
                        // Callbacks can throw after either write. Preserve observed progress,
                        // keep the existing journal/task recovery contract, and never replay it.
                        moved += Math.Max(0, sourceBefore - source.MemberRoster.GetTroopCount(troop));
                        observedPlaced += Math.Max(0, destination.MemberRoster.GetTroopCount(troop) - destinationBefore);
                        recoveryRequired = true;
                    }
                    failure = "UnexpectedTransferException:" +
                        exception.GetType().Name;
                    if (!fiscal || RecruitmentLogFilter.ShouldLog(source)) ModLogger.FileError(string.Format(
                        "Party transfer stopped after an exception: troop={0}, " +
                        "completed={1}, operation={2}, stage=RosterWrite, " +
                        "exception={3}.", troop.Name, moved,
                        plan.OperationId, exception));
                    break;
                }
            }
            if (fiscal && recoveryRequired)
            {
                var partial = Result(TransferCommitStatus.RecoveryRequired, failure ?? "ObservedPartialFinancialTransfer", moved);
                partial.PlacedCount = observedPlaced;
                return partial;
            }
            return moved <= 0
                ? Result(TransferCommitStatus.Rejected,
                    failure ?? "NoLiveTransferCapacity", 0)
                : Result(moved == plan.SourceToDestination.TotalCount
                        ? TransferCommitStatus.Committed
                        : TransferCommitStatus.PartiallyCommitted,
                    failure ?? "Executed", moved);
        }

        /// <summary>Rechecks the narrow ownership exception for captured fiefs.</summary>
        private static bool IsAuthorizedRosterPair(
            PartyExchangePlan plan,
            MobileParty source,
            MobileParty destination,
            Settlement settlement)
        {
            return PartyTransferOwnershipPolicy.IsAuthorizedRosterPair(
                source,
                destination,
                settlement,
                plan?.Purpose ?? PartyExchangePurpose.NaturalVisit);
        }

        /// <summary>Uses the authoritative fief transaction after revalidation.</summary>
        private static PartyExchangeExecutionResult ExecuteFiefMobilization(
            PartyExchangePlan plan)
        {
            Settlement source = plan.Source?.Settlement;
            MobileParty destination = plan.Destination?.Party;
            FiefPartyManager manager = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>();
            if (manager == null || !manager.TryResolveOperationScope(
                source, destination, true, out FiefOperationScope scope))
                return Result(false, "UnsafeAtExecution", 0);
            if (!string.Equals(plan.FiefSourceFingerprint,
                manager.GetFiefSourceFingerprint(source, destination),
                StringComparison.Ordinal))
                return Result(false, "SourceVillageManifestChanged", 0);
            IReadOnlyDictionary<CharacterObject, int> liveApprovals = manager
                .PreviewFiefRecruitmentApprovals(
                    source,
                    destination,
                    plan.RequestedCount);
            if (!FiefManifestMatches(plan.SourceToDestination, liveApprovals))
                return Result(false, "AuthoritativeFiefManifestChanged", 0);
            int recruited = manager.RecruitFiefTroopsFromSettlement(
                source,
                destination,
                plan.RequestedCount,
                liveApprovals);
            if (recruited <= 0)
                return Result(false, "AuthoritativeFiefResultChanged", 0);
            return recruited == plan.SourceToDestination.TotalCount
                ? Result(true, "Executed", recruited)
                : Result(
                    TransferCommitStatus.PartiallyCommitted,
                    "AuthoritativeFiefResultChanged",
                    recruited);
        }

        private static bool FiefManifestMatches(
            TroopExchangeManifest planned,
            IReadOnlyDictionary<CharacterObject, int> liveApprovals)
        {
            if (planned?.Troops == null || liveApprovals == null ||
                planned.Troops.Count != liveApprovals.Count)
                return false;
            foreach (var pair in planned.Troops)
            {
                if (pair.Key == null || pair.Value == null ||
                    pair.Value.Count <= 0 || pair.Value.WoundedCount != 0 ||
                    !liveApprovals.TryGetValue(pair.Key, out int count) ||
                    count != pair.Value.Count)
                    return false;
            }
            return liveApprovals.All(pair =>
                pair.Key != null && pair.Value > 0);
        }

        /// <summary>Returns exactly one approved service batch through D2.</summary>
        private static PartyExchangeExecutionResult ExecuteFiefReturn(
            PartyExchangePlan plan)
        {
            FiefBatchTransferApproval approval = plan.FiefBatches?
                .SingleOrDefault();
            MobileParty source = plan.Source?.Party;
            FiefPartyManager manager = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>();
            if (approval == null || source == null || manager == null)
                return Result(false, "InvalidFiefReturnPlan", 0);
            Settlement interaction = plan.Purpose == PartyExchangePurpose.FinancialOptimization ? plan.TargetSettlement : plan.Destination?.Settlement;
            if (plan.Purpose != PartyExchangePurpose.PartyDisbandment &&
                plan.Purpose != PartyExchangePurpose.FinancialOptimization &&
                (source.CurrentSettlement != interaction ||
                 interaction != approval.SourceFief &&
                 interaction != approval.SourceVillage))
                return Result(false, "InvalidReturnLocation", 0);
            FiefReturnResult returned = manager.TryReturnFiefTroops(
                source,
                interaction,
                approval.SourceFief,
                approval.BatchId,
                approval.ApprovedCount,
                plan.Purpose,
                plan.Purpose == PartyExchangePurpose.FinancialOptimization
                    ? approval.Troops.Troops.ToDictionary(x => x.Key, x => x.Value.Count) : null);
            if (returned.ActualReturnedCount <= 0)
                return Result(
                    false,
                    returned.ReasonCode ?? "AuthoritativeFiefResultChanged",
                    0);
            return returned.ActualReturnedCount == approval.ApprovedCount
                ? Result(true, "Executed", returned.ActualReturnedCount)
                : Result(
                    TransferCommitStatus.PartiallyCommitted,
                    returned.ReasonCode ?? "AuthoritativeFiefResultChanged",
                    returned.ActualReturnedCount);
        }

        /// <summary>Checks exact healthy, wounded, and protected availability.</summary>
        private static bool ManifestAvailable(
            TroopRoster roster,
            TroopExchangeManifest manifest,
            IReadOnlyDictionary<CharacterObject, int> protectedCounts)
        {
            if (roster == null || manifest?.Troops == null || protectedCounts == null) return false;
            foreach (var pair in manifest.Troops)
            {
                if (pair.Key == null || pair.Key.IsHero || pair.Value == null ||
                    !TroopRosterLookup.TryGet(roster.GetTroopRoster(), pair.Key, out var element)) return false;
                int protectedCount = protectedCounts.TryGetValue(
                    pair.Key,
                    out int value) ? Math.Max(0, value) : 0;
                int healthy = Math.Max(0, element.Number - element.WoundedNumber);
                if (pair.Key == null || pair.Key.IsHero || pair.Value == null ||
                    pair.Value.Count <= 0 || pair.Value.WoundedCount < 0 ||
                    pair.Value.WoundedCount > element.WoundedNumber ||
                    pair.Value.Count - pair.Value.WoundedCount > healthy ||
                    pair.Value.Count > element.Number - protectedCount)
                    return false;
            }
            return true;
        }

        /// <summary>Matches a current live roster to a planning fingerprint.</summary>
        private static bool MatchesSnapshot(
            PartyTroopSource source,
            PartyRosterSnapshot snapshot)
        {
            if (snapshot == null) return true;
            if (source?.Party != null)
                return TroopTransferService.GetRosterFingerprint(source.Party) ==
                    snapshot.Fingerprint;
            if (source?.Kind == PartyTroopSourceKind.Fief && source.Roster != null)
                return GetFingerprint(source.Roster) == snapshot.Fingerprint;
            return false;
        }

        /// <summary>Builds the stable fingerprint format used for fief rosters.</summary>
        private static string GetFingerprint(TroopRoster roster) => string.Join(
            ";",
            roster.GetTroopRoster()
                .Where(item => item.Character != null)
                .OrderBy(item => item.Character.StringId)
                .Select(item => string.Format(
                    "{0}:{1}:{2}",
                    item.Character.StringId,
                    item.Number,
                    item.WoundedNumber))) + ";";

        /// <summary>Creates a compact execution result.</summary>
        private static PartyExchangeExecutionResult Result(
            bool executed,
            string reason,
            int count) => Result(
                executed
                    ? TransferCommitStatus.Committed
                    : TransferCommitStatus.Rejected,
                reason,
                count);

        private static PartyExchangeExecutionResult Result(
            TransferCommitStatus status,
            string reason,
            int count) => new PartyExchangeExecutionResult
        {
            Status = status,
            ReasonCode = reason,
            TransferredCount = Math.Max(0, count)
        };

        private static void CompleteResultMetadata(
            PartyExchangePlan plan,
            PartyExchangeExecutionResult result)
        {
            if (plan == null || result == null) return;
            result.OperationId = plan.OperationId;
            result.RequestedCount = Math.Max(0, plan.RequestedCount);
            result.ApprovedCount = Math.Max(
                0,
                plan.SourceToDestination?.TotalCount ?? 0);
            result.SourceFingerprint = CaptureFingerprint(plan.Source);
            result.DestinationFingerprint = CaptureFingerprint(
                plan.Destination);
            result.FreezeDomain = null;
        }

        private static string CaptureFingerprint(PartyTroopSource source)
        {
            TroopRoster roster = source?.Party?.MemberRoster ?? source?.Roster;
            return roster == null ? string.Empty : GetFingerprint(roster);
        }

        /// <summary>Writes one audit record without exposing raw roster contents.</summary>
        private static void Log(
            PartyExchangePlan plan,
            PartyExchangeExecutionResult result)
        {
            MobileParty party = plan?.Initiator ??
                plan?.Destination?.Party ?? plan?.Source?.Party;
            bool unexpectedPartial = result?.Status == TransferCommitStatus.PartiallyCommitted &&
                (result.ReasonCode?.Contains("Exception") == true || result.ReasonCode?.Contains("Failed") == true || result.ReasonCode?.Contains("Mismatch") == true);
            bool failed = result?.Status == TransferCommitStatus.RecoveryRequired ||
                result?.ReasonCode?.Contains("Conservation") == true;
            bool exceptional = failed || result?.Status == TransferCommitStatus.RecoveryRequired ||
                unexpectedPartial ||
                result?.Status == TransferCommitStatus.RolledBack;
            if (!exceptional && string.IsNullOrEmpty(plan?.AttemptId) &&
                !RecruitmentLogFilter.ShouldLog(party)) return;
            bool actualChange = result?.HasCommittedChanges == true && result.TransferredCount > 0;
            LogLevel level = failed ? LogLevel.Error : exceptional ? LogLevel.Warn : actualChange ? LogLevel.Info : LogLevel.Debug;
            if (!ModLogger.IsEnabled(level)) return;
            var message = new TextObject(actualChange
                ? "{=MA_LogExchangeDone}[Unified transfer] {PARTY} at {SITE}: operation={OPERATION}, requested={REQUESTED}, approved={APPROVED}, actually transferred={ACTUAL}. Status={STATUS}, reason={REASON}, OperationId={OPERATION_ID}."
                : "{=MA_LogExchangeRejected}[Unified transfer] {PARTY} at {SITE}: no transfer completed; operation={OPERATION}, requested={REQUESTED}, approved={APPROVED}, status={STATUS}, reason={REASON}. OperationId={OPERATION_ID}.");
            message.SetTextVariable("PARTY", PartyLogFormatter.GetDisplayName(party));
            message.SetTextVariable("SITE", plan?.TargetSettlement?.Name ?? plan?.Source?.Settlement?.Name ?? plan?.Destination?.Settlement?.Name ?? TextObject.GetEmpty());
            message.SetTextVariable("OPERATION", plan?.Operation.ToString() ?? "Unspecified");
            message.SetTextVariable("REQUESTED", result?.RequestedCount ?? 0);
            message.SetTextVariable("APPROVED", result?.ApprovedCount ?? 0);
            message.SetTextVariable("ACTUAL", result?.TransferredCount ?? 0);
            message.SetTextVariable("STATUS", result?.Status.ToString() ?? "MissingResult");
            message.SetTextVariable("REASON", GetReasonText(result?.ReasonCode));
            message.SetTextVariable("OPERATION_ID", result?.OperationId ?? plan?.OperationId ?? "Unspecified");
            if (level == LogLevel.Error) ModLogger.Error(message.ToString());
            else if (level == LogLevel.Warn) ModLogger.Warn(message.ToString());
            else if (level == LogLevel.Info) ModLogger.Info(message.ToString());
            else ModLogger.Debug(message.ToString());
        }

        /// <summary>Converts common refusal codes into readable Chinese.</summary>
        private static TextObject GetReasonText(string reason)
        {
            string key;
            switch (reason)
            {
                case "Executed":
                case "Committed":
                    key = "str_modifiedarmy_exchange_reason_executed";
                    break;
                case "NoApprovedCapacity":
                case "NoApprovedTroops":
                case "EmptyManifest":
                    key = "str_modifiedarmy_exchange_reason_no_troops";
                    break;
                case "RosterChanged":
                    key = "str_modifiedarmy_exchange_reason_roster_changed";
                    break;
                case "OperationAlreadyCompleted":
                    key = "str_modifiedarmy_exchange_reason_completed";
                    break;
                case "UnsafeAtExecution":
                case "InvalidOrUnsafeTransfer":
                    key = "str_modifiedarmy_exchange_reason_unsafe";
                    break;
                case "CapacityChanged":
                    key = "str_modifiedarmy_exchange_reason_capacity";
                    break;
                case "ManifestNoLongerAvailable":
                    key = "str_modifiedarmy_exchange_reason_unavailable";
                    break;
                case "MissingApprovedPlan":
                    key = "str_modifiedarmy_exchange_reason_missing_plan";
                    break;
                default:
                    TextObject fallback = GameTexts.FindText(
                        "str_modifiedarmy_exchange_reason_other");
                    fallback.SetTextVariable("REASON_CODE", reason ?? "Unknown");
                    return fallback;
            }
            return GameTexts.FindText(key);
        }

        /// <summary>
        /// Formats transferred troop types and total counts. Wounded counts remain
        /// part of the authoritative transfer manifest but are intentionally omitted
        /// from the player-facing summary.
        /// </summary>
        private static string FormatManifest(TroopExchangeManifest manifest)
        {
            if (manifest?.Troops == null || manifest.Troops.Count == 0)
                return GameTexts.FindText(
                    "str_modifiedarmy_exchange_manifest_none").ToString();
            return string.Join(", ", manifest.Troops
                .OrderBy(pair => pair.Key?.StringId, StringComparer.Ordinal)
                .Select(pair =>
                {
                    TextObject item = GameTexts.FindText(
                        "str_modifiedarmy_exchange_manifest_item");
                    item.SetTextVariable(
                        "TROOP_NAME",
                        pair.Key?.Name ?? new TextObject("Unknown troop"));
                    item.SetTextVariable("COUNT", pair.Value?.Count ?? 0);
                    return item.ToString();
                }));
        }

        private static int GetUnprotectedRegularCount(MobileParty party)
        {
            if (party?.MemberRoster == null) return 0;
            FiefPartyManager manager = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>();
            Dictionary<CharacterObject, int> protectedCounts = manager?
                .GetServingTroopCounts(party) ??
                new Dictionary<CharacterObject, int>();
            return party.MemberRoster.GetTroopRoster()
                .Where(item => item.Character?.IsHero != true)
                .Sum(item => Math.Max(0, item.Number -
                    (protectedCounts.TryGetValue(item.Character,
                        out int protectedCount) ? protectedCount : 0)));
        }

        private static int GetProjectedWage(MobileParty destination,
            TroopExchangeManifest incoming)
        {
            if (destination?.MemberRoster == null) return int.MaxValue;
            TroopRoster roster = TroopRoster.CreateDummyTroopRoster();
            roster.Add(destination.MemberRoster);
            foreach (var pair in incoming.Troops)
                roster.AddToCounts(pair.Key, pair.Value.Count, false,
                    pair.Value.WoundedCount, 0, true, -1);
            return FiefWageForecastModel.GetWage(destination, roster,
                FiefWageForecastModel.GetExemptions(destination, 0));
        }

    }
}
