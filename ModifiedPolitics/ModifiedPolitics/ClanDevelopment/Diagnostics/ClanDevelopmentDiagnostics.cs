// Best-effort localized diagnostics consume snapshots only; logging never performs business writes.
using System;
using ModifiedPolitics.ClanDevelopment.Domain;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;
namespace ModifiedPolitics.ClanDevelopment.Diagnostics
{
    internal static class ClanDevelopmentDiagnostics
    {
        internal static bool ShouldLog(Clan clan)
        { if (Campaign.Current == null) return false; var kingdom = Clan.PlayerClan?.Kingdom; return kingdom != null && clan != null && clan.Kingdom == kingdom; }

        /// <summary>Logging failures cannot change committed tendency or lineage state.</summary>
        internal static void SystemProblem(string reason, bool error = false)
        {
            try
            {
                var text = new TextObject("{=MP_ClanDevelopment_SystemProblem}[Clan development] Compatibility or saved-data issue; reason={REASON}.");
                text.SetTextVariable("REASON", reason);
                if (error) ModLogger.FileError(text.ToString()); else ModLogger.FileWarn(text.ToString());
            }
            catch (Exception) { /* Diagnostics are not a gameplay prerequisite. */ }
        }

        internal static void Problem(Clan clan, Hero hero, string reason)
        {
            try
            {
                if (!ShouldLog(clan)) return;
                var text = new TextObject("{=MP_ClanDevelopment_InputSkipped}[Clan development] {KINGDOM} / {CLAN} / {HERO}: input unavailable; this update was skipped. reason={REASON}.");
                text.SetTextVariable("KINGDOM", clan.Kingdom.Name); text.SetTextVariable("CLAN", clan.Name);
                text.SetTextVariable("HERO", hero?.Name ?? clan.Name); text.SetTextVariable("REASON", reason);
                ModLogger.FileWarn(text.ToString());
            }
            catch (Exception) { /* Never repeat a business operation to construct diagnostics. */ }
        }

        internal static void Transition(Clan clan, ClanPopulationSnapshot snapshot, int before, int after)
        {
            try
            {
                if (!ShouldLog(clan)) return;
                string template = before == 0 && after > 0 ?
                    "{=MP_ClanDevelopment_TendencyStarted}[Clan split] {KINGDOM} / {CLAN}: tendency started; adults={ADULTS}, minors={MINORS}, fiefs={FIEFS}, tendency={OLD}->{NEW}, delta={DELTA}." :
                    before < 100 && after == 100 ?
                    "{=MP_ClanDevelopment_TendencyReached}[Clan split] {KINGDOM} / {CLAN}: tendency reached its limit; adults={ADULTS}, minors={MINORS}, fiefs={FIEFS}, tendency={OLD}->{NEW}, delta={DELTA}. Actual splitting is disabled." :
                    before > 0 && after == 0 ?
                    "{=MP_ClanDevelopment_TendencyCleared}[Clan split] {KINGDOM} / {CLAN}: tendency cleared after decay; adults={ADULTS}, minors={MINORS}, fiefs={FIEFS}, tendency={OLD}->{NEW}, delta={DELTA}." : null;
                if (template == null) return;
                var text = new TextObject(template);
                text.SetTextVariable("KINGDOM", clan.Kingdom.Name); text.SetTextVariable("CLAN", clan.Name);
                text.SetTextVariable("ADULTS", snapshot.AdultCount); text.SetTextVariable("MINORS", snapshot.MinorCount);
                text.SetTextVariable("FIEFS", snapshot.FiefCount); text.SetTextVariable("OLD", before);
                text.SetTextVariable("NEW", after); text.SetTextVariable("DELTA", after - before);
                ModLogger.FileInfo(text.ToString());
            }
            catch (Exception) { /* State is already committed; never retry for a logging failure. */ }
        }
    }
}
