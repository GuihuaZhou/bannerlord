// War-disposition diagnostics consume committed snapshots and never write gameplay state.
using System;
using System.Globalization;
using ModifiedPolitics.Tool;
using ModifiedPolitics.WarDisposition.Config;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;
namespace ModifiedPolitics.Models.WarDisposition
{
    internal static class WarWearinessDiagnostics
    {
        private static bool Visible(Kingdom kingdom) => kingdom != null && Clan.PlayerClan?.Kingdom == kingdom;

        /// <summary>Only the player's current kingdom receives lifecycle and migration diagnostics.</summary>
        internal static void State(Kingdom kingdom, string message, bool warning = false)
        {
            try
            {
                if (!Visible(kingdom)) return;
                var text = new TextObject("{=MP_Weariness_State}[War tendency] {KINGDOM}: {MESSAGE}");
                text.SetTextVariable("KINGDOM", kingdom.Name);
                text.SetTextVariable("MESSAGE", new TextObject(message));
                if (warning) ModLogger.FileWarn(text.ToString()); else ModLogger.FileInfo(text.ToString());
            }
            catch (Exception) { /* Logging cannot affect committed campaign state. */ }
        }

        /// <summary>Daily file-only debug detail is restricted to the player kingdom.</summary>
        internal static void Daily(Clan clan, bool war, float days, int enemies, int peaceDays,
            float baseline, float recovery, float before, float change, float after)
        {
            try
            {
                if (!Visible(clan?.Kingdom)) return;
                var text = new TextObject(war
                    ? "{=MP_Weariness_War}[War tendency] {KINGDOM}, {CLAN}: formal war duration {DAYS} days; enemy kingdoms {ENEMIES}; base rate {BASE}; time factor {TIME}; enemy factor {COUNT}; multiplier {MULT}; applied rate {RATE}; before {BEFORE}; actual change {CHANGE}; after {AFTER}."
                    : "{=MP_Weariness_Peace}[War tendency] {KINGDOM}, {CLAN}: peace duration {PEACE} days; personality baseline {BASELINE}; recovery rate {RATE}; before {BEFORE}; actual change {CHANGE}; after {AFTER}.");
                text.SetTextVariable("KINGDOM", clan.Kingdom.Name);
                text.SetTextVariable("CLAN", clan.Name);
                Action<string, double> put = (key, value) => text.SetTextVariable(key, value.ToString("0.######", CultureInfo.InvariantCulture));
                put("BEFORE", before); put("CHANGE", change); put("AFTER", after);
                if (war)
                {
                    var c = WarDispositionConfigManager.Instance.RequireActive();
                    double t = enemies == 0 ? 1 : 1d + c.WarWearinessTimeMaxBonus * ((double)days / (days + (double)c.WarWearinessTimeHalfSaturationDays));
                    double n = Math.Max(0, enemies - 1);
                    double e = 1d + c.WarWearinessEnemyMaxBonus * n / (n + c.WarWearinessEnemyHalfSaturationCount);
                    put("DAYS", days); put("ENEMIES", enemies); put("BASE", c.WarWearinessRate);
                    put("TIME", t); put("COUNT", e); put("MULT", t * e); put("RATE", Math.Min(1d, c.WarWearinessRate * t * e));
                }
                else { put("PEACE", peaceDays); put("BASELINE", baseline); put("RATE", recovery); }
                ModLogger.FileDebug(text.ToString());
            }
            catch (Exception) { /* Diagnostics must never retry a daily return. */ }
        }
    }
}
