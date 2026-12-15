// Independent bloc opportunities read current conditions only. No award or appointment is made.
using System;
using System.Linq;
using static ModifiedPolitics.PoliticalBloc.Models.PoliticalBlocRules;

namespace ModifiedPolitics.PoliticalBloc.Models
{
    internal static class BlocBenefitModel
    {
        /// <summary>Maps current holdings to demand, independent of clan tier.</summary>
        internal static double Demand(int count) => count <= 0 ? High : count == 1 ? Medium : count == 2 ? Low : VeryLow;

        /// <summary>Normalizes aggregate clan relations for support.</summary>
        internal static double Support(int relation) => Math.Min(1, Math.Max(0, (relation + 100d) / 200));

        /// <summary>Nonfinite values are unavailable. Finite power is normalized before the concave curve.</summary>
        internal static double Diminishing(double x)
        {
            if (double.IsNaN(x) || double.IsInfinity(x)) return double.NaN;
            x = Math.Max(0, Math.Min(1, x));
            return x * (2 - x);
        }

        /// <summary>Count personal power once and distribute leverage by unmet demand.</summary>
        internal static double Fief(double own, double support, double demand, double others) =>
            own < 0 || support < 0 || demand <= 0 || others < 0 ? double.NaN :
            100 * Diminishing((own + support) / 100) * demand / (demand + others);

        /// <summary>The kingdom candidate pool already includes internal rivals.</summary>
        internal static double Office(bool allowed, int limit, int occupied, int eligible, int total, int relation, double power) =>
            !allowed || limit <= occupied || limit <= 0 || eligible <= 0 || total <= 0 ? 0 :
            100 * Diminishing(power / 100) * Math.Min(eligible, total) / total *
            (limit - Math.Max(0, occupied)) / limit * Support(relation);

        /// <summary>Competition within the bloc matters only where existing candidates face a new rival.</summary>
        internal static double Overlap(int current, int added, int limit, int occupied) =>
            current <= 0 || added <= 0 || limit <= occupied ? 0 :
            100d * added / (current + added) * (limit - occupied) / limit;
    }

    internal static class CounterBlocAlignmentModel
    {
        /// <summary>Leader hostility or at least half of all pairs must establish opposition.</summary>
        internal static double Hostility(int leader, int[] pairs)
        {
            double fraction = pairs.Count(r => r <= Enemy) / (double)pairs.Length;
            if (leader > Enemy && fraction < Majority) return 0;
            return Math.Max(fraction, Math.Min(1, (Enemy - leader) / (100d + Enemy)));
        }

        /// <summary>Combine absolute share and the gap to the next organization. A tie creates no pressure.</summary>
        internal static double DominancePressure(double first, double second) =>
            first <= second || second < 0 ? 0 : Math.Min(1, Math.Sqrt(first / 100 * ((first - second) / 100)));

        /// <summary>Peaks at parity and fades when the proposed coalition overshoots it.</summary>
        internal static double CoalitionViability(double combined, double dominant) =>
            combined <= 0 || dominant <= 0 ? 0 :
            BlocBenefitModel.Diminishing(Math.Min(combined / dominant, dominant / combined));

        /// <summary>Never subsidize the incumbent strongest bloc.</summary>
        internal static double Alignment(bool strongest, double opposition, double pressure, double viability) =>
            strongest ? 0 : 100 * Unit(opposition) * Unit(pressure) * Unit(viability);

        private static double Unit(double value) => double.IsInfinity(value) ? double.NaN : Math.Max(0, Math.Min(1, value));

        /// <summary>Only a viable alliance with a shared opponent may bypass individual founder thresholds.</summary>
        internal static bool CanCoFound(double power, double pressure, double score) =>
            power >= MinimumPairPower && !double.IsInfinity(power) && pressure >= MinimumPressure &&
            pressure <= 1 && score >= Benefit && score <= 100;
    }
}
