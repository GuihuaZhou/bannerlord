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
                "Claim" => "{=MP_ClaimAccepted}[Settlement Allocation] The player claimed {SETTLEMENT} in {KINGDOM}. Election in {DAYS} days.",
                "TimedOut" => "{=MP_ClaimTimedOut}[Settlement Allocation] The claim window for {SETTLEMENT} in {KINGDOM} expired. Election in {DAYS} days.",
                _ => "{=MP_ClaimElectionScheduled}[Settlement Allocation] The election for {SETTLEMENT} in {KINGDOM} is scheduled in {DAYS} days. reason={REASON}"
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

            foreach (var vote in result.Votes)
            {
                var text = ElectionText(decision, "{=MP_ElectionVote}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {VOTER} supports {TARGET}. basis={BASIS} influence={INFLUENCE} votes={VOTES}");
                var basis = new TextObject(vote.ClaimBudget.HasValue
                    ? "{=MP_ElectionBudget}claim budget {VALUE}"
                    : "{=MP_ElectionCooperation}cooperation {VALUE}");
                basis.SetTextVariable("VALUE", (vote.ClaimBudget ?? vote.CooperationScore ?? 0f).ToString("0.##"));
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
