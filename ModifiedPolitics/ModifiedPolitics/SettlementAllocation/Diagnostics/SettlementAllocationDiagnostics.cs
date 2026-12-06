// Settlement allocation diagnostics observe the native decision without changing campaign state.
using System;
using System.Linq;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Localization;

namespace ModifiedPolitics.SettlementAllocation.Diagnostics
{
    internal static class SettlementAllocationDiagnostics
    {
        /// <summary>Formats the recorded AI inputs and outcome without querying the campaign models again.</summary>
        private static void LogApplication(SettlementClaimantDecision decision, SettlementClaimEvaluation evaluation)
        {
            var text = ElectionText(decision, "{=MP_ClaimEvaluation}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {CLAN}, influence={INFLUENCE}, calculating={TRAIT}, holdings={HOLDINGS}, reachable={REACHABLE}, travelDays={DAYS}, economicValue={ECONOMY}, culture={CULTURE}, distance={DISTANCE}, clanValue={VALUE}, threshold={THRESHOLD}, decision={DECISION}, tier={TIER}, cost={COST}, reason={REASON}, invalidQuote={INVALID}");
            var value = evaluation.Value;
            string unavailable = new TextObject("{=MP_ClaimNotApplicable}Not applicable").ToString();
            text.SetTextVariable("CLAN", evaluation.Clan.Name);
            text.SetTextVariable("INFLUENCE", evaluation.Influence.ToString("0.##"));
            text.SetTextVariable("TRAIT", evaluation.Calculating);
            text.SetTextVariable("HOLDINGS", value.Holdings);
            text.SetTextVariable("REACHABLE", value.ReachableHoldings);
            text.SetTextVariable("DAYS", value.TravelDays?.ToString("0.##") ?? unavailable);
            text.SetTextVariable("ECONOMY", value.EconomicValue.ToString("0.##"));
            text.SetTextVariable("CULTURE", value.CultureMultiplier.ToString("0.##"));
            text.SetTextVariable("DISTANCE", value.DistanceMultiplier.ToString("0.##"));
            text.SetTextVariable("VALUE", value.ClanValue.ToString("0.##"));
            text.SetTextVariable("THRESHOLD", evaluation.Threshold?.ToString("0.##") ?? unavailable);
            text.SetTextVariable("DECISION", new TextObject(evaluation.ShouldApply ? "{=MP_ClaimApply}Apply" : "{=MP_ClaimDecline}Decline"));
            text.SetTextVariable("TIER", evaluation.Weight);
            text.SetTextVariable("COST", evaluation.Cost);
            text.SetTextVariable("REASON", evaluation.Reason.ToString());
            text.SetTextVariable("INVALID", evaluation.InvalidQuote ? 1 : 0);
            ModLogger.FileDebug(text.ToString());
        }

        internal static void Queued(SettlementClaimantDecision decision) =>
            Write(decision, "{=MP_AllocationQueued}[Settlement Allocation] {SETTLEMENT} in {KINGDOM} entered the managed allocation queue.");

        internal static void Cancelled(SettlementClaimantDecision decision, string reason) =>
            Write(decision, "{=MP_AllocationCancelled}[Settlement Allocation] Allocation of {SETTLEMENT} in {KINGDOM} was cancelled. reason={REASON}", reason);

        /// <summary>Logs transitions in the player kingdom with the current native trigger time.</summary>
        internal static void ClaimStage(SettlementClaimantDecision decision, string reason)
        {
            var template = reason switch
            {
                "Pending" => "{=MP_ClaimPending}[Settlement Allocation] The {SETTLEMENT} claim window in {KINGDOM} closes in {DAYS} days.",
                "NoticeCreated" => "{=MP_ClaimNoticeCreated}[Settlement Allocation] A claim notice was issued for {SETTLEMENT} in {KINGDOM}.",
                "Claim" => "{=MP_ClaimAccepted}[Settlement Allocation] The player claimed {SETTLEMENT} in {KINGDOM}. Voting is open and closes in {DAYS} days.",
                "TimedOut" => "{=MP_ClaimTimedOut}[Settlement Allocation] The claim window for {SETTLEMENT} in {KINGDOM} expired. Voting is open and closes in {DAYS} days.",
                _ => "{=MP_ClaimElectionScheduled}[Settlement Allocation] Voting for {SETTLEMENT} in {KINGDOM} is open and closes in {DAYS} days. reason={REASON}"
            };
            Write(decision, template, reason);
        }

