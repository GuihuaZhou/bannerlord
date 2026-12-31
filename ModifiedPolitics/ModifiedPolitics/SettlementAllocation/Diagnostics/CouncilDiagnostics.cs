// A confirmed fief meeting owns one ordered Debug block. The trace is transient and reads only
// recorded decisions. Only payments due on later days need their own settlement context.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Diagnostics;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.Tool;
using ModifiedPolitics.Utils;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Localization;
using TaleWorlds.CampaignSystem.Settlements;
using ModifiedPolitics.SettlementAllocation.Models;

namespace ModifiedPolitics.SettlementAllocation.Diagnostics
{
    internal static class CouncilDiagnostics
    {
        private static bool Visible(Kingdom kingdom) => PoliticalBlocDiagnostics.Visible(kingdom);

        private static bool Enabled => ModLogger.CanWriteToFile(LogLevel.Debug);
        private static bool Details => Enabled && Settings.Instance?.LogFiefCouncilDetails == true;

        /// <summary>Skip the trace entirely outside the logging scope, including the allocation of private scores.</summary>
        internal static CouncilTrace Begin(Kingdom kingdom) => Details && Visible(kingdom)
            ? new CouncilTrace { Calculations = true } : null;

        private static string T(string template, params object[] args)
        {
            var text = new TextObject(template);
            for (int index = 0; index < args.Length; index++)
                text.SetTextVariable("V" + index, args[index]?.ToString() ?? "");
            return text.ToString();
        }

        // The category belongs to every file line. Only the first line carries the meeting context.
        private static void Write(string message) =>
            ModLogger.FileDebug(T("{=MP_CouncilLine}[Council] {V0}", message));

        private static string Sentences<TItem>(IEnumerable<TItem> source, Func<TItem, string> render) =>
            string.Join(T("{=MP_CouncilSeparator}. "), source.Select(render));

        private static string Ballot(ClanVote vote)
        {
            if (vote.Target == null) return T("{=MP_CouncilBlank}{V0} abstained", vote.Voter.Name);
            return vote.Target == vote.Voter
                ? T("{=MP_CouncilSelf}{V0} voted for itself with {V1} votes ({V2} influence)", vote.Voter.Name, vote.VoteWeight, vote.Influence)
                : T("{=MP_CouncilBallot}{V0} cast {V2} votes for {V1} ({V3} influence)", vote.Voter.Name, vote.Target.Name, vote.VoteWeight, vote.Influence);
        }

        /// <summary>One bounded diagnostic per submitted package, including the reason for a failed quote.</summary>
        internal static void Package(Clan target, SettlementClaimantDecision[] decisions, int[] prices,
            long minimum, int gift, Services.FiefDealResult result)
        {
            if (!Enabled || !Visible(target.Kingdom)) return;
            string sites = string.Join(", ", decisions.Select((d, i) =>
                $"{d.Settlement.Name}={(prices[i] < 0 ? "unavailable" : prices[i].ToString())}"));
            Write($"{target.Name} in {target.Kingdom.Name} support quote: {sites}; " +
                $"result={result} minimum={(result == Services.FiefDealResult.Impossible ? "unavailable" : minimum.ToString())} gift={gift}");
        }

        /// <summary>Log actual balances separately from the minimum quote. No transfers are initiated here.</summary>
        internal static void Paid(Clan target, Hero payer, Hero recipient, int before, int received, int gift)
        {
            if (!Enabled || !Visible(target.Kingdom)) return;
            Write($"{payer.Name} paid {recipient.Name} ({target.Name}) for fief support. " +
                $"gift={gift} payer={before}->{payer.Gold} recipient={received}->{recipient.Gold} refundOnCancellation=false");
        }

        /// <summary>One stage transition per issue or faction, filtered by the shared kingdom scope.</summary>
        internal static void Stage(SettlementClaimantDecision decision, string stage, Clan chair = null)
        {
            if (!Enabled || !Visible(decision.Kingdom)) return;
            Write($"{decision.Settlement.Name} in {decision.Kingdom.Name} stage={stage} chair={chair?.Name}");
        }

