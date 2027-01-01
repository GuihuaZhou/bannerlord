// Independent faction meeting presentation. The campaign session owns live ballots and settlement.
// This view copies the mod kingdom election's visual structure and never binds its VM or decision controller.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.ClanCooperation.Models;
using ModifiedPolitics.PoliticalBloc.Behaviors;
using ModifiedPolitics.PoliticalBloc.UI;
using ModifiedPolitics.SettlementAllocation.Coordinators;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ModifiedPolitics.SettlementAllocation.Presentation
{
    public sealed class FactionCouncilVM : ViewModel
    {
        private readonly SettlementClaimantDecision _decision;
        private readonly FiefMeetingCoordinator _meetings;
        private readonly Action _close;
        private readonly bool _kingdom;
        private CouncilRoundSession _session;
        private CouncilPrompt _pending;
        private int _chosen = -1;
        private bool _busy, _closed, _rulingDone;
        private Clan _selected;
        private string _selectionNotice;
        private bool _selectedCandidate, _supportChoosing;
        private ClanVote[] _supportQuotes = Array.Empty<ClanVote>();
        private readonly Dictionary<Clan, FactionCouncilCardVM> _cards = new Dictionary<Clan, FactionCouncilCardVM>();
        private readonly Dictionary<Clan, FactionCouncilMemberVM> _members = new Dictionary<Clan, FactionCouncilMemberVM>();
        private readonly FactionCouncilCardVM _neutral;
        [DataSourceProperty] public FactionCouncilInfoVM SettlementInfo { get; }
        [DataSourceProperty] public MBBindingList<FactionCouncilCardVM> DecisionOptionsList { get; } = new MBBindingList<FactionCouncilCardVM>();
        [DataSourceProperty] public MBBindingList<FactionCouncilChoiceVM> Choices { get; } = new MBBindingList<FactionCouncilChoiceVM>();
        [DataSourceProperty] public BlocInvitationVM Dialog { get; private set; }
        [DataSourceProperty] public bool Talking => Dialog != null;
        [DataSourceProperty] public bool IsOpen => !_closed;
        [DataSourceProperty] public bool HasChoices => _session?.Pending != null && !InRuling && !Talking;
        [DataSourceProperty] public bool ShowNext => !_supportChoosing && !_rulingDone;
        [DataSourceProperty] public bool IsRulingDone => _rulingDone;
        [DataSourceProperty] public string SelectionText => _selectionNotice ?? (_selected == null
            ? new TextObject("{=MP_FactionSelectTarget}Select a candidate or clan.").ToString()
            : new TextObject("{=MP_FactionSelected}Selected: {CLAN}").SetTextVariable("CLAN", _selected.Name).ToString());
        [DataSourceProperty] public bool HasSelectionNotice => !InRuling && _selectionNotice != null;
        [DataSourceProperty] public string NegotiateText => new TextObject("{=MP_BlocNegotiate}Negotiate").ToString();
        [DataSourceProperty] public string SupportText => new TextObject("{=MP_FactionSupportAction}Support").ToString();
        [DataSourceProperty] public bool CanNegotiateSelection => _selected != null && _selected != Clan.PlayerClan && CanTalk && !_supportChoosing;
        [DataSourceProperty] public bool CanSupportSelection => _selectedCandidate && !_supportChoosing && _selected != null &&
            !Talking && !_busy && _meetings.QuotePlayerSupport(_decision, _selected).Length > 0;
        [DataSourceProperty] public string TitleText => new TextObject(_kingdom ? "{=MP_ElectionVoting}Council vote" : "{=MP_MeetingTitle}Faction meeting").ToString();
        [DataSourceProperty] public string DecisionTitle => InRuling
            ? new TextObject("{=MP_FactionRulingTitle}Ruling").ToString()
            : new TextObject("{=MP_FactionNegotiationRound}Negotiation — round {N}")
                .SetTextVariable("N", _session?.AtBoundary == true ? _session.Round + 1 : Math.Max(1, _session?.Round ?? 0)).ToString();
        [DataSourceProperty] public string NextText => new TextObject(_rulingDone ? "{=MP_FactionRulingDone}Done" : _supportChoosing ? "{=MP_FactionConfirmSupport}Confirm support" : InRuling ? "{=MP_FactionAdjudicateConfirm}Confirm" : "{=MP_FactionNext}Next round").ToString();
        [DataSourceProperty] public bool CanNext => _rulingDone || !_busy && !Talking && _session != null && !_session.Completed &&
            (_supportChoosing ? _chosen >= 0 : _session.AtBoundary || _session.Pending != null && _chosen >= 0);
        internal bool InRuling => _rulingDone || _session?.Pending?.Question == CouncilQuestion.Tie ||
            _session?.Pending?.Question == CouncilQuestion.RulingResult;
        internal bool RulingDone => _rulingDone;
        [DataSourceProperty] public string ChoiceTitle => new TextObject(_supportChoosing ? "{=MP_FactionSupportStrength}Choose support strength."
            : _session?.Pending?.Question == CouncilQuestion.Tie
            ? "{=MP_FactionTie}Choose the faction nominee."
            : _session?.Pending?.Question == CouncilQuestion.Withdraw
                ? "{=MP_FactionWithdraw}Keep your candidacy or withdraw?"
                : "{=MP_FactionChoice}Choose your voting position.").ToString();

        internal FactionCouncilVM(SettlementClaimantDecision decision, Action close, bool kingdom = false)
        {
            _decision = decision;
            _close = close;
            _kingdom = kingdom;
            _meetings = SettlementAllocationCoordinator.Current.Meetings;
            SettlementInfo = new FactionCouncilInfoVM(decision.Settlement);
            _neutral = new FactionCouncilCardVM(null, this);
        }

        /// <summary>Bind only after the independent movie has loaded successfully.</summary>
        internal void Start()
        {
            _session = _kingdom ? SettlementAllocationCoordinator.Current.OpenKingdomSession(_decision) : _meetings.OpenRoundSession(_decision);
            if (_session == null) { Finish(); return; }
            Refresh();
            // Apply the same selection path as a click, once, after cards exist.
            if (!_closed && _session.AtBoundary)
            {
                var first = _meetings.LiveState(_decision)?.Candidates.FirstOrDefault();
                if (first != null) SelectClan(first, true);
            }
        }

        internal bool CanTalk => !_kingdom && !_closed && !_busy && !Talking && _session?.AtBoundary == true &&
            _meetings.LiveState(_decision)?.Candidates.Contains(Clan.PlayerClan) == true;
        internal bool CanSupport(Clan clan) => clan != null && !_supportChoosing && !Talking && !_busy &&
            _meetings.QuotePlayerSupport(_decision, clan).Length > 0;
        internal bool CanRevokeSupport => !_closed && !_busy && !Talking && !_supportChoosing &&
            _meetings.CanRevokePlayerSupport(_decision);
        internal bool CanWithdrawCandidacy => !_closed && !_busy && !Talking && !_supportChoosing &&
            _session?.AtBoundary == true && _meetings.LiveState(_decision)?.Candidates.Contains(Clan.PlayerClan) == true;

        /// <summary>Withdraw the player's temporary unpledged ballot and refresh the same session.</summary>
        internal void RevokeSupport()
        {
            if (!CanRevokeSupport) return;
            var prior = _meetings.LiveState(_decision)?.PublicVotes.SingleOrDefault(v => v.Voter == Clan.PlayerClan);
            if (!_meetings.RevokePlayerSupport(_decision)) return;
            FactionCouncilDiagnostics.SupportRevoked(_decision, prior);
            Refresh();
        }

        /// <summary>Update existing row objects so scrolling and candidate order remain stable across negotiations.</summary>
        private static void Sync<T>(MBBindingList<T> current, IList<T> desired) where T : ViewModel
        {
            foreach (var item in current.Where(x => !desired.Contains(x)).ToArray()) current.Remove(item);
            for (int i = 0; i < desired.Count; i++)
            {
                int at = current.IndexOf(desired[i]);
                if (at == i) continue;
                if (at >= 0) current.RemoveAt(at);
                current.Insert(i, desired[i]);
            }
        }

        private void Refresh()
        {
            if (_session.Completed || _session.IsClosed) { Finish(); return; }
            var state = InRuling ? _session.Pending : _meetings.LiveState(_decision) ?? _session.Snapshot;
            if (state != null)
            {
                int total = state.PublicVotes.Sum(v => v.VoteWeight);
                foreach (var vote in state.PublicVotes)
                {
                    if (!_members.TryGetValue(vote.Voter, out var member))
                    {
                        member = new FactionCouncilMemberVM(vote.Voter, this);
                        _members.Add(vote.Voter, member);
                    }
                    member.Update(vote.VoteWeight);
                }
                var desired = new List<FactionCouncilCardVM>();
                foreach (var clan in state.Candidates)
                {
                    if (!_cards.TryGetValue(clan, out var card))
                    {
                        card = new FactionCouncilCardVM(clan, this);
                        _cards.Add(clan, card);
                    }
                    var votes = state.PublicVotes.Where(v => v.Target == clan && v.VoteWeight > 0).ToArray();
                    card.SetSupporters(votes.Where(v => v.Voter != clan).Select(v => _members[v.Voter]).ToArray());
                    card.Update(votes.Sum(v => v.VoteWeight), total);
                    desired.Add(card);
                }
                var neutral = state.PublicVotes.Where(v => v.Target == null || v.VoteWeight == 0).ToArray();
                _neutral.SetSupporters(neutral.Select(v => _members[v.Voter]).ToArray());
                _neutral.Update(0, total);
                if (!InRuling) desired.Add(_neutral);
                Sync(DecisionOptionsList, desired);
                if (_selected != null && (_selectedCandidate ? !state.Candidates.Contains(_selected) : !state.PublicVotes.Any(v => v.Voter == _selected)))
                {
                    _selected = null; _selectedCandidate = false; _selectionNotice = null;
                    foreach (var card in _cards.Values) card.NotifySelection();
                    foreach (var member in _members.Values) member.NotifySelection();
                }
            }
            if (!ReferenceEquals(_pending, _session.Pending))
            {
                _pending = _session.Pending;
                _chosen = -1;
                _selectionNotice = null;
                if (_pending?.Question == CouncilQuestion.RulingResult)
                {
                    _selected = _pending.Subject;
                    _selectedCandidate = true;
                    _chosen = 0;
                    NotifyCardActions();
                }
                Choices.Clear();
                if (_pending != null)
                    for (int i = 0; i < _pending.Options.Length; i++)
                        Choices.Add(new FactionCouncilChoiceVM(i, FactionCouncilChoiceText.Label(_pending.Options[i]), SelectChoice));
            }
            foreach (string name in new[] { nameof(DecisionTitle), nameof(HasChoices), nameof(ChoiceTitle), nameof(CanNext), nameof(NextText), nameof(SelectionText), nameof(HasSelectionNotice), nameof(CanNegotiateSelection), nameof(CanSupportSelection) })
                OnPropertyChanged(name);
        }

        /// <summary>Withdraw the player's candidacy during a negotiation round.</summary>
        internal void WithdrawCandidacy()
        {
            if (!CanWithdrawCandidacy || !_meetings.WithdrawPlayerCandidacy(_decision)) return;
            _selected = null;
            _selectedCandidate = false;
            _chosen = -1;
            _selectionNotice = null;
            NotifyCardActions();
            Refresh();
        }

        /// <summary>Select an existing live clan; selection itself never changes its ballot.</summary>
        internal void SelectClan(Clan clan, bool candidate)
        {
            if (clan == null || Talking || _rulingDone) return;
            if (_session?.Pending?.Question == CouncilQuestion.Tie)
            {
                int index = Array.FindIndex(_session.Pending.Options, option => ReferenceEquals(option, clan));
                if (!candidate || index < 0) return;
                _selected = clan;
                _selectedCandidate = true;
                _chosen = index;
                _selectionNotice = null;
                NotifyCardActions();
                OnPropertyChanged(nameof(SelectionText));
                OnPropertyChanged(nameof(HasSelectionNotice));
                OnPropertyChanged(nameof(CanNext));
                return;
            }
            if (_session?.Pending != null) return;
            if (_supportChoosing) ExecuteCancelSupport();
            _selected = clan;
            _selectedCandidate = candidate;
            _selectionNotice = null;
            foreach (var card in _cards.Values) card.NotifySelection();
            foreach (var member in _members.Values) member.NotifySelection();
            OnPropertyChanged(nameof(SelectionText));
            OnPropertyChanged(nameof(HasSelectionNotice));
            OnPropertyChanged(nameof(SupportTargetText));
            OnPropertyChanged(nameof(CanNegotiateSelection));
            OnPropertyChanged(nameof(CanSupportSelection));
        }
        internal bool IsSelected(Clan clan, bool candidate) => clan != null && _selected == clan && _selectedCandidate == candidate;
        /// <summary>Open support directly from a candidate card using the same current quote and confirmation path.</summary>
        internal void SupportClan(Clan clan)
        {
            if (_supportChoosing) { ExecuteCancelSupport(); return; }
            if (!CanSupport(clan)) return;
            SelectClan(clan, true);
            ExecuteSupportSelection();
        }
        private void NotifyCardActions()
        {
            foreach (var card in _cards.Values) card.NotifySelection();
            foreach (var member in _members.Values) member.NotifySelection();
        }
        /// <summary>Open negotiation with the selected clan through the existing service.</summary>
        public void ExecuteNegotiateSelection() { if (CanNegotiateSelection) Negotiate(_selected); }
        /// <summary>Display actual current quotes; confirming revalidates them before changing a ballot.</summary>
        public void ExecuteSupportSelection()
        {
            if (!CanSupportSelection) return;
            _supportQuotes = _meetings.QuotePlayerSupport(_decision, _selected);
            if (_supportQuotes.Length == 0) return;
            _supportChoosing = true;
            NotifyCardActions();
            _chosen = -1;
            Choices.Clear();
            for (int weight = 1; weight <= 4; weight++)
            {
                var quote = _supportQuotes.SingleOrDefault(v => v.VoteWeight == weight);
                Choices.Add(new FactionCouncilChoiceVM(weight - 1,
                    new TextObject("{=MP_FactionVoteTotal}{N} votes").SetTextVariable("N", weight).ToString(),
                    SelectSupportChoice, quote != null));
            }
            foreach (string name in new[] { nameof(HasChoices), nameof(ChoiceTitle), nameof(CanNext), nameof(NextText), nameof(CanNegotiateSelection), nameof(CanSupportSelection), nameof(SupportChoosing), nameof(ShowNext) }) OnPropertyChanged(name);
        }
        /// <summary>Close support selection without changing any ballot.</summary>
        public void ExecuteCancelSupport()
        {
            if (!_supportChoosing) return;
            _supportChoosing = false; _chosen = -1; Choices.Clear();
            NotifyCardActions();
            OnPropertyChanged(nameof(SupportChoosing));
            OnPropertyChanged(nameof(ShowNext));
            Refresh();
        }
        [DataSourceProperty] public bool SupportChoosing => _supportChoosing;
        [DataSourceProperty] public string CancelSupportText => new TextObject("{=MP_FactionCancelSupport}Cancel").ToString();
        [DataSourceProperty] public string ConfirmSupportText => new TextObject("{=MP_FactionConfirmChoice}Confirm").ToString();
        [DataSourceProperty] public string SupportDialogTitle => new TextObject("{=MP_FactionSupportStrength}Choose support strength.").ToString();
        [DataSourceProperty] public string SupportTargetText => new TextObject("{=MP_FactionSupportTarget}Support {CLAN}")
            .SetTextVariable("CLAN", _selected?.Name).ToString();
        /// <summary>Confirm the selected support through the existing guarded response path.</summary>
        public void ExecuteConfirmSupport() { if (_supportChoosing) ExecuteNext(); }

        private void SelectChoice(int index)
        {
            if (index < 0 || index >= Choices.Count || !Choices[index].CanChoose) return;
            _chosen = index;
            foreach (var choice in Choices) choice.Mark(index);
            OnPropertyChanged(nameof(CanNext));
        }

        /// <summary>Choosing a valid dropdown entry immediately submits its revalidated quote.</summary>
        private void SelectSupportChoice(int index)
        {
            SelectChoice(index);
            if (_supportChoosing && _chosen == index) ExecuteConfirmSupport();
        }

        /// <summary>Continue the current personal response or advance one AI round; final settlement closes the screen.</summary>
        public void ExecuteNext()
        {
            if (!CanNext) return;
            if (_rulingDone) { Finish(); return; }
            _busy = true;
            try
            {
                if (_supportChoosing)
                {
                    var quote = _supportQuotes.SingleOrDefault(v => v.VoteWeight == _chosen + 1);
                    if (quote == null) return;
                    if (!_meetings.ApplyPlayerSupport(_decision, quote.Target, quote.VoteWeight, quote.Influence))
                        _selectionNotice = new TextObject("{=MP_FactionSupportChanged}Support is no longer available at that cost. Select the candidate again.").ToString();
                    _supportChoosing = false; _chosen = -1; Choices.Clear();
                    NotifyCardActions();
                    OnPropertyChanged(nameof(SupportChoosing));
                    OnPropertyChanged(nameof(ShowNext));
                }
                else if (_session.Pending != null)
                {
                    bool ruling = InRuling;
                    if (_session.Answer(_chosen) && ruling && _session.Completed)
                    {
                        _rulingDone = true;
                        _selectionNotice = null;
                        NotifyCardActions();
                        OnPropertyChanged(nameof(IsRulingDone));
                        OnPropertyChanged(nameof(ShowNext));
                        OnPropertyChanged(nameof(NextText));
                        OnPropertyChanged(nameof(CanNext));
                        OnPropertyChanged(nameof(HasSelectionNotice));
                    }
                }
                else _session.NextRound();
            }
            catch (Exception ex)
            {
                FactionCouncilDiagnostics.Failure(_decision, "AdvanceRound", ex);
                Finish();
            }
            finally { _busy = false; }
            if (!_closed && !_rulingDone) Refresh();
        }

        /// <summary>The native decision widget calls this after its standard seal delay.</summary>
        public void ExecuteRulingDone() { if (_rulingDone) Finish(); }

        /// <summary>Open the existing negotiation domain view inside a physically copied dialog resource.</summary>
        internal void Negotiate(Clan target)
        {
            if (!CanTalk || target == Clan.PlayerClan) return;
            var roster = _meetings.Rosters(_decision).SingleOrDefault(r => r.Contains(Clan.PlayerClan) && r.Contains(target));
            if (roster == null) return;
            var power = ClanPoliticalPowerSnapshot.CaptureCurrent(roster,
                new Models.SettlementClaimValueModel().CalculateSettlementEconomicValue);
            var weights = roster.ToDictionary(c => c, c => power.Share(c));
            var row = new BlocRowVM(_decision.Kingdom, roster[0], roster, weights, _ => { }, _ => { });
            Dialog = new BlocInvitationVM(Campaign.Current.GetCampaignBehavior<PoliticalBlocBehavior>(),
                target, row, power.Relative(target) * 100, _ =>
                {
                    Dialog = null;
                    OnPropertyChanged(nameof(Dialog));
                    OnPropertyChanged(nameof(Talking));
                    Refresh();
                }, true);
            OnPropertyChanged(nameof(Dialog));
            OnPropertyChanged(nameof(Talking));
            OnPropertyChanged(nameof(HasChoices));
            OnPropertyChanged(nameof(CanNext));
        }

        /// <summary>Invalidation may close the view, while an ordinary Escape key never discards a live meeting.</summary>
        internal void Check()
        {
            if (_closed || _rulingDone) return;
            if (_decision.Kingdom != Clan.PlayerClan?.Kingdom || !_decision.Kingdom.UnresolvedDecisions.Contains(_decision) ||
                _session?.IsClosed == true) Finish();
        }

        private void Finish()
        {
            if (_closed) return;
            _closed = true;
            OnPropertyChanged(nameof(IsOpen));
            _close();
        }

        public override void OnFinalize()
        {
            _session?.Dispose();
            Dialog?.OnFinalize();
            SettlementInfo.OnFinalize();
            base.OnFinalize();
        }
    }

    public sealed class FactionCouncilCardVM : ViewModel
    {
        private readonly Clan _clan;
        private readonly FactionCouncilVM _owner;
        private const int PageSize = 4;
        private int _page;
        private bool _hovered;
        private readonly List<FactionCouncilMemberVM> _allSupporters = new List<FactionCouncilMemberVM>();
        [DataSourceProperty] public bool NotPlayer => _clan != null && _clan != Clan.PlayerClan;
        [DataSourceProperty] public bool IsSelected => _owner?.InRuling != true && _owner?.IsSelected(_clan, true) == true;
        [DataSourceProperty] public bool ShowRulingOverlay => _clan != null && _owner?.InRuling == true;
        [DataSourceProperty] public bool IsRulingSelected => ShowRulingOverlay && _owner?.IsSelected(_clan, true) == true;
        [DataSourceProperty] public bool ShowRulingSeal => IsRulingSelected && _owner?.RulingDone == true;
        [DataSourceProperty] public bool ShowHover => _hovered && _clan != null && !IsSelected;
        [DataSourceProperty] public bool ShowNegotiate => IsSelected && NotPlayer;
        [DataSourceProperty] public bool CanNegotiate => NotPlayer && _owner?.CanTalk == true;
        [DataSourceProperty] public bool ShowNegotiationUnavailable => ShowNegotiate && !CanNegotiate;
        [DataSourceProperty] public bool ShowSupport => NotPlayer && IsSelected;
        [DataSourceProperty] public bool ShowAbstain => !NotPlayer && _clan != null && IsSelected && _owner?.CanWithdrawCandidacy == true;
        [DataSourceProperty] public string AbstainText => new TextObject("{=MP_ElectionAbstain}Abstention").ToString();
        [DataSourceProperty] public bool SupportDropdownOpen => _owner?.SupportChoosing == true && IsSelected;
        [DataSourceProperty] public bool SupportDropdownActive => _owner?.SupportChoosing == true;
        [DataSourceProperty] public MBBindingList<FactionCouncilChoiceVM> SupportChoices => _owner?.Choices;
        [DataSourceProperty] public bool CanSupport => SupportDropdownOpen || _owner?.CanSupport(_clan) == true;
        [DataSourceProperty] public bool ShowSupportUnavailable => ShowSupport && !CanSupport;
        [DataSourceProperty] public HintViewModel NegotiationHint { get; } = new HintViewModel(new TextObject("{=MP_FactionNegotiationUnavailable}Negotiation requires an active round and a player candidacy."));
        [DataSourceProperty] public HintViewModel SupportHint { get; } = new HintViewModel(new TextObject("{=MP_FactionSupportUnavailable}Support requires an eligible neutral player, a current candidate, and enough influence."));
        [DataSourceProperty] public string SupportText => new TextObject("{=MP_FactionSupportAction}Support").ToString();
        [DataSourceProperty] public string NegotiateText => new TextObject("{=MP_BlocNegotiate}Negotiate").ToString();
        [DataSourceProperty] public bool HasPages => _allSupporters.Count > PageSize;
        [DataSourceProperty] public bool CanPreviousPage => _page > 0;
        [DataSourceProperty] public bool CanNextPage => (_page + 1) * PageSize < _allSupporters.Count;
        [DataSourceProperty] public string PageText => (_page + 1) + " / " + Math.Max(1, (_allSupporters.Count + PageSize - 1) / PageSize);
        [DataSourceProperty] public string SupportersText => new TextObject(_clan == null
            ? "{=MP_FactionNeutralMembers}Neutral clans · {N}"
            : _allSupporters.Count == 0 ? "{=MP_FactionNoSupporters}No supporters"
            : "{=MP_FactionSupporterCount}Supporters {N}").SetTextVariable("N", _allSupporters.Count).ToString();
        [DataSourceProperty] public HeroVM Sponsor { get; }
        [DataSourceProperty] public bool HasSponsor => Sponsor != null;
        [DataSourceProperty] public string Name => _clan?.Name.ToString() ??
            new TextObject("{=MP_FactionNeutral}Neutral").ToString();
        [DataSourceProperty] public string Total { get; private set; }
        // FillBarWidget.CurrentAmount and InitialAmount require Int32, exactly as in the kingdom vote VM.
        [DataSourceProperty] public int Percentage { get; private set; }
        [DataSourceProperty] public string PercentageText => Percentage.ToString("0") + "%";
        [DataSourceProperty] public bool ShowPercentage => _clan != null;
        [DataSourceProperty] public MBBindingList<FactionCouncilMemberVM> Supporters { get; } = new MBBindingList<FactionCouncilMemberVM>();
        internal FactionCouncilCardVM(Clan clan, FactionCouncilVM owner = null)
        {
            _clan = clan;
            _owner = owner;
            if (clan?.Leader != null) Sponsor = new HeroVM(clan.Leader, false);
        }
        /// <summary>Retain the visible page when the live ballot changes, clamping it if necessary.</summary>
        internal void SetSupporters(IEnumerable<FactionCouncilMemberVM> members)
        {
            _allSupporters.Clear();
            _allSupporters.AddRange(members);
            _page = Math.Min(_page, Math.Max(0, (_allSupporters.Count - 1) / PageSize));
            RefreshPage();
        }
        private void RefreshPage()
        {
            var desired = _allSupporters.Skip(_page * PageSize).Take(PageSize).ToArray();
            foreach (var item in Supporters.Where(x => !desired.Contains(x)).ToArray()) Supporters.Remove(item);
            for (int i = 0; i < desired.Length; i++)
            {
                int at = Supporters.IndexOf(desired[i]);
                if (at == i) continue;
                if (at >= 0) Supporters.RemoveAt(at);
                Supporters.Insert(i, desired[i]);
            }
            foreach (string name in new[] { nameof(HasPages), nameof(CanPreviousPage), nameof(CanNextPage), nameof(PageText), nameof(SupportersText) }) OnPropertyChanged(name);
        }
        /// <summary>Change only this card's visible supporter page.</summary>
        public void ExecutePreviousPage() { if (SupportDropdownActive) { ExecuteCancelSupport(); return; } if (CanPreviousPage) { _page--; RefreshPage(); } }
        /// <summary>Change only this card's visible supporter page.</summary>
        public void ExecuteNextPage() { if (SupportDropdownActive) { ExecuteCancelSupport(); return; } if (CanNextPage) { _page++; RefreshPage(); } }
        /// <summary>Open the existing meeting negotiation for the candidate.</summary>
        public void ExecuteNegotiate() { if (SupportDropdownActive) { ExecuteCancelSupport(); return; } if (CanNegotiate) _owner.Negotiate(_clan); }
        /// <summary>Select this candidate without changing its votes.</summary>
        public void ExecuteSelect() => _owner?.SelectClan(_clan, true);
        /// <summary>Show a temporary read-only highlight for this candidate.</summary>
        public void ExecuteHoverBegin() { _hovered = true; OnPropertyChanged(nameof(ShowHover)); }
        /// <summary>Remove the temporary highlight when the pointer leaves.</summary>
        public void ExecuteHoverEnd() { _hovered = false; OnPropertyChanged(nameof(ShowHover)); }
        /// <summary>Choose support for this candidate without requiring prior selection.</summary>
        public void ExecuteSupport() => _owner?.SupportClan(_clan);
        /// <summary>Withdraw the player's candidacy without advancing the current round.</summary>
        public void ExecuteAbstain() => _owner?.WithdrawCandidacy();
        /// <summary>Dismiss a support list without changing the live ballot.</summary>
        public void ExecuteCancelSupport() => _owner?.ExecuteCancelSupport();
        internal void NotifySelection()
        {
            foreach (var name in new[] { nameof(IsSelected), nameof(ShowRulingOverlay), nameof(IsRulingSelected), nameof(ShowRulingSeal), nameof(ShowHover), nameof(ShowNegotiate), nameof(CanNegotiate), nameof(ShowNegotiationUnavailable), nameof(ShowSupport), nameof(ShowAbstain), nameof(CanSupport), nameof(ShowSupportUnavailable), nameof(SupportDropdownOpen), nameof(SupportDropdownActive) }) OnPropertyChanged(name);
        }
        internal void Update(int votes, int total)
        {
            Total = new TextObject(_clan == null ? "{=MP_FactionNeutralCount}{N} clans" : "{=MP_FactionVoteTotal}{N} votes")
                .SetTextVariable("N", _clan == null ? _allSupporters.Count : votes).ToString();
            Percentage = total <= 0 ? 0 : (int)(100d * votes / total);
            NotifySelection();
            OnPropertyChanged(nameof(Total));
            OnPropertyChanged(nameof(Percentage));
            OnPropertyChanged(nameof(PercentageText));
        }
    }

    public sealed class FactionCouncilMemberVM : ViewModel
    {
        private readonly Clan _clan;
        private readonly FactionCouncilVM _owner;
        private bool _hovered;
        [DataSourceProperty] public BannerImageIdentifierVM Banner { get; }
        [DataSourceProperty] public HintViewModel Hint { get; }
        [DataSourceProperty] public string Name => _clan.Name.ToString();
        [DataSourceProperty] public bool IsSelected => _owner.IsSelected(_clan, false);
        [DataSourceProperty] public bool ShowHover => _hovered && !IsSelected;
        [DataSourceProperty] public bool ShowNegotiate => IsSelected && NotPlayer;
        [DataSourceProperty] public bool ShowRevoke => IsSelected && !NotPlayer && ShowVotes;
        [DataSourceProperty] public bool CanRevoke => ShowRevoke && _owner.CanRevokeSupport;
        [DataSourceProperty] public string RevokeText => new TextObject("{=MP_FactionRevokeSupport}Withdraw").ToString();
        [DataSourceProperty] public bool ShowNegotiationUnavailable => ShowNegotiate && !CanNegotiate;
        [DataSourceProperty] public HintViewModel NegotiationHint { get; } = new HintViewModel(new TextObject("{=MP_FactionNegotiationUnavailable}Negotiation requires an active round and a player candidacy."));
        [DataSourceProperty] public bool NotPlayer => _clan != Clan.PlayerClan;
        [DataSourceProperty] public bool CanNegotiate => NotPlayer && _owner.CanTalk;
        [DataSourceProperty] public string NegotiateText => new TextObject("{=MP_BlocNegotiate}Negotiate").ToString();
        [DataSourceProperty] public string Votes { get; private set; }
        [DataSourceProperty] public bool ShowVotes { get; private set; }
        internal FactionCouncilMemberVM(Clan clan, FactionCouncilVM owner)
        {
            _clan = clan;
            _owner = owner;
            Banner = new BannerImageIdentifierVM(clan.Banner, true);
            Hint = new HintViewModel(clan.Name);
        }
        internal void Update(int weight)
        {
            Votes = new TextObject("{=MP_FactionVoteTotal}{N} votes").SetTextVariable("N", weight).ToString();
            ShowVotes = weight > 0;
            OnPropertyChanged(nameof(Votes));
            OnPropertyChanged(nameof(ShowVotes));
            OnPropertyChanged(nameof(ShowRevoke));
            OnPropertyChanged(nameof(CanRevoke));
            OnPropertyChanged(nameof(CanNegotiate));
            OnPropertyChanged(nameof(ShowNegotiationUnavailable));
        }
        /// <summary>Negotiating changes no round counter; closing returns to this meeting.</summary>
        public void ExecuteNegotiate() { if (_owner.SupportChoosing) _owner.ExecuteCancelSupport(); else _owner.Negotiate(_clan); }
        /// <summary>Withdraw the selected player's own eligible support without advancing the round.</summary>
        public void ExecuteRevoke() { if (CanRevoke) _owner.RevokeSupport(); }
        /// <summary>Select this supporter without changing its vote.</summary>
        public void ExecuteSelect() => _owner.SelectClan(_clan, false);
        /// <summary>Show a temporary read-only highlight for this member.</summary>
        public void ExecuteHoverBegin() { _hovered = true; OnPropertyChanged(nameof(ShowHover)); }
        /// <summary>Remove the temporary highlight when the pointer leaves.</summary>
        public void ExecuteHoverEnd() { _hovered = false; OnPropertyChanged(nameof(ShowHover)); }
        internal void NotifySelection()
        {
            OnPropertyChanged(nameof(IsSelected));
            OnPropertyChanged(nameof(ShowHover));
            OnPropertyChanged(nameof(ShowNegotiate));
            OnPropertyChanged(nameof(ShowRevoke));
            OnPropertyChanged(nameof(CanRevoke));
            OnPropertyChanged(nameof(CanNegotiate));
            OnPropertyChanged(nameof(ShowNegotiationUnavailable));
        }
    }

    public sealed class FactionCouncilChoiceVM : ViewModel
    {
        private readonly int _index;
        private readonly Action<int> _choose;
        [DataSourceProperty] public string Label { get; }
        [DataSourceProperty] public bool CanChoose { get; }
        [DataSourceProperty] public bool Chosen { get; private set; }
        internal FactionCouncilChoiceVM(int index, string label, Action<int> choose, bool canChoose = true)
        { _index = index; Label = label; _choose = choose; CanChoose = canChoose; }
        internal void Mark(int index) { Chosen = _index == index; OnPropertyChanged(nameof(Chosen)); }
        /// <summary>Only the selected current option index is returned to the session.</summary>
        public void ExecuteSelect() { if (CanChoose) _choose(_index); }
    }
}
