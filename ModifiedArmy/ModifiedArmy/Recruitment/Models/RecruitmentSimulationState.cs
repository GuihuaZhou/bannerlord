// Recruitment projections own detached rosters only; live parties and the fief
// ledger remain authoritative. Preview branches never share mutable projections.
using ModifiedArmy.Garrison.Models;
using ModifiedArmy.PartyManagement.Finance.Models;
using TaleWorlds.CampaignSystem.Roster;
using System.Collections.Generic;
using ModifiedArmy.ForceManagement.Services;
using ModifiedArmy.PartyManagement.Finance.Services;
using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace ModifiedArmy.Recruitment.Models
{
    /// <summary>
    /// Mutable projected party state. Troop growth and recruitment-finance
    /// commitments are tracked separately so source-specific exemptions do
    /// not hide occupied party capacity or create a second money ledger.
    /// </summary>
    public sealed class RecruitmentSimulationState
    {
        private MobileParty wageContext;
        private TroopRoster projectedRoster;
        private Dictionary<CharacterObject, int> exemptions;

        private static TroopRoster CopyRoster(TroopRoster source)
        {
            var result = TroopRoster.CreateDummyTroopRoster();
            if (source != null) result.Add(source);
            return result;
        }

        /// <summary>Measures a whole addition against all previously approved candidates, without touching the live party.</summary>
        public float MeasureAddedWage(CharacterObject troop, int count, float plannedUnitWage)
        {
            if (count <= 0) return 0f;
            if (wageContext == null) return Math.Max(0f, plannedUnitWage) * count;
            var roster = CopyRoster(projectedRoster);
            roster.AddToCounts(troop, count);
            return Math.Max(0, FiefWageForecastModel.GetWage(wageContext, roster, exemptions)
                - FiefWageForecastModel.GetWage(wageContext, projectedRoster, exemptions));
        }
        private RecruitmentSimulationState()
        {
        }

        public int PartySizeLimit { get; private set; }

        public int ProjectedMemberCount { get; private set; }

        public int ProjectedRegularCount { get; private set; }

        public int ReservedReturningMembers { get; private set; }

        public int EffectiveProjectedMemberCount =>
            ProjectedMemberCount + ReservedReturningMembers;

        public float ProjectedDailyWage { get; private set; }

        public float CommittedRecruitmentDailyWage { get; private set; }

        public float CommittedRecruitmentCost { get; private set; }

        public RecruitmentBudget Budget { get; private set; }

        public static RecruitmentSimulationState Create(MobileParty party)
        {
            bool nativeWageContext = party?.IsGarrison == true
                ? ClanFinancialEvaluationService.IsManagedClan(party.CurrentSettlement?.OwnerClan)
                : ManagedPartyPolicy.IsModManagedAiParty(party);
            RecruitmentSimulationState result =
                new RecruitmentSimulationState
                {
                    PartySizeLimit = party?.Party.PartySizeLimit ?? 0,
                    ProjectedMemberCount =
                        party?.Party.NumberOfAllMembers ?? 0,
                    ProjectedRegularCount =
                        party?.MemberRoster.TotalRegulars ?? 0,
                    ReservedReturningMembers = party?.IsGarrison == true
                        ? GarrisonRecruitmentCapacity
                            .GetActiveSupplyEscortCount(
                                party.CurrentSettlement)
                        : 0,
                    Budget = RecruitmentBudget.Create(party),
                    wageContext = nativeWageContext ? party : null,
                    projectedRoster = nativeWageContext ? CopyRoster(party.MemberRoster) : null,
                    exemptions = nativeWageContext ? FiefWageForecastModel.GetExemptions(party, 0) : null
                };

            result.ProjectedDailyWage =
                result.Budget.CurrentLongTermWage;

            return result;
        }

        /// <summary>Creates a detached state for a planned or live subject.</summary>
        public static RecruitmentSimulationState Create(
            RecruitmentSubject subject)
        {
            if (subject?.Kind == RecruitmentSubjectKind.ExistingParty)
            {
                return Create(subject.LiveParty);
            }

            RecruitmentSimulationState result =
                new RecruitmentSimulationState
                {
                    PartySizeLimit = Math.Max(0, subject?.PartySizeLimit ?? 0),
                    ProjectedMemberCount = Math.Max(
                        0,
                        subject?.CurrentMemberCount ?? 0),
                    ProjectedRegularCount = Math.Max(
                        0,
                        subject?.CurrentRegularCount ?? 0),
                    ReservedReturningMembers = 0,
                    Budget = RecruitmentBudget.Create(subject)
                };
            result.ProjectedDailyWage = result.Budget.CurrentLongTermWage;
            return result;
        }

        /// <summary>Copies the local projection for transactional preview branches.</summary>
        public RecruitmentSimulationState Clone() =>
            new RecruitmentSimulationState
            {
                PartySizeLimit = PartySizeLimit,
                ProjectedMemberCount = ProjectedMemberCount,
                ProjectedRegularCount = ProjectedRegularCount,
                ReservedReturningMembers = ReservedReturningMembers,
                ProjectedDailyWage = ProjectedDailyWage,
                CommittedRecruitmentDailyWage =
                    CommittedRecruitmentDailyWage,
                CommittedRecruitmentCost = CommittedRecruitmentCost,
                Budget = Budget,
                wageContext = wageContext,
                projectedRoster = projectedRoster == null ? null : CopyRoster(projectedRoster),
                exemptions = exemptions == null ? null : new Dictionary<CharacterObject, int>(exemptions)
            };

        /// <summary>
        /// Applies an approved candidate only to the projected state. The live
        /// party is deliberately left unchanged until an integration executes
        /// the completed RecruitmentPlan.
        /// </summary>
        public void Commit(
            CharacterObject troop,
            int count,
            float unitDailyWage,
            int unitRecruitmentCost,
            RecruitmentSource source = RecruitmentSource.Special)
        {
            if (troop == null || count <= 0)
            {
                return;
            }

            float marginal = MeasureAddedWage(troop, count, unitDailyWage);
            if (projectedRoster != null)
            {
                projectedRoster.AddToCounts(troop, count);
                if (source == RecruitmentSource.Fief)
                    exemptions[troop] = exemptions.TryGetValue(troop, out int old) ? old + count : count;
            }
            ProjectedMemberCount += count;
            ProjectedRegularCount += count;
            if (source != RecruitmentSource.Fief)
            {
                float committedWage = marginal;
                ProjectedDailyWage = wageContext == null ? ProjectedDailyWage + committedWage
                    : FiefWageForecastModel.GetWage(wageContext, projectedRoster, exemptions);
                CommittedRecruitmentDailyWage += committedWage;
                CommittedRecruitmentCost +=
                    Math.Max(0, unitRecruitmentCost) * count;
            }
        }
    }
}
