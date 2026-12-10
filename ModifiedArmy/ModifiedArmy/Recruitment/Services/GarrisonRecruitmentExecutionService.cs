// Executes approved garrison recruitment candidates. Population affordability,
// roster capacity, and clan finance are validated before each small commit.
// Once a source or roster mutation succeeds it is retained and reported.
using System;
using ModifiedArmy.Garrison.Models;
using ModifiedArmy.Recruitment.Finance;
using ModifiedArmy.Recruitment.Models;
using ModifiedArmy.Recruitment.Pools.Behaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using System.Globalization;
using ModifiedArmy.Tool;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TaleWorlds.CampaignSystem;

namespace ModifiedArmy.Recruitment.Services
{
    /// <summary>
    /// Executes one shared daily plan across professional and prisoner sources.
    /// The behavior owns scheduling/logging; this service owns quota and finance
    /// commits so each approved result is charged exactly once.
    /// </summary>
    internal static class GarrisonRecruitmentExecutionService
    {
        public static int Execute(
            Settlement settlement,
            MobileParty garrison,
            RecruitmentPlan plan,
            int dailyLimit,
            SettlementManpowerProductionBehavior pools,
            out int professionalRecruited,
            out int prisonerRecruited)
        {
            GarrisonRecruitmentExecutionResult result = ExecuteDetailed(
                settlement, garrison, plan, dailyLimit, pools, null);
            professionalRecruited = result.ProfessionalRecruited;
            prisonerRecruited = result.PrisonerRecruited;
            return result.TotalCommitted;
        }

