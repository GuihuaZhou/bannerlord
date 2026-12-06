// Creation logging observes the spawned party and the existing execution results.
using System;
using System.Linq;
using ModifiedArmy.ForceManagement.Contracts;
using ModifiedArmy.Recruitment.Diagnostics;
using ModifiedArmy.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Localization;

namespace ModifiedArmy.PartyManagement.Diagnostics
{
    internal static class PartyCreationDiagnostics
    {
        private const string CreatedText = "{=MA_CreateCreated}{LEADER} of {CLAN} created a party at {SITE}. Recruited {FIEF} feudal troops, {PRO} professionals and {MERC} mercenaries. Total {TOTAL}. Attempt: {ATTEMPT}.";
        private const string ShortText = "{=MA_CreateShort}{LEADER} of {CLAN} created a party at {SITE} and finished initial recruitment below the minimum. Retained {TOTAL} members of the required {MINIMUM}. {DETAILS} Attempt: {ATTEMPT}.";
        private const string NoSourcesText = "{=MA_CreateNoSources}{LEADER} of {CLAN} created a party at {SITE} and found no eligible live sources. Retained {TOTAL} members of the required {MINIMUM}. {DETAILS} Attempt: {ATTEMPT}.";
        private const string NoTransfersText = "{=MA_CreateNoTransfers}{LEADER} of {CLAN} created a party at {SITE} and recruited no troops from the attempted sources. Retained {TOTAL} members of the required {MINIMUM}. {DETAILS} Attempt: {ATTEMPT}.";
        private const string CapacityText = "{=MA_CreateCapacity}{LEADER} of {CLAN} created a party at {SITE} and had insufficient live capacity. Retained {TOTAL} members of the required {MINIMUM}. {DETAILS} Attempt: {ATTEMPT}.";
        private const string TargetText = "{=MA_CreateTarget}{LEADER} of {CLAN} created a party at {SITE} and had an insufficient live target. Retained {TOTAL} members of the required {MINIMUM}. {DETAILS} Attempt: {ATTEMPT}.";
        private const string NotExecutedText = "{=MA_CreateNotExecuted}{LEADER} of {CLAN} created a party at {SITE} and did not execute initial recruitment. Retained {TOTAL} members of the required {MINIMUM}. {DETAILS} Attempt: {ATTEMPT}.";
        private const string BindingText = "{=MA_CreateBinding}{LEADER} of {CLAN}: Binding commit rejected. {DETAILS} Attempt: {ATTEMPT}.";
        private const string SiteText = "{=MA_CreateSite}{LEADER} of {CLAN}: Initialization settlement mismatch. {DETAILS} Attempt: {ATTEMPT}.";
        private const string ClanText = "{=MA_CreateClan}{LEADER} of {CLAN}: Initialization clan mismatch. {DETAILS} Attempt: {ATTEMPT}.";
        private const string PreviewText = "{=MA_CreatePreview}{LEADER} of {CLAN}: Initialization preview mismatch. {DETAILS} Attempt: {ATTEMPT}.";
        private const string ServicesText = "{=MA_CreateServices}{LEADER} of {CLAN}: Required creation service unavailable. {DETAILS} Attempt: {ATTEMPT}.";
        private const string NullText = "{=MA_CreateNull}{LEADER} of {CLAN}: Native spawn returned no party. {DETAILS} Attempt: {ATTEMPT}.";
        private const string BeforeText = "{=MA_CreateBefore}{LEADER} of {CLAN}: Exception before obtaining a party. {DETAILS} Attempt: {ATTEMPT}.";
        private const string InitText = "{=MA_CreateInit}{LEADER} of {CLAN}: Exception during party initialization. {DETAILS} Attempt: {ATTEMPT}.";
        private const string LiveText = "{=MA_CreateLive}{LEADER} of {CLAN}: Exception during initial recruitment. {DETAILS} Attempt: {ATTEMPT}.";
        private const string CleanupText = "{=MA_CreateCleanup}{LEADER} of {CLAN}: Exception during creation cleanup. {DETAILS} Attempt: {ATTEMPT}.";
        private const string NumbersText = "{=MA_CreateNumbers}At {SITE}, preview capacity {LIMIT}, target {TARGET}, approved feudal {FIEF} and professional {PRO}. Live capacity {LIVE_LIMIT}, target {LIVE_TARGET}. {SOURCES}";
        private const string UnknownText = "{=MA_CreateUnknown}unknown";
        private const string FiefText = "{=MA_CreateFief}Feudal troops";
        private const string ProfessionalText = "{=MA_CreateProfessional}Professional troops";
        private const string MercenaryText = "{=MA_CreateMercenary}Mercenaries";
        private const string NoCandidateText = "{=MA_CreateNoCandidate}{SOURCE}: no candidate, rejection reason unavailable. ";
        private const string SkippedText = "{=MA_CreateSkipped}{SOURCE}: {COUNT} available, execution skipped because the party reached capacity. ";
        private const string MissingText = "{=MA_CreateMissing}{SOURCE}: {COUNT} available, execution result unavailable. ";
        private const string TransferText = "{=MA_CreateTransfer}{SOURCE}: {COUNT} available, requested {REQUESTED}, approved {APPROVED}, transferred {MOVED}. Status: {STATUS}. Reason: {REASON}. ";
        private const string Category = "{=MA_CreateCategory}[Party creation]";

