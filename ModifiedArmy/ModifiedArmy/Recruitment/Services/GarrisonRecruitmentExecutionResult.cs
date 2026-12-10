// Recruitment result owns observations only; source services and live rosters
// remain authoritative. Source outcomes distinguish quota exhaustion from failure.
using ModifiedArmy.Recruitment.Models;
namespace ModifiedArmy.Recruitment.Services
{
    using System.Collections.Generic;

    public sealed class GarrisonRecruitmentExecutionResult
    {
        public sealed class SourceOutcome
        {
            public int Approved { get; internal set; }
            public int Attempted { get; internal set; }
            public int Committed { get; internal set; }
            public int Unexecuted => System.Math.Max(0, Approved - Committed);
            public string Reason { get; internal set; }
            public string Stage { get; internal set; }
        }
        public Dictionary<RecruitmentSource, SourceOutcome> Sources { get; } =
            new Dictionary<RecruitmentSource, SourceOutcome>();
        internal RecruitmentSource CurrentSource;
        /// <summary>Returns the observation bucket for one independent source.</summary>
        public SourceOutcome ForSource(RecruitmentSource source)
        {
            if (!Sources.TryGetValue(source, out var value))
                Sources[source] = value = new SourceOutcome();
            return value;
        }
        public string OperationId { get; internal set; }
        public int ProfessionalRecruited { get; internal set; }
        public int PrisonerRecruited { get; internal set; }
        public string FailureReason { get; internal set; }
        public bool RecoveryRequired { get; internal set; }
        public bool OfferConsumed { get; internal set; }
        public bool RosterChanged { get; internal set; }
        public bool ExpenseCharged { get; internal set; }
        public bool BudgetCommitted { get; internal set; }
        public string FirstFailedStage { get; internal set; }
        public int AttemptedCandidates { get; internal set; }
        public int ModelApproved { get; internal set; }
        public Dictionary<string, int> FailureReasonCounts { get; } =
            new Dictionary<string, int>();
        public int TotalCommitted => ProfessionalRecruited + PrisonerRecruited;

        internal void Reject(string stage, string reason)
        {
            var outcome = ForSource(CurrentSource);
            outcome.Reason = reason ?? "SourceCommitRejected";
            outcome.Stage = stage;
            if (string.IsNullOrEmpty(FirstFailedStage)) FirstFailedStage = stage;
            if (string.IsNullOrEmpty(FailureReason)) FailureReason = reason;
            string key = reason ?? "Unknown";
            FailureReasonCounts[key] = FailureReasonCounts.TryGetValue(
                key, out int count) ? count + 1 : 1;
        }
    }
}
