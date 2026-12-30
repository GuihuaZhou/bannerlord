// Settlement allocation diagnostics observe the native decision without changing campaign state.
using System;
using ModifiedPolitics.SettlementAllocation.Models;
using System.Linq;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.Tool;
using ModifiedPolitics.Utils;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Localization;

namespace ModifiedPolitics.SettlementAllocation.Diagnostics
{
    internal static class SettlementAllocationDiagnostics
    {
        /// <summary>Formats the recorded AI inputs and outcome without querying the campaign models again.</summary>
        private static void LogApplication(SettlementElectionResult result, SettlementClaimEvaluation evaluation)
        {
            var inputs = result.Power.GetInputs(evaluation.Clan);
            var text = ElectionText(result.Decision, "{=MP_ClaimEvaluation}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {CLAN}, adults {ADULTS}, holdings {HOLDINGS}, influence {INFLUENCE}, willingness {WILLINGNESS}, decision {DECISION}, tier {TIER}, cost {COST}. {CHECK}.");
            text.SetTextVariable("CLAN", evaluation.Clan.Name);
            text.SetTextVariable("ADULTS", inputs.Adults);
            text.SetTextVariable("HOLDINGS", inputs.Holdings);
            text.SetTextVariable("INFLUENCE", FormatPoliticalValue(inputs.Influence));
            text.SetTextVariable("WILLINGNESS", FormatPoliticalValue(evaluation.Willingness));
            text.SetTextVariable("DECISION", new TextObject(evaluation.Reason switch
            {
                SettlementClaimReason.Landless => "{=MP_FiefLogLandless}landless and eligible even at zero votes",
                SettlementClaimReason.Unwilling => "{=MP_FiefLogUnwilling}unwilling to apply",
                SettlementClaimReason.NoPayablePositiveTier => "{=MP_FiefLogUnaffordable}no affordable tier",
                _ => "{=MP_FiefLogClaimApplied}applied"
            }));
            text.SetTextVariable("CHECK", evaluation.QuoteAttempts.Count == 0
                ? new TextObject("{=MP_FiefLogNoQuote}No quote requested").ToString()
                : SettlementLogText.Join(evaluation.QuoteAttempts.Select(q => Quote(q.Weight, q.Cost, q.Result))));
            text.SetTextVariable("TIER", evaluation.Weight);
            text.SetTextVariable("COST", evaluation.Cost);
            ModLogger.FileDebug(text.ToString());
        }

        /// <summary>Keep applications separate from the post-council shortlist and the survivors of kingdom voting.</summary>
        private static void LogApplicationSummary(SettlementElectionResult result, bool playerApplied)
        {
            var assessments = result.AiClaimEvaluations;
            bool eligible = result.EligibleClans.Contains(Clan.PlayerClan);
            var summary = ElectionText(result.Decision, "{=MP_ClaimThresholdSummary}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: value {ECONOMY}. Of {COUNT} AI clans, {LANDLESS} landless and {LANDED} landed clans applied, {BELOW} declined and {UNPAYABLE} could not afford a vote. {INVALID} encountered invalid quotes. {PLAYER}Total applications {APPLICATIONS}, entering kingdom bargaining {SHORTLIST}, final candidates {FINAL}.");
            summary.SetTextVariable("ECONOMY", FormatPoliticalValue(result.Power?.TargetEconomy));
            summary.SetTextVariable("COUNT", assessments.Count);
            summary.SetTextVariable("LANDLESS", assessments.Count(row => row.Reason == SettlementClaimReason.Landless));
            summary.SetTextVariable("LANDED", assessments.Count(row => row.Reason == SettlementClaimReason.Applied));
            summary.SetTextVariable("BELOW", assessments.Count(row => row.Reason == SettlementClaimReason.Unwilling));
            summary.SetTextVariable("UNPAYABLE", assessments.Count(row => row.Reason == SettlementClaimReason.NoPayablePositiveTier));
            summary.SetTextVariable("INVALID", assessments.Count(row => row.InvalidQuote));
            summary.SetTextVariable("PLAYER", eligible
                ? new TextObject(playerApplied ? "{=MP_ClaimYes}The player applied. " : "{=MP_ClaimNo}The player did not apply. ").ToString()
                : "");
            summary.SetTextVariable("APPLICATIONS", assessments.Count(row => row.ShouldApply) + (eligible && playerApplied ? 1 : 0));
            summary.SetTextVariable("SHORTLIST", result.Simulation.InitialCandidates.Count);
            summary.SetTextVariable("FINAL", result.ClaimantClans.Count);
            ModLogger.FileInfo(summary.ToString());
        }

        /// <summary>Reports the frozen political inputs and each voter's decision-time support.</summary>
        private static void LogCooperation(SettlementElectionResult result)
        {
            var decision = result.Decision;
            var power = result.Power;
            if (power != null && ModLogger.CanWriteToFile(LogLevel.Debug))
            {
                var summary = ElectionText(decision, "{=MP_PoliticalPowerSummary}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: clans={COUNT}, target economy={ECONOMY}, current mean={CURRENT}, projected mean={PROJECTED}");
                summary.SetTextVariable("COUNT", result.EligibleVoters.Count);
                summary.SetTextVariable("ECONOMY", FormatPoliticalValue(power.TargetEconomy));
                summary.SetTextVariable("CURRENT", FormatPoliticalValue(power.Mean(false)));
                summary.SetTextVariable("PROJECTED", FormatPoliticalValue(power.Mean(true)));
                ModLogger.FileDebug(summary.ToString());

                foreach (var clan in result.EligibleVoters)
                {
                    var row = power.GetInputs(clan);
                    double relative = power.Relative(clan);
                    var text = ElectionText(decision, "{=MP_ClanPoliticalPower}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {CLAN}, economy={ECONOMY}, holdings={HOLDINGS}, influence={INFLUENCE}, adults={ADULTS}, power={POWER}, relative={RELATIVE}, strength={STRENGTH}");
                    text.SetTextVariable("CLAN", clan.Name);
                    text.SetTextVariable("ECONOMY", FormatPoliticalValue(row.Economy));
                    text.SetTextVariable("INFLUENCE", FormatPoliticalValue(row.Influence));
                    text.SetTextVariable("HOLDINGS", row.Holdings);
                    text.SetTextVariable("ADULTS", row.Adults);
                    text.SetTextVariable("POWER", FormatPoliticalValue(power.Share(clan)));
                    text.SetTextVariable("RELATIVE", FormatPoliticalValue(relative));
                    text.SetTextVariable("STRENGTH", new TextObject(relative < 0.5 ? "{=MP_PowerVeryWeak}Very weak" :
                        relative < 0.75 ? "{=MP_PowerWeak}Weak" : relative < 1.5 ? "{=MP_PowerAverage}Average" :
                        relative < 2.5 ? "{=MP_PowerStrong}Strong" : "{=MP_PowerVeryStrong}Very strong"));
                    ModLogger.FileDebug(text.ToString());
                }
            }

            MultiRoundCooperation(result);
        }

        /// <summary>Only formal preparation produces per-round evidence, at the file debug level.</summary>
        private static void MultiRoundCooperation(SettlementElectionResult result)
        {
            var run = result.Simulation;
            if (run == null || !ModLogger.CanWriteToFile(LogLevel.Debug)) return;
            var summary = ElectionText(result.Decision, "{=MP_CooperationFinished}[Fief cooperation] {KINGDOM} / {SETTLEMENT}: algorithm=MultiRoundCooperationV2, rounds={ROUNDS}, reason={REASON}, positive={POSITIVE}, abstentions={ABSTAIN}, fixed player={PLAYER}, waiting confirmation={WAITING}, initial order={CANDIDATES}, remaining={SURVIVORS}.");
            summary.SetTextVariable("CANDIDATES", SettlementLogText.Join(run.InitialCandidates.Select(clan => clan.Name.ToString())));
            summary.SetTextVariable("SURVIVORS", run.RemainingCandidates.Count == 0
                ? new TextObject("{=MP_ElectionNone}None").ToString()
                : SettlementLogText.Join(run.RemainingCandidates.Select(clan => clan.Name.ToString())));
            summary.SetTextVariable("ROUNDS", run.Rounds.Count);
            summary.SetTextVariable("REASON", SettlementLogText.Reason(run.Reason));
            summary.SetTextVariable("POSITIVE", run.Votes.Count(vote => vote.VoteWeight > 0));
            summary.SetTextVariable("ABSTAIN", run.Votes.Count(vote => vote.VoteWeight == 0));
            summary.SetTextVariable("PLAYER", new TextObject(result.PreparedPlayerVote != null
                ? "{=MP_FiefFlagLockedYes}Player ballot locked" : "{=MP_FiefFlagLockedNo}No fixed player ballot"));
            summary.SetTextVariable("WAITING", new TextObject(result.RequiresPlayerVote
                ? "{=MP_FiefFlagWaitingYes}Awaiting player vote" : "{=MP_FiefFlagWaitingNo}No further confirmation required"));
            ModLogger.FileDebug(summary.ToString());
            foreach (var round in run.Rounds)
            {
                var text = ElectionText(result.Decision, "{=MP_CooperationRound}[Fief cooperation] {KINGDOM} / {SETTLEMENT}: round={ROUND}, order={ORDER}, start={BEFORE}, end={AFTER}, changes={CHANGES}.");
                text.SetTextVariable("ROUND", round.Number);
                text.SetTextVariable("ORDER", SettlementLogText.Join(round.Order.Select(clan => clan.Name.ToString())));
                text.SetTextVariable("BEFORE", Tally(run, round.Before));
                text.SetTextVariable("AFTER", Tally(run, round.After));
                text.SetTextVariable("CHANGES", round.Changes);
                ModLogger.FileDebug(text.ToString());
            }
            foreach (var row in run.Decisions)
            {
                if (row.Reason == "BlocWithdrawal")
                {
                    var exit = ElectionText(result.Decision,
                        "{=MP_CouncilWithdrawalReason}[Fief allocation] In {KINGDOM}, {VOTER} withdrew from the contest for {SETTLEMENT} in round {ROUND}. {SELF}Bloc members abstain. Independent clans may negotiate again.");
                    exit.SetTextVariable("VOTER", row.Vote.Voter.Name);
                    exit.SetTextVariable("ROUND", row.Round);
                    exit.SetTextVariable("SELF", Projection(row.Self.Value));
                    ModLogger.FileDebug(exit.ToString());
                    continue;
                }
                bool retained = row.Reason == "RetainClaim" || row.Reason == "LandlessClaim";
                var text = ElectionText(result.Decision, retained
                    ? "{=MP_FiefLogKeep}[Fief cooperation] {KINGDOM} / {SETTLEMENT} round {ROUND}, turn {ORDER}: {VOTER} keeps {VOTES} votes costing {COST}. {SELF}{REASON}."
                    : "{=MP_CooperationDecision}[Fief cooperation] {KINGDOM} / {SETTLEMENT} round {ROUND}, turn {ORDER}: {VOTER} changed from {OLD} to {CHOSEN}. {REASON}. {SELF}{REVOKED}Highest threat {MAX_THREAT}, available influence {STOCK}. {REJECTED}{DETAIL}Quotes: {QUOTES}.");
                text.SetTextVariable("ROUND", row.Round);
                text.SetTextVariable("ORDER", row.Order);
                text.SetTextVariable("VOTER", row.Vote.Voter.Name);
                text.SetTextVariable("REASON", row.Influence <= 0 && !retained
                    ? new TextObject("{=MP_FiefLogBroke}No influence is available for a supporting vote").ToString()
                    : SettlementLogText.Reason(row.Reason));
                text.SetTextVariable("SELF", row.Self.HasValue
                    ? new TextObject(retained ? "{=MP_FiefLogRetain}Current standing: {SELF}" : "{=MP_FiefLogExit}Withdrew with {SELF}")
                        .SetTextVariable("SELF", Projection(row.Self.Value)).ToString() : string.Empty);
                if (retained)
                {
                    text.SetTextVariable("VOTES", row.Vote.VoteWeight);
                    text.SetTextVariable("COST", row.Vote.Influence);
                }
                else
                {
                    text.SetTextVariable("OLD", Intent(row.OldVote));
                    text.SetTextVariable("CHOSEN", Intent(row.Vote));
                    text.SetTextVariable("REVOKED", row.Revoked.Count == 0 ? string.Empty :
                        new TextObject("{=MP_FiefLogRevoke}Support revoked for {NAMES}. ")
                            .SetTextVariable("NAMES", SettlementLogText.Join(row.Revoked.Select(c => c.Name.ToString()))).ToString());
                    text.SetTextVariable("REJECTED", row.Rejected == 0 ? string.Empty :
                        new TextObject("{=MP_FiefLogExcluded}{COUNT} candidates were outside rank or gap limits. ")
                            .SetTextVariable("COUNT", row.Rejected).ToString());
                    text.SetTextVariable("STOCK", FormatPoliticalValue(row.Influence));
                    text.SetTextVariable("MAX_THREAT", FormatPoliticalValue(row.MaxThreat));
                    text.SetTextVariable("DETAIL", CooperationDetail(row));
                    text.SetTextVariable("QUOTES", SettlementLogText.Join(row.Quotes.Split(',').Select(Quote)));
                }
                ModLogger.FileDebug(text.ToString());
            }
            if (result.PreparedPlayerVote != null)
            {
                var text = ElectionText(result.Decision, "{=MP_FixedPlayerIntent}[Fief cooperation] {KINGDOM} / {SETTLEMENT}: player={PLAYER}, fixed={VOTE}, awaiting confirmation={WAITING}.");
                text.SetTextVariable("PLAYER", result.PreparedPlayerVote.Voter.Name);
                text.SetTextVariable("VOTE", Intent(result.PreparedPlayerVote));
                text.SetTextVariable("WAITING", new TextObject(result.RequiresPlayerVote
                    ? "{=MP_FiefFlagWaitingYes}Awaiting player vote" : "{=MP_FiefFlagWaitingNo}No further confirmation required"));
                ModLogger.FileDebug(text.ToString());
            }
        }