        internal static bool ShouldLog(Hero leader) => RecruitmentLogFilter.ShouldLog(leader?.Clan);

        internal static bool TraceEnabled(Clan clan, LogLevel level = LogLevel.Debug) =>
            !string.Equals(Environment.GetEnvironmentVariable("MODIFIEDARMY_PARTY_CREATION_DIAGNOSTICS"),
                "0", StringComparison.Ordinal) &&
            ModLogger.IsFileEnabled(level) && RecruitmentLogFilter.ShouldLog(clan);

        /// <summary>Reports one failed evaluation with counts from the original checks.</summary>
        internal static void NoApprovedBase(Hero leader, string attempt, int minimum,
            System.Collections.Generic.IReadOnlyCollection<Models.PartyCreationSiteResult> sites,
            System.Collections.Generic.IEnumerable<string> reasons)
        {
            var bases = sites.Where(site => site.Settlement?.IsFortification == true).ToList();
            var eligible = bases.Where(site => site.BindingEligible).ToList();
            var outcomes = reasons.ToList();
            string template = bases.Count == 0
                ? "{=MA_CreateNoFiefs}[Party creation] {LEADER} of {CLAN} in {KINGDOM} has no clan fief to reserve. Attempt: {ATTEMPT}."
                : eligible.Count == 0
                    ? "{=MA_CreateNoBindableBase}[Party creation] {LEADER} of {CLAN} in {KINGDOM} found no bindable base among {SITES} fiefs. Reasons: {REASONS}. Attempt: {ATTEMPT}."
                    : outcomes.Count == 0
                        ? "{=MA_CreateNoEstimatedSupply}[Party creation] {LEADER} of {CLAN} in {KINGDOM} found insufficient estimated supply at {ELIGIBLE} bindable fiefs. Required reinforcements: {MINIMUM}. Maximum estimate: {MAXIMUM}. Attempt: {ATTEMPT}."
                        : outcomes.All(reason => reason == "ReservationRejected")
                            ? "{=MA_CreateNoReservation}[Party creation] {LEADER} of {CLAN} in {KINGDOM} could not reserve any of {OUTCOMES} attempted fiefs. Attempt: {ATTEMPT}."
                            : "{=MA_CreateNoPreview}[Party creation] {LEADER} of {CLAN} in {KINGDOM} found no approved preview among {SITES} evaluated fiefs. Outcomes: {REASONS}. Attempt: {ATTEMPT}.";
            var text = Create(leader, attempt, template);
            text.SetTextVariable("KINGDOM", leader.Clan.Kingdom.Name);
            text.SetTextVariable("SITES", bases.Count);
            text.SetTextVariable("ELIGIBLE", eligible.Count);
            text.SetTextVariable("MINIMUM", minimum);
            text.SetTextVariable("MAXIMUM", eligible.Select(site => site.EstimatedCombinedRegulars).DefaultIfEmpty().Max());
            text.SetTextVariable("OUTCOMES", outcomes.Count);
            text.SetTextVariable("REASONS", string.Join(", ", outcomes
                .Concat(bases.Where(site => !site.BindingEligible).Select(site => site.RejectionReason))
                .GroupBy(reason => reason).Select(group => group.Key + ": " + group.Count())));
            ModLogger.FileDebug(text.ToString());
        }

