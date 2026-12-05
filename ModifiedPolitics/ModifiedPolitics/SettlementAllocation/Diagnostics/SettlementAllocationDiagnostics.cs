// Settlement allocation diagnostics observe the native decision without changing campaign state.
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

        private static void Write(SettlementClaimantDecision decision, string template, string reason = null)
        {
            if (Clan.PlayerClan?.Kingdom == null || decision.Kingdom != Clan.PlayerClan.Kingdom)
                return;

            var text = new TextObject(template);
            text.SetTextVariable("SETTLEMENT", decision.Settlement.Name);
            text.SetTextVariable("KINGDOM", decision.Kingdom.Name);
            if (reason != null)
                text.SetTextVariable("REASON", reason);
            ModLogger.FileInfo(text.ToString());
        }
    }
}
