// Clan military wage allocation policy. It is deterministic and side-effect
// free; it plans limits and pressure signals from one frozen fiscal snapshot.
using ModifiedArmy.PartyManagement.Finance.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ModifiedArmy.PartyManagement.Finance.Models
{
    public static class ClanMilitaryManagementModel
    {
        public const int FieldHardWageLimit = 6000;
        public const int GarrisonHardWageLimit = 4000;
        public const int NewPartyInitialWageLimit = 3000;
        public const int ZeroLimitStartup = 300;

        public static ClanMilitaryManagementPlan Plan(
            IReadOnlyList<PartyWageInput> inputs,
            ClanFiscalSnapshot fiscal,
            int pendingCreationReservations,
            ISet<string> partiesAlreadyGrownToday,
            bool allowDailyGrowth)
        {
            inputs = inputs ?? Array.Empty<PartyWageInput>();
            var allocations = new List<WageLimitAllocation>();
            int actual = inputs.Sum(item => Math.Max(0, item.ActualWage));
            int forecast = inputs.Sum(item => Math.Max(0, item.ForecastWage7));
            var result = new ClanMilitaryManagementPlan
            {
                Clan = fiscal?.Clan,
                ActualWage = actual,
                ForecastWage7 = forecast,
                Budget = fiscal?.MilitaryWageBudget ?? 0,
                PendingCreationReservations =
                    Math.Max(0, pendingCreationReservations),
                RecruitmentBudgetClosed = fiscal?.IsValid == true &&
                    5L * actual > 4L * fiscal.MilitaryWageBudget,
                ReasonCode = fiscal?.IsValid == true ? "Evaluated" :
                    fiscal?.ReasonCode ?? "FiscalSnapshotUnavailable"
            };
            if (fiscal?.IsValid != true)
            {
                result.Allocations = Array.Empty<WageLimitAllocation>();
                return result;
            }

            int distributable = Math.Max(0,
                fiscal.MilitaryWageBudget - Math.Max(0,
                    pendingCreationReservations));
            foreach (PartyWageInput input in inputs.OrderBy(StableOrder))
            {
                int hard = Math.Max(0, input.HardWageLimit);
                int existing = Clamp(input.ExistingLimit, 0, hard);
                int desired = input.InitializationRequired
                    ? Math.Min(hard, CeilTenPercent(input.ActualWage))
                    : existing;
                if (input.IsFull)
                    desired = Math.Min(desired,
                        Math.Min(hard, CeilTenPercent(input.ActualWage)));
                allocations.Add(new WageLimitAllocation
                {
                    Input = input,
                    PreviousLimit = input.ExistingLimit,
                    ApprovedLimit = Math.Max(0, desired)
                });
            }

            // Reclaim only idle allocation. Never lower a party below its
            // actual wage merely to make the arithmetic appear balanced.
            int allocated = allocations.Sum(item => item.ApprovedLimit);
            if (allocated > distributable)
            {
                foreach (WageLimitAllocation item in allocations
                    .OrderBy(ReclaimOrder).ThenBy(item => item.Input.StableId,
                        StringComparer.Ordinal))
                {
                    int floor = Math.Min(item.Input.HardWageLimit,
                        Math.Max(0, item.Input.ActualWage));
                    int reclaim = Math.Min(item.ApprovedLimit - floor,
                        allocated - distributable);
                    if (reclaim <= 0) continue;
                    item.ApprovedLimit -= reclaim;
                    allocated -= reclaim;
                    if (allocated <= distributable) break;
                }
            }

            // Resolve current/forecast local mismatches from genuinely
            // unallocated capacity before permitting ordinary daily growth.
            foreach (WageLimitAllocation receiver in allocations
                .OrderBy(PriorityOrder).ThenBy(item => item.Input.StableId,
                    StringComparer.Ordinal))
            {
                int receiverNeed = Math.Max(receiver.Input.ActualWage,
                    receiver.Input.ForecastWage7) - receiver.ApprovedLimit;
                receiverNeed = Math.Min(Math.Max(0, receiverNeed),
                    receiver.Input.HardWageLimit - receiver.ApprovedLimit);
                if (receiverNeed <= 0) continue;
                foreach (WageLimitAllocation donor in allocations
                    .Where(item => item != receiver)
                    .OrderBy(ReclaimOrder)
                    .ThenBy(item => item.Input.StableId,
                        StringComparer.Ordinal))
                {
                    int donorFloor = Math.Max(donor.Input.ActualWage,
                        donor.Input.ForecastWage7);
                    int transferable = Math.Max(0,
                        donor.ApprovedLimit - donorFloor);
                    int moved = Math.Min(receiverNeed, transferable);
                    if (moved <= 0) continue;
                    donor.ApprovedLimit -= moved;
                    receiver.ApprovedLimit += moved;
                    receiverNeed -= moved;
                    if (receiverNeed <= 0) break;
                }
            }
            int remaining = Math.Max(0, distributable - allocated);
            foreach (WageLimitAllocation item in allocations
                .OrderBy(PriorityOrder).ThenBy(item => item.Input.StableId,
                    StringComparer.Ordinal))
            {
                int need = Math.Max(item.Input.ActualWage,
                    item.Input.ForecastWage7) - item.ApprovedLimit;
                int grant = Math.Min(Math.Max(0, need), Math.Min(remaining,
                    item.Input.HardWageLimit - item.ApprovedLimit));
                item.ApprovedLimit += grant;
                remaining -= grant;
            }

            if (allowDailyGrowth && remaining > 0)
            {
                var demands = allocations
                    .Where(item => !item.Input.IsFull &&
                        !item.Input.IsDisbanding &&
                        !(partiesAlreadyGrownToday?.Contains(
                            item.Input.StableId) ?? false))
                    .Select(item => new GrowthDemand
                    {
                        Allocation = item,
                        Demand = GetGrowthDemand(item),
                        Weight = item.Input.IsLeaderParty ||
                            item.Input.IsGarrison && item.Input.IsBorder ? 3 : 2
                    }).Where(item => item.Demand > 0)
                    .OrderBy(item => PriorityOrder(item.Allocation))
                    .ThenBy(item => item.Allocation.Input.StableId,
                        StringComparer.Ordinal).ToList();
                while (remaining > 0 && demands.Any(item => item.Demand > 0))
                {
                    int totalWeight = demands.Where(item => item.Demand > 0)
                        .Sum(item => item.Weight);
                    bool progressed = false;
                    foreach (GrowthDemand demand in demands.Where(item =>
                        item.Demand > 0))
                    {
                        int share = Math.Max(1,
                            remaining * demand.Weight / totalWeight);
                        int grant = Math.Min(demand.Demand,
                            Math.Min(remaining, share));
                        if (grant <= 0) continue;
                        demand.Allocation.ApprovedLimit += grant;
                        demand.Allocation.UsedDailyGrowth = true;
                        demand.Demand -= grant;
                        remaining -= grant;
                        progressed = true;
                        if (remaining <= 0) break;
                    }
                    if (!progressed) break;
                }
            }

            var local = allocations.Where(item =>
                item.Input.ActualWage > item.ApprovedLimit ||
                item.Input.ForecastWage7 > item.ApprovedLimit).Select(item =>
                    item.Input).ToList();
            result.RequiresGlobalOptimization = actual > result.Budget ||
                forecast > result.Budget;
            result.RequiresLocalOptimization = !result.RequiresGlobalOptimization &&
                local.Count > 0;
            int safe = result.Budget * 9 / 10;
            result.RequiredActualSaving = result.RequiresGlobalOptimization ?
                Math.Max(0, actual - safe) : 0;
            result.RequiredForecastSaving = result.RequiresGlobalOptimization ?
                Math.Max(0, forecast - safe) : 0;
            result.LocalPressureParties = local;
            result.Allocations = allocations;
            return result;
        }

        private static int CeilTenPercent(int value) =>
            value <= 0 ? 0 : (int)Math.Min(int.MaxValue,
                ((long)value * 11L + 9L) / 10L);
        private static int Clamp(int value, int min, int max) =>
            Math.Max(min, Math.Min(max, value));
        private static int StableOrder(PartyWageInput item) =>
            item.IsGarrison ? 0 : 1;
        private static int PriorityOrder(WageLimitAllocation item) =>
            item.Input.IsLeaderParty || item.Input.IsGarrison ? 0 : 1;
        private static int ReclaimOrder(WageLimitAllocation item) =>
            item.Input.IsFull ? 0 :
            item.Input.IsLeaderParty || item.Input.IsGarrison ? 2 : 1;

        private sealed class GrowthDemand
        {
            public WageLimitAllocation Allocation { get; set; }
            public int Demand { get; set; }
            public int Weight { get; set; }
        }

        private static int GetGrowthDemand(WageLimitAllocation item)
        {
            bool startup = item.ApprovedLimit == 0 &&
                item.Input.ActualWage == 0;
            bool pressure = 5L * item.Input.ActualWage >
                4L * item.ApprovedLimit;
            if (!startup && !pressure) return 0;
            int target = startup ? ZeroLimitStartup :
                CeilTenPercent(item.ApprovedLimit);
            target = Math.Min(item.Input.HardWageLimit, target);
            return Math.Max(0, target - item.ApprovedLimit);
        }
    }
}
