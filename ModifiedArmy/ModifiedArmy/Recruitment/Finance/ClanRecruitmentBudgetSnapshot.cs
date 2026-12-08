namespace ModifiedArmy.Recruitment.Finance
{
    /// <summary>
    /// View of one clan's shared daily recruitment ledger. Totals may be
    /// refreshed, but recorded consumption is never reconstructed from the
    /// currently visible balance and therefore cannot be reset by wage gates.
    /// </summary>
    public sealed class ClanRecruitmentBudgetSnapshot
    {
        internal ClanRecruitmentBudgetSnapshot(
            int campaignDay,
            float dailyNetIncome,
            float expectedReserve,
            float totalCommitmentBudget,
            float totalPurchaseBudget)
        {
            CampaignDay = campaignDay;
            DailyNetIncome = dailyNetIncome;
            ExpectedReserve = expectedReserve;
            SetTotals(totalCommitmentBudget, totalPurchaseBudget);
        }

        public int CampaignDay { get; }

        public float DailyNetIncome { get; }

        public float ExpectedReserve { get; }

        public float TotalCommitmentBudget { get; private set; }

        public float RemainingCommitmentBudget
        {
            get => ClosedByWageGate ? 0f : RawRemainingCommitmentBudget;
            internal set => ConsumedCommitment = System.Math.Max(0f,
                TotalCommitmentBudget - System.Math.Max(0f, value));
        }

        public float TotalPurchaseBudget { get; private set; }

        public float RemainingPurchaseBudget
        {
            get => ClosedByWageGate ? 0f : RawRemainingPurchaseBudget;
            internal set => ConsumedPurchase = System.Math.Max(0f,
                TotalPurchaseBudget - System.Math.Max(0f, value));
        }

        public float ConsumedCommitment { get; private set; }

        public float ConsumedPurchase { get; private set; }

        public bool ClosedByWageGate { get; internal set; }

        internal float RawRemainingCommitmentBudget => System.Math.Max(
            0f, TotalCommitmentBudget - ConsumedCommitment);

        internal float RawRemainingPurchaseBudget => System.Math.Max(
            0f, TotalPurchaseBudget - ConsumedPurchase);

        internal void SetTotals(float commitment, float purchase)
        {
            TotalCommitmentBudget = System.Math.Max(0f, commitment);
            TotalPurchaseBudget = System.Math.Max(0f, purchase);
        }

        internal void Consume(float purchase, float commitment)
        {
            ConsumedPurchase += System.Math.Max(0f, purchase);
            ConsumedCommitment += System.Math.Max(0f, commitment);
        }

        internal void RestoreRaw(float purchase, float commitment)
        {
            ConsumedPurchase = System.Math.Max(0f,
                TotalPurchaseBudget - System.Math.Max(0f, purchase));
            ConsumedCommitment = System.Math.Max(0f,
                TotalCommitmentBudget - System.Math.Max(0f, commitment));
        }
    }
}
