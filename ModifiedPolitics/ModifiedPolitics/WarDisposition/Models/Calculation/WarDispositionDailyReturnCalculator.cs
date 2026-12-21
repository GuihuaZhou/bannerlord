// War-disposition policy reads authoritative stances and computes trends without campaign writes.
using System;
using System.Collections.Generic;
using ModifiedPolitics.WarDisposition.Config;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace ModifiedPolitics.Models.WarDisposition.Calculation
{
    /// <summary>
    /// Calculates formal-war duration and daily war/peace disposition trends.
    /// </summary>
    public static class WarDispositionDailyReturnCalculator
    {
        public const float InitialPeaceRecoveryRate = 0.005f;
        public const float PeaceRecoveryRatePerDay = 0.002f;
        public const float MaximumPeaceRecoveryRate = 0.06f;

        public static bool HasActiveFormalWar(Clan clan)
        {
            IFaction faction = clan?.MapFaction;
            if (faction == null)
                return false;

            foreach (IFaction enemy in faction.FactionsAtWarWith)
            {
                if (IsFormalKingdomWar(faction, enemy))
                    return true;
            }

            return false;
        }

        public static float GetLongestActiveWarDurationDays(
            Clan clan,
            float unknownWarFallbackDays = 0f)
        {
            return GetLongestActiveWarDurationDays(clan?.MapFaction, unknownWarFallbackDays);
        }

        /// <summary>Reads the longest valid native start with an explicit old-save fallback.</summary>
        public static float GetLongestActiveWarDurationDays(IFaction faction, float unknownWarFallbackDays)
        {
            if (faction == null)
            {
                return 0f;
            }

            float longestDuration = 0f;

            foreach (IFaction enemy in faction.FactionsAtWarWith)
            {
                if (!IsFormalKingdomWar(faction, enemy))
                    continue;

                StanceLink stance = faction.GetStanceWith(enemy);

                float campaignAge = Campaign.Current.Models.CampaignTimeModel.CampaignStartTime.ElapsedDaysUntilNow;
                float duration = ResolveNativeWarDuration(stance.WarStartDate.ElapsedDaysUntilNow,
                    campaignAge, unknownWarFallbackDays, stance.WarStartDate == CampaignTime.Zero);
                longestDuration = MathF.Max(longestDuration, duration);
            }
            return longestDuration;
        }

        /// <summary>Rejects zero, future, pre-campaign and non-finite native dates without inventing ancient wars.</summary>
        internal static float ResolveNativeWarDuration(float duration, float campaignAge, float fallback, bool zero)
        {
            if (zero || float.IsNaN(duration) || float.IsInfinity(duration) || duration < 0 || duration > campaignAge + 1f)
                return !float.IsNaN(fallback) && !float.IsInfinity(fallback) ? MathF.Max(0f, MathF.Min(campaignAge, fallback)) : 0f;
            return duration;
        }
        /// <summary>Counts distinct living formal enemy kingdoms from native stance state.</summary>
        public static int GetActiveFormalEnemyCount(Kingdom kingdom)
        {
            if (kingdom == null || kingdom.IsEliminated) return 0;
            var enemies = new HashSet<IFaction>();
            foreach (IFaction enemy in kingdom.FactionsAtWarWith)
                if (enemy != kingdom && IsFormalKingdomWar(kingdom, enemy)) enemies.Add(enemy);
            return enemies.Count;
        }

        /// <summary>Computes a bounded rate with double intermediates and fractional campaign days.</summary>
        public static double GetWarRate(double days, int enemies, double rate,
            double timeBonus, double timeHalf, double enemyBonus, double enemyHalf)
        {
            if (double.IsNaN(days) || double.IsInfinity(days) || enemies < 0
                || !Finite(rate) || rate < 0 || rate > 1 || !Finite(timeBonus) || timeBonus < 0
                || !Finite(enemyBonus) || enemyBonus < 0 || !Finite(timeHalf) || timeHalf <= 0
                || !Finite(enemyHalf) || enemyHalf <= 0
                || (1d + timeBonus) * (1d + enemyBonus) > float.MaxValue)
                throw new ArgumentOutOfRangeException("Invalid war weariness inputs");
            if (enemies == 0) return rate; // Preserve legacy non-kingdom wartime behavior.
            double d = Math.Max(0d, days);
            double t = 1d + timeBonus * (1d / (1d + timeHalf / Math.Max(d, double.Epsilon)));
            double n = enemies - 1d;
            double c = 1d + enemyBonus * (n / (n + enemyHalf));
            return Math.Min(1d, rate * t * c);
        }

        private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        /// <summary>Compatibility overload preserves the original base-only trend.</summary>
        public static float GetWarDailyChange(float currentDisposition) => GetWarDailyChange(currentDisposition, 0f, 0);

        /// <summary>Returns the requested trend; the manager remains the sole value writer.</summary>
        public static float GetWarDailyChange(float currentDisposition, float days, int enemies)
        {
            var config = WarDispositionConfigManager.Instance.RequireActive();
            return (float)((WarDispositionCalculator.MinimumDisposition - (double)currentDisposition)
                * GetWarRate(days, enemies, config.WarWearinessRate, config.WarWearinessTimeMaxBonus,
                    config.WarWearinessTimeHalfSaturationDays, config.WarWearinessEnemyMaxBonus,
                    config.WarWearinessEnemyHalfSaturationCount));
        }
        public static float GetPeaceRecoveryRate(int peaceDays)
        {
            return MathF.Min(
                InitialPeaceRecoveryRate
                + PeaceRecoveryRatePerDay * MathF.Max(0, peaceDays),
                MaximumPeaceRecoveryRate);
        }

        public static float GetPeaceDailyChange(
            float currentDisposition,
            float baseline,
            int peaceDays)
        {
            if (MathF.Abs(baseline - currentDisposition) <= 1f)
                return baseline - currentDisposition;

            return (baseline - currentDisposition)
                   * GetPeaceRecoveryRate(peaceDays);
        }

        private static bool IsFormalKingdomWar(IFaction faction, IFaction enemy)
        {
            if (faction == null
                || enemy == null
                || enemy.IsBanditFaction
                || enemy.IsMinorFaction
                || !enemy.IsKingdomFaction
                || enemy.IsEliminated)
                return false;

            StanceLink stance = faction.GetStanceWith(enemy);
            return stance != null && stance.IsAtWar;
        }
    }
}
