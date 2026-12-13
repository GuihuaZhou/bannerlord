// Localized fertility diagnostics use the family logger without modifying native or module gameplay state.
using System;
using ModifiedFamily.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;
namespace ModifiedFamily.Pregnancy.Diagnostics
{
    internal static class PregnancyDiagnostics
    {
        internal static bool ShouldLog(Clan clan)
        {
            if (TaleWorlds.CampaignSystem.Campaign.Current == null) return false;
            var kingdom = Clan.PlayerClan?.Kingdom;
            return kingdom != null && clan != null && clan.Kingdom == kingdom;
        }
        /// <summary>Compatibility diagnostics are file-only and lifecycle-deduplicated by their campaign owner.</summary>
        internal static void SystemProblem(string reason)
        {
            try
            {
                var text = new TextObject("{=MF_Pregnancy_Unsupported}[Pregnancy] Fertility integration unavailable; native logic retained. reason={REASON}.");
                text.SetTextVariable("REASON", reason); ModLogger.FileWarn(text.ToString());
            }
            catch (Exception) { /* Logging is not a gameplay prerequisite. */ }
        }
        /// <summary>Named context is read only after filtering; incomplete names cannot escape the diagnostic boundary.</summary>
        internal static void Problem(Clan clan, Hero hero, string reason)
        {
            try
            {
                if (!ShouldLog(clan)) return;
                var text = new TextObject("{=MF_Pregnancy_InputSkipped}[Pregnancy] {KINGDOM} / {CLAN} / {HERO}: input unavailable; no new pregnancy from this evaluation. reason={REASON}.");
                text.SetTextVariable("KINGDOM", clan.Kingdom.Name); text.SetTextVariable("CLAN", clan.Name);
                text.SetTextVariable("HERO", hero?.Name ?? clan.Name); text.SetTextVariable("REASON", reason);
                ModLogger.FileWarn(text.ToString());
            }
            catch (Exception) { /* Never retry a chance calculation for diagnostic output. */ }
        }
    }
}