        /// <summary>Reports the recorded preflight estimate for one real fortification.</summary>
        internal static void Site(Hero leader, string attempt, Models.PartyCreationSiteResult site)
        {
            var text = Create(leader, attempt,
                "{=MA_CreateSiteTrace}[Creation base] {LEADER} of {CLAN} in {KINGDOM} evaluated {SITE}, owned by {OWNER}. Reason: {REASON}. Eligible feudal stock: {STOCK}. Minimum batch: {BATCH}. Estimated feudal: {FIEF}. Safe garrison estimate: {PRO}. Required reinforcements: {MINIMUM}. Attempt: {ATTEMPT}.");
            text.SetTextVariable("KINGDOM", leader.Clan.Kingdom.Name);
            text.SetTextVariable("SITE", site.Settlement.Name);
            text.SetTextVariable("OWNER", site.Settlement.OwnerClan?.Name ?? new TextObject(UnknownText));
            text.SetTextVariable("REASON", site.RejectionReason);
            text.SetTextVariable("STOCK", site.EligibleFiefStock);
            text.SetTextVariable("BATCH", site.MinimumFiefBatch);
            text.SetTextVariable("FIEF", site.EstimatedFiefRegulars);
            text.SetTextVariable("PRO", site.EstimatedGarrisonRegulars);
            text.SetTextVariable("MINIMUM", site.MinimumRequired);
            ModLogger.FileDebug(text.ToString());
        }

        /// <summary>Reports an observed preview rejection without rerunning approvals.</summary>
        internal static void PreviewRejected(Hero leader, InitialMobilizationPreview preview)
        {
            var text = Create(leader, preview.AttemptId,
                "{=MA_CreatePreviewTrace}[Creation preview] {LEADER} of {CLAN} in {KINGDOM} could not pass preview at {SITE}. Reason: {REASON}. {DETAILS} Attempt: {ATTEMPT}.");
            text.SetTextVariable("KINGDOM", leader.Clan.Kingdom.Name);
            text.SetTextVariable("SITE", preview.BaseSettlement.Name);
            text.SetTextVariable("REASON", preview.RejectReason ?? "InsufficientApprovedRegulars");
            string details = string.Empty;
            if (preview.InitialMemberCount > 0)
            {
                bool capacityRejected = preview.RejectReason == "PartyLimitBelowMinimum";
                bool targetRejected = preview.RejectReason == "TargetBelowMinimum";
                var values = new TextObject(capacityRejected
                    ? "{=MA_CreatePreviewCapacity}Estimated capacity: {LIMIT}. Required members: {MINIMUM}."
                    : targetRejected
                        ? "{=MA_CreatePreviewTarget}Estimated capacity: {LIMIT}. Target: {TARGET}. War disposition: {DISPOSITION}. Required members: {MINIMUM}."
                        : "{=MA_CreatePreviewSources}Required reinforcements: {MINIMUM}. Counted feudal: {FIEF}. Counted professional: {PRO}. Feudal preview reason: {FIEF_REASON}.");
                values.SetTextVariable("LIMIT", preview.AssumedPartyLimit);
                values.SetTextVariable("TARGET", preview.TargetCount);
                values.SetTextVariable("MINIMUM", capacityRejected || targetRejected
                    ? preview.MinimumPartyMembers : preview.RequiredNewTroops);
                values.SetTextVariable("FIEF", preview.ApprovedFiefCount);
                values.SetTextVariable("PRO", preview.ApprovedGarrisonCount);
                values.SetTextVariable("DISPOSITION", preview.ObservedTarget?.WarDisposition.ToString("0.##") ?? new TextObject(UnknownText).ToString());
                values.SetTextVariable("FIEF_REASON", preview.ObservedFiefReason ?? new TextObject(UnknownText).ToString());
                details = values.ToString();
            }
            text.SetTextVariable("DETAILS", details);
            ModLogger.FileDebug(text.ToString());
        }

