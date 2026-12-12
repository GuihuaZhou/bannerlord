// Clan military-finance diagnostics observe completed snapshots, allocations,
// reservations and optimization transactions. They never calculate policy or
// mutate campaign resources; all routine detail is routed to the module log.
using ModifiedArmy.ForceManagement.Contracts;
using ModifiedArmy.ForceManagement.Services;
using ModifiedArmy.PartyManagement.Finance.Contracts;
using ModifiedArmy.Recruitment.Diagnostics;
using ModifiedArmy.Recruitment.Finance;
using ModifiedArmy.Tool;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ModifiedArmy.PartyManagement.Finance.Diagnostics
{
    /// <summary>
    /// Emits bounded, localized file diagnostics for the authoritative clan
    /// military-finance workflow and its resource transaction boundaries.
    /// </summary>
    internal static class ClanMilitaryFinanceDiagnostics
    {
        /// <summary>Bounds stale-batch preview detail to one troop/party/batch per campaign day.
        /// The diagnostic never reconciles or deletes authoritative service records.</summary>
        internal static void LogMissingPreviewTroop(MobileParty party, CharacterObject troop, string batchId)
        {
            if (party == null || troop == null || !CanWrite(party.ActualClan)) return;
            string key = "fiscal-missing-row:" + party.StringId + ":" + batchId + ":" + troop.StringId;
            if (!DiagnosticState.Changed(key, ((int)CampaignTime.Now.ToDays).ToString(), true)) return;
            var text = GameTexts.FindText("str_modifiedarmy_fiscal_missing_preview_troop");
            text.SetTextVariable("PARTY_NAME", PartyLogFormatter.GetDisplayName(party));
            text.SetTextVariable("CLAN_NAME", PartyLogFormatter.GetClanDisplayName(party.ActualClan));
            text.SetTextVariable("TROOP_NAME", troop.Name);
            text.SetTextVariable("BATCH_ID", batchId ?? "Unknown");
            ModLogger.FileDebug(text.ToString());
        }
        /// <summary>Reports interrupted daily work without replaying already committed resource writes.</summary>
        internal static void LogDailyFailure(Clan clan, Exception exception)
        {
            if (!CanWrite(clan)) return;
            var text = GameTexts.FindText("str_modifiedarmy_fiscal_daily_interrupted");
            text.SetTextVariable("CLAN_NAME", PartyLogFormatter.GetClanDisplayName(clan));
            text.SetTextVariable("ERROR", exception.ToString());
            ModLogger.FileError(text.ToString());
        }
        /// <summary>Reports the daily frozen-budget outcome, including unresolved and allocation-only pressure.</summary>
        internal static void LogDailyOutcome(Clan clan, ClanMilitaryManagementPlan before, ClanMilitaryManagementPlan after)
        {
            if (!CanWrite(clan)) return;
            var text = GameTexts.FindText("str_modifiedarmy_fiscal_daily_outcome");
            text.SetTextVariable("CLAN_NAME", PartyLogFormatter.GetClanDisplayName(clan));
            text.SetTextVariable("DAY", (int)CampaignTime.Now.ToDays);
            text.SetTextVariable("BUDGET", after.Budget);
            text.SetTextVariable("BEFORE0", before.ActualWage);
            text.SetTextVariable("AFTER0", after.ActualWage);
            text.SetTextVariable("BEFORE7", before.ForecastWage7);
            text.SetTextVariable("AFTER7", after.ForecastWage7);
            text.SetTextVariable("ALLOCATED", after.Allocations.Sum(x => (long)x.ApprovedLimit));
            text.SetTextVariable("RESERVED", after.PendingCreationReservations);
            text.SetTextVariable("NEED0", after.RequiredActualSaving);
            text.SetTextVariable("NEED7", after.RequiredForecastSaving);
            text.SetTextVariable("REASON", after.RequiresGlobalOptimization || after.RequiresLocalOptimization ? "SafeOptionsExhaustedOrPendingTask" :
                after.Allocations.Sum(x => (long)x.ApprovedLimit) + after.PendingCreationReservations > after.Budget ? "AllocationOvercommit" : "TargetsSatisfied");
            ModLogger.FileInfo(text.ToString());
        }

        /// <summary>Records native start separately from final settlement, without asserting estimated net savings.</summary>
        internal static void LogNativeDisband(MobileParty party, string reason)
        {
            if (!CanWrite(party?.ActualClan)) return;
            var text = GameTexts.FindText("str_modifiedarmy_fiscal_native_disband");
            text.SetTextVariable("PARTY_NAME", PartyLogFormatter.GetDisplayName(party));
            text.SetTextVariable("CLAN_NAME", PartyLogFormatter.GetClanDisplayName(party.ActualClan));
            text.SetTextVariable("REASON", reason);
            ModLogger.FileInfo(text.ToString());
        }
        internal static void LogDailySummary(Clan clan,
            ClanFiscalSnapshot fiscal, ClanMilitaryManagementPlan plan,
            ClanRecruitmentBudgetSnapshot recruitment,
            MilitaryEvaluationReason reason)
        {
            if (!CanWrite(clan) || fiscal?.IsValid != true || plan == null ||
                recruitment == null) return;
            if (!DiagnosticState.Changed(
                "military-fiscal-day:" + clan.StringId,
                fiscal.CampaignDay.ToString(), true)) return;

            TextObject text = GameTexts.FindText(
                "str_modifiedarmy_fiscal_daily_summary");
            text.SetTextVariable("CLAN_NAME",
                PartyLogFormatter.GetClanDisplayName(clan));
            text.SetTextVariable("GOLD", fiscal.Gold.ToString("F0"));
            text.SetTextVariable("NET_INCOME",
                fiscal.NetDailyIncome.ToString("F0"));
            text.SetTextVariable("RAW_NET_INCOME",
                fiscal.RawNetDailyIncome.ToString("F0"));
            text.SetTextVariable("EXPENSES",
                fiscal.DailyExpenses.ToString("F0"));
            text.SetTextVariable("RAW_EXPENSES",
                fiscal.RawDailyExpenses.ToString("F0"));
            text.SetTextVariable("SAMPLE_DAY",
                fiscal.LastFiscalSampleDay);
            text.SetTextVariable("RESERVE", fiscal.Reserve.ToString("F0"));
            text.SetTextVariable("SMOOTHED_GOLD", fiscal.SmoothedGold.ToString("F0"));
            text.SetTextVariable("ACTUAL_MILITARY_WAGE", fiscal.ActualMilitaryWageAtEvaluation);
            text.SetTextVariable("RAW_MILITARY_SURPLUS", fiscal.RawMilitarySurplus.ToString("F0"));
            text.SetTextVariable("SMOOTHED_MILITARY_SURPLUS", fiscal.SmoothedMilitarySurplus.ToString("F0"));
            text.SetTextVariable("MILITARY_WEALTH_RESERVE", fiscal.MilitaryWealthReserve.ToString("F0"));
            text.SetTextVariable("WEALTH_BUDGET", fiscal.WealthMilitaryWageBudget.ToString("F0"));
            text.SetTextVariable("INCOME_SUPPORT_BUDGET", fiscal.IncomeSupportMilitaryWageBudget.ToString("F0"));
            text.SetTextVariable("WAGE_SAMPLE_DAY", fiscal.LastWageFiscalSampleDay);
            text.SetTextVariable("BUDGET_BASIS", GameTexts.FindText(
                fiscal.MilitaryWageBudgetBasis == Models.MilitaryWageBudgetBasis.Wealth
                    ? "str_modifiedarmy_wage_basis_wealth" : "str_modifiedarmy_wage_basis_income"));
            text.SetTextVariable("WAGE_BUDGET", plan.Budget);
            text.SetTextVariable("ACTUAL_WAGE", plan.ActualWage);
            text.SetTextVariable("FORECAST_WAGE", plan.ForecastWage7);
            text.SetTextVariable("RESERVED",
                plan.PendingCreationReservations);
            text.SetTextVariable("PURCHASE_REMAINING",
                recruitment.RemainingPurchaseBudget.ToString("F0"));
            text.SetTextVariable("COMMITMENT_REMAINING",
                recruitment.RemainingCommitmentBudget.ToString("F0"));
            text.SetTextVariable("FIELD_COUNT",
                plan.Allocations.Count(item => item.Input?.IsGarrison != true));
            text.SetTextVariable("GARRISON_COUNT",
                plan.Allocations.Count(item => item.Input?.IsGarrison == true));
            text.SetTextVariable("REASON", reason.ToString());
            ModLogger.FileInfo(text.ToString());
        }

        internal static void LogAllocationChanges(Clan clan,
            ClanMilitaryManagementPlan plan)
        {
            if (!CanWrite(clan) || plan?.Allocations == null) return;
            List<WageLimitAllocation> changed = plan.Allocations
                .Where(item => item?.Input != null &&
                    item.PreviousLimit != item.ApprovedLimit)
                .OrderBy(item => item.Input.StableId,
                    StringComparer.Ordinal)
                .ToList();
            if (changed.Count == 0) return;

            const int detailLimit = 12;
            List<string> details = changed.Take(detailLimit)
                .Select(BuildAllocationEntry)
                .ToList();
            TextObject text = GameTexts.FindText(
                "str_modifiedarmy_wage_allocation_summary");
            text.SetTextVariable("CLAN_NAME",
                PartyLogFormatter.GetClanDisplayName(clan));
            text.SetTextVariable("CHANGE_COUNT", changed.Count);
            text.SetTextVariable("DETAILS", string.Join("; ", details));
            text.SetTextVariable("OMITTED",
                Math.Max(0, changed.Count - detailLimit));
            ModLogger.FileInfo(text.ToString());
        }

        internal static void LogCreationReserved(Clan clan,
            string attemptId, int amount, int available)
        {
            LogCreation(clan, null, attemptId,
                "str_modifiedarmy_creation_wage_reserved", amount,
                available, "Reserved", false);
        }

        internal static void LogCreationRejected(Clan clan,
            MobileParty party, string attemptId, int amount, int available,
            string reason)
        {
            LogCreation(clan, party, attemptId,
                "str_modifiedarmy_creation_wage_rejected", amount,
                available, reason ?? "Unknown", true);
        }

        internal static void LogCreationConverted(Clan clan,
            MobileParty party, string attemptId, int amount)
        {
            LogCreation(clan, party, attemptId,
                "str_modifiedarmy_creation_wage_converted", amount,
                0, "Converted", false);
        }

        internal static void LogCreationReleased(Clan clan,
            MobileParty party, string attemptId, int amount,
            bool wasConverted)
        {
            LogCreation(clan, party, attemptId,
                "str_modifiedarmy_creation_wage_released", amount,
                0, wasConverted ? "ConvertedReservation" :
                    "PendingReservation", false);
        }

        internal static void LogOptimizationPlan(MobileParty party,
            PartyForcePlanningContext context, PartyForcePlan plan)
        {
            PartyForceTask task = plan?.Task;
            if (!CanWrite(party?.ActualClan) ||
                (plan?.ReasonCode != "WarRestTaskPlanned" &&
                 plan?.ReasonCode != "FinancialGarrisonTransferPlanned") ||
                task == null)
                return;
            string key = task.TaskId ?? string.Format(
                "{0}:{1}:{2}", party?.StringId, task.CreatedDay,
                task.Version);
            if (!DiagnosticState.Changed(
                "financial-optimization-plan:" + key,
                task.Status + ":" + task.TargetSettlement?.StringId, true))
                return;

            WarRestDecision decision = context?.WarRest;
            TextObject text = GameTexts.FindText(
                "str_modifiedarmy_financial_optimization_plan");
            text.SetTextVariable("PARTY_NAME",
                PartyLogFormatter.GetDisplayName(party));
            text.SetTextVariable("SETTLEMENT_NAME",
                task.TargetSettlement?.Name ?? TextObject.GetEmpty());
            text.SetTextVariable("SOURCE", task.SourceKind.ToString());
            text.SetTextVariable("REQUIRED_ACTUAL",
                context?.Finance?.RequiredActualSaving ?? 0);
            text.SetTextVariable("REQUIRED_FORECAST",
                context?.Finance?.RequiredForecastSaving ?? 0);
            text.SetTextVariable("APPROVED_RETURN",
                decision?.ApprovedReturnCount ?? 0);
            text.SetTextVariable("APPROVED_TRANSFER",
                decision?.ApprovedRegularDonationCount ?? 0);
            text.SetTextVariable("BATCH_COUNT",
                decision?.CandidateFiefBatches?.Count ?? 0);
            text.SetTextVariable("TASK_ID", key);
            ModLogger.FileInfo(text.ToString());
        }

        internal static void LogOptimizationExecution(MobileParty party,
            Settlement settlement, PartyForceTask task,
            PartyExchangeExecutionResult result, int before, int after)
        {
            if (!CanWrite(party?.ActualClan) ||
                task?.Intent != PartyForceIntent.WarRest || result == null)
                return;
            TextObject text = GameTexts.FindText(
                "str_modifiedarmy_financial_optimization_execution");
            text.SetTextVariable("PARTY_NAME",
                PartyLogFormatter.GetDisplayName(party));
            text.SetTextVariable("SETTLEMENT_NAME",
                settlement?.Name ?? TextObject.GetEmpty());
            text.SetTextVariable("BEFORE", before);
            text.SetTextVariable("AFTER", after);
            text.SetTextVariable("REQUESTED", result.RequestedCount);
            text.SetTextVariable("APPROVED", result.ApprovedCount);
            text.SetTextVariable("TRANSFERRED", result.TransferredCount);
            text.SetTextVariable("STATUS", result.Status.ToString());
            text.SetTextVariable("REASON", result.ReasonCode ?? "Unknown");
            text.SetTextVariable("TASK_ID", task.TaskId ?? "none");
            text.SetTextVariable("OPERATION_ID",
                result.OperationId ?? "none");
            if (result.Status == TransferCommitStatus.Committed)
                ModLogger.FileInfo(text.ToString());
            else
                ModLogger.FileWarn(text.ToString());
        }

        internal static void LogImmediateOptimization(MobileParty party,
            FinancialDismissalResult result)
        {
            if (!CanWrite(party?.ActualClan) || result == null ||
                result.ReasonCode == "NotRequired") return;
            string state = string.Format("{0}:{1}:{2}:{3}",
                result.ReasonCode, result.WageAfter,
                result.UnresolvedActual, result.UnresolvedForecast);
            if (!DiagnosticState.Changed(
                "financial-immediate:" + party.StringId, state, false))
                return;
            TextObject text = GameTexts.FindText(
                "str_modifiedarmy_financial_immediate_execution");
            text.SetTextVariable("PARTY_NAME",
                PartyLogFormatter.GetDisplayName(party));
            text.SetTextVariable("REMOVED", result.Removed);
            text.SetTextVariable("WAGE_BEFORE", result.WageBefore);
            text.SetTextVariable("WAGE_AFTER", result.WageAfter);
            text.SetTextVariable("UNRESOLVED_ACTUAL",
                result.UnresolvedActual);
            text.SetTextVariable("UNRESOLVED_FORECAST",
                result.UnresolvedForecast);
            text.SetTextVariable("REASON", result.ReasonCode);
            if (result.ReasonCode == "FormalDisbandStarted")
                ModLogger.Notice(text.ToString());
            else if (result.UnresolvedActual > 0 ||
                result.UnresolvedForecast > 0)
                ModLogger.FileWarn(text.ToString());
            else ModLogger.FileInfo(text.ToString());
        }

        private static string BuildAllocationEntry(
            WageLimitAllocation allocation)
        {
            PartyWageInput input = allocation.Input;
            TextObject entry = GameTexts.FindText(input.IsGarrison
                ? "str_modifiedarmy_wage_allocation_garrison_entry"
                : "str_modifiedarmy_wage_allocation_field_entry");
            entry.SetTextVariable("NAME", input.IsGarrison
                ? input.Settlement?.Name ?? TextObject.GetEmpty()
                : PartyLogFormatter.GetDisplayName(input.Party));
            entry.SetTextVariable("PREVIOUS", allocation.PreviousLimit);
            entry.SetTextVariable("APPROVED", allocation.ApprovedLimit);
            entry.SetTextVariable("ACTUAL", input.ActualWage);
            entry.SetTextVariable("FORECAST", input.ForecastWage7);
            entry.SetTextVariable("GROWTH", allocation.UsedDailyGrowth
                ? GameTexts.FindText("str_modifiedarmy_common_yes")
                : GameTexts.FindText("str_modifiedarmy_common_no"));
            return entry.ToString();
        }

        private static void LogCreation(Clan clan, MobileParty party,
            string attemptId, string templateId, int amount, int available,
            string reason, bool warning)
        {
            if (!CanWrite(clan)) return;
            TextObject text = GameTexts.FindText(templateId);
            text.SetTextVariable("CLAN_NAME",
                PartyLogFormatter.GetClanDisplayName(clan));
            text.SetTextVariable("PARTY_NAME", party == null
                ? GameTexts.FindText("str_modifiedarmy_common_none")
                : PartyLogFormatter.GetDisplayName(party));
            text.SetTextVariable("AMOUNT", amount);
            text.SetTextVariable("AVAILABLE", available);
            text.SetTextVariable("REASON", reason);
            text.SetTextVariable("ATTEMPT_ID", attemptId ?? "none");
            if (warning) ModLogger.FileWarn(text.ToString());
            else ModLogger.FileInfo(text.ToString());
        }

        private static bool CanWrite(Clan clan) =>
            RecruitmentLogFilter.ShouldLog(clan);
    }
}