        private static string Terms(CouncilOffer offer) => T(offer.Periodic
            ? "{=MP_CouncilScheduled}{V0} denars in three weekly payments"
            : "{=MP_CouncilDirect}{V0} denars immediately", offer.Amount);

        /// <summary>Called once after normal entry. Reopening an election or reloading a session bypasses this method.</summary>
        internal static void Meetings(SettlementElectionResult election)
        {
            var d = election.Decision;
            if (!Details || !Visible(d.Kingdom)) return;
            foreach (var m in election.Councils)
            {
                string context = T(m.Chair == election.PreparedRuler
                    ? "{=MP_CouncilRoyal}{V0} is allocating {V1}. {V2} chaired the royal bloc meeting. "
                    : "{=MP_CouncilContext}{V0} is allocating {V1}. {V2} chaired the bloc meeting. ",
                    d.Kingdom.Name, d.Settlement.Name, m.Chair.Name);
                if (m.Trace == null) continue;
                if (m.Trace.Initial != null)
                {
                    Rounds(context, m);
                    context = "";
                }
                if (m.Nominee == null)
                {
                    Write(context + T(m.Applicants.Length == 0
                        ? "{=MP_CouncilNobody}No applicants remain. The bloc abstains."
                        : "{=MP_CouncilNoVotes}No valid votes. The bloc made no nomination."));
                    continue;
                }

                int winner = m.Votes.Where(v => v.Target == m.Nominee).Sum(v => v.VoteWeight);
                string reason = m.Applicants.Length == 1
                    ? T(m.Rounds == 0 ? "{=MP_CouncilSoleStart}Only one clan applied. No bargaining was needed. "
                        : "{=MP_CouncilSoleEnd}Bargaining stopped in round {V0} with one applicant remaining. ", m.Rounds)
                    : T(m.Stable && m.Rounds < CouncilNegotiationModel.MaxRounds
                    ? "{=MP_CouncilStable}Round {V0} ended without changes and no further rank cuts were possible. "
                    : "{=MP_CouncilLimit}Bargaining ended at the limit of {V0} rounds. ", m.Rounds);
                string decision = m.Applicants.Length == 1
                    ? T("{=MP_CouncilSoleName}{V0} was nominated with {V1} votes. ", m.Nominee.Name, winner)
                    : m.Tied
                    ? T("{=MP_CouncilTiebreak}The lead was tied on {V1} votes. The chair selected {V0}. ", m.Nominee.Name, winner)
                    : winner == 0
                        ? T("{=MP_CouncilLandless}The landless applicant {V0} remains eligible despite having no votes. ", m.Nominee.Name)
                        : T("{=MP_CouncilWinner}{V0} won the nomination with {V1} of {V2} votes. ",
                            m.Nominee.Name, winner, m.Votes.Sum(v => v.VoteWeight));
                var members = new HashSet<Clan>(m.Votes.Select(v => v.Voter));
                var final = election.DisplayVotes.Where(v => members.Contains(v.Voter) && v.Target == m.Nominee).ToArray();
                int abstained = members.Count - final.Length;
                int carried = final.Sum(v => v.VoteWeight);
                string transfer = m.Withdrawn
                    ? T("{=MP_CouncilAbandoned}{V0} withdrew. All members abstained in the kingdom vote. ", m.Nominee.Name)
                    : carried == 0
                        ? T("{=MP_CouncilZero}The nomination stands, but all {V0} clans abstain in the kingdom vote. ", abstained)
                    : abstained == 0
                        ? T("{=MP_CouncilUnited}All members supported the nominee with {V0} kingdom votes. ", carried)
                        : T("{=MP_CouncilCarried}The bloc brought {V0} votes to the kingdom vote. {V1} clans abstained. ",
                            carried, abstained);
                long total = m.Agreements.Sum(a => (long)a.Amount);
                long deferred = m.Agreements.Where(a => a.Periodic).Sum(a => (long)a.Amount);
                string deals = total == 0 ? "" : deferred == 0
                    ? T("{=MP_CouncilImmediate}The {V0} agreements call for {V1} denars in immediate payments.", m.Agreements.Length, total)
                    : T("{=MP_CouncilContracts}The {V0} final agreements total {V1} denars, including {V2} in instalments.",
                        m.Agreements.Length, total, deferred);
                Write(context + reason + decision + transfer + deals);
                if (m.Agreements.Length > 0)
                    Write(T("{=MP_CouncilFinal}Final obligations. {V0}.",
                        Sentences(m.Agreements, a => T("{=MP_CouncilPromise}{V0} owes {V1} {V2}", a.From.Name, a.To.Name, Terms(a)))));
            }
        }

