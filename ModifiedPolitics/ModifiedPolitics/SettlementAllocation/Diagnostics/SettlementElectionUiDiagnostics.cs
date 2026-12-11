// Decision UI diagnostics observe VM-owned state; instance snapshots never mutate elections or persist campaign data.
using ModifiedPolitics.SettlementAllocation.Presentation;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions;
using TaleWorlds.Localization;

namespace ModifiedPolitics.SettlementAllocation.Diagnostics
{
    internal sealed class SettlementElectionUiDiagnostics
    {
        private object _previousDecision;
        private string _previousSnapshot;
        private string _previousMode = "Idle";

        /// <summary>Logs changed snapshots only in the player's kingdom; overlapping owners remain untouched.</summary>
        internal void Observe(KingdomDecisionsVM vm, SettlementElectionVM managed, bool overlay, bool native)
        {
            var kingdom = Clan.PlayerClan?.Kingdom;
            if (kingdom == null)
            {
                _previousDecision = null;
                _previousSnapshot = null;
                _previousMode = "Idle";
                return;
            }
            string mode = managed.IsOpen ? (vm.IsCurrentDecisionActive ? "Overlap" : "Managed") :
                (vm.IsCurrentDecisionActive ? "Native" : "Idle");
            string snapshot = $"{kingdom.StringId}|{mode}|{managed.IsAsking}|{managed.IsResult}|{vm.IsActive}";
            if (ReferenceEquals(_previousDecision, vm.CurrentDecision) && snapshot == _previousSnapshot)
                return;
            var text = new TextObject("{=MP_ElectionUiVisibilityChanged}[Decision UI] Kingdom={KINGDOM}, mode={MODE}, previous={PREVIOUS}, nativeVM={VM}, nativeActive={ACTIVE}, nativeOptions={OPTIONS}, managedOpen={OPEN}, managedAsking={ASKING}, managedResult={RESULT}, overlay={OVERLAY}, nativeVisible={NATIVE}, navigationActive={NAVIGATION}");
            text.SetTextVariable("KINGDOM", kingdom.Name);
            text.SetTextVariable("MODE", mode);
            text.SetTextVariable("PREVIOUS", _previousMode);
            text.SetTextVariable("VM", vm.CurrentDecision?.GetType().Name ?? "N/A");
            text.SetTextVariable("ACTIVE", vm.IsCurrentDecisionActive.ToString());
            text.SetTextVariable("OPTIONS", vm.CurrentDecision?.DecisionOptionsList?.Count.ToString() ?? "N/A");
            text.SetTextVariable("OPEN", managed.IsOpen.ToString());
            text.SetTextVariable("ASKING", managed.IsAsking.ToString());
            text.SetTextVariable("RESULT", managed.IsResult.ToString());
            text.SetTextVariable("OVERLAY", overlay.ToString());
            text.SetTextVariable("NATIVE", native.ToString());
            text.SetTextVariable("NAVIGATION", vm.IsActive.ToString());
            if (mode == "Overlap") ModLogger.FileWarn(text.ToString());
            else ModLogger.FileInfo(text.ToString());
            _previousDecision = vm.CurrentDecision;
            _previousSnapshot = snapshot;
            _previousMode = mode;
        }
    }
}