        /// <summary>Reports the actual values used by the native clan creation check.</summary>
        internal static void ClanCheck(int count, int limit, Clan clan, bool isNewGame)
        {
            try
            {
                if (!TraceEnabled(clan)) return;
                var text = new TextObject(count >= limit
                    ? "{=MA_CreateBlockedLimit}[Creation check] {CLAN} in {KINGDOM}, tier {TIER}, has {FIEFS} fiefs and {COUNT} war parties. Effective limit {LIMIT} reached. Initial setup: {INITIAL}."
                    : "{=MA_CreateOpenLimit}[Creation check] {CLAN} in {KINGDOM}, tier {TIER}, has {FIEFS} fiefs and {COUNT} war parties. Effective limit {LIMIT}. Open slots: {SLOTS}. Initial setup: {INITIAL}.");
                text.SetTextVariable("CLAN", clan.Name);
                text.SetTextVariable("KINGDOM", clan.Kingdom.Name);
                text.SetTextVariable("TIER", clan.Tier);
                text.SetTextVariable("FIEFS", clan.Fiefs.Count);
                text.SetTextVariable("COUNT", count);
                text.SetTextVariable("LIMIT", limit);
                text.SetTextVariable("SLOTS", limit - count);
                text.SetTextVariable("INITIAL", isNewGame.ToString());
                ModLogger.FileDebug(text.ToString());
            }
            catch (Exception) { /* Diagnostics must leave the native check running. */ }
        }

        /// <summary>Reports when native selection actually returned no commander.</summary>
        internal static void CommanderObserved(Hero commander, Clan clan)
        {
            try
            {
                if (commander != null || !TraceEnabled(clan)) return;
                var text = new TextObject(
                    "{=MA_CreateNoCommander}[Creation check] {CLAN} in {KINGDOM} had no available commander.");
                text.SetTextVariable("CLAN", clan.Name);
                text.SetTextVariable("KINGDOM", clan.Kingdom.Name);
                ModLogger.FileDebug(text.ToString());
            }
            catch (Exception) { /* Diagnostics must leave native selection running. */ }
        }

        /// <summary>Reports the combined score read from the native comparison stack.</summary>
        internal static void ScoreObserved(float score, Clan clan)
        {
            try
            {
                if (!TraceEnabled(clan)) return;
                var text = new TextObject(score > 100f
                    ? "{=MA_CreateScorePass}[Creation check] {CLAN} in {KINGDOM} passed the creation score check with {SCORE}, above 100."
                    : "{=MA_CreateScoreFail}[Creation check] {CLAN} in {KINGDOM} failed the creation score check with {SCORE}. The score must exceed 100.");
                text.SetTextVariable("CLAN", clan.Name);
                text.SetTextVariable("KINGDOM", clan.Kingdom.Name);
                text.SetTextVariable("SCORE", score.ToString("0.##"));
                ModLogger.FileDebug(text.ToString());
            }
            catch (Exception) { /* Diagnostics must leave native scoring running. */ }
        }