        /// <summary>Reports a native time update failure without repeating the mutation.</summary>
        internal static void TimeFailed(SettlementClaimantDecision decision, Exception exception) =>
            Write(decision, "{=MP_ClaimTimeFailed}[Settlement Allocation] Could not update the date for {SETTLEMENT} in {KINGDOM}. error={REASON}",
                exception.GetType().Name, true);

        /// <summary>Reports the snapshot once without recalculating choices or scoring relations.</summary>
        internal static void ElectionPrepared(SettlementElectionResult result)
        {
            var decision = result.Decision;
            if (!IsPlayerKingdom(decision))
                return;

            var status = new TextObject(result.RequiresPlayerVote
                ? "{=MP_ElectionPending}Provisional (awaiting player vote)"
                : "{=MP_ElectionComplete}Ordinary voting complete");
            var prepared = ElectionText(decision, "{=MP_ElectionPrepared}[Settlement Allocation] {KINGDOM} prepared the election for {SETTLEMENT}. eligible={ELIGIBLE} claimants={CLAIMANTS} voters={VOTERS} status={STATUS}");
            prepared.SetTextVariable("ELIGIBLE", result.EligibleClans.Count);
            prepared.SetTextVariable("CLAIMANTS", result.ClaimantClans.Count);
            prepared.SetTextVariable("VOTERS", result.EligibleVoters.Count);
            prepared.SetTextVariable("STATUS", status);
            ModLogger.FileInfo(prepared.ToString());

            foreach (var evaluation in result.AiClaimEvaluations)
                LogApplication(decision, evaluation);

            foreach (var vote in result.Votes)
            {
                var text = ElectionText(decision, "{=MP_ElectionVote}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {VOTER} supports {TARGET}. basis={BASIS} influence={INFLUENCE} votes={VOTES}");
                var basis = new TextObject(vote.Target == null
                    ? "{=MP_ElectionAbstain}Abstention"
                    : vote.Voter == vote.Target
                        ? "{=MP_ElectionSelfClaim}Self-claim"
                        : "{=MP_ElectionCooperation}cooperation {VALUE}");
                basis.SetTextVariable("VALUE", (vote.CooperationScore ?? 0f).ToString("0.##"));
                text.SetTextVariable("VOTER", vote.Voter.Name);
                text.SetTextVariable("TARGET", vote.Target?.Name ?? new TextObject("{=MP_ElectionAbstain}Abstention"));
                text.SetTextVariable("BASIS", basis);
                text.SetTextVariable("INFLUENCE", vote.Influence);
                text.SetTextVariable("VOTES", vote.VoteWeight);
                ModLogger.FileDebug(text.ToString());
            }

            var tally = ElectionText(decision, "{=MP_ElectionTally}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {STATUS}, total votes={VOTES}, tally={TALLY}, leading clans={LEADERS}");
            var none = new TextObject("{=MP_ElectionNone}None").ToString();
            tally.SetTextVariable("STATUS", status);
            tally.SetTextVariable("VOTES", result.TotalVotes);
            tally.SetTextVariable("TALLY", result.ClaimantClans.Count == 0 ? none :
                string.Join(", ", result.ClaimantClans.Select(clan => $"{clan.Name} {result.GetVoteCount(clan)} ({result.GetSupportRate(clan):0.##}%)")));
            tally.SetTextVariable("LEADERS", result.HighestVoteClans.Count == 0 ? none :
                string.Join(", ", result.HighestVoteClans.Select(clan => clan.Name.ToString())));
            ModLogger.FileInfo(tally.ToString());
        }

