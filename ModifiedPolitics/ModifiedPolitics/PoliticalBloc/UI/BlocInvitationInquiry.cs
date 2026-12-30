// Weekly bloc invitations. The campaign owns admission and the inquiry only returns a chosen leader.
using System;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ModifiedPolitics.PoliticalBloc.UI
{
    internal static class BlocInvitationInquiry
    {
        /// <summary>Offer all surviving choices together. Dismissal leaves the clan independent.</summary>
        internal static void Show(Kingdom kingdom, BlocTarget[] offers, Func<string, bool> accept)
        {
            var options = offers.Select(t =>
            {
                var leader = kingdom.Clans.First(c => c.StringId == t.Leader);
                var label = leader == kingdom.RulingClan
                    ? new TextObject("{=MP_PBV2_Royal}the royal bloc")
                    : new TextObject("{=MP_BlocNamed}Faction of {CLAN}").SetTextVariable("CLAN", leader.Name);
                var row = new TextObject(t.Invitation ? "{=MP_BlocCoFound}Found a bloc with {CLAN}" :
                    "{=MP_BlocJoinRow}{BLOC} led by {CLAN}").SetTextVariable("CLAN", leader.Name)
                    .SetTextVariable("BLOC", label).ToString();
                return new InquiryElement(t.Leader, row, null, true, row);
            }).ToList();
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                new TextObject("{=MP_BlocOffers}Faction invitations").ToString(),
                new TextObject("{=MP_BlocOfferHelp}Select one invitation to accept or decline them all.").ToString(),
                options, true, 1, 1, new TextObject("{=MP_BlocAccept}Accept invitation").ToString(),
                new TextObject("{=MP_BlocDecline}Decline all").ToString(), selected =>
                {
                    if (selected?.Count == 1 && !accept((string)selected[0].Identifier))
                        InformationManager.DisplayMessage(new InformationMessage(
                            new TextObject("{=MP_BlocExpired}This invitation is no longer available.").ToString()));
                }, null, string.Empty, false), true, false);
        }
    }
}