        /// <summary>Report only computed options. A retained claim never enters the utility comparison.</summary>
        private static string CooperationDetail(SettlementCooperation row)
        {
            if (row.Best == null || !row.Projection.HasValue) return string.Empty;
            var text = new TextObject("{=MP_FiefLogOptions}Best option: {BEST}. Projected: {PROJECTED}Previous net {OLD_U}, best net {BEST_U}. Political benefit {POLITICAL}, count adjustment {COUNT_ADJ}, value adjustment {VALUE_ADJ}, total {BENEFIT}, subjective cost {SUBJECTIVE}, budget {LIMIT}. ");
            text.SetTextVariable("BEST", Intent(row.Best));
            text.SetTextVariable("PROJECTED", Projection(row.Projection.Value));
            text.SetTextVariable("OLD_U", row.OldUtility.ToString("0.######"));
            text.SetTextVariable("BEST_U", row.BestUtility.ToString("0.######"));
            text.SetTextVariable("POLITICAL", row.PoliticalBenefit.ToString("0.######"));
            text.SetTextVariable("COUNT_ADJ", row.Saturation.Count.ToString("0.######"));
            text.SetTextVariable("VALUE_ADJ", row.Saturation.Value.ToString("0.######"));
            text.SetTextVariable("BENEFIT", row.Benefit.ToString("0.######"));
            text.SetTextVariable("SUBJECTIVE", row.Subjective.ToString("0.######"));
            text.SetTextVariable("LIMIT", row.Limit.ToString("0.######"));
            return text.ToString();
        }

        private static string Projection(SettlementVoteProjection value) =>
            new TextObject(value.Rank == 5 ? "{=MP_FiefLogEliminated}{VOTES} votes, rank five or worse, gap {GAP}. " :
                "{=MP_FiefLogProjection}{VOTES} votes, rank {RANK}, gap {GAP}, limit {LIMIT}. ")
                .SetTextVariable("VOTES", value.Votes).SetTextVariable("RANK", value.Rank)
                .SetTextVariable("GAP", value.Gap).SetTextVariable("LIMIT", value.Limit).ToString();

        private static string Intent(ClanVote vote)
        {
            if (vote?.Target == null || vote.VoteWeight == 0)
                return new TextObject("{=MP_FiefLogAbstain}abstain").ToString();
            return new TextObject(vote.Target == vote.Voter
                    ? "{=MP_FiefLogSelfVote}cast {VOTES} votes for itself for {COST} influence"
                    : "{=MP_FiefLogBallot}support {CLAN} with {VOTES} votes for {COST} influence")
                .SetTextVariable("CLAN", vote.Target.Name).SetTextVariable("VOTES", vote.VoteWeight)
                .SetTextVariable("COST", vote.Influence).ToString();
        }

        // Round vectors keep their initial order even after a candidate withdraws.
        private static string Tally(SettlementCooperationResult run, System.Collections.Generic.IReadOnlyList<int> votes) =>
            SettlementLogText.Join(run.InitialCandidates.Select((clan, index) =>
                new TextObject("{=MP_FiefLogScore}{NAME} has {VOTES} votes")
                    .SetTextVariable("NAME", clan.Name).SetTextVariable("VOTES", votes[index]).ToString()));

        private static string Quote(string recorded)
        {
            var pair = recorded.Split(':');
            return pair.Length == 2 && int.TryParse(pair[0], out int tier) && int.TryParse(pair[1], out int cost)
                ? Quote(tier, cost, cost <= 0 ? ClaimQuoteResult.InvalidQuote : ClaimQuoteResult.Accepted)
                : SettlementLogText.Reason("InvalidQuote");
        }

        private static string Quote(int tier, int cost, ClaimQuoteResult result) =>
            new TextObject(result switch
            {
                ClaimQuoteResult.InvalidQuote => "{=MP_FiefLogTierInvalid}{VOTES} votes have an invalid quote of {COST}",
                ClaimQuoteResult.Unaffordable => "{=MP_FiefLogTooDear}{VOTES} votes cost {COST}, over balance",
                _ => "{=MP_FiefLogQuote}{VOTES} votes cost {COST}"
            }).SetTextVariable("VOTES", tier).SetTextVariable("COST", cost).ToString();

        private static string FormatPoliticalValue(double? value) =>
            value?.ToString("0.####") ?? new TextObject("{=MP_ClaimNotApplicable}Not applicable").ToString();

        internal static void Queued(SettlementClaimantDecision decision) =>
            Write(decision, "{=MP_AllocationQueued}[Settlement Allocation] {SETTLEMENT} in {KINGDOM} entered the managed allocation queue.");

        internal static void Cancelled(SettlementClaimantDecision decision, string reason) =>
            Write(decision, "{=MP_AllocationCancelled}[Settlement Allocation] Allocation of {SETTLEMENT} in {KINGDOM} was cancelled. reason={REASON}", SettlementLogText.Reason(reason));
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
            Write(decision, template, SettlementLogText.Reason(reason));
        }

        /// <summary>Reports a native time update failure without repeating the mutation.</summary>
        internal static void TimeFailed(SettlementClaimantDecision decision, Exception exception) =>
            Write(decision, "{=MP_ClaimTimeFailed}[Settlement Allocation] Could not update the date for {SETTLEMENT} in {KINGDOM}. error={REASON}",
                SettlementLogText.Failure(exception), true);

