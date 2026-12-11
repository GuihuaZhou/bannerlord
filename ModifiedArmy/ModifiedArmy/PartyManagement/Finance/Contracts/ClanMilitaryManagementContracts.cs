// Military wage-management contracts. They carry read-only snapshots and
// plans; authoritative wage-limit writes remain in MilitaryWageAllocationService.
using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedArmy.PartyManagement.Finance.Contracts
{
    public enum MilitaryEvaluationReason
    {
        Daily,
        Loaded,
        NewGame,
        OwnerChanged,
        WarChanged,
        RosterChanged,
        PartyCreated,
        PartyRemoved,
        TaskCommitted
    }

    public sealed class PartyWageInput
    {
        public MobileParty Party { get; set; }
        public Settlement Settlement { get; set; }
        public bool IsGarrison { get; set; }
        public bool IsLeaderParty { get; set; }
        public bool IsBorder { get; set; }
        public bool IsDisbanding { get; set; }
        public int ActualWage { get; set; }
        public int ForecastWage7 { get; set; }
        public int ExistingLimit { get; set; }
        public int HardWageLimit { get; set; }
        public int EffectiveMemberCount { get; set; }
        public int HardPartySize { get; set; }
        public bool InitializationRequired { get; set; }
        public string StableId => IsGarrison ? "garrison:" + Settlement?.StringId : "field:" + Party?.StringId;
        public bool IsFull => HardPartySize > 0 &&
            EffectiveMemberCount >= HardPartySize;
    }

    public sealed class WageLimitAllocation
    {
        public PartyWageInput Input { get; set; }
        public int PreviousLimit { get; set; }
        public int ApprovedLimit { get; set; }
        public bool UsedDailyGrowth { get; set; }
    }

    public sealed class ClanMilitaryManagementPlan
    {
        public Clan Clan { get; set; }
        public int ActualWage { get; set; }
        public int ForecastWage7 { get; set; }
        public int Budget { get; set; }
        public int PendingCreationReservations { get; set; }
        public bool RecruitmentBudgetClosed { get; set; }
        public bool RequiresGlobalOptimization { get; set; }
        public bool RequiresLocalOptimization { get; set; }
        public int RequiredActualSaving { get; set; }
        public int RequiredForecastSaving { get; set; }
        public string ReasonCode { get; set; }
        public IReadOnlyList<WageLimitAllocation> Allocations { get; set; } =
            Array.Empty<WageLimitAllocation>();
        public IReadOnlyList<PartyWageInput> LocalPressureParties { get; set; } =
            Array.Empty<PartyWageInput>();
    }
}
