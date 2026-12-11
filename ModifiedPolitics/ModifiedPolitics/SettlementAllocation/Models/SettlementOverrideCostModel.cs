// Royal override pricing uses nominal votes; native decisions own actual skill quotes.
using System;
using System.Linq;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal static class SettlementOverrideCostModel
    {
        /// <summary>Maps recorded vote weight to standard political investment.</summary>
        internal static int Investment(int weight) => SettlementVoteTierModel.Investment(weight);

        internal static double Smooth(double x)
        {
            x = Math.Max(0, Math.Min(1, x));
            return x * x * (3 - 2 * x);
        }

        /// <summary>Builds each candidate camp's independent resistance once; abstentions remain in the denominator.</summary>
        internal static double[] Resistance(int voters, long[] investments)
        {
            if (voters < 0 || investments == null || investments.Any(value => value < 0))
                throw new ArgumentException("InvalidResistanceInputs");
            long total = investments.Sum();
            if (total > (long)SettlementVoteTierModel.MaxInvestment * voters)
                throw new ArgumentException("InvestmentExceedsEligibleVoters");
            if (total == 0)
                return new double[investments.Length];
            return investments.Select(value => 1000 * total / (100.0 * voters) * Smooth(value / (double)total)).ToArray();
        }

        /// <summary>Prices all losing camps independently, including when the recipient has the highest vote.</summary>
        internal static double Raw(int voters, long[] investments, int selected)
        {
            if (selected < 0 || selected >= investments.Length)
                throw new ArgumentOutOfRangeException(nameof(selected));
            return Resistance(voters, investments).Where((value, index) => index != selected).Sum();
        }

        /// <summary>Applies the native skill quote before rounding, followed by the policy discount.</summary>
        internal static int Price(double raw, int quote, bool privilege)
        {
            if (double.IsNaN(raw) || double.IsInfinity(raw) || raw < 0)
                throw new ArgumentOutOfRangeException(nameof(raw));
            if (raw == 0)
                return 0;
            if (quote <= 0 || quote > 100)
                throw new InvalidOperationException("Unexpected native royal override quote.");

            int rounded = 5 * (int)Math.Floor(raw * (quote / 100.0) / 5 + 1e-9);
            return privilege ? rounded * 4 / 5 : rounded;
        }

        /// <summary>Reports the first failed permission or affordability check using pre-payment stock.</summary>
        internal static string Blocked(bool overriding, bool allowed, bool player, int cost, int ordinary, double stock, int increment)
        {
            if (overriding && !allowed)
                return "KingOverrideDisallowed";
            if (!player && increment > 1200)
                return "AiAbsoluteLimit";
            if (!player && increment > 0 && increment >= stock * 0.25)
                return "AiRelativeLimit";
            return cost + (double)ordinary > stock ? "InsufficientInfluence" : null;
        }

        /// <summary>Values the political burden of the extra fee independently of ordinary payment.</summary>
        internal static double SubjectiveCost(int cost, double stock, int honor, int valor, int calculating)
        {
            return cost == 0 ? 0 : cost * (1 + 2 * cost / stock) *
                (1 + 0.1 * Trait(honor) - 0.05 * Trait(valor) + 0.05 * Trait(calculating));
        }

        private static int Trait(int value) => Math.Max(-2, Math.Min(2, value));
    }
}
