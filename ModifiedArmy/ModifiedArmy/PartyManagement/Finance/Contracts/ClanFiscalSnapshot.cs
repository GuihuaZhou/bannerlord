// Clan fiscal snapshot contract. Native finance and party wage models remain
// authoritative; this immutable value only freezes one coordinated evaluation.
using TaleWorlds.CampaignSystem;

namespace ModifiedArmy.PartyManagement.Finance.Contracts
{
    public sealed class ClanFiscalSnapshot
    {
        public Clan Clan { get; internal set; }
        public int CampaignDay { get; internal set; }
        public int Revision { get; internal set; }
        public bool IsValid { get; internal set; }
        public float Gold { get; internal set; }
        public float RawNetDailyIncome { get; internal set; }
        public float RawDailyExpenses { get; internal set; }
        public float NetDailyIncome { get; internal set; }
        public float DailyExpenses { get; internal set; }
        public int LastFiscalSampleDay { get; internal set; }
        public int ActualMilitaryWageAtEvaluation { get; internal set; }
        public float Reserve { get; internal set; }
        public float AvailableReserveDaily { get; internal set; }
        public float NetIncomeAdjustment { get; internal set; }
        public float MilitaryWageBudgetRaw { get; internal set; }
        public int MilitaryWageBudget { get; internal set; }
        public float RecruitmentTotalPurchase { get; internal set; }
        public float RecruitmentTotalCommitment { get; internal set; }
        public string ReasonCode { get; internal set; }

        public static ClanFiscalSnapshot Invalid(Clan clan, int day,
            string reason) => new ClanFiscalSnapshot
            {
                Clan = clan,
                CampaignDay = day,
                ReasonCode = reason ?? "FiscalSnapshotInvalid"
            };
    }
}
