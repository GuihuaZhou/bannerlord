// Clan negotiations. The roster and payments remain owned by the campaign. Local preview changes no balances; only Submit reaches the campaign service.
using System;
using System.Linq;


using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Core.ViewModelCollection.Information;
using ModifiedPolitics.PoliticalBloc.Behaviors;
using ModifiedPolitics.PoliticalBloc.Config;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Models;
using ModifiedPolitics.PoliticalBloc.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ModifiedPolitics.PoliticalBloc.UI
{
    /// <summary>One transient proposal. Its owner controls both selection and removal.</summary>
    public sealed class BlocProposalVM : ViewModel
    {
        private readonly Action<BlocProposalVM> _move;
        internal bool Departure { get; }
        [DataSourceProperty] public string Label { get; }
        internal BlocProposalVM(string label, bool departure, Action<BlocProposalVM> move)
        {
            Label = label;
            Departure = departure;
            _move = move;
        }
        /// <summary>Add or remove this proposal from the open draft.</summary>
        public void ExecuteMove() => _move(this);
    }

    /// <summary>Display-only grid cell. The add action never enters the invitation draft.</summary>
    public sealed class BlocTileVM : ViewModel
    {
        private readonly Action _activate;
        private readonly Action _remove;
        [DataSourceProperty] public string Title { get; }
        [DataSourceProperty] public string Summary { get; }
        [DataSourceProperty] public bool IsAdd => _remove == null;
        [DataSourceProperty] public bool IsItem => !IsAdd;
        [DataSourceProperty] public bool IsGold => IsItem && _activate != null;
        [DataSourceProperty] public string RemoveText => new TextObject("{=MP_BlocRemove}×").ToString();

        internal BlocTileVM(string title, string summary, Action activate, Action remove)
        {
            Title = title;
            Summary = summary;
            _activate = activate;
            _remove = remove;
        }

        /// <summary>Open the chooser or edit the displayed amount.</summary>
        public void ExecuteActivate() => _activate?.Invoke();
        /// <summary>Remove only this draft item.</summary>
        public void ExecuteRemove() => _remove?.Invoke();
    }

    public sealed class BlocInvitationVM : ViewModel
    {
        private readonly Clan _target;
        private readonly Hero _recipient;
        private readonly PoliticalBlocBehavior _behavior;
        private readonly Action<bool> _close;
        private readonly PlayerInvitation _offer;
        private int _gift;
        private bool _submitting;
        private InviteResult? _result;
        private static string T(string source) => new TextObject(source).ToString();

        internal BlocInvitationVM(PoliticalBlocBehavior behavior, Clan target, BlocRowVM roster, double relativePower, Action<bool> close)
        {
            _affiliated = roster.HasChair;
            _sameFaction = roster.IncludesPlayer;

            Affiliation = roster.HasChair ? roster.Name : T("{=MP_BlocIndependentLabel}Independent");
            Power = relativePower.ToString("0");
            Relation = FactionManager.GetRelationBetweenClans(Clan.PlayerClan, target).ToString();
            Banner = new BannerImageIdentifierVM(target.Banner, true);

            _target = target;
            _recipient = target.Leader;
            if (_recipient?.CharacterObject != null) LeaderVisual = new HeroVM(_recipient, true);
            _behavior = behavior;
            _close = close;
            _offer = behavior.Preview(target);
            Balance = Math.Max(0, Hero.MainHero.Gold);
            PopulateTopics();
            RefreshStage();
        }

        /// <summary>Explain eligibility without exposing raw veto codes.</summary>
        internal static TextObject Reason(string code) => code switch
        {
            null => new TextObject("{=MP_BlocCreateHelp}Create a faction led by your clan."),
            "Cooldown" => new TextObject("{=MP_BlocCooling}This clan must wait after leaving its last faction."),
            "Member" => new TextObject("{=MP_BlocAlready}Your clan already belongs to a faction."),
            "Full" => new TextObject("{=MP_BlocFull}This kingdom has reached its faction limit."),
            "Standing" => new TextObject("{=MP_BlocStanding}Requires clan tier {T} or higher and more than {I} influence.")
                .SetTextVariable("T", BlocConfiguration.Current.Tier)
                .SetTextVariable("I", BlocConfiguration.Current.Influence.ToString("0.##")),
            "Leader" => new TextObject("{=MP_BlocNeedLeader}Your clan does not lead a faction. Create one or take the lead before sending invitations."),
            "HostileLeader" => new TextObject("{=MP_BlocHostileHead}The clan is hostile to your leading clan."),
            "HostileBloc" => new TextObject("{=MP_BlocHostileGroup}The clan is hostile to your faction."),
            _ => new TextObject("{=MP_BlocNotReady}This action is currently unavailable.")
        };

        private readonly bool _affiliated;
        [DataSourceProperty] public string Title => T("{=MP_BlocClanTalk}Negotiation");
        [DataSourceProperty] public string ClanName => _target.Name.ToString();
        private readonly bool _sameFaction;
        [DataSourceProperty] public string Category => T("{=MP_BlocTab}Factions");
        [DataSourceProperty] public string Attitude => T("{=MP_BlocStance}Position");
        [DataSourceProperty] public string Topics => T("{=MP_BlocTopics}Proposal");
        [DataSourceProperty] public string ResetText => T("{=MP_BlocReset}Reset");
        [DataSourceProperty] public HeroVM LeaderVisual { get; }
        [DataSourceProperty] public bool HasLeader => LeaderVisual != null;
        [DataSourceProperty] public bool BannerOnly => !HasLeader;
        [DataSourceProperty] public BannerImageIdentifierVM Banner { get; }
        [DataSourceProperty] public string TierLabel => T("{=MP_BlocTierLabel}Clan tier");
        [DataSourceProperty] public string RelationLabel => T("{=MP_BlocRelationLabel}Relation");
        [DataSourceProperty] public string AffiliationLabel => T("{=MP_BlocAffiliationLabel}Faction");
        [DataSourceProperty] public string PowerLabel => T("{=MP_BlocPowerLabel}Political power");
        [DataSourceProperty] public string Tier => _target.Tier.ToString();
        [DataSourceProperty] public string Relation { get; }
        [DataSourceProperty] public string Affiliation { get; }
        [DataSourceProperty] public string Power { get; }
        [DataSourceProperty] public HintViewModel PowerHint => new HintViewModel(new TextObject(
            "{=MP_BlocPowerHint}The average political power of clans in this kingdom is 100."));

        /// <summary>Open the same encyclopedia entry from the banner or the name.</summary>
        public void ExecuteClanLink() => Campaign.Current.EncyclopediaManager.GoToLink(_target.EncyclopediaLink);
        [DataSourceProperty] public string InviteLabel => T("{=MP_BlocInvite}Invite to join");
        [DataSourceProperty] public string LeaveLabel => T("{=MP_BlocLeaveTopic}Leave faction");
        [DataSourceProperty] public string ActionText => T("{=MP_BlocSubmit}Submit");
        [DataSourceProperty] public MBBindingList<BlocProposalVM> Choices { get; } = new MBBindingList<BlocProposalVM>();
        [DataSourceProperty] public MBBindingList<BlocProposalVM> Proposals { get; } = new MBBindingList<BlocProposalVM>();
        [DataSourceProperty] public bool ProposalOpen { get; private set; }
        [DataSourceProperty] public bool HasGift => _giftSlot >= 0;
        private int _giftSlot = -1;
        private int _savedGift;
        [DataSourceProperty] public bool EditingGift { get; private set; }
        [DataSourceProperty] public string DoneText => T("{=MP_BlocDone}Done");
        [DataSourceProperty] public string CancelText => T("{=MP_BlocCancelEdit}Cancel");
        [DataSourceProperty] public MBBindingList<BlocTileVM> DisplayItems { get; } = new MBBindingList<BlocTileVM>();

        // Grid starts at (252,372) in dialog coordinates. Match the 356 x 100 cell pitch.
        private int AddIndex => Proposals.Count + (HasGift ? 1 : 0);
        [DataSourceProperty] public float MenuLeft => 252 + AddIndex % 2 * 356;
        [DataSourceProperty] public float MenuTop
        {
            get
            {
                int top = 372 + AddIndex / 2 * 100;
                int height = 16 + 36 * (Choices.Count + (CanOfferGold ? 1 : 0));
                return top + 92 + height <= 588 ? top + 92 : top - height - 4;
            }
        }
        // A refusal occurs before admission and payment. Other outcomes require closing the dialog.
        [DataSourceProperty] public bool Finished => _result.HasValue && _result != InviteResult.Declined;
        [DataSourceProperty] public bool CanChoose => !Finished && (Choices.Count > 0 || CanOfferGold);
        [DataSourceProperty] public bool CanOfferGold => !Finished && !HasGift && Balance > 0;
        [DataSourceProperty] public bool CanReset => !Finished && (HasGift || Proposals.Count > 0);

        private bool Leaving => Proposals.Any(p => p.Departure);
        // Never submit a subset of a package: the existing service only accepts a single invitation.
        [DataSourceProperty] public bool CanAct => !EditingGift && !_submitting && !Finished && !_affiliated &&
            Proposals.Count == 1 && !Leaving && _offer.Block == null;
        [DataSourceProperty] public string Notice => _result.HasValue ? Feedback :
            Leaving ? T("{=MP_BlocLeavePending}Negotiating a departure is not available yet.") :
            Proposals.Count == 0 ? (HasGift ? T("{=MP_BlocGiftOnlyPending}Gold can currently be sent only with an invitation.") : string.Empty) :
            _affiliated ? T("{=MP_BlocNotFree}This clan must leave its current faction before accepting an invitation.") :
            _offer.Block == null ? string.Empty : Reason(_offer.Block).ToString();

        [DataSourceProperty] public int Balance { get; }
        [DataSourceProperty] public int SliderMax => Math.Max(1, Balance);
        [DataSourceProperty] public bool HasGold => Balance > 0;
        [DataSourceProperty] public string GiftLabel => T("{=MP_BlocGiftLabel}Offer gold");



        [DataSourceProperty] public int Gift
        {
            get => _gift;
            set
            {
                if ((!HasGift && !EditingGift) || Finished || _submitting) return;
                int amount = Math.Max(0, Math.Min(value, Balance));
                if (_gift == amount) return;
                _gift = amount;
                OnPropertyChangedWithValue(amount, nameof(Gift));

            }
        }

        [DataSourceProperty] public string Feedback
        {
            get
            {
                if (_result.HasValue) return _result switch
                {
                    InviteResult.Joined => T("{=MP_BlocAccepted}The clan accepted the proposal."),
                    InviteResult.Declined => T("{=MP_BlocRejected}The clan declined the proposal."),
                    InviteResult.PaymentError => T("{=MP_BlocPaymentError}The clan joined, but payment raised an error. Check both balances."),
                    _ => T("{=MP_BlocChanged}The offer is no longer valid. Reopen negotiations.")
                };

                return string.Empty;
            }
        }

        [DataSourceProperty] public string Details
        {
            get
            {

                var intent = _offer.Intent switch
                {
                    Intention.FoundBloc => "{=MP_BlocAmbitious}• Wants to lead a new faction.",
                    Intention.SeekMembership => "{=MP_BlocSeeking}• Seeks a faction to join.",
                    Intention.Independent => "{=MP_BlocAutonomy}• Prefers to remain independent.",
                    _ => "{=MP_BlocUnknown}No clear political position."
                };
                return _offer.WantsLand ? string.Join(Environment.NewLine, T(intent),
                    T("{=MP_BlocLand}• Wants more land.")) : T(intent);
            }
        }

        /// <summary>Use the same roster snapshot on open and reset. Gold remains a separate choice for all three groups.</summary>
        private void PopulateTopics()
        {
            if (_sameFaction) return;
            Choices.Add(new BlocProposalVM(_affiliated ? LeaveLabel : InviteLabel, _affiliated, Move));
        }

        /// <summary>Move the same row between candidate and draft lists, never duplicating a request.</summary>
        private void Move(BlocProposalVM row)
        {
            if (Finished || _submitting) return;
            if (Choices.Remove(row)) Proposals.Add(row);
            else
            {
                int index = Proposals.IndexOf(row);
                if (index < 0) return;
                if (index < _giftSlot) _giftSlot--;
                Proposals.Remove(row);
                Choices.Add(row);
            }
            RefreshStage(draftChanged: true);
        }

        /// <summary>Toggle the shared proposal and gift menu.</summary>
        public void ExecuteProposals()
        {
            ProposalOpen = CanChoose && !EditingGift && !ProposalOpen;
            OnPropertyChanged(nameof(ProposalOpen));
        }

        /// <summary>Delay insertion until the player confirms the amount.</summary>
        public void ExecuteAddGold()
        {
            if (CanOfferGold) EditGift();
        }

        private void EditGift()
        {
            if (Finished || _submitting || EditingGift) return;
            _savedGift = Gift;
            EditingGift = true;
            ProposalOpen = false;
            OnPropertyChanged(nameof(ProposalOpen));
            OnPropertyChanged(nameof(EditingGift));
            OnPropertyChanged(nameof(CanAct));
        }

        /// <summary>Only positive gifts occupy a draft slot. Confirming zero removes a previous gift or leaves a new draft unchanged.</summary>
        public void ExecuteConfirmGift()
        {
            if (!EditingGift) return;
            bool changed = Gift != _savedGift || HasGift != (Gift > 0);
            if (Gift == 0) _giftSlot = -1;
            else if (!HasGift) _giftSlot = Proposals.Count;
            EditingGift = false;
            RefreshStage(draftChanged: changed);
        }

        /// <summary>Discard local edits without adding a new gift or paying the recipient.</summary>
        public void ExecuteCancelGift()
        {
            if (!EditingGift) return;
            Gift = _savedGift;
            EditingGift = false;
            RefreshStage();
        }

        /// <summary>Clear the draft amount before hiding its input.</summary>
        public void ExecuteRemoveGold()
        {
            if (Finished || _submitting) return;
            Gift = 0;
            _giftSlot = -1;
            RefreshStage(draftChanged: true);
        }

        /// <summary>Clear the proposal and its gift without changing the target or calling the campaign.</summary>
        public void ExecuteReset()
        {
            if (!CanReset || _submitting) return;
            Choices.Clear();
            Proposals.Clear();
            PopulateTopics();
            ExecuteRemoveGold();
        }

        /// <summary>Adjust the draft only, guarding against arithmetic overflow.</summary>
        public void ExecuteIncrease() => Gift += Math.Min(100, Balance - Gift);
        /// <summary>Allow a gift-free invitation.</summary>
        public void ExecuteDecrease() => Gift -= 100;


        /// <summary>Only a validated invitation can reach the existing payment and admission service.</summary>
        public void ExecuteAction()
        {
            if (!CanAct) return;
            _submitting = true;
            try { _result = _behavior.Invite(_target, _recipient, _offer.BlocId, Gift); }
            finally { _submitting = false; RefreshStage(); }
        }

        /// <summary>Refresh roster only after a potentially successful submission.</summary>
        public void ExecuteBack()
        {
            if (!_submitting) _close(Finished);
        }

        /// <summary>Project the ordered draft into native grid cells, appending the chooser only when needed.</summary>
        private void RefreshStage(bool draftChanged = false)
        {
            ProposalOpen = false;
            if (draftChanged && _result == InviteResult.Declined) _result = null;
            DisplayItems.Clear();
            for (int i = 0; i < AddIndex; i++)
            {
                if (i == _giftSlot)
                {
                    string amount = new TextObject("{=MP_BlocAmountSummary}{N} denars")
                        .SetTextVariable("N", Gift.ToString("N0")).ToString();
                    DisplayItems.Add(new BlocTileVM(GiftLabel, amount, EditGift, ExecuteRemoveGold));
                    continue;
                }
                var row = Proposals[HasGift && i > _giftSlot ? i - 1 : i];
                string summary = row.Departure ? T("{=MP_BlocLeaveSummary}Leave current faction")
                                               : T("{=MP_BlocJoinSummary}Join our faction");
                DisplayItems.Add(new BlocTileVM(row.Label, summary, null, row.ExecuteMove));
            }
            if (CanChoose)
                DisplayItems.Add(new BlocTileVM(T("{=MP_BlocAdd}Add proposal"), string.Empty, ExecuteProposals, null));
            OnPropertyChanged(nameof(MenuLeft));
            OnPropertyChanged(nameof(MenuTop));
            OnPropertyChanged(nameof(EditingGift));
            foreach (string name in new[] { nameof(ProposalOpen), nameof(HasGift),
                nameof(CanChoose), nameof(CanOfferGold), nameof(CanReset), nameof(Notice), nameof(Finished),
                nameof(CanAct) })
                OnPropertyChanged(name);
        }
    }
}
