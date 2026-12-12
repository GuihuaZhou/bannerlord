// Candidate card bindings. The parent view model owns temporary selection.
using System;
using System.Linq;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Library;

namespace ModifiedPolitics.SettlementAllocation.Presentation
{
    public sealed class SettlementElectionOptionVM : ViewModel
    {
        private readonly SettlementElectionVM _owner;
        private SettlementElectionResult _election;

        internal SettlementElectionOptionVM(SettlementElectionVM owner, SettlementElectionResult election, Clan clan)
        {
            _owner = owner;
            Clan = clan;
            Sponsor = new HeroVM(clan?.Leader, false);
            if (clan == null)
            {
                UpdateElection(election);
                return;
            }
            Portrait = new CharacterImageIdentifierVM(CampaignUIHelper.GetCharacterCode(clan.Leader.CharacterObject, false));
            Banner = new BannerImageIdentifierVM(clan.Banner, true);
            UpdateElection(election);
        }

        /// <summary>Refreshes the existing card from the authoritative vote snapshot.</summary>
        internal void UpdateElection(SettlementElectionResult election)
        {
            _election = election;
            Supporters.Clear();
            var voters = election.DisplayVotes.Where(vote => Clan != null && vote.Target == Clan && vote.VoteWeight > 0).ToArray();
            foreach (var vote in voters)
            {
                if (vote.Voter == Clan)
                    continue;
                Supporters.Add(new SettlementElectionSupporterVM(vote.Voter.Leader, vote.VoteWeight, vote.Influence));
            }
            SponsorWeightImagePath = SettlementElectionSupporterVM.WeightImage(
                voters.FirstOrDefault(vote => vote.Voter == Clan)?.VoteWeight ?? 0);
            SupporterNames = string.Join(", ", voters.Select(vote => vote.Voter.Name.ToString()));
            OnPropertyChanged(nameof(SponsorWeightImagePath));
            OnPropertyChanged(nameof(SponsorVoteWeight));
            OnPropertyChanged(nameof(SupporterNames));
            OnPropertyChanged(nameof(Description));
            OnPropertyChanged(nameof(InitialPercentage));
            RefreshTally();
        }

        internal Clan Clan { get; }
        [DataSourceProperty] public string Name => Clan?.Name.ToString() ?? _owner.AbstainText;
        [DataSourceProperty] public ImageIdentifierVM Portrait { get; }
        [DataSourceProperty] public ImageIdentifierVM Banner { get; }
        [DataSourceProperty] public MBBindingList<SettlementElectionSupporterVM> Supporters { get; } = new MBBindingList<SettlementElectionSupporterVM>();
        [DataSourceProperty] public string SupporterNames { get; private set; }
        [DataSourceProperty] public string SponsorWeightImagePath { get; private set; }
        [DataSourceProperty] public string Tally => $"{_owner.PreviewVotes(Clan)} / {_owner.PreviewRate(Clan):0.#}%";
        [DataSourceProperty] public string Status => _owner.CardStatus(_election, Clan);
        [DataSourceProperty] public bool IsVoting => _election.RequiresPlayerVote;
        [DataSourceProperty] public bool IsRuling => !IsVoting;
        [DataSourceProperty] public string Light => _owner.TierLabel(Clan, 1);
        [DataSourceProperty] public string Strong => _owner.TierLabel(Clan, 2);
        [DataSourceProperty] public string Fourth => _owner.VoteCost(Clan, 4);
        [DataSourceProperty] public bool CanFourth => _owner.CanSelect(Clan, 4);
        [DataSourceProperty] public bool SelectedFourth => IsSelected && _owner.SelectedWeight == 4;
        [DataSourceProperty] public string SponsorVoteWeight => (_election.DisplayVotes.FirstOrDefault(vote => vote.Voter == Clan && vote.Target == Clan)?.VoteWeight ?? 0).ToString();
        public void ExecuteFourth() => _owner.Select(Clan, 4);
        [DataSourceProperty] public string Full => _owner.TierLabel(Clan, 3);
        [DataSourceProperty] public bool CanLight => _owner.CanSelect(Clan, 1);
        [DataSourceProperty] public bool CanStrong => _owner.CanSelect(Clan, 2);
        [DataSourceProperty] public bool CanFull => _owner.CanSelect(Clan, 3);
        [DataSourceProperty] public bool CanAward => _owner.CanSelect(Clan, 0);
        [DataSourceProperty] public string Award => SettlementElectionVM.Label("{=MP_ElectionSelectRecipient}Select recipient");

