// Player controls for the current fief council. A prompt returns one precomputed option, never a resource write.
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
    internal static class CouncilInquiry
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

        private static string Label(object choice)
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

        /// <summary>Only public ballots and prices are presented. The bid screen never displays other clans' influence.</summary>
        internal static void Ask(SettlementClaimantDecision d, CouncilPrompt p, Action next)
        {
            string request = p.Question switch
            {
                CouncilQuestion.Ballot => Text("{=MP_CouncilPick}Vote for yourself or abstain. Internal votes affect relations. Influence is spent only in the kingdom vote."),
                CouncilQuestion.Bid => Text("{=MP_CouncilBid}Round {V0}. Ask {V1} for support. At most {V2} denars, including any previous pledge.", p.Round, p.Subject.Name, p.Available),
                CouncilQuestion.Accept => Text("{=MP_CouncilAccept}Round {V0}. Keep your position or select a new ballot. Only offers showing payment earn money. Switching to another clan or withdrawing ends your claim.", p.Round),
                CouncilQuestion.Tie => Text("{=MP_CouncilTie}Select one of the tied leaders. This does not change your own vote."),
                CouncilQuestion.Result => p.Subject == null
                    ? Text("{=MP_CouncilEmpty}No nomination. Your bloc abstains in the kingdom vote.")
                    : Text("{=MP_CouncilResult}Nominee {V0}. Confirm your kingdom ballot. If the nominee withdraws, your bloc abstains.", p.Subject.Name),
                _ => Text("{=MP_CouncilWithdraw}You have been nominated. If you withdraw, your bloc abstains. Internal payments still stand.")
            };
            if (p.Question == CouncilQuestion.Accept && p.Subject != null)
                request = Text("{=MP_CouncilReplyNow}{V0} is asking for your support now. Changing sides cancels your previous agreement. {V1}", p.Subject.Name, request);
            string votes = string.Join(", ", p.PublicVotes.Select(v => v.Target == null
                ? Text("{=MP_CouncilPublicAbstain}{V0} abstains", v.Voter.Name)
                : Text("{=MP_CouncilPublic}{V0} casts {V2} votes for {V1}", v.Voter.Name, v.Target.Name, v.VoteWeight)));
            string bids = string.Join(", ", p.Published.Select(o =>
                Text("{=MP_CouncilPublicOffer}{V0} offers {V1} {V2}", o.From.Name, o.To.Name, Payment(o))));
            string prompt = string.Join("\n", new[] { request, votes, bids }.Where(s => s.Length != 0));
            var options = p.Options.Select((choice, index) =>
                new InquiryElement(index, p.Question == CouncilQuestion.Accept && choice is ClanVote v && v.Target == null
                    ? Text("{=MP_CouncilDropClaim}Withdraw my claim and abstain") : Label(choice), null, true, request)).ToList();
            bool answered = false;
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                Text("{=MP_CouncilTitle}Bloc council, {V0}", d.Settlement.Name), prompt,
                options, false, 1, 1, Text("{=MP_ElectionConfirm}Confirm"), "", selected =>
                {
                    if (answered || selected == null || selected.Count != 1) return;
                    answered = true;
                    p.Index = (int)selected[0].Identifier;
                    next();
                }, null, string.Empty, false), true, false);
        }
    }
}