        /// <summary>Observes lord party lifecycle events while native ownership is still available.</summary>
        internal static void Lifecycle(MobileParty party, bool destroyed, PartyBase destroyer)
        {
            Clan clan = party?.ActualClan;
            if (party?.IsLordParty != true || clan == null || clan == Clan.PlayerClan ||
                clan.IsMinorFaction || clan.IsRebelClan || !TraceEnabled(clan, LogLevel.Info))
                return;

            var text = new TextObject(destroyed
                ? "{=MA_CreateLifecycleDestroyed}[Party destroyed] {PARTY} of {CLAN} in {KINGDOM} was reported destroyed with {MEMBERS} members at the event. Destroyer: {DESTROYER}. Party ID: {ID}."
                : "{=MA_CreateLifecycleDisband}[Party disband] {PARTY} of {CLAN} in {KINGDOM} began disbanding with {MEMBERS} members. Party ID: {ID}.");
            text.SetTextVariable("PARTY", party.Name);
            text.SetTextVariable("CLAN", clan.Name);
            text.SetTextVariable("KINGDOM", clan.Kingdom.Name);
            text.SetTextVariable("MEMBERS", party.Party.NumberOfAllMembers);
            text.SetTextVariable("ID", party.StringId);
            text.SetTextVariable("DESTROYER", destroyer?.Name ?? new TextObject(UnknownText));
            ModLogger.FileInfo(text.ToString());
        }

        internal static void ServiceUnavailable(Hero leader, string attempt) =>
            Report(leader, attempt, LogLevel.Error, ServicesText);

        internal static void Failed(Hero leader, string attempt, string reason) =>
            Report(leader, attempt, reason == "SpawnReturnedNull" ? LogLevel.Error : LogLevel.Warn,
                reason == "SpawnReturnedNull" ? NullText : BindingText);

        internal static void Exception(Hero leader, MobileParty party, string attempt,
            string stage, Exception exception, bool retained, string originalReason = null)
        {
            if (!ShouldLog(leader)) return;
            string template = originalReason != null ? CleanupText :
                retained ? LiveText : party != null ? InitText : BeforeText;
            string details = string.Join(" · ", new[] { originalReason, stage,
                exception.GetType().Name, exception.Message, party?.StringId,
                party?.IsActive.ToString(), party?.Party.NumberOfAllMembers.ToString() }
                .Where(value => !string.IsNullOrEmpty(value)));
            Report(leader, attempt, LogLevel.Error, template, details);
        }

        /// <summary>Classifies one outcome using the live result and observed roster.</summary>
        internal static void Commit(Hero leader, MobileParty party,
            InitialMobilizationPreview preview, InitialMobilizationCommitResult result)
        {
            if (!ShouldLog(leader)) return;
            int total = party.Party.NumberOfAllMembers;
            if (result.Status == InitialMobilizationCommitStatus.Rejected)
            {
                string mismatch = result.ReasonCode == "InitializationClanMismatch" ? ClanText :
                    result.ReasonCode == "InitializationSiteMismatch" ? SiteText : PreviewText;
                Report(leader, preview.AttemptId, LogLevel.Warn, mismatch,
                    preview.BaseSettlement.Name.ToString() + " · " + party.StringId);
                return;
            }

            bool recovery = result.Observations.Any(item =>
                item.Result?.Status == TransferCommitStatus.RecoveryRequired ||
                item.Result?.ReasonCode?.StartsWith("MercenaryPurchaseStopped:", StringComparison.Ordinal) == true);
            var level = recovery ? LogLevel.Error :
                total >= preview.MinimumPartyMembers ? LogLevel.Info : LogLevel.Warn;
            string template = recovery ? LiveText : level == LogLevel.Info ? CreatedText :
                result.LiveTarget?.PartyLimit < preview.MinimumPartyMembers ? CapacityText :
                result.LiveTarget?.TargetCount < preview.MinimumPartyMembers ? TargetText :
                result.Observations.Count == 0 ? NoSourcesText :
                !result.Observations.Any(item => item.Attempted) ? NotExecutedText :
                result.CommittedFiefCount + result.CommittedGarrisonCount + result.CommittedMercenaryCount == 0
                    ? NoTransfersText : ShortText;
            TextObject message = Create(leader, preview.AttemptId, template);
            message.SetTextVariable("SITE", preview.BaseSettlement.Name);
            message.SetTextVariable("TOTAL", total);
            message.SetTextVariable("MINIMUM", preview.MinimumPartyMembers);
            message.SetTextVariable("FIEF", result.CommittedFiefCount);
            message.SetTextVariable("PRO", result.CommittedGarrisonCount);
            message.SetTextVariable("MERC", result.CommittedMercenaryCount);
            if (level != LogLevel.Info)
                message.SetTextVariable("DETAILS", Describe(preview, result));
            Write(level, message);
        }

