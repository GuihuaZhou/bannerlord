using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using ModifiedArmy.Recruitment.Models;
using ModifiedArmy.PartyManagement.Finance.Contracts;
using ModifiedArmy.PartyManagement.Finance.Models;
using ModifiedArmy.PartyManagement.Finance.Services;

namespace ModifiedArmy.Recruitment.Finance
{
    /// <summary>
    /// Owns the daily recruitment pool shared by every AI party and garrison
    /// of a clan. The cache is intentionally transient and is recalculated
    /// after loading a save or when the campaign day changes.
    /// </summary>
    public static class ClanRecruitmentBudgetManager
    {
        public const int ForecastDays = 30;
        public const int PositiveIncomeForecastDays = 7;
        public const int ReserveDays = 14;
        public const float PositiveIncomeRecognitionRatio = 0.10f;
        public const float NegativeIncomeRiskMultiplier = 1.50f;
        public const float WealthReserveRatio = 0.40f;
        public const float DailyCommitmentRatio = 0.10f;
        public const float MinimumReserve = 30000f;

        private static readonly Dictionary<Clan, ClanRecruitmentBudgetSnapshot>
            Snapshots = new Dictionary<Clan, ClanRecruitmentBudgetSnapshot>();

        private static int _cachedCampaignDay = int.MinValue;

        public static void ResetRuntimeState()
        {
            Snapshots.Clear();
            _cachedCampaignDay = int.MinValue;
        }

        /// <summary>
        /// Starts a fresh shared recruitment budget at the campaign daily
        /// tick boundary. Relying only on lazy date detection left consumed
        /// snapshots alive in some event orders until the save was reloaded.
        /// </summary>
        public static void BeginCampaignDay()
        {
            ResetCacheWhenDayChanges(GetCampaignDay());
        }

        /// <summary>
        /// Returns the clan that ultimately finances the supplied party.
        /// </summary>
        public static Clan GetSupportingClan(MobileParty party)
        {
            if (party?.IsGarrison == true)
            {
                return party.CurrentSettlement?.OwnerClan
                    ?? party.ActualClan;
            }

            return party?.ActualClan
                ?? party?.LeaderHero?.Clan
                ?? party?.CurrentSettlement?.OwnerClan;
        }

        /// <summary>
        /// Returns today's shared budget. Positive income is heavily
        /// discounted while losses are amplified, preventing an already
        /// declining clan from recruiting against optimistic future revenue.
        /// </summary>
        public static ClanRecruitmentBudgetSnapshot GetSnapshot(Clan clan)
        {
            int campaignDay = GetCampaignDay();
            ResetCacheWhenDayChanges(campaignDay);

            if (clan == null || Campaign.Current == null)
            {
                return new ClanRecruitmentBudgetSnapshot(
                    campaignDay,
                    0f,
                    MinimumReserve,
                    0f,
                    0f);
            }

            if (Snapshots.TryGetValue(clan, out ClanRecruitmentBudgetSnapshot snapshot))
            {
                return snapshot;
            }

            ClanFiscalSnapshot fiscal =
                ClanFinancialEvaluationService.TryReadFiscal(clan);
            float dailyNetIncome = fiscal?.IsValid == true ?
                fiscal.NetDailyIncome : 0f;
            float expectedReserve = fiscal?.IsValid == true ? fiscal.Reserve :
                MinimumReserve;
            float totalCommitmentBudget = fiscal?.IsValid == true ?
                fiscal.RecruitmentTotalCommitment : 0f;
            float totalPurchaseBudget = fiscal?.IsValid == true ?
                fiscal.RecruitmentTotalPurchase : 0f;

            snapshot = new ClanRecruitmentBudgetSnapshot(
                campaignDay,
                dailyNetIncome,
                expectedReserve,
                totalCommitmentBudget,
                totalPurchaseBudget);
            Snapshots[clan] = snapshot;
            return snapshot;
        }

        /// <summary>
        /// Deducts an executed recruitment transaction from the shared pool.
        /// Planning alone never spends the pool, so stale or cancelled offers
        /// cannot consume another party's daily allowance.
        /// </summary>
        public static void CommitRecruitment(
            MobileParty party,
            int count,
            float unitRecruitmentCost,
            float unitDailyWage,
            RecruitmentSource source = RecruitmentSource.Special)
        {
            // Mobilized fief soldiers remain subject to normal live wage and
            // FreeWageDays rules, but this recruitment operation makes no new
            // purchase or maintenance commitment against the clan daily pool.
            if (source == RecruitmentSource.Fief)
            {
                return;
            }
            Clan clan = GetSupportingClan(party);

            if (clan == null || count <= 0)
            {
                return;
            }

            // Player garrison expenses are settled once through
            // AutoRecruitmentExpenses and do not consume the AI-only cache.
            if (party.IsGarrison && clan == Clan.PlayerClan)
            {
                return;
            }

            ClanRecruitmentBudgetSnapshot snapshot = GetSnapshot(clan);
            float purchaseCost = Math.Max(0f, unitRecruitmentCost) * count;
            float commitment = purchaseCost
                + Math.Max(0f, unitDailyWage) * ForecastDays * count;

            snapshot.Consume(purchaseCost, commitment);
        }

        /// <summary>
        /// Restores a snapshot captured immediately before a failed atomic
        /// recruitment purchase. This is transaction compensation only; it
        /// must never be used to grant additional daily budget.
        /// </summary>
        public static void RestoreRemainingBudget(
            ClanRecruitmentBudgetSnapshot snapshot,
            float purchaseBudget,
            float commitmentBudget)
        {
            if (snapshot == null) return;
            snapshot.RestoreRaw(
                Math.Min(snapshot.TotalPurchaseBudget, purchaseBudget),
                Math.Min(snapshot.TotalCommitmentBudget, commitmentBudget));
        }

        /// <summary>
        /// Refreshes today's totals without erasing consumption and applies
        /// the clan military-wage gate to the effective, not raw, balance.
        /// </summary>
        public static ClanRecruitmentBudgetSnapshot ApplyFiscalSnapshot(
            Clan clan, ClanFiscalSnapshot fiscal, int currentActualWage)
        {
            ClanRecruitmentBudgetSnapshot snapshot = GetSnapshot(clan);
            if (fiscal?.IsValid != true) return snapshot;
            snapshot.SetTotals(fiscal.RecruitmentTotalCommitment,
                fiscal.RecruitmentTotalPurchase);
            snapshot.ClosedByWageGate =
                5L * Math.Max(0, currentActualWage) >
                4L * Math.Max(0, fiscal.MilitaryWageBudget);
            return snapshot;
        }

        private static int GetCampaignDay()
        {
            return Campaign.Current == null
                ? 0
                : (int)CampaignTime.Now.ToDays;
        }

        private static void ResetCacheWhenDayChanges(int campaignDay)
        {
            if (_cachedCampaignDay == campaignDay)
            {
                return;
            }

            Snapshots.Clear();
            _cachedCampaignDay = campaignDay;
        }
    }
}
