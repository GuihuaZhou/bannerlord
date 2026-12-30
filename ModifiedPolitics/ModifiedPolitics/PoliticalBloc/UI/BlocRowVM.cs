// Display a single faction or the independent group. Voice comes from the shared weight model.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ModifiedPolitics.PoliticalBloc.UI
{
    public sealed class BlocRowVM : ViewModel
    {
        private readonly Action<BlocRowVM> _select;
        private readonly bool _ownBloc;
        private readonly Clan _chair;
        [DataSourceProperty] public string BlocActionText { get; } = string.Empty;
        internal string Key { get; }
        [DataSourceProperty] public bool IsSelected { get; private set; }
        [DataSourceProperty] public string Name { get; }
        [DataSourceProperty] public string Chair { get; }
        [DataSourceProperty] public string Heading { get; }
        [DataSourceProperty] public string Summary { get; }
        [DataSourceProperty] public string MembersTitle => new TextObject("{=MP_BlocMembers}Members").ToString();
        [DataSourceProperty] public HeroVM Portrait { get; }
        [DataSourceProperty] public BannerImageIdentifierVM Banner { get; }
        [DataSourceProperty] public bool HasChair => Key != null;
        [DataSourceProperty] public bool HasPortrait => Portrait != null;
        [DataSourceProperty] public MBBindingList<BlocMemberVM> Members { get; } = new MBBindingList<BlocMemberVM>();

        /// <summary>Use normalized intra-faction weights for member descriptions.</summary>
        internal BlocRowVM(Kingdom kingdom, Clan chair, Clan[] clans, Dictionary<Clan, double> power,
            Action<BlocRowVM> select, Action<Clan> openContact)
        {
            _select = select;
            Key = chair?.StringId;
            Banner = new BannerImageIdentifierVM(chair == null ? kingdom.Banner : chair.Banner, true);
            if (chair == null)
            {
                Name = new TextObject("{=MP_BlocFree}Independent clans").ToString();
                Chair = string.Empty;
                Heading = Name;
                Summary = new TextObject("{=MP_BlocFreeInfo}These clans do not belong to any faction.").ToString();
                foreach (var clan in clans.OrderBy(c => c.Name.ToString()))
                    Members.Add(new BlocMemberVM(clan, null, openContact));
                return;
            }

            _chair = chair;
            _ownBloc = clans.Contains(Clan.PlayerClan);
            BlocActionText = new TextObject(_ownBloc ? "{=MP_BlocAffairs}Faction affairs"
                : "{=MP_BlocTalk}Negotiate with faction").ToString();
            bool royal = chair == chair.Kingdom.RulingClan;
            Name = royal ? new TextObject("{=MP_PBV2_Royal}the royal bloc").ToString()
                : new TextObject("{=MP_BlocNamed}Faction of {CLAN}").SetTextVariable("CLAN", chair.Name).ToString();
            var hero = chair.Leader;
            if (hero?.CharacterObject != null) Portrait = new HeroVM(hero, true);
            Chair = new TextObject("{=MP_BlocChair}Leading clan: {CLAN}").SetTextVariable("CLAN", chair.Name).ToString();
            Heading = new TextObject("{=MP_BlocPlatform}Political positions").ToString();
            Summary = new TextObject("{=MP_BlocNoPlatform}No political positions are available.").ToString();
            var weights = BlocMemberWeightModel.GetMemberWeights(
                clans.ToDictionary(c => c.StringId, c => power[c]), Key, royal);
            foreach (var clan in clans.Where(c => c != chair).OrderByDescending(c => weights[c.StringId]))
                Members.Add(new BlocMemberVM(clan, weights[clan.StringId]));
        }

        /// <summary>Route the click to this screen's selection owner.</summary>
        public void ExecuteSelect() => _select(this);

        /// <summary>All members, including the chair, use the same internal affairs entry.</summary>
        public void ExecuteBlocAction()
        {
            if (_chair == null) return;
            var message = new TextObject(_ownBloc
                ? "{=MP_BlocAffairsInfo}{NAME} has no actions available from this panel yet."
                : "{=MP_BlocTalkInfo}You are approaching {NAME}, represented by {CLAN}. No proposals are available here yet.")
                .SetTextVariable("NAME", Name).SetTextVariable("CLAN", _chair.Name);
            BlocInquiry.Show(BlocActionText, message, _chair.Leader);
        }

        /// <summary>Update only the list button state.</summary>
        internal void SetHighlight(bool selected)
        {
            IsSelected = selected;
            OnPropertyChangedWithValue(selected, nameof(IsSelected));
        }
    }

    public sealed class BlocMemberVM : ViewModel
    {
        private readonly Clan _clan;
        private readonly Action<Clan> _openContact;
        [DataSourceProperty] public HeroVM LeaderVisual { get; }
        [DataSourceProperty] public bool HasLeader => LeaderVisual != null;
        [DataSourceProperty] public bool CanNegotiate => _clan != Clan.PlayerClan;
        [DataSourceProperty] public string NegotiateText => new TextObject("{=MP_BlocNegotiate}Negotiate").ToString();
        [DataSourceProperty] public string Name { get; }
        [DataSourceProperty] public string Voice { get; }
        /// <summary>Display thresholds only. Independent clans have no shared vote.</summary>
        internal BlocMemberVM(Clan clan, double? weight, Action<Clan> openContact = null)
        {
            _clan = clan;
            _openContact = openContact;
            Name = clan.Name.ToString();
            if (clan.Leader?.CharacterObject != null) LeaderVisual = new HeroVM(clan.Leader, true);
            Voice = !weight.HasValue ? string.Empty : new TextObject(
                weight >= .35 ? "{=MP_BlocVoice5}Decisive" :
                weight >= .25 ? "{=MP_BlocVoice4}Substantial" :
                weight >= .15 ? "{=MP_BlocVoice3}Moderate" :
                weight >= .05 ? "{=MP_BlocVoice2}Limited" : "{=MP_BlocVoice1}Marginal").ToString();
        }

        /// <summary>Portrait and name both identify the clan, even after succession.</summary>
        public void ExecuteClanLink() => Campaign.Current.EncyclopediaManager.GoToLink(_clan.EncyclopediaLink);

        /// <summary>Use the native hero tooltip while keeping the link clan-specific.</summary>
        public void ExecuteLeaderHint() => LeaderVisual?.ExecuteBeginHint();
        /// <summary>Clear the native hero tooltip when leaving the portrait.</summary>
        public void ExecuteEndLeaderHint() => LeaderVisual?.ExecuteEndHint();

        /// <summary>Address just this clan even if its leader also represents a faction.</summary>
        public void ExecuteNegotiate()
        {
            if (!CanNegotiate) return;
            if (_openContact != null) { _openContact(_clan); return; }
            var message = new TextObject("{=MP_BlocClanInfo}You are approaching {CLAN} directly. No proposals are available here yet.")
                .SetTextVariable("CLAN", _clan.Name);
            BlocInquiry.Show(new TextObject("{=MP_BlocClanTalk}Clan negotiations").ToString(), message, _clan.Leader);
        }
    }
}
