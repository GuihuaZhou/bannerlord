// Fiscal personnel policy. Pure bounded arithmetic shared by live execution and tests;
// no resource owner, roster, campaign cache or save identity is introduced here.
using System;
namespace ModifiedArmy.ForceManagement.Models
{
    public static class FinancialPersonnelPolicy
    {
        public const int MinimumFieldRegulars = 75;
        public static int Removable(int regulars, bool garrison) => garrison ? Math.Max(0, regulars) : Math.Max(0, regulars - MinimumFieldRegulars);
        public static long EffectiveSaving(int need0, int need7, int saving0, int saving7)
        {
            if (saving0 < 0 || saving7 < 0) return 0;
            return (long)Math.Min(Math.Max(0, need0), saving0) + Math.Min(Math.Max(0, need7), saving7);
        }
        /// <summary>Returns the smallest quantity providing the maximum relevant saving, assuming monotone wages.</summary>
        public static int SelectCount(int maximum, int need0, int need7, Func<int, Tuple<int, int>> saving)
        {
            if (maximum <= 0) return 0;
            var max = saving(maximum);
            long benefit = EffectiveSaving(need0, need7, max.Item1, max.Item2);
            if (benefit <= 0) return 0;
            int low = 1, high = maximum;
            while (low < high)
            {
                int mid = low + (high - low) / 2;
                var value = saving(mid);
                if (EffectiveSaving(need0, need7, value.Item1, value.Item2) >= benefit) high = mid;
                else low = mid + 1;
            }
            return low;
        }
        public static bool CanDisband(bool authorized, bool active, bool fiscalValid, int actual, int budget,
            bool startedToday, bool activeDisband) => authorized && active && fiscalValid && actual > budget && !startedToday && !activeDisband;
        public static int CompareLoss(long lossA, long savingA, long lossB, long savingB) =>
            ((decimal)lossA * savingB).CompareTo((decimal)lossB * savingA);
    }
}
