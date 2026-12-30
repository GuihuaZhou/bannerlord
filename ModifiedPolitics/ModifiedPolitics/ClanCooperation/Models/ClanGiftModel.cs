// Shared gift policy only. Each caller owns quotes and settlement of its obligations.
using System;

namespace ModifiedPolitics.ClanCooperation.Models
{
    internal static class ClanGiftModel
    {
        /// <summary>Convert positive political interest to a spending ceiling.</summary>
        internal static double ClaimCap(double willingness) => Math.Max(0, willingness) * 200d;

        internal const int BudgetShare = 25;

        /// <summary>One ceiling for all concurrent obligations across every round. Instalments reserve their full face value.</summary>
        internal static int Budget(double willingness, int gold) =>
            (int)Math.Min(WealthCap(gold), ClaimCap(willingness));

        /// <summary>Expose the two existing caps to diagnostics without duplicating policy constants.</summary>
        internal static int WealthCap(int gold) =>
            (int)((long)Math.Max(0, gold) * BudgetShare / 100);

        /// <summary>Small bounded utility, evaluated only by the recipient. A delayed promise is discounted.</summary>
        internal static double Bonus(int amount, int gold, bool periodic) =>
            (periodic ? 4.5 : 5) * amount / (amount + 10000d + 0.1 * Math.Max(0, gold));

    }
}
