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

        /// <summary>Only cooperation creates a shared surplus. The independent political base stays intact.</summary>
        public static double Bonus(double share, double h) =>
            100 * share * (1 - share) * h / (h + CooperationHalfSaturation);

        /// <summary>Use kingdom-wide candidates and actual empty seats.</summary>
        public static double OfficeFactor(int limit, int occupied, int count, int total, int relation) =>
            limit <= 0 || occupied >= limit || total <= 0 ? 0 :
            (double)count / total * (limit - occupied) / limit * Support(relation);

        /// <summary>Extra opposition value peaks at half of the opponent's raw share.</summary>
        public static double Viability(double ratio) => ratio > 0 && ratio < 1 ? 4 * ratio * (1 - ratio) : 0;

        /// <summary>The actual opposing leader is the first entry.</summary>
        public static double Hostility(int[] relations)
        {
            double fraction = relations.Count(r => r <= Enemy) / (double)relations.Length;
            return relations[0] > Enemy && fraction < Majority ? 0 :
                Math.Max(fraction, Math.Max(0, Math.Min(1, (Enemy - relations[0]) / (100d + Enemy))));
        }

    }
}