        private static void Rounds(string context, FiefCouncil m)
        {
            var trace = m.Trace;
            bool calculations = trace.Calculations;
            Write(context + T("{=MP_CouncilInitial}Initial ballots were {V0}.",
                Sentences(trace.Initial, Ballot)) + T("{=MP_CouncilSettings}Base offer chance is {V0} percent. The budget may use up to {V1} percent of funds. ", CouncilNegotiationModel.BaseChance, CouncilNegotiationModel.BudgetShare));
            if (calculations)
                Write(T("{=MP_CouncilFunds}Bargaining limits were {V0}.",
                    Sentences(trace.Budgets, pair => T("{=MP_CouncilBudget}{V0} willingness {V1}, claim cap {V2}, funds {V3}, wealth cap {V4}, budget {V5} denars",
                        pair.Key.Name, trace.Willingness[pair.Key].ToString("0.##"),
                        SettlementInterestModel.ClaimCap(trace.Willingness[pair.Key]).ToString("0.##"),
                        trace.Wealth[pair.Key], CouncilNegotiationModel.WealthCap(trace.Wealth[pair.Key]), pair.Value))));
            foreach (var r in trace.Rounds)
                foreach (string line in RoundLines(r)) Write(line);
        }

        /// <summary>Read every recorded action in execution order, including attempts that produced no offer.</summary>
        private static IEnumerable<string> RoundLines(CouncilRoundTrace round)
        {
            int index = 0;
            foreach (var a in round.Actions)
            {
                var voter = a.Before.Voter;
                string message = T("{=MP_CouncilStep}Round {V0}, decision {V1}. ", round.Round, ++index);
                if (a.Skip != CouncilBidSkip.None)
                {
                    yield return message + SkippedOffer(a);
                    continue;
                }
                if (a.Elimination is SettlementVoteProjection rank)
                    message += rank.Rank >= 5
                        ? T("{=MP_CouncilOutsideRank}{V0} withdrew with {V1} votes, ranking fifth or lower. Only the first four ranks qualify. ", voter.Name, rank.Votes)
                        : T("{=MP_CouncilCut}{V0} withdrew with {V1} votes at rank {V2}. The gap was {V3} votes. {V4} ",
                        voter.Name, rank.Votes, rank.Rank, rank.Gap, rank.Limit < 0
                            ? T("{=MP_CouncilRankLimit}Only the first four ranks qualify.")
                            : T("{=MP_CouncilGapLimit}The allowed gap was {V0}.", rank.Limit));
                else
                {
                    if (a.Offer != null)
                    {
                        message += T("{=MP_CouncilPrice}{V0} offered {V1} {V2} for support. ", a.Offer.From.Name, voter.Name, Terms(a.Offer));
                        message += T("{=MP_CouncilDecision}{V0} {V1}. ", voter.Name, T(Response(a.Bid), a.Offer.From.Name));
                    }
                    if (a.Offer == null && a.Before == a.After)
                        message += a.After.Target == null
                            ? T("{=MP_CouncilStillBlank}{V0} continued to abstain. ", voter.Name)
                            : T("{=MP_CouncilKeepSelf}{V0} kept {V1} self votes for {V2} influence. ", voter.Name, a.After.VoteWeight, a.After.Influence);
                    if (a.Withdrew) message += T("{=MP_CouncilLeft}{V0} withdrew its claim. ", voter.Name);
                    if (a.After != a.Before)
                        message += a.After.Target != null && a.Bid?.Accepted != true
                            ? T("{=MP_CouncilFree}{V0} voluntarily backed {V1} with {V2} votes for {V3} influence without payment. ",
                                voter.Name, a.After.Target.Name, a.After.VoteWeight, a.After.Influence)
                            : Ballot(a.After) + T("{=MP_CouncilEnd}.");
                    if (a.SelfNet.HasValue && a.Bid?.Value == null)
                        message += T("{=MP_CouncilNet}The net value of retaining the claim was {V0}. ", a.SelfNet.Value.ToString("0.###"));
                }
                if (a.Replaced != null)
                    message += T("{=MP_CouncilReleased}{V0} released the previous commitment of {V1} denars. ",
                        a.Replaced.From.Name, a.Replaced.Amount);
                if (a.CancelledOffers?.Length > 0)
                    message += Sentences(a.CancelledOffers, o => T("{=MP_CouncilCancelledParty}The commitment to pay {V0} {V1} was cancelled", o.To.Name, Terms(o))) + T("{=MP_CouncilEnd}.");
                if (a.Supporters?.Length > 0)
                    message += T("{=MP_CouncilRevokedNames}{V0} withdrew their support and abstained. ", SettlementLogText.Join(a.Supporters.Select(c => c.Name.ToString())));
                if (a.Alternatives != null)
                    foreach (var option in a.Alternatives)
                        message += Alternative(option.Candidate, option.Support);
                if (a.Bid != null) message += Calculation(a.Offer, a.Bid);
                yield return message;
            }
        }

