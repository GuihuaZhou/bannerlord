// Lord-party logging observes coordinator outcomes; no resource, attempt or save state is owned here.
using ModifiedArmy.Tool;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace ModifiedArmy.PartyManagement.Diagnostics
{
    internal static class PartyCreationDiagnostics
    {
        /// <summary>Reports an approved preparation without claiming that preview troops were recruited.</summary>
        internal static void Prepared(Hero leader, Settlement site, string attemptId,
            int plannedFief, int plannedProfessional)
        {
            if (!ModLogger.IsEnabled(LogLevel.Debug)) return;
            var message = new TaleWorlds.Localization.TextObject(
                "{=MA_LogPartyPrepared}[Party creation] {LEADER} is preparing a party at {SITE}; estimated feudal={FIEF}, estimated professional={PROFESSIONAL}. AttemptId={ATTEMPT_ID}.");
            message.SetTextVariable("LEADER", leader?.Name ?? TaleWorlds.Localization.TextObject.GetEmpty());
            message.SetTextVariable("SITE", site?.Name ?? TaleWorlds.Localization.TextObject.GetEmpty());
            message.SetTextVariable("FIEF", plannedFief);
            message.SetTextVariable("PROFESSIONAL", plannedProfessional);
            message.SetTextVariable("ATTEMPT_ID", attemptId);
            ModLogger.Debug(message.ToString());
        }

        /// <summary>Reports success and exceptions; routine rejection output is disabled at the user's request.</summary>
        public static void Log(Hero leader, MobileParty party,
            string settlementId, string phase, string reason,
            int garrison, int fief, int total, string source = "None",
            string attemptId = null, int requiredNewTroops = 0,
            int minimumPartyMembers = 0, int initialMemberCount = 0,
            int minimumFiefBatch = 0, bool bindingEligible = false,
            string taskId = null, string operationId = null,
            int actualRecruited = 0, int actualFief = 0,
            int actualProfessional = 0, int finalRegulars = 0,
            int finalTotalMembers = 0,
            string finalState = null, string diagnosticDetails = null)
        {
            // Candidate details are intentionally commented; each final attempt remains independent.
            if (phase == "Evaluated") { /* ModLogger.Debug(candidateDetails); */ return; }
            bool exceptional = reason?.StartsWith("CreationTransactionException:") == true ||
                phase == "RecoveryRequired" || reason == "SpawnReturnedNull";
            bool completed = phase == "Completed" && !exceptional;
            // Routine creation rejections are intentionally silent; skip their formatting as well.
            if (!exceptional && !completed) return;
            LogLevel level = exceptional ? LogLevel.Error : completed ? LogLevel.Info : LogLevel.Debug;
            if (!ModLogger.IsEnabled(level)) return;
            var message = new TaleWorlds.Localization.TextObject(completed
                ? "{=MA_LogPartyCreated}[Party creation] {LEADER} created a party at {SITE}: feudal={FIEF}, professional={PROFESSIONAL}, mercenaries={MERCENARY}, total={TOTAL}. AttemptId={ATTEMPT_ID}."
                : exceptional
                    ? "{=MA_LogPartyCreationError}[Party creation] {LEADER}: creation failed at {SITE}; reason={REASON}, final state={STATE}, members={TOTAL}. AttemptId={ATTEMPT_ID}."
                    : "{=MA_LogPartyCreationRejected}[Party creation] {LEADER}: creation rejected; required new troops={MINIMUM}, estimated feudal={FIEF}, estimated professional={PROFESSIONAL}, estimated total={TOTAL}. Reason={REASON}. AttemptId={ATTEMPT_ID}. {DETAILS}");
            Settlement settlement = Settlement.All.FirstOrDefault(item => item?.StringId == settlementId);
            message.SetTextVariable("LEADER", leader?.Name ?? TaleWorlds.Localization.TextObject.GetEmpty());
            message.SetTextVariable("SITE", settlement?.Name ?? TaleWorlds.Localization.TextObject.GetEmpty());
            message.SetTextVariable("FIEF", completed ? actualFief : fief);
            message.SetTextVariable("PROFESSIONAL", completed ? actualProfessional : garrison);
            message.SetTextVariable("TOTAL", completed || exceptional ? finalTotalMembers : total);
            message.SetTextVariable("MERCENARY", System.Math.Max(0, actualRecruited - actualFief - actualProfessional));
            message.SetTextVariable("MINIMUM", requiredNewTroops);
            message.SetTextVariable("REASON", reason ?? "Unspecified");
            message.SetTextVariable("STATE", finalState ?? phase);
            message.SetTextVariable("ATTEMPT_ID", attemptId);
            message.SetTextVariable("DETAILS", diagnosticDetails ?? "");
            if (!completed && party != null) message.SetTextVariable("DETAILS", (diagnosticDetails ?? "") + " PartyId=" + party.StringId + " SettlementId=" + settlementId);
            if (exceptional) ModLogger.Error(message.ToString());
            else if (completed) ModLogger.Info(message.ToString());
            // else ModLogger.Debug(message.ToString()); // Routine rejection output disabled by request.
        }
    }
}
