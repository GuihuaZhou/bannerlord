// Coordinated clan fiscal and military evaluation. It freezes native finance
// first, plans limits without writes, then delegates the only approved writes.
using ModifiedArmy.ForceManagement.Services;
using ModifiedArmy.Garrison.Models;
using ModifiedArmy.PartyManagement.Finance.Contracts;
using ModifiedArmy.PartyManagement.Finance.Diagnostics;
using ModifiedArmy.PartyManagement.Finance.Models;
using ModifiedArmy.Recruitment.Diagnostics;
using ModifiedArmy.Recruitment.Finance;
using ModifiedArmy.Tool;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ModifiedArmy.PartyManagement.Finance.Services
{
    internal static class ClanFinancialEvaluationService
    {
        private sealed class RuntimeState
        {
            public ClanFiscalSnapshot Fiscal;
            public ClanMilitaryManagementPlan Military;
            public int Revision;
            public int GrowthDay = int.MinValue;
            public readonly HashSet<string> GrownParties = new HashSet<string>();
            public bool InProgress;
            public bool Pending;
        }

        private static readonly Dictionary<Clan, RuntimeState> States =
            new Dictionary<Clan, RuntimeState>();
        private static Dictionary<string, int> GrowthLedger =
            new Dictionary<string, int>();

        public static void ResetRuntimeState()
        {
            States.Clear();
            GrowthLedger = new Dictionary<string, int>();
            MilitaryWageAllocationService.ResetRuntimeState();
        }

        internal static void AttachGrowthLedger(Dictionary<string, int> ledger)
        {
            GrowthLedger = ledger ?? new Dictionary<string, int>();
        }

        public static bool IsManagedClan(Clan clan) =>
            ManagedPartyPolicy.IsEnabled() && clan != null &&
            clan != Clan.PlayerClan && !clan.IsMinorFaction &&
            !clan.IsEliminated && clan.MapFaction != null &&
            (clan.IsRebelClan || clan.MapFaction.IsKingdomFaction);

        public static ClanMilitaryManagementPlan EvaluateClan(Clan clan,
            MilitaryEvaluationReason reason, bool refreshFiscal = true,
            bool allowDailyGrowth = false)
        {
            if (!IsManagedClan(clan)) return null;
            RuntimeState state = GetState(clan);
            if (state.InProgress)
            {
                state.Pending = true;
                return state.Military;
            }
            state.InProgress = true;
            try
            {
                int day = Campaign.Current == null ? 0 :
                    (int)Math.Floor(CampaignTime.Now.ToDays);
                if (state.GrowthDay != day)
                {
                    state.GrowthDay = day;
                    state.GrownParties.Clear();
                    foreach (var entry in GrowthLedger.Where(item =>
                        item.Value == day)) state.GrownParties.Add(entry.Key);
                }
                List<PartyWageInput> inputs = CaptureInputs(clan);
                int actual = inputs.Sum(item => item.ActualWage);
                if (refreshFiscal || state.Fiscal?.IsValid != true)
                    state.Fiscal = ClanFiscalModel.TryEvaluate(clan, actual,
                        ++state.Revision);
                if (state.Fiscal?.IsValid != true)
                {
                    LogInvalid(clan, state.Fiscal);
                    return null;
                }
                ClanMilitaryManagementPlan plan = ClanMilitaryManagementModel.Plan(
                    inputs, state.Fiscal,
                    MilitaryWageAllocationService.GetReserved(clan),
                    state.GrownParties, allowDailyGrowth);
                MilitaryWageAllocationService.Apply(plan);
                foreach (WageLimitAllocation allocation in plan.Allocations)
                    if (allocation.UsedDailyGrowth)
                    {
                        state.GrownParties.Add(allocation.Input.StableId);
                        GrowthLedger[allocation.Input.StableId] = day;
                    }
                state.Military = plan;
                ClanRecruitmentBudgetSnapshot budget =
                    ClanRecruitmentBudgetManager.ApplyFiscalSnapshot(clan,
                        state.Fiscal, plan.ActualWage);
                ClanMilitaryFinanceDiagnostics.LogDailySummary(clan,
                    state.Fiscal, plan, budget, reason);
                ClanMilitaryFinanceDiagnostics.LogAllocationChanges(
                    clan, plan);
                LogGateTransition(clan, plan, budget);
                LogOptimizationTransition(clan, plan);
                return plan;
            }
            finally
            {
                state.InProgress = false;
                state.Pending = false;
            }
        }

        public static int GetUnallocatedWageBudget(Clan clan)
        {
            ClanMilitaryManagementPlan plan = EvaluateClan(clan,
                MilitaryEvaluationReason.PartyCreated, true, false);
            if (plan == null) return 0;
            return Math.Max(0, plan.Budget -
                plan.Allocations.Sum(item => item.ApprovedLimit) -
                MilitaryWageAllocationService.GetReserved(clan));
        }

        internal static ClanMilitaryManagementPlan GetCurrentPlan(Clan clan) =>
            EvaluateClan(clan, MilitaryEvaluationReason.RosterChanged,
                false, false);

        public static bool IsRecruitmentBlocked(MobileParty party)
        {
            Clan clan = ClanRecruitmentBudgetManager.GetSupportingClan(party);
            if (!IsManagedClan(clan) || party == null) return false;
            ClanMilitaryManagementPlan plan = EvaluateClan(clan,
                MilitaryEvaluationReason.RosterChanged, false, false);
            if (plan == null) return true;
            if (10L * Math.Max(0, party.TotalWage) >
                9L * Math.Max(0, party.PaymentLimit)) return true;
            return plan.RequiresGlobalOptimization ||
                plan.LocalPressureParties.Any(item => item.Party == party);
        }

        private static RuntimeState GetState(Clan clan)
        {
            if (!States.TryGetValue(clan, out RuntimeState state))
            {
                state = new RuntimeState();
                States.Add(clan, state);
            }
            return state;
        }

        private static List<PartyWageInput> CaptureInputs(Clan clan)
        {
            var result = new List<PartyWageInput>();
            var seen = new HashSet<MobileParty>();
            foreach (WarPartyComponent component in clan.WarPartyComponents)
            {
                MobileParty party = component?.MobileParty;
                if (party == null || !party.IsActive || !seen.Add(party)) continue;
                result.Add(CreateFieldInput(clan, party));
            }
            foreach (Town town in clan.Fiefs)
            {
                MobileParty party = town?.GarrisonParty;
                if (town?.Settlement == null) continue;
                if (party != null && !seen.Add(party)) continue;
                result.Add(CreateGarrisonInput(town, party));
            }
            return result;
        }

        private static PartyWageInput CreateFieldInput(Clan clan,
            MobileParty party) => new PartyWageInput
        {
            Party = party,
            IsLeaderParty = party.LeaderHero == clan.Leader,
            IsDisbanding = party.IsDisbanding,
            ActualWage = Math.Max(0, party.TotalWage),
            ForecastWage7 = FiefWageForecastModel.GetForecastWage7(party, out _),
            ExistingLimit = party.PaymentLimit,
            HardWageLimit = ClanMilitaryManagementModel.FieldHardWageLimit,
            EffectiveMemberCount = party.Party.NumberOfAllMembers,
            HardPartySize = party.Party.PartySizeLimit,
            InitializationRequired = party.PaymentLimit < 0 ||
                party.PaymentLimit > ClanMilitaryManagementModel.FieldHardWageLimit
        };

        private static PartyWageInput CreateGarrisonInput(Town town,
            MobileParty party) => new PartyWageInput
        {
            Party = party,
            Settlement = town.Settlement,
            IsGarrison = true,
            IsBorder = GarrisonTransferPolicyModel
                .IsEnemyBorderFortification(town.Settlement),
            ActualWage = Math.Max(0, party?.TotalWage ?? 0),
            ForecastWage7 = party == null ? 0 :
                FiefWageForecastModel.GetForecastWage7(party, out _),
            ExistingLimit = town.Settlement.GarrisonWagePaymentLimit,
            HardWageLimit = ClanMilitaryManagementModel.GarrisonHardWageLimit,
            EffectiveMemberCount = party == null ? 0 :
                GarrisonRecruitmentCapacity.GetEffectiveMemberCount(party),
            HardPartySize = party?.Party.PartySizeLimit ?? Math.Max(0,
                Campaign.Current.Models.PartySizeLimitModel
                    .CalculateGarrisonPartySizeLimit(town.Settlement)
                    .RoundedResultNumber),
            InitializationRequired = town.Settlement.GarrisonWagePaymentLimit < 0 ||
                town.Settlement.GarrisonWagePaymentLimit >
                    ClanMilitaryManagementModel.GarrisonHardWageLimit
        };

        private static void LogGateTransition(Clan clan,
            ClanMilitaryManagementPlan plan, ClanRecruitmentBudgetSnapshot budget)
        {
            if (!RecruitmentLogFilter.ShouldLog(clan)) return;
            string value = plan.RecruitmentBudgetClosed ? "Closed" : "Open";
            if (!DiagnosticState.Changed("military-budget:" + clan.StringId,
                value, false)) return;
            TextObject text = GameTexts.FindText(plan.RecruitmentBudgetClosed
                ? "str_modifiedarmy_recruitment_budget_closed"
                : "str_modifiedarmy_recruitment_budget_reopened");
            text.SetTextVariable("CLAN_NAME",
                PartyLogFormatter.GetClanDisplayName(clan));
            text.SetTextVariable("ACTUAL_WAGE", plan.ActualWage);
            text.SetTextVariable("WAGE_BUDGET", plan.Budget);
            text.SetTextVariable("REMAINING_BUDGET",
                budget.RemainingPurchaseBudget.ToString("F0"));
            ModLogger.Info(text.ToString());
        }

        private static void LogOptimizationTransition(Clan clan,
            ClanMilitaryManagementPlan plan)
        {
            if (!RecruitmentLogFilter.ShouldLog(clan)) return;
            string value = plan.RequiresGlobalOptimization ? "Global" :
                plan.RequiresLocalOptimization ? "Local" : "None";
            if (!DiagnosticState.Changed("military-pressure:" + clan.StringId,
                value, false)) return;
            TextObject text = GameTexts.FindText(value == "None"
                ? "str_modifiedarmy_military_optimization_recovered"
                : "str_modifiedarmy_military_optimization_triggered");
            text.SetTextVariable("CLAN_NAME",
                PartyLogFormatter.GetClanDisplayName(clan));
            text.SetTextVariable("SCOPE", value);
            text.SetTextVariable("ACTUAL_WAGE", plan.ActualWage);
            text.SetTextVariable("FORECAST_WAGE", plan.ForecastWage7);
            text.SetTextVariable("WAGE_BUDGET", plan.Budget);
            text.SetTextVariable("ACTUAL_TARGET", plan.Budget * 9 / 10);
            text.SetTextVariable("FORECAST_TARGET", plan.Budget * 9 / 10);
            if (value == "None") ModLogger.FileInfo(text.ToString());
            else ModLogger.Notice(text.ToString());
        }

        private static void LogInvalid(Clan clan, ClanFiscalSnapshot fiscal)
        {
            if (!RecruitmentLogFilter.ShouldLog(clan)) return;
            string reason = fiscal?.ReasonCode ?? "MissingSnapshot";
            if (!DiagnosticState.Changed("fiscal-invalid:" + clan.StringId,
                reason, false)) return;
            TextObject text = GameTexts.FindText(
                "str_modifiedarmy_fiscal_snapshot_invalid");
            text.SetTextVariable("CLAN_NAME",
                PartyLogFormatter.GetClanDisplayName(clan));
            text.SetTextVariable("REASON", reason);
            ModLogger.Error(text.ToString());
        }
    }
}
