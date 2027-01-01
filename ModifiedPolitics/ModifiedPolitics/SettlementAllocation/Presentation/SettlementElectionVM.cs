// Independent fief election presentation. Campaign mutations go through the coordinator.
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem.ViewModelCollection.Input;
using TaleWorlds.Core.ViewModelCollection.Information;
using ModifiedPolitics.SettlementAllocation.Models;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using ModifiedPolitics.SettlementAllocation.Coordinators;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ModifiedPolitics.SettlementAllocation.Presentation
{
    public sealed class SettlementElectionVM : ViewModel
    {
        private readonly Dictionary<Clan, SettlementRulingEvaluation> _rulingPreviews =
            new Dictionary<Clan, SettlementRulingEvaluation>();
        private SettlementAllocationCoordinator _coordinator;
        private SettlementElectionResult _election;
        private SettlementResolutionResult _result;
        private readonly Dictionary<Clan, int> _chosenWeights = new Dictionary<Clan, int>();
        private Clan _selected;
        private int _weight;
        private bool _hasSelection;

        public SettlementElectionVM()
        {
            EndDecisionHint = new BasicTooltipViewModel(GetConfirmHint);
            RelationChangeHint = new BasicTooltipViewModel(() => RelationChangeText);
        }

        [DataSourceProperty] public InputKeyItemVM DoneInputKey { get; private set; }
        [DataSourceProperty] public BasicTooltipViewModel EndDecisionHint { get; }
        [DataSourceProperty] public BasicTooltipViewModel RelationChangeHint { get; }

        internal void BindDoneInputKey(InputKeyItemVM key)
        {
            if (ReferenceEquals(DoneInputKey, key))
                return;
            DoneInputKey = key;
            OnPropertyChanged(nameof(DoneInputKey));
        }

        private string GetConfirmHint()
        {
            if (!ShowCandidates || CanConfirm)
                return "";

            if (!_hasSelection)
                return Label("{=MP_ElectionChooseCandidate}Select a candidate.");
            if (_election.RequiresPlayerVote && _selected != null && _weight == 0)
                return Label("{=MP_ElectionChooseStrength}Select a support strength.");
            if (_election.RequiresPlayerVote &&
                _coordinator.GetPlayerVoteCost(_election, _selected, _weight) < 0)
                return Label("{=MP_ElectionIneligible}Unavailable");

            return Label("{=MP_ElectionInsufficientInfluence}Not enough influence.");
        }

        [DataSourceProperty] public bool IsOpen => _election != null;
        [DataSourceProperty] public bool IsResult => _result != null;
        [DataSourceProperty] public bool ShowCandidates => IsOpen && !IsResult;
        [DataSourceProperty] public bool CanAbstain => ShowCandidates && _election.RequiresPlayerVote && (_election.PreparedPlayerVote == null || _election.PreparedPlayerVote.VoteWeight == 0);
        [DataSourceProperty] public bool CanConfirm => ShowCandidates && _hasSelection && (!_election.RequiresPlayerVote || _selected == null || _weight > 0) && CanSelect(_selected, _weight);
        [DataSourceProperty] public string Title => Label(IsResult ? "{=MP_ElectionResult}Fief awarded" :
            _election?.RequiresPlayerVote == true ? "{=MP_ElectionVoting}Council vote" : "{=MP_ElectionRuling}Royal ruling");
        [DataSourceProperty] public string SettlementName => _election?.Decision.Settlement.Name.ToString();
        [DataSourceProperty] public string SettlementImageID => _election?.Decision.Settlement.SettlementComponent?.WaitMeshName ?? "";
        [DataSourceProperty] public string Prosperity => Format("{=MP_ElectionProsperity}Prosperity: {VALUE}",
            _election?.Decision.Settlement.Town?.Prosperity.ToString("0") ?? "");
        [DataSourceProperty] public string Influence => Format("{=MP_ElectionInfluence}Available influence: {VALUE}", Clan.PlayerClan?.Influence.ToString("0") ?? "0");
        [DataSourceProperty] public string CloseText => Label("{=MP_ElectionClose}Close");
        [DataSourceProperty] public string ConfirmText => Label("{=MP_ElectionConfirm}Confirm");
        [DataSourceProperty] public string AbstainText => Label("{=MP_ElectionAbstain}Abstention");
        [DataSourceProperty]
        public string RelationChangeText
        {
            get
            {
                if (!CanConfirm || !_election.RequiresPlayerVote || _selected == null)
                    return "";

                var player = Clan.PlayerClan;
                var proposed = new ClanVote(player, _selected, 0, _weight);
                var groups = _election.Votes.Where(vote => vote.Voter != player && vote.VoteWeight > 0)
                    .Select(vote => new { Clan = vote.Voter, Delta = SettlementRelationModel.OrdinaryPairDelta(proposed, vote) })
                    .Select(row =>
                    {
                        int before = SettlementRelationshipReader.Read(player.Leader, row.Clan.Leader, player, row.Clan, _election.Decision);
                        return new { row.Clan, Delta = SettlementRelationModel.ClampTarget(before, SettlementRelationModel.ClampDelta(row.Delta)) - before };
                    })
                    .Where(row => row.Delta != 0).GroupBy(row => row.Delta).OrderByDescending(group => group.Key);
                var separator = Label("{=MP_ElectionRelationSeparator}, ");
                return Label("{=MP_ElectionCampRelationEstimate}Estimated ordinary vote relations from final camps; royal ruling and grant rewards are separate.") + "\n\n" + string.Join("\n\n", groups.Select(group =>
                {
                    var heading = group.Key > 0
                        ? "{=MP_ElectionRelationIncrease}Relation improves ({DELTA}):"
                        : "{=MP_ElectionRelationDecrease}Relation drops ({DELTA}):";
                    var text = new TextObject(heading);
                    text.SetTextVariable("DELTA", group.Key.ToString("+0;-0"));
                    var style = group.Key > 0 ? "IncreaseStyle" : "DecreaseStyle";
                    return $"<a style=\"{style}\"><b>{text}</b></a>\n" +
                        string.Join(separator, group.Select(row => row.Clan.Leader.Name.ToString()));
                }));
            }
        }

        [DataSourceProperty] public string Selection => GetSelection();
        [DataSourceProperty] public ImageIdentifierVM WinnerPortrait => _result == null ? null :
            new CharacterImageIdentifierVM(CampaignUIHelper.GetCharacterCode(_result.Recipient.Leader.CharacterObject, false));
        [DataSourceProperty] public ImageIdentifierVM WinnerBanner => _result == null ? null :
            new BannerImageIdentifierVM(_result.Recipient.Banner, true);
        [DataSourceProperty] public MBBindingList<SettlementElectionOptionVM> Options { get; } =
            new MBBindingList<SettlementElectionOptionVM>();

        [DataSourceProperty] public string TitleText => Title;
        [DataSourceProperty] public string DoneText => IsResult ? CloseText : ConfirmText;
        [DataSourceProperty] public bool CanEndDecision => CanConfirm;
        [DataSourceProperty] public string InfluenceCostText
        {
            get
            {
                if (IsResult)
                    return Format("{=MP_ElectionFinalCost}Influence paid: {VALUE}", PlayerCost(_result).ToString());
                if (!_hasSelection || !ShowCandidates)
                    return "";
                if (_election.RequiresPlayerVote)
                {
                    int cost = _coordinator.GetPlayerVoteCost(_election, _selected, _weight);
                    return cost < 0 ? "" : Format("{=MP_ElectionExpectedCost}Expected influence cost: {VALUE}", cost.ToString());
                }
                return _selected != null && _rulingPreviews.TryGetValue(_selected, out var plan) && plan != null
                    ? FormatCost(plan) : "";
            }
        }
        [DataSourceProperty] public int CurrentStageIndex => !IsResult && _election?.RequiresPlayerVote == true ? 0 : 1;
        [DataSourceProperty] public MBBindingList<SettlementElectionOptionVM> DecisionOptionsList => Options;
        [DataSourceProperty] public SettlementElectionInfoVM SettlementInfo { get; private set; }

        internal bool IsSelected(Clan clan) => _hasSelection && clan == _selected;
        internal int SelectedWeight => _weight;
        internal bool IsWinner(Clan clan) => clan != null && _result?.Recipient == clan;
        internal string VoteCost(Clan clan, int weight)
        {
            return _election?.RequiresPlayerVote == true && clan != null && Clan.PlayerClan != null && !IsResult
                ? DisplayVoteQuote(SettlementVoteCostModel.QuoteForCommitment(_election.Decision, Clan.PlayerClan, weight))
                : "";
        }

        /// <summary>Display the real price even when a fixed applicant intent disables this tier; never render the -1 eligibility sentinel.</summary>
        internal static string DisplayVoteQuote(int quote) => quote > 0 ? quote.ToString() : Label("{=MP_ElectionIneligible}Unavailable");

        internal void SelectCard(Clan clan)
        {
            if (IsSelected(clan))
                return;
            if (clan == null || _election?.RequiresPlayerVote != true)
            {
                Select(clan, 0);
                return;
            }
            if (!CanSelect(clan, 1) && !CanSelect(clan, 2) && !CanSelect(clan, 3) && !CanSelect(clan, 4))
                return;
            ApplySelection(clan, _chosenWeights.TryGetValue(clan, out int weight) && CanSelect(clan, weight)
                ? weight : 0);
        }

        public void ExecuteFinalSelection()
        {
            ExecuteConfirm();
        }

        internal event Action Closed;
        internal bool IsAsking { get; private set; }
        private readonly HashSet<SettlementClaimantDecision> _deferred =
            new HashSet<SettlementClaimantDecision>();

        /// <summary>Deferral applies to optional automatic prompts, never to a forced or explicit entry.</summary>
        internal bool IsDeferred(SettlementClaimantDecision decision) =>
            _deferred.Contains(decision) && !decision.NeedsPlayerResolution;

        /// <summary>Confirms entry before any AI votes are calculated.</summary>
        internal void AskToOpen(SettlementClaimantDecision decision)
        {
            if (IsOpen || IsAsking || !CampaignUIHelper.GetMapScreenActionIsEnabledWithReason(out _))
                return;

            IsAsking = true;
            bool forced = decision.NeedsPlayerResolution;
            InformationManager.ShowInquiry(new InquiryData(decision.GetGeneralTitle().ToString(),
                new TextObject(forced ? "{=MP_ElectionForcedPrompt}You must resolve this fief allocation."
                    : "{=MP_ElectionOptionalPrompt}Enter the council vote for this fief?").ToString(),
                true, !forced, GameTexts.FindText("str_ok").ToString(), GameTexts.FindText("str_cancel").ToString(),
                () => { IsAsking = false; if (!Open(decision)) _deferred.Add(decision); },
                () => { IsAsking = false; _deferred.Add(decision); }), false, false);
        }

        /// <summary>Opens a live decision and subscribes to the final result before any player action.</summary>
        internal bool Open(SettlementClaimantDecision decision)
        {
            if (IsOpen)
                return _election.Decision == decision;

            if (IsAsking) return false;
            var coordinator = SettlementAllocationCoordinator.Current;
            if (coordinator == null || !coordinator.CanOpenElection(decision)) return false;
            if (coordinator.IsScheduledKingdomVote(decision))
            {
                FactionCouncilScreen.ShowKingdom(decision);
                return true;
            }
            SettlementElectionResult prepared = null;
            var questions = coordinator.Questions(decision, value => prepared = value).GetEnumerator();
            IsAsking = true;
            bool Advance()
            {
                try
                {
                    if (IsAsking && coordinator == SettlementAllocationCoordinator.Current &&
                        coordinator.CanOpenElection(decision) && questions.MoveNext())
                    {
                        CouncilInquiry.Ask(decision, questions.Current, () => Advance());
                        return true;
                    }
                }
                catch (Exception exception)
                {
                    SettlementAllocationDiagnostics.ElectionFailed(decision, exception);
                    prepared = null;
                }
                questions.Dispose();
                if (!IsAsking) return false;
                IsAsking = false;
                if (coordinator != SettlementAllocationCoordinator.Current) return false;
                return BindPrepared(decision, coordinator, prepared);
            }
            return Advance();
        }

        private bool BindPrepared(SettlementClaimantDecision decision, SettlementAllocationCoordinator coordinator,
            SettlementElectionResult prepared)
        {
            var snapshot = coordinator.OpenElection(decision, prepared);
            if (snapshot == null)
            {
                ShowMessage(new TextObject("{=MP_ElectionUnavailable}This fief vote is not available yet or is no longer valid."));
                return false;
            }

            _coordinator = coordinator;
            _coordinator.ElectionResolved += OnResolved;
            Bind(snapshot);
            if (!snapshot.RequiresPlayerVote && decision.Kingdom.RulingClan != Clan.PlayerClan &&
                !coordinator.TryResolveElection(snapshot))
            {
                CloseInternal();
                ShowMessage(new TextObject("{=MP_ElectionActionFailed}The choice could not be settled. Check eligibility and available influence."));
                return false;
            }
            return true;
        }

        internal void CheckLive()
        {
            if (ShowCandidates && (!_coordinator.CanOpenElection(_election.Decision) || !_coordinator.ValidateOpenSnapshot(_election)))
            {
                CloseInternal();
                ShowMessage(new TextObject("{=MP_ElectionFixedIntentChanged}Voting conditions changed. Reopen the decision to prepare current intentions; no influence has been charged."));
            }
        }

        private void Bind(SettlementElectionResult snapshot)
        {
            _election = snapshot;
            SettlementInfo = new SettlementElectionInfoVM(snapshot.Decision.Settlement);
            _selected = null;
            _weight = 0;
            _hasSelection = false;
            Options.Clear();
            _rulingPreviews.Clear();
            _chosenWeights.Clear();
            if (!snapshot.RequiresPlayerVote)
                foreach (var quote in _coordinator.PreviewPlayerRuling(snapshot))
                    _rulingPreviews.Add(quote.Candidate, quote);

            var candidates = snapshot.RequiresPlayerVote ? snapshot.ClaimantClans :
                SettlementResolutionModel.GetLegalRecipients(snapshot, Clan.PlayerClan);
            foreach (var clan in candidates)
            {
                Options.Add(new SettlementElectionOptionVM(this, snapshot, clan));
            }
            if (snapshot.RequiresPlayerVote)
                Options.Add(new SettlementElectionOptionVM(this, snapshot, null));
            if (snapshot.RequiresPlayerVote && snapshot.PreparedPlayerVote != null)
                ApplySelection(snapshot.PreparedPlayerVote.Target, snapshot.PreparedPlayerVote.VoteWeight);
            RefreshBindings();
        }

        internal bool CanSelect(Clan clan, int weight)
        {
            if (!ShowCandidates)
                return false;

            if (_election.RequiresPlayerVote)
            {
                int cost = _coordinator.GetPlayerVoteCost(_election, clan, weight);
                return cost == 0 || (cost > 0 && Clan.PlayerClan?.Influence >= cost);
            }

            return clan != null && _rulingPreviews.TryGetValue(clan, out var plan) && plan != null &&
                plan.Blocked == null && (plan.TotalCost == 0 || Clan.PlayerClan?.Influence >= plan.TotalCost);
        }

        internal string TierLabel(Clan clan, int weight)
        {
            int cost = _election == null ? -1 : _coordinator.GetPlayerVoteCost(_election, clan, weight);
            if (cost < 0)
                return Label("{=MP_ElectionIneligible}Unavailable");
            var text = new TextObject(CanSelect(clan, weight)
                ? "{=MP_ElectionTier}{COST} influence · {VOTES} votes"
                : "{=MP_ElectionTierFunds}{COST} influence · {VOTES} votes (insufficient)");
            text.SetTextVariable("COST", cost);
            text.SetTextVariable("VOTES", weight);
            return text.ToString();
        }

        internal string CardStatus(SettlementElectionResult election, Clan clan)
        {
            if (clan == null || election.RequiresPlayerVote)
                return "";

            var status = Label(election.ClaimantClans.Count == 0 ? "{=MP_ElectionRulerFallback}Ruler fallback" : System.Linq.Enumerable.Contains(election.ClaimantClans, clan)
                ? "{=MP_ElectionClaimant}Claimant" : "{=MP_ElectionNonClaimant}Did not claim");
            if (System.Linq.Enumerable.Contains(election.HighestVoteClans, clan))
                status += " · " + Label("{=MP_ElectionCouncilChoice}Council choice");

            if (IsResult)
                return status;

            return _rulingPreviews.TryGetValue(clan, out var plan) && plan != null
                ? status + (plan.IsOverride ? "\n" + Label("{=MP_ElectionOverridesCouncil}Overrides council") : "") + "\n" + FormatCost(plan)
                : status + "\n" + Label("{=MP_ElectionIneligible}Unavailable");
        }

        private int PendingManualWeight => _election?.RequiresPlayerVote == true && _election.PreparedPlayerVote == null ? _weight : 0;
        internal int PreviewVotes(Clan clan) => (_election?.GetVoteCount(clan) ?? 0) + (clan == _selected ? PendingManualWeight : 0);
        internal float PreviewRate(Clan clan) => _election == null || _election.TotalVotes + PendingManualWeight == 0
            ? 0 : 100f * PreviewVotes(clan) / (_election.TotalVotes + PendingManualWeight);

        internal void Select(Clan clan, int weight)
        {
            if (!ShowCandidates || !CanSelect(clan, weight) || (weight > 0 && !IsSelected(clan)))
                return;

            if (weight > 0)
                _chosenWeights[clan] = weight;
            ApplySelection(clan, weight);
        }

        private void ApplySelection(Clan clan, int weight)
        {
            _selected = clan;
            _weight = weight;
            _hasSelection = true;
            foreach (var card in Options)
                card.RefreshTally();
            OnPropertyChanged(nameof(Selection));
            OnPropertyChanged(nameof(CanConfirm));
            OnPropertyChanged(nameof(CanEndDecision));
            OnPropertyChanged(nameof(InfluenceCostText));
            OnPropertyChanged(nameof(RelationChangeText));
        }

        public void ExecuteAbstain() => Select(null, 0);

        /// <summary>Commits the selected action once, then changes stage using the coordinator's live snapshot.</summary>
        public void ExecuteConfirm()
        {
            if (!CanConfirm)
                return;

            var decision = _election.Decision;
            if (!_election.RequiresPlayerVote)
            {
                var shown = _rulingPreviews[_selected];
                var current = System.Linq.Enumerable.FirstOrDefault(_coordinator.PreviewPlayerRuling(_election),
                    quote => quote.Candidate == _selected);
                if (current == null || current.Blocked != null || !current.MatchesQuote(shown))
                {
                    var selected = _selected;
                    var updated = _coordinator.OpenElection(decision);
                    if (updated != null)
                    {
                        Bind(updated);
                        if (CanSelect(selected, 0))
                            ApplySelection(selected, 0);
                    }
                    else
                        CloseInternal();
                    ShowMessage(new TextObject("{=MP_ElectionRulingQuoteChanged}Ruling terms have changed. Review the current options and confirm again."));
                    return;
                }
            }

            bool accepted = _election.RequiresPlayerVote
                ? _coordinator.SubmitPlayerVote(_election, _selected, _weight)
                : _coordinator.SubmitPlayerRuling(_election, _rulingPreviews[_selected]);
            if (IsResult)
                return;

            var snapshot = _coordinator.OpenElection(decision);
            if (_coordinator.HasStartedWriting(decision))
                ShowMessage(new TextObject("{=MP_ElectionInterrupted}Settlement stopped after changes began. This decision cannot be replayed."));
            else if (!accepted || snapshot == null)
                ShowMessage(new TextObject("{=MP_ElectionActionFailed}The choice could not be settled. Check eligibility and available influence."));
            if (snapshot != null)
                Bind(snapshot);
            else if (!_coordinator.CanOpenElection(decision))
                CloseInternal();
        }

        private void OnResolved(SettlementResolutionResult result)
        {
            if (result.Election.Decision != _election?.Decision)
                return;
            _result = result;
            _election = result.Election;
            _hasSelection = false;
            _weight = 0;
            if (!System.Linq.Enumerable.Any(Options, card => card.Clan == result.Recipient))
                Options.Add(new SettlementElectionOptionVM(this, _election, result.Recipient));
            foreach (var card in Options)
                card.UpdateElection(result.Election);
            SettlementInfo = new SettlementElectionInfoVM(result.Election.Decision.Settlement);
            RefreshBindings();
        }

        private string GetSelection()
        {
            if (_result != null)
            {
                var text = new TextObject(_result.Recommended != null &&
                    !System.Linq.Enumerable.Contains(_result.Election.HighestVoteClans, _result.Recipient)
                    ? "{=MP_ElectionOverridden}{CLAN} received the fief over the council choice ({RATE}%). You paid {COST} influence."
                    : "{=MP_ElectionAwarded}{CLAN} received the fief ({RATE}% support). You paid {COST} influence.");
                text.SetTextVariable("CLAN", _result.Recipient.Name);
                text.SetTextVariable("RATE", _result.Election.GetSupportRate(_result.Recipient).ToString("0.#"));
                text.SetTextVariable("COST", PlayerCost(_result));
                return text.ToString();
            }
            if (!_hasSelection)
                return "";
            if (_selected == null)
                return AbstainText;
            if (_election.RequiresPlayerVote && _weight == 0)
                return "";
            return _selected.Name + " · " + (_election.RequiresPlayerVote
                ? TierLabel(_selected, _weight) : FormatCost(_rulingPreviews[_selected]));
        }

        private static int PlayerCost(SettlementResolutionResult plan) =>
            Clan.PlayerClan != null && plan.Costs.TryGetValue(Clan.PlayerClan, out var cost) ? cost : 0;

        private static string FormatCost(SettlementRulingEvaluation plan)
        {
            var text = new TextObject("{=MP_ElectionRulingCost}Vote {VOTE} · Ruling {RULING} · Total {TOTAL}");
            long cost = plan.TotalCost;
            text.SetTextVariable("VOTE", plan.PayableOrdinaryCost);
            text.SetTextVariable("RULING", plan.PayableRulingCost);
            text.SetTextVariable("TOTAL", cost.ToString());
            if (plan.IsLowInfluenceFallback)
            {
                var relief = new TextObject("{=MP_ElectionRulingRelief}No full-price choice is affordable. Confirm council settlement only: ordinary listed {ORDINARY}, ruling listed {LISTED}, ordinary relief {ORDINARY_RELIEF}, ruling relief {RELIEF}.");
                relief.SetTextVariable("ORDINARY", plan.ListedOrdinaryCost);
                relief.SetTextVariable("LISTED", plan.ListedRulingCost);
                relief.SetTextVariable("ORDINARY_RELIEF", plan.OrdinaryRelief);
                relief.SetTextVariable("RELIEF", plan.RulingRelief);
                return text + "\n" + relief;
            }
            if (plan.Blocked != null)
                return text + "\n" + Label(plan.Blocked == "KingOverrideDisallowed"
                    ? "{=MP_ElectionKingOverrideBlocked}This decision does not permit overriding the council."
                    : plan.Blocked == "InsufficientInfluence" ? "{=MP_ElectionInsufficientInfluence}Not enough influence."
                    : "{=MP_ElectionUnavailableTerms}Unavailable: permission or influence requirements are not met.");
            var reference = new TextObject("{=MP_ElectionRulingReference}Council baseline {BASELINE}; override increment {INCREMENT} (already included).");
            reference.SetTextVariable("BASELINE", plan.BaselineRulingCost);
            reference.SetTextVariable("INCREMENT", plan.IncrementalOverrideCost);
            return text + "\n" + reference;
        }

        private void RefreshBindings()
        {
            foreach (var property in new[] { nameof(IsOpen), nameof(IsResult), nameof(ShowCandidates), nameof(CanAbstain),
                nameof(CanConfirm), nameof(Title), nameof(SettlementName), nameof(SettlementImageID), nameof(Prosperity),
                nameof(Influence), nameof(Selection), nameof(WinnerPortrait), nameof(WinnerBanner), nameof(TitleText), nameof(DoneText),
                nameof(CanEndDecision), nameof(InfluenceCostText), nameof(RelationChangeText), nameof(CurrentStageIndex), nameof(SettlementInfo) })
                OnPropertyChanged(property);
        }

        /// <summary>Closes the election after the native result presentation finishes.</summary>
        public void ExecuteDone()
        {
            if (IsResult)
                CloseInternal();
        }

        public void ExecuteClose()
        {
            if (IsResult)
                CloseInternal();
        }

        /// <summary>Releases UI subscriptions even when the game destroys or invalidates this view.</summary>
        internal void CloseInternal()
        {
            IsAsking = false;
            if (!IsOpen)
                return;
            _coordinator.ElectionResolved -= OnResolved;
            _coordinator = null;
            _election = null;
            _result = null;
            SettlementInfo = null;
            _selected = null;
            _hasSelection = false;
            Options.Clear();
            _rulingPreviews.Clear();
            _chosenWeights.Clear();
            RefreshBindings();
            Closed?.Invoke();
        }

        internal static string Label(string template) => new TextObject(template).ToString();

        private static string Format(string template, string value)
        {
            var text = new TextObject(template);
            text.SetTextVariable("VALUE", value);
            return text.ToString();
        }

        internal static void ShowMessage(TextObject text)
        {
            if (text != null)
                InformationManager.DisplayMessage(new InformationMessage(text.ToString()));
        }
    }
}
