// Clan fiscal snapshot contract. Native finance and party wage models remain
// authoritative; this immutable value only freezes one coordinated evaluation.
using TaleWorlds.CampaignSystem;
using ModifiedArmy.PartyManagement.Finance.Models;

namespace ModifiedArmy.PartyManagement.Finance.Contracts
{
    public sealed class ClanFiscalSnapshot
    {
        public Clan Clan { get; internal set; }
        public int CampaignDay { get; internal set; }
        public int Revision { get; internal set; }
        public bool IsValid { get; internal set; }
        /// <summary>Current cash used by procurement, independently of wage smoothing.</summary>
        public float Gold { get; internal set; }
        /// <summary>14-day gold history used only by the military wealth channel.</summary>
        public float SmoothedGold { get; internal set; }
        public float RawMilitarySurplus { get; internal set; }
        /// <summary>21-day net income with pre-optimization managed wages added back.</summary>
        public float SmoothedMilitarySurplus { get; internal set; }
        public int LastWageFiscalSampleDay { get; internal set; }
        public float MilitaryWealthReserve { get; internal set; }
        public float WealthMilitaryWageBudget { get; internal set; }
        public float IncomeSupportMilitaryWageBudget { get; internal set; }
        public MilitaryWageBudgetBasis MilitaryWageBudgetBasis { get; internal set; }
        public float RawNetDailyIncome { get; internal set; }
        public float RawDailyExpenses { get; internal set; }
        /// <summary>Existing 7-day net income history for procurement forecasts.</summary>
        public float NetDailyIncome { get; internal set; }
        public float DailyExpenses { get; internal set; }
        public int LastFiscalSampleDay { get; internal set; }
        public int ActualMilitaryWageAtEvaluation { get; internal set; }
        /// <summary>Procurement reserve from raw cash and smoothed expenses, never the military wealth reserve.</summary>
        public float Reserve { get; internal set; }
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
