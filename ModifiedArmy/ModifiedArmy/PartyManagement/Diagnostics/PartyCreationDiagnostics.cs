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
        private const string CreatedText = "{=MA_CreateCreated}[Party creation] {LEADER} of {CLAN} formed a party at {SITE}. Expected {APPROVED} regulars. Received {FIEF} feudal and {PRO} professional troops totaling {REGULAR}. Mercenaries {MERC}. Party size {TOTAL}.";
        private const string ShortText = "{=MA_CreateShort}[Party creation] {LEADER} of {CLAN} kept the undersized party at {SITE}. Expected {APPROVED} regulars. Received {FIEF} feudal and {PRO} professional troops totaling {REGULAR}. Short by {GAP}. Mercenaries {MERC}. Party size {TOTAL}.";
        private const string NoSourcesText = "{=MA_CreateNoSources}[Party creation] {LEADER} of {CLAN} kept the party because no recruits were available at {SITE}. Expected {APPROVED} regulars. Received {FIEF} feudal and {PRO} professional troops totaling {REGULAR}. Short by {GAP}. Mercenaries {MERC}. Party size {TOTAL}.";
        private const string NoTransfersText = "{=MA_CreateNoTransfers}[Party creation] {LEADER} of {CLAN} kept the party after recruiting no troops at {SITE}. Expected {APPROVED} regulars. Received {FIEF} feudal and {PRO} professional troops totaling {REGULAR}. Short by {GAP}. Mercenaries {MERC}. Party size {TOTAL}.";
        private const string CapacityText = "{=MA_CreateCapacity}[Party creation] {LEADER} of {CLAN} kept the party at reduced capacity at {SITE}. Expected {APPROVED} regulars. Received {FIEF} feudal and {PRO} professional troops totaling {REGULAR}. Short by {GAP}. Mercenaries {MERC}. Party size {TOTAL}.";
        private const string NotExecutedText = "{=MA_CreateNotExecuted}[Party creation] {LEADER} of {CLAN} kept the party without recruiting at {SITE}. Expected {APPROVED} regulars. Received {FIEF} feudal and {PRO} professional troops totaling {REGULAR}. Short by {GAP}. Mercenaries {MERC}. Party size {TOTAL}.";
        private const string BindingText = "{=MA_CreateBinding}[Party binding] {LEADER} of {CLAN} could not assign a base.";
        private const string WageText = "{=MA_CreateWageCommit}[Party creation] {LEADER} of {CLAN} could not set the wage limit.";
        private const string SiteText = "{=MA_CreateSite}[Party creation] {LEADER} of {CLAN} is outside the planned base {DETAILS}.";
        private const string ClanText = "{=MA_CreateClan}[Party creation] {LEADER} of {CLAN} belongs to a different clan {DETAILS}.";
        private const string PreviewText = "{=MA_CreatePreview}[Party creation] {LEADER} of {CLAN} has an invalid party plan {DETAILS}.";
        private const string ServicesText = "{=MA_CreateServices}[Party creation] {LEADER} of {CLAN} cannot access party services.";
        private const string NullText = "{=MA_CreateNull}[Party creation] {LEADER} of {CLAN} could not spawn a party.";
        private const string BeforeText = "{=MA_CreateBefore}[Party creation] {LEADER} of {CLAN} encountered an error before creation {DETAILS}.";
        private const string InitText = "{=MA_CreateInit}[Party creation] {LEADER} of {CLAN} encountered an initialization error {DETAILS}.";
        private const string LiveText = "{=MA_CreateLive}[Party creation] {LEADER} of {CLAN} encountered a recruitment error {DETAILS}.";
        private const string CleanupText = "{=MA_CreateCleanup}[Party creation] {LEADER} of {CLAN} encountered a cleanup error {DETAILS}.";
        private const string UnknownText = "{=MA_CreateUnknown}unknown";

        internal static bool ShouldLog(Hero leader) => RecruitmentLogFilter.ShouldLogCreation(leader?.Clan);

        internal static bool TraceEnabled(Clan clan, LogLevel level = LogLevel.Debug) =>
            !string.Equals(Environment.GetEnvironmentVariable("MODIFIEDARMY_PARTY_CREATION_DIAGNOSTICS"),
                "0", StringComparison.Ordinal) &&
            ModLogger.IsFileEnabled(level) && RecruitmentLogFilter.ShouldLogCreation(clan);

        /// <summary>Reports one failed evaluation with counts from the original checks.</summary>
        internal static void NoApprovedBase(Hero leader, string attempt,
            System.Collections.Generic.IReadOnlyCollection<Models.PartyCreationSiteResult> sites,
            System.Collections.Generic.IEnumerable<string> reasons)
        {
            if (!TraceEnabled(leader?.Clan)) return;
            var bases = (sites ?? Array.Empty<Models.PartyCreationSiteResult>()).Where(site => site?.Settlement?.IsFortification == true).ToList();
            var eligible = bases.Where(site => site.BindingEligible).ToList();
            var outcomes = (reasons ?? Array.Empty<string>()).ToList();
            string template = bases.Count == 0
                ? "{=MA_CreateNoFiefs}[Party creation] {LEADER} of {CLAN} has no fief for a new party."
                : eligible.Count == 0
                    ? "{=MA_CreateNoBindableBase}[Party binding] {LEADER} of {CLAN} found no available base among {SITES} fiefs {REASONS}."
                        : outcomes.Count > 0 && outcomes.All(reason => reason == "ReservationRejected")
                            ? "{=MA_CreateNoReservation}[Party creation] {LEADER} of {CLAN} could not reserve any of {OUTCOMES} fiefs."
                            : "{=MA_CreateNoPreview}[Party creation] {LEADER} of {CLAN} found no suitable base among {SITES} fiefs.";
            var text = Create(leader, attempt, template);
            text.SetTextVariable("KINGDOM", leader?.Clan?.Kingdom?.Name ?? new TextObject(UnknownText));
            text.SetTextVariable("SITES", bases.Count);
            text.SetTextVariable("OUTCOMES", outcomes.Count);
            text.SetTextVariable("REASONS", string.Join(" ", bases.Where(site => !site.BindingEligible)
                .GroupBy(site => site.RejectionReason).Select(group => Reason(group.Key) + " " + group.Count())));
            ModLogger.Creation(LogLevel.Debug, text.ToString(), true);
        }

        /// <summary>Reports an observed preview rejection without rerunning approvals.</summary>
        internal static void PreviewRejected(Hero leader, InitialMobilizationPreview preview, Models.PartyCreationSiteResult site)
        {
            if (preview?.BaseSettlement == null || site == null || !TraceEnabled(leader?.Clan)) return;
            var text = Create(leader, preview.AttemptId,
                "{=MA_CreatePreviewTrace}[Creation preview] {LEADER} of {CLAN} in {KINGDOM} could not form a party at {SITE} {REASON}. {DETAILS}");
            text.SetTextVariable("KINGDOM", leader?.Clan?.Kingdom?.Name ?? new TextObject(UnknownText));
            text.SetTextVariable("SITE", preview.BaseSettlement.Name);
            text.SetTextVariable("REASON", Reason(preview.RejectReason));
            string details = string.Empty;
            if (preview.InitialMemberCount > 0)
            {
                var values = new TextObject("{=MA_CreatePreviewCapacity}Feudal stock {STOCK} minimum batch {BATCH}. Approved {FIEF} feudal and {PRO} professional troops. Total {SUM}. Required {MINIMUM}.");
                values.SetTextVariable("STOCK", site.EligibleFiefStock);
                values.SetTextVariable("BATCH", site.MinimumFiefBatch);
                values.SetTextVariable("FIEF", preview.ApprovedFiefCount);
                values.SetTextVariable("PRO", preview.ApprovedGarrisonCount);
                values.SetTextVariable("SUM", preview.ApprovedTotal);
                values.SetTextVariable("MINIMUM", InitialMobilizationPreview.MinimumInitialRegulars);
                details = values.ToString();
            }
            text.SetTextVariable("DETAILS", details);
            ModLogger.Creation(LogLevel.Debug, text.ToString(), true);
        }

        /// <summary>Reports the actual values used by the native clan creation check.</summary>
        internal static void ClanCheck(int count, int limit, Clan clan, bool isNewGame)
        {
            try
            {
                if (!TraceEnabled(clan)) return;
                var text = new TextObject(count >= limit
                    ? "{=MA_CreateBlockedLimit}[Creation check] {CLAN} in {KINGDOM} has {COUNT} parties and has reached its limit of {LIMIT}."
                    : "{=MA_CreateOpenLimit}[Creation check] {CLAN} in {KINGDOM} has {COUNT} parties out of {LIMIT} with {SLOTS} slots left.");
                text.SetTextVariable("CLAN", clan.Name);
                text.SetTextVariable("KINGDOM", clan.Kingdom.Name);
                text.SetTextVariable("COUNT", count);
                text.SetTextVariable("LIMIT", limit);
                text.SetTextVariable("SLOTS", limit - count);
                ModLogger.Creation(LogLevel.Debug, text.ToString(), true);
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
                    "{=MA_CreateNoCommander}[Creation check] {CLAN} in {KINGDOM} has no available commander.");
                text.SetTextVariable("CLAN", clan.Name);
                text.SetTextVariable("KINGDOM", clan.Kingdom.Name);
                ModLogger.Creation(LogLevel.Debug, text.ToString(), true);
            }
            catch (Exception) { /* Diagnostics must leave native selection running. */ }
        }

        /// <summary>Observes lord party lifecycle events while native ownership is still available.</summary>
        internal static void Lifecycle(MobileParty party, bool destroyed, PartyBase destroyer)
        {
            Clan clan = party?.ActualClan;
            if (party?.IsLordParty != true || clan == null || clan == Clan.PlayerClan ||
                clan.IsMinorFaction || clan.IsRebelClan || !TraceEnabled(clan, LogLevel.Info))
                return;

            var text = new TextObject(destroyed
                ? "{=MA_CreateLifecycleDestroyed}[Party destroyed] {DESTROYER} defeated {PARTY} of {CLAN} in {KINGDOM} with {MEMBERS} members."
                : "{=MA_CreateLifecycleDisband}[Party disband] {PARTY} of {CLAN} in {KINGDOM} is disbanding with {MEMBERS} members.");
            text.SetTextVariable("PARTY", party.Name);
            text.SetTextVariable("CLAN", clan.Name);
            text.SetTextVariable("KINGDOM", clan.Kingdom.Name);
            text.SetTextVariable("MEMBERS", party.Party.NumberOfAllMembers);
            text.SetTextVariable("DESTROYER", destroyer?.Name ?? new TextObject(UnknownText));
            ModLogger.Creation(LogLevel.Info, text.ToString(), true);
        }

        internal static void ServiceUnavailable(Hero leader, string attempt) =>
            Report(leader, attempt, LogLevel.Error, ServicesText);

        internal static void Failed(Hero leader, string attempt, string reason)
        {
            if (reason?.StartsWith("InsufficientClanWageAllocation", StringComparison.Ordinal) == true) return;
            Report(leader, attempt, reason == "SpawnReturnedNull" ? LogLevel.Error : LogLevel.Warn,
                reason == "SpawnReturnedNull" ? NullText :
                reason == "WageAllocationCommitRejected" ? WageText : BindingText, reason);
        }

        internal static void Exception(Hero leader, MobileParty party, string attempt,
            string stage, Exception exception, bool retained, string originalReason = null)
        {
            if (!ShouldLog(leader)) return;
            string template = originalReason != null ? CleanupText :
                retained ? LiveText : party != null ? InitText : BeforeText;
            string details = stage + " " + exception.GetType().Name + " " + exception.Message;
            Report(leader, attempt, LogLevel.Error, template, details);
        }

        /// <summary>Classifies one outcome using the live result and observed roster.</summary>
        internal static void Commit(Hero leader, MobileParty party,
            InitialMobilizationPreview preview, InitialMobilizationCommitResult result)
        {
            if (!ShouldLog(leader)) return;
            if (party?.Party == null || preview?.BaseSettlement == null || result == null) return;
            int total = party.Party.NumberOfAllMembers;
            int regular = result.Regulars;
            const int minimum = InitialMobilizationPreview.MinimumInitialRegulars;
            if (result.Status == InitialMobilizationCommitStatus.Rejected)
            {
                string mismatch = result.ReasonCode == "InitializationClanMismatch" ? ClanText :
                    result.ReasonCode == "InitializationSiteMismatch" ? SiteText : PreviewText;
                Report(leader, preview.AttemptId, LogLevel.Warn, mismatch,
                    preview.BaseSettlement.Name.ToString());
                return;
            }

            bool recovery = result.Observations.Any(item =>
                item?.Result?.Status == TransferCommitStatus.RecoveryRequired ||
                item?.Result?.ReasonCode?.StartsWith("MercenaryPurchaseStopped:", StringComparison.Ordinal) == true);
            var level = recovery ? LogLevel.Error :
                regular >= minimum ? LogLevel.Info : LogLevel.Warn;
            string template = recovery ? "{=MA_CreateRecovery}[Party creation] {LEADER} of {CLAN} kept the party after a transfer error at {SITE}. Expected {APPROVED} regulars. Received {FIEF} feudal and {PRO} professional troops totaling {REGULAR}. Short by {GAP}. Mercenaries {MERC}. Party size {TOTAL}." : level == LogLevel.Info ? CreatedText :
                result.LiveTarget?.PartyLimit < minimum + preview.InitialMemberCount ? CapacityText :
                result.Observations.Count == 0 ? NoSourcesText :
                !result.Observations.Any(item => item?.Attempted == true) ? NotExecutedText :
                result.CommittedFiefCount + result.CommittedGarrisonCount + result.CommittedMercenaryCount == 0
                    ? NoTransfersText : ShortText;
            TextObject message = Create(leader, preview.AttemptId, template);
            message.SetTextVariable("SITE", preview.BaseSettlement.Name);
            message.SetTextVariable("TOTAL", total);
            message.SetTextVariable("APPROVED", preview.ApprovedTotal);
            message.SetTextVariable("REGULAR", regular);
            message.SetTextVariable("GAP", result.Shortfall);
            message.SetTextVariable("FIEF", result.CommittedFiefCount);
            message.SetTextVariable("PRO", result.CommittedGarrisonCount);
            message.SetTextVariable("MERC", result.CommittedMercenaryCount);
            Write(level, message);
        }

        /// <summary>Describe eligibility failures in the active language without exposing internal codes.</summary>
        private static string Reason(string code) => new TextObject(code switch
        {
            "InsufficientInitialRegulars" => "{=MA_CreateLow}Too few regulars",
            "UnderSiege" => "{=MA_CreateSiege}Under siege",
            "AlreadyReserved" => "{=MA_CreateReserved}Already reserved",
            "AlreadyBound" => "{=MA_CreateOccupied}Already assigned",
            "CurrentOwnerServingParty" => "{=MA_CreateServing}Already supporting a party",
            "OwnershipMismatch" => "{=MA_CreateOwner}Owner changed",
            "PartyLimitBelowMinimum" => "{=MA_CreateSmall}Party capacity too low",
            "NoCreationBinding" => "{=MA_CreateExpired}Base reservation expired",
            _ => "{=MA_CreateInvalid}Unavailable"
        }).ToString();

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
            return text;
        }

        private static void Write(LogLevel level, TextObject message)
        {
            if (!ModLogger.IsEnabled(level)) return;
            ModLogger.Creation(level, message.ToString());
        }
    }
}