        /// <summary>Explain the actual branch taken without calling the pricing model again.</summary>
        private static string SkippedOffer(CouncilActionTrace action)
        {
            var b = action.Bid;
            string reason = action.Skip switch
            {
                CouncilBidSkip.Budget => T("{=MP_CouncilEmptyBudget}No uncommitted funds remained."),
                CouncilBidSkip.Backed => T("{=MP_CouncilHasSupport}The clan already supported the bidder and had no competing pledge."),
                CouncilBidSkip.Manual => T("{=MP_CouncilManualPass}The player declined to bid."),
                CouncilBidSkip.Probability => T("{=MP_CouncilMiss}The roll had to be lower than the offer threshold. "),
                _ => T("{=MP_CouncilBelowPledge}The proposed amount of {V0} denars did not exceed the existing commitment of {V1}.", action.Proposed, b.Reserved)
            };
            return T("{=MP_CouncilNoOffer}{V0} made no offer to {V1}. Uncommitted budget was {V2} denars. ", action.Bidder.Name, action.Before.Voter.Name, b.Available)
                + reason + Pricing(b);
        }

        private static string Alternative(Clan candidate, SettlementSupport support)
        {
            string result = support.Failure switch
            {
                SupportFailure.NoInfluence => T("{=MP_CouncilFreeEmpty}No influence was available."),
                SupportFailure.LowInterest => T("{=MP_CouncilFreeLow}The investment limit was below the minimum for one vote."),
                SupportFailure.Unaffordable => T("{=MP_CouncilFreePoor}One vote would cost {V0} influence, exceeding available influence.", support.Price),
                SupportFailure.InvalidQuote => T("{=MP_CouncilFreeInvalid}The vote cost was unavailable."),
                _ => T("{=MP_CouncilFreeValue}{V0} votes would cost {V1} influence for a net score of {V2}.", support.Weight, support.Price, support.Utility.ToString("0.######"))
            };
            return T("{=MP_CouncilAlternative}Voluntary support for {V0} had benefit {V1} and an investment limit of {V2}. {V3} ",
                candidate.Name, support.Benefit.ToString("0.######"), support.Limit.ToString("0.######"), result);
        }

