// Clan negotiations. The roster and payments remain owned by the campaign. Local preview changes no balances; only Submit reaches the campaign service.
using System;
using System.Linq;
using TaleWorlds.CampaignSystem.Election;
using ModifiedPolitics.SettlementAllocation.Behaviors;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Services;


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
        internal SettlementClaimantDecision Decision { get; }
        [DataSourceProperty] public int LabelSize => Label.Length > 20 ? 15 : 19;
        internal bool Departure { get; }
        [DataSourceProperty] public string Label { get; }
        internal BlocProposalVM(string label, bool departure, Action<BlocProposalVM> move)
        {
            Label = label;
            Departure = departure;
            _move = move;
        }
        /// <summary>Bind a support request to a specific live decision, never to its localized label.</summary>
        internal BlocProposalVM(SettlementClaimantDecision decision, Action<BlocProposalVM> move)
            : this(new TextObject("{=MP_BlocSeekSite}Support {CLAN} in obtaining {SITE}")
                .SetTextVariable("CLAN", Clan.PlayerClan.Name).SetTextVariable("SITE", decision.Settlement.Name).ToString(), false, move)
        {
            Decision = decision;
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

        private readonly HintViewModel _hint;
        [DataSourceProperty] public bool HasHint => _hint != null;
        [DataSourceProperty] public int TitleSize => Title.Length > 10 ? 16 : 22;

        /// <summary>Keep the complete request available even when the card must truncate long names.</summary>
        public void ExecuteShowHint() => _hint?.ExecuteBeginHint();
        /// <summary>Release the tooltip when leaving the support card.</summary>
        public void ExecuteHideHint() => _hint?.ExecuteEndHint();

        internal BlocTileVM(string title, string summary, Action activate, Action remove, string hint = null)
        {
            Title = hint == null ? title : FitLine(title);
            Summary = hint == null ? summary : FitLine(summary);
            _activate = activate;
            _remove = remove;
            if (hint != null) _hint = new HintViewModel(new TextObject("{=!}" + hint));
        }

        // Keep wide CJK names inside the 240-unit text area without splitting a Unicode text element.
        private static string FitLine(string text)
        {
            var elements = System.Globalization.StringInfo.GetTextElementEnumerator(text);
            int width = 0;
            while (elements.MoveNext())
            {
                width += elements.GetTextElement()[0] < 128 ? 6 : 10;
                if (width > 130) return text.Substring(0, elements.ElementIndex) + "…";
            }
            return text;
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
        private readonly bool _kingdomFiefs;
        private PlayerInvitation _offer;
        private int _gift;
        private bool _submitting;
        private bool _rosterChanged;
        private string _outcome;
        private InviteResult? _result;
        private static string T(string source) => new TextObject(source).ToString();

        internal BlocInvitationVM(PoliticalBlocBehavior behavior, Clan target, BlocRowVM roster, double relativePower, Action<bool> close, bool fiefs = false, bool kingdomFiefs = false)
        {
            _kingdomFiefs = kingdomFiefs;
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
            if (fiefs && CanDiscussFiefs) ExecuteFiefs();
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

        private bool _affiliated;
        [DataSourceProperty] public string Title => T("{=MP_BlocClanTalk}Negotiation");
        [DataSourceProperty] public string ClanName => _target.Name.ToString();
        private bool _sameFaction;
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
        [DataSourceProperty] public string Affiliation { get; private set; }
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

        [DataSourceProperty] public bool FiefActive { get; private set; }
        [DataSourceProperty] public bool FactionActive => !FiefActive;
        [DataSourceProperty] public string FiefsText => T("{=MP_BlocFiefsText}Fiefs");
        [DataSourceProperty] public string DiplomacyText => T("{=MP_BlocDiplomacyText}Diplomacy");
        [DataSourceProperty] public MBBindingList<BlocPositionVM> Positions { get; } = new MBBindingList<BlocPositionVM>();
        [DataSourceProperty] public bool CanDiscussFiefs => (_sameFaction || _kingdomFiefs) && !Finished && Positions.Count > 0;

        /// <summary>Return to membership negotiations without carrying a fief bid into an invitation.</summary>
        public void ExecuteFaction() => SwitchCategory(false);

        /// <summary>Show all fief stances without opening an election.</summary>
        public void ExecuteFiefs()
        {
            if (CanDiscussFiefs) SwitchCategory(true);
        }

        private sealed class Draft
        {
            internal BlocProposalVM[] Rows = Array.Empty<BlocProposalVM>();
            internal int Amount;
            internal int Slot = -1;
        }

        private readonly Draft _membership = new Draft(), _fiefs = new Draft();

        /// <summary>Each tab owns a window-local draft. Only the visible tab can submit.</summary>
        private void SwitchCategory(bool fiefs)
        {
            if (FiefActive == fiefs || EditingGift || _submitting || Finished) return;
            var prior = FiefActive ? _fiefs : _membership;
            prior.Rows = Proposals.ToArray();
            prior.Amount = Gift;
            prior.Slot = _giftSlot;
            _outcome = null;
            FiefActive = fiefs;
            Balance = fiefs ? Campaign.Current.GetCampaignBehavior<SettlementAllocationBehavior>()?.Negotiations.Available(Clan.PlayerClan) ?? 0 :
                Math.Max(0, Hero.MainHero.Gold);
            var draft = fiefs ? _fiefs : _membership;
            Proposals.Clear();
            Choices.Clear();
            _gift = Math.Min(Balance, draft.Amount);
            _giftSlot = _gift > 0 ? draft.Slot : -1;
            foreach (var item in draft.Rows) Proposals.Add(item);
            PopulateTopics();
            OnPropertyChanged(nameof(Gift));
            OnPropertyChanged(nameof(FiefActive));
            OnPropertyChanged(nameof(FactionActive));
            foreach (var name in new[] { nameof(Balance), nameof(SliderMax), nameof(HasGold) }) OnPropertyChanged(name);
            RefreshStage();
        }

        // Anchor long menus inside the dialog even after the draft grid has scrolled.
        private int AddIndex => Proposals.Count + (HasGift ? 1 : 0);
        [DataSourceProperty] public float MenuLeft => 252 + AddIndex % 2 * 356;
        [DataSourceProperty] public float MenuHeight => Math.Min(304, 16 + 36 * (Choices.Count + (CanOfferGold ? 1 : 0)));
        [DataSourceProperty] public float MenuTop => Math.Min(464 + AddIndex / 2 * 100, 584 - MenuHeight);
        // A refusal occurs before admission and payment. Other outcomes require closing the dialog.
        [DataSourceProperty] public bool Finished => _result.HasValue && _result != InviteResult.Declined;
        [DataSourceProperty] public bool CanChoose => !Finished && (Choices.Count > 0 || CanOfferGold);
        [DataSourceProperty] public bool CanOfferGold => !Finished && !HasGift && Balance > 0;
        [DataSourceProperty] public bool CanReset => !Finished && (HasGift || Proposals.Count > 0);

        private bool Leaving => Proposals.Any(p => p.Departure);
        // Select exactly one submission path. A gift alone is never a support package.
        [DataSourceProperty] public bool CanAct => !EditingGift && !_submitting && !Finished &&
            (FiefActive ? (_sameFaction || _kingdomFiefs) && Proposals.Count > 0 && Proposals.All(p => p.Decision != null)
                : !_affiliated && Proposals.Count == 1 && !Leaving && _offer.Block == null);
        [DataSourceProperty] public string Notice => _outcome ?? string.Empty;

        private static string OutcomeText(bool accepted) => accepted
            ? T("{=MP_BlocNegotiated}Negotiation successful")
            : T("{=MP_BlocNegotiationFailed}Negotiation failed");

        [DataSourceProperty] public int Balance { get; private set; }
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

        /// <summary>List all live allocations, including those the player did not claim. Never simulate an unpublished vote.</summary>
        private void ReadPositions()
        {
            Positions.Clear();
            if ((!_sameFaction && !_kingdomFiefs) || Campaign.Current == null) return;
            var player = Clan.PlayerClan;
            var kingdom = player?.Kingdom;
            var behavior = Campaign.Current?.GetCampaignBehavior<SettlementAllocationBehavior>();
            if (kingdom == null || behavior == null || _target.Kingdom != kingdom) return;
            var coordinator = behavior.Coordinator;
            foreach (var decision in kingdom.UnresolvedDecisions.OfType<SettlementClaimantDecision>())
            {
                if (!coordinator.Handles(decision) || coordinator.GetCancellationReason(decision) != null) continue;
                var live = coordinator.Meetings.LiveState(decision)?.PublicVotes.FirstOrDefault(v => v.Voter == _target);
                var phase = coordinator.HasKingdomSession(decision) ? ModifiedPolitics.SettlementAllocation.Domain.NegotiationPhase.Kingdom :
                    ModifiedPolitics.SettlementAllocation.Domain.NegotiationPhase.Faction;
                var signed = live == null ? behavior.Negotiations.Vote(decision, phase, _target) : null;
                var vote = live ?? signed ?? behavior.Councils.PublishedVote(decision, _target, player);
                if (vote == null && behavior.Schedule.Has(decision))
                {
                    var entry = behavior.Schedule.ForMember(decision, player);
                    if (entry != null)
                    {
                        var model = new ModifiedPolitics.SettlementAllocation.Models.SettlementAllocationModel();
                        var voters = model.GetEligibleVoters(decision).ToArray();
                        vote = behavior.Schedule.Meeting(decision, (string)entry.Attribute("chair"),
                            model.GetEligibleClans(decision).ToArray(), voters, model.CapturePower(decision, voters))
                            ?.Votes.FirstOrDefault(v => v.Voter == _target);
                    }
                }
                if (vote == null && coordinator.TryGetElection(decision, out var election))
                    vote = election.Councils.FirstOrDefault(m => m.Votes.Any(v => v.Voter == player))
                        ?.Votes.FirstOrDefault(v => v.Voter == _target);
                var stance = vote == null ? new TextObject("{=MP_BlocUndecidedSite}• {SITE} — No position yet")
                    : vote.Target == null ? new TextObject("{=MP_BlocAbstainedSite}• {SITE} — Abstained")
                    : new TextObject("{=MP_BlocSupportedSite}• {SITE} — Supports {CLAN} ({N} votes)")
                        .SetTextVariable("CLAN", vote.Target.Name).SetTextVariable("N", vote.VoteWeight);
                Positions.Add(new BlocPositionVM(stance.SetTextVariable("SITE", decision.Settlement.Name).ToString()));
                if (!FiefActive || !coordinator.HasKingdomSession(decision) && behavior.Councils.Contains(decision) ||
                    !behavior.TryGetClaimState(decision.Settlement, out var state) || state != PlayerClaimState.Claim ||
                    !coordinator.Meetings.CanNegotiate(decision) && !coordinator.HasKingdomSession(decision) || decision.ClanToExclude == player ||
                    Proposals.Any(p => p.Decision == decision)) continue;
                Choices.Add(new BlocProposalVM(decision, Move));
            }
            OnPropertyChanged(nameof(CanDiscussFiefs));
        }

        /// <summary>Use the same roster snapshot on open and reset. Gold remains a separate choice for all three groups.</summary>
        private void PopulateTopics()
        {
            ReadPositions();
            if (_sameFaction || FiefActive) return;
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


        /// <summary>Refresh the live balance and positions before releasing the command guard.
        /// Ordinary refusals keep their editable draft. Committed packages never leave a second submit action.</summary>
        private void SubmitFiefs()
        {
            var result = _behavior.NegotiateFiefs(_target, _recipient, Proposals.Select(p => p.Decision).ToArray(), Gift);
            _outcome = result == FiefDealResult.Accepted ? T("{=MP_AgreementPlayerAccepted}Agreement accepted. The whole reward is due only after all related meetings end and all support conditions are met.") : OutcomeText(false);
            Balance = Campaign.Current.GetCampaignBehavior<SettlementAllocationBehavior>()?.Negotiations.Available(Clan.PlayerClan) ?? 0;
            if (result != FiefDealResult.Insufficient && result != FiefDealResult.Impossible)
            {
                Proposals.Clear();
                _gift = 0;
                _giftSlot = -1;
            }
            Choices.Clear();
            ReadPositions();
            foreach (var name in new[] { nameof(Balance), nameof(SliderMax), nameof(HasGold), nameof(Gift) })
                OnPropertyChanged(name);
        }

        /// <summary>Keep the window open and immediately refresh after submitting the active category.</summary>
        public void ExecuteAction()
        {
            if (!CanAct) return;
            _submitting = true;
            try
            {
                if (FiefActive)
                {
                    SubmitFiefs();
                    return;
                }
                _result = _behavior.Invite(_target, _recipient, _offer.BlocId, Gift);
                _outcome = OutcomeText(_result == InviteResult.Joined);
                if (_result == InviteResult.Joined)
                {
                    // Admission has already committed. Never resubmit the old draft on a refresh.
                    _rosterChanged = true;
                    _affiliated = _sameFaction = true;
                    Proposals.Clear();
                    Choices.Clear();
                    _gift = 0;
                    _giftSlot = -1;
                    Balance = Math.Max(0, Hero.MainHero.Gold);
                    _offer = _behavior.Preview(_target);
                    Affiliation = new TextObject("{=MP_BlocJoinedOurs}Our faction").ToString();
                    _result = null;
                    ReadPositions();
                    foreach (var name in new[] { nameof(Balance), nameof(SliderMax), nameof(HasGold),
                        nameof(Gift), nameof(Affiliation), nameof(Details) }) OnPropertyChanged(name);
                }
            }
            finally { _submitting = false; RefreshStage(); }
        }

        /// <summary>Refresh roster only after a potentially successful submission.</summary>
        public void ExecuteBack()
        {
            if (!_submitting) _close(_rosterChanged || Finished);
        }

        /// <summary>Project the ordered draft into native grid cells, appending the chooser only when needed.</summary>
        private void RefreshStage(bool draftChanged = false)
        {
            ProposalOpen = false;
            if (draftChanged) _outcome = null;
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
                if (row.Decision != null)
                {
                    var title = new TextObject("{=MP_BlocSupportClan}Support {CLAN}").SetTextVariable("CLAN", Clan.PlayerClan.Name);
                    var site = new TextObject("{=MP_BlocObtainSite}Obtain {SITE}").SetTextVariable("SITE", row.Decision.Settlement.Name);
                    DisplayItems.Add(new BlocTileVM(title.ToString(), site.ToString(), null, row.ExecuteMove, row.Label));
                    continue;
                }
                string summary = row.Departure ? T("{=MP_BlocLeaveSummary}Leave current faction")
                                               : T("{=MP_BlocJoinSummary}Join our faction");
                DisplayItems.Add(new BlocTileVM(row.Label, summary, null, row.ExecuteMove));
            }
            if (CanChoose)
                DisplayItems.Add(new BlocTileVM(T("{=MP_BlocAdd}Add proposal"), string.Empty, ExecuteProposals, null));
            OnPropertyChanged(nameof(MenuLeft));
            OnPropertyChanged(nameof(MenuTop));
            OnPropertyChanged(nameof(MenuHeight));
            OnPropertyChanged(nameof(EditingGift));
            foreach (string name in new[] { nameof(ProposalOpen), nameof(HasGift),
                nameof(CanChoose), nameof(CanOfferGold), nameof(CanReset), nameof(Notice), nameof(Finished),
                nameof(CanAct) })
                OnPropertyChanged(name);
        }
    }
}
