// Daily clan fiscal orchestration. The finance service owns authorization/frozen B;
// this coordinator selects bounded live operations, never a global roster plan.
using ModifiedArmy.ForceManagement.Models;
using ModifiedArmy.ForceManagement.Contracts;
using ModifiedArmy.ForceManagement.Behaviors;
using ModifiedArmy.ForceManagement.Transport;
using ModifiedArmy.PartyManagement.Finance.Contracts;
using ModifiedArmy.PartyManagement.Finance.Models;
using ModifiedArmy.PartyManagement.Finance.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
namespace ModifiedArmy.ForceManagement.Services
{
    internal static class ClanFinancialOptimizationCoordinator
    {
        internal static bool CanOperate(Clan clan, MobileParty party, bool requireReady = true)
        {
            if (party?.IsActive != true || FinancialDisbandBehavior.IsNativeDisbanding(party) || party.MapEvent != null ||
                requireReady && Campaign.Current?.GetCampaignBehavior<CampaignRecoveryCoordinator>()?.IsReady != true) return false;
            if (party.IsGarrison) return party.CurrentSettlement?.OwnerClan == clan &&
                party.CurrentSettlement.Town?.GarrisonParty == party && !party.CurrentSettlement.IsUnderSiege &&
                !TransportThreatModel.HasSuperiorEnemy(party, party.Position, clan.MapFaction);
            return party.ActualClan == clan && party.LeaderHero?.Clan == clan &&
                ManagedPartyPolicy.IsModManagedAiParty(party) && !PartyForceCandidateService.IsProtected(party);
        }
        /// <summary>Reads all live payers, including protected/in-transit native disbands.</summary>
        internal static FiscalWages ReadClan(Clan clan)
        {
            var parties = clan.WarPartyComponents.Select(x => x?.MobileParty)
                .Concat(clan.Fiefs.Where(x => x?.Settlement?.OwnerClan == clan).Select(x => x.GarrisonParty))
                .Where(x => x?.IsActive == true).Distinct().ToList();
            return new FiscalWages { Actual = parties.Sum(x => Math.Max(0, x.TotalWage)),
                Forecast = parties.Sum(x => FiefWageForecastModel.GetForecastWage7(x, out _)) };
        }
        /// <summary>Global first, then independent local pressure; each batch recaptures live deficits.</summary>
        internal static void Run(Clan clan, ClanMilitaryManagementPlan plan)
        {
            if (!ClanFinancialEvaluationService.IsDailyAuthorized(clan)) return;
            var inputs = plan.Allocations.Select(x => x.Input).Where(x => x.Party != null).ToList();
            var fields = inputs.Where(x => !x.IsGarrison).ToList();
            bool disbandStarted = false;
            int target = ClanMilitaryManagementModel.SafeTarget(plan.Budget);
            Func<Tuple<int,int>> globalNeeds = () => { var w = ReadClan(clan); return Tuple.Create(Math.Max(0,w.Actual-target),Math.Max(0,w.Forecast-target)); };
            if (plan.RequiresGlobalOptimization)
            {
                // Secondary parties first. Ordinary cuts preserve 75; compare main-party cuts before native fallback.
                foreach (var input in fields.Where(x => !x.IsLeaderParty).OrderBy(x => x.IsLeaderParty).ThenBy(x => FieldTroopQualityModel.EvaluateRoster(x.Party.MemberRoster).QualityTotal)
                    .ThenBy(x => FieldTroopQualityModel.EvaluateRoster(x.Party.MemberRoster).RegularCount).ThenBy(x => x.StableId, StringComparer.Ordinal))
                    Process(clan, input.Party, globalNeeds);
                disbandStarted = CompareBeforeDisband(clan, fields, plan, globalNeeds);
                if (!disbandStarted && !fields.Any(x => x.Party.IsActive))
                    foreach (var input in inputs.Where(x => x.IsGarrison).OrderBy(x => x.IsBorder)
                        .ThenBy(x => FieldTroopQualityModel.EvaluateRoster(x.Party.MemberRoster).QualityTotal)
                        .ThenBy(x => x.EffectiveMemberCount).ThenBy(x => x.StableId, StringComparer.Ordinal)) Process(clan, input.Party, globalNeeds);
            }
            foreach (var input in plan.LocalPressureParties.Where(x => x.Party != null))
            {
                int limit = input.IsGarrison ? input.Settlement.GarrisonWagePaymentLimit : input.Party.PaymentLimit;
                int safe = ClanMilitaryManagementModel.SafeTarget(limit);
                Process(clan, input.Party, () => FiscalRosterPreview.TryRead(input.Party, out var w) ?
                    Tuple.Create(Math.Max(0,w.Actual-safe),Math.Max(0,w.Forecast-safe)) : Tuple.Create(0,0));
            }
        }
        private static bool HasFiscalTask(MobileParty party) => Campaign.Current?.GetCampaignBehavior<AiForcePlanningBehavior>()?
            .GetTaskForDiagnostics(party)?.Intent == PartyForceIntent.WarRest;

