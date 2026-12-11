// Daily fiscal execution: only consumes explicitly selected batches under native-day
// authorization. Rosters, service ledgers and native disband lifecycle retain ownership.
using ModifiedArmy.ForceManagement.Models;
using ModifiedArmy.ForceManagement.Behaviors;
using ModifiedArmy.PartyManagement.Finance.Services;
using ModifiedArmy.PartyManagement.Finance.Contracts;
using ModifiedArmy.PartyManagement.Finance.Diagnostics;
using System;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Actions;
namespace ModifiedArmy.ForceManagement.Services
{
    internal sealed class FinancialDismissalResult
    {
        public int Removed { get; set; }
        public int WageBefore { get; set; }
        public int WageAfter { get; set; }
        public int UnresolvedActual { get; set; }
        public int UnresolvedForecast { get; set; }
        public string ReasonCode { get; set; }
    }
    internal static class FinancialOptimizationExecutionService
    {
        /// <summary>Revalidates identity, 75 and ordinary availability, then observes any partial commit.</summary>
        internal static bool Commit(Clan clan, FiscalPersonnelBatch batch, int need0, int need7)
        {
            var party = batch?.Party;
            if (!ClanFinancialEvaluationService.IsDailyAuthorized(clan) || !ClanFinancialOptimizationCoordinator.CanOperate(clan, party)) return false;
            var approved = FiscalRosterPreview.Ordinary(party, batch.Troop, batch.Count, need0, need7);
            if (approved == null) return false;
            if (!FiscalRosterPreview.TryRead(party, out var wagesBefore)) return false;
            int beforeCount = party.MemberRoster.GetTroopCount(batch.Troop);
            var before = new FinancialDismissalResult { WageBefore = party.TotalWage };
            Exception failure = null;
            try { party.MemberRoster.AddToCounts(batch.Troop, -approved.Count, false, 0, 0, true, -1); }
            catch (Exception ex) { failure = ex; }
            before.Removed = Math.Max(0, beforeCount - party.MemberRoster.GetTroopCount(batch.Troop));
            before.WageAfter = party.TotalWage;
            bool measured = FiscalRosterPreview.TryRead(party, out var wagesAfter);
            int saved0 = measured ? wagesBefore.Actual - wagesAfter.Actual : 0;
            int saved7 = measured ? wagesBefore.Forecast - wagesAfter.Forecast : 0;
            before.UnresolvedActual = Math.Max(0, need0 - saved0);
            before.UnresolvedForecast = Math.Max(0, need7 - saved7);
            before.ReasonCode = failure == null ? "ImmediateDismissalCompleted" : "ImmediateDismissalCallbackFailed:" + failure.GetType().Name;
            bool progressed = measured && FinancialPersonnelPolicy.EffectiveSaving(need0, need7, saved0, saved7) > 0;
            if (failure == null && !progressed) before.ReasonCode = "ObservedWageNoProgress";
            ClanMilitaryFinanceDiagnostics.LogImmediateOptimization(party, before);
            if (before.Removed > 0) ClanFinancialEvaluationService.RequestMilitaryEvaluation(clan, MilitaryEvaluationReason.TaskCommitted, false);
            return before.Removed > 0 && failure == null && progressed;
        }
        /// <summary>Marks fiscal intent before native callbacks; never substitutes a destination or settles resources.</summary>
        internal static bool StartDisband(Clan clan, MobileParty party, int actual, int budget)
        {
            var lifecycle = Campaign.Current?.GetCampaignBehavior<FinancialDisbandBehavior>();
            if (!FinancialPersonnelPolicy.CanDisband(ClanFinancialEvaluationService.IsDailyAuthorized(clan),
                ClanFinancialEvaluationService.GetCurrentPlan(clan)?.RequiresGlobalOptimization == true,
                ClanFinancialEvaluationService.TryReadFiscal(clan)?.IsValid == true, actual, budget, false,
                lifecycle?.HasActiveForClan(clan) == true) || party?.TotalWage <= 0 ||
                !ClanFinancialOptimizationCoordinator.CanOperate(clan, party) || lifecycle == null || lifecycle.HasActiveForClan(clan)) return false;
            lifecycle.Approve(party);
            string reason = "DisbandSavingEstimateUnknown";
            try { DisbandPartyAction.StartDisband(party); }
            catch (Exception ex) { reason = "NativeDisbandCallbackFailed:" + ex.GetType().Name; }
            finally
            {
                // Native state/events prove success, even if a later callback throws.
                if (party.IsActive && !FinancialDisbandBehavior.IsNativeDisbanding(party)) lifecycle.RemoveUnstarted(party);
            }
            bool started = !party.IsActive || FinancialDisbandBehavior.IsNativeDisbanding(party);
            ClanMilitaryFinanceDiagnostics.LogNativeDisband(party, started ? "NativeStartObserved:" + reason : "NativeStartNotObserved:" + reason);
            return started;
        }
    }
}