        /// <summary>Reports the snapshot once without recalculating choices or scoring relations.</summary>
        internal static void ElectionPrepared(SettlementElectionResult result, bool playerApplied)
        {
            var decision = result.Decision;
            if (Scope(decision) == LogScope.Suppressed)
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

            bool debug = ModLogger.CanWriteToFile(LogLevel.Debug);
            if (debug)
            {
                foreach (var evaluation in result.AiClaimEvaluations)
                    LogApplication(result, evaluation);
            }

            // Restored sessions retain final candidates but not the original kingdom shortlist.
            if (result.Simulation != null)
                LogApplicationSummary(result, playerApplied);
            // Preserve the withdrawal evidence even when no candidate survives the final round.
            if (result.ClaimantClans.Count > 0 || result.Simulation?.InitialCandidates.Count > 0)
                LogCooperation(result);
            else if (debug)
            {
                var summary = ElectionText(decision, "{=MP_NoClaimantsCooperationSummary}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: no applicants for cooperation; recorded AI abstentions={COUNT}, weighted votes={VOTES}.");
                summary.SetTextVariable("COUNT", result.DisplayVotes.Count(vote => vote.VoteWeight == 0));
                summary.SetTextVariable("VOTES", result.TotalVotes);
                ModLogger.FileDebug(summary.ToString());
            }

            if (debug && result.ClaimantClans.Count > 0) LogBallots(result);

            var tally = ElectionText(decision, "{=MP_ElectionTally}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {STATUS}, total votes={VOTES}, tally={TALLY}, leading clans={LEADERS}");
            var none = new TextObject("{=MP_ElectionNone}None").ToString();
            tally.SetTextVariable("STATUS", status);
            tally.SetTextVariable("VOTES", result.TotalVotes);
            tally.SetTextVariable("TALLY", result.ClaimantClans.Count == 0 ? none :
                SettlementLogText.Join(result.ClaimantClans.Select(clan => new TextObject("{=MP_FiefLogRate}{NAME} has {VOTES} votes at {RATE}%")
                    .SetTextVariable("NAME", clan.Name).SetTextVariable("VOTES", result.GetVoteCount(clan))
                    .SetTextVariable("RATE", result.GetSupportRate(clan).ToString("0.##")).ToString())));
            tally.SetTextVariable("LEADERS", result.HighestVoteClans.Count == 0 ? none :
                SettlementLogText.Join(result.HighestVoteClans.Select(clan => clan.Name.ToString())));
            ModLogger.FileInfo(tally.ToString());
        }

        private static void LogBallots(SettlementElectionResult result)
        {
            var decision = result.Decision;
            foreach (var vote in result.DisplayVotes)
            {
                var text = ElectionText(decision, "{=MP_ElectionVote}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {VOTER} supports {TARGET}. basis={BASIS} influence={INFLUENCE} votes={VOTES}");
                var basis = new TextObject(vote.Target == null
                    ? "{=MP_ElectionAbstain}Abstention"
                    : vote.Voter == vote.Target
                        ? "{=MP_ElectionSelfClaim}Self-claim"
                        : "{=MP_ElectionCooperation}political cooperation net utility {VALUE}");
                basis.SetTextVariable("VALUE", (vote.CooperationScore ?? 0f).ToString("0.##"));
                text.SetTextVariable("VOTER", vote.Voter.Name);
                text.SetTextVariable("TARGET", vote.Target?.Name ?? new TextObject("{=MP_ElectionAbstain}Abstention"));
                text.SetTextVariable("BASIS", basis);
                text.SetTextVariable("INFLUENCE", vote.Influence);
                text.SetTextVariable("VOTES", vote.VoteWeight);
                ModLogger.FileDebug(text.ToString());
            }
        }

        /// <summary>Records real tiers and nominal participation without quoting or rerunning AI.</summary>
        private static void VoteDistribution(SettlementElectionResult election)
        {
            var votes = election.DisplayVotes.ToArray();
            long investment = votes.Sum(vote => (long)SettlementVoteCostModel.Investment(vote.VoteWeight));
            var text = ElectionText(election.Decision, "{=MP_VoteDistribution}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: eligible={N}, positive voters={POSITIVE}, abstentions={ABSTAIN}, tiers={TIERS}, investment={INVESTMENT}, participation={PARTICIPATION}, commitment={COMMITMENT}, waiting player={WAITING}.");
            text.SetTextVariable("N", election.EligibleVoters.Count);
            text.SetTextVariable("POSITIVE", votes.Count(vote => vote.VoteWeight > 0));
            text.SetTextVariable("ABSTAIN", votes.Count(vote => vote.VoteWeight == 0));
            text.SetTextVariable("TIERS", SettlementLogText.Join(Enumerable.Range(1, 4).Select(weight =>
                new TextObject("{=MP_FiefLogTier}{COUNT} clans cast {VOTES} votes each").SetTextVariable("VOTES", weight)
                    .SetTextVariable("COUNT", votes.Count(vote => vote.VoteWeight == weight)).ToString())));
            text.SetTextVariable("INVESTMENT", investment.ToString());
            text.SetTextVariable("PARTICIPATION", election.EligibleVoters.Count == 0 ? "0" : (investment / (100d * election.EligibleVoters.Count)).ToString("0.######"));
            text.SetTextVariable("COMMITMENT", votes.Sum(vote => (long)vote.Influence).ToString());
            text.SetTextVariable("WAITING", new TextObject(election.RequiresPlayerVote
                ? "{=MP_FiefFlagPendingYes}Awaiting player vote" : "{=MP_FiefFlagPendingNo}No pending player vote"));
            ModLogger.FileInfo(text.ToString());
        }

        /// <summary>Reports a failed calculation without exposing a partial snapshot.</summary>
        internal static void ElectionFailed(SettlementClaimantDecision decision, Exception exception)
        {
            if (!ModLogger.CanWriteToFile(LogLevel.Debug) || Scope(decision) == LogScope.Suppressed) return;
            var text = ElectionText(decision, "{=MP_ElectionFailed}[Settlement Allocation] {KINGDOM} could not prepare the election for {SETTLEMENT}. error={REASON}");
            text.SetTextVariable("REASON", SettlementLogText.Failure(exception));
            ModLogger.FileDebug(text.ToString());
        }

