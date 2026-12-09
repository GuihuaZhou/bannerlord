// Financial force optimization execution. The military model supplies frozen
// deficits; this service commits only immediately legal ordinary dismissals.
// Feudal batches remain owned by FiefPartyManager and route-based transfers
// remain owned by the unified force-task workflow.
using ModifiedArmy.ForceManagement.Models;
using ModifiedArmy.ForceManagement.Contracts;
using ModifiedArmy.Models.Fief;
using ModifiedArmy.PartyManagement.Bindings;
using ModifiedArmy.ForceManagement.Behaviors;
using ModifiedArmy.PartyManagement.Finance.Contracts;
using ModifiedArmy.PartyManagement.Finance.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedArmy.ForceManagement.Services
{
    internal sealed class FinancialDismissalResult
    {
        public int Removed { get; set; }
        public int WageBefore { get; set; }
        public int WageAfter { get; set; }
        public int UnresolvedActual { get; set; }
        public int UnresolvedForecast { get; set; }
        public string ReasonCode { get; set; }
    }

    internal static class FinancialOptimizationExecutionService
    {
        /// <summary>
        /// Executes a bounded immediate dismissal only after the existing
        /// return/transfer policy proves that no safe route action is
        /// available. Each troop group is revalidated against the live fief
        /// service ledger immediately before mutation.
        /// </summary>
        internal static FinancialDismissalResult TryDismissOrdinary(
            MobileParty party)
        {
            var result = new FinancialDismissalResult
            {
                WageBefore = Math.Max(0, party?.TotalWage ?? 0),
                WageAfter = Math.Max(0, party?.TotalWage ?? 0),
                ReasonCode = "NotRequired"
            };
            if (!CanMutate(party))
            {
                result.ReasonCode = "UnsafeImmediateMutation";
                return result;
            }
            WarRestContext context = ForceManagementFacade.Current
                .WarRestPlanning.BuildContext(party,
                    ForceManagementFacade.Current.GetPartyTarget(party), false);
            if (context?.Finance?.RequiresOptimization != true)
                return result;
            WarRestDecision route = ForceManagementFacade.Current.WarRest
                .Evaluate(context);
            if (route?.IsApproved == true)
            {
                result.ReasonCode = "LosslessRouteAvailable";
                return result;
            }
            int need0 = Math.Max(0, context.Finance.RequiredActualSaving);
            int need7 = Math.Max(0, context.Finance.RequiredForecastSaving);
            if (need0 <= 0 && need7 <= 0) return result;

            FiefPartyManager manager = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>();
            if (manager == null)
            {
                result.ReasonCode = "FiefLedgerUnavailable";
                return result;
            }
            manager.ReconcilePartyFiefTroops(party);
            Dictionary<CharacterObject, int> protectedCounts = manager
                .GetServingTroopCounts(party);
            var byId = new Dictionary<string, CharacterObject>(
                StringComparer.Ordinal);
            var candidates = new List<PersonnelOptimizationCandidate>();
            foreach (TroopRosterElement element in party.MemberRoster
                .GetTroopRoster().Where(item => item.Character != null &&
                    !item.Character.IsHero && item.Number > 0))
            {
                int protectedCount = protectedCounts.TryGetValue(
                    element.Character, out int value) ? Math.Max(0, value) : 0;
                int available = Math.Max(0, element.Number - protectedCount);
                if (available <= 0) continue;
                int saving = MeasureOneTroopSaving(party, element.Character);
                if (saving <= 0) continue;
                string id = element.Character.StringId;
                byId[id] = element.Character;
                candidates.Add(new PersonnelOptimizationCandidate
                {
                    Id = id,
                    ResourceKey = party.StringId + ":" + id,
                    Kind = PersonnelOptimizationActionKind.DismissOrdinary,
                    MaximumCount = available,
                    SavingActualPerUnit = saving,
                    SavingForecastPerUnit = saving,
                    QualityLossPerUnit = FieldTroopQualityModel
                        .GetTierScore(element.Character),
                    IsLegal = true
                });
            }
            PersonnelOptimizationResult plan =
                MilitaryPersonnelOptimizationModel.Solve(
                    new PersonnelOptimizationInput
                    {
                        ActualWage = need0,
                        ForecastWage = need7,
                        ActualTarget = 0,
                        ForecastTarget = 0,
                        Candidates = candidates
                    });
            foreach (PersonnelOptimizationSelection selection in
                plan.Selections)
            {
                if (!byId.TryGetValue(selection.Candidate.Id,
                    out CharacterObject troop)) continue;
                protectedCounts = manager.GetServingTroopCounts(party);
                TroopRosterElement live = party.MemberRoster.GetTroopRoster()
                    .FirstOrDefault(item => item.Character == troop);
                int protectedCount = protectedCounts.TryGetValue(troop,
                    out int protectedValue) ? Math.Max(0, protectedValue) : 0;
                int available = Math.Max(0, live.Number - protectedCount);
                int count = Math.Min(selection.Count, available);
                if (count <= 0) continue;
                int healthy = Math.Max(0, live.Number - live.WoundedNumber);
                int wounded = Math.Max(0, count - healthy);
                party.MemberRoster.AddToCounts(troop, -count, false,
                    -wounded, 0, true, -1);
                result.Removed += count;
                int actualSaving = Math.Max(0,
                    result.WageBefore - Math.Max(0, party.TotalWage));
                if (actualSaving >= need0 && actualSaving >= need7) break;
            }
            result.WageAfter = Math.Max(0, party.TotalWage);
            int saved = Math.Max(0, result.WageBefore - result.WageAfter);
            result.UnresolvedActual = Math.Max(0, need0 - saved);
            result.UnresolvedForecast = Math.Max(0, need7 - saved);
            result.ReasonCode = result.Removed <= 0 ? "NoDismissibleOrdinary" :
                result.UnresolvedActual == 0 && result.UnresolvedForecast == 0
                    ? "ImmediateDismissalCompleted"
                    : "ImmediateDismissalPartial";
            if (result.Removed > 0)
                ClanFinancialEvaluationService.RequestMilitaryEvaluation(
                    party.ActualClan,
                    MilitaryEvaluationReason.TaskCommitted, false);
            if ((result.UnresolvedActual > 0 ||
                    result.UnresolvedForecast > 0) &&
                TryStartFormalDisband(party))
                result.ReasonCode = "FormalDisbandStarted";
            return result;
        }

        private static bool TryStartFormalDisband(MobileParty party)
        {
            Clan clan = party?.ActualClan;
            FinancialDisbandBehavior lifecycle = Campaign.Current?
                .GetCampaignBehavior<FinancialDisbandBehavior>();
            if (clan == null || lifecycle == null ||
                lifecycle.HasActiveForClan(clan)) return false;
            if (!CanStartFormalDisbandCandidate(party)) return false;
            MobileParty weakest = clan.WarPartyComponents
                .Select(item => item?.MobileParty)
                .Where(item => ManagedPartyPolicy.IsModManagedAiParty(item) &&
                    !item.IsDisbanding && CanStartFormalDisbandCandidate(item))
                .OrderBy(item => FieldTroopQualityModel
                    .EvaluateRoster(item.MemberRoster).QualityTotal)
                .ThenBy(item => item.StringId, StringComparer.Ordinal)
                .FirstOrDefault();
            if (weakest != party) return false;
            lifecycle.Approve(party);
            DisbandPartyAction.StartDisband(party);
            return true;
        }

        private static bool CanStartFormalDisbandCandidate(MobileParty party)
        {
            if (!CanMutate(party)) return false;
            Settlement current = party.CurrentSettlement;
            if (current?.IsFortification != true || current.IsUnderSiege ||
                current.OwnerClan != party.ActualClan) return false;
            bool bound = Campaign.Current?
                .GetCampaignBehavior<PartySettlementBindingBehavior>()?
                .IsBoundSettlement(party, current) == true;
            return bound && CanSettleWithoutLoss(party, current);
        }

        private static bool CanSettleWithoutLoss(MobileParty party,
            Settlement settlement)
        {
            MobileParty garrison = settlement?.Town?.GarrisonParty;
            if (garrison?.IsActive != true) return false;
            int regulars = Math.Max(0, party.MemberRoster.TotalRegulars);
            if (ModifiedArmy.Garrison.Models.GarrisonRecruitmentCapacity
                    .GetHardFreeSlots(settlement) < regulars)
                return false;
            FiefPartyManager manager = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>();
            if (manager == null || manager.GetServingDetachments(party).Any(
                item => item.SourceFief?.OwnerClan != party.ActualClan))
                return false;
            TroopRoster virtualRoster = TroopRoster.CreateDummyTroopRoster();
            virtualRoster.Add(garrison.MemberRoster);
            foreach (TroopRosterElement element in party.MemberRoster
                .GetTroopRoster().Where(item => item.Character?.IsHero != true))
                virtualRoster.AddToCounts(element.Character, element.Number,
                    false, element.WoundedNumber, 0, true, -1);
            int projected = Campaign.Current.Models.PartyWageModel
                .GetTotalWage(garrison, virtualRoster).RoundedResultNumber;
            return projected <= ModifiedArmy.PartyManagement.Finance.Models
                .ClanMilitaryManagementModel.GarrisonHardWageLimit;
        }

        private static bool CanMutate(MobileParty party) =>
            ManagedPartyPolicy.IsModManagedAiParty(party) &&
            party.IsActive && !party.IsDisbanding && party.Army == null &&
            party.MapEvent == null && party.TargetParty == null &&
            party.ShortTermTargetParty == null && !party.Party.IsStarving;

        private static int MeasureOneTroopSaving(MobileParty party,
            CharacterObject troop)
        {
            if (party?.MemberRoster == null || troop == null) return 0;
            TroopRoster virtualRoster = TroopRoster.CreateDummyTroopRoster();
            virtualRoster.Add(party.MemberRoster);
            TroopRosterElement element = virtualRoster.GetTroopRoster()
                .FirstOrDefault(item => item.Character == troop);
            if (element.Number <= 0) return 0;
            int wounded = element.WoundedNumber >= element.Number ? 1 : 0;
            virtualRoster.AddToCounts(troop, -1, false, -wounded,
                0, true, -1);
            int after = Campaign.Current.Models.PartyWageModel
                .GetTotalWage(party, virtualRoster).RoundedResultNumber;
            return Math.Max(0, party.TotalWage - after);
        }
    }
}
