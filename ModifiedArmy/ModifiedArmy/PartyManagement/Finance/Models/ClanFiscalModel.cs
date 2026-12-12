// Clan fiscal policy. It reads the active native/mod finance model and emits
// a pure snapshot; it never mutates gold, budgets, parties, or save data.
using ModifiedArmy.PartyManagement.Finance.Contracts;
using System;
using TaleWorlds.CampaignSystem;

namespace ModifiedArmy.PartyManagement.Finance.Models
{
    public static class ClanFiscalModel
    {
        public sealed class RawFiscalInputs
        {
            public float Gold { get; internal set; }
            public float NetDailyIncome { get; internal set; }
            public float DailyExpenses { get; internal set; }
        }

        public const float MinimumReserve = 30000f;
        public const float WealthReserveRatio = 0.40f;
        public const int ExpenseReserveDays = 14;
        public const int AvailableReserveDays = 30;

        public static bool TryReadRaw(Clan clan, out RawFiscalInputs inputs,
            out string reason)
        {
            inputs = null;
            reason = null;
            if (clan == null || Campaign.Current?.Models?.ClanFinanceModel == null)
            {
                reason = "MissingClanOrFinanceModel";
                return false;
            }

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
                {
                    reason = "NonFiniteFiscalInput";
                    return false;
                }
                inputs = new RawFiscalInputs
                {
                    Gold = gold,
                    NetDailyIncome = net,
                    DailyExpenses = expenses
                };
                return true;
            }
            catch (Exception exception)
            {
                reason = "FinanceModelException:" + exception.GetType().Name;
                return false;
            }
        }

        /// <summary>Freezes independent procurement and wage affordability estimates without resource writes.</summary>
        public static ClanFiscalSnapshot Evaluate(Clan clan,
            RawFiscalInputs raw, float smoothedIncome, float smoothedExpenses,
            int sampleDay, int actualMilitaryWage, int revision,
            float smoothedGold, float rawMilitarySurplus, float smoothedMilitarySurplus, int wageSampleDay)
        {
            int day = Campaign.Current == null ? 0 :
                (int)Math.Floor(CampaignTime.Now.ToDays);
            if (clan == null || raw == null || !IsFinite(raw.Gold) ||
                !IsFinite(raw.NetDailyIncome) ||
                !IsFinite(raw.DailyExpenses) || !IsFinite(smoothedIncome) ||
                !IsFinite(smoothedExpenses) || smoothedExpenses < 0f ||
                !IsFinite(smoothedGold) || !IsFinite(rawMilitarySurplus) || !IsFinite(smoothedMilitarySurplus))
                return ClanFiscalSnapshot.Invalid(clan, day,
                    "InvalidSmoothedFiscalInput");

            double gold = raw.Gold;
            double net = smoothedIncome;
            double expenses = smoothedExpenses;
            double reserve = Math.Max(MinimumReserve,
                Math.Max(WealthReserveRatio * gold,
                    ExpenseReserveDays * expenses));
            var wage = MilitaryWageBudgetModel.Evaluate(smoothedGold, smoothedMilitarySurplus);
            double forecast = net >= 0d ? net * 0.10d * 7d :
                    net * 1.50d * 30d;
            double commitment = 0.10d * Math.Max(0d,
                    gold + forecast - reserve);
            double purchase = Math.Min(commitment,
                    Math.Max(0d, gold - reserve));

            return new ClanFiscalSnapshot
                {
                    Clan = clan,
                    CampaignDay = day,
                    Revision = revision,
                    IsValid = true,
                    Gold = (float)gold,
                    RawNetDailyIncome = raw.NetDailyIncome,
                    RawDailyExpenses = raw.DailyExpenses,
                    NetDailyIncome = smoothedIncome,
                    DailyExpenses = smoothedExpenses,
                    LastFiscalSampleDay = sampleDay,
                    ActualMilitaryWageAtEvaluation =
                        Math.Max(0, actualMilitaryWage),
                    Reserve = (float)reserve,
                    SmoothedGold = smoothedGold,
                    RawMilitarySurplus = rawMilitarySurplus,
                    SmoothedMilitarySurplus = smoothedMilitarySurplus,
                    LastWageFiscalSampleDay = wageSampleDay,
                    MilitaryWealthReserve = (float)wage.MilitaryWealthReserve,
                    WealthMilitaryWageBudget = (float)wage.WealthBudget,
                    IncomeSupportMilitaryWageBudget = (float)wage.IncomeSupportBudget,
                    MilitaryWageBudgetBasis = wage.BudgetBasis,
                    MilitaryWageBudgetRaw = (float)wage.BudgetRaw,
                    MilitaryWageBudget = wage.Budget,
                    RecruitmentTotalCommitment = (float)Math.Min(float.MaxValue, commitment),
                    RecruitmentTotalPurchase = (float)Math.Min(float.MaxValue, purchase),
                    ReasonCode = "Valid"
                };
        }

        private static bool IsFinite(float value) =>
            !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
