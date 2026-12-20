// Settlement allocation diagnostics observe the native decision without changing campaign state.
using System;
using ModifiedPolitics.SettlementAllocation.Models;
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
            var text = ElectionText(decision, "{=MP_ClaimEvaluation}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {CLAN}, influence={INFLUENCE}, calculating={TRAIT}, adults={ADULTS}, effective adults={EFFECTIVE_ADULTS}, holdings={HOLDINGS}, reachable={REACHABLE}, travelDays={DAYS}, economicValue={ECONOMY}, culture={CULTURE}, distance={DISTANCE}, clanValue={VALUE}, threshold={THRESHOLD}, decision={DECISION}, tier={TIER}, cost={COST}, reason={REASON}, invalidQuote={INVALID}, existing economy={HOLDINGS_ECONOMY}, per-adult economy={PER_ADULT}, fief density={DENSITY}, value threshold={VALUE_THRESHOLD}, count threshold={COUNT_THRESHOLD}, selected={SELECTED}, influence factor={INFLUENCE_FACTOR}, calculating factor={CALCULATING_FACTOR}, margin={MARGIN}, investment limit={LIMIT}, nominal tier={NOMINAL_TIER}, quotes={QUOTES}");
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
            text.SetTextVariable("ADULTS", evaluation.ThresholdDetails?.Adults ?? 0);
            text.SetTextVariable("EFFECTIVE_ADULTS", evaluation.ThresholdDetails?.EffectiveAdults ?? 0);
            text.SetTextVariable("PER_ADULT", FormatPoliticalValue(evaluation.ThresholdDetails?.PerAdultEconomy));
            text.SetTextVariable("DENSITY", FormatPoliticalValue(evaluation.ThresholdDetails?.FiefDensity));
            text.SetTextVariable("VALUE_THRESHOLD", FormatPoliticalValue(evaluation.ThresholdDetails?.ValueThreshold));
            text.SetTextVariable("COUNT_THRESHOLD", FormatPoliticalValue(evaluation.ThresholdDetails?.CountThreshold));
            text.SetTextVariable("SELECTED", evaluation.ThresholdDetails?.SelectedSource ?? unavailable);
            text.SetTextVariable("INFLUENCE_FACTOR", FormatPoliticalValue(evaluation.ThresholdDetails?.InfluenceMultiplier));
            text.SetTextVariable("CALCULATING_FACTOR", FormatPoliticalValue(evaluation.ThresholdDetails?.CalculatingMultiplier));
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

        /// <summary>New per-entity iteration evidence is bounded to formal preparation in the player's kingdom.</summary>
        private static void MultiRoundCooperation(SettlementElectionResult result)
        {
            var run = result.Simulation;
            if (run == null) return;
            var summary = ElectionText(result.Decision, "{=MP_CooperationFinished}[Fief cooperation] {KINGDOM} / {SETTLEMENT}: algorithm=MultiRoundCooperationV1, rounds={ROUNDS}, reason={REASON}, positive={POSITIVE}, abstentions={ABSTAIN}, fixed player={PLAYER}, waiting confirmation={WAITING}, candidate order={CANDIDATES}.");
            summary.SetTextVariable("CANDIDATES", string.Join(", ", result.ClaimantClans.OrderBy(clan => clan.StringId, StringComparer.Ordinal).Select(clan => clan.Name.ToString())));
            summary.SetTextVariable("ROUNDS", run.Rounds.Count);
            summary.SetTextVariable("REASON", run.Reason);
            summary.SetTextVariable("POSITIVE", run.Votes.Count(vote => vote.VoteWeight > 0));
            summary.SetTextVariable("ABSTAIN", run.Votes.Count(vote => vote.VoteWeight == 0));
            summary.SetTextVariable("PLAYER", result.PreparedPlayerVote == null ? 0 : 1);
            summary.SetTextVariable("WAITING", result.RequiresPlayerVote ? 1 : 0);
            ModLogger.FileInfo(summary.ToString());
            if (!IsPlayerKingdom(result.Decision)) return;
            foreach (var round in run.Rounds)
            {
                var text = ElectionText(result.Decision, "{=MP_CooperationRound}[Fief cooperation] {KINGDOM} / {SETTLEMENT}: round={ROUND}, order={ORDER}, start={BEFORE}, end={AFTER}, changes={CHANGES}.");
                text.SetTextVariable("ROUND", round.Number);
                text.SetTextVariable("ORDER", string.Join(", ", round.Order.Select(clan => clan.Name.ToString())));
                text.SetTextVariable("BEFORE", string.Join(",", round.Before));
                text.SetTextVariable("AFTER", string.Join(",", round.After));
                text.SetTextVariable("CHANGES", round.Changes);
                ModLogger.FileDebug(text.ToString());
            }
            foreach (var row in run.Decisions)
            {
                var text = ElectionText(result.Decision, "{=MP_CooperationDecision}[Fief cooperation] {KINGDOM} / {SETTLEMENT}: round={ROUND}, order={ORDER}, voter={VOTER}, old={OLD}, best={BEST}, chosen={CHOSEN}, old utility={OLD_U}, best utility={BEST_U}, political benefit={POLITICAL}, capacity adjustment={CAPACITY}, final benefit={BENEFIT}, competition={COMPETITION}, influence subjective={SUBJECTIVE}, budget={LIMIT}, stock={STOCK}, maximum threat={MAX_THREAT}, cached quotes={QUOTES}, reason={REASON}.");
                text.SetTextVariable("STOCK", row.Influence.ToString("F6"));
                text.SetTextVariable("MAX_THREAT", row.MaxThreat.ToString("F6"));
                text.SetTextVariable("QUOTES", row.Quotes);
                text.SetTextVariable("ROUND", row.Round); text.SetTextVariable("ORDER", row.Order);
                text.SetTextVariable("VOTER", row.Vote.Voter.Name);
                text.SetTextVariable("OLD", Intent(row.OldVote)); text.SetTextVariable("BEST", Intent(row.Best));
                text.SetTextVariable("CHOSEN", Intent(row.Vote));
                text.SetTextVariable("OLD_U", row.OldUtility.ToString("F6")); text.SetTextVariable("BEST_U", row.BestUtility.ToString("F6"));
                text.SetTextVariable("BENEFIT", row.Benefit.ToString("F6")); text.SetTextVariable("COMPETITION", row.Competition.ToString("F6"));
                text.SetTextVariable("POLITICAL", row.PoliticalBenefit.ToString("F6"));
                text.SetTextVariable("CAPACITY", row.CapacityAdjustment.ToString("F6"));
                text.SetTextVariable("SUBJECTIVE", row.Subjective.ToString("F6")); text.SetTextVariable("LIMIT", row.Limit.ToString("F6"));
                text.SetTextVariable("REASON", row.Reason);
                ModLogger.FileDebug(text.ToString());
            }
            if (result.PreparedPlayerVote != null)
            {
                var text = ElectionText(result.Decision, "{=MP_FixedPlayerIntent}[Fief cooperation] {KINGDOM} / {SETTLEMENT}: player={PLAYER}, fixed={VOTE}, awaiting confirmation={WAITING}.");
                text.SetTextVariable("PLAYER", result.PreparedPlayerVote.Voter.Name);
                text.SetTextVariable("VOTE", Intent(result.PreparedPlayerVote));
                text.SetTextVariable("WAITING", result.RequiresPlayerVote ? 1 : 0);
                ModLogger.FileDebug(text.ToString());
            }
        }

        private static string Intent(ClanVote vote) => vote == null ? "NotEvaluated" :
            (vote.Target?.Name.ToString() ?? new TextObject("{=MP_ElectionAbstain}Abstention").ToString()) + $" [{vote.VoteWeight}/{vote.Influence}]";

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
                summary.SetTextVariable("COUNT", result.DisplayVotes.Count(vote => vote.VoteWeight == 0));
                summary.SetTextVariable("VOTES", result.TotalVotes);
                ModLogger.FileDebug(summary.ToString());
            }

            foreach (var vote in result.DisplayVotes.Where(vote => result.ClaimantClans.Count > 0))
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

            var tally = ElectionText(decision, "{=MP_ElectionTally}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {STATUS}, total votes={VOTES}, tally={TALLY}, leading clans={LEADERS}");
            var none = new TextObject("{=MP_ElectionNone}None").ToString();
            tally.SetTextVariable("STATUS", status);
            tally.SetTextVariable("VOTES", result.TotalVotes);
            tally.SetTextVariable("TALLY", result.ClaimantClans.Count == 0 ? none :
                string.Join(", ", result.ClaimantClans.Select(clan => $"{clan.Name} {result.GetVoteCount(clan)} ({result.GetSupportRate(clan):0.##}%)")));
            tally.SetTextVariable("LEADERS", result.HighestVoteClans.Count == 0 ? none :
                string.Join(", ", result.HighestVoteClans.Select(clan => clan.Name.ToString())));
            ModLogger.FileInfo(tally.ToString());
            VoteDistribution(result);
        }

        /// <summary>Records real tiers and nominal participation without quoting or rerunning AI.</summary>
        private static void VoteDistribution(SettlementElectionResult election)
        {
            var votes = election.DisplayVotes.ToArray();
            long investment = votes.Sum(vote => (long)SettlementVoteTierModel.Investment(vote.VoteWeight));
            var text = ElectionText(election.Decision, "{=MP_VoteDistribution}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: eligible={N}, positive voters={POSITIVE}, abstentions={ABSTAIN}, tiers={TIERS}, investment={INVESTMENT}, participation={PARTICIPATION}, commitment={COMMITMENT}, waiting player={WAITING}.");
            text.SetTextVariable("N", election.EligibleVoters.Count);
            text.SetTextVariable("POSITIVE", votes.Count(vote => vote.VoteWeight > 0));
            text.SetTextVariable("ABSTAIN", votes.Count(vote => vote.VoteWeight == 0));
            text.SetTextVariable("TIERS", string.Join(",", Enumerable.Range(0, 5).Select(weight => $"{weight}:{votes.Count(vote => vote.VoteWeight == weight)}")));
            text.SetTextVariable("INVESTMENT", investment.ToString());
            text.SetTextVariable("PARTICIPATION", election.EligibleVoters.Count == 0 ? "0" : (investment / (100d * election.EligibleVoters.Count)).ToString("F6"));
            text.SetTextVariable("COMMITMENT", votes.Sum(vote => (long)vote.Influence).ToString());
            text.SetTextVariable("WAITING", election.RequiresPlayerVote ? 1 : 0);
            ModLogger.FileInfo(text.ToString());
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

            var text = ElectionText(decision, "{=MP_ResolutionPlanned}[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {RULER} selected {RECIPIENT}. council={COUNCIL} support={RATE}% ruling cost={COST}, type={KIND}, candidates={CANDIDATES}, voters={VOTERS}, votes={VOTES}, investment={INVESTMENT}, participation={PARTICIPATION}, ordinary={ORDINARY}, total={TOTAL}, stock={STOCK}");
            text.SetTextVariable("RULER", plan.Ruler.Name);
            text.SetTextVariable("RECIPIENT", plan.Recipient.Name);
            text.SetTextVariable("COUNCIL", plan.Recommended?.Name ?? new TextObject("{=MP_ElectionNone}None"));
            text.SetTextVariable("RATE", plan.Recommended == null ? "0" : plan.Election.GetSupportRate(plan.Recommended).ToString("0.##"));
            text.SetTextVariable("COST", plan.PayableRulingCost);
            text.SetTextVariable("KIND", plan.Kind);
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
                detail.SetTextVariable("RESTRICTION", row.Blocked ?? "None");
                ModLogger.FileDebug(detail.ToString());
                var terms = ElectionText(decision, "{=MP_RulingTerms}[Fief ruling] {KINGDOM} / {SETTLEMENT}: {CLAN}, override={OVERRIDE}, listed ruling={LISTED}, baseline={BASELINE}, increment={INCREMENT}, listed ordinary={ORDINARY}, payable ruling={RULING_PAID}, payable ordinary={ORDINARY_PAID}, ruling relief={RELIEF}, ordinary relief={ORDINARY_RELIEF}, fallback={FALLBACK}, reason={REASON}.");
                terms.SetTextVariable("CLAN", row.Candidate.Name);
                terms.SetTextVariable("OVERRIDE", row.IsOverride ? 1 : 0);
                terms.SetTextVariable("LISTED", row.ListedRulingCost);
                terms.SetTextVariable("BASELINE", row.BaselineRulingCost);
                terms.SetTextVariable("INCREMENT", row.IncrementalOverrideCost);
                terms.SetTextVariable("ORDINARY", row.ListedOrdinaryCost);
                terms.SetTextVariable("RULING_PAID", row.PayableRulingCost);
                terms.SetTextVariable("ORDINARY_PAID", row.PayableOrdinaryCost);
                terms.SetTextVariable("RELIEF", row.RulingRelief);
                terms.SetTextVariable("ORDINARY_RELIEF", row.OrdinaryRelief);
                terms.SetTextVariable("FALLBACK", row.IsLowInfluenceFallback ? 1 : 0);
                terms.SetTextVariable("REASON", row.FallbackReason ?? row.Blocked ?? "FullPrice");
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
            VoteDistribution(plan.Election);
            var row = plan.Selected;
            var summary = ElectionText(plan.Election.Decision, "{=MP_RulingResistanceSummary}[Fief ruling] {KINGDOM} / {SETTLEMENT}: formula=IndependentSmoothStepV1, K=1000, denominator=100N, max tier=150, native quote={QUOTE}, factor={FACTOR}, RoyalPrivilege={PRIVILEGE}, all resistance={RAW}, council baseline={BASELINE}.");
            summary.SetTextVariable("QUOTE", row.RoyalQuote);
            summary.SetTextVariable("FACTOR", (row.RoyalQuote / 100d).ToString("F6"));
            summary.SetTextVariable("PRIVILEGE", row.RoyalPrivilege ? 1 : 0);
            summary.SetTextVariable("RAW", plan.Evaluations.Sum(item => item.ResistanceContribution).ToString("F6"));
            summary.SetTextVariable("BASELINE", row.BaselineRulingCost);
            ModLogger.FileInfo(summary.ToString());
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
                text.SetTextVariable("SHARE", share.ToString("F6"));
                text.SetTextVariable("SMOOTH", SettlementOverrideCostModel.Smooth(share).ToString("F6"));
                text.SetTextVariable("RAW", camp.ResistanceContribution.ToString("F6"));
                text.SetTextVariable("SELECTED", camp.Candidate == plan.Recipient ? 1 : 0);
                ModLogger.FileDebug(text.ToString());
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
            relief.SetTextVariable("PLAYER", plan.Ruler == Clan.PlayerClan ? 1 : 0);
            ModLogger.FileWarn(relief.ToString());
        }

        /// <summary>Reports precomputed political opportunity costs only, never reading live relations or re-scoring during logging.</summary>
        private static void LogRulerRelations(SettlementResolutionResult plan)
        {
            if (!IsPlayerKingdom(plan.Election.Decision)) return;
            foreach (var row in plan.Evaluations.Where(row => row.RelationAssessment != null))
            {
                var text = ElectionText(plan.Election.Decision, "{=MP_RulerRelationCost}[Fief ruling] {KINGDOM} / {SETTLEMENT}: council={COUNCIL}, candidate={CANDIDATE}, relation opportunity cost={RELATION_COST}, influence subjective={INFLUENCE_COST}, net={NET}.");
                text.SetTextVariable("COUNCIL", plan.Recommended.Name);
                text.SetTextVariable("CANDIDATE", row.Candidate.Name);
                text.SetTextVariable("RELATION_COST", row.RelationCost.ToString("F6"));
                text.SetTextVariable("INFLUENCE_COST", row.Subjective.ToString("F6"));
                text.SetTextVariable("NET", row.Net.ToString("F6"));
                ModLogger.FileDebug(text.ToString());
                if (row.Candidate != plan.Recipient && row.Candidate != plan.Recommended) continue;
                foreach (var detail in row.RelationAssessment.Details)
                {
                    var line = ElectionText(plan.Election.Decision, "{=MP_RulerRelationDetail}[Fief ruling] {KINGDOM} / {SETTLEMENT}: ruler={RULER}, other={OTHER}, candidate={CANDIDATE}, assessment before={BEFORE}, ordinary={ORDINARY}, royal={ROYAL}, grant={GRANT}, baseline effective={BASELINE}, candidate effective={EFFECTIVE}, weight={WEIGHT}, weighted loss={LOSS}.");
                    line.SetTextVariable("RULER", plan.Ruler.Name); line.SetTextVariable("OTHER", detail.Clan.Name);
                    line.SetTextVariable("CANDIDATE", row.Candidate.Name); line.SetTextVariable("BEFORE", detail.Before);
                    line.SetTextVariable("ORDINARY", detail.Ordinary); line.SetTextVariable("ROYAL", detail.Royal); line.SetTextVariable("GRANT", detail.Grant);
                    line.SetTextVariable("BASELINE", detail.BaselineDelta); line.SetTextVariable("EFFECTIVE", detail.CandidateDelta);
                    line.SetTextVariable("WEIGHT", detail.Weight.ToString("F6")); line.SetTextVariable("LOSS", detail.WeightedLoss.ToString("F6"));
                    ModLogger.FileDebug(line.ToString());
                }
            }
        }

        /// <summary>Observes callback-driven stock changes after preflight; never adjusts or repeats a write.</summary>
        internal static void BalanceChangedAfterPreflight(SettlementResolutionResult plan, float before)
        {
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
            detail.SetTextVariable("BASE", charge.BaseCost?.ToString() ?? "N/A");
            detail.SetTextVariable("ORDINARY", charge.Amount);
            detail.SetTextVariable("OVERRIDE", clan == plan.Ruler ? plan.PayableRulingCost : 0);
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
            if (before.HasValue && after.HasValue && Math.Abs((double)before.Value - after.Value - cost) >
                Math.Max(0.01, Math.Max(Math.Abs(before.Value), Math.Abs(after.Value)) * 1.2e-7))
                ModLogger.FileWarn(detail.ToString());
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

            text.SetTextVariable("KIND", plan.Kind);
            text.SetTextVariable("LISTED", plan.Selected.ListedRulingCost);
            text.SetTextVariable("RULING", plan.Selected.PayableRulingCost);
            text.SetTextVariable("ORDINARY", plan.Selected.PayableOrdinaryCost);
            text.SetTextVariable("RELIEF", ((long)plan.Selected.RulingRelief + plan.Selected.OrdinaryRelief).ToString());
            text.SetTextVariable("TOTAL", plan.Selected.TotalCost.ToString());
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
