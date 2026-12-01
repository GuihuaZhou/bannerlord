// Owns the recruitment-weight popup draft and commits the complete eligible
// key set atomically through the persisted preference behavior.
using ModifiedArmy.Recruitment.Preferences.Behaviors;
using ModifiedArmy.Recruitment.Preferences.Models;
using ModifiedArmy.Models.Fief;
using ModifiedArmy.Recruitment.Preferences.Diagnostics;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Selector;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ModifiedArmy.Recruitment.Preferences.Presentation
{
    internal sealed class RecruitmentWeightVM : ViewModel
    {
        private readonly Settlement _settlement;
        private readonly SettlementProfessionalPreferenceBehavior _behavior;
        private readonly Action _close;
        private readonly string _templateId;
        private readonly string _ownerClanId;
        private readonly FiefPartyTemplate _fiefTemplate;
        private readonly MBBindingList<RecruitmentWeightTroopItemVM> _professionalTroops = new();
        private readonly MBBindingList<RecruitmentWeightTroopItemVM> _fiefTroops = new();
        private FiefWeightMode? _selectedMode;
        private bool _isFiefTab;
        private bool _isSynchronizingSelectors;
        private SelectorVM<SelectorItemVM> _troopTypeSelector;
        private SelectorVM<SelectorItemVM> _schemeSelector;

        internal RecruitmentWeightVM(Settlement settlement,
            SettlementProfessionalPreferenceBehavior behavior, Action close)
        {
            _settlement = settlement ?? throw new ArgumentNullException(nameof(settlement));
            _behavior = behavior ?? throw new ArgumentNullException(nameof(behavior));
            _close = close ?? throw new ArgumentNullException(nameof(close));

            ProfessionalRecruitmentEligibilitySnapshot snapshot =
                ProfessionalRecruitmentEligibilityModel.Evaluate(settlement);
            _fiefTemplate = Campaign.Current?.GetCampaignBehavior<FiefPartyManager>()?
                .GetFiefData(settlement)?.GetFiefPartyTemplate();
            if (snapshot?.Template == null && _fiefTemplate == null)
                throw new InvalidOperationException("The settlement has no recruitment template.");
            _templateId = snapshot?.Template?.TemplateId;
            _ownerClanId = settlement.OwnerClan?.StringId;
            IReadOnlyDictionary<string, int> current = snapshot?.Template == null
                ? new Dictionary<string, int>() : behavior.ReconcileProfessionalWeights(settlement);
            foreach (var entry in snapshot?.EligibleEntries ??
                Enumerable.Empty<ModifiedArmy.Recruitment.Pools.Models.TroopProductionEntry>())
            {
                int weight = current.TryGetValue(entry.Troop.StringId, out int value)
                    ? value : entry.Weight;
                _professionalTroops.Add(new RecruitmentWeightTroopItemVM(entry.Troop, weight,
                    entry.Weight, OpenEncyclopedia, true, OnProfessionalWeightChanged));
            }
            if (_fiefTemplate != null)
            {
                var effective = behavior.GetFiefWeights(settlement);
                foreach (var entry in _fiefTemplate.TroopEntries)
                    _fiefTroops.Add(new RecruitmentWeightTroopItemVM(entry.Troop,
                        effective.TryGetValue(entry.Troop.StringId, out int weight)
                            ? weight : entry.Weight, entry.Weight, OpenEncyclopedia, false));
                _selectedMode = MatchMode(effective);
            }
            _isFiefTab = snapshot?.Template == null;
            TitleText = new TextObject("{=ModifiedArmy_RecruitmentWeightTitle}Recruitment management").ToString();
            ResetText = new TextObject("{=ModifiedArmy_RecruitmentWeightReset}Restore defaults").ToString();
            ApplyText = new TextObject("{=ModifiedArmy_RecruitmentWeightApply}Apply changes").ToString();
            EmptyText = new TextObject("{=ModifiedArmy_RecruitmentWeightEmpty}No professional troops are currently eligible.").ToString();
            ProfessionalText = new TextObject("{=ModifiedArmy_WeightProfessionalTab}Professional troops").ToString();
            FiefText = new TextObject("{=ModifiedArmy_WeightFiefTab}Feudal troops").ToString();
            DefaultText = new TextObject("{=ModifiedArmy_WeightDefault}Default").ToString();
            QualityText = new TextObject("{=ModifiedArmy_WeightQuality}Quality first").ToString();
            QuantityText = new TextObject("{=ModifiedArmy_WeightQuantity}Quantity first").ToString();
            CancelChangesText = new TextObject("{=ModifiedArmy_WeightCancelChanges}Cancel changes").ToString();
            FiefHintText = new TextObject("{=ModifiedArmy_WeightFiefHint}Zero weight stops new supply for this branch; existing soldiers remain.").ToString();
            FiefEmptyText = new TextObject("{=ModifiedArmy_WeightFiefEmpty}No feudal troop template is available.").ToString();
            TroopTypeText = new TextObject("{=ModifiedArmy_WeightTroopType}Troop type").ToString();
            SchemeText = new TextObject("{=ModifiedArmy_WeightScheme}Scheme").ToString();
            CustomText = new TextObject("{=ModifiedArmy_WeightCustom}Custom").ToString();
            BuildTroopTypeSelector();
            RebuildSchemeSelector();
        }

        [DataSourceProperty] public string TitleText { get; }
        [DataSourceProperty] public string ResetText { get; }
        [DataSourceProperty] public string ApplyText { get; }
        [DataSourceProperty] public string EmptyText { get; }
        [DataSourceProperty] public string FiefEmptyText { get; }
        [DataSourceProperty] public string ProfessionalText { get; }
        [DataSourceProperty] public string FiefText { get; }
        [DataSourceProperty] public string DefaultText { get; }
        [DataSourceProperty] public string QualityText { get; }
        [DataSourceProperty] public string QuantityText { get; }
        [DataSourceProperty] public string CancelChangesText { get; }
        [DataSourceProperty] public string FiefHintText { get; }
        [DataSourceProperty] public string TroopTypeText { get; }
        [DataSourceProperty] public string SchemeText { get; }
        [DataSourceProperty] public string CustomText { get; }
        [DataSourceProperty] public SelectorVM<SelectorItemVM> TroopTypeSelector => _troopTypeSelector;
        [DataSourceProperty] public SelectorVM<SelectorItemVM> SchemeSelector => _schemeSelector;
        [DataSourceProperty] public bool HasProfessionalTab => _templateId != null;
        [DataSourceProperty] public bool HasFiefTab => _fiefTemplate != null;
        [DataSourceProperty] public bool IsProfessionalTab => !_isFiefTab;
        [DataSourceProperty] public bool IsFiefTab => _isFiefTab;
        [DataSourceProperty] public bool IsDefaultSelected => _selectedMode == FiefWeightMode.Default;
        [DataSourceProperty] public bool IsQualitySelected => _selectedMode == FiefWeightMode.Quality;
        [DataSourceProperty] public bool IsQuantitySelected => _selectedMode == FiefWeightMode.Quantity;
        [DataSourceProperty] public string SecondaryText => _isFiefTab ? CancelChangesText : ResetText;
        [DataSourceProperty] public string CurrentEmptyText => _isFiefTab ? FiefEmptyText : EmptyText;
        [DataSourceProperty] public MBBindingList<RecruitmentWeightTroopItemVM> Troops =>
            _isFiefTab ? _fiefTroops : _professionalTroops;
        [DataSourceProperty] public bool IsEmpty => Troops.Count == 0;
        [DataSourceProperty] public bool CanApply => Troops.Count > 0 &&
            (!_isFiefTab || _selectedMode.HasValue);

        private FiefWeightMode? MatchMode(IReadOnlyDictionary<string, int> weights)
        {
            foreach (FiefWeightMode mode in Enum.GetValues(typeof(FiefWeightMode)))
                if (_fiefTemplate.GetTroopWeights(mode).Count == weights.Count &&
                    _fiefTemplate.GetTroopWeights(mode).All(pair =>
                        weights.TryGetValue(pair.Key, out int weight) && weight == pair.Value))
                    return mode;
            return null;
        }

        private void RefreshView()
        {
            OnPropertyChangedWithValue(Troops, nameof(Troops));
            OnPropertyChangedWithValue(IsProfessionalTab, nameof(IsProfessionalTab));
            OnPropertyChangedWithValue(IsFiefTab, nameof(IsFiefTab));
            OnPropertyChangedWithValue(IsDefaultSelected, nameof(IsDefaultSelected));
            OnPropertyChangedWithValue(IsQualitySelected, nameof(IsQualitySelected));
            OnPropertyChangedWithValue(IsQuantitySelected, nameof(IsQuantitySelected));
            OnPropertyChangedWithValue(CanApply, nameof(CanApply));
            OnPropertyChangedWithValue(IsEmpty, nameof(IsEmpty));
            OnPropertyChangedWithValue(SecondaryText, nameof(SecondaryText));
            OnPropertyChangedWithValue(CurrentEmptyText, nameof(CurrentEmptyText));
        }

        private void BuildTroopTypeSelector()
        {
            _troopTypeSelector = new SelectorVM<SelectorItemVM>(0, OnTroopTypeSelected);
            if (HasProfessionalTab)
                _troopTypeSelector.AddItem(new SelectorItemVM(new TextObject(ProfessionalText)));
            if (HasFiefTab)
                _troopTypeSelector.AddItem(new SelectorItemVM(new TextObject(FiefText)));
            SynchronizeTypeSelector();
        }

        private void RebuildSchemeSelector()
        {
            _isSynchronizingSelectors = true;
            try
            {
                _schemeSelector = new SelectorVM<SelectorItemVM>(0, OnSchemeSelected);
                _schemeSelector.AddItem(new SelectorItemVM(new TextObject(DefaultText)));
                if (_isFiefTab)
                {
                    _schemeSelector.AddItem(new SelectorItemVM(new TextObject(QualityText)));
                    _schemeSelector.AddItem(new SelectorItemVM(new TextObject(QuantityText)));
                    _schemeSelector.SelectedIndex = _selectedMode.HasValue
                        ? SchemeIndexForMode(_selectedMode.Value) : -1;
                }
                else
                {
                    _schemeSelector.AddItem(new SelectorItemVM(new TextObject(CustomText)));
                    _schemeSelector.SelectedIndex = ProfessionalWeightsAreDefault() ? 0 : 1;
                }
                OnPropertyChangedWithValue(_schemeSelector, nameof(SchemeSelector));
            }
            finally { _isSynchronizingSelectors = false; }
        }

        private void OnTroopTypeSelected(SelectorVM<SelectorItemVM> selector)
        {
            if (_isSynchronizingSelectors) return;
            bool selectFief = HasProfessionalTab && HasFiefTab
                ? selector.SelectedIndex == 1 : !HasProfessionalTab;
            if (selectFief ? HasFiefTab : HasProfessionalTab)
            {
                _isFiefTab = selectFief;
                RebuildSchemeSelector();
                RefreshView();
            }
        }

        private void OnSchemeSelected(SelectorVM<SelectorItemVM> selector)
        {
            if (_isSynchronizingSelectors) return;
            if (_isFiefTab)
            {
                if (selector.SelectedIndex == 0)
                    SelectMode(FiefWeightMode.Default);
                else if (selector.SelectedIndex == 1)
                    SelectMode(FiefWeightMode.Quality);
                else if (selector.SelectedIndex == 2)
                    SelectMode(FiefWeightMode.Quantity);
            }
            else if (selector.SelectedIndex == 0)
            {
                foreach (var troop in _professionalTroops) troop.Weight = troop.DefaultWeight;
                SynchronizeSchemeSelector(0);
                RefreshView();
            }
        }

        private void OnProfessionalWeightChanged()
        {
            if (!_isFiefTab) SynchronizeSchemeSelector(1);
        }

        private bool ProfessionalWeightsAreDefault() =>
            _professionalTroops.All(troop => troop.Weight == troop.DefaultWeight);

        private static int SchemeIndexForMode(FiefWeightMode mode) =>
            mode == FiefWeightMode.Default ? 0 : (int)mode;

        private void RestoreEffectiveFiefDraft()
        {
            var effective = _behavior.GetFiefWeights(_settlement);
            foreach (var troop in _fiefTroops)
                if (effective.TryGetValue(troop.TroopId, out int weight))
                    troop.SetPreviewWeight(weight);
        }

        private void SynchronizeTypeSelector()
        {
            _isSynchronizingSelectors = true;
            _troopTypeSelector.SelectedIndex = HasProfessionalTab && HasFiefTab
                ? (_isFiefTab ? 1 : 0) : 0;
            _isSynchronizingSelectors = false;
        }

        private void SynchronizeSchemeSelector(int index)
        {
            if (_schemeSelector == null || _schemeSelector.SelectedIndex == index) return;
            _isSynchronizingSelectors = true;
            _schemeSelector.SelectedIndex = index;
            _isSynchronizingSelectors = false;
        }

        public void ExecuteSelectProfessionalTab() { if (HasProfessionalTab) { _isFiefTab = false; SynchronizeTypeSelector(); RebuildSchemeSelector(); RefreshView(); } }
        public void ExecuteSelectFiefTab() { if (HasFiefTab) { _isFiefTab = true; SynchronizeTypeSelector(); RebuildSchemeSelector(); RefreshView(); } }
        public void ExecuteSelectDefault() => SelectMode(FiefWeightMode.Default);
        public void ExecuteSelectQuality() => SelectMode(FiefWeightMode.Quality);
        public void ExecuteSelectQuantity() => SelectMode(FiefWeightMode.Quantity);

        private void SelectMode(FiefWeightMode mode)
        {
            if (!_isFiefTab || _fiefTemplate == null) return;
            var before = _fiefTroops.ToDictionary(x => x.TroopId, x => x.Weight,
                StringComparer.Ordinal);
            var preset = _fiefTemplate.GetTroopWeights(mode);
            foreach (var troop in _fiefTroops)
                troop.SetPreviewWeight(preset[troop.TroopId]);
            _selectedMode = mode;
            SynchronizeSchemeSelector(SchemeIndexForMode(mode));
            FiefPreferenceDiagnostics.Preview(_settlement, _fiefTemplate, mode,
                before, preset);
            RefreshView();
        }

        /// <summary>Restores XML template defaults in the draft only.</summary>
        public void ExecuteResetDefaults()
        {
            if (!_isFiefTab)
                foreach (var troop in _professionalTroops) troop.Weight = troop.DefaultWeight;
            else
            {
                var effective = _behavior.GetFiefWeights(_settlement);
                RestoreEffectiveFiefDraft();
                _selectedMode = MatchMode(effective);
            }
            RebuildSchemeSelector();
            RefreshView();
        }

        /// <summary>
        /// Revalidates the opening identity and submits the complete draft once.
        /// A stale owner/template/eligibility snapshot remains open for review.
        /// </summary>
        public void ExecuteApply()
        {
            bool success = CanApply && _settlement.OwnerClan?.StringId == _ownerClanId;
            bool fiefCommitCalled = false;
            if (success && _isFiefTab)
            {
                var data = Campaign.Current?.GetCampaignBehavior<FiefPartyManager>()?
                    .GetFiefData(_settlement);
                bool eligible = data?.IsRuntimeReady == true &&
                    data.GetFiefPartyTemplate() == _fiefTemplate &&
                    data.GetFiefPartyTemplate().TemplateId == _fiefTemplate.TemplateId &&
                    _fiefTemplate.GetTroopWeights(_selectedMode.Value).Count == _fiefTroops.Count;
                if (eligible)
                {
                    fiefCommitCalled = true;
                    success = _behavior.TrySetFiefWeights(_settlement,
                        _selectedMode.Value, Clan.PlayerClan);
                }
                else success = false;
                if (success)
                {
                    var effective = _behavior.GetFiefWeights(_settlement);
                    foreach (var troop in _fiefTroops)
                        troop.SetPreviewWeight(effective[troop.TroopId]);
                }
            }
            else if (success)
                success = OpeningIdentityStillValid() &&
                    _behavior.TrySetProfessionalWeights(_settlement,
                        _professionalTroops.ToDictionary(x => x.TroopId, x => x.Weight,
                            StringComparer.Ordinal), Clan.PlayerClan);
            if (!success)
            {
                if (_isFiefTab && !fiefCommitCalled)
                    FiefPreferenceDiagnostics.Rejected(_settlement, _fiefTemplate,
                        _selectedMode ?? FiefWeightMode.Default,
                        "PopupIdentityOrEligibilityChanged");
                InformationManager.DisplayMessage(new InformationMessage(
                    new TextObject("{=ModifiedArmy_RecruitmentWeightApplyFailed}Recruitment weights could not be applied because settlement ownership or troop eligibility changed.").ToString(),
                    Colors.Red));
                return;
            }
            RefreshView();
        }

        /// <summary>Closes the modal layer without writing the draft.</summary>
        public void ExecuteCancel() => _close();

        private bool OpeningIdentityStillValid()
        {
            var snapshot = ProfessionalRecruitmentEligibilityModel.Evaluate(_settlement);
            return snapshot?.Template?.TemplateId == _templateId &&
                _settlement.OwnerClan?.StringId == _ownerClanId;
        }

        /// <summary>
        /// Pushes the native encyclopedia page without closing this popup or its
        /// draft. The encyclopedia becomes the top screen; popping it exposes
        /// the unchanged recruitment-weight layer on its original host screen.
        /// </summary>
        private void OpenEncyclopedia(RecruitmentWeightTroopItemVM item)
        {
            if (item?.Troop == null || string.IsNullOrEmpty(item.Troop.EncyclopediaLink))
                return;

            Campaign.Current?.EncyclopediaManager.GoToLink(item.Troop.EncyclopediaLink);
        }
    }
}
