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
            Func<string,Tuple<int,bool>> traits, Func<string,double> share, Func<int> holdings,
            Func<double> office, Func<double,double> counter)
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
                if (d.PairRelation <= (i == 0 ? LeaderFloor : MemberFloor))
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
                if (i != 0 && compatibility >= MemberCompatibility) continue;
                d.Different = pair.Item2;
                d.Raw = pair.Item1;
                d.Compatibility = compatibility;
                if (d.Compatibility < (id == members[0] ? LeaderCompatibility : MemberCompatibility))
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
                if (i == 0) d.Leader = value;
                d.Power += value;
                support += value * BlocBenefitModel.Support(relations[i]);
            }
            if (!Finite(d.Applicant) || !Finite(d.Power)) return d.Finish("PoliticalPowerSnapshotUnavailable");
            d.Stage = 5;
            d.Fief = BlocBenefitModel.Fief(holdings(), support);
            d.Office = office();
            if (!Finite(d.Office)) return d.Finish("OfficeUnavailable");
            d.Counter = counter(d.Power);
            if (!Finite(d.Counter)) return d.Finish("PoliticalPowerSnapshotUnavailable");
            d.BenefitReason = d.Fief >= Benefit ? "FiefOpportunityPassed" :
                d.Office >= Benefit ? "OfficeOpportunityPassed" :
                d.Counter >= Benefit ? "CounterBlocAlignmentPassed" : null;
            if (d.BenefitReason == null) return d.Finish("NoExpectedBenefit");
            d.Stage = 6;
            return d.Finish(d.BenefitReason);
        }

        private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }

    internal static class BlocAdmissionWillingnessModel
    {
        /// <summary>Reuse passed common gates in this evaluation only, then apply leadership and contribution checks.</summary>
        internal static BlocDecisionResult Evaluate(BlocDecisionResult d)
        {
            if (d.BenefitReason == null) return d;
            d.Stage = 4;
            if (d.Applicant / Math.Max(Epsilon, d.Leader) >= Risk && d.Relation < Trusted)
                return d.Finish("LeadershipRiskTooHigh");
            d.Stage = 6;
            if (d.Applicant <= 0 && d.Counter < Benefit) return d.Finish("AdmissionRejected");
            d.Stage = 7;
            return d.Finish("AdmissionPassed");
        }
    }
}
