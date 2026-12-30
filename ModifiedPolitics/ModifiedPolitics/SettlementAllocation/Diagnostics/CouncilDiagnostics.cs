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

        // Keep the count exact even when only the most useful examples fit on a single line.
        private static string Samples<TItem>(IEnumerable<TItem> source, Func<TItem, string> render, int limit = 6, bool namesOnly = false)
        {
            var items = source.ToArray();
            int extra = items.Length - limit;
            var entries = items.Take(limit).Select(render);
            string names = namesOnly ? SettlementLogText.Join(entries) : string.Join(T("{=MP_CouncilSeparator} | "), entries);
            return extra > 0 ? T("{=MP_CouncilMore}{V0} and {V1} more", names, extra) : names;
        }

        private static string Ballot(ClanVote vote)
        {
            if (vote.Target == null) return T("{=MP_CouncilBlank}{V0} abstained", vote.Voter.Name);
            return vote.Target == vote.Voter
                ? T("{=MP_CouncilSelf}{V0} voted for itself with {V1} votes ({V2} influence)", vote.Voter.Name, vote.VoteWeight, vote.Influence)
                : T("{=MP_CouncilBallot}{V0} cast {V2} votes for {V1} ({V3} influence)", vote.Voter.Name, vote.Target.Name, vote.VoteWeight, vote.Influence);
        }

        private static string Terms(CouncilOffer offer) => T(offer.Periodic
            ? "{=MP_CouncilScheduled}{V0} denars in three weekly payments"
            : "{=MP_CouncilDirect}{V0} denars immediately", offer.Amount);

        /// <summary>Called once after normal entry. Reopening an election or reloading a session bypasses this method.</summary>
        internal static void Meetings(SettlementElectionResult election)
        {
            var d = election.Decision;
            if (!Enabled || !Visible(d.Kingdom)) return;
            foreach (var m in election.Councils)
            {
                if (m.Nominee == null && m.Votes.Length <= 1 && m.Applicants.Length == 0) continue;
                string context = T(m.Chair == election.PreparedRuler
                    ? "{=MP_CouncilRoyal}{V0} is allocating {V1}. {V2} chaired the royal bloc meeting. "
                    : "{=MP_CouncilContext}{V0} is allocating {V1}. {V2} chaired the bloc meeting. ",
                    d.Kingdom.Name, d.Settlement.Name, m.Chair.Name);
                // Append the opening to the initial vote or, with detail off, to the conclusion.
                bool detailed = m.Trace?.Initial != null && Details;
                if (detailed)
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
                string reason = m.Rounds == 0 ? "" : T(m.Stable && m.Rounds < CouncilNegotiationModel.MaxRounds
                    ? "{=MP_CouncilStable}After {V0} rounds the ballots had held steady for two rounds. "
                    : "{=MP_CouncilLimit}Bargaining ended at the limit of {V0} rounds. ", m.Rounds);
                string decision = m.Tied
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
                if (detailed && m.Agreements.Length > 0)
                    Write(T("{=MP_CouncilFinal}Final obligations. {V0}.",
                        Samples(m.Agreements, a => T("{=MP_CouncilPromise}{V0} owes {V1} {V2}", a.From.Name, a.To.Name, Terms(a)))));
            }
        }

        private static void Rounds(string context, FiefCouncil m)
        {
            var trace = m.Trace;
            bool calculations = trace.Calculations;
            Write(context + T("{=MP_CouncilInitial}Initial ballots were {V0}.",
                Samples(trace.Initial, Ballot)));
            if (calculations)
                Write(T("{=MP_CouncilFunds}Bargaining limits were {V0}.",
                    Samples(trace.Budgets, pair => T("{=MP_CouncilBudget}{V0} willingness {V1}, claim cap {V2}, funds {V3}, wealth cap {V4}, budget {V5} denars",
                        pair.Key.Name, trace.Willingness[pair.Key].ToString("0.##"),
                        SettlementInterestModel.ClaimCap(trace.Willingness[pair.Key]).ToString("0.##"),
                        trace.Wealth[pair.Key], CouncilNegotiationModel.WealthCap(trace.Wealth[pair.Key]), pair.Value))));
            var current = trace.Initial.ToDictionary(v => v.Voter);
            foreach (var r in trace.Rounds)
            {
                foreach (string line in RoundLines(r, current, calculations)) Write(line);
                if (calculations && r.SelfScores.Count > 0)
                    Write(T("{=MP_CouncilSelfScores}Round {V0} self votes. {V1}.", r.Round,
                        Samples(r.SelfScores, pair => T("{=MP_CouncilSelfNet}{V0} score {V1}, influence cost {V2}, net {V3}",
                            pair.Key.Name, pair.Value.Score.ToString("0.###"), pair.Value.Cost.ToString("0.###"),
                            (pair.Value.Score - pair.Value.Cost).ToString("0.###")))));
                foreach (var vote in r.Changed) current[vote.Voter] = vote;
            }
        }

        /// <summary>Report offers first, then each recipient's simultaneous decision and actual end-of-round ballot.</summary>
        private static IEnumerable<string> RoundLines(CouncilRoundTrace round,
            IReadOnlyDictionary<Clan, ClanVote> previous, bool calculations)
        {
            var offers = round.Details.Keys.OrderBy(o => round.Details[o].Sequence).ToArray();
            var senders = offers.GroupBy(o => o.From).ToArray();
            string skipped = calculations ? SkippedOffers(round) : "";
            if (offers.Length == 0)
            {
                yield return T("{=MP_CouncilQuiet}Round {V0}. No offers from {V1}. ", round.Round,
                    SettlementLogText.Join(round.Applicants.Select(c => c.Name.ToString()))) + skipped;
                foreach (var vote in round.Changed) yield return UnpaidChange(previous[vote.Voter], vote);
                yield break;
            }

            const int detailLimit = 4;
            var expanded = calculations
                ? new HashSet<CouncilOffer>(offers.OrderByDescending(o => round.Details[o].Accepted || round.Details[o].Conflict)
                    .ThenByDescending(o => round.Details[o].Player).Take(detailLimit))
                : new HashSet<CouncilOffer>();
            string summary = T("{=MP_CouncilRound}Round {V0}. {V1} made {V2} offers. ", round.Round,
                SettlementLogText.Join(senders.Select(g => g.Key.Name.ToString())), offers.Length);
            if (calculations && offers.Length > detailLimit)
                summary += T("{=MP_CouncilMathLimit}Showing calculations for {V0} offers. ", detailLimit);
            yield return summary + skipped;

            // Keep every price visible. Group unexpanded offers by sender in busy rounds.
            foreach (var sender in senders)
            {
                var compact = new List<string>();
                foreach (var offer in sender)
                {
                    if (offers.Length > detailLimit && !expanded.Contains(offer))
                    {
                        compact.Add(T("{=MP_CouncilShortPrice}{V0} to {V1}", Terms(offer), offer.To.Name));
                        continue;
                    }
                    string price = T("{=MP_CouncilPrice}{V0} offered {V1} {V2} for support. ",
                        offer.From.Name, offer.To.Name, Terms(offer));
                    yield return expanded.Contains(offer) ? price + Calculation(offer, round.Details[offer]) : price;
                }
                if (compact.Count > 0)
                    yield return T("{=MP_CouncilGroupedPrices}{V0} offered {V1} for support.",
                        sender.Key.Name, SettlementLogText.Join(compact));
            }

            var changes = round.Changed.ToDictionary(v => v.Voter);
            var received = offers.ToLookup(o => o.To);
            foreach (var group in received)
            {
                var voter = group.Key;
                var before = previous[voter];
                var after = changes.TryGetValue(voter, out var changed) ? changed : before;
                var responses = group.OrderByDescending(o => round.Details[o].Accepted || round.Details[o].Conflict)
                    .GroupBy(o => Response(round.Details[o]))
                    .Select(g => T(g.Key, SettlementLogText.Join(g.Select(o => o.From.Name.ToString()))));
                string answer = string.Join(T("{=MP_CouncilComma}, "), responses);
                if (round.Withdrawals.Contains(voter)) answer += T("{=MP_CouncilDropped}, withdrew its own claim");
                string result = changes.ContainsKey(voter) && after.Target != null && !group.Any(o => round.Details[o].Accepted)
                    ? T("{=MP_CouncilFreeChoice}voluntarily backed {V0} without payment for {V1} votes ({V2} influence)",
                        after.Target.Name, after.VoteWeight, after.Influence)
                    : VoteResult(before, after);
                yield return T("{=MP_CouncilReply}{V0} {V1} and {V2}.", voter.Name, answer, result);
            }

            // A withdrawal can also cancel a ballot belonging to a clan that received no offer.
            foreach (var vote in round.Changed.Where(v => !received.Contains(v.Voter)))
                yield return UnpaidChange(previous[vote.Voter], vote);
        }

        private static string UnpaidChange(ClanVote before, ClanVote after)
        {
            if (after.Target != null)
                return T("{=MP_CouncilFree}{V0} voluntarily backed {V1} with {V2} votes for {V3} influence without payment.",
                    after.Voter.Name, after.Target.Name, after.VoteWeight, after.Influence);
            if (before.Target == before.Voter)
                return T("{=MP_CouncilSelfExit}{V0} withdrew its claim and abstained.", before.Voter.Name);
            return T("{=MP_CouncilLostTarget}{V0} withdrew. {V1} abstained instead of casting {V2} votes for that clan.",
                before.Target.Name, after.Voter.Name, before.VoteWeight);
        }

        /// <summary>Aggregate skipped AI attempts without logging a row for each pair or drawing again.</summary>
        private static string SkippedOffers(CouncilRoundTrace round)
        {
            var reasons = new List<string>();
            if (round.NoBudget > 0) reasons.Add(T("{=MP_CouncilNoBudget}{V0} without budget", round.NoBudget));
            if (round.AlreadyBacked > 0) reasons.Add(T("{=MP_CouncilBacked}{V0} already supporting without competition", round.AlreadyBacked));
            if (round.Passed > 0) reasons.Add(T("{=MP_CouncilPassed}{V0} skipped by the probability check", round.Passed));
            if (round.NotRaised > 0) reasons.Add(T("{=MP_CouncilNotRaised}{V0} below the existing pledge", round.NotRaised));
            return reasons.Count == 0 ? "" : T("{=MP_CouncilSkippedBids}AI skipped offers. {V0}. ", SettlementLogText.Join(reasons));
        }

        /// <summary>Each response names its bidder(s). Lack of player input and conflicts are not refusals.</summary>
        private static string Response(CouncilBidTrace bid) =>
            bid.Conflict ? "{=MP_CouncilConflict}chose {V0}'s offer but the bidder also chose to withdraw, voiding the deal"
            : bid.Accepted ? "{=MP_CouncilAccepted}provisionally accepted the offer from {V0}"
            : bid.Unattended ? "{=MP_CouncilUnattended}did not respond to {V0} while the player was absent"
            : bid.Failure == SupportFailure.NoInfluence ? "{=MP_CouncilNoInfluence}had no influence to support {V0}"
            : bid.Failure == SupportFailure.LowInterest ? "{=MP_CouncilLowInterest}declined to invest even one vote in {V0}"
            : bid.Failure == SupportFailure.Unaffordable ? "{=MP_CouncilPoor}had too little influence to support {V0}"
            : bid.Failure == SupportFailure.InvalidQuote ? "{=MP_CouncilQuoteError}could not confirm the cost of voting for {V0}"
            : bid.Player ? "{=MP_CouncilSkipped}declined the offer from {V0}"
            : bid.NoImprovement ? "{=MP_CouncilUnchanged}rejected {V0}'s offer because it did not improve the current choice"
            : "{=MP_CouncilOther}declined the offer from {V0} in favor of another option";

        private static string VoteResult(ClanVote before, ClanVote after)
        {
            if (after.Target == null)
                return before.Target == null ? T("{=MP_CouncilStillBlank}continued to abstain")
                    : T("{=MP_CouncilNowBlank}abstained after {V0} withdrew, cancelling {V1} votes",
                        before.Target.Name, before.VoteWeight);
            if (after.Target == before.Target && after.VoteWeight == before.VoteWeight)
                return after.Target == after.Voter
                    ? T("{=MP_CouncilStillSelf}kept {V0} votes for itself", after.VoteWeight)
                    : T("{=MP_CouncilSame}kept {V1} votes for {V0}", after.Target.Name, after.VoteWeight);
            string prior = before.Target == null ? T("{=MP_CouncilWasBlank}abstention")
                : before.Target == before.Voter ? T("{=MP_CouncilWasSelf}{V0} votes for itself", before.VoteWeight)
                : T("{=MP_CouncilWas}{V0} votes for {V1}", before.VoteWeight, before.Target.Name);
            return T("{=MP_CouncilChanged}now backs {V0} with {V1} votes ({V2} influence), previously {V3}",
                after.Target.Name, after.VoteWeight, after.Influence, prior);
        }

        private static string Calculation(CouncilOffer offer, CouncilBidTrace bid)
        {
            string price = T("{=MP_CouncilBalance}The bidder has {V0} denars left in its budget. ", bid.Available);
            if (bid.Reserved > 0)
                price += T("{=MP_CouncilReplace}Previous pledge {V0} denars, increase {V1}. ", bid.Reserved, offer.Amount - bid.Reserved);
            if (bid.Relation.HasValue)
            {
                price += T("{=MP_CouncilBasis}Public votes {V0}, relation {V1}, kinship {V2}, highest competing offer {V3} denars. ",
                    bid.Votes, bid.Relation.Value, T(bid.Related ? "{=MP_CouncilKin}yes" : "{=MP_CouncilNoKin}no"), bid.Competing);
                price += T("{=MP_CouncilPricing}Bid chance {V0}%, roll {V1} of 0-99, base {V2} denars{V3}{V4}. ",
                    bid.Chance, bid.Roll, bid.BaseAmount,
                    bid.Raised ? T("{=MP_CouncilRaised}, raised to compete") : "",
                    bid.Capped ? T("{=MP_CouncilCapped}, capped by available funds") : "");
            }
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
            return price + comparison;
        }

        /// <summary>Summarize actual changes once for the fief, not once for every pair of members.</summary>
        internal static void Relations(SettlementClaimantDecision d,
            List<(SettlementRelationChange Pair, int Before, int After)> changes)
        {
            if (!Details || !Visible(d.Kingdom) || changes.Count == 0) return;
            int improved = changes.Count(item => item.After > item.Before);
            int worsened = changes.Count(item => item.After < item.Before);
            string examples = Samples(changes.OrderByDescending(item => Math.Abs(item.After - item.Before)), item =>
                T("{=MP_CouncilPair}{V0} and {V1} went from {V2} to {V3}",
                    item.Pair.FirstClan.Name, item.Pair.SecondClan.Name, item.Before, item.After), 5) + T("{=MP_CouncilEnd}.");
            Write(T("{=MP_CouncilRelations}Voting improved {V0} relations, worsened {V1} and left {V2} unchanged. {V3}",
                improved, worsened, changes.Count - improved - worsened, examples));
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
            string error = p.Error == null ? "" : T("{=MP_CouncilTransferError} (transfer error: {V0})", SettlementLogText.Failure(p.Error));
            return term + T("{=MP_CouncilPaid}{V0} owed {V1} {V2} denars, paid {V3}, {V4}{V5}{V6}",
                p.Payer.Name, p.Payee.Name, p.Due, p.Paid, shortage, balance, error);
        }

        /// <summary>One batch per confirmation or daily tick. The schedule suppresses continuing shortfalls.</summary>
        internal static void Payments(List<CouncilPaymentTrace> rows)
        {
            if (!Enabled || rows.Count == 0) return;
            var visible = rows.Where(p => Visible(p.Payer.Kingdom) || Visible(p.Payee.Kingdom)).ToArray();
            if (visible.Length == 0) return;
            int failures = visible.Count(p => p.Error != null);
            int shortfalls = visible.Count(p => p.Paid < p.Due);
            if (failures == 0 && shortfalls == 0 && !Details) return;
            string details = Samples(visible.OrderByDescending(p => p.Error != null).ThenByDescending(p => p.Due - p.Paid), Payment);
            if (failures > 0)
                Write(T("{=MP_CouncilFailed}{V0} transfer errors, {V1} shortfalls. {V2}.", failures, shortfalls, details));
            else if (shortfalls > 0)
                Write(T("{=MP_CouncilShort}{V0} payments fell short. Outstanding amounts will be retried. {V1}.", shortfalls, details));
            else Write(T("{=MP_CouncilSettled}Processed {V0} payments for {V1} denars. {V2}.",
                visible.Length, visible.Sum(p => (long)p.Paid), details));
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