        /// <summary>Logs the ruling and its precomputed effects for kingdoms in the configured scope.</summary>
        internal static void ResolutionPlanned(SettlementResolutionResult plan)
        {
            var decision = plan.Election.Decision;
            if (Scope(decision) == LogScope.Suppressed)
                return;

            var text = ElectionText(decision, "{=MP_ResolutionPlanned}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {RULER} selected {RECIPIENT}. council={COUNCIL} support={RATE}% ruling cost={COST}, type={KIND}, candidates={CANDIDATES}, voters={VOTERS}, votes={VOTES}, investment={INVESTMENT}, participation={PARTICIPATION}, ordinary={ORDINARY}, total={TOTAL}, stock={STOCK}");
            text.SetTextVariable("RULER", plan.Ruler.Name);
            text.SetTextVariable("RECIPIENT", plan.Recipient.Name);
            text.SetTextVariable("COUNCIL", plan.Recommended?.Name ?? new TextObject("{=MP_ElectionNone}None"));
            text.SetTextVariable("RATE", plan.Recommended == null ? "0" : plan.Election.GetSupportRate(plan.Recommended).ToString("0.##"));
            text.SetTextVariable("COST", plan.PayableRulingCost);
            text.SetTextVariable("KIND", SettlementLogText.Reason(plan.Kind));
            text.SetTextVariable("CANDIDATES", plan.Evaluations.Count);
            text.SetTextVariable("VOTERS", plan.Election.EligibleVoters.Count);
            text.SetTextVariable("VOTES", plan.Election.TotalVotes);
            text.SetTextVariable("INVESTMENT", plan.Investment.ToString());
            text.SetTextVariable("PARTICIPATION", FormatPoliticalValue(plan.Investment / (100.0 * plan.Election.EligibleVoters.Count)));
            text.SetTextVariable("ORDINARY", plan.Selected.PayableOrdinaryCost);
            text.SetTextVariable("TOTAL", plan.Selected.TotalCost.ToString());
            text.SetTextVariable("STOCK", FormatPoliticalValue(plan.Selected.Stock));
            ModLogger.FileInfo(text.ToString());

            RulingResistance(plan);
            if (!ModLogger.CanWriteToFile(LogLevel.Debug)) return;
            foreach (var row in plan.Evaluations)
            {
                var capacityInputs = plan.Election.Power?.GetInputs(row.Candidate);
                double? adultsPerFief = row.Interest?.AdultsPerFief ??
                    (plan.Election.Power == null ? (double?)null : plan.Election.Power.ProjectedAdultsPerFief(row.Candidate));
                double? capacityIndex = row.Interest?.CapacityIndex ??
                    (adultsPerFief.HasValue ? RulerPoliticalInterestModel.CapacityIndex(adultsPerFief.Value) : (double?)null);
                double? capacityAdjustment = row.Interest?.CapacityAdjustment ??
                    (capacityIndex.HasValue ? RulerPoliticalInterestModel.CapacityAdjustment(plan.Election.Power.TargetEconomy, capacityIndex.Value) : (double?)null);
                var detail = ElectionText(decision, "{=MP_ResolutionCandidate}[Fief ruling] {KINGDOM} / {SETTLEMENT}: {CLAN}, votes={VOTES}, standard investment={INVESTMENT}, current strength={CURRENT}, projected strength={PROJECTED}, ruler strength={RULER_POWER}, adults={ADULTS}, holdings={HOLDINGS}, projected holdings={PROJECTED_HOLDINGS}, adults per fief={ADULTS_PER_FIEF}, capacity index={CAPACITY_INDEX}, capacity adjustment={CAPACITY_ADJUSTMENT}, relation={RELATION}, loyalty={LOYALTY}, affinity={AFFINITY}, opposition={OPPOSITION}, support={SUPPORT}, threat={THREAT}, benefit={BENEFIT}, raw ruling={RAW}, ruling={EXTRA}, ordinary={ORDINARY}, stock={STOCK}, subjective cost={SUBJECTIVE}, net={NET}, restriction={RESTRICTION}");
                detail.SetTextVariable("CLAN", row.Candidate.Name);
                detail.SetTextVariable("VOTES", plan.Election.GetVoteCount(row.Candidate));
                detail.SetTextVariable("INVESTMENT", row.Investment.ToString());
                detail.SetTextVariable("CURRENT", FormatPoliticalValue(row.Interest?.Current));
                detail.SetTextVariable("PROJECTED", FormatPoliticalValue(row.Interest?.Projected));
                detail.SetTextVariable("RULER_POWER", FormatPoliticalValue(row.Interest?.Ruler));
                detail.SetTextVariable("ADULTS", (row.Interest?.Adults ?? capacityInputs?.Adults)?.ToString() ?? FormatPoliticalValue(null));
                detail.SetTextVariable("HOLDINGS", (row.Interest?.Holdings ?? capacityInputs?.Holdings)?.ToString() ?? FormatPoliticalValue(null));
                detail.SetTextVariable("PROJECTED_HOLDINGS", (row.Interest?.ProjectedHoldings ?? (capacityInputs == null ? (int?)null : capacityInputs.Holdings + 1))?.ToString() ?? FormatPoliticalValue(null));
                detail.SetTextVariable("ADULTS_PER_FIEF", FormatPoliticalValue(adultsPerFief));
                detail.SetTextVariable("CAPACITY_INDEX", FormatPoliticalValue(capacityIndex));
                detail.SetTextVariable("CAPACITY_ADJUSTMENT", FormatPoliticalValue(capacityAdjustment));
                detail.SetTextVariable("RELATION", FormatPoliticalValue(row.Interest?.Relation));
                detail.SetTextVariable("LOYALTY", FormatPoliticalValue(row.Interest?.Loyalty));
                detail.SetTextVariable("AFFINITY", FormatPoliticalValue(row.Interest?.Affinity));
                detail.SetTextVariable("OPPOSITION", FormatPoliticalValue(row.Interest?.Opposition));
                detail.SetTextVariable("SUPPORT", FormatPoliticalValue(row.Interest?.Support));
                detail.SetTextVariable("THREAT", FormatPoliticalValue(row.Interest?.Threat));
                detail.SetTextVariable("BENEFIT", FormatPoliticalValue(row.Interest?.Benefit));
                detail.SetTextVariable("RAW", FormatPoliticalValue(row.Raw));
                detail.SetTextVariable("EXTRA", row.PayableRulingCost);
                detail.SetTextVariable("ORDINARY", row.PayableOrdinaryCost);
                detail.SetTextVariable("STOCK", FormatPoliticalValue(row.Stock));
                detail.SetTextVariable("SUBJECTIVE", FormatPoliticalValue(row.Interest != null && row.Blocked == null ? (double?)row.Subjective : null));
                detail.SetTextVariable("NET", FormatPoliticalValue(row.Interest != null && row.Blocked == null ? (double?)row.Net : null));
                detail.SetTextVariable("RESTRICTION", SettlementLogText.Reason(row.Blocked ?? "None"));
                ModLogger.FileDebug(detail.ToString());
                var terms = ElectionText(decision, "{=MP_RulingTerms}[Fief ruling] {KINGDOM} / {SETTLEMENT}: {CLAN}, override={OVERRIDE}, listed ruling={LISTED}, baseline={BASELINE}, increment={INCREMENT}, listed ordinary={ORDINARY}, payable ruling={RULING_PAID}, payable ordinary={ORDINARY_PAID}, ruling relief={RELIEF}, ordinary relief={ORDINARY_RELIEF}, fallback={FALLBACK}, reason={REASON}.");
                terms.SetTextVariable("CLAN", row.Candidate.Name);
                terms.SetTextVariable("OVERRIDE", new TextObject(row.IsOverride
                    ? "{=MP_FiefFlagOverrideYes}Override" : "{=MP_FiefFlagOverrideNo}No override"));
                terms.SetTextVariable("LISTED", row.ListedRulingCost);
                terms.SetTextVariable("BASELINE", row.BaselineRulingCost);
                terms.SetTextVariable("INCREMENT", row.IncrementalOverrideCost);
                terms.SetTextVariable("ORDINARY", row.ListedOrdinaryCost);
                terms.SetTextVariable("RULING_PAID", row.PayableRulingCost);
                terms.SetTextVariable("ORDINARY_PAID", row.PayableOrdinaryCost);
                terms.SetTextVariable("RELIEF", row.RulingRelief);
                terms.SetTextVariable("ORDINARY_RELIEF", row.OrdinaryRelief);
                terms.SetTextVariable("FALLBACK", new TextObject(row.IsLowInfluenceFallback
                    ? "{=MP_FiefFlagReliefYes}Relief applies" : "{=MP_FiefFlagReliefNo}No relief applies"));
                terms.SetTextVariable("REASON", SettlementLogText.Reason(row.FallbackReason ?? row.Blocked ?? "FullPrice"));
                ModLogger.FileDebug(terms.ToString());
            }

            foreach (var cost in plan.Costs)
                Influence(plan, cost.Key, cost.Value);

            foreach (var change in plan.Relations)
            {
                var detail = ElectionText(decision, "{=MP_ResolutionRelation}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {FIRST} and {SECOND}, vote={VOTE}, ruling={RULING}, grant={GRANT}, raw={RAW}, planned={PLANNED}.");
                detail.SetTextVariable("FIRST", change.First.Name);
                detail.SetTextVariable("SECOND", change.Second.Name);
                detail.SetTextVariable("VOTE", change.Ordinary.ToString());
                detail.SetTextVariable("RULING", change.Royal.ToString());
                detail.SetTextVariable("GRANT", change.Grant.ToString());
                detail.SetTextVariable("RAW", change.RawDelta.ToString());
                detail.SetTextVariable("PLANNED", change.Delta);
                ModLogger.FileDebug(detail.ToString());
            }
        }

