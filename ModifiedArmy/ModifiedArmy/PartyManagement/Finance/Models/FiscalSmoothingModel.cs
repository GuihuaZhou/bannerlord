// Fiscal smoothing policy. Procurement retains alpha=1/7; wage observations
// use independent periods. The behavior owns all persisted dictionaries.
namespace ModifiedArmy.PartyManagement.Finance.Models
{
    internal static class FiscalSmoothingModel
    {
        /// <summary>Preserves the existing procurement smoothing arithmetic.</summary>
        internal static float Next(float previous, float sample) =>
            (6f * previous + sample) / 7f;

        /// <summary>Advances one observed sample; missing campaign days are never synthesized.</summary>
        internal static float Next(float previous, float sample, int period)
        {
            if (period <= 0) throw new System.ArgumentOutOfRangeException(nameof(period));
            double result = ((period - 1d) * previous + sample) / period;
            if (double.IsNaN(result) || double.IsInfinity(result) ||
                result > float.MaxValue || result < -float.MaxValue)
                throw new System.ArgumentException("NonFiniteSmoothingInput");
            return (float)result;
        }

        /// <summary>Rebuilds incomplete wage history together, or advances once on an authorized day.
        /// Legacy income is only a warm start; no historical gold samples are invented.</summary>
        internal static bool TrySampleWage(float rawGold, float rawNet, int actualWage,
            float legacyIncome, bool hasLegacyIncome, int day, bool advance,
            bool hasHistory, ref float gold, ref float surplus, ref int sampleDay,
            out float rawSurplus)
        {
            double raw = (double)rawNet + actualWage;
            rawSurplus = 0f;
            if (!Finite(rawGold) || !Finite(rawNet) || actualWage < 0 ||
                raw > float.MaxValue || raw < -float.MaxValue) return false;
            rawSurplus = (float)raw;
            if (!hasHistory || !Finite(gold) || !Finite(surplus) || sampleDay > day)
            {
                double warm = hasLegacyIncome && Finite(legacyIncome)
                    ? (double)legacyIncome + actualWage : raw;
                if (warm > float.MaxValue || warm < -float.MaxValue) return false;
                gold = rawGold;
                surplus = (float)warm;
                sampleDay = day;
            }
            else if (advance && sampleDay < day)
            {
                gold = Next(gold, rawGold, MilitaryWageBudgetModel.GoldSmoothingDays);
                surplus = Next(surplus, rawSurplus, MilitaryWageBudgetModel.MilitarySurplusSmoothingDays);
                sampleDay = day;
            }
            return true;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
