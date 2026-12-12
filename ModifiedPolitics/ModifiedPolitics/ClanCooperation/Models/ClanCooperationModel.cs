// Political threat and cooperation are read-only assessments of native clan relationships and projected power.
using System;
using ModifiedPolitics.ClanCooperation.Domain;

namespace ModifiedPolitics.ClanCooperation.Models
{
    internal sealed class ClanCooperationModel
    {
        /// <summary>Weighs a candidate's projected lead and concentration in the same award scenario.</summary>
        internal static double BaseThreat(double observer, double candidate) =>
            20 * (0.7 * Math.Max(0, candidate - observer) + 0.3 * Math.Max(0, candidate - 1));

        /// <summary>Smoothly moderates threat outside the native relation neutral band.</summary>
        internal static double RelationFactor(int relation)
        {
            double x = Math.Max(0, Math.Min(1, (Math.Abs((double)relation) - 20) / 80));
            double smooth = x * x * (3 - 2 * x);
            return 1 + (relation < 0 ? 0.4 : -0.2) * smooth;
        }

        /// <summary>Uses the wider relation response only for ordinary fief cooperation, leaving royal scoring unchanged.</summary>
        internal static double SettlementCooperationRelationFactor(int relation)
        {
            double x = Math.Max(0, Math.Min(1, (Math.Abs((double)relation) - 20) / 80));
            return 1 - 0.5 * Math.Sign(relation) * x * x * (3 - 2 * x);
        }

        /// <summary>Applies each active observer trait to the candidate's political position.</summary>
        internal static double IdeologyFactor(bool ruler, int authoritarian, int oligarchic, int egalitarian) =>
            (ruler && authoritarian > 0 ? 0.6 : 1) *
            (ruler && oligarchic > 0 ? 1.2 : 1) *
            (egalitarian > 0 ? 1.2 : 1);

        /// <summary>Uses prior vote weight to moderate the value of opposing the most threatening claimant.</summary>
        internal static double CalculateCooperationScore(ClanCooperationType type, double maxThreat, double threat,
            int selfWeight, int externalWeight)
        {
            if (type != ClanCooperationType.SettlementAllocation)
                throw new ArgumentOutOfRangeException(nameof(type));

            return (maxThreat - threat) * Competition(selfWeight, externalWeight);
        }

        /// <summary>Gives diminishing returns to external votes already cast in this round.</summary>
        internal static double Competition(int selfWeight, int externalWeight) =>
            (7 + selfWeight) / 10.0 + 0.3 * externalWeight / (externalWeight + 6.0);
    }
}