        /// <summary>Emits one camp contribution per candidate and one relief warning per actual resolution plan.</summary>
        private static void RulingResistance(SettlementResolutionResult plan)
        {
            LogRulerRelations(plan);
            // Report the confirmed ballots once, after any pending player vote.
            VoteDistribution(plan.Election);
            var row = plan.Selected;
            var summary = ElectionText(plan.Election.Decision, "{=MP_RulingResistanceSummary}[Fief ruling] {KINGDOM} / {SETTLEMENT}: formula=IndependentSmoothStepV1, K=1000, denominator=100N, max tier=150, native quote={QUOTE}, factor={FACTOR}, RoyalPrivilege={PRIVILEGE}, all resistance={RAW}, council baseline={BASELINE}.");
            summary.SetTextVariable("QUOTE", row.RoyalQuote);
            summary.SetTextVariable("FACTOR", (row.RoyalQuote / 100d).ToString("0.######"));
            summary.SetTextVariable("PRIVILEGE", new TextObject(row.RoyalPrivilege
                ? "{=MP_FiefFlagPrivilegeYes}Royal privilege applies" : "{=MP_FiefFlagPrivilegeNo}Royal privilege inactive"));
            summary.SetTextVariable("RAW", plan.Evaluations.Sum(item => item.ResistanceContribution).ToString("0.######"));
            summary.SetTextVariable("BASELINE", row.BaselineRulingCost);
            ModLogger.FileInfo(summary.ToString());
            if (ModLogger.CanWriteToFile(LogLevel.Debug))
            {
                var supporterCounts = plan.Election.Votes.Where(vote => vote.Target != null && vote.VoteWeight > 0)
                    .GroupBy(vote => vote.Target).ToDictionary(group => group.Key, group => group.Count());
                foreach (var camp in plan.Evaluations)
                {
                    double share = plan.Investment == 0 ? 0 : camp.Investment / (double)plan.Investment;
                    var text = ElectionText(plan.Election.Decision, "{=MP_RulingResistanceCandidate}[Fief ruling] {KINGDOM} / {SETTLEMENT}: camp={CLAN}, supporters={COUNT}, votes={VOTES}, investment={INVESTMENT}, share={SHARE}, smooth={SMOOTH}, raw contribution={RAW}, selected={SELECTED}.");
                    text.SetTextVariable("CLAN", camp.Candidate.Name);
                    text.SetTextVariable("COUNT", supporterCounts.TryGetValue(camp.Candidate, out int count) ? count : 0);
                    text.SetTextVariable("VOTES", plan.Election.GetVoteCount(camp.Candidate));
                    text.SetTextVariable("INVESTMENT", camp.Investment.ToString());
                    text.SetTextVariable("SHARE", share.ToString("0.######"));
                    text.SetTextVariable("SMOOTH", SettlementOverrideCostModel.Smooth(share).ToString("0.######"));
                    text.SetTextVariable("RAW", camp.ResistanceContribution.ToString("0.######"));
                    text.SetTextVariable("SELECTED", new TextObject(camp.Candidate == plan.Recipient
                        ? "{=MP_FiefFlagSelectedYes}Selected" : "{=MP_FiefFlagSelectedNo}Not selected"));
                    ModLogger.FileDebug(text.ToString());
                }
            }
            if (!row.IsLowInfluenceFallback)
                return;
            var relief = ElectionText(plan.Election.Decision, "{=MP_RulingLowInfluenceFallback}[Fief ruling] {KINGDOM} / {SETTLEMENT}: ruler={RULER}, council recipient={RECIPIENT}, stock={STOCK}, full-price options=0, ordinary listed={ORDINARY}, ruling listed={LISTED}, ordinary paid={ORDINARY_PAID}, ruling paid={PAID}, ordinary relief={ORDINARY_RELIEF}, ruling relief={RELIEF}, player confirmed={PLAYER}, reason=NoAffordableCouncilRuling.");
            relief.SetTextVariable("RULER", plan.Ruler.Name);
            relief.SetTextVariable("RECIPIENT", plan.Recipient.Name);
            relief.SetTextVariable("STOCK", row.Stock.ToString("G9"));
            relief.SetTextVariable("ORDINARY", row.ListedOrdinaryCost);
            relief.SetTextVariable("LISTED", row.ListedRulingCost);
            relief.SetTextVariable("ORDINARY_PAID", row.PayableOrdinaryCost);
            relief.SetTextVariable("PAID", row.PayableRulingCost);
            relief.SetTextVariable("ORDINARY_RELIEF", row.OrdinaryRelief);
            relief.SetTextVariable("RELIEF", row.RulingRelief);
            relief.SetTextVariable("PLAYER", new TextObject(plan.Ruler == Clan.PlayerClan
                ? "{=MP_FiefFlagConfirmedYes}Player confirmed" : "{=MP_FiefFlagConfirmedNo}AI confirmed"));
            ModLogger.FileWarn(relief.ToString());
        }