        /// <summary>Each response names its bidder(s). An absent player has no implicit response.</summary>
        private static string Response(CouncilBidTrace bid) =>
            bid.Accepted ? "{=MP_CouncilAccepted}provisionally accepted the offer from {V0}"
            : bid.Unattended ? "{=MP_CouncilUnattended}did not respond to {V0} while the player was absent"
            : bid.Failure == SupportFailure.NoInfluence ? "{=MP_CouncilNoInfluence}had no influence to support {V0}"
            : bid.Failure == SupportFailure.LowInterest ? "{=MP_CouncilLowInterest}declined to invest even one vote in {V0}"
            : bid.Failure == SupportFailure.Unaffordable ? "{=MP_CouncilPoor}had too little influence to support {V0}"
            : bid.Failure == SupportFailure.InvalidQuote ? "{=MP_CouncilQuoteError}could not confirm the cost of voting for {V0}"
            : bid.Player ? "{=MP_CouncilSkipped}declined the offer from {V0}"
            : bid.NoImprovement ? "{=MP_CouncilUnchanged}rejected {V0}'s offer because it did not improve the current choice"
            : "{=MP_CouncilOther}declined the offer from {V0} in favor of another option";

        private static string Calculation(CouncilOffer offer, CouncilBidTrace bid)
        {
            string price = T("{=MP_CouncilBalance}After the response the bidder has {V0} denars available. ", bid.Available);
            if (bid.Reserved > 0)
                price += T("{=MP_CouncilReplace}Previous pledge {V0} denars, increase {V1}. ", bid.Reserved, offer.Amount - bid.Reserved);
            price += Pricing(bid);
            return price + Comparison(bid);
        }

        private static string Pricing(CouncilBidTrace bid)
        {
            string price = "";
            if (bid.Relation.HasValue)
            {
                price += T("{=MP_CouncilBasis}Before the offer the recipient held {V0} votes, relation {V1}, kinship {V2}, competing pledge {V3} denars. ",
                    bid.Votes, bid.Relation.Value, T(bid.Related ? "{=MP_CouncilKin}yes" : "{=MP_CouncilNoKin}no"), bid.Competing);
                if (bid.Roll >= bid.Chance)
                    return price + T("{=MP_CouncilChanceRoll}The offer chance was {V0} percent. The roll was {V1} on a scale from zero to 99. ", bid.Chance, bid.Roll);
                price += T("{=MP_CouncilPricing}Bid chance {V0} percent, roll {V1} of 0-99, base {V2} denars{V3}{V4}. ",
                    bid.Chance, bid.Roll, bid.BaseAmount,
                    bid.Raised ? T("{=MP_CouncilRaised}, raised to compete") : "",
                    bid.Capped ? T("{=MP_CouncilCapped}, capped by available funds") : "");
            }
            return price;
        }

        private static string Comparison(CouncilBidTrace bid)
        {
            string comparison = "";
            if (bid.Before.HasValue && bid.Failure == SupportFailure.LowInterest)
                comparison = T("{=MP_CouncilInvestmentLimit}With {V0} influence, a benefit of {V1} and a bonus of {V2}, the combined score is {V3}. The recipient would invest {V4}, below the minimum of {V5}. ",
                    bid.Stock.ToString("0.##"), bid.Benefit.ToString("0.###"), bid.Bonus.ToString("0.###"),
                    (bid.Benefit + bid.Bonus).ToString("0.###"), bid.Limit.ToString("0.###"), SettlementVoteCostModel.Investment(1));
            if (bid.Failure == SupportFailure.Unaffordable && bid.Price > 0)
                comparison = T("{=MP_CouncilShortInfluence}The recipient has {V0} influence. One vote costs {V1}. ",
                    bid.Stock.ToString("0.##"), bid.Price);
            if (bid.Value.HasValue)
            {
                comparison = T("{=MP_CouncilValue}Recipient funds {V0}, current {V1}, base support {V2}, gold bonus {V3}, new score {V4}. ",
                    bid.RecipientGold, bid.Before.Value.ToString("0.###"), bid.Support.ToString("0.###"),
                    bid.Bonus.ToString("0.###"), bid.Value.Value.ToString("0.###"));
                if (bid.Standing.HasValue)
                    comparison += T("{=MP_CouncilSelfValue}The claim includes {V0} after influence cost and {V1} for current support. ",
                        (bid.Before.Value - bid.Standing.Value).ToString("0.###"), bid.Standing.Value.ToString("0.###"));
                if (bid.Weight > 0)
                    comparison += T("{=MP_CouncilStrength}With {V0} influence, the recipient would invest up to {V1} and cast {V2} votes costing {V3}. ",
                        bid.Stock.ToString("0.##"), bid.Limit.ToString("0.##"), bid.Weight, bid.Price);
                if (bid.Accepted && bid.Support <= bid.Before.Value && bid.Value.Value > bid.Before.Value)
                    comparison += T("{=MP_CouncilPivotal}Only the payment put this offer ahead of the original choice. ");
            }
            return comparison;
        }

