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

        internal static bool TraceEnabled(Clan clan) =>
            ModLogger.IsEnabled(LogLevel.Debug) && RecruitmentLogFilter.ShouldLog(clan);

        /// <summary>Reports one failed evaluation with counts from the original checks.</summary>
        internal static void NoApprovedBase(Hero leader, string attempt, int minimum,
            System.Collections.Generic.IReadOnlyCollection<Models.PartyCreationSiteResult> sites,
            System.Collections.Generic.IEnumerable<string> reasons)
        {
            var eligible = sites.Where(site => site.BindingEligible).ToList();
            var text = Create(leader, attempt,
                "{=MA_CreateBlockedBase}[Party creation] {LEADER} of {CLAN} in {KINGDOM}: no base approved. Sites checked: {SITES}. Binding eligible: {ELIGIBLE}. Estimated sources meeting required reinforcements of {MINIMUM}: {ENOUGH}. Reservation and preview outcomes: {REASONS}. Attempt: {ATTEMPT}.");
            text.SetTextVariable("KINGDOM", leader.Clan.Kingdom.Name);
            text.SetTextVariable("SITES", sites.Count);
            text.SetTextVariable("ELIGIBLE", eligible.Count);
            text.SetTextVariable("MINIMUM", minimum);
            text.SetTextVariable("ENOUGH", eligible.Count(site => site.EstimatedCombinedRegulars >= minimum));
            text.SetTextVariable("REASONS", string.Join(", ", reasons.GroupBy(reason => reason)
                .Select(group => group.Key + ": " + group.Count())));
            ModLogger.FileDebug(text.ToString());
        }

        /// <summary>Reports a native spawn check blocked by the effective clan limit.</summary>
        internal static void AtClanLimit(Clan clan, int count, int limit)
        {
            var text = new TextObject(
                "{=MA_CreateBlockedLimit}[Party creation] {CLAN} in {KINGDOM} has {COUNT} war parties, an effective limit of {LIMIT} and {FIEFS} fiefs. Native creation is blocked by the clan limit.");
            text.SetTextVariable("CLAN", clan.Name);
            text.SetTextVariable("KINGDOM", clan.Kingdom.Name);
            text.SetTextVariable("COUNT", count);
            text.SetTextVariable("LIMIT", limit);
            text.SetTextVariable("FIEFS", clan.Fiefs.Count);
            ModLogger.FileDebug(text.ToString());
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