        /// <summary>Reports a failed calculation without exposing a partial snapshot.</summary>
        internal static void ElectionFailed(SettlementClaimantDecision decision, Exception exception) =>
            Write(decision, "{=MP_ElectionFailed}[Settlement Allocation] {KINGDOM} could not prepare the election for {SETTLEMENT}. error={REASON}", exception.ToString(), true);

        /// <summary>Logs the ruling and its precomputed effects for the player's kingdom.</summary>
        internal static void ResolutionPlanned(SettlementResolutionResult plan)
        {
            var decision = plan.Election.Decision;
            if (!IsPlayerKingdom(decision))
                return;

            var text = ElectionText(decision, "{=MP_ResolutionPlanned}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {RULER} selected {RECIPIENT}. council={COUNCIL} support={RATE}% override cost={COST}");
            text.SetTextVariable("RULER", plan.Ruler.Name);
            text.SetTextVariable("RECIPIENT", plan.Recipient.Name);
            text.SetTextVariable("COUNCIL", plan.Recommended?.Name ?? new TextObject("{=MP_ElectionNone}None"));
            text.SetTextVariable("RATE", plan.Recommended == null ? "0" : plan.Election.GetSupportRate(plan.Recommended).ToString("0.##"));
            text.SetTextVariable("COST", plan.OverrideCost);
            ModLogger.FileInfo(text.ToString());

            foreach (var score in plan.Scores)
            {
                var detail = ElectionText(decision, "{=MP_ResolutionScore}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {RULER} scored {CLAN} at {SCORE}.");
                detail.SetTextVariable("RULER", plan.Ruler.Name);
                detail.SetTextVariable("CLAN", score.Key.Name);
                detail.SetTextVariable("SCORE", score.Value.ToString("0.##"));
                ModLogger.FileDebug(detail.ToString());
            }

            foreach (var cost in plan.Costs)
            {
                var detail = ElectionText(decision, "{=MP_ResolutionCost}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {CLAN} pays {COST} influence.");
                detail.SetTextVariable("CLAN", cost.Key.Name);
                detail.SetTextVariable("COST", cost.Value);
                ModLogger.FileDebug(detail.ToString());
            }

            foreach (var change in plan.Relations)
            {
                var detail = ElectionText(decision, "{=MP_ResolutionRelation}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {VOTER} and {CANDIDATE}, relation delta={DELTA}.");
                detail.SetTextVariable("VOTER", change.Voter.Name);
                detail.SetTextVariable("CANDIDATE", change.Candidate.Name);
                detail.SetTextVariable("DELTA", change.Delta);
                ModLogger.FileDebug(detail.ToString());
            }
        }

        /// <summary>Reports successful native completion after its callback returns.</summary>
        internal static void ResolutionCompleted(SettlementResolutionResult plan)
        {
            if (!IsPlayerKingdom(plan.Election.Decision))
                return;

            var text = ElectionText(plan.Election.Decision, "{=MP_ResolutionCompleted}[Settlement Allocation] {KINGDOM} awarded {SETTLEMENT} to {RECIPIENT}.");
            text.SetTextVariable("RECIPIENT", plan.Recipient.Name);
            if (plan.Recommended != null && !plan.Election.HighestVoteClans.Contains(plan.Recipient))
            {
                text = ElectionText(plan.Election.Decision, "{=MP_ResolutionOverride}[Settlement Allocation] {KINGDOM} awarded {SETTLEMENT} to {RECIPIENT} over council choice {COUNCIL}. override cost={COST}");
                text.SetTextVariable("RECIPIENT", plan.Recipient.Name);
                text.SetTextVariable("COUNCIL", plan.Recommended.Name);
                text.SetTextVariable("COST", plan.OverrideCost);
            }

            ModLogger.Notice(text.ToString());
        }

