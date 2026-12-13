// Independent bloc opportunities read current conditions only. No award or appointment is made.
using System;
using System.Linq;
using static ModifiedPolitics.PoliticalBloc.Models.PoliticalBlocRules;

namespace ModifiedPolitics.PoliticalBloc.Models
{
    internal static class BlocBenefitModel
    {
        /// <summary>Maps current holdings to demand, independent of clan tier.</summary>
        internal static double Demand(int count) => count == 0 ? High : count == 1 ? Medium : count == 2 ? Low : VeryLow;

        /// <summary>Normalizes aggregate clan relations for support.</summary>
        internal static double Support(int relation) => Math.Min(1, Math.Max(0, (relation + 100d) / 200));

        /// <summary>Measures possible support, never a probability of receiving a fief.</summary>
        internal static double Fief(int count, double support) => 100 * Demand(count) * Math.Min(1, support / SupportScale);

        /// <summary>Scores one directly appointable office. Callers take the maximum.</summary>
        internal static double Office(bool ruler, int limit, int occupied, int eligible, int total, int relation) =>
            !ruler || limit <= occupied || limit <= 0 ? 0 :
            100d * eligible / Math.Max(1, total) * (limit - occupied) / limit * Support(relation);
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

        /// <summary>Both sides must oppose the same bloc. Never aggregate across enemies.</summary>
        internal static double Alignment(double applicant, double target, double power, double enemyPower) =>
            100 * Math.Min(applicant, target) * Math.Min(1, power / Math.Max(1, enemyPower));
    }
}
