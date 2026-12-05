// Settlement allocation diagnostics observe the native decision without changing campaign state.
using System;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Localization;

namespace ModifiedPolitics.SettlementAllocation.Diagnostics
{
    internal static class SettlementAllocationDiagnostics
    {
        internal static void Queued(SettlementClaimantDecision decision) =>
            Write(decision, "{=MP_AllocationQueued}[Settlement Allocation] {SETTLEMENT} in {KINGDOM} entered the managed allocation queue.");

        internal static void Cancelled(SettlementClaimantDecision decision, string reason) =>
            Write(decision, "{=MP_AllocationCancelled}[Settlement Allocation] Allocation of {SETTLEMENT} in {KINGDOM} was cancelled. reason={REASON}", reason);

        /// <summary>Logs transitions in the player kingdom with the current native trigger time.</summary>
        internal static void ClaimStage(SettlementClaimantDecision decision, string reason)
        {
            var template = reason switch
            {
                "Pending" => "{=MP_ClaimPending}[Settlement Allocation] The {SETTLEMENT} claim window in {KINGDOM} closes in {DAYS} days.",
                "NoticeCreated" => "{=MP_ClaimNoticeCreated}[Settlement Allocation] A claim notice was issued for {SETTLEMENT} in {KINGDOM}.",
                "Claim" => "{=MP_ClaimAccepted}[Settlement Allocation] The player claimed {SETTLEMENT} in {KINGDOM}. Election in {DAYS} days.",
                "TimedOut" => "{=MP_ClaimTimedOut}[Settlement Allocation] The claim window for {SETTLEMENT} in {KINGDOM} expired. Election in {DAYS} days.",
                "ElectionReady" => "{=MP_ClaimElectionReady}[Settlement Allocation] The allocation of {SETTLEMENT} in {KINGDOM} reached election preparation.",
                _ => "{=MP_ClaimElectionScheduled}[Settlement Allocation] The election for {SETTLEMENT} in {KINGDOM} is scheduled in {DAYS} days. reason={REASON}"
            };
            Write(decision, template, reason);
        }

        /// <summary>Reports a native time update failure without repeating the mutation.</summary>
        internal static void TimeFailed(SettlementClaimantDecision decision, Exception exception) =>
            Write(decision, "{=MP_ClaimTimeFailed}[Settlement Allocation] Could not update the date for {SETTLEMENT} in {KINGDOM}. error={REASON}",
                exception.GetType().Name, true);

        private static void Write(SettlementClaimantDecision decision, string template, string reason = null, bool error = false)
        {
            if (Clan.PlayerClan?.Kingdom == null || decision.Kingdom != Clan.PlayerClan.Kingdom)
                return;

            var text = new TextObject(template);
            text.SetTextVariable("SETTLEMENT", decision.Settlement.Name);
            text.SetTextVariable("KINGDOM", decision.Kingdom.Name);
            if (reason != null)
                text.SetTextVariable("REASON", reason);
            text.SetTextVariable("DAYS", Math.Max(0f, decision.TriggerTime.RemainingDaysFromNow).ToString("0.0"));
            if (error)
                ModLogger.FileError(text.ToString());
            else
                ModLogger.FileInfo(text.ToString());
        }
    }
}
