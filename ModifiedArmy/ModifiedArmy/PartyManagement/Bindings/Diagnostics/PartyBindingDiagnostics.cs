// Binding diagnostics observe the binding behavior; recovery conflicts remain globally visible.
using ModifiedArmy.Recruitment.Diagnostics;
using ModifiedArmy.Tool;
using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ModifiedArmy.PartyManagement.Bindings.Diagnostics
{
    /// <summary>Localized, player-kingdom-scoped binding diagnostics.</summary>
    internal static class PartyBindingDiagnostics
    {
        internal static void LogReservation(
            Hero leader,
            Settlement primary,
            string tokenId,
            string action,
            string reason,
            bool rejected = false)
        {
            // A refused creation reservation is routine and remains silent even in detailed mode.
            if (rejected) return;
            if (!ModLogger.DetailedDiagnosticsEnabled || !ModLogger.IsEnabled(LogLevel.Debug)) return;
            if (!RecruitmentLogFilter.ShouldLog(leader?.Clan)) return;
            TextObject message = GameTexts.FindText(
                "str_modifiedarmy_party_binding_reservation");
            message.SetTextVariable("ACTION", action ?? "Unknown");
            message.SetTextVariable("PARTY_NAME",
                leader?.Name ?? new TextObject("unknown"));
            message.SetTextVariable("HERO_NAME",
                leader?.Name ?? new TextObject("unknown"));
            message.SetTextVariable("HERO_ID", leader?.StringId ?? "unknown");
            message.SetTextVariable("CLAN_NAME",
                PartyLogFormatter.GetClanDisplayName(leader?.Clan));
            message.SetTextVariable(
                "CLAN_ID", leader?.Clan?.StringId ?? "unknown");
            message.SetTextVariable("SETTLEMENT_NAME",
                primary?.Name ?? new TextObject("unknown"));
            message.SetTextVariable(
                "SETTLEMENT_ID", primary?.StringId ?? "none");
            message.SetTextVariable("TOKEN_ID", tokenId ?? "none");
            message.SetTextVariable("REASON", reason ?? "None");
            // if (rejected) ModLogger.Debug(message.ToString()); // Disabled by user request.
            ModLogger.Debug(message.ToString());
        }

        internal static void LogBindingRejected(
            MobileParty party,
            Settlement settlement,
            string operation,
            string reason)
        {
            if (!RecruitmentLogFilter.ShouldLog(party)) return;
            if (!DiagnosticState.Changed("binding-rejection:" + party?.StringId + ":" + operation,
                settlement?.StringId + ":" + reason)) return;
            TextObject message = GameTexts.FindText(
                "str_modifiedarmy_party_binding_rejected");
            message.SetTextVariable(
                "PARTY_NAME", PartyLogFormatter.GetDisplayName(party));
            message.SetTextVariable(
                "PARTY_ID", party?.StringId ?? "unknown");
            message.SetTextVariable(
                "SETTLEMENT_ID", settlement?.StringId ?? "none");
            message.SetTextVariable("SETTLEMENT_NAME", settlement?.Name ?? TextObject.GetEmpty());
            message.SetTextVariable("OPERATION", operation ?? "Unknown");
            message.SetTextVariable("REASON", reason ?? "Unspecified");
            bool conflict = reason?.StartsWith("SourceBoundToOtherParty", StringComparison.Ordinal) == true ||
                reason?.StartsWith("DuplicateBindingSlot", StringComparison.Ordinal) == true ||
                reason == "SourceHasConflictingServingParties" || reason == "InvalidTokenPartyOrClan";
            if (conflict) ModLogger.Warn(message.ToString());
            else if (RecruitmentLogFilter.ShouldLog(party)) ModLogger.Debug(message.ToString());
        }

        internal static void LogCommitted(
            MobileParty party,
            Settlement primary,
            int version)
        {
            if (!RecruitmentLogFilter.ShouldLog(party)) return;
            TextObject message = GameTexts.FindText(
                "str_modifiedarmy_party_binding_committed");
            message.SetTextVariable(
                "PARTY_NAME", PartyLogFormatter.GetDisplayName(party));
            message.SetTextVariable("PARTY_ID", party.StringId ?? "unknown");
            message.SetTextVariable(
                "SETTLEMENT_ID", primary?.StringId ?? "none");
            message.SetTextVariable("SETTLEMENT_NAME", primary?.Name ?? TextObject.GetEmpty());
            message.SetTextVariable("VERSION", version);
            ModLogger.Info(message.ToString());
        }

        internal static void LogReleased(MobileParty party, string reason)
        {
            if (!RecruitmentLogFilter.ShouldLog(party)) return;
            TextObject message = GameTexts.FindText(
                "str_modifiedarmy_party_binding_released");
            message.SetTextVariable(
                "PARTY_NAME", PartyLogFormatter.GetDisplayName(party));
            message.SetTextVariable("PARTY_ID", party.StringId ?? "unknown");
            message.SetTextVariable("REASON", reason ?? "Unspecified");
            ModLogger.Info(message.ToString());
        }

        internal static void LogRecovery(
            int records,
            int bound,
            int unbound,
            int conflicts)
        {
            if (!DiagnosticState.Changed("binding-recovery",
                string.Join(":", records, bound, unbound, conflicts))) return;
            TextObject message = GameTexts.FindText(
                "str_modifiedarmy_party_binding_recovery");
            message.SetTextVariable("RECORDS", records);
            message.SetTextVariable("BOUND", bound);
            message.SetTextVariable("UNBOUND", unbound);
            message.SetTextVariable("CONFLICTS", conflicts);
            // Named, kingdom-filtered warnings above carry the actionable
            // conflict; this lifecycle aggregate is routine system context.
            ModLogger.FileInfo(message.ToString());
        }

        internal static void LogCreationProbe(
            string phase,
            Hero hero,
            MobileParty party,
            Settlement spawnSettlement,
            bool? isNewGame)
        {
            if (!ModLogger.DetailedDiagnosticsEnabled || !ModLogger.IsEnabled(LogLevel.Debug)) return;
            Clan clan = party?.ActualClan ?? hero?.Clan;
            if (!RecruitmentLogFilter.ShouldLog(clan)) return;
            // A null Postfix result adds no information beyond the creation
            // transaction's failure record and can fire through nested native
            // creation wrappers. Suppress that duplicate noise.
            if (party == null &&
                phase?.EndsWith(".Postfix", StringComparison.Ordinal) == true)
                return;
            TextObject message = GameTexts.FindText(
                "str_modifiedarmy_party_creation_probe");
            message.SetTextVariable("PHASE", phase ?? "Unknown");
            message.SetTextVariable("HERO_NAME",
                hero?.Name ?? new TextObject("unknown"));
            message.SetTextVariable("HERO_ID", hero?.StringId ?? "unknown");
            message.SetTextVariable("CLAN_NAME",
                PartyLogFormatter.GetClanDisplayName(clan));
            message.SetTextVariable("CLAN_ID", clan?.StringId ?? "unknown");
            message.SetTextVariable("PARTY_NAME",
                party != null
                    ? PartyLogFormatter.GetDisplayName(party)
                    : hero?.Name ?? new TextObject("unknown"));
            message.SetTextVariable("PARTY_ID", party?.StringId ?? "none");
            message.SetTextVariable(
                "REGULARS", party?.MemberRoster?.TotalRegulars ?? 0);
            message.SetTextVariable(
                "SPAWN", spawnSettlement?.StringId ?? "none");
            message.SetTextVariable("SPAWN_NAME",
                spawnSettlement?.Name ?? new TextObject("none"));
            message.SetTextVariable(
                "CURRENT", party?.CurrentSettlement?.StringId ?? "none");
            message.SetTextVariable("CURRENT_NAME",
                party?.CurrentSettlement?.Name ?? new TextObject("none"));
            message.SetTextVariable(
                "TARGET", party?.TargetSettlement?.StringId ?? "none");
            message.SetTextVariable("TARGET_NAME",
                party?.TargetSettlement?.Name ?? new TextObject("none"));
            message.SetTextVariable(
                "NEW_GAME", isNewGame.HasValue
                    ? isNewGame.Value.ToString()
                    : "unknown");
            ModLogger.Debug(message.ToString());
        }
    }
}
