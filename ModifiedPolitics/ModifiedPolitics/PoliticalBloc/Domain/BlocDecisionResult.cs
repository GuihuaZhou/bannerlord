// One hypothetical change. References are weekly projections, never authorization or saved state.
namespace ModifiedPolitics.PoliticalBloc.Domain
{
    internal sealed class BlocDecisionResult
    {
        public string Path, Applicant, Leader, Key, Reason, Detail, Conflict, Stage, MinimumId;
        public int? Relation, Compatibility, Worst;
        public bool RiskVeto, Scored;
        public double? RiskRatio;
        public double Gain, Delta, Minimum;
        public int ApplicantRank, LeaderRank;
        public BlocScenario Before, After;
        public bool Accepted => Reason == "AdmissionPassed";
        public bool Founding => Path != "Join";
        public string Identity => string.Join("/", Path, Applicant, Leader, Key);
        public int WorstRank => System.Math.Max(ApplicantRank, LeaderRank);

        /// <summary>Return the gate reached without manufacturing unobserved scores.</summary>
        internal BlocDecisionResult Finish(string reason, string detail = null)
        {
            Reason = reason;
            Detail = detail;
            return this;
        }
    }
}
