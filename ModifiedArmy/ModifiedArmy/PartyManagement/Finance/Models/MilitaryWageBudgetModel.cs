// Military affordability policy. No campaign state is owned here; the behavior
// persists observations and the allocation service remains the sole limit writer.
using System;

namespace ModifiedArmy.PartyManagement.Finance.Models
{
    /// <summary>Identifies the winning affordability estimate; ties belong to wealth.</summary>
    public enum MilitaryWageBudgetBasis { Wealth, IncomeSupport }

    internal static class MilitaryWageBudgetModel
    {
        internal const int GoldSmoothingDays = 14;
        internal const int MilitarySurplusSmoothingDays = 21;
        internal const double MinimumWealthReserve = 30000d;
        internal const double WealthReserveRatio = 0.40d;
        internal const int WealthReleaseDays = 20;
        internal const double IncomeSupportRatio = 0.96d;

        internal sealed class Result
        {
            internal double MilitaryWealthReserve, WealthBudget, IncomeSupportBudget, BudgetRaw;
            internal int Budget;
            internal MilitaryWageBudgetBasis BudgetBasis;
        }

        /// <summary>Returns two alternative affordability estimates; they must never be added.</summary>
        internal static Result Evaluate(double smoothedGold, double smoothedSurplus)
        {
            if (!IsFinite(smoothedGold) || !IsFinite(smoothedSurplus))
                throw new ArgumentException("NonFiniteMilitaryBudgetInput");
            double gold = Math.Max(0d, smoothedGold);
            double reserve = Math.Max(MinimumWealthReserve, gold * WealthReserveRatio);
            double wealth = Math.Max(0d, (gold - reserve) / WealthReleaseDays);
            double income = Math.Max(0d, smoothedSurplus * IncomeSupportRatio);
            double raw = Math.Max(wealth, income);
            return new Result { MilitaryWealthReserve = reserve, WealthBudget = wealth,
                IncomeSupportBudget = income, BudgetRaw = raw,
                Budget = raw >= int.MaxValue ? int.MaxValue : (int)Math.Floor(raw),
                BudgetBasis = wealth >= income ? MilitaryWageBudgetBasis.Wealth : MilitaryWageBudgetBasis.IncomeSupport };
        }

        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
