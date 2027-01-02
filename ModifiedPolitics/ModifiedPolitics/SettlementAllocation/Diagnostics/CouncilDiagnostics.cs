// A confirmed fief meeting owns one ordered Debug block. The trace is transient and reads only
// recorded decisions. Only payments due on later days need their own settlement context.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Xml.Linq;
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
        /// <summary>Reuse the existing MCM kingdom-coverage preference; no negotiation-specific settings are added.</summary>
        internal static bool NegotiationAllowed(Clan from, Clan to, string savedRealm = null) =>
            PoliticalBlocDiagnostics.Allowed(savedRealm ?? from?.Kingdom?.StringId, Clan.PlayerClan?.Kingdom?.StringId,
                Settings.Instance?.LogAllKingdomBlocs == true);
        internal static bool NegotiationDetailsEnabled => ModLogger.CanWriteToFile(LogLevel.Debug) && Settings.Instance?.LogFiefCouncilDetails != false;


        /// <summary>Ordinary refusals are Debug. Invalid internal submissions, search exhaustion and
        /// unknown failures retain Warn for investigation; this classification never mutates business state.</summary>
        internal static LogLevel OfferLevel(string reason)
        {
            switch (reason)
            {
                case null: case "":
                case "FactionPromiseBinding": case "FactionAbstentionConstraint":
                case "NoFeasibleQuoteWithinBudgetOrIneligible": case "GiftBelowMinimum":
                case "NegotiationBudgetExceeded": case "NegotiationResourceConflict":
                case "NegotiationMeetingTerminal": case "PlayerDeclined":
                case "CombinationNotImproved": case "ParticipantIneligible":
                case "MeetingUnavailable": case "StateChanged": return LogLevel.Debug;
                default: return LogLevel.Warn;
            }
        }

        /// <summary>Explain an evaluated offer's faction restriction with the actual recommended clan's display name.</summary>
        internal static string FactionOfferReason(Clan nominee, bool committed) => committed
            ? T("{=MP_FactionOfferBound}the recipient is committed to the faction recommendation, {V0}, and will keep that promise even when offered money", nominee?.Name)
            : T("{=MP_FactionOfferAbstain}the recipient did not support the faction recommendation, {V0}; it starts by abstaining and may later support {V0} only when that choice beats outside alternatives", nominee?.Name);

        /// <summary>Bidder generation remains allowed; a recipient refusal changes neither the ballot nor resource commitments.</summary>
        internal static void FactionOfferRejected(Clan from, Clan to, Clan nominee, SettlementClaimantDecision decision, int amount, bool committed)
        {
            try
            {
                if (!NegotiationAllowed(from, to) || !NegotiationDetailsEnabled) return;
                ModLogger.FileDebug(T("{=MP_FactionOfferRejected}[Fief negotiation] During {V0}'s kingdom vote over {V1}, {V2} offered {V3} denars to {V4}. The recipient refused because {V5}. No vote changed and no money was committed.",
                    from.Kingdom.Name, decision.Settlement.Name, from.Name, amount, to.Name, FactionOfferReason(nominee, committed)));
            }
            catch { /* Diagnostics cannot turn a refusal into a mutation. */ }
        }
        /// <summary>Contract transitions are logged once by their owner, scoped to the player's present kingdom.</summary>
        internal static void Agreement(XElement row, Clan from, Clan to, Exception error)
        {
            try
            {
                var realm = Clan.PlayerClan?.Kingdom;
                if (realm == null || !NegotiationAllowed(from, to, (string)row.Attribute("realm")) || !Visible(realm)) return;
                string state = (string)row.Attribute("state");
                string outcome = (string)row.Attribute("reason") == "NegotiationSearchLimitExceeded"
                    ? T("{=MP_AgreementSearchLimit}rejected because a complete comparison exceeded the search budget; existing agreements were retained without choosing a partial result") : state switch
                {
                    "Proposed" => T("{=MP_AgreementProposed}submitted; resources are committed while awaiting a response"),
                    "Accepted" => T("{=MP_AgreementAccepted}accepted; payment waits for all related meetings"),
                    "Rejected" => T("{=MP_AgreementRejected}rejected; the package is infeasible, insufficient, or does not improve the compatible combination"),
                    "Superseded" => T("{=MP_AgreementSuperseded}replaced by a better compatible combination"),
                    "Cancelled" => T("{=MP_AgreementCancelled}terminated because a participant, candidate, or meeting is no longer eligible"),
                    "ConditionsUnmet" => T("{=MP_AgreementUnmet}ended without further payment because the complete support conditions were not met"),
                    "Defaulted" => T("{=MP_AgreementDefaulted}defaulted because the due reward could not be paid in full; no automatic debt was created"),
                    "TransferFailed" => T("{=MP_AgreementTransferFailed}terminated after a native transfer error; recorded effects will not be retried"),
                    "Fulfilled" => T("{=MP_AgreementFulfilled}fulfilled"),
                    _ => T("{=MP_AgreementPaying}paid an instalment; the remaining reward stays committed")
                };
                string message = T("{=MP_AgreementLog}[Fief negotiation] {V0} offered {V1} denars to {V2} for {V3}. The agreement was {V4}. Paid {V5} denars. Phase: {V6}. Reference {V7}; reason {V8}.",
                    from?.Name, row.Attribute("amount")?.Value, to?.Name, row.Attribute("context")?.Value, outcome,
                    row.Attribute("paid")?.Value, (string)row.Attribute("phase") == "Faction" ? T("{=MP_MeetingTitle}Faction meeting") :
                    T("{=MP_ElectionVoting}Council vote"), row.Attribute("id")?.Value, OfferReason(row.Attribute("reason")?.Value));
                if (row.Attribute("attempt") != null)
                    message += " " + T("{=MP_AgreementBalances}The attempted payment was {V0} denars. Payer balance changed from {V1} to {V2}; recipient balance changed from {V3} to {V4}.",
                        row.Attribute("attempt")?.Value, row.Attribute("debitBefore")?.Value, row.Attribute("debitAfter")?.Value,
                        row.Attribute("creditBefore")?.Value, row.Attribute("creditAfter")?.Value);
                if (error != null) message += " " + SettlementLogText.Failure(error);
                if (state == "ConditionsUnmet")
                    foreach (var support in row.Elements("support").Where(s => (bool?)s.Attribute("met") == false))
                    {
                        string why = (string)support.Attribute("outcomeReason") switch
                        {
                            "MeetingExpired" => T("{=MP_AgreementMeetingExpired}the meeting expired"),
                            "DecisionCancelled" => T("{=MP_AgreementDecisionCancelled}the decision was cancelled"),
                            "DecisionMissingOnReconciliation" => T("{=MP_AgreementDecisionMissing}the decision was no longer pending when the saved contracts were checked"),
                            "DecisionConcluded" => T("{=MP_AgreementNoRecordedResult}the decision ended without the required meeting result"),
                            _ => T("{=MP_AgreementSupportMissing}the final ballot did not provide the promised support")
                        };
                        message += " " + T("{=MP_AgreementConditionFailed}The support condition for {V0} failed because {V1}.", support.Attribute("label")?.Value, why);
                    }
                if (error != null || state == "TransferFailed" || (string)row.Attribute("reason") == "NegotiationSearchLimitExceeded") ModLogger.FileWarn(message);
                else if (state == "Fulfilled" || state == "Defaulted" || state == "ConditionsUnmet" || state == "Cancelled" || state == "Accepted") ModLogger.FileInfo(message);
                else if (NegotiationDetailsEnabled) ModLogger.FileDebug(message);
            }
            catch { /* Logging cannot interrupt lifecycle or repeat payment. */ }
        }

        /// <summary>Effective submission failures retain named parties and fief context; drafts never emit this.</summary>
        internal static void AgreementRejected(Clan from, Clan to, string context, int amount, string reason)
        {
            try
            {
                if (from?.Kingdom == null || from.Kingdom != Clan.PlayerClan?.Kingdom || !Visible(from.Kingdom)) return;
                string line = T("{=MP_AgreementSubmissionRejected}[Fief negotiation] {V0}'s offer of {V1} denars to {V2} for {V3} was declined because {V4}.",
                    from?.Name, amount, to?.Name, context, OfferReason(reason));
                if (OfferLevel(reason) == LogLevel.Warn) ModLogger.FileWarn(line);
                else if (NegotiationDetailsEnabled) ModLogger.FileDebug(line);
            }
            catch { }
        }

        /// <summary>One scoped performance record per search; counters are captured even when diagnostics are disabled.</summary>
        internal static void NegotiationPerformance(XElement incoming, Clan from, Clan to, NegotiationSearchMetrics metrics)
        {
            try
            {
                if (metrics.Candidates == 0 || !NegotiationAllowed(from, to, (string)incoming.Attribute("realm"))) return;
                if (!metrics.Exhausted && !NegotiationDetailsEnabled) return;
                string line = T("{=MP_NegotiationPerformance}[Fief negotiation] {V0} evaluated {V1}'s offer for {V2} (agreement {V3}). Search compared {V4} agreements with {V5} clauses: visited {V6} nodes, evaluated {V7} combinations, pruned {V8} vote-conflict branches and {V9} resource-conflict branches, checked {V10} incremental constraints and improved the best result {V11} times. Search took {V12} ms. Result: {V13}. Node limit: {V14}. No benefit-upper-bound pruning was used.",
                    to?.Name, from?.Name, incoming.Attribute("context")?.Value, incoming.Attribute("id")?.Value,
                    metrics.Candidates, metrics.Clauses, metrics.Nodes, metrics.Evaluations, metrics.VotePrunes,
                    metrics.ResourcePrunes, metrics.ConstraintSteps, metrics.BestUpdates, metrics.Milliseconds.ToString("0.###"),
                    T(metrics.Exhausted ? "{=MP_NegotiationSearchExhausted}incomplete; node limit reached, existing agreements retained"
                        : "{=MP_NegotiationSearchComplete}complete; exact best combination determined"), metrics.NodeLimit);
                if (metrics.Exhausted) ModLogger.FileWarn(line); else ModLogger.FileDebug(line);
            }
            catch { /* Timing and diagnostics never change the selected agreements. */ }
        }

        /// <summary>One bounded comparison summary per response; no logging occurs inside the combination search.</summary>
        internal static void AgreementComparison(XElement incoming, Clan from, Clan to, XElement[] before, XElement[] after,
            double priorValue, double selectedValue, int available, NegotiationPackageAssessment? prior = null, NegotiationPackageAssessment? selected = null)
        {
            try
            {
                if (from?.Kingdom == null || from.Kingdom != Clan.PlayerClan?.Kingdom || !Visible(from.Kingdom)) return;
                string Describe(XElement[] rows) => string.Join(", ", rows.Select(e => T("{=MP_AgreementComparedPackage}{V0}, {V1} denars for {V2}",
                    from.Kingdom.Clans.FirstOrDefault(c => c.StringId == (string)e.Attribute("payer"))?.Name,
                    e.Attribute("amount")?.Value, e.Attribute("context")?.Value)));
                long minimum = after.SelectMany(e => e.Elements("support")).GroupBy(s => ((string)s.Attribute("meeting"), (string)s.Attribute("voter"), (string)s.Attribute("candidate")))
                    .Sum(g => (long)g.Max(s => (int)s.Attribute("minimum")));
                ModLogger.FileDebug(T("{=MP_AgreementComparison}[Fief negotiation] {V0} evaluated {V1}'s complete offer for {V2}. Prior combination: {V3}, value {V4}. Selected combination: {V5}, value {V6}. Distinct support costs total {V7} denars; {V1} has {V8} uncommitted denars. Rewards are valued together, and shared support costs are counted once.",
                    to?.Name, from.Name, incoming.Attribute("context")?.Value, Describe(before), double.IsNaN(priorValue) ? T("{=MP_NegotiationScoreUnavailable}not evaluated in this comparison") : priorValue.ToString("0.######"),
                    Describe(after), double.IsNaN(selectedValue) ? T("{=MP_NegotiationScoreUnavailable}not evaluated in this comparison") : selectedValue.ToString("0.######"), minimum, available));
                if (NegotiationDetailsEnabled)
                {
                    void Factors(string label, NegotiationPackageAssessment? captured)
                    {
                        if (!captured.HasValue) return;
                        var a = captured.Value;
                        ModLogger.FileDebug(T("{=MP_NegotiationPackageFactors}[Fief negotiation] {V0} assessed {V1} for {V2}. {V3}: total reward {V4} denars; unique support opportunity cost {V5} denars. After instalment discount, reward contributes {V6} points; opportunity cost subtracts {V7} points. Net benefit is {V8} points; this combination is {V9}. Shared votes count once and the whole reward is valued once.",
                            to?.Name, from.Name, incoming.Attribute("context")?.Value, label, a.Total, a.Minimum,
                            a.Reward, a.Opportunity, a.Net, T(a.Feasible ? "{=MP_NegotiationFeasible}feasible" : "{=MP_NegotiationInfeasible}infeasible")));
                    }
                    Factors(T("{=MP_NegotiationPrior}prior combination"), prior);
                    Factors(T("{=MP_NegotiationSelected}selected combination"), selected);
                }
            }
            catch { }
        }
        private static bool Visible(Kingdom kingdom) => PoliticalBlocDiagnostics.Visible(kingdom);

        private static bool Enabled => ModLogger.CanWriteToFile(LogLevel.Debug);
        private static bool Details => Enabled && Settings.Instance?.LogFiefCouncilDetails == true;

        /// <summary>Skip the trace entirely outside the logging scope, including the allocation of private scores.</summary>
        internal static CouncilTrace Begin(Kingdom kingdom) => Details && Visible(kingdom)
            ? new CouncilTrace { Calculations = true } : null;

        internal static string T(string template, params object[] args)
        {
            long start = Stopwatch.GetTimestamp();
            try
            {
                var text = new TextObject(template);
                for (int index = 0; index < args.Length; index++)
                    text.SetTextVariable("V" + index, args[index]?.ToString() ?? "");
                return text.ToString();
            }
            finally { ModLogger.RecordLocalization(Stopwatch.GetTimestamp() - start); }
        }

        /// <summary>Full interaction evidence, including the final batch flush. Nested stages deliberately do not sum to total time.</summary>
        internal static void ActionPerformance(CouncilActionDiagnostics action, long elapsed, FileLogBatch batch)
        {
            string Ms(long ticks) => (ticks * 1000d / Stopwatch.Frequency).ToString("0.###");
            ModLogger.FileDebug(T("{=MP_CouncilActionPerformance}[Fief negotiation] Action {V0}: {V1}, {V2}, {V3}, round {V4}, {V5}. Total {V6} ms; advance {V7} ms; native preparation {V8} ms across {V9} captures; quotes {V10} ms across {V11} assessments; agreement comparison {V12} ms across {V13} searches; UI refresh {V14} ms. Negotiation localization {V15} ms across {V16} calls; file writes {V17} ms across {V18} flushes, preserving {V19} records. Stages overlap and must not be added. This summary excludes its own formatting/write.",
                action.Id, action.Kingdom, action.Site, action.Phase, action.Round, action.Operation, Ms(elapsed),
                Ms(action.Ticks[0]), Ms(action.Ticks[1]), action.Counts[1], Ms(action.Ticks[2]), action.Counts[2],
                Ms(action.Ticks[3]), action.Counts[3], Ms(action.Ticks[4]), Ms(batch.LocalizationTicks), batch.LocalizationCalls,
                Ms(batch.WriteTicks), batch.Flushes, batch.Records));
        }

        // The category belongs to every file line. Only the first line carries the meeting context.
        private static void Write(string message) =>
            ModLogger.FileDebug(T("{=MP_CouncilLine}[Council] {V0}", message));

        /// <summary>File-only player submissions are bounded by explicit UI actions and never affect gameplay.</summary>
        internal static void PlayerOffer(Clan target, string message, bool rejected = false)
        {
            try
            {
                var kingdom = Clan.PlayerClan?.Kingdom;
                if (!NegotiationAllowed(Clan.PlayerClan, target)) return;
                string line = T("{=MP_PlayerFiefLog}[Fief negotiation] {V0}, player {V1}, target {V2}. {V3}", kingdom.Name, Clan.PlayerClan.Name,
                    target?.Name?.ToString() ?? T("{=MP_PlayerFiefUnknown}unknown"), message);
                // Ordinary UI rejections are expected; command exceptions have a separate error diagnostic.
                ModLogger.FileInfo(line);
            }
            catch { /* Diagnostics must never change the transaction. */ }
        }

        /// <summary>Explain stable technical refusal codes in the selected language.</summary>
        internal static string OfferReason(string reason)
        {
            if (string.IsNullOrEmpty(reason)) return T("{=MP_QuoteNoFailure}no failure");
            string template = reason switch
            {
                "RewardFulfilled" => "{=MP_OfferReasonRewardFulfilled}all support conditions were met and the agreed reward was paid",
                "CommandUnavailable" => "{=MP_OfferReasonCommand}another command is active or the faction store is unavailable",
                "Exception" => "{=MP_OfferReasonException}an exception interrupted the request",
                "CampaignUnavailable" => "{=MP_OfferReasonCampaign}the kingdom or fief allocation system is unavailable",
                "InvalidTarget" => "{=MP_OfferReasonTarget}the target clan is invalid or belongs to another kingdom",
                "RosterUnavailable" => "{=MP_OfferReasonRosterUnavailable}faction rosters are unavailable",
                "InvalidRecipient" => "{=MP_OfferReasonRecipient}the payer or recipient is not an eligible clan leader",
                "InvalidGift" => "{=MP_OfferReasonGift}the offered amount is negative or exceeds the payer's funds",
                "RecipientGoldOverflow" => "{=MP_OfferReasonOverflow}the payment would exceed the recipient's gold limit",
                "InvalidProposal" => "{=MP_OfferReasonProposal}the fief selection is empty, invalid or contains duplicates",
                "WrongKingdom" => "{=MP_OfferReasonKingdom}the decision belongs to another kingdom",
                "MeetingUnavailable" => "{=MP_OfferReasonMeeting}the meeting is not available for negotiation",
                "ElectionAlreadyPrepared" => "{=MP_OfferReasonElection}the kingdom election is already prepared",
                "PlayerHasNoActiveClaim" => "{=MP_OfferReasonClaim}the player has no active claim",
                "CouncilAlreadyArchived" => "{=MP_OfferReasonArchived}the council is already archived",
                "AlreadyPledged" => "{=MP_OfferReasonPledged}the recipient has already pledged support",
                "NoSharedFactionRoster" => "{=MP_OfferReasonRoster}the player and recipient are not in the same eligible faction roster",
                "RoundUnavailable" => "{=MP_OfferReasonRound}the current round is unavailable",
                "IneligibleOrAlreadyPledged" => "{=MP_OfferReasonEligibility}the player or recipient is ineligible or already pledged",
                "IneligiblePlayerOrRecipientOrPrepaid" => "{=MP_OfferReasonPrepaid}the player or recipient is ineligible, or support is prepaid",
                "MissingBallot" => "{=MP_OfferReasonBallot}the recipient has no current ballot",
                "AlreadySupportsPlayer" => "{=MP_OfferReasonSupporting}the recipient already supports the player",
                "NoFeasibleQuoteWithinBudgetOrIneligible" => "{=MP_OfferReasonImpossible}no acceptable quote exists within the budget, or the recipient is ineligible",
                "FactionPromiseBinding" => "{=MP_FactionPromiseBinding}the recipient will keep its promise to support the faction recommendation and refuses monetary persuasion",
                "FactionAbstentionConstraint" => "{=MP_FactionAbstentionConstraint}the recipient may support its faction recommendation or abstain, but will not sell its vote to an outside candidate",
                "NegotiationBudgetExceeded" => "{=MP_QuoteBudgetExceeded}this offer plus existing promises exceeds the AI negotiation budget",
                "NegotiationResourceConflict" => "{=MP_QuoteResourceConflict}existing promises leave too little available money or another required resource is already committed",
                "NegotiationInvalidSubmission" => "{=MP_QuoteInvalid}the recipient, meeting or support quote is no longer eligible",
                "CombinationNotImproved" => "{=MP_QuoteNotImproved}the complete offer does not improve the best compatible set of agreements",
                "ParticipantIneligible" => "{=MP_QuoteParticipant}a signing clan or its original leader is no longer eligible",
                "PlayerDeclined" => "{=MP_QuoteDeclined}the player declined the offer",
                "GiftBelowMinimum" => "{=MP_OfferReasonLowGift}the offer is below the minimum price",
                "GoldTransferError" => "{=MP_OfferReasonTransfer}the gold transfer failed",
                "Accepted" => "{=MP_OfferReasonAccepted}the offer was accepted",
                "StateChanged" => "{=MP_OfferReasonChanged}the negotiation state changed",
                _ => "{=MP_OfferReasonUnknown}see the diagnostic code"
            };
            return T("{=MP_OfferReasonWithCode}{V0} (code {V1})", T(template), reason);
        }

        /// <summary>Describe the vote constraint using the same failure value used by the pricing model.</summary>
        internal static string OfferVoteFailure(SupportFailure failure)
        {
            string template = failure switch
            {
                SupportFailure.None => "{=MP_OfferVoteNone}no voting restriction",
                SupportFailure.NoInfluence => "{=MP_OfferVoteNoInfluence}the recipient has no influence",
                SupportFailure.LowInterest => "{=MP_OfferVoteLowInterest}the recipient is unwilling to invest enough influence for one vote",
                SupportFailure.Unaffordable => "{=MP_OfferVoteUnaffordable}the recipient cannot afford one vote",
                SupportFailure.InvalidQuote => "{=MP_OfferVoteInvalid}the voting cost could not be confirmed",
                _ => "{=MP_OfferVoteOther}another voting restriction"
            };
            return T("{=MP_OfferReasonWithCode}{V0} (code {V1})", T(template), failure);
        }

        internal static string OfferYesNo(bool value) => T(value ? "{=MP_CouncilKin}yes" : "{=MP_CouncilNoKin}no");

        /// <summary>Never present the internal negative-price sentinel as a payable amount.</summary>
        internal static string OfferMinimumText(int minimum) => minimum < 0 ? T("{=MP_OfferNoPrice}No acceptable price was found within the budget.")
            : T("{=MP_OfferMinimumAmount}{V0} denars", minimum);

        /// <summary>Only build scoring explanations when this explicit player action can reach the file.</summary>
        internal static bool PlayerOfferDetailsEnabled => NegotiationDetailsEnabled && NegotiationAllowed(Clan.PlayerClan, null);

        /// <summary>Render the captured factors as additive point contributions without reading game state.</summary>
        internal static string OfferFactors(Clan candidate, CooperationThreat threat, SettlementFiefSaturation saturation,
            double maximum, double bonus, SettlementSupport result) => T("{=MP_NegotiationFactors}For {V0}, base threat is {V1} points; the relationship modifier contributes {V2} points and ideology contributes {V3} points, producing {V4} threat. Against the maximum threat {V5}, political benefit is {V6} points. Fief-count adjustment is {V7}, fief-value adjustment is {V8}, gold benefit is {V9}, and influence cost is {V10}. Net benefit is {V11} points. Willing influence spending is {V12}; the payable ballot is {V13} votes at {V14} influence. Voting assessment: {V15}.",
                candidate.Name, threat.Base.ToString("0.######"), (threat.Base * (threat.RelationFactor - 1)).ToString("0.######"),
                (threat.Base * threat.RelationFactor * (threat.Ideology - 1)).ToString("0.######"), threat.Value.ToString("0.######"), maximum.ToString("0.######"),
                result.Political.ToString("0.######"), saturation.Count.ToString("0.######"), saturation.Value.ToString("0.######"), bonus.ToString("0.######"), result.Cost.ToString("0.######"), result.Utility.ToString("0.######"),
                result.Limit.ToString("0.######"), result.Weight, result.Price, OfferVoteFailure(result.Failure));

        /// <summary>Emit a bounded AI round summary through existing MCM file severity and kingdom scope.</summary>
        internal static void NegotiationRound(SettlementClaimantDecision d, int round, int attempted, int accepted, int declined)
        {
            try
            {
                if (!NegotiationAllowed(d.ProposerClan, null, d.Kingdom.StringId)) return;
                ModLogger.FileInfo(T("{=MP_NegotiationRound}[Fief negotiation] {V0}, kingdom vote over {V1}, round {V2}: {V3} monetary offers were evaluated, {V4} accepted and {V5} declined. Detailed arithmetic requires Debug file logging and council calculation details.",
                    d.Kingdom.Name, d.Settlement.Name, round, attempted, accepted, declined));
            }
            catch { }
        }

        /// <summary>Record the already computed alternative without evaluating another candidate.</summary>
        internal static string OfferAlternative(Clan candidate, SettlementSupport support) =>
            T("{=MP_OfferAlternative}Unpaid support for {V0} scores {V1}; political benefit is {V2}, fief adjustment is {V3}, influence cost is {V4}, and the voter could cast {V5} votes for {V6} influence. Voting assessment: {V7}.",
                candidate.Name, support.Utility.ToString("0.###"), support.Political.ToString("0.###"),
                (support.Benefit - support.Political).ToString("0.###"), support.Cost.ToString("0.###"),
                support.Weight, support.Price, OfferVoteFailure(support.Failure));

        internal static string OfferIncumbent(string choice, double baseline, int[] quotes, double personality) =>
            T("{=MP_OfferIncumbent}Before comparing other candidates, the current choice is {V0} and scores {V1}. The recipient's influence spending factor is {V2}. One through four votes cost {V3}, {V4}, {V5}, and {V6} influence respectively.",
                choice, baseline.ToString("0.###"), personality.ToString("0.###"), quotes[1], quotes[2], quotes[3], quotes[4]);

        internal static string OfferChoice(ClanVote vote, bool applying) => applying
            ? T("{=MP_OfferChoiceSelf}retaining the recipient's candidacy")
            : vote?.Target == null ? T("{=MP_OfferChoiceAbstain}abstaining")
            : T("{=MP_OfferChoiceSupport}supporting {V0} with {V1} votes and {V2} influence", vote.Target.Name, vote.VoteWeight, vote.Influence);

        internal static string OfferInputs(double maximum, double playerThreat, SettlementFiefSaturation saturation,
            double willingness, int payerGold, int initialBudget, int available) =>
            T("{=MP_OfferInputs}The maximum threat is {V0}; the player's threat is {V1}. The fief count adjustment is {V2}, and the fief value adjustment is {V3}. The player's claim willingness is {V4}, funds are {V5} denars, original negotiation budget is {V6} denars, and the amount currently available is {V7} denars.",
                maximum.ToString("0.###"), playerThreat.ToString("0.###"), saturation.Count.ToString("0.###"),
                saturation.Value.ToString("0.###"), willingness.ToString("0.###"), payerGold, initialBudget, available);

        /// <summary>Explain a single quote at the spending ceiling without rerunning any mutation.</summary>
        internal static string OfferCalculation(bool live, int round, int cap, int wealth, double influence,
            double baseline, double bonus, SettlementSupport support, int minimum)
        {
            string phase = live && round == 0 ? T("{=MP_QuoteAssessment}the submitted support assessment") : live ? T("{=MP_OfferRound}faction meeting round {V0}", round)
                : T("{=MP_OfferBeforeMeeting}before the faction meeting");
            string price = minimum < 0 ? T("{=MP_OfferNoPrice}No acceptable price was found within the budget.")
                : T("{=MP_OfferMinimum}The minimum acceptable price is {V0} denars.", minimum);
            return T("{=MP_OfferCalculation}During {V0}, the spending limit is {V1} denars. The recipient has {V2} denars and {V3} influence. Their best existing choice scores {V4}. At the spending limit, support has a base benefit of {V5}, a gold bonus of {V6}, and a net score of {V7}. The recipient would invest up to {V8} influence, casting {V9} votes for {V10} influence. Voting assessment: {V11}. {V12}",
                phase, cap, wealth, influence.ToString("0.###"), baseline.ToString("0.###"), support.Benefit.ToString("0.###"),
                bonus.ToString("0.###"), support.Utility.ToString("0.###"), support.Limit.ToString("0.###"), support.Weight,
                support.Price, OfferVoteFailure(support.Failure), price);
        }

        /// <summary>Describe a read-only score at the full offer; the transaction actually compares minimum prices.</summary>
        internal static string OfferSubmittedScore(int gift, double baseline, double bonus, SettlementSupport support) =>
            T("{=MP_OfferActualScore}For reference, treating the full offer of {V0} denars as payment for this single fief gives a political score of {V1}, a fief adjustment of {V2}, a base benefit of {V3}, a gold bonus of {V4}, and a subjective influence cost of {V5}. The resulting score is {V6}; it must exceed {V7}, and the recipient must be able to cast a vote. The recipient would invest up to {V8} influence and cast {V9} votes for {V10} influence. Voting assessment: {V11}. This score is diagnostic; the actual decision compares the offer with the minimum price.",
                gift, support.Political.ToString("0.###"), (support.Benefit - support.Political).ToString("0.###"),
                support.Benefit.ToString("0.###"), bonus.ToString("0.###"), support.Cost.ToString("0.###"),
                support.Utility.ToString("0.###"), Math.Max(0, baseline).ToString("0.###"), support.Limit.ToString("0.###"),
                support.Weight, support.Price, OfferVoteFailure(support.Failure));

        /// <summary>Describe the score and ballot actually selected at the minimum price.</summary>
        internal static string OfferMinimumScore(int minimum, double bonus, SettlementSupport support) =>
            T("{=MP_OfferMinimumScore}At the minimum price of {V0} denars, the gold bonus is {V1}, the subjective influence cost is {V2}, and the net score is {V3}. This selects {V4} votes costing {V5} influence.",
                minimum, bonus.ToString("0.###"), support.Cost.ToString("0.###"), support.Utility.ToString("0.###"), support.Weight, support.Price);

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
            Write(T("{=MP_OfferPayment}{V0} paid {V1} of {V2} {V3} denars for fief support. The payer's funds changed from {V4} to {V5}; the recipient's funds changed from {V6} to {V7}. The payment is not refunded if cancelled.",
                payer.Name, recipient.Name, target.Name, gift, before, payer.Gold, received, recipient.Gold));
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
