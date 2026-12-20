// Recruitment diagnostics observe the domain's existing state owners. Logging changes
// preserve native decisions, resource mutation order, and serialized contracts.
using ModifiedArmy.Recruitment;
using ModifiedArmy.Garrison.Models;
using ModifiedArmy.Recruitment.Diagnostics;
using ModifiedArmy.Recruitment.Finance;
using ModifiedArmy.Recruitment.Models;
using ModifiedArmy.Recruitment.Pools.Behaviors;
using ModifiedArmy.Recruitment.Pools.Models;
using ModifiedArmy.Recruitment.Services;
using ModifiedArmy.Tool;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ModifiedArmy.Models
{
    /// <summary>
    /// Lets AI fortifications absorb eligible non-bandit prisoners into their
    /// garrisons. Prisoner retention has its own simple legality and quality
    /// policy; every ready recruit still passes the shared capacity, wage and
    /// clan-budget rules used by the other AI recruitment sources.
    /// </summary>
    public class GarrisonRecruitFromPrisonersBehavior : CampaignBehaviorBase
    {
        private Dictionary<string, bool> _prisonerRecruitmentSettings =
            new Dictionary<string, bool>();

        public override void RegisterEvents()
        {
            CampaignEvents.DailyTickSettlementEvent.AddNonSerializedListener(
                this,
                OnDailySettlementTick);
            CampaignEvents.WeeklyTickEvent.AddNonSerializedListener(
                this,
                OnWeeklyTick);
        }

        public override void SyncData(IDataStore dataStore)
        {
            dataStore.SyncData(
                "_prisonerRecruitmentSettings",
                ref _prisonerRecruitmentSettings);
            _prisonerRecruitmentSettings ??=
                new Dictionary<string, bool>();
        }

        public bool IsPrisonerRecruitmentEnabled(Settlement settlement)
        {
            if (settlement?.IsFortification != true)
            {
                return false;
            }

            return !_prisonerRecruitmentSettings.TryGetValue(
                settlement.StringId,
                out bool enabled) || enabled;
        }

        public void SetPrisonerRecruitmentEnabled(
            Settlement settlement,
            bool enabled)
        {
            if (settlement?.IsFortification != true)
            {
                return;
            }

            _prisonerRecruitmentSettings[settlement.StringId] = enabled;
        }

        private void OnDailySettlementTick(Settlement settlement)
        {
            if (settlement?.OwnerClan != Clan.PlayerClan) return;
            ProcessSettlement(settlement);
        }

        internal void ProcessSettlement(Settlement settlement)
        {
            Town town = settlement?.Town;

            if (settlement?.IsFortification != true || town == null)
            {
                return;
            }

            bool professionalEnabled =
                town.GarrisonAutoRecruitmentIsEnabled;
            bool prisonerEnabled =
                IsPrisonerRecruitmentEnabled(settlement);
            bool recruitmentEnabled =
                professionalEnabled || prisonerEnabled;

            SettlementManpowerProductionBehavior pools = Campaign.Current
                .GetCampaignBehavior<SettlementManpowerProductionBehavior>();
            pools?.EnsureDailyProduction(settlement);
            int availableProfessionalOffers = professionalEnabled
                ? pools?.GetAvailableProfessionalOffers(settlement)
                    .Values.Sum() ?? 0
                : 0;
            SettlementManpowerProductionData productionData = pools
                ?.GetOrCreateProductionData(settlement);
            int day = (int)CampaignTime.Now.ToDays;
            productionData?.RecordProfessionalRecruitment(day, 0);

            if (town.GarrisonParty == null &&
                recruitmentEnabled &&
                settlement.Party.MapEvent == null &&
                settlement.Party.SiegeEvent == null)
            {
                settlement.AddGarrisonParty();
            }

            if (town.GarrisonParty == null ||
                settlement.OwnerClan == null ||
                !recruitmentEnabled ||
                settlement.Party.MapEvent != null ||
                settlement.Party.SiegeEvent != null)
            {
                return;
            }

            int dailyLimit = GetDailyRecruitmentLimit(town);
            TroopRoster prisonRoster = settlement.Party.PrisonRoster;
            int initialPrisonerCount = prisonRoster.TotalRegulars;

            int targetCount = 0;
            int readyCount = 0;
            int sold = 0;
            List<RecruitmentCandidate> prisonerCandidates =
                new List<RecruitmentCandidate>();
            if (prisonerEnabled)
            {
                prisonerCandidates = SelectAndPreparePrisonerCandidates(
                    settlement,
                    out targetCount,
                    out readyCount,
                    out sold);
            }

            List<RecruitmentCandidate> candidates =
                new List<RecruitmentCandidate>();
            if (professionalEnabled && pools != null)
            {
                candidates.AddRange(
                    pools.GetAvailableProfessionalOffers(settlement)
                    .Where(entry => entry.Key != null && entry.Value > 0)
                    .Select(entry => new RecruitmentCandidate(
                        entry.Key,
                        entry.Value,
                        RecruitmentSource.ProfessionalProduction)));
            }
            candidates.AddRange(prisonerCandidates);
            RecruitmentPlan plan = null;
            int recruited = 0;
            int professionalRecruited = 0;
            int prisonerRecruited = 0;
            GarrisonRecruitmentExecutionResult executionResult = null;

            if (dailyLimit > 0 && candidates.Count > 0)
            {
                plan = RecruitmentModelManager.Model.BuildPlan(
                    town.GarrisonParty,
                    candidates);
                recruited = ExecuteUnifiedPlan(
                    settlement,
                    town.GarrisonParty,
                    plan,
                    dailyLimit,
                    pools,
                    out professionalRecruited,
                    out prisonerRecruited,
                    out executionResult);
            }

            productionData?.RecordProfessionalRecruitment(
                day,
                professionalRecruited);

            int professionalOffered = candidates.Where(candidate =>
                    candidate.Source == RecruitmentSource.ProfessionalProduction)
                .Sum(candidate => candidate.AvailableCount);
            int professionalApproved = plan?.Evaluations
                .Where(evaluation => evaluation.Source ==
                    RecruitmentSource.ProfessionalProduction)
                .Sum(evaluation => evaluation.RecruitableCount) ?? 0;
        }

        /// <summary>
        /// Reads the first limiting reason from professional evaluations already
        /// present in this plan. None means the model approved every candidate and
        /// a daily or capacity boundary may have limited the final execution.
        /// </summary>
        private static RecruitmentLimitReason GetProfessionalPrimaryLimit(
            RecruitmentPlan plan)
        {
            if (plan?.Evaluations == null)
                return RecruitmentLimitReason.None;
            foreach (RecruitmentEvaluationResult evaluation in plan.Evaluations)
                if (evaluation.Source == RecruitmentSource.ProfessionalProduction &&
                    evaluation.RecruitableCount < evaluation.RequestedCount)
                    return evaluation.PrimaryLimit;
            return RecruitmentLimitReason.None;
        }

        /// <summary>
        /// Explains the final bottleneck across the daily quota, hard capacity,
        /// soft recruitment target, model approval, and execution stages. Capacity
        /// is checked before the model reason because a plan may be absent when the
        /// native daily limit is already zero.
        /// </summary>
        private static TextObject GetProfessionalFinalLimit(
            RecruitmentPlan plan,
            int dailyLimit,
            int approved,
            int recruited,
            int hardFreeSlots,
            int softFreeSlots,
            GarrisonRecruitmentExecutionResult executionResult)
        {
            if (hardFreeSlots <= 0)
                return GameTexts.FindText(
                    "str_modifiedarmy_recruit_limit_hard_capacity");
            if (softFreeSlots <= 0)
                return GameTexts.FindText(
                    "str_modifiedarmy_recruit_limit_soft_capacity");
            if (dailyLimit <= 0)
                return GameTexts.FindText(
                    "str_modifiedarmy_recruit_limit_daily_quota");

            RecruitmentLimitReason modelLimit =
                GetProfessionalPrimaryLimit(plan);
            if (modelLimit != RecruitmentLimitReason.None)
                return GetLimitText(modelLimit);
            if (approved <= 0)
                return GameTexts.FindText(
                    "str_modifiedarmy_recruit_limit_no_approved_candidate");
            if (recruited < approved)
                return new TextObject(executionResult?.FailureReason ??
                    "ExecutionResultUnavailable");
            return GameTexts.FindText(
                "str_modifiedarmy_recruit_limit_none");
        }

        private static TextObject GetBooleanLogText(bool value)
        {
            return new TextObject(
                value
                    ? "{=ModifiedArmy_Common_Enabled}Enabled"
                    : "{=ModifiedArmy_Common_Disabled}Disabled");
        }

        /// <summary>
        /// Executes one priority-ordered plan for both sources, ensuring that
        /// neither professional troops nor prisoners reserve the whole daily
        /// quota before composition evaluation sees the other source.
        /// </summary>
        private static int ExecuteUnifiedPlan(
            Settlement settlement,
            MobileParty garrison,
            RecruitmentPlan plan,
            int dailyLimit,
            SettlementManpowerProductionBehavior pools,
            out int professionalRecruited,
            out int prisonerRecruited,
            out GarrisonRecruitmentExecutionResult executionResult)
        {
            executionResult = GarrisonRecruitmentExecutionService
                .ExecuteDetailed(settlement, garrison, plan, dailyLimit,
                    pools, null);
            professionalRecruited = executionResult.ProfessionalRecruited;
            prisonerRecruited = executionResult.PrisonerRecruited;
            return executionResult.TotalCommitted;
        }

        private static void OnWeeklyTick()
        {
            foreach (Settlement settlement in Campaign.Current.Settlements)
            {
                Town town = settlement?.Town;

                if (settlement?.IsFortification != true ||
                    town?.GarrisonParty == null ||
                    settlement.OwnerClan == Clan.PlayerClan)
                {
                    continue;
                }

                NormalizeGarrisonNow(town);
            }
        }

        public static int NormalizeGarrisonNow(Town town)
        {
            if (town?.GarrisonParty == null)
            {
                return 0;
            }

            int dismissed = NormalizeGarrison(town.GarrisonParty);
            LogWeeklyAdjustment(town, dismissed);
            return dismissed;
        }

        /// <summary>
        /// Uses the native maximum automatic recruitment count as a daily
        /// transaction limit. CalculateBaseGarrisonChange is intentionally not
        /// used here: that value describes rebellion and issue-driven natural
        /// garrison changes, and is normally zero for an ordinary settlement.
        /// The unified model applies all financial constraints separately.
        /// </summary>
        private static int GetDailyRecruitmentLimit(Town town)
        {
            int maximumDailyRecruitment = (int)Campaign.Current.Models
                .SettlementGarrisonModel
                .GetMaximumDailyAutoRecruitmentCount(town, false)
                .ResultNumber;
            int freeSlots = GarrisonRecruitmentCapacity
                .GetHardFreeSlots(town.GarrisonParty);

            return Math.Min(
                freeSlots,
                Math.Max(0, maximumDailyRecruitment));
        }

        /// <summary>
        /// Returns the same safe, stock-aware upper bound used by the custom
        /// recruitment path without consuming manpower or prisoner progress.
        /// </summary>
        public static int GetPredictedDailyRecruitmentCount(Town town)
        {
            Settlement settlement = town?.Settlement;
            MobileParty garrison = town?.GarrisonParty;
            GarrisonRecruitFromPrisonersBehavior behavior = Campaign.Current
                ?.GetCampaignBehavior<GarrisonRecruitFromPrisonersBehavior>();
            bool professionalEnabled =
                town?.GarrisonAutoRecruitmentIsEnabled == true;
            bool prisonerEnabled = behavior
                ?.IsPrisonerRecruitmentEnabled(settlement) ?? true;
            if (settlement?.IsFortification != true || garrison == null ||
                settlement.OwnerClan == null ||
                (!professionalEnabled && !prisonerEnabled) ||
                settlement.Party.MapEvent != null ||
                settlement.Party.SiegeEvent != null)
            {
                return 0;
            }

            List<RecruitmentCandidate> candidates =
                new List<RecruitmentCandidate>();
            SettlementManpowerProductionBehavior pools = Campaign.Current
                .GetCampaignBehavior<SettlementManpowerProductionBehavior>();
            if (professionalEnabled && pools != null)
            {
                candidates.AddRange(pools.GetPredictedProfessionalOffers(
                        settlement)
                    .Where(entry => entry.Key != null && entry.Value > 0)
                    .Select(entry => new RecruitmentCandidate(
                        entry.Key,
                        entry.Value,
                        RecruitmentSource.ProfessionalProduction)));
            }

            if (prisonerEnabled)
            {
                foreach (TroopRosterElement element in
                    settlement.Party.PrisonRoster.GetTroopRoster())
                {
                    CharacterObject troop = element.Character;
                    if (troop == null || troop.IsHero || element.Number <= 0)
                    {
                        continue;
                    }

                    int conformity = Campaign.Current.Models
                        .PrisonerRecruitmentCalculationModel
                        .GetConformityNeededToRecruitPrisoner(troop);
                    int ready = conformity <= 0
                        ? element.Number
                        : Math.Min(
                            element.Number,
                            settlement.Party.PrisonRoster.GetElementXp(troop) /
                                conformity);
                    if (ready > 0)
                    {
                        candidates.Add(new RecruitmentCandidate(
                            troop,
                            ready,
                            RecruitmentSource.Prisoner,
                            new PrisonerRecruitmentOffer(conformity)));
                    }
                }
            }

            if (candidates.Count == 0)
            {
                return 0;
            }

            RecruitmentPlan plan = RecruitmentModelManager.Model.BuildPlan(
                garrison,
                candidates);
            return Math.Min(
                GetDailyRecruitmentLimit(town),
                plan.Evaluations.Sum(result => result.RecruitableCount));
        }

        /// <summary>
        /// Retains eligible military prisoners within the prison reserve and
        /// adds one day of conformity to retained targets. The retention rule
        /// is intentionally independent of army composition: legal troops of
        /// tier three or higher are kept, while lower tiers remain available
        /// to the existing economic sale policy. A
        /// settlement party has no MobileParty, so the native hourly method
        /// cannot be called safely. The same base rate, governor leadership
        /// bonus and active model threshold are applied directly to the
        /// settlement prison roster instead.
        /// </summary>
        private static List<RecruitmentCandidate>
            SelectAndPreparePrisonerCandidates(
                Settlement settlement,
                out int targetCount,
                out int readyCount,
                out int soldCount)
        {
            return PrisonerGarrisonRecruitmentService.SelectAndPrepare(
                settlement, out targetCount, out readyCount, out soldCount);
        }

        private static TextObject GetPlanLimitText(RecruitmentPlan plan)
        {
            if (plan == null)
            {
                return GameTexts.FindText(
                    "str_modifiedarmy_garrison_prisoner_no_plan");
            }

            foreach (RecruitmentEvaluationResult evaluation in
                plan.Evaluations)
            {
                if (evaluation.RecruitableCount <= 0)
                {
                    return GetLimitText(evaluation.PrimaryLimit);
                }
            }

            return GameTexts.FindText(
                "str_modifiedarmy_garrison_prisoner_plan_rejected");
        }

        /// <summary>
        /// Removes only characters that are not valid garrison soldiers.
        /// The prisoner retention policy never dismisses existing legal troops.
        /// </summary>
        private static int NormalizeGarrison(MobileParty garrison)
        {
            return PrisonerGarrisonRecruitmentService.NormalizeGarrison(
                garrison);
        }

        private static bool IsRegularGarrisonTroop(CharacterObject troop)
        {
            return PrisonerGarrisonRecruitmentService.IsRegularTroop(troop);
        }

        private static void LogWeeklyAdjustment(
            Town town,
            int dismissedCount)
        {
            if (dismissedCount <= 0 ||
                !RecruitmentLogFilter.ShouldLog(town.GarrisonParty))
            {
                return;
            }

            TextObject message = GameTexts.FindText(
                "str_modifiedarmy_garrison_weekly_adjustment");
            message.SetTextVariable("SETTLEMENT_NAME", town.Name);
            message.SetTextVariable("DISMISSED", dismissedCount);
            ModLogger.Notice(message.ToString());
        }

        private static TextObject GetLimitText(
            RecruitmentLimitReason reason)
        {
            switch (reason)
            {
                case RecruitmentLimitReason.InvalidParty:
                    return GameTexts.FindText(
                        "str_modifiedarmy_recruit_limit_invalid_party");
                case RecruitmentLimitReason.InvalidTroop:
                    return GameTexts.FindText(
                        "str_modifiedarmy_recruit_limit_invalid_troop");
                case RecruitmentLimitReason.PartySize:
                    return GameTexts.FindText(
                        "str_modifiedarmy_recruit_limit_party_size");
                case RecruitmentLimitReason.WageLimit:
                    return GameTexts.FindText(
                        "str_modifiedarmy_recruit_limit_wage");
                case RecruitmentLimitReason.RecruitmentCost:
                    return GameTexts.FindText(
                        "str_modifiedarmy_recruit_limit_cost");
                case RecruitmentLimitReason.MaintenanceFunds:
                    return GameTexts.FindText(
                        "str_modifiedarmy_recruit_limit_maintenance");
                case RecruitmentLimitReason.BanditTroopExcluded:
                    return GameTexts.FindText(
                        "str_modifiedarmy_recruit_limit_bandit");
                default:
                    return GameTexts.FindText(
                        "str_modifiedarmy_recruit_limit_none");
            }
        }

    }
}
