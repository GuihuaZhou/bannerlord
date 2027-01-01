// Independent faction choice labels copied from meeting prompts. No popup or business mutations.
using System;
using System.Linq;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ModifiedPolitics.SettlementAllocation.Presentation
{
    internal static class FactionCouncilChoiceText
    {
        private static string Text(string template, params object[] args)
        {
            var value = new TextObject(template);
            for (int i = 0; i < args.Length; i++) value.SetTextVariable("V" + i, args[i]?.ToString() ?? "");
            return value.ToString();
        }

        private static string Payment(CouncilOffer o) => o.Periodic
            ? Text("{=MP_CouncilCredit}{V0} in three weekly payments", o.Amount)
            : Text("{=MP_CouncilCash}{V0} now", o.Amount);

        private static string Ballot(ClanVote v) => v.Target == null ? Text("{=MP_ElectionAbstain}Abstention") :
            Text("{=MP_CouncilVote}{V0}, {V1} votes, {V2} influence", v.Target.Name, v.VoteWeight, v.Influence);

        internal static string Label(object choice)
        {
            if (choice == null) return Text("{=MP_CouncilPass}Keep current position");
            if (choice is ClanVote vote) return Ballot(vote);
            if (choice is Clan clan) return clan.Name.ToString();
            if (choice is CouncilOffer offer) return Payment(offer);
            if (choice is bool withdraw) return withdraw ? Text("{=MP_CouncilDecline}Withdraw the nomination")
                : Text("{=MP_CouncilRun}Stand in the kingdom election");
            var pair = ((CouncilOffer, ClanVote))choice;
            return Text("{=MP_CouncilDeal}{V0}, receive {V1}", Ballot(pair.Item2), Payment(pair.Item1));
        }

    }
}