        /// <summary>Only at the disband boundary compares one batch per other party, including the leader.</summary>
        private static bool CompareBeforeDisband(Clan clan, List<PartyWageInput> fields,
            ClanMilitaryManagementPlan plan, Func<Tuple<int,int>> needs)
        {
            int attempts = fields.Sum(x => x.Party.MemberRoster.GetTroopRoster().Count) + fields.Count + 1;
            foreach (var leader in fields.Where(x => x.IsLeaderParty && CanOperate(clan,x.Party) && !HasFiscalTask(x.Party)))
            {
                var demand = needs();
                if ((demand.Item1 > 0 || demand.Item2 > 0) && TryRoute(clan,leader.Party,demand.Item1,demand.Item2)) return false;
            }
            while (attempts-- > 0)
            {
                var need = needs();
                if (need.Item1 == 0 && need.Item2 == 0) return false;
                FiscalPersonnelBatch cut = null;
                foreach (var input in fields.Where(x => CanOperate(clan,x.Party) && !HasFiscalTask(x.Party)))
                {
                    var next = FiscalRosterPreview.OrderedOrdinary(input.Party)
                        .Select(x => FiscalRosterPreview.Ordinary(input.Party,x.Character,int.MaxValue,need.Item1,need.Item2)).FirstOrDefault(x=>x!=null);
                    if (next == null) continue;
                    int score = cut == null ? -1 : FinancialPersonnelPolicy.CompareLoss(next.QualityLoss,next.Benefit(need.Item1,need.Item2),cut.QualityLoss,cut.Benefit(need.Item1,need.Item2));
                    if (score < 0 || score == 0 && cut.Party.LeaderHero == clan.Leader && next.Party.LeaderHero != clan.Leader) cut=next;
                }
                int effectiveFields = fields.Count(x => x.Party.IsActive && FieldTroopQualityModel.EvaluateRoster(x.Party.MemberRoster).RegularCount >= 75);
                Func<PartyWageInput,int> lastEffective = x => effectiveFields == 1 && FieldTroopQualityModel.EvaluateRoster(x.Party.MemberRoster).RegularCount >= 75 ? 1 : 0;
                var disbands = fields.Where(x => CanOperate(clan,x.Party) && x.Party.TotalWage>0 && !HasFiscalTask(x.Party))
                    .Where(x => FieldTroopQualityModel.EvaluateRoster(x.Party.MemberRoster).RegularCount <= FinancialPersonnelPolicy.MinimumFieldRegulars ||
                        !FiscalRosterPreview.OrderedOrdinary(x.Party).Any(row => FiscalRosterPreview.Ordinary(x.Party,row.Character,int.MaxValue,need.Item1,need.Item2) != null))
                    .OrderBy(lastEffective).ThenBy(x=>x.IsLeaderParty).ThenBy(x=>FieldTroopQualityModel.EvaluateRoster(x.Party.MemberRoster).QualityTotal)
                    .ThenBy(x=>x.StableId,StringComparer.Ordinal).ToList();
                PartyWageInput known = null;
                long knownBenefit = 0, knownLoss = 0;
                if (ReadClan(clan).Actual > plan.Budget)
                    foreach (var item in disbands)
                    {
                        if (lastEffective(item) > lastEffective(disbands[0])) continue;
                        var current = item.Party.CurrentSettlement;
                        // Native target selection explicitly retains a current same-faction fortification.
                        // A different clan pays its receiving garrison; source-clan saving is then known.
                        // Same-clan recruitment/service acceptance has no pure authoritative preview: keep unknown.
                        if (current?.IsFortification != true || current.IsUnderSiege || current.MapFaction != clan.MapFaction || current.OwnerClan == clan) continue;
                        if (!FiscalRosterPreview.TryRead(item.Party,out var wage)) continue;
                        long benefit=FinancialPersonnelPolicy.EffectiveSaving(need.Item1,need.Item2,wage.Actual,wage.Forecast);
                        long loss=FieldTroopQualityModel.EvaluateRoster(item.Party.MemberRoster).QualityTotal;
                        if (benefit>0 && (known==null || FinancialPersonnelPolicy.CompareLoss(loss,benefit,knownLoss,knownBenefit)<0))
                        { known=item; knownBenefit=benefit; knownLoss=loss; }
                    }
                if (cut != null && (known==null || FinancialPersonnelPolicy.CompareLoss(cut.QualityLoss,
                    cut.Benefit(need.Item1,need.Item2),knownLoss,knownBenefit)<=0))
                {
                    if (!FinancialOptimizationExecutionService.Commit(clan,cut,need.Item1,need.Item2)) return false;
                    continue;
                }
                if (ReadClan(clan).Actual <= plan.Budget) return false;
                var selected=known ?? disbands.FirstOrDefault();
                if (selected==null) return false;
                return FinancialOptimizationExecutionService.StartDisband(clan,selected.Party,ReadClan(clan).Actual,plan.Budget);
            }
            return false;
        }
        /// <summary>One party at a time, finite troop groups; no-progress candidates are never retried today.</summary>
        private static void Process(Clan clan, MobileParty party, Func<Tuple<int,int>> needs)
        {
            if (!CanOperate(clan, party) || HasFiscalTask(party)) return;
            var need = needs();
            if (need.Item1 <= 0 && need.Item2 <= 0) return;
            if (!party.IsGarrison && TryRoute(clan, party, need.Item1, need.Item2)) return;
            foreach (var troop in FiscalRosterPreview.OrderedOrdinary(party).Select(x => x.Character).ToList())
            {
                need = needs(); if (need.Item1 <= 0 && need.Item2 <= 0) break;
                if (!CanOperate(clan, party)) break;
                var batch = FiscalRosterPreview.Ordinary(party, troop, int.MaxValue, need.Item1, need.Item2);
                if (batch != null && !FinancialOptimizationExecutionService.Commit(clan,batch,need.Item1,need.Item2)) break;
            }
        }
        private static bool TryRoute(Clan clan, MobileParty party, int need0, int need7)
        {
            var context = ForceManagementFacade.Current.WarRestPlanning.BuildContext(party,
                ForceManagementFacade.Current.GetPartyTarget(party), false);
            context.Finance.RequiredActualSaving = need0; context.Finance.RequiredForecastSaving = need7;
            context.Finance.RequiresOptimization = true;
            var decision = ForceManagementFacade.Current.WarRest.Evaluate(context);
            return decision.IsApproved && Campaign.Current.GetCampaignBehavior<AiForcePlanningBehavior>()?
                .TryRegisterApprovedFinancialTask(party, decision) == true;
        }
    }
}
