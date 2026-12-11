// Election presentation observes native and managed VM owners; it changes only visibility and preserves completion/save semantics.
using System;
using System.Runtime.CompilerServices;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using HarmonyLib;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions;
using TaleWorlds.Library;
using ModifiedPolitics.SettlementAllocation.Diagnostics;

namespace ModifiedPolitics.SettlementAllocation.Presentation
{
    [ViewModelMixin("RefreshValues")]
    public sealed class SettlementElectionVMMixin : BaseViewModelMixin<KingdomDecisionsVM>
    {
        private static readonly ConditionalWeakTable<KingdomDecisionsVM, SettlementElectionVMMixin> Instances =
            new ConditionalWeakTable<KingdomDecisionsVM, SettlementElectionVMMixin>();
        private static readonly System.Reflection.FieldInfo RefreshKingdom =
            AccessTools.Field(typeof(KingdomDecisionsVM), "_refreshKingdomManagement");

        private readonly KingdomDecisionsVM _vm;
        private bool _overlayVisible;
        private bool _nativeVisible;
        private bool _finalizing;
        private readonly SettlementElectionUiDiagnostics _diagnostics = new SettlementElectionUiDiagnostics();

        public SettlementElectionVMMixin(KingdomDecisionsVM vm) : base(vm)
        {
            _vm = vm;
            Instances.Add(vm, this);
            SettlementElection.Closed += OnClosed;
        }

        [DataSourceProperty] public SettlementElectionVM SettlementElection { get; } = new SettlementElectionVM();

        [DataSourceProperty] public bool IsElectionOverlayVisible => _overlayVisible;
        [DataSourceProperty] public bool IsNativeElectionVisible => _nativeVisible;

        internal static void RefreshVisibility(KingdomDecisionsVM vm)
        {
            if (Instances.TryGetValue(vm, out var mixin))
                mixin.RefreshVisibility();
        }

        /// <summary>Publishes parent-scope visibility from authoritative VM state without advancing either election.</summary>
        private void RefreshVisibility()
        {
            bool overlay = _vm.IsCurrentDecisionActive || SettlementElection.IsOpen;
            bool native = _vm.IsCurrentDecisionActive && !SettlementElection.IsOpen;
            _vm.IsActive = overlay;
            if (_overlayVisible != overlay)
            {
                _overlayVisible = overlay;
                _vm.OnPropertyChangedWithValue(overlay, nameof(IsElectionOverlayVisible));
            }
            if (_nativeVisible != native)
            {
                _nativeVisible = native;
                _vm.OnPropertyChangedWithValue(native, nameof(IsNativeElectionVisible));
            }
            _diagnostics.Observe(_vm, SettlementElection, overlay, native);
        }

        private void OnClosed()
        {
            if (_finalizing)
                return;
            RefreshVisibility();
            (RefreshKingdom?.GetValue(_vm) as Action)?.Invoke();
        }

        internal static SettlementElectionVM Find(KingdomDecisionsVM vm) =>
            Instances.TryGetValue(vm, out var mixin) ? mixin.SettlementElection : null;

        public override void OnFinalize()
        {
            _finalizing = true;
            SettlementElection.CloseInternal();
            Instances.Remove(_vm);
            base.OnFinalize();
        }
    }
}
