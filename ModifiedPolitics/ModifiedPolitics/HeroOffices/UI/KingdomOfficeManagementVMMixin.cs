// Kingdom screen navigation is shared by Offices and Blocs. Campaign behaviors own all domain state.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using HarmonyLib;
using ModifiedPolitics.HeroOffices.Behaviors;
using ModifiedPolitics.HeroOffices.Config;
using ModifiedPolitics.HeroOffices.Domain;
using ModifiedPolitics.HeroOffices.Decisions;
using ModifiedPolitics.HeroOffices.Models;
using ModifiedPolitics.HeroOffices.Services;
using ModifiedPolitics.PoliticalBloc.UI;
using ModifiedPolitics.SettlementAllocation.Coordinators;
using ModifiedPolitics.SettlementAllocation.Presentation;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ModifiedPolitics.HeroOffices.UI
{
    /// <summary>
    /// Provides navigation, presentation and ruler actions for the offices page.
    /// </summary>
    [ViewModelMixin("RefreshValues", true)]
    public sealed class KingdomOfficeManagementVMMixin
        : BaseViewModelMixin<KingdomManagementVM>
    {
        private static readonly ConditionalWeakTable<KingdomManagementVM, KingdomOfficeManagementVMMixin>
            Instances = new ConditionalWeakTable<KingdomManagementVM, KingdomOfficeManagementVMMixin>();

        private readonly KingdomManagementVM _vm;
        private HeroOfficeBehavior _officeBehavior;
        private string _officesText;
        private string _officePageTitle;
        private bool _officePageVisible;
        private MBBindingList<KingdomOfficeItemVM> _offices;
        private KingdomOfficeItemVM _currentOffice;
        private bool _hasOfficeSelection;

        public KingdomOfficeManagementVMMixin(KingdomManagementVM vm)
            : base(vm)
        {
            _vm = vm;
            Instances.Remove(vm);
            Instances.Add(vm, this);
            _offices = new MBBindingList<KingdomOfficeItemVM>();
            AttachOfficeBehavior();
            RefreshText();
        }

        [DataSourceProperty]
        public string OfficesText
        {
            get => _officesText;
            private set
            {
                if (value == _officesText)
                    return;
                _officesText = value;
                _vm.OnPropertyChangedWithValue(value, nameof(OfficesText));
            }
        }

        [DataSourceProperty]
        public string OfficePageTitle
        {
            get => _officePageTitle;
            private set
            {
                if (value == _officePageTitle)
                    return;
                _officePageTitle = value;
                _vm.OnPropertyChangedWithValue(value, nameof(OfficePageTitle));
            }
        }

        [DataSourceProperty]
        public bool OfficePageVisible
        {
            get => _officePageVisible;
            private set
            {
                if (value == _officePageVisible)
                    return;
                _officePageVisible = value;
                _vm.OnPropertyChangedWithValue(value, nameof(OfficePageVisible));
            }
        }

        [DataSourceProperty]
        public MBBindingList<KingdomOfficeItemVM> Offices
        {
            get => _offices;
            private set
            {
                if (value == _offices)
                    return;

                _offices = value;
                _vm.OnPropertyChangedWithValue(value, nameof(Offices));
            }
        }

        [DataSourceProperty]
        public KingdomOfficeItemVM CurrentOffice
        {
            get => _currentOffice;
            private set
            {
                if (value == _currentOffice)
                    return;

                _currentOffice = value;
                _vm.OnPropertyChangedWithValue(value, nameof(CurrentOffice));
            }
        }

        [DataSourceProperty]
        public bool HasOfficeSelection
        {
            get => _hasOfficeSelection;
            private set
            {
                if (value == _hasOfficeSelection)
                    return;

                _hasOfficeSelection = value;
                _vm.OnPropertyChangedWithValue(value, nameof(HasOfficeSelection));
            }
        }

        public override void OnRefresh()
        {
            _vm.OnPropertyChangedWithValue(BlocsText, nameof(BlocsText));
            if (BlocPageVisible)
                RefreshBlocs();
            AttachOfficeBehavior();
            RefreshText();
            RefreshOfficeList();
        }

        // The barter prefab uses a lazy sprite atlas. Keep it alive across tab refreshes.
        private TaleWorlds.TwoDimension.SpriteCategory _blocBarter;

        public override void OnFinalize()
        {
            if (_officeBehavior != null)
                _officeBehavior.AssignmentsChanged -= OnAssignmentsChanged;

            if (_blocElection != null) _blocElection.Closed -= RefreshAgenda;
            if (_blocMeetings != null) _blocMeetings.Changed -= RefreshAgenda;
            _blocBarter?.Unload();
            _blocBarter = null;
            Instances.Remove(_vm);
            base.OnFinalize();
        }

        [DataSourceProperty] public string BlocsText => new TextObject("{=MP_BlocTab}Factions").ToString();
        [DataSourceProperty] public BlocPageVM BlocPage { get; private set; }
        [DataSourceProperty] public bool BlocPageVisible => BlocPage != null;

        private SettlementElectionVM _blocElection;
        private FiefMeetingCoordinator _blocMeetings;

        /// <summary>Drop stale agenda rows when the election overlay releases this screen.</summary>
        private void RefreshAgenda()
        {
            BlocPage?.RefreshAgenda();
        }

        /// <summary>Replace the read-only snapshot on entry and release it when leaving the tab.</summary>
        private void RefreshBlocs(bool hide = false)
        {
            if (hide && !BlocPageVisible) return;
            if (!hide && _vm.PlayerHasKingdom && _blocBarter == null)
            {
                _blocBarter = UIResourceManager.GetSpriteCategory("ui_barter");
                _blocBarter?.Load();
            }
            if (_blocElection != null) _blocElection.Closed -= RefreshAgenda;
            _blocElection = hide || _vm.Decision == null ? null : SettlementElectionVMMixin.Find(_vm.Decision);
            if (_blocElection != null) _blocElection.Closed += RefreshAgenda;
            if (_blocMeetings != null) _blocMeetings.Changed -= RefreshAgenda;
            _blocMeetings = hide ? null : SettlementAllocationCoordinator.Current?.Meetings;
            if (_blocMeetings != null) _blocMeetings.Changed += RefreshAgenda;
            BlocPage = hide || !_vm.PlayerHasKingdom ? null : new BlocPageVM(BlocPage?.Selected?.Key, _vm.Decision, BlocPage?.ShowingDecisions == true);
            _vm.OnPropertyChangedWithValue(BlocPage, nameof(BlocPage));
            _vm.OnPropertyChangedWithValue(BlocPageVisible, nameof(BlocPageVisible));
        }

        /// <summary>Open the kingdom roster without invoking any political decisions.</summary>
        [DataSourceMethod]
        public void ExecuteShowBlocs()
        {
            if (!_vm.PlayerHasKingdom || BlocPageVisible) return;
            RefreshBlocs();
            OfficePageVisible = false;
            HideNativePages();
        }

        /// <summary>Switch from native or faction content to the office list.</summary>
        [DataSourceMethod]
        public void ExecuteShowOffices()
        {
            if (!_vm.PlayerHasKingdom)
                return;

            RefreshBlocs(hide: true);
            HideNativePages();
            RefreshOfficeList();
            OfficePageVisible = true;
        }

        private void HideNativePages()
        {
            // Match native category switching without changing its private category fields.
            _vm.Clan.Show = false;
            _vm.Settlement.Show = false;
            _vm.Policy.Show = false;
            _vm.Army.Show = false;
            _vm.Diplomacy.Show = false;
        }

        private void RefreshText()
        {
            OfficesText = new TextObject("{=MP_KingdomOfficesTab}Offices").ToString();
            OfficePageTitle = new TextObject("{=MP_KingdomOfficesTitle}Kingdom Offices").ToString();
        }

        private void AttachOfficeBehavior()
        {
            HeroOfficeBehavior current = HeroOfficeBehavior.Current;
            if (_officeBehavior == current)
                return;

            if (_officeBehavior != null)
                _officeBehavior.AssignmentsChanged -= OnAssignmentsChanged;

            _officeBehavior = current;
            if (_officeBehavior != null)
                _officeBehavior.AssignmentsChanged += OnAssignmentsChanged;
        }

        private void OnAssignmentsChanged()
        {
            if (OfficePageVisible)
                RefreshOfficeList();
        }

        private void RefreshOfficeList()
        {
            OfficeType? selectedType = CurrentOffice?.OfficeType;
            var items = new MBBindingList<KingdomOfficeItemVM>();
            Kingdom kingdom = Clan.PlayerClan?.Kingdom;
            if (kingdom == null || kingdom.IsEliminated
                || !OfficeConfigManager.Instance.TryGet(kingdom, out OfficeCultureConfig config))
            {
                Offices = items;
                SelectOffice(null);
                return;
            }

            foreach (OfficeType officeType in Enum.GetValues(typeof(OfficeType)))
            {
                if (!config.IsEnabled(officeType))
                    continue;

                IEnumerable<OfficeAssignment> officeAssignments =
                    HeroOfficeBehavior.Current?.GetAssignments(kingdom, officeType)
                    ?? Enumerable.Empty<OfficeAssignment>();
                List<OfficeAssignment> assignments = officeAssignments
                    .Where(assignment => assignment?.Hero != null)
                    .ToList();
                int limit = OfficeRules.GetOfficeLimit(kingdom, officeType);
                items.Add(CreateOfficeItem(officeType, assignments, limit));
            }

            Offices = items;
            KingdomOfficeItemVM selected = selectedType.HasValue
                ? items.FirstOrDefault(item => item.OfficeType == selectedType.Value)
                : null;
            SelectOffice(selected ?? items.FirstOrDefault());
        }

        private KingdomOfficeItemVM CreateOfficeItem(
            OfficeType officeType,
            IReadOnlyCollection<OfficeAssignment> assignments,
            int limit)
        {
            TextObject seatText = new TextObject("{=MP_OfficeSeatCount}{USED}/{TOTAL}");
            seatText.SetTextVariable("USED", assignments.Count);
            seatText.SetTextVariable("TOTAL", limit);
            bool canManageOffices = CanManageOffices();
            bool canAppoint = CanAppoint(officeType, assignments.Count, limit);
            bool canApply = CanApply(officeType, out string applicationUnavailableText);

            return new KingdomOfficeItemVM(
                officeType,
                GetOfficeIconSprite(officeType),
                OfficeText.GetName(officeType).ToString(),
                seatText.ToString(),
                GetOfficeDescription(officeType).ToString(),
                GetOfficeEffects(officeType).ToString(),
                CreateHolderItems(assignments, officeType, limit, canAppoint),
                Math.Max(0, limit - assignments.Count),
                canManageOffices,
                canAppoint,
                GetAppointmentUnavailableText(officeType, canAppoint),
                canApply,
                applicationUnavailableText,
                SelectOffice,
                BeginAppointment,
                BeginApplication);
        }

        // Use stable game sprites here so the office list does not depend on a custom TPAC package.
        private static string GetOfficeIconSprite(OfficeType officeType)
        {
            switch (officeType)
            {
                case OfficeType.Marshal:
                    return "SPPerks\\StewardMasterOfWarcraft";
                case OfficeType.ChiefMinister:
                    return "SPPerks\\StewardSupremeAuthority";
                case OfficeType.CourtSteward:
                    return "SPPerks\\StewardRuler";
                case OfficeType.TaxOfficer:
                    return "SPPerks\\StewardTaxCollector";
                case OfficeType.AgricultureOfficer:
                    return "SPPerks\\StewardAgriculture";
                case OfficeType.MilitaryOfficer:
                    return "SPPerks\\EngineeringMilitaryPlanner";
                case OfficeType.SecurityOfficer:
                    return "SPPerks\\OneHandedShieldWall";
                default:
                    return "SPPerks\\StewardRuler";
            }
        }

        private void SelectOffice(KingdomOfficeItemVM office)
        {
            foreach (KingdomOfficeItemVM item in Offices)
                item.IsSelected = item == office;

            CurrentOffice = office;
            HasOfficeSelection = office != null;
        }

        private MBBindingList<KingdomOfficeHolderVM> CreateHolderItems(
            IEnumerable<OfficeAssignment> assignments,
            OfficeType officeType,
            int limit,
            bool canAppoint)
        {
            var holders = new MBBindingList<KingdomOfficeHolderVM>();
            bool canDismiss = Clan.PlayerClan?.Kingdom?.Leader == Hero.MainHero;
            foreach (OfficeAssignment assignment in assignments)
            {
                string settlementName = assignment.Hero.GovernorOf?.Settlement?.Name?.ToString()
                                        ?? string.Empty;
                holders.Add(new KingdomOfficeHolderVM(
                    assignment.Hero,
                    OfficeRules.IsLocal(assignment.OfficeType) ? settlementName : string.Empty,
                    canDismiss,
                    BeginDismissal));
            }

            // Render every configured seat so vacancies are visible as empty portrait cards.
            while (holders.Count < limit)
            {
                holders.Add(new KingdomOfficeHolderVM(
                    null,
                    string.Empty,
                    false,
                    null,
                    canAppoint,
                    () => BeginAppointment(officeType)));
            }

            return holders;
        }

        private static bool CanAppoint(OfficeType officeType, int occupied, int limit)
        {
            Kingdom kingdom = Clan.PlayerClan?.Kingdom;
            return kingdom != null
                   && !kingdom.IsEliminated
                   && kingdom.Leader == Hero.MainHero
                   && occupied < limit
                   && HeroOfficeBehavior.Current != null
                   && (officeType != OfficeType.Marshal
                       || !kingdom.UnresolvedDecisions.Any(
                           decision => decision is MarshalOfficeDecision))
                   && GetEligibleCandidates(kingdom, officeType).Any();
        }

        private static bool CanManageOffices()
        {
            Kingdom kingdom = Clan.PlayerClan?.Kingdom;
            return kingdom != null
                   && !kingdom.IsEliminated
                   && kingdom.Leader == Hero.MainHero;
        }

        private static bool CanApply(OfficeType officeType, out string failureReason)
        {
            Kingdom kingdom = Clan.PlayerClan?.Kingdom;
            if (kingdom?.Leader == Hero.MainHero)
            {
                failureReason = string.Empty;
                return false;
            }

            return OfficeApplicationService.CanApply(
                kingdom,
                Hero.MainHero,
                officeType,
                out failureReason);
        }

        private static string GetAppointmentUnavailableText(
            OfficeType officeType,
            bool canAppoint)
        {
            if (canAppoint)
                return string.Empty;

            Kingdom kingdom = Clan.PlayerClan?.Kingdom;
            if (officeType == OfficeType.Marshal
                && kingdom.UnresolvedDecisions.Any(decision => decision is MarshalOfficeDecision))
            {
                return new TextObject(
                    "{=MP_OfficeDecisionPending}An office decision is already in progress.").ToString();
            }

            return new TextObject(
                "{=MP_OfficeNoEligibleCandidates}There are currently no eligible candidates.").ToString();
        }

        private void BeginAppointment(KingdomOfficeItemVM office)
        {
            if (office != null)
                BeginAppointment(office.OfficeType);
        }

        private void BeginApplication(KingdomOfficeItemVM office)
        {
            if (office == null)
                return;

            try
            {
                Kingdom kingdom = Clan.PlayerClan?.Kingdom;
                if (!OfficeApplicationService.CanApply(
                        kingdom,
                        Hero.MainHero,
                        office.OfficeType,
                        out string failureReason))
                {
                    ShowActionFailed(failureReason);
                    RefreshOfficeList();
                    return;
                }

                bool rulerWillAccept = OfficeApplicationService.WillRulerAccept(
                    kingdom,
                    Hero.MainHero,
                    office.OfficeType);
                TextObject description = new TextObject(rulerWillAccept
                    ? "{=MP_OfficeApplicationRulerAgrees}{RULER} agrees to appoint {HERO} as {OFFICE}."
                    : "{=MP_OfficeApplicationRulerDisagrees}{RULER} does not agree to appoint {HERO} as {OFFICE}.");

                description.SetTextVariable("RULER", kingdom.Leader.Name);
                description.SetTextVariable("HERO", Hero.MainHero.Name);
                description.SetTextVariable("OFFICE", OfficeText.GetName(office.OfficeType));
                InformationManager.ShowInquiry(
                    new InquiryData(
                        new TextObject("{=MP_OfficeApplyTitle}Apply for Office").ToString(),
                        description.ToString(),
                        true,
                        true,
                        new TextObject("{=MP_OfficeConfirm}Confirm").ToString(),
                        new TextObject("{=MP_OfficeCancel}Cancel").ToString(),
                        () => CompleteApplication(office.OfficeType),
                        null,
                        string.Empty,
                        0f,
                        null,
                        null,
                        null),
                    false,
                    false);
            }
            catch (System.Exception exception)
            {
                ModLogger.Error(
                    $"[Hero Offices] Failed to open office application UI: {exception}");
                ShowActionFailed(new TextObject(
                    "{=MP_OfficeApplicationUiFailure}The application window could not be opened; see the mod log for details.").ToString());
            }
        }

        private void CompleteApplication(OfficeType officeType)
        {
            Kingdom kingdom = Clan.PlayerClan?.Kingdom;
            OfficeApplicationService.TrySubmit(
                kingdom,
                Hero.MainHero,
                officeType,
                out _,
                out string message);

            InformationManager.DisplayMessage(new InformationMessage(
                string.IsNullOrWhiteSpace(message)
                    ? new TextObject("{=MP_OfficeActionFailed}The office action could not be completed because its conditions changed.").ToString()
                    : message));
            RefreshOfficeList();
        }

        private void BeginAppointment(OfficeType officeType)
        {
            Kingdom kingdom = Clan.PlayerClan?.Kingdom;
            if (kingdom == null || kingdom.Leader != Hero.MainHero)
                return;

            // Vlandian marshal elections generate their candidates inside the decision.
            if (officeType == OfficeType.Marshal
                && string.Equals(kingdom.Culture?.StringId, "vlandia", StringComparison.OrdinalIgnoreCase))
            {
                MarshalDecisionService.TryProposeAppointment(kingdom);
                RefreshOfficeList();
                return;
            }

            List<InquiryElement> candidates = GetEligibleCandidates(kingdom, officeType)
                .Select(hero => new InquiryElement(
                    hero,
                    hero.Name.ToString(),
                    new CharacterImageIdentifier(CharacterCode.CreateFrom(hero.CharacterObject)),
                    true,
                    GetCandidateDescription(hero, officeType)))
                .ToList();
            if (candidates.Count == 0)
                return;

            MBInformationManager.ShowMultiSelectionInquiry(
                new MultiSelectionInquiryData(
                    new TextObject("{=MP_OfficeAppointTitle}Appoint Officer").ToString(),
                    new TextObject("{=MP_OfficeAppointDescription}Select a hero to fill this office.").ToString(),
                    candidates,
                    true,
                    1,
                    1,
                    new TextObject("{=MP_OfficeConfirm}Confirm").ToString(),
                    new TextObject("{=MP_OfficeCancel}Cancel").ToString(),
                    selected => CompleteAppointment(officeType, selected),
                    null,
                    string.Empty,
                    false),
                false,
                false);
        }

        private void CompleteAppointment(OfficeType officeType, List<InquiryElement> selected)
        {
            Hero candidate = selected?.FirstOrDefault()?.Identifier as Hero;
            Kingdom kingdom = Clan.PlayerClan?.Kingdom;
            if (candidate == null || kingdom == null)
                return;

            string failureReason = null;
            bool succeeded;
            if (officeType == OfficeType.Marshal)
            {
                succeeded = MarshalDecisionService.TryProposeAppointment(kingdom, candidate);
                if (!succeeded)
                {
                    failureReason = new TextObject(
                        "{=MP_OfficeFailureDecisionUnavailable}The kingdom decision cannot be started right now.").ToString();
                }
            }
            else
            {
                succeeded = OfficeAppointmentService.TryAppoint(
                    kingdom,
                    Hero.MainHero,
                    candidate,
                    officeType,
                    out failureReason);
            }

            if (!succeeded)
                ShowActionFailed(failureReason);

            RefreshOfficeList();
        }

        private void BeginDismissal(Hero officer)
        {
            Kingdom kingdom = Clan.PlayerClan?.Kingdom;
            OfficeAssignment assignment = HeroOfficeBehavior.Current?.GetAssignment(officer);
            if (kingdom == null || kingdom.Leader != Hero.MainHero
                || assignment == null || assignment.Kingdom != kingdom)
                return;

            if (assignment.OfficeType == OfficeType.Marshal)
            {
                if (!MarshalDecisionService.TryProposeDismissal(kingdom, officer))
                {
                    ShowActionFailed(new TextObject(
                        "{=MP_OfficeFailureDecisionUnavailable}The kingdom decision cannot be started right now.").ToString());
                }
                RefreshOfficeList();
                return;
            }

            List<InquiryElement> compensationOptions = Enum.GetValues(typeof(OfficeCompensation))
                .Cast<OfficeCompensation>()
                .Select(compensation => new InquiryElement(
                    compensation,
                    GetCompensationText(
                        assignment.OfficeType,
                        compensation,
                        officer.Clan == Hero.MainHero.Clan).ToString(),
                    null,
                    compensation == OfficeCompensation.None
                    || Hero.MainHero.Gold >= OfficeAppointmentService.GetCompensationAmount(compensation),
                    string.Empty))
                .ToList();
            MBInformationManager.ShowMultiSelectionInquiry(
                new MultiSelectionInquiryData(
                    new TextObject("{=MP_OfficeDismissTitle}Dismiss Officer").ToString(),
                    new TextObject("{=MP_OfficeDismissDescription}Choose the compensation paid directly to the dismissed hero.").ToString(),
                    compensationOptions,
                    true,
                    1,
                    1,
                    new TextObject("{=MP_OfficeConfirm}Confirm").ToString(),
                    new TextObject("{=MP_OfficeCancel}Cancel").ToString(),
                    selected => CompleteDismissal(officer, selected),
                    null,
                    string.Empty,
                    false),
                false,
                false);
        }

        private void CompleteDismissal(Hero officer, List<InquiryElement> selected)
        {
            if (!(selected?.FirstOrDefault()?.Identifier is OfficeCompensation compensation))
                return;

            Kingdom kingdom = Clan.PlayerClan?.Kingdom;
            if (!OfficeAppointmentService.TryDismiss(
                    kingdom,
                    Hero.MainHero,
                    officer,
                    compensation,
                    out string failureReason))
                ShowActionFailed(failureReason);

            RefreshOfficeList();
        }

        private static IEnumerable<Hero> GetEligibleCandidates(Kingdom kingdom, OfficeType officeType)
        {
            if (kingdom == null || HeroOfficeBehavior.Current == null)
                return Enumerable.Empty<Hero>();

            return kingdom.Clans
                .Where(clan => clan != null && !clan.IsEliminated && !clan.IsClanTypeMercenary)
                .SelectMany(clan => clan.Heroes)
                .Where(hero => HeroOfficeBehavior.Current.GetAssignment(hero) == null
                               && OfficeRules.IsEligible(hero, kingdom, officeType))
                .Where(hero => officeType != OfficeType.Marshal
                               || OfficeRules.IsMarshalClanAvailable(hero, kingdom))
                .OrderBy(hero => hero.Name.ToString());
        }

        private static string GetCandidateDescription(Hero hero, OfficeType officeType)
        {
            if (hero == null)
                return string.Empty;

            TextObject description;
            if (OfficeRules.IsLocal(officeType))
            {
                description = new TextObject(
                    "{=MP_OfficeLocalCandidateDescription}{CLAN}\nGoverns: {SETTLEMENT}\nCandidate score: {SCORE}");
                description.SetTextVariable(
                    "SETTLEMENT",
                    hero.GovernorOf?.Settlement?.Name ?? TextObject.GetEmpty());
                description.SetTextVariable(
                    "SCORE",
                    (int)OfficeRules.GetCandidateScore(hero, officeType));
            }
            else if (officeType == OfficeType.Marshal)
            {
                description = new TextObject(
                    "{=MP_OfficeMarshalCandidateDescription}{CLAN}\nPolitical priority: {PRIORITY}\nRuler relation: {MARSHAL_RELATION}\nInfluence: {INFLUENCE}/{REQUIRED_INFLUENCE}\nAbility: {ABILITY}\nTraits: {TRAITS}\nTotal score: {SCORE}");
                SetMarshalScoreVariables(
                    description,
                    hero,
                    hero.Clan?.Kingdom);
            }
            else
            {
                description = new TextObject("{=MP_OfficeCentralCandidateDescription}{CLAN}");
            }

            description.SetTextVariable("CLAN", hero.Clan?.Name ?? TextObject.GetEmpty());
            return description.ToString();
        }

        private static void SetMarshalScoreVariables(
            TextObject text,
            Hero hero,
            Kingdom kingdom)
        {
            MarshalAppointmentScore score = MarshalAppointmentScoreModel
                .Evaluate(hero, kingdom);
            text.SetTextVariable("PRIORITY", score.PoliticalPriority);
            text.SetTextVariable("MARSHAL_RELATION", score.RulerRelation);
            text.SetTextVariable("INFLUENCE", (int)score.ClanInfluence);
            text.SetTextVariable(
                "REQUIRED_INFLUENCE",
                (int)score.RequiredInfluence);
            text.SetTextVariable("ABILITY", (int)score.AbilityScore);
            text.SetTextVariable("TRAITS", (int)score.TraitScore);
            text.SetTextVariable("SCORE", (int)score.FinalScore);
        }

        private static TextObject GetCompensationText(
            OfficeType officeType,
            OfficeCompensation compensation,
            bool sameClan)
        {
            TextObject text = new TextObject(
                "{=MP_OfficeCompensationOption}{LEVEL}: {AMOUNT}{GOLD_ICON}, relation {RELATION}");
            text.SetTextVariable("LEVEL", GetCompensationLevelText(compensation));
            text.SetTextVariable("AMOUNT", OfficeAppointmentService.GetCompensationAmount(compensation));
            text.SetTextVariable(
                "RELATION",
                sameClan
                    ? 0
                    : OfficeAppointmentService.GetDismissalRelationLoss(officeType, compensation));
            return text;
        }

        private static TextObject GetCompensationLevelText(OfficeCompensation compensation)
        {
            switch (compensation)
            {
                case OfficeCompensation.Low:
                    return new TextObject("{=MP_OfficeCompensationLow}Low compensation");
                case OfficeCompensation.Medium:
                    return new TextObject("{=MP_OfficeCompensationMedium}Medium compensation");
                case OfficeCompensation.High:
                    return new TextObject("{=MP_OfficeCompensationHigh}High compensation");
                default:
                    return new TextObject("{=MP_OfficeCompensationNone}No compensation");
            }
        }

        private static void ShowActionFailed(string failureReason)
        {
            InformationManager.DisplayMessage(new InformationMessage(
                string.IsNullOrWhiteSpace(failureReason)
                    ? new TextObject("{=MP_OfficeActionFailed}The office action could not be completed because its conditions changed.").ToString()
                    : failureReason));
        }

        private static TextObject GetOfficeDescription(OfficeType officeType)
        {
            switch (officeType)
            {
                case OfficeType.Marshal:
                    return new TextObject("{=MP_OfficeMarshalDescription}The kingdom's supreme military office, responsible for leading and assembling armies.");
                case OfficeType.ChiefMinister:
                    return new TextObject("{=MP_OfficeChiefMinisterDescription}The senior civil office coordinating the kingdom's local administration.");
                case OfficeType.CourtSteward:
                    return new TextObject("{=MP_OfficeCourtStewardDescription}The court office responsible for easing political disputes within the kingdom.");
                case OfficeType.TaxOfficer:
                    return new TextObject("{=MP_OfficeTaxOfficerDescription}A local office assigned to a town governor to oversee taxation.");
                case OfficeType.AgricultureOfficer:
                    return new TextObject("{=MP_OfficeAgricultureOfficerDescription}A local office assigned to a town governor to oversee food production.");
                case OfficeType.MilitaryOfficer:
                    return new TextObject("{=MP_OfficeMilitaryOfficerDescription}A local office assigned to a castle governor to organize regular troops and garrison recruitment.");
                case OfficeType.SecurityOfficer:
                    return new TextObject("{=MP_OfficeSecurityOfficerDescription}A local office assigned to a town governor to maintain loyalty and public order.");
                default:
                    return TextObject.GetEmpty();
            }
        }

        private static TextObject GetOfficeEffects(OfficeType officeType)
        {
            switch (officeType)
            {
                case OfficeType.Marshal:
                    return new TextObject("{=MP_OfficeMarshalEffects}• Army call influence cost -25%\n• Army influence maintenance cost -20%");
                case OfficeType.ChiefMinister:
                    return new TextObject("{=MP_OfficeChiefMinisterEffects}• All local office effects +10%");
                case OfficeType.CourtSteward:
                    return new TextObject("{=MP_OfficeCourtStewardEffects}• Negative clan relation changes from kingdom votes -25%");
                case OfficeType.TaxOfficer:
                    return new TextObject("{=MP_OfficeTaxOfficerEffects}• Governed settlement tax income +20%");
                case OfficeType.AgricultureOfficer:
                    return new TextObject("{=MP_OfficeAgricultureOfficerEffects}• Governed settlement food production +20%");
                case OfficeType.MilitaryOfficer:
                    return new TextObject("{=MP_OfficeMilitaryOfficerEffects}• Regular troop generation speed +25%\n• Garrison recruitment speed +50%");
                case OfficeType.SecurityOfficer:
                    return new TextObject("{=MP_OfficeSecurityOfficerEffects}• Governed settlement loyalty +2 per day");
                default:
                    return TextObject.GetEmpty();
            }
        }

        /// <summary>Native categories have priority over both inserted pages.</summary>
        internal static void HideCustomPages(KingdomManagementVM vm)
        {
            if (vm != null && Instances.TryGetValue(vm, out KingdomOfficeManagementVMMixin mixin))
            {
                mixin.OfficePageVisible = false;
                mixin.RefreshBlocs(hide: true);
            }
        }

        /// <summary>Return false to preserve native navigation when the extension is unavailable.</summary>
        internal static bool TryShowBlocs(KingdomManagementVM vm)
        {
            if (!Instances.TryGetValue(vm, out var mixin)) return false;
            mixin.ExecuteShowBlocs();
            return mixin.BlocPageVisible;
        }

        internal static bool IsBlocPageVisible(KingdomManagementVM vm) =>
            Instances.TryGetValue(vm, out var mixin) && mixin.BlocPageVisible;

        internal static bool TryShowOfficePage(KingdomManagementVM vm)
        {
            if (vm == null || !Instances.TryGetValue(vm, out KingdomOfficeManagementVMMixin mixin))
                return false;

            mixin.ExecuteShowOffices();
            return mixin.OfficePageVisible;
        }

        internal static bool IsOfficePageVisible(KingdomManagementVM vm)
        {
            return vm != null
                   && Instances.TryGetValue(vm, out KingdomOfficeManagementVMMixin mixin)
                   && mixin.OfficePageVisible;
        }
    }

    /// <summary>
    /// Hides the custom page whenever one of the five native categories is selected.
    /// </summary>
    [HarmonyPatch(typeof(KingdomManagementVM), "SetSelectedCategory")]
    internal static class KingdomOfficeNativeCategoryPatch
    {
        [HarmonyPostfix]
        private static void HideOfficePage(KingdomManagementVM __instance)
        {
            KingdomOfficeManagementVMMixin.HideCustomPages(__instance);
        }
    }

    /// <summary>
    /// Navigate Army → Offices → Factions → Diplomacy, leaving native indices unchanged.
    /// </summary>
    [HarmonyPatch]
    internal static class KingdomOfficeCategoryNavigationPatch
    {
        private static readonly MethodInfo SetSelectedCategoryMethod =
            AccessTools.Method(typeof(KingdomManagementVM), "SetSelectedCategory");

        [HarmonyPrefix]
        [HarmonyPatch(typeof(KingdomManagementVM), nameof(KingdomManagementVM.SelectNextCategory))]
        private static bool SelectNextCategory(KingdomManagementVM __instance)
        {
            if (__instance.Army.Show)
                return !KingdomOfficeManagementVMMixin.TryShowOfficePage(__instance);

            if (KingdomOfficeManagementVMMixin.IsOfficePageVisible(__instance))
                return !KingdomOfficeManagementVMMixin.TryShowBlocs(__instance);

            if (!KingdomOfficeManagementVMMixin.IsBlocPageVisible(__instance))
                return true;

            return !TrySelectNativeCategory(__instance, 4);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(KingdomManagementVM), nameof(KingdomManagementVM.SelectPreviousCategory))]
        private static bool SelectPreviousCategory(KingdomManagementVM __instance)
        {
            if (__instance.Diplomacy.Show)
                return !KingdomOfficeManagementVMMixin.TryShowBlocs(__instance);

            if (KingdomOfficeManagementVMMixin.IsBlocPageVisible(__instance))
                return !KingdomOfficeManagementVMMixin.TryShowOfficePage(__instance);

            if (!KingdomOfficeManagementVMMixin.IsOfficePageVisible(__instance))
                return true;

            return !TrySelectNativeCategory(__instance, 3);
        }

        private static bool TrySelectNativeCategory(KingdomManagementVM vm, int index)
        {
            if (vm == null || SetSelectedCategoryMethod == null)
                return false;

            SetSelectedCategoryMethod.Invoke(vm, new object[] { index });
            return true;
        }
    }
}
