// The applicant reads ordered clan gates. Admission consumes the same immutable pair observations.
using System;
using ModifiedPolitics.PoliticalBloc.Domain;
using static ModifiedPolitics.PoliticalBloc.Models.PoliticalBlocRules;

namespace ModifiedPolitics.PoliticalBloc.Models
{
    internal static class BlocJoinWillingnessModel
    {
        /// <summary>Native clash is a raw penalty, not a percentage.</summary>
        internal static int Score(int raw, bool different) =>
            Math.Max(0, Math.Min(100, 100 - Math.Min(100, raw) - (different ? DifferencePenalty : 0)));

        /// <summary>Leader is first. Providers are invoked lazily so rejection cannot read later inputs.</summary>
        internal static BlocDecisionResult Evaluate(string applicant, string[] members, Func<string,int> relation,
            Func<string,Tuple<int,bool>> traits, Func<string,double> share, Func<string,int> holdings,
            Func<BlocDecisionResult,bool> opportunities, bool retaining)
        {
            var d = new BlocDecisionResult { MemberCount = members.Length };
            var relations = new int[members.Length];
            for (int i = 0; i < members.Length; i++)
            {
                d.Stage = i == 0 ? 1 : 2;
                d.Conflict = members[i];
                d.PairRelation = relations[i] = relation(members[i]);
                if (i == 0) d.Relation = d.PairRelation;
                else d.WorstMember = Math.Min(d.WorstMember ?? int.MaxValue, d.PairRelation);
                if (!retaining && d.PairRelation <= (i == 0 ? LeaderFloor : MemberFloor))
                    return d.Finish(i == 0 ? "LeaderClanRelationTooLow" : "ExistingMemberRelationTooLow");
            }
            d.Stage = 3;
            for (int i = 0; i < members.Length; i++)
            {
                var id = members[i];
                d.Conflict = id;
                d.PairRelation = relations[i];
                var pair = traits(id);
                if (pair == null) return d.Finish("TraitUnavailable");
                int compatibility = Score(pair.Item1, pair.Item2);
                d.MeanFit += compatibility / (100d * members.Length);
                if (i != 0 && (retaining || compatibility >= MemberCompatibility)) continue;
                d.Different = pair.Item2;
                d.Raw = pair.Item1;
                d.Compatibility = compatibility;
                if (!retaining && d.Compatibility < (id == members[0] ? LeaderCompatibility : MemberCompatibility))
                    return d.Finish(id == members[0] ? "PoliticalCompatibilityTooLow" : "SevereMemberCompatibilityConflict");
            }
            d.Conflict = null;
            d.PairRelation = d.Relation;
            d.Stage = 4;
            double support = 0;
            if (share == null) return d.Finish("PoliticalPowerSnapshotUnavailable");
            double Read(string id)
            {
                try { return share(id); }
                catch (System.Collections.Generic.KeyNotFoundException) { return double.NaN; }
            }
            d.Applicant = Read(applicant);
            for (int i = 0; i < members.Length; i++)
            {
                double value = Read(members[i]);
                if (!Finite(value) || value < 0) return d.Finish("PoliticalPowerSnapshotUnavailable");
                d.MemberDemand += BlocBenefitModel.Demand(holdings(members[i]));
                d.MeanSupport += BlocBenefitModel.Support(relations[i]) / members.Length;
                if (i == 0) d.Leader = value;
                d.Power += value;
                support += value * BlocBenefitModel.Support(relations[i]);
            }
            if (d.Applicant < 0 || !Finite(d.Applicant) || !Finite(d.Power)) return d.Finish("PoliticalPowerSnapshotUnavailable");
            d.Stage = 5;
            d.ApplicantDemand = BlocBenefitModel.Demand(holdings(applicant));
            d.Fief = BlocBenefitModel.Fief(d.Applicant, support, d.ApplicantDemand, d.MemberDemand);
            d.IndependentFief = BlocBenefitModel.Fief(d.Applicant, 0, d.ApplicantDemand, 0);
            if (!opportunities(d) || !Finite(d.Office) || !Finite(d.IndependentOffice) || !Finite(d.OfficeOverlap))
                return d.Finish("OfficeUnavailable");
            if (!Finite(d.Counter) || !Finite(d.Fief)) return d.Finish("PoliticalPowerSnapshotUnavailable");
            d.Scored = true;
            d.FiefNet = d.Fief - d.IndependentFief;
            d.OfficeNet = d.Office - d.IndependentOffice;
            d.JoinNet = Math.Max(d.Counter, Math.Max(d.FiefNet, d.OfficeNet));
            if (d.JoinNet < Benefit) return d.Finish("NoExpectedBenefit");
            d.BenefitReason = d.JoinNet == d.Counter ? "CounterBlocAlignmentPassed" :
                d.JoinNet == d.FiefNet ? "FiefOpportunityPassed" : "OfficeOpportunityPassed";
            d.Stage = 6;
            return d.Finish(d.BenefitReason);
        }

        private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }

    internal static class BlocAdmissionWillingnessModel
    {
        /// <summary>Compare effective marginal leverage against dilution of current opportunities.
        /// All members contribute to cohesion. An untrusted leadership challenge remains a hard veto.</summary>
        internal static BlocDecisionResult Evaluate(BlocDecisionResult d)
        {
            if (d.BenefitReason == null) return d;
            d.LeaderScored = true;
            double current = BlocBenefitModel.Diminishing(d.Power / 100);
            double projected = BlocBenefitModel.Diminishing((d.Power + d.Applicant * d.MeanSupport) / 100);
            double cohesion = d.MeanFit * d.MeanSupport;
            double ratio = d.Applicant / Math.Max(Epsilon, d.Leader);
            d.Marginal = 100 * (projected - current);
            d.AlignmentGain = CounterWeight * d.Counter * d.Applicant / Math.Max(Epsilon, d.Power + d.Applicant);
            d.Stability = StabilityWeight * 100 * cohesion;
            d.FiefCost = FiefWeight * 100 * current * d.ApplicantDemand / (d.ApplicantDemand + d.MemberDemand);
            d.OfficeCost = OfficeWeight * current * d.OfficeOverlap;
            d.ConflictCost = ConflictWeight * 100 * (1 - d.MeanFit + d.MeanFit * Math.Max(0, 1 - 2 * d.MeanSupport));
            d.RiskCost = ChallengeWeight * 100 * Math.Min(1, ratio / Risk) * (1 - BlocBenefitModel.Support(d.Relation));
            d.LeaderNet = d.Marginal + d.AlignmentGain + d.Stability - d.FiefCost - d.OfficeCost - d.ConflictCost - d.RiskCost;
            d.Stage = 6;
            if (ratio >= Risk && d.Relation < Trusted) return d.Finish("LeadershipRiskTooHigh");
            if (d.LeaderNet < 0) return d.Finish("AdmissionRejected");
            d.Stage = 7;
            return d.Finish("AdmissionPassed");
        }
    }

    internal static class BlocRetentionModel
    {
        /// <summary>Compare best available opportunities, since a zero counter baseline masks losses in JoinNet.</summary>
        internal static bool Unprofitable(double fief, double office, double independentFief,
            double independentOffice, double counter) =>
            counter < Benefit && Math.Max(fief, office) < Math.Max(independentFief, independentOffice);

        /// <summary>Use actual elapsed campaign time, not the number of callbacks since loading.</summary>
        internal static bool ShouldExit(double weeks, int streak) =>
            weeks >= MinimumMembershipWeeks && streak >= UnprofitableWeeksBeforeExit;
    }
}