        public void ExecuteLight() => _owner.Select(Clan, 1);
        public void ExecuteStrong() => _owner.Select(Clan, 2);
        public void ExecuteFull() => _owner.Select(Clan, 3);
        public void ExecuteAward() => _owner.Select(Clan, 0);

        [DataSourceProperty] public HeroVM Sponsor { get; }
        [DataSourceProperty] public string Description => Clan == null
            ? GameTexts.FindText("str_kingdom_decision_abstain_desc").ToString()
            : new SettlementClaimantDecision.ClanAsDecisionOutcome(Clan).GetDecisionDescription().ToString() +
                (string.IsNullOrEmpty(Status) ? "" : "\n" + Status);
        [DataSourceProperty] public bool IsSelected => _owner.IsSelected(Clan);
        [DataSourceProperty] public bool CanBeChosen => _owner.ShowCandidates && (IsVoting && Clan != null
            ? CanLight || CanStrong || CanFull || CanFourth : CanAward);
        [DataSourceProperty] public bool IsOptionForAbstain => Clan == null;
        [DataSourceProperty] public bool HasSponsor => Clan != null;
        [DataSourceProperty] public bool IsPlayerSupporter => IsVoting && _owner.ShowCandidates && Clan != null;
        [DataSourceProperty] public bool ShowStrength => IsVoting && IsSelected && Clan != null && _owner.ShowCandidates;
        [DataSourceProperty] public bool IsKingsOutcome => _owner.IsWinner(Clan);
        [DataSourceProperty] public bool IsSupportOption1Enabled => CanLight;
        [DataSourceProperty] public bool IsSupportOption2Enabled => CanStrong;
        [DataSourceProperty] public bool IsSupportOption3Enabled => CanFull;
        [DataSourceProperty] public string SupportOption1Text => _owner.VoteCost(Clan, 1);
        [DataSourceProperty] public string SupportOption2Text => _owner.VoteCost(Clan, 2);
        [DataSourceProperty] public string SupportOption3Text => _owner.VoteCost(Clan, 3);
        [DataSourceProperty] public MBBindingList<SettlementElectionSupporterVM> SupportersOfThisOption => Supporters;
        [DataSourceProperty] public int WinPercentage => Clan == null ? 0 : (int)_owner.PreviewRate(Clan);
        [DataSourceProperty] public int InitialPercentage => Clan == null ? 0 : (int)_election.GetSupportRate(Clan);
        [DataSourceProperty] public string WinPercentageStr => Clan == null ? "" : $"{_owner.PreviewRate(Clan):0.#}%";

        [DataSourceProperty] public string CardBrush => IsOptionForAbstain ? "Kingdom.Voter.Abstain.Tuple" : "Kingdom.Voter.Tuple";
        /// <summary>Native OnLateUpdate switches on enum values 2/3/4, not zero-based indices; fourth tier uses its own button.</summary>
        [DataSourceProperty] public int CurrentSupportWeightIndex => IsSelected && _owner.SelectedWeight >= 1 && _owner.SelectedWeight <= 3
            ? (int)SettlementVoteTierModel.ToNativeCompatibilityWeight(_owner.SelectedWeight) : -1;
        [DataSourceProperty] public bool SelectedLight => IsSelected && _owner.SelectedWeight == 1;
        [DataSourceProperty] public bool SelectedStrong => IsSelected && _owner.SelectedWeight == 2;
        [DataSourceProperty] public bool SelectedFull => IsSelected && _owner.SelectedWeight == 3;

        public void ExecuteSelection() => _owner.SelectCard(Clan);

        internal void RefreshTally()
        {
            OnPropertyChanged(nameof(IsSelected));
            OnPropertyChanged(nameof(IsKingsOutcome));
            OnPropertyChanged(nameof(CanBeChosen));
            OnPropertyChanged(nameof(CurrentSupportWeightIndex));
            OnPropertyChanged(nameof(SelectedLight));
            OnPropertyChanged(nameof(SelectedStrong));
            OnPropertyChanged(nameof(SelectedFull));
            OnPropertyChanged(nameof(SelectedFourth));
            OnPropertyChanged(nameof(ShowStrength));
            OnPropertyChanged(nameof(IsPlayerSupporter));
            OnPropertyChanged(nameof(WinPercentage));
            OnPropertyChanged(nameof(WinPercentageStr));
        }
    }
}
