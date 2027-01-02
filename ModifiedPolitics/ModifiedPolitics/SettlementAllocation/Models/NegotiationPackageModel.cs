// Whole-package monetary evaluation. Quotes express opportunity costs, not per-fief transfers.
// The campaign journal selects contracts; this policy never changes resources or ballots.
using System;
using System.Linq;
using System.Xml.Linq;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal readonly struct NegotiationPackageAssessment
    {
        internal readonly long Total, Minimum;
        internal readonly double Reward, Opportunity, Net, Value;
        internal readonly bool Feasible;
        internal NegotiationPackageAssessment(long total, long minimum, double reward, double opportunity, double net, double value, bool feasible)
        { Total = total; Minimum = minimum; Reward = reward; Opportunity = opportunity; Net = net; Value = value; Feasible = feasible; }
    }

    internal static class NegotiationPackageModel
    {
        /// <summary>Compare total discounted rewards against distinct support costs. Shared actions are charged once,
        /// using the largest quote; the nonlinear money bonus is evaluated once for the entire combination.
        /// A standalone package still has to meet the sum of its minimum quotes. Near ties favor incumbents.</summary>
        internal static double Value(XElement[] rows, int wealth)
            => Evaluate(rows, wealth, out _);

        /// <summary>Return the exact factors from the same evaluation used for selection, with no log-driven reevaluation.</summary>
        internal static double Evaluate(XElement[] rows, int wealth, out NegotiationPackageAssessment assessment)
        {
            if (rows.Length == 0) { assessment = new NegotiationPackageAssessment(0, 0, 0, 0, 0, 0, true); return 0; }
            long total = rows.Sum(e => (long)(int)e.Attribute("amount"));
            double discounted = rows.Sum(e => (int)e.Attribute("amount") * ((bool)e.Attribute("periodic") ? 0.9 : 1d));
            long minimum = rows.SelectMany(e => e.Elements("support"))
                .GroupBy(s => ((string)s.Attribute("meeting"), (string)s.Attribute("voter"), (string)s.Attribute("candidate")))
                .Sum(g => (long)g.Max(s => (int)s.Attribute("minimum")));
            return EvaluateTotals(rows.Length, total, discounted, minimum, wealth, out assessment);
        }

        /// <summary>Shared scalar formula for batch and incremental evaluation; preserve rounding, tolerance and empty-set ties.</summary>
        internal static double EvaluateTotals(int count, long total, double discounted, long minimum, int wealth,
            out NegotiationPackageAssessment assessment)
        {
            if (count == 0) { assessment = new NegotiationPackageAssessment(0, 0, 0, 0, 0, 0, true); return 0; }
            double reward = (total == 0 ? 0 : discounted / total) * CouncilNegotiationModel.Bonus((int)Math.Min(int.MaxValue, total), wealth, false);
            double opportunity = CouncilNegotiationModel.Bonus((int)Math.Min(int.MaxValue, minimum), wealth, false);
            double surplus = reward - opportunity;
            bool feasible = total >= minimum && surplus >= -0.0000005;
            double value = feasible ? Math.Round(surplus, 6) + 0.00000001 : -1e90;
            assessment = new NegotiationPackageAssessment(total, minimum, reward, opportunity, surplus, value, feasible);
            if (!feasible) return value;
            // Quantization makes near ties deterministic. Zero-surplus acceptable contracts beat the empty set.
            return value;
        }
    }
}