        /// <summary>Reports precomputed political opportunity costs only, never reading live relations or re-scoring during logging.</summary>
        private static void LogRulerRelations(SettlementResolutionResult plan)
        {
            if (!ModLogger.CanWriteToFile(LogLevel.Debug)) return;
            foreach (var row in plan.Evaluations.Where(row => row.RelationAssessment != null))
            {
                var text = ElectionText(plan.Election.Decision, "{=MP_RulerRelationCost}[Fief ruling] {KINGDOM} / {SETTLEMENT}: council={COUNCIL}, candidate={CANDIDATE}, relation opportunity cost={RELATION_COST}, influence subjective={INFLUENCE_COST}, net={NET}.");
                text.SetTextVariable("COUNCIL", plan.Recommended.Name);
                text.SetTextVariable("CANDIDATE", row.Candidate.Name);
                text.SetTextVariable("RELATION_COST", row.RelationCost.ToString("0.######"));
                text.SetTextVariable("INFLUENCE_COST", row.Subjective.ToString("0.######"));
                text.SetTextVariable("NET", row.Net.ToString("0.######"));
                ModLogger.FileDebug(text.ToString());
                if (row.Candidate != plan.Recipient && row.Candidate != plan.Recommended) continue;
                foreach (var detail in row.RelationAssessment.Details)
                {
                    var line = ElectionText(plan.Election.Decision, "{=MP_RulerRelationDetail}[Fief ruling] {KINGDOM} / {SETTLEMENT}: ruler={RULER}, other={OTHER}, candidate={CANDIDATE}, assessment before={BEFORE}, ordinary={ORDINARY}, royal={ROYAL}, grant={GRANT}, baseline effective={BASELINE}, candidate effective={EFFECTIVE}, weight={WEIGHT}, weighted loss={LOSS}.");
                    line.SetTextVariable("RULER", plan.Ruler.Name); line.SetTextVariable("OTHER", detail.Clan.Name);
                    line.SetTextVariable("CANDIDATE", row.Candidate.Name); line.SetTextVariable("BEFORE", detail.Before);
                    line.SetTextVariable("ORDINARY", detail.Ordinary); line.SetTextVariable("ROYAL", detail.Royal); line.SetTextVariable("GRANT", detail.Grant);
                    line.SetTextVariable("BASELINE", detail.BaselineDelta); line.SetTextVariable("EFFECTIVE", detail.CandidateDelta);
                    line.SetTextVariable("WEIGHT", detail.Weight.ToString("0.######")); line.SetTextVariable("LOSS", detail.WeightedLoss.ToString("0.######"));
                    ModLogger.FileDebug(line.ToString());
                }
            }
        }

        /// <summary>Observes callback-driven stock changes after preflight; never adjusts or repeats a write.</summary>
        internal static void BalanceChangedAfterPreflight(SettlementResolutionResult plan, float before)
        {
            if (Scope(plan.Election.Decision) == LogScope.Suppressed) return;
            var text = ElectionText(plan.Election.Decision, "{=MP_RulingBalanceChanged}[Fief ruling] {KINGDOM} / {SETTLEMENT}: {CLAN}, reason=BalanceChangedAfterPreflight, preflight={PREFLIGHT}, before={BEFORE}, planned={PLANNED}.");
            text.SetTextVariable("CLAN", plan.Ruler.Name);
            text.SetTextVariable("PREFLIGHT", plan.Selected.Stock.ToString("G9"));
            text.SetTextVariable("BEFORE", before.ToString("G9"));
            text.SetTextVariable("PLANNED", plan.Selected.TotalCost.ToString());
            ModLogger.FileWarn(text.ToString());
        }

        /// <summary>Records the native balance difference, or the planned charge before execution.</summary>
        internal static void Influence(SettlementResolutionResult plan, Clan clan, int cost,
            float? before = null, float? after = null)
        {
            if (Scope(plan.Election.Decision) == LogScope.Suppressed) return;
            var template = before.HasValue
                ? "{=MP_ResolutionInfluenceApplied}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {CLAN}, target={TARGET}, weight={WEIGHT}, nominal={NOMINAL}, quote={QUOTE}, base={BASE}, ordinary={ORDINARY}, ruling={OVERRIDE}, planned={COST}, reason={REASON}, before={BEFORE}, actual={ACTUAL}, after={AFTER}, result={RESULT}."
                : "{=MP_ResolutionCost}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {CLAN}, target={TARGET}, weight={WEIGHT}, nominal={NOMINAL}, quote={QUOTE}, base={BASE}, ordinary={ORDINARY}, ruling={OVERRIDE}, planned={COST}, reason={REASON}.";
            var detail = ElectionText(plan.Election.Decision, template);
            var vote = plan.Election.Votes.FirstOrDefault(v => v.Voter == clan && v.VoteWeight > 0);
            plan.OrdinaryCharges.TryGetValue(clan, out var charge);
            detail.SetTextVariable("CLAN", clan.Name);
            detail.SetTextVariable("TARGET", vote?.Target?.Name ?? new TextObject("{=MP_ElectionNone}None"));
            detail.SetTextVariable("WEIGHT", vote?.VoteWeight ?? 0);
            detail.SetTextVariable("NOMINAL", SettlementOverrideCostModel.Investment(vote?.VoteWeight ?? 0));
            detail.SetTextVariable("QUOTE", vote?.Influence ?? 0);
            detail.SetTextVariable("BASE", charge.BaseCost?.ToString() ?? FormatPoliticalValue(null));
            detail.SetTextVariable("ORDINARY", charge.Amount);
            detail.SetTextVariable("OVERRIDE", clan == plan.Ruler ? plan.PayableRulingCost : 0);
            detail.SetTextVariable("COST", cost);
            detail.SetTextVariable("REASON", SettlementLogText.Reason(charge.Reason ?? "NoOrdinaryVote"));
            if (before.HasValue && after.HasValue)
            {
                double actual = (double)before.Value - after.Value;
                double tolerance = Math.Max(0.01, Math.Max(Math.Abs(before.Value), Math.Abs(after.Value)) * 1.2e-7);
                detail.SetTextVariable("BEFORE", before.Value.ToString("G9"));
                detail.SetTextVariable("AFTER", after.Value.ToString("G9"));
                detail.SetTextVariable("ACTUAL", actual.ToString("G9"));
                detail.SetTextVariable("RESULT", SettlementLogText.Reason(cost == 0 ? "NoCharge" :
                    Math.Abs(actual - cost) <= tolerance ? "Applied" : "BalanceDeltaMismatch"));
            }
            ModLogger.FileDebug(detail.ToString());
            if (before.HasValue && after.HasValue && Math.Abs((double)before.Value - after.Value - cost) >
                Math.Max(0.01, Math.Max(Math.Abs(before.Value), Math.Abs(after.Value)) * 1.2e-7))
                ModLogger.FileWarn(detail.ToString());
        }

        /// <summary>Records clipping and actual native state, including plans that require no write.</summary>
        internal static void RelationApplied(SettlementClaimantDecision decision, SettlementRelationChange change,
            int before, int target, int? after)
        {
            if (Scope(decision) == LogScope.Suppressed || !ModLogger.CanWriteToFile(LogLevel.Debug)) return;
            var detail = ElectionText(decision, "{=MP_ResolutionRelationApplied}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {FIRST} and {SECOND}, before={BEFORE}, raw={RAW}, planned={PLANNED}, target={TARGET}, observed={AFTER}, applied={APPLIED}, reason={REASON}.");
            string reason = !after.HasValue ? "ObservedUnavailable" : after != target ? "ObservedMismatch" :
                target == before ? (target == 100 ? "AtUpperBound" : "AtLowerBound") :
                target - before != change.Delta ? (target == 100 ? "ClippedAtUpperBound" : "ClippedAtLowerBound") : "Applied";
            detail.SetTextVariable("FIRST", change.First.Name);
            detail.SetTextVariable("SECOND", change.Second.Name);
            detail.SetTextVariable("BEFORE", before);
            detail.SetTextVariable("RAW", change.RawDelta.ToString());
            detail.SetTextVariable("PLANNED", change.Delta);
            detail.SetTextVariable("TARGET", target);
            detail.SetTextVariable("AFTER", after?.ToString() ?? FormatPoliticalValue(null));
            detail.SetTextVariable("APPLIED", (after - before)?.ToString() ?? FormatPoliticalValue(null));
            detail.SetTextVariable("REASON", SettlementLogText.Reason(reason));
            ModLogger.FileDebug(detail.ToString());
        }