        internal static GarrisonRecruitmentExecutionResult ExecuteDetailed(
            Settlement settlement,
            MobileParty garrison,
            RecruitmentPlan plan,
            int dailyLimit,
            SettlementManpowerProductionBehavior pools,
            string operationId)
        {
            var result = new GarrisonRecruitmentExecutionResult
            {
                OperationId = operationId ??
                    ((settlement?.StringId ?? "unknown") + ":" +
                    DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture))
            };
            int recruited = 0;
            int reservedReturningMembers = GarrisonRecruitmentCapacity
                .GetActiveSupplyEscortCount(settlement);
            if (plan?.Evaluations == null)
            {
                result.FailureReason = "NoAuthorizedPlan";
                return result;
            }
            foreach (RecruitmentEvaluationResult evaluation in plan.Evaluations)
            {
                if (evaluation.RecruitableCount <= 0) continue;
                result.CurrentSource = evaluation.Source;
                var outcome = result.ForSource(evaluation.Source);
                outcome.Approved += evaluation.RecruitableCount;
                result.ModelApproved += Math.Max(0,
                    evaluation.RecruitableCount);
                int quotaRemaining = Math.Max(0, dailyLimit - recruited);
                int hardFree = GarrisonRecruitmentCapacity.GetHardFreeSlots(
                    garrison, reservedReturningMembers);
                int softFree = GarrisonRecruitmentCapacity
                    .GetSoftRecruitmentFreeSlots(
                        garrison, reservedReturningMembers);
                int count = Math.Min(evaluation.RecruitableCount,
                    quotaRemaining);
                count = Math.Min(count, hardFree);
                count = Math.Min(count, softFree);
                if (count <= 0 || evaluation.Troop == null)
                {
                    result.Reject(evaluation.Troop == null
                        ? "CandidateValidation" : hardFree <= 0
                        ? "HardCapacity" : softFree <= 0
                        ? "SoftCapacity" : quotaRemaining <= 0
                        ? "DailyQuota" : "ModelApproval",
                        evaluation.Troop == null ? "InvalidTroop" :
                        hardFree <= 0 ? "HardCapacityInsufficient" :
                        softFree <= 0 ? "SoftCapacityInsufficient" :
                        quotaRemaining <= 0 ? "DailyQuotaExhausted" :
                        "ModelApprovedZero");
                    continue;
                }

                if (evaluation.Source ==
                    RecruitmentSource.ProfessionalProduction)
                {
                    int requested = count;
                    count = Math.Min(count,
                        pools.GetMaxAffordableProfessionalCount(
                            settlement, evaluation.Troop, count,
                            out ProfessionalAffordabilityDiagnostic affordability));
                    if (count <= 0)
                    {
                        result.Reject("PopulationAffordability",
                            affordability.ReasonCode);
                        if (ModifiedArmy.Recruitment.Diagnostics.RecruitmentLogFilter
                            .ShouldLog(settlement?.OwnerClan))
                            ModLogger.FileDebug(string.Format(
                                "Professional recruitment capacity rejected: " +
                                "path=ProfessionalOffer, dayIndex={0}, " +
                                "settlement={1}, id={2}, troop={3}, tier={4}, " +
                                "sourceOfferCount={5}, modelApproved={6}, " +
                                "dailyQuotaRemaining={7}, hardFree={8}, " +
                                "softFree={9}, reservedEscorts={10}, " +
                                "requestedBeforePopulation={11}, hearthBefore={12:F2}, " +
                                "reserveHearth={13:F2}, availableHearth={14:F2}, " +
                                "hearthCostPerTroop={15:F2}, affordableCount={16}, " +
                                "firstFailedStage=PopulationAffordability, reasonCode={17}.",
                                (int)CampaignTime.Now.ToDays,
                                settlement?.Name, settlement?.StringId,
                                evaluation.Troop.Name, evaluation.Troop.Tier,
                                evaluation.RequestedCount,
                                evaluation.RecruitableCount, quotaRemaining,
                                hardFree, softFree, reservedReturningMembers,
                                requested, affordability.HearthBefore,
                                affordability.ReserveHearth,
                                affordability.EffectiveCapacityBefore,
                                affordability.HearthCostPerTroop,
                                affordability.AffordableCount,
                                affordability.ReasonCode));
                        continue;
                    }
                }

                result.AttemptedCandidates++;
                outcome.Attempted += count;
                int rosterBefore = garrison.MemberRoster.GetTroopCount(evaluation.Troop);
                int wageBefore = System.Math.Max(0, garrison.TotalWage);
                try
                {
                    if (evaluation.Source == RecruitmentSource.ProfessionalProduction)
                    {
                        if (!ProfessionalRecruitmentService.TryCommit(
                            settlement, garrison, evaluation.Troop, count, pools,
                            out _, out string commitReason))
                        {
                            result.Reject("SourceCommit", commitReason);
                            count = Math.Min(count, System.Math.Max(0,
                                garrison.MemberRoster.GetTroopCount(evaluation.Troop) - rosterBefore));
                            if (count <= 0) continue;
                        }
                    }
                    else if (evaluation.Source == RecruitmentSource.Prisoner)
                    {
                        if (!PrisonerGarrisonRecruitmentService.TryCommit(
                            settlement, garrison, evaluation, count,
                            out int committed, out _, out string commitReason))
                        {
                            result.Reject("SourceCommit", commitReason);
                            if (committed <= 0) continue;
                        }
                        count = committed;
                    }
                    else { result.Reject("SourceCommit", "UnsupportedSource"); continue; }
                }
                catch (Exception exception)
                {
                    result.Reject("SourceCommit", "SourceCommitFailed");
                    TextObject sourceFailure = GameTexts.FindText(
                        "str_modifiedarmy_garrison_order_source_failure");
                    sourceFailure.SetTextVariable("OPERATION_ID", result.OperationId);
                    sourceFailure.SetTextVariable("SETTLEMENT_ID", settlement.StringId ?? "");
                    sourceFailure.SetTextVariable("TROOP_ID", evaluation.Troop.StringId ?? "");
                    sourceFailure.SetTextVariable("COUNT", count);
                    sourceFailure.SetTextVariable("ERROR", exception.ToString());
                    if (ModifiedArmy.Recruitment.Diagnostics.RecruitmentLogFilter.ShouldLog(settlement?.OwnerClan))
                        ModLogger.Error(sourceFailure.ToString());
                    count = Math.Min(count, System.Math.Max(0,
                        garrison.MemberRoster.GetTroopCount(evaluation.Troop) - rosterBefore));
                    if (count <= 0) continue;
                }

                result.OfferConsumed = true;
                result.RosterChanged = true;
                try
                {
                    settlement.OwnerClan.AutoRecruitmentExpenses +=
                        evaluation.UnitRecruitmentCost * count;
                    result.ExpenseCharged = true;
                    ClanRecruitmentBudgetManager.CommitRecruitment(
                        garrison, count, evaluation.UnitRecruitmentCost,
                        System.Math.Max(0, garrison.TotalWage - wageBefore) / (float)count);
                    result.BudgetCommitted = true;
                }
                catch (Exception exception)
                {
                    result.Reject("FinanceCommit", "FinanceCommitFailed");
                    TextObject financeFailure = GameTexts.FindText(
                        "str_modifiedarmy_garrison_order_finance_failure");
                    financeFailure.SetTextVariable("OPERATION_ID", result.OperationId);
                    financeFailure.SetTextVariable("SETTLEMENT_ID", settlement.StringId ?? "");
                    financeFailure.SetTextVariable("TROOP_ID", evaluation.Troop.StringId ?? "");
                    financeFailure.SetTextVariable("COUNT", count);
                    financeFailure.SetTextVariable("ROLLBACK", GameTexts.FindText(
                        "str_modifiedarmy_common_no"));
                    financeFailure.SetTextVariable("ERROR", exception.ToString());
                    financeFailure.SetTextVariable("ROLLBACK_ERROR",
                        "DisabledByForwardOnlyPolicy");
                    if (ModifiedArmy.Recruitment.Diagnostics.RecruitmentLogFilter.ShouldLog(settlement?.OwnerClan))
                        ModLogger.Error(financeFailure.ToString());
                }

                if (evaluation.Source == RecruitmentSource.ProfessionalProduction)
                    result.ProfessionalRecruited += count;
                else
                    result.PrisonerRecruited += count;
                recruited += count;
                outcome.Committed += count;
            }
            return result;
        }
    }
}
