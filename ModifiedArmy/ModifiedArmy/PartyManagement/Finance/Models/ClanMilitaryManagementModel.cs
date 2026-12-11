// Clan wage policy: plans limits only; MilitaryWageAllocationService owns writes.
// Existing initialized limits survive reload; pressure uses independent W0/W7.
using ModifiedArmy.PartyManagement.Finance.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;
namespace ModifiedArmy.PartyManagement.Finance.Models
{
    public static class ClanMilitaryManagementModel
    {
        public const int FieldHardWageLimit = 6000;
        public const int GarrisonHardWageLimit = 3000;
        public const int NewPartyInitialWageLimit = 3000;
        public const int ZeroLimitStartup = 500;
        /// <summary>Tests the persisted daily marker before any resource authorization is issued.</summary>
        public static bool CanStartDaily(bool ready, bool validFiscal, bool inProgress, int day, int? lastDay) =>
            ready && validFiscal && !inProgress && lastDay != day;
        public static int SafeTarget(int limit) => (int)(9L * Math.Max(0, limit) / 10);
        public static bool Pressure(bool previous, int actual, int forecast, int limit) =>
            actual > (previous ? SafeTarget(limit) : limit) ||
            forecast > (previous ? SafeTarget(limit) : limit);

        /// <summary>Allocates repairs before development, with strict priority and largest remainders.</summary>
        public static ClanMilitaryManagementPlan Plan(IReadOnlyList<PartyWageInput> inputs,
            ClanFiscalSnapshot fiscal, int pendingCreationReservations,
            ISet<string> partiesAlreadyGrownToday, bool allowDailyGrowth,
            bool previousGlobalPressure = false, ISet<string> previousLocalPressure = null,
            bool allocate = true)
        {
            inputs = inputs ?? Array.Empty<PartyWageInput>();
            var result = new ClanMilitaryManagementPlan {
                Clan = fiscal?.Clan, ActualWage = inputs.Sum(x => Math.Max(0, x.ActualWage)),
                ForecastWage7 = inputs.Sum(x => Math.Max(0, x.ForecastWage7)),
                Budget = Math.Max(0, fiscal?.MilitaryWageBudget ?? 0),
                PendingCreationReservations = Math.Max(0, pendingCreationReservations),
                ReasonCode = fiscal?.IsValid == true ? "Evaluated" : "FiscalSnapshotUnavailable"
            };
            if (fiscal?.IsValid != true) return result;
            var limits = inputs.Select(x => new WageLimitAllocation { Input = x,
                PreviousLimit = x.ExistingLimit,
                ApprovedLimit = allocate ? Math.Min(Math.Max(0, x.HardWageLimit),
                    x.InitializationRequired ? Buffer(x.ActualWage) : Math.Max(0, x.ExistingLimit))
                    : Math.Max(0, x.ExistingLimit) }).ToList();
            int pool = Math.Max(0, result.Budget - result.PendingCreationReservations);
            bool active = Pressure(previousGlobalPressure, result.ActualWage, result.ForecastWage7, result.Budget);
            if (allocate)
            {
                Reclaim(limits, Math.Max(0, limits.Sum(x => x.ApprovedLimit) - pool), -1);
                Distribute(limits, pool, x => Math.Max(0, Math.Min(x.Input.HardWageLimit,
                    Math.Max(x.Input.ActualWage, x.Input.ForecastWage7)) - x.ApprovedLimit), false);
                if (allowDailyGrowth && !active)
                    Distribute(limits, pool, x => !x.Input.InitializationRequired && !x.Input.IsFull && !x.Input.IsDisbanding &&
                        !(partiesAlreadyGrownToday?.Contains(x.Input.StableId) ?? false) &&
                        ((x.ApprovedLimit == 0 && x.Input.ActualWage == 0) ||
                        5L * x.Input.ActualWage > 4L * x.ApprovedLimit)
                        ? Math.Min(500, Math.Max(0, x.Input.HardWageLimit - x.ApprovedLimit)) : 0, true);
            }
            result.RequiresGlobalOptimization = active;
            result.LocalPressureParties = limits.Where(x => Pressure(
                previousLocalPressure?.Contains(x.Input.StableId) == true,
                x.Input.ActualWage, x.Input.ForecastWage7, x.ApprovedLimit)).Select(x => x.Input).ToList();
            result.RequiresLocalOptimization = result.LocalPressureParties.Count > 0;
            result.RequiredActualSaving = active ? Math.Max(0, result.ActualWage - SafeTarget(result.Budget)) : 0;
            result.RequiredForecastSaving = active ? Math.Max(0, result.ForecastWage7 - SafeTarget(result.Budget)) : 0;
            result.RecruitmentBudgetClosed = 5L * result.ActualWage > 4L * result.Budget;
            result.Allocations = limits;
            return result;
        }
        private static int Buffer(int wage) => (int)Math.Min(int.MaxValue, (11L * Math.Max(0, wage) + 9) / 10);
        private static int Priority(WageLimitAllocation x) => x.Input.IsGarrison ? 0 : x.Input.IsLeaderParty ? 1 : 2;
        private static int Idle(WageLimitAllocation x) => Math.Max(0, x.ApprovedLimit -
            Math.Min(x.Input.HardWageLimit, Buffer(Math.Max(x.Input.ActualWage, x.Input.ForecastWage7))));
        /// <summary>Reclaims only idle buffers, never needed wages or same-priority development.</summary>
        private static void Reclaim(List<WageLimitAllocation> limits, int need, int receiverPriority)
        {
            foreach (var donor in limits.Where(x => Priority(x) > receiverPriority)
                .OrderByDescending(Priority).ThenByDescending(Idle).ThenBy(x => x.Input.StableId, StringComparer.Ordinal))
            {
                int take = Math.Min(need, Idle(donor));
                donor.ApprovedLimit -= take; need -= take;
                if (need <= 0) break;
            }
        }
        private static void Distribute(List<WageLimitAllocation> limits, int pool,
            Func<WageLimitAllocation, int> demand, bool growth)
        {
            for (int priority = 0; priority < 3; priority++)
            {
                var group = limits.Where(x => Priority(x) == priority).Select(x => new {
                    Limit = x, Need = demand(x) }).Where(x => x.Need > 0).ToList();
                long total = group.Sum(x => (long)x.Need);
                int remaining = Math.Max(0, pool - limits.Sum(x => x.ApprovedLimit));
                Reclaim(limits, (int)Math.Max(0L, Math.Min(int.MaxValue, total - remaining)), priority);
                remaining = Math.Max(0, pool - limits.Sum(x => x.ApprovedLimit));
                int grantPool = (int)Math.Min(total, remaining);
                if (grantPool <= 0 || total == 0) continue;
                int used = 0;
                foreach (var x in group)
                {
                    int grant = (int)((long)grantPool * x.Need / total);
                    x.Limit.ApprovedLimit += grant; used += grant;
                    if (growth && grant > 0) x.Limit.UsedDailyGrowth = true;
                }
                foreach (var x in group.OrderByDescending(x => (long)grantPool * x.Need % total)
                    .ThenBy(x => x.Limit.Input.StableId, StringComparer.Ordinal).Take(grantPool - used))
                {
                    x.Limit.ApprovedLimit++;
                    if (growth) x.Limit.UsedDailyGrowth = true;
                }
            }
        }
    }
}