        /// <summary>Reports successful native completion after its callback returns.</summary>
        internal static void ResolutionCompleted(SettlementResolutionResult plan)
        {
            var scope = Scope(plan.Election.Decision);
            if (scope == LogScope.Suppressed) return;

            var template = plan.Kind switch
            {
                "NoApplicantsCapacityFallback" => "{=MP_ResolutionFallback}[Fief ruling] {KINGDOM} awarded {SETTLEMENT} to {RECIPIENT} by the no-applicant capacity ranking. type={KIND}, listed ruling={LISTED}, ruling paid={RULING}, ordinary paid={ORDINARY}, total relief={RELIEF}, ruler charge={TOTAL}.",
                "NoEffectiveVotes" => "{=MP_ResolutionNoVotes}[Fief ruling] {KINGDOM} awarded {SETTLEMENT} to {RECIPIENT} without a weighted council vote. type={KIND}, listed ruling={LISTED}, ruling paid={RULING}, ordinary paid={ORDINARY}, total relief={RELIEF}, ruler charge={TOTAL}.",
                _ => "{=MP_ResolutionCompleted}[Settlement Allocation] {KINGDOM} awarded {SETTLEMENT} to {RECIPIENT}. type={KIND}, listed ruling={LISTED}, ruling paid={RULING}, ordinary paid={ORDINARY}, total relief={RELIEF}, ruler charge={TOTAL}."
            };
            var text = ElectionText(plan.Election.Decision, template);
            text.SetTextVariable("RECIPIENT", plan.Recipient.Name);
            if (plan.Recommended != null && !plan.Election.HighestVoteClans.Contains(plan.Recipient))
            {
                text = ElectionText(plan.Election.Decision, "{=MP_ResolutionOverride}[Settlement Allocation] {KINGDOM} awarded {SETTLEMENT} to {RECIPIENT} over council choice {COUNCIL}. ruling cost={COST} type={KIND}, listed ruling={LISTED}, ruling paid={RULING}, ordinary paid={ORDINARY}, total relief={RELIEF}, ruler charge={TOTAL}.");
                text.SetTextVariable("RECIPIENT", plan.Recipient.Name);
                text.SetTextVariable("COUNCIL", plan.Recommended.Name);
                text.SetTextVariable("COST", plan.PayableRulingCost);
            }

            text.SetTextVariable("KIND", SettlementLogText.Reason(plan.Kind));
            text.SetTextVariable("LISTED", plan.Selected.ListedRulingCost);
            text.SetTextVariable("RULING", plan.Selected.PayableRulingCost);
            text.SetTextVariable("ORDINARY", plan.Selected.PayableOrdinaryCost);
            text.SetTextVariable("RELIEF", ((long)plan.Selected.RulingRelief + plan.Selected.OrdinaryRelief).ToString());
            text.SetTextVariable("TOTAL", plan.Selected.TotalCost.ToString());
            if (scope == LogScope.PlayerKingdom)
                ModLogger.Notice(text.ToString());
            else
                ModLogger.FileNotice(text.ToString());
        }

        /// <summary>Reports a failed validation without repeating the attempt.</summary>
        internal static void ResolutionRejected(SettlementClaimantDecision decision, string reason)
        {
            if (Scope(decision) == LogScope.Suppressed)
                return;

            var text = ElectionText(decision, "{=MP_ResolutionRejected}[Settlement Allocation] {KINGDOM} could not resolve {SETTLEMENT}. reason={REASON}");
            text.SetTextVariable("REASON", SettlementLogText.Reason(reason));
            ModLogger.FileWarn(text.ToString());
        }

        /// <summary>Reports the last attempted native stage, which may have notified listeners before throwing.</summary>
        internal static void ResolutionFailed(SettlementClaimantDecision decision, string stage, Exception exception)
        {
            if (Scope(decision) == LogScope.Suppressed)
                return;

            var text = ElectionText(decision, "{=MP_ResolutionFailed}[Settlement Allocation] {KINGDOM} failed to resolve {SETTLEMENT}. stage={STAGE} error={ERROR}");
            text.SetTextVariable("STAGE", SettlementLogText.Reason(stage));
            text.SetTextVariable("ERROR", SettlementLogText.Failure(exception));
            ModLogger.FileError(text.ToString());
        }


        /// <summary>Logs explicit player interactions and notification issuance once at their call sites.</summary>
        internal static void PlayerElectionAction(SettlementClaimantDecision decision, string action, Clan target, int cost, int weight)
        {
            var scope = Scope(decision);
            if (scope == LogScope.Suppressed) return;

            var text = ElectionText(decision, action switch
            {
                "AutomaticDeadline" when scope == LogScope.FileOnly =>
                    "{=MP_ForeignElectionDeadline}[Settlement Allocation] Voting on {SETTLEMENT} in {KINGDOM} has ended. Resolving automatically.",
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

        internal enum LogScope { Suppressed, FileOnly, PlayerKingdom }

        /// <summary>Foreign elections can reach the file but must never generate player notices.</summary>
        internal static LogScope ScopeFor(Kingdom kingdom, Kingdom playerKingdom, Settings settings)
        {
            if (kingdom == null) return LogScope.Suppressed;
            if (kingdom == playerKingdom) return LogScope.PlayerKingdom;
            return settings?.LogAllKingdomFiefs != false ? LogScope.FileOnly : LogScope.Suppressed;
        }

        // Read the live MCM switch on each event, including before the player joins a kingdom.
        private static LogScope Scope(SettlementClaimantDecision decision) =>
            decision?.Settlement == null ? LogScope.Suppressed :
                ScopeFor(decision.Kingdom, Clan.PlayerClan?.Kingdom, Settings.Instance);

        private static TextObject ElectionText(SettlementClaimantDecision decision, string template)
        {
            var text = new TextObject(template);
            text.SetTextVariable("SETTLEMENT", decision.Settlement.Name);
            text.SetTextVariable("KINGDOM", decision.Kingdom.Name);
            return text;
        }


        private static void Write(SettlementClaimantDecision decision, string template, string reason = null, bool error = false)
        {
            if (Scope(decision) == LogScope.Suppressed)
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
