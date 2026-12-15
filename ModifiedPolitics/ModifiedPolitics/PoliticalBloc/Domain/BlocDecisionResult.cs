// Weekly decision evidence only. Never persisted or reused for a later write.
namespace ModifiedPolitics.PoliticalBloc.Domain
{
    internal sealed class BlocDecisionResult
    {
        internal string Reason, BenefitReason, Conflict;
        internal int MemberCount, Stage, Relation, Raw, Compatibility, PairRelation;
        internal double Applicant, Leader, Power, Fief, Office, Counter;
        internal string Dominant, Path;
        internal double IndependentFief, IndependentOffice, FiefNet, OfficeNet, JoinNet;
        internal double ApplicantDemand, MemberDemand, MeanSupport, MeanFit;
        internal double Marginal, AlignmentGain, Stability, FiefCost, OfficeCost, ConflictCost, RiskCost, LeaderNet;
        internal double Opposition, Pressure, Viability, OfficeOverlap;
        internal bool Scored, LeaderScored;
        internal int? WorstMember;
        internal bool Different;
        internal string Status => Accepted ? "Accepted" : Reason.EndsWith("Unavailable", System.StringComparison.Ordinal) ? "Unavailable" : "Rejected";
        internal bool Accepted => Reason == "AdmissionPassed";

        /// <summary>Preserves the last reached gate together with its inputs.</summary>
        internal BlocDecisionResult Finish(string reason)
        {
            Reason = reason;
            return this;
        }
    }
}
