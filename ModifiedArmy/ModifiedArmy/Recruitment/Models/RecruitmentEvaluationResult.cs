using TaleWorlds.CampaignSystem;

namespace ModifiedArmy.Recruitment.Models
{
    /// <summary>
    /// Contains the approved quantity and every intermediate limit for logs
    /// and future UI diagnostics.
    /// </summary>
    public sealed class RecruitmentEvaluationResult
    {
        public RecruitmentCandidate Candidate { get; set; }

        public CharacterObject Troop { get; set; }

        public RecruitmentSource Source { get; set; }

        public int RequestedCount { get; set; }

        public int RecruitableCount { get; set; }

        public int AllowedByPartySize { get; set; }

        public int AllowedByWageLimit { get; set; }

        public int AllowedByRecruitmentCost { get; set; }

        public int AllowedByMaintenance { get; set; }

        public int UnitRecruitmentCost { get; set; }

        public float UnitDailyWage { get; set; }
        public string WageEstimateReason { get; set; }

        public int SustainableDays { get; set; }

        public float Priority { get; set; }

        public RecruitmentLimitReason PrimaryLimit { get; set; }
    }
}
