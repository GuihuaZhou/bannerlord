// Fief cooperation uses the election snapshot only. Royal and application policies remain independent.
using System;
using ModifiedPolitics.ClanCooperation.Models;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal readonly struct SettlementFiefSaturation
    {
        internal SettlementFiefSaturation(double count, double value)
        {
            Count = count;
            Value = value;
        }

        internal double Count { get; }
        internal double Value { get; }
        internal double Adjustment => Count + Value;
    }

    internal static class SettlementFiefSaturationModel
    {
        /// <summary>Projects the same grant for clan and kingdom. A valueless kingdom gives no value signal.
        /// With no adults the clan cannot use additional value, even when the native age roster is incomplete.</summary>
        internal static SettlementFiefSaturation Evaluate(ClanPoliticalPowerSnapshot power, Clan candidate)
        {
            var row = power.GetInputs(candidate);
            double ratio = ClanPoliticalPowerSnapshot.RelativeCapacity(
                power.ProjectedAdultsPerFief(candidate), power.KingdomProjectedAdultsPerFief());
            double average = power.ProjectedEconomyPerAdult;
            return Calculate(ratio, average, row.Adults, row.Economy + power.TargetEconomy);
        }

        /// <summary>Use the same count and value signals for current holdings and projected awards.</summary>
        internal static SettlementFiefSaturation Calculate(double ratio, double average, int adults, double economy)
        {
            double value = average <= 0 ? 0 : adults <= 0 ? -1 : Clamp(1 - economy / adults / average);
            return new SettlementFiefSaturation(12 * Clamp(ratio - 1), 8 * value);
        }

        private static double Clamp(double value) => Math.Max(-1, Math.Min(1, value));
    }
}
