// Pure weekly tendency policy; the campaign behavior owns the only persisted tendency ledger.
using System;
using ModifiedPolitics.ClanDevelopment.Domain;
namespace ModifiedPolitics.ClanDevelopment.Models
{
    internal static class ClanSplitTendencyModel
    {
        /// <summary>Land slows accumulation but cannot prevent it above the adult threshold.</summary>
        internal static int CalculateWeeklyDelta(int adults, int fiefs)
        {
            if (adults < 0 || fiefs < 0) throw new ArgumentOutOfRangeException();
            return adults <= ClanDevelopmentRules.ThresholdAdultCount ? -10 :
                (int)Math.Min(int.MaxValue, Math.Max(2L, 2L * (adults - ClanDevelopmentRules.ThresholdAdultCount) + 6 - 2L * fiefs));
        }
        /// <summary>Uses wide intermediates and never schedules or executes a split.</summary>
        internal static int CalculateNextTendency(int previous, int adults, int fiefs) =>
            (int)Math.Max(0L, Math.Min(ClanDevelopmentRules.MaxTendency, (long)previous + CalculateWeeklyDelta(adults, fiefs)));
    }
}
