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

        private static TextObject Mode(string mode)
        {
            switch (mode)
            {
                case "Overlap": return new TextObject("{=MP_UIModeOverlap}both panels active");
                case "Managed": return new TextObject("{=MP_UIModeManaged}custom panel active");
                case "Native": return new TextObject("{=MP_UIModeNative}native panel active");
                default: return new TextObject("{=MP_UIModeIdle}idle");
            }
        }

        private static TextObject Visible(bool value) => new TextObject(value
            ? "{=MP_UIVisible}visible" : "{=MP_UIHidden}hidden");
        private static TextObject Active(bool value) => new TextObject(value
            ? "{=MP_UIActive}active" : "{=MP_UIInactive}inactive");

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
            if (mode == "Idle" && !overlay && !native && !managed.IsAsking && !managed.IsResult)
            {
                _previousDecision = null;
                _previousMode = mode;
                _previousSnapshot = null;
                return;
            }
            string snapshot = $"{kingdom.StringId}|{mode}|{managed.IsAsking}|{managed.IsResult}|{vm.IsActive}|{overlay}|{native}|{vm.CurrentDecision?.DecisionOptionsList?.Count}";
            if (ReferenceEquals(_previousDecision, vm.CurrentDecision) && snapshot == _previousSnapshot)
                return;
            var text = new TextObject("{=MP_ElectionUiVisibilityChanged}[Decision UI] {KINGDOM} changed from {PREVIOUS} to {MODE}. Native panel is {NATIVE} with {OPTIONS} options. Prompt is {ASKING}, result is {RESULT}, overlay is {OVERLAY} and navigation is {NAVIGATION}.");
            text.SetTextVariable("KINGDOM", kingdom.Name);
            text.SetTextVariable("MODE", Mode(mode));
            text.SetTextVariable("PREVIOUS", Mode(_previousMode));
            text.SetTextVariable("OPTIONS", vm.CurrentDecision?.DecisionOptionsList?.Count.ToString()
                ?? new TextObject("{=MP_UIUnknownCount}unknown").ToString());
            text.SetTextVariable("ASKING", Visible(managed.IsAsking));
            text.SetTextVariable("RESULT", Visible(managed.IsResult));
            text.SetTextVariable("OVERLAY", Visible(overlay));
            text.SetTextVariable("NATIVE", Visible(native));
            text.SetTextVariable("NAVIGATION", Active(vm.IsActive));
            if (mode == "Overlap" || mode == "Idle") ModLogger.FileWarn(text.ToString());
            else ModLogger.FileDebug(text.ToString());
            _previousDecision = vm.CurrentDecision;
            _previousSnapshot = snapshot;
            _previousMode = mode;
        }
    }
}
