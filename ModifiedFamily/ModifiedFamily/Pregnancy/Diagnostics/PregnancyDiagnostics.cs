// Localized fertility diagnostics use the family logger without modifying native or module gameplay state.
using System;
using ModifiedFamily.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;
namespace ModifiedFamily.Pregnancy.Diagnostics
{
    internal static class PregnancyDiagnostics
    {
        /// <summary>File-only integration notice, not evidence of live game acceptance.</summary>
        internal static void Enabled()
        {
            try { ModLogger.FileInfo(new TextObject("{=MF_Pregnancy_Enabled}[Pregnancy] Global fertility enabled: base=0.12, exponent=2.5, children=current couple biological children.").ToString()); }
            catch (Exception) { }
        }
        /// <summary>Reuse inputs and final chance; never recalculate or roll for diagnostics.</summary>
        internal static void Calculation(Hero mother, Hero spouse, float age, int total, int common, float bonus, float chance)
        {
            var text = new TextObject("{=MF_Pregnancy_Calculation}[Pregnancy] {MOTHER} / {SPOUSE}: age={AGE}, historical children={TOTAL}, common children={COMMON}, excluded entries={EXCLUDED}, perk bonus={BONUS}%, daily chance={CHANCE}%.");
            text.SetTextVariable("MOTHER", mother.Name); text.SetTextVariable("SPOUSE", spouse.Name);
            text.SetTextVariable("AGE", age.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
            text.SetTextVariable("TOTAL", total); text.SetTextVariable("COMMON", common); text.SetTextVariable("EXCLUDED", total - common);
            text.SetTextVariable("BONUS", (bonus * 100).ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
            text.SetTextVariable("CHANCE", (chance * 100).ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
            ModLogger.FileInfo(text.ToString());
        }
        /// <summary>Per-entity diagnostics require the player's current kingdom.</summary>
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
