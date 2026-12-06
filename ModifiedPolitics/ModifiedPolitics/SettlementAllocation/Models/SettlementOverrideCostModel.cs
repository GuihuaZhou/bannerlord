// Royal override pricing uses nominal votes; native decisions own actual skill quotes.
using System;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal static class SettlementOverrideCostModel
    {
        /// <summary>Maps recorded vote weight to standard political investment.</summary>
        internal static int Investment(int weight) => weight switch
        {
            0 => 0,
            1 => 20,
            2 => 60,
            3 => 100,
            _ => throw new ArgumentOutOfRangeException(nameof(weight))
        };

        internal static double Smooth(double x)
        {
            x = Math.Max(0, Math.Min(1, x));
            return x * x * (3 - 2 * x);
        }

        /// <summary>Measures incremental resistance over the strongest council recommendation.</summary>
        internal static double Raw(int voters, long total, long baseline, long candidate)
        {
            if (total == 0)
                return 0;

            double participation = total / (100.0 * voters);
            return 2000 * participation * Math.Max(0, Smooth(1 - candidate / (double)total) -
                Smooth(1 - baseline / (double)total));
        }

        /// <summary>Applies the native skill quote before rounding, followed by the policy discount.</summary>
        internal static int Price(double raw, int quote, bool privilege)
        {
            if (raw == 0)
                return 0;
            if (quote <= 0 || quote > 100)
                throw new InvalidOperationException("Unexpected native royal override quote.");

            int rounded = 5 * (int)Math.Floor(raw * (quote / 100.0) / 5 + 1e-9);
            return privilege ? rounded * 4 / 5 : rounded;
        }

        /// <summary>Reports the first failed permission or affordability check using pre-payment stock.</summary>
        internal static string Blocked(bool overriding, bool allowed, bool player, int cost, int ordinary, double stock)
        {
            if (overriding && !allowed)
                return "KingOverrideDisallowed";
            if (!player && cost > 1200)
                return "AiAbsoluteLimit";
            if (!player && cost > 0 && cost >= stock * 0.25)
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
