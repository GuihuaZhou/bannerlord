// Pure diplomacy scoring; callers own Campaign data and outcome selection.
using System;

namespace ModifiedPolitics.Models.WarDisposition.Decisions
{
    internal static class WarDispositionDecisionScore
    {
        /// <summary>Maps the native war/peace margin smoothly to a preference between -1 and 1.</summary>
        internal static double NativePreference(float warScore, float nonWarScore, float halfSaturation)
        {
            double margin = ((double)warScore - nonWarScore) / 2d;
            return margin / (Math.Abs(margin) + halfSaturation);
        }

        /// <summary>Bounds native influence; a zero combined inclination favors avoiding war.</summary>
        internal static double Combined(float disposition, double preference, float weight)
        {
            return disposition + weight * preference;
        }

        /// <summary>Gives neutral clans no participation and strong inclinations full participation.</summary>
        internal static double Participation(double combined, float threshold)
        {
            double x = Math.Min(1d, Math.Abs(combined) / threshold);
            return x * x * (3d - 2d * x);
        }

        /// <summary>Uses a stable gameplay draw so repeated score queries do not reroll participation.</summary>
        internal static double Roll(string identity)
        {
            uint hash = 2166136261;
            unchecked
            {
                foreach (char c in identity) { hash ^= c; hash *= 16777619; }
                hash ^= hash >> 16; hash *= 0x7feb352d;
                hash ^= hash >> 15; hash *= 0x846ca68b;
                hash ^= hash >> 16;
            }
            return hash / 4294967296d;
        }

        /// <summary>Only a participating preferred outcome gets positive continuous support.</summary>
        internal static float Outcome(double combined, bool supportsWar, double roll, float threshold, float scale)
        {
            if (combined == 0d || roll >= Participation(combined, threshold)
                || (combined > 0d) != supportsWar) return 0f;
            return (float)Math.Min(200d, Math.Abs(combined) * scale);
        }
    }
}