        private static TextObject Describe(InitialMobilizationPreview preview, InitialMobilizationCommitResult result)
        {
            var text = new TextObject(NumbersText);
            text.SetTextVariable("SITE", preview.BaseSettlement.Name);
            text.SetTextVariable("LIMIT", preview.AssumedPartyLimit);
            text.SetTextVariable("TARGET", preview.TargetCount);
            text.SetTextVariable("FIEF", preview.ApprovedFiefCount);
            text.SetTextVariable("PRO", preview.ApprovedGarrisonCount);
            text.SetTextVariable("LIVE_LIMIT", result.LiveTarget?.PartyLimit.ToString() ?? new TextObject(UnknownText).ToString());
            text.SetTextVariable("LIVE_TARGET", result.LiveTarget?.TargetCount.ToString() ?? new TextObject(UnknownText).ToString());
            var sources = result.Observations.Select(item => DescribeSource(item.Candidate.SourceKind, item))
                .Concat(new[] { PartyForceSourceKind.Fief, PartyForceSourceKind.Professional, PartyForceSourceKind.Mercenary }
                    .Where(kind => !result.Observations.Any(item => item.Candidate.SourceKind == kind))
                    .Select(kind => DescribeSource(kind, null)));
            text.SetTextVariable("SOURCES", string.Concat(sources));
            return text;
        }

        private static string DescribeSource(PartyForceSourceKind kind, InitialMobilizationObservation item)
        {
            var text = new TextObject(item == null ? NoCandidateText :
                !item.Attempted ? SkippedText : item.Result == null ? MissingText : TransferText);
            text.SetTextVariable("SOURCE", new TextObject(kind == PartyForceSourceKind.Fief ? FiefText :
                kind == PartyForceSourceKind.Professional ? ProfessionalText : MercenaryText));
            if (item != null) text.SetTextVariable("COUNT", item.Candidate.AvailableCount);
            if (item?.Result != null)
            {
                string unknown = new TextObject(UnknownText).ToString();
                bool hasApproval = item.Result.SourceFingerprint != null ||
                    item.Result.DestinationFingerprint != null;
                text.SetTextVariable("REQUESTED", item.Result.RequestedCount > 0
                    ? item.Result.RequestedCount.ToString() : unknown);
                text.SetTextVariable("APPROVED", hasApproval
                    ? item.Result.ApprovedCount.ToString() : unknown);
                text.SetTextVariable("MOVED", item.Result.TransferredCount);
                text.SetTextVariable("STATUS", item.Result.Status.ToString());
                text.SetTextVariable("REASON", item.Result.ReasonCode ?? new TextObject(UnknownText).ToString());
            }
            return text.ToString();
        }

        private static void Report(Hero leader, string attempt, LogLevel level, string template, string details = "")
        {
            if (!ShouldLog(leader)) return;
            TextObject text = Create(leader, attempt, template);
            text.SetTextVariable("DETAILS", details);
            Write(level, text);
        }

        private static TextObject Create(Hero leader, string attempt, string template)
        {
            var text = new TextObject(template);
            text.SetTextVariable("LEADER", leader?.Name ?? TextObject.GetEmpty());
            text.SetTextVariable("CLAN", leader?.Clan?.Name ?? TextObject.GetEmpty());
            text.SetTextVariable("ATTEMPT", attempt);
            return text;
        }

        private static void Write(LogLevel level, TextObject message)
        {
            if (!ModLogger.IsEnabled(level)) return;
            string text = new TextObject(Category) + " " + message.ToString()
                .Replace('=', '：').Replace(';', '，').Replace("->", " to ").Replace('\r', ' ').Replace('\n', ' ');
            if (level == LogLevel.Error) ModLogger.Error(text);
            else if (level == LogLevel.Warn) ModLogger.Warn(text);
            else ModLogger.Info(text);
        }
    }
}
