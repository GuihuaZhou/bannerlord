// Independent fullscreen layer copied from the mod election layout. The screen owns input and its movie.
// Closing normally is authorized only by the completed faction session; kingdom election UI is never rebound.
using System;
using System.Collections.Generic;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.InputSystem;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace ModifiedPolitics.SettlementAllocation.Presentation
{
    internal sealed class FactionCouncilScreen : ScreenBase
    {
        private readonly SettlementClaimantDecision _decision;
        private readonly bool _kingdom;
        private readonly List<SpriteCategory> _loaded = new List<SpriteCategory>();
        private GauntletLayer _layer;
        private GauntletMovieIdentifier _movie;
        private FactionCouncilVM _view;
        private bool _close, _startPending;
        private FactionCouncilScreen(SettlementClaimantDecision decision, bool kingdom = false) { _decision = decision; _kingdom = kingdom; }

        /// <summary>Each faction screen is a separate movie and VM, including when opened from the map attendance invite.</summary>
        internal static void Show(SettlementClaimantDecision decision) => ScreenManager.PushScreen(new FactionCouncilScreen(decision));

        /// <summary>Use the same cards and input handling for the kingdom negotiation session.</summary>
        internal static void ShowKingdom(SettlementClaimantDecision decision)
        {
            if (ScreenManager.TopScreen is FactionCouncilScreen) return;
            ScreenManager.PushScreen(new FactionCouncilScreen(decision, true));
        }

        protected override void OnInitialize()
        {
            base.OnInitialize();
            try
            {
                foreach (string name in new[] { "ui_kingdom", "ui_barter", "ui_encyclopedia" })
                {
                    var category = UIResourceManager.GetSpriteCategory(name);
                    if (category != null && !category.IsLoaded) { category.Load(); _loaded.Add(category); }
                }
                _view = new FactionCouncilVM(_decision, () => _close = true, _kingdom);
                _layer = new GauntletLayer("FactionCouncil", 500, true);
                _movie = _layer.LoadMovie("FactionCouncil", _view);
                // The global map bar polls game keys on the focused top screen even without a keypress.
                // Match native kingdom panels before exposing this input context to ScreenManager.
                _layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("Generic"));
                _layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("GenericPanelGameKeyCategory"));
                _layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("GenericCampaignPanelsGameKeyCategory"));
                _layer.InputRestrictions.SetInputRestrictions(true, InputUsageMask.All);
                _layer.IsFocusLayer = true;
                AddLayer(_layer);
                ScreenManager.TrySetFocus(_layer);
                _startPending = true;
            }
            catch (Exception ex) { FactionCouncilDiagnostics.Failure(_decision, "Initialize", ex); _close = true; }
        }

        protected override void OnFrameTick(float dt)
        {
            base.OnFrameTick(dt);
            if (Campaign.Current != null) Campaign.Current.TimeControlMode = CampaignTimeControlMode.Stop;
            if (_startPending && !InformationManager.IsAnyInquiryActive())
            {
                _startPending = false;
                try { _view.Start(); }
                catch (Exception ex) { FactionCouncilDiagnostics.Failure(_decision, "StartSession", ex); _close = true; }
            }
            _view?.Check();
            if (_close && ScreenManager.TopScreen == this) ScreenManager.PopScreen();
        }

        protected override void OnFinalize()
        {
            _view?.OnFinalize();
            if (_layer != null)
            {
                ScreenManager.TryLoseFocus(_layer);
                _layer.InputRestrictions.ResetInputRestrictions();
                if (_movie != null) _layer.ReleaseMovie(_movie);
                RemoveLayer(_layer);
            }
            foreach (var category in _loaded) category.Unload();
            base.OnFinalize();
        }
    }
}
