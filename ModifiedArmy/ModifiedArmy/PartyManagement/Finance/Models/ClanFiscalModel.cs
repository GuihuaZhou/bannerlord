// Clan fiscal policy. It reads the active native/mod finance model and emits
// a pure snapshot; it never mutates gold, budgets, parties, or save data.
using ModifiedArmy.PartyManagement.Finance.Contracts;
using System;
using TaleWorlds.CampaignSystem;

namespace ModifiedArmy.PartyManagement.Finance.Models
{
    public static class ClanFiscalModel
    {
        public const float MinimumReserve = 30000f;
        public const float WealthReserveRatio = 0.40f;
        public const int ExpenseReserveDays = 14;
        public const int AvailableReserveDays = 30;

        public static ClanFiscalSnapshot TryEvaluate(Clan clan,
            int actualMilitaryWage, int revision)
        {
            int day = Campaign.Current == null ? 0 :
                (int)Math.Floor(CampaignTime.Now.ToDays);
            if (clan == null || Campaign.Current?.Models?.ClanFinanceModel == null)
                return ClanFiscalSnapshot.Invalid(clan, day,
                    "MissingClanOrFinanceModel");

            try
            {
                float gold = clan.Gold;
                float net = Campaign.Current.Models.ClanFinanceModel
                    .CalculateClanGoldChange(clan, false, false, true)
                    .ResultNumber;
                float expenses = Math.Abs(Campaign.Current.Models.ClanFinanceModel
                    .CalculateClanExpenses(clan, false, false, true)
                    .ResultNumber);
                if (!IsFinite(gold) || !IsFinite(net) || !IsFinite(expenses))
                    return ClanFiscalSnapshot.Invalid(clan, day,
                        "NonFiniteFiscalInput");

                float reserve = Math.Max(MinimumReserve,
                    Math.Max(WealthReserveRatio * gold,
                        ExpenseReserveDays * expenses));
                float reserveDaily = Math.Max(0f, gold - reserve) /
                    AvailableReserveDays;
                float incomeAdjustment = net >= 0f ? 0.70f * net : 1.50f * net;
                float wageRaw = Math.Max(0f,
                    actualMilitaryWage + reserveDaily + incomeAdjustment);
                float forecast = net >= 0f ? net * 0.10f * 7f :
                    net * 1.50f * 30f;
                float commitment = 0.10f * Math.Max(0f,
                    gold + forecast - reserve);
                float purchase = Math.Min(commitment,
                    Math.Max(0f, gold - reserve));

                return new ClanFiscalSnapshot
                {
                    Clan = clan,
                    CampaignDay = day,
                    Revision = revision,
                    IsValid = true,
                    Gold = gold,
                    NetDailyIncome = net,
                    DailyExpenses = expenses,
                    ActualMilitaryWageAtEvaluation =
                        Math.Max(0, actualMilitaryWage),
                    Reserve = reserve,
                    AvailableReserveDaily = reserveDaily,
                    NetIncomeAdjustment = incomeAdjustment,
                    MilitaryWageBudgetRaw = wageRaw,
                    MilitaryWageBudget = Math.Max(0, (int)Math.Floor(wageRaw)),
                    RecruitmentTotalCommitment = commitment,
                    RecruitmentTotalPurchase = purchase,
                    ReasonCode = "Valid"
                };
            }
            catch (Exception exception)
            {
                return ClanFiscalSnapshot.Invalid(clan, day,
                    "FinanceModelException:" + exception.GetType().Name);
            }
        }

        private static bool IsFinite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
