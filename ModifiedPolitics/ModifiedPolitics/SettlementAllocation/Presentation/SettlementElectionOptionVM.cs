// Candidate card bindings. The parent view model owns temporary selection.
using System;
using System.Linq;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Models;
using TaleWorlds.CampaignSystem;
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
        private readonly SettlementElectionResult _election;

        internal SettlementElectionOptionVM(SettlementElectionVM owner, SettlementElectionResult election, Clan clan)
        {
            _owner = owner;
            _election = election;
            Clan = clan;
            Portrait = new CharacterImageIdentifierVM(CampaignUIHelper.GetCharacterCode(clan.Leader.CharacterObject, false));
            Banner = new BannerImageIdentifierVM(clan.Banner, true);
            var voters = election.Votes.Where(vote => vote.Target == clan && vote.VoteWeight > 0).ToArray();
            foreach (var vote in voters)
                Supporters.Add(new DecisionSupporterVM(vote.Voter.Leader.Name, "", vote.Voter,
                    SettlementResolutionModel.Weight(vote.VoteWeight)));
            SupporterNames = string.Join(", ", voters.Select(vote => vote.Voter.Name.ToString()));
        }

        internal Clan Clan { get; }
        [DataSourceProperty] public string Name => Clan.Name.ToString();
        [DataSourceProperty] public ImageIdentifierVM Portrait { get; }
        [DataSourceProperty] public ImageIdentifierVM Banner { get; }
        [DataSourceProperty] public MBBindingList<DecisionSupporterVM> Supporters { get; } = new MBBindingList<DecisionSupporterVM>();
        [DataSourceProperty] public string SupporterNames { get; }
        [DataSourceProperty] public string Tally => $"{_owner.PreviewVotes(Clan)} / {_owner.PreviewRate(Clan):0.#}%";
        [DataSourceProperty] public string Status => _owner.CardStatus(_election, Clan);
        [DataSourceProperty] public bool IsVoting => _election.RequiresPlayerVote;
        [DataSourceProperty] public bool IsRuling => !IsVoting;
        [DataSourceProperty] public string Light => _owner.TierLabel(Clan, 1);
        [DataSourceProperty] public string Strong => _owner.TierLabel(Clan, 2);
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

        internal void RefreshTally() => OnPropertyChanged(nameof(Tally));
    }
}
