// Ruling quotes and their inputs are immutable runtime observations; the resolution service owns payment.
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.SettlementAllocation.Domain
{
    internal sealed class RulerPoliticalInterest
    {
        internal RulerPoliticalInterest(double current, double projected, double ruler, int relation, double loyalty,
            double affinity, double opposition, double support, double threat, double benefit)
        {
            Current = current;
            Projected = projected;
            Ruler = ruler;
            Relation = relation;
            Loyalty = loyalty;
            Affinity = affinity;
            Opposition = opposition;
            Support = support;
            Threat = threat;
            Benefit = benefit;
        }

        internal double Current { get; }
        internal double Projected { get; }
        internal double Ruler { get; }
        internal int Relation { get; }
        internal double Loyalty { get; }
        internal double Affinity { get; }
        internal double Opposition { get; }
        internal double Support { get; }
        internal double Threat { get; }
        internal double Benefit { get; }
    }

    internal sealed class SettlementRulingEvaluation
    {
        internal SettlementRulingEvaluation(Clan candidate, bool overriding, long investment, double raw,
            int extra, int ordinary, double stock, string blocked, RulerPoliticalInterest interest, double subjective)
        {
            Candidate = candidate;
            IsOverride = overriding;
            Investment = investment;
            Raw = raw;
            OverrideCost = extra;
            OrdinaryCost = ordinary;
            Stock = stock;
            Blocked = blocked;
            Interest = interest;
            Subjective = subjective;
        }

        internal Clan Candidate { get; }
        internal bool IsOverride { get; }
        internal long Investment { get; }
        internal double Raw { get; }
        internal int OverrideCost { get; }
        internal int OrdinaryCost { get; }
        internal long TotalCost => (long)OrdinaryCost + OverrideCost;
        internal double Stock { get; }
        internal string Blocked { get; }
        internal RulerPoliticalInterest Interest { get; }
        internal double Subjective { get; }
        internal double Net => (Interest?.Benefit ?? 0) - Subjective;

        /// <summary>Compares the displayed payment components before accepting a player confirmation.</summary>
        internal bool MatchesQuote(SettlementRulingEvaluation shown) => shown != null && Candidate == shown.Candidate &&
            IsOverride == shown.IsOverride && OverrideCost == shown.OverrideCost && OrdinaryCost == shown.OrdinaryCost;
    }
}