        /// <summary>Keep relation changes in settlement order.</summary>
        internal static void Relations(SettlementClaimantDecision d,
            List<(SettlementRelationChange Pair, int Before, int After)> changes)
        {
            if (!Details || !Visible(d.Kingdom) || changes.Count == 0) return;
            foreach (var item in changes)
                Write(T("{=MP_CouncilPair}{V0} and {V1} went from {V2} to {V3}",
                    item.Pair.FirstClan.Name, item.Pair.SecondClan.Name, item.Before, item.After) + T("{=MP_CouncilEnd}."));
        }

        /// <summary>A failure affects this pair only. Other members can still settle their relations.</summary>
        internal static void RelationFailed(SettlementClaimantDecision d, SettlementRelationChange change, Exception error)
        {
            if (Enabled && Visible(d.Kingdom))
                Write(T("{=MP_CouncilRelationFailed}{V0} failed to settle relations between {V1} and {V2}. {V3}.",
                    d.Settlement.Name, change.FirstClan.Name, change.SecondClan.Name, SettlementLogText.Failure(error)));
        }

        private static string Site(string id) => (string.IsNullOrEmpty(id) ? null : Settlement.Find(id)?.Name?.ToString())
            ?? T("{=MP_CouncilMissingSite}unknown fief");

        private static string Payment(CouncilPaymentTrace p)
        {
            string term = p.Period > 0
                ? T("{=MP_CouncilPeriod}{V0} through instalment {V1} of 3. ", Site(p.Site), p.Period)
                : p.Late ? T("{=MP_CouncilOverdue}{V0} overdue payment. ", Site(p.Site)) : "";
            string balance = p.Remaining == 0 ? T("{=MP_CouncilClear}paid in full")
                : T("{=MP_CouncilOutstanding}{V0} outstanding in total", p.Remaining);
            string shortage = p.Paid < p.Due ? T("{=MP_CouncilArrears}{V0} overdue, ", p.Due - p.Paid) : "";
            string error = p.Error == null ? "" : T("{=MP_CouncilTransferError}. Transfer error. {V0}", SettlementLogText.Failure(p.Error));
            return term + T("{=MP_CouncilPaid}{V0} owed {V1} {V2} denars, paid {V3}, {V4}{V5}{V6}",
                p.Payer.Name, p.Payee.Name, p.Due, p.Paid, shortage, balance, error);
        }

        /// <summary>One batch per confirmation or daily tick. The schedule suppresses continuing shortfalls.</summary>
        internal static void Payments(List<CouncilPaymentTrace> rows)
        {
            if (!Enabled || rows.Count == 0) return;
            foreach (var row in rows)
            {
                if (!Visible(row.Payer.Kingdom) && !Visible(row.Payee.Kingdom)) continue;
                if (Details || row.Error != null || row.Paid < row.Due)
                    Write(Payment(row) + T("{=MP_CouncilEnd}."));
            }
        }

        internal static void Expired(Clan payer, Clan payee, int outstanding, string site)
        {
            if (Enabled && (Visible(payer?.Kingdom) || Visible(payee?.Kingdom)))
            {
                var unknown = new TextObject("{=MP_CouncilGone}a former clan");
                Write(T("{=MP_CouncilExpired}{V3}. A clan ceased to exist. The agreement between {V0} and {V1} ended with {V2} denars unpaid.",
                    payer?.Name ?? unknown, payee?.Name ?? unknown, outstanding, Site(site)));
            }
        }
    }
}
