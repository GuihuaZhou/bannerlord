// Settlement fiscal arithmetic only; no campaign state, persistence or resource
// writes. All consumers share per-village flooring and saturating boundaries.
using System;

namespace ModifiedPolitics.SettlementEconomy.Models
{
    internal readonly struct VillageRelief
    {
        public int Gross { get; }
        public long Requested { get; }
        public int Deducted { get; }
        public long Shortfall => Requested - Deducted;
        public int Net => Gross - Deducted;
        internal VillageRelief(int gross, long requested)
        {
            Gross = Math.Max(0, gross);
            Requested = Math.Max(0, requested);
            Deducted = (int)Math.Min(Gross, Requested);
        }
    }

    internal static class FiscalMath
    {
        /// <summary>Rejects non-finite native model values before arithmetic or resource writes.</summary>
        internal static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        /// <summary>Floors once per village; wide relief never wraps into negative income.</summary>
        internal static long ReliefAmount(double value) => double.IsNaN(value) || value <= 0d
            ? 0L : value >= long.MaxValue ? long.MaxValue : (long)Math.Floor(value);

        /// <summary>Decimal conversion removes binary float noise in configured rates, without rounding real fractional income.</summary>
        internal static int CulturalIncome(int native, float bonus)
        {
            if (native <= 0) return 0;
            if (float.IsNaN(bonus) || bonus < 0f) throw new ArgumentOutOfRangeException(nameof(bonus));
            if (native * (1d + bonus) >= int.MaxValue) return int.MaxValue;
            return (int)decimal.Floor(native * (1m + (decimal)bonus));
        }

        /// <summary>Accumulates independent village shortfalls without redistributing surplus villages.</summary>
        internal static long AddShortfall(long total, long next) =>
            total >= long.MaxValue - next ? long.MaxValue : total + next;

        /// <summary>Truncates nonnegative game income with an explicit overflow boundary.</summary>
        internal static int Income(double value) => double.IsNaN(value) || value <= 0d
            ? 0 : value >= int.MaxValue ? int.MaxValue : (int)value;
    }
}