        /// <summary>Reports a failed validation without repeating the attempt.</summary>
        internal static void ResolutionRejected(SettlementClaimantDecision decision, string reason)
        {
            if (!IsPlayerKingdom(decision))
                return;

            var text = ElectionText(decision, "{=MP_ResolutionRejected}[Settlement Allocation] {KINGDOM} could not resolve {SETTLEMENT}. reason={REASON}");
            text.SetTextVariable("REASON", reason);
            ModLogger.FileWarn(text.ToString());
        }

        /// <summary>Reports the last attempted native stage, which may have notified listeners before throwing.</summary>
        internal static void ResolutionFailed(SettlementClaimantDecision decision, string stage, Exception exception)
        {
            if (!IsPlayerKingdom(decision))
                return;

            var text = ElectionText(decision, "{=MP_ResolutionFailed}[Settlement Allocation] {KINGDOM} failed to resolve {SETTLEMENT}. stage={STAGE} error={ERROR}");
            text.SetTextVariable("STAGE", stage);
            text.SetTextVariable("ERROR", exception.ToString());
            ModLogger.FileError(text.ToString());
        }


        /// <summary>Logs explicit player interactions and notification issuance once at their call sites.</summary>
        internal static void PlayerElectionAction(SettlementClaimantDecision decision, string action, Clan target, int cost, int weight)
        {
            if (!IsPlayerKingdom(decision))
                return;

            var text = ElectionText(decision, action switch
            {
                "AutomaticDeadline" => "{=MP_ElectionDeadlineStarted}[Settlement Allocation] The council vote deadline arrived for {SETTLEMENT} in {KINGDOM}; resolving without a player vote.",
                "ForcedEntry" => "{=MP_ElectionForcedStarted}[Settlement Allocation] The ruler opened the required allocation of {SETTLEMENT} in {KINGDOM}.",
                "Opened" => "{=MP_ElectionUiOpened}[Settlement Allocation] Opened the allocation of {SETTLEMENT} in {KINGDOM}.",
                _ => "{=MP_ElectionVoteConfirmed}[Settlement Allocation] The player chose {TARGET} for {SETTLEMENT} in {KINGDOM}, committing {COST} influence for {VOTES} votes."
            });
            text.SetTextVariable("TARGET", target?.Name ?? new TextObject("{=MP_ElectionAbstain}Abstention"));
            text.SetTextVariable("COST", cost);
            text.SetTextVariable("VOTES", weight);
            if (action == "Opened")
                ModLogger.FileDebug(text.ToString());
            else
                ModLogger.FileInfo(text.ToString());
        }

        private static bool IsPlayerKingdom(SettlementClaimantDecision decision) =>
            Clan.PlayerClan?.Kingdom != null && decision.Kingdom == Clan.PlayerClan.Kingdom;

        private static TextObject ElectionText(SettlementClaimantDecision decision, string template)
        {
            var text = new TextObject(template);
            text.SetTextVariable("SETTLEMENT", decision.Settlement.Name);
            text.SetTextVariable("KINGDOM", decision.Kingdom.Name);
            return text;
        }


        private static void Write(SettlementClaimantDecision decision, string template, string reason = null, bool error = false)
        {
            if (!IsPlayerKingdom(decision))
                return;

            var text = new TextObject(template);
            text.SetTextVariable("SETTLEMENT", decision.Settlement.Name);
            text.SetTextVariable("KINGDOM", decision.Kingdom.Name);
            if (reason != null)
                text.SetTextVariable("REASON", reason);
            text.SetTextVariable("DAYS", Math.Max(0f, decision.TriggerTime.RemainingDaysFromNow).ToString("0.0"));
            if (error)
                ModLogger.FileError(text.ToString());
            else
                ModLogger.FileInfo(text.ToString());
        }
    }
}
