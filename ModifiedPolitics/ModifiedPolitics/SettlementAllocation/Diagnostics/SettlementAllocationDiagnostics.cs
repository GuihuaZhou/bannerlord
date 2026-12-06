using ModifiedPolitics.SettlementAllocation.Models;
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
            var text = ElectionText(decision, "{=MP_ClaimEvaluation}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {CLAN}, influence={INFLUENCE}, calculating={TRAIT}, holdings={HOLDINGS}, reachable={REACHABLE}, travelDays={DAYS}, economicValue={ECONOMY}, culture={CULTURE}, distance={DISTANCE}, clanValue={VALUE}, threshold={THRESHOLD}, decision={DECISION}, tier={TIER}, cost={COST}, reason={REASON}, invalidQuote={INVALID}, existing economy={HOLDINGS_ECONOMY}, base threshold={BASE_THRESHOLD}, influence factor={INFLUENCE_FACTOR}, calculating factor={CALCULATING_FACTOR}, holdings factor={HOLDINGS_FACTOR}, threshold before holdings={BEFORE_HOLDINGS}, margin={MARGIN}, investment limit={LIMIT}, nominal tier={NOMINAL_TIER}, quotes={QUOTES}");
            var value = evaluation.Value;
            string unavailable = new TextObject("{=MP_ClaimNotApplicable}Not applicable").ToString();
            text.SetTextVariable("CLAN", evaluation.Clan.Name);
            text.SetTextVariable("INFLUENCE", evaluation.Influence.ToString("0.####"));
            text.SetTextVariable("TRAIT", evaluation.Calculating);
            text.SetTextVariable("HOLDINGS", value.Holdings);
            text.SetTextVariable("REACHABLE", value.ReachableHoldings);
            text.SetTextVariable("DAYS", value.TravelDays?.ToString("0.####") ?? unavailable);
            text.SetTextVariable("ECONOMY", value.EconomicValue.ToString("0.####"));
            text.SetTextVariable("CULTURE", value.CultureMultiplier.ToString("0.####"));
            text.SetTextVariable("DISTANCE", value.DistanceMultiplier.ToString("0.####"));
            text.SetTextVariable("VALUE", value.ClanValue.ToString("0.####"));
            text.SetTextVariable("HOLDINGS_ECONOMY", FormatPoliticalValue(value.ExistingHoldingsEconomicValue));
            text.SetTextVariable("BASE_THRESHOLD", FormatPoliticalValue(evaluation.ThresholdDetails?.Base));
            text.SetTextVariable("INFLUENCE_FACTOR", FormatPoliticalValue(evaluation.ThresholdDetails?.InfluenceMultiplier));
            text.SetTextVariable("CALCULATING_FACTOR", FormatPoliticalValue(evaluation.ThresholdDetails?.CalculatingMultiplier));
            text.SetTextVariable("HOLDINGS_FACTOR", FormatPoliticalValue(evaluation.ThresholdDetails?.HoldingsMultiplier));
            text.SetTextVariable("BEFORE_HOLDINGS", FormatPoliticalValue(evaluation.ThresholdDetails?.BeforeHoldings));
            text.SetTextVariable("MARGIN", evaluation.Margin?.ToString("+0.0000;-0.0000;0.0000") ?? unavailable);
            text.SetTextVariable("LIMIT", FormatPoliticalValue(evaluation.InvestmentLimit));
            text.SetTextVariable("NOMINAL_TIER", evaluation.NominalWeight);
            text.SetTextVariable("QUOTES", evaluation.QuoteAttempts.Count == 0 ? new TextObject("{=MP_ElectionNone}None").ToString() : string.Join(", ", evaluation.QuoteAttempts.Select(attempt => $"{attempt.Weight}:{attempt.Cost}:{attempt.Result}")));
            text.SetTextVariable("THRESHOLD", FormatPoliticalValue(evaluation.Threshold));
            text.SetTextVariable("DECISION", new TextObject(evaluation.ShouldApply ? "{=MP_ClaimApply}Apply" : "{=MP_ClaimDecline}Decline"));
            text.SetTextVariable("TIER", evaluation.Weight);
            text.SetTextVariable("COST", evaluation.Cost);
            text.SetTextVariable("REASON", evaluation.Reason.ToString());
            text.SetTextVariable("INVALID", evaluation.InvalidQuote ? 1 : 0);
            ModLogger.FileDebug(text.ToString());
        }

        /// <summary>Summarizes the recorded application outcomes once during election preparation.</summary>
        private static void LogApplicationSummary(SettlementElectionResult result)
        {
            var assessments = result.AiClaimEvaluations;
            var closest = assessments.Where(row => row.Margin.HasValue)
                .OrderBy(row => Math.Abs(row.Margin.Value)).ThenBy(row => row.Clan.StringId, StringComparer.Ordinal).FirstOrDefault();
            var summary = ElectionText(result.Decision, "{=MP_ClaimThresholdSummary}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: target economy={ECONOMY}, AI evaluated={COUNT}, landless applicants={LANDLESS}, landed applicants={LANDED}, below threshold={BELOW}, no payable tier={UNPAYABLE}, invalid quotes={INVALID}, player applicant={PLAYER}, applicants={CLAIMANTS}, remaining AI voters={REMAINING}, closest to threshold={CLOSEST} ({MARGIN}).");
            summary.SetTextVariable("ECONOMY", FormatPoliticalValue(result.Power?.TargetEconomy ?? (double?)assessments.FirstOrDefault()?.Value.EconomicValue));
            summary.SetTextVariable("COUNT", assessments.Count);
            summary.SetTextVariable("LANDLESS", assessments.Count(row => row.Reason == SettlementClaimReason.Landless));
            summary.SetTextVariable("LANDED", assessments.Count(row => row.Reason == SettlementClaimReason.ValueMeetsThreshold));
            summary.SetTextVariable("BELOW", assessments.Count(row => row.Reason == SettlementClaimReason.ValueBelowThreshold));
            summary.SetTextVariable("UNPAYABLE", assessments.Count(row => row.Reason == SettlementClaimReason.NoPayablePositiveTier));
            summary.SetTextVariable("INVALID", assessments.Count(row => row.InvalidQuote));
            summary.SetTextVariable("PLAYER", new TextObject(result.ClaimantClans.Contains(Clan.PlayerClan) ? "{=MP_ClaimYes}Yes" : "{=MP_ClaimNo}No"));
            summary.SetTextVariable("CLAIMANTS", result.ClaimantClans.Count);
            summary.SetTextVariable("REMAINING", result.EligibleVoters.Count(clan => clan != Clan.PlayerClan && !result.ClaimantClans.Contains(clan)));
            summary.SetTextVariable("CLOSEST", closest?.Clan.Name ?? new TextObject("{=MP_ClaimNotApplicable}Not applicable"));
            summary.SetTextVariable("MARGIN", closest?.Margin?.ToString("+0.0000;-0.0000;0.0000") ?? FormatPoliticalValue(null));
            ModLogger.FileInfo(summary.ToString());
        }

        /// <summary>Reports the frozen political inputs and each voter's decision-time support.</summary>
        private static void LogCooperation(SettlementElectionResult result)
        {
            var decision = result.Decision;
            var power = result.Power;
            if (power != null)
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
                    var text = ElectionText(decision, "{=MP_ClanPoliticalPower}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {CLAN}, economy={ECONOMY}, influence={INFLUENCE}, adults={ADULTS}, power={POWER}, relative={RELATIVE}, strength={STRENGTH}");
                    text.SetTextVariable("CLAN", clan.Name);
                    text.SetTextVariable("ECONOMY", FormatPoliticalValue(row.Economy));
                    text.SetTextVariable("INFLUENCE", FormatPoliticalValue(row.Influence));
                    text.SetTextVariable("ADULTS", row.Adults);
                    text.SetTextVariable("POWER", FormatPoliticalValue(power.Share(clan)));
                    text.SetTextVariable("RELATIVE", FormatPoliticalValue(relative));
                    text.SetTextVariable("STRENGTH", new TextObject(relative < 0.5 ? "{=MP_PowerVeryWeak}Very weak" :
                        relative < 0.75 ? "{=MP_PowerWeak}Weak" : relative < 1.5 ? "{=MP_PowerAverage}Average" :
                        relative < 2.5 ? "{=MP_PowerStrong}Strong" : "{=MP_PowerVeryStrong}Very strong"));
                    ModLogger.FileDebug(text.ToString());
                }
            }

            var unavailable = new TextObject("{=MP_ClaimNotApplicable}Not applicable");
            for (int index = 0; index < result.Cooperation.Count; index++)
            {
                var evaluation = result.Cooperation[index];
                var threat = evaluation.Threat;
                var text = ElectionText(decision, "{=MP_CooperationEvaluation}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: order={ORDER}/{COUNT}, voter={VOTER}, best={BEST}, highest threat={HIGHEST} ({MAX}), projected observer={OBSERVER}, projected candidate={CANDIDATE}, base threat={BASE}, relation={RELATION}, relation factor={RELATION_FACTOR}, authoritarian/oligarchic/egalitarian={TRAITS}, ideology factor={IDEOLOGY}, threat={THREAT}, balancing benefit={BALANCE}, self votes={SELF}, prior supporters={SUPPORTERS}, prior votes={EXTERNAL}, competitiveness={COMPETITION}, benefit={SCORE}, influence={INFLUENCE}, generosity={GENEROSITY}, calculating={CALCULATING}, personality={PERSONALITY}, limit={LIMIT}, nominal tier={NOMINAL}, committed tier={TIER}, quote={COST}, reason={REASON}, invalid quote={INVALID}");
                text.SetTextVariable("ORDER", index + 1);
                text.SetTextVariable("COUNT", result.Cooperation.Count);
                text.SetTextVariable("VOTER", evaluation.Vote.Voter.Name);
                text.SetTextVariable("BEST", evaluation.Best?.Name ?? unavailable);
                text.SetTextVariable("HIGHEST", evaluation.MostThreatening?.Name ?? unavailable);
                text.SetTextVariable("MAX", FormatPoliticalValue(evaluation.MaxThreat));
                text.SetTextVariable("OBSERVER", FormatPoliticalValue(threat?.Observer));
                text.SetTextVariable("CANDIDATE", FormatPoliticalValue(threat?.Candidate));
                text.SetTextVariable("BASE", FormatPoliticalValue(threat?.Base));
                text.SetTextVariable("RELATION", FormatPoliticalValue(threat?.Relation));
                text.SetTextVariable("RELATION_FACTOR", FormatPoliticalValue(threat?.RelationFactor));
                text.SetTextVariable("TRAITS", $"{evaluation.Authoritarian}/{evaluation.Oligarchic}/{evaluation.Egalitarian}");
                text.SetTextVariable("IDEOLOGY", FormatPoliticalValue(threat?.Ideology));
                text.SetTextVariable("THREAT", FormatPoliticalValue(threat?.Value));
                text.SetTextVariable("BALANCE", FormatPoliticalValue(evaluation.MaxThreat - threat?.Value));
                text.SetTextVariable("SELF", evaluation.SelfWeight);
                text.SetTextVariable("SUPPORTERS", evaluation.PriorCount);
                text.SetTextVariable("EXTERNAL", evaluation.PriorWeight);
                text.SetTextVariable("COMPETITION", FormatPoliticalValue(evaluation.Competition));
                text.SetTextVariable("SCORE", FormatPoliticalValue(evaluation.Score));
                text.SetTextVariable("INFLUENCE", FormatPoliticalValue(evaluation.Influence));
                text.SetTextVariable("GENEROSITY", evaluation.Generosity);
                text.SetTextVariable("CALCULATING", evaluation.Calculating);
                text.SetTextVariable("PERSONALITY", FormatPoliticalValue(evaluation.Personality));
                text.SetTextVariable("LIMIT", FormatPoliticalValue(evaluation.Limit));
                text.SetTextVariable("NOMINAL", evaluation.NominalWeight);
                text.SetTextVariable("TIER", evaluation.Vote.VoteWeight);
                text.SetTextVariable("COST", evaluation.Vote.Influence);
                text.SetTextVariable("REASON", evaluation.Reason);
                text.SetTextVariable("INVALID", evaluation.InvalidQuote ? 1 : 0);
                ModLogger.FileDebug(text.ToString());
            }
        }

        private static string FormatPoliticalValue(double? value) =>
            value?.ToString("0.####") ?? new TextObject("{=MP_ClaimNotApplicable}Not applicable").ToString();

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
            if (decision?.Kingdom == null || decision.Settlement == null)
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

            LogApplicationSummary(result);
            if (result.ClaimantClans.Count > 0)
                LogCooperation(result);
            else
            {
                var summary = ElectionText(decision, "{=MP_NoClaimantsCooperationSummary}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: no applicants for cooperation; recorded AI abstentions={COUNT}, weighted votes={VOTES}.");
                summary.SetTextVariable("COUNT", result.Votes.Count(vote => vote.VoteWeight == 0));
                summary.SetTextVariable("VOTES", result.TotalVotes);
                ModLogger.FileDebug(summary.ToString());
            }

            foreach (var vote in result.Votes.Where(vote => result.ClaimantClans.Count > 0))
            {
                var text = ElectionText(decision, "{=MP_ElectionVote}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {VOTER} supports {TARGET}. basis={BASIS} influence={INFLUENCE} votes={VOTES}");
                var basis = new TextObject(vote.Target == null
                    ? "{=MP_ElectionAbstain}Abstention"
                    : vote.Voter == vote.Target
                        ? "{=MP_ElectionSelfClaim}Self-claim"
                        : "{=MP_ElectionCooperation}political cooperation benefit {VALUE}");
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
            if (decision?.Kingdom == null || decision.Settlement == null)
                return;

            var text = ElectionText(decision, "{=MP_ResolutionPlanned}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {RULER} selected {RECIPIENT}. council={COUNCIL} support={RATE}% override cost={COST}, type={KIND}, candidates={CANDIDATES}, voters={VOTERS}, votes={VOTES}, investment={INVESTMENT}, participation={PARTICIPATION}, ordinary={ORDINARY}, total={TOTAL}, stock={STOCK}");
            text.SetTextVariable("RULER", plan.Ruler.Name);
            text.SetTextVariable("RECIPIENT", plan.Recipient.Name);
            text.SetTextVariable("COUNCIL", plan.Recommended?.Name ?? new TextObject("{=MP_ElectionNone}None"));
            text.SetTextVariable("RATE", plan.Recommended == null ? "0" : plan.Election.GetSupportRate(plan.Recommended).ToString("0.##"));
            text.SetTextVariable("COST", plan.OverrideCost);
            text.SetTextVariable("KIND", plan.Kind);
            text.SetTextVariable("CANDIDATES", plan.Evaluations.Count);
            text.SetTextVariable("VOTERS", plan.Election.EligibleVoters.Count);
            text.SetTextVariable("VOTES", plan.Election.TotalVotes);
            text.SetTextVariable("INVESTMENT", plan.Investment.ToString());
            text.SetTextVariable("PARTICIPATION", FormatPoliticalValue(plan.Investment / (100.0 * plan.Election.EligibleVoters.Count)));
            text.SetTextVariable("ORDINARY", plan.Selected.OrdinaryCost);
            text.SetTextVariable("TOTAL", plan.Selected.TotalCost.ToString());
            text.SetTextVariable("STOCK", FormatPoliticalValue(plan.Selected.Stock));
            ModLogger.FileInfo(text.ToString());

            foreach (var row in plan.Evaluations)
            {
                var detail = ElectionText(decision, "{=MP_ResolutionCandidate}[Fief ruling] {KINGDOM} / {SETTLEMENT}: {CLAN}, votes={VOTES}, standard investment={INVESTMENT}, current strength={CURRENT}, projected strength={PROJECTED}, ruler strength={RULER_POWER}, relation={RELATION}, loyalty={LOYALTY}, affinity={AFFINITY}, opposition={OPPOSITION}, support={SUPPORT}, threat={THREAT}, benefit={BENEFIT}, raw override={RAW}, override={EXTRA}, ordinary={ORDINARY}, stock={STOCK}, subjective cost={SUBJECTIVE}, net={NET}, restriction={RESTRICTION}");
                detail.SetTextVariable("CLAN", row.Candidate.Name);
                detail.SetTextVariable("VOTES", plan.Election.GetVoteCount(row.Candidate));
                detail.SetTextVariable("INVESTMENT", row.Investment.ToString());
                detail.SetTextVariable("CURRENT", FormatPoliticalValue(row.Interest?.Current));
                detail.SetTextVariable("PROJECTED", FormatPoliticalValue(row.Interest?.Projected));
                detail.SetTextVariable("RULER_POWER", FormatPoliticalValue(row.Interest?.Ruler));
                detail.SetTextVariable("RELATION", FormatPoliticalValue(row.Interest?.Relation));
                detail.SetTextVariable("LOYALTY", FormatPoliticalValue(row.Interest?.Loyalty));
                detail.SetTextVariable("AFFINITY", FormatPoliticalValue(row.Interest?.Affinity));
                detail.SetTextVariable("OPPOSITION", FormatPoliticalValue(row.Interest?.Opposition));
                detail.SetTextVariable("SUPPORT", FormatPoliticalValue(row.Interest?.Support));
                detail.SetTextVariable("THREAT", FormatPoliticalValue(row.Interest?.Threat));
                detail.SetTextVariable("BENEFIT", FormatPoliticalValue(row.Interest?.Benefit));
                detail.SetTextVariable("RAW", FormatPoliticalValue(row.Raw));
                detail.SetTextVariable("EXTRA", row.OverrideCost);
                detail.SetTextVariable("ORDINARY", row.OrdinaryCost);
                detail.SetTextVariable("STOCK", FormatPoliticalValue(row.Stock));
                detail.SetTextVariable("SUBJECTIVE", FormatPoliticalValue(row.Interest != null && row.Blocked == null ? (double?)row.Subjective : null));
                detail.SetTextVariable("NET", FormatPoliticalValue(row.Interest != null && row.Blocked == null ? (double?)row.Net : null));
                detail.SetTextVariable("RESTRICTION", row.Blocked ?? "None");
                ModLogger.FileDebug(detail.ToString());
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

        /// <summary>Records the native balance difference, or the planned charge before execution.</summary>
        internal static void Influence(SettlementResolutionResult plan, Clan clan, int cost,
            float? before = null, float? after = null)
        {
            var template = before.HasValue
                ? "{=MP_ResolutionInfluenceApplied}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {CLAN}, target={TARGET}, weight={WEIGHT}, nominal={NOMINAL}, quote={QUOTE}, base={BASE}, ordinary={ORDINARY}, override={OVERRIDE}, planned={COST}, reason={REASON}, before={BEFORE}, actual={ACTUAL}, after={AFTER}, result={RESULT}."
                : "{=MP_ResolutionCost}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {CLAN}, target={TARGET}, weight={WEIGHT}, nominal={NOMINAL}, quote={QUOTE}, base={BASE}, ordinary={ORDINARY}, override={OVERRIDE}, planned={COST}, reason={REASON}.";
            var detail = ElectionText(plan.Election.Decision, template);
            var vote = plan.Election.Votes.FirstOrDefault(v => v.Voter == clan && v.VoteWeight > 0);
            plan.OrdinaryCharges.TryGetValue(clan, out var charge);
            detail.SetTextVariable("CLAN", clan.Name);
            detail.SetTextVariable("TARGET", vote?.Target?.Name ?? new TextObject("{=MP_ElectionNone}None"));
            detail.SetTextVariable("WEIGHT", vote?.VoteWeight ?? 0);
            detail.SetTextVariable("NOMINAL", SettlementOverrideCostModel.Investment(vote?.VoteWeight ?? 0));
            detail.SetTextVariable("QUOTE", vote?.Influence ?? 0);
            detail.SetTextVariable("BASE", charge.BaseCost?.ToString() ?? "N/A");
            detail.SetTextVariable("ORDINARY", charge.Amount);
            detail.SetTextVariable("OVERRIDE", clan == plan.Ruler ? plan.OverrideCost : 0);
            detail.SetTextVariable("COST", cost);
            detail.SetTextVariable("REASON", charge.Reason ?? "NoOrdinaryVote");
            if (before.HasValue && after.HasValue)
            {
                double actual = (double)before.Value - after.Value;
                double tolerance = Math.Max(0.01, Math.Max(Math.Abs(before.Value), Math.Abs(after.Value)) * 1.2e-7);
                detail.SetTextVariable("BEFORE", before.Value.ToString("G9"));
                detail.SetTextVariable("AFTER", after.Value.ToString("G9"));
                detail.SetTextVariable("ACTUAL", actual.ToString("G9"));
                detail.SetTextVariable("RESULT", cost == 0 ? "NoCharge" :
                    Math.Abs(actual - cost) <= tolerance ? "Applied" : "BalanceDeltaMismatch");
            }
            ModLogger.FileDebug(detail.ToString());
        }

        /// <summary>Records clipping and actual native state, including plans that require no write.</summary>
        internal static void RelationApplied(SettlementClaimantDecision decision, SettlementRelationChange change,
            int before, int target, int? after)
        {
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
            detail.SetTextVariable("AFTER", after?.ToString() ?? "N/A");
            detail.SetTextVariable("APPLIED", (after - before)?.ToString() ?? "N/A");
            detail.SetTextVariable("REASON", reason);
            ModLogger.FileDebug(detail.ToString());
        }

        /// <summary>Reports successful native completion after its callback returns.</summary>
        internal static void ResolutionCompleted(SettlementResolutionResult plan)
        {
            if (plan.Election.Decision?.Kingdom == null || plan.Election.Decision.Settlement == null)
                return;

            var template = plan.Kind switch
            {
                "NoApplicantsFallback" => "{=MP_ResolutionFallback}[Fief ruling] {KINGDOM} awarded {SETTLEMENT} to its ruler {RECIPIENT} because nobody applied.",
                "NoEffectiveVotes" => "{=MP_ResolutionNoVotes}[Fief ruling] {KINGDOM} awarded {SETTLEMENT} to {RECIPIENT} without a weighted council vote.",
                _ => "{=MP_ResolutionCompleted}[Settlement Allocation] {KINGDOM} awarded {SETTLEMENT} to {RECIPIENT}."
            };
            var text = ElectionText(plan.Election.Decision, template);
            text.SetTextVariable("RECIPIENT", plan.Recipient.Name);
            if (plan.Recommended != null && !plan.Election.HighestVoteClans.Contains(plan.Recipient))
            {
                text = ElectionText(plan.Election.Decision, "{=MP_ResolutionOverride}[Settlement Allocation] {KINGDOM} awarded {SETTLEMENT} to {RECIPIENT} over council choice {COUNCIL}. override cost={COST}");
                text.SetTextVariable("RECIPIENT", plan.Recipient.Name);
                text.SetTextVariable("COUNCIL", plan.Recommended.Name);
                text.SetTextVariable("COST", plan.OverrideCost);
            }

            if (IsPlayerKingdom(plan.Election.Decision))
                ModLogger.Notice(text.ToString());
            else
                ModLogger.FileNotice(text.ToString());
        }

        /// <summary>Reports a failed validation without repeating the attempt.</summary>
        internal static void ResolutionRejected(SettlementClaimantDecision decision, string reason)
        {
            if (decision?.Kingdom == null || decision.Settlement == null)
                return;

            var text = ElectionText(decision, "{=MP_ResolutionRejected}[Settlement Allocation] {KINGDOM} could not resolve {SETTLEMENT}. reason={REASON}");
            text.SetTextVariable("REASON", reason);
            ModLogger.FileWarn(text.ToString());
        }

        /// <summary>Reports the last attempted native stage, which may have notified listeners before throwing.</summary>
        internal static void ResolutionFailed(SettlementClaimantDecision decision, string stage, Exception exception)
        {
            if (decision?.Kingdom == null || decision.Settlement == null)
                return;

            var text = ElectionText(decision, "{=MP_ResolutionFailed}[Settlement Allocation] {KINGDOM} failed to resolve {SETTLEMENT}. stage={STAGE} error={ERROR}");
            text.SetTextVariable("STAGE", stage);
            text.SetTextVariable("ERROR", exception.ToString());
            ModLogger.FileError(text.ToString());
        }


        /// <summary>Logs explicit player interactions and notification issuance once at their call sites.</summary>
        internal static void PlayerElectionAction(SettlementClaimantDecision decision, string action, Clan target, int cost, int weight)
        {
            if (decision?.Kingdom == null || decision.Settlement == null)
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
            if (decision?.Kingdom == null || decision.Settlement == null)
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
