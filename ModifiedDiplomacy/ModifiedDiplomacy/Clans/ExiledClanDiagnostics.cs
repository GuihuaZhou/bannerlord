// Formats exile diagnostics with localized world names and stable event codes.
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace ModifiedDiplomacy.Clans
{
    internal static class ExiledClanDiagnostics
    {
        /// <summary>Report only the number of clans awaiting peace on load.</summary>
        internal static void LoadSummary(int count) =>
            ModLogger.FileInfo(new TextObject("{=ModifiedDiplomacy_ExiledClanLoadSummary}[Clan Exile] Save scan complete. {COUNT} exiled clans await peace.")
                .SetTextVariable("COUNT", count).ToString());

        private static string Format(string code, Clan clan, Kingdom kingdom, string details)
        {
            string template;
            switch (code)
            {
                case "Protected": template = "{=ModifiedDiplomacy_ExiledClanProtected}[Clan Exile] Protected from exile expiry."; break;
                case "DeadlineRemoved": template = "{=ModifiedDiplomacy_ExiledClanDeadlineRemoved}[Clan Exile] Removed native exile deadline."; break;
                case "Entered": template = "{=ModifiedDiplomacy_ExiledClanEntered}[Clan Exile] Entered exile."; break;
                case "Exited": template = "{=ModifiedDiplomacy_ExiledClanExited}[Clan Exile] Exited exile."; break;
                case "PeaceBlocked": template = "{=ModifiedDiplomacy_ExiledClanPeaceBlocked}[Clan Exile] Peace deferred."; break;
                case "PeaceBegin": template = "{=ModifiedDiplomacy_ExiledClanPeaceBegin}[Clan Exile] Attempting peace."; break;
                case "PeaceFailed": template = "{=ModifiedDiplomacy_ExiledClanPeaceFailed}[Clan Exile] Peace failed."; break;
                case "PeaceSucceeded": template = "{=ModifiedDiplomacy_ExiledClanPeaceSucceeded}[Clan Exile] Peace restored."; break;
                case "TargetRejected": template = "{=ModifiedDiplomacy_ExiledClanTargetRejected}[Clan Exile] Destination rejected."; break;
                case "TargetScore": template = "{=ModifiedDiplomacy_ExiledClanTargetScore}[Clan Exile] Destination scored."; break;
                case "JoinBegin": template = "{=ModifiedDiplomacy_ExiledClanJoinBegin}[Clan Exile] Attempting to join kingdom."; break;
                case "Joined": template = "{=ModifiedDiplomacy_ExiledClanJoined}[Clan Exile] Joined kingdom."; break;
                case "JoinFailed": template = "{=ModifiedDiplomacy_ExiledClanJoinFailed}[Clan Exile] Join failed."; break;
                case "JoinInconsistent": template = "{=ModifiedDiplomacy_ExiledClanJoinInconsistent}[Clan Exile] Membership is inconsistent after joining."; break;
                case "NoTarget": template = "{=ModifiedDiplomacy_ExiledClanNoTarget}[Clan Exile] No eligible kingdom."; break;
                default: template = code; break;
            }

            return $"{new TextObject(template)} {clan?.Name} {kingdom?.Name} event=Exile{code} {details}".TrimEnd();
        }

        internal static void Info(string code, Clan clan, Kingdom kingdom = null, string details = null) =>
            ModLogger.FileInfo(Format(code, clan, kingdom, details));

        internal static void Debug(string code, Clan clan, Kingdom kingdom = null, string details = null)
        {
            Kingdom playerKingdom = Clan.PlayerClan?.Kingdom;
            if (playerKingdom != null && (kingdom == playerKingdom || clan?.Kingdom == playerKingdom))
                ModLogger.FileDebug(Format(code, clan, kingdom, details));
        }

        internal static void Warn(string code, Clan clan, Kingdom kingdom = null, string details = null) =>
            ModLogger.FileWarn(Format(code, clan, kingdom, details));

        internal static void Error(string code, Clan clan, Kingdom kingdom = null, string details = null) =>
            ModLogger.FileError(Format(code, clan, kingdom, details));
    }
}
