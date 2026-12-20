// Ruling quotes and their inputs are immutable runtime observations; the resolution service owns payment.
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.SettlementAllocation.Domain
{
    internal sealed class RulerPoliticalInterest
    {
        internal RulerPoliticalInterest(double current, double projected, double ruler, int relation, double loyalty,
            double affinity, double opposition, double support, double threat, double benefit,
            int adults, int holdings, double adultsPerFief, double capacityIndex, double capacityAdjustment)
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
            Adults = adults; Holdings = holdings; ProjectedHoldings = holdings + 1;
            AdultsPerFief = adultsPerFief; CapacityIndex = capacityIndex; CapacityAdjustment = capacityAdjustment;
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
        internal int Adults { get; }
        internal int Holdings { get; }
        internal int ProjectedHoldings { get; }
        internal double AdultsPerFief { get; }
        internal double CapacityIndex { get; }
        internal double CapacityAdjustment { get; }
    }

    internal sealed class SettlementRulingEvaluation
    {
        internal SettlementRulingEvaluation(Clan candidate, bool overriding, long investment, double raw,
            int extra, int ordinary, double stock, string blocked, RulerPoliticalInterest interest, double subjective,
            int baseline = 0, int? payableRuling = null, int? payableOrdinary = null, bool fallback = false,
            int royalQuote = 0, bool privilege = false, double resistanceContribution = 0,
            SettlementRulerRelationAssessment relationAssessment = null)
        {
            Candidate = candidate;
            IsOverride = overriding;
            Investment = investment;
            Raw = raw;
            ListedRulingCost = extra;
            ListedOrdinaryCost = ordinary;
            BaselineRulingCost = baseline;
            PayableRulingCost = payableRuling ?? extra;
            PayableOrdinaryCost = payableOrdinary ?? ordinary;
            IsLowInfluenceFallback = fallback;
            RoyalQuote = royalQuote;
            RoyalPrivilege = privilege;
            ResistanceContribution = resistanceContribution;
            Stock = stock;
            Blocked = blocked;
            Interest = interest;
            Subjective = subjective;
            RelationAssessment = relationAssessment;
        }

        internal Clan Candidate { get; }
        internal bool IsOverride { get; }
        internal long Investment { get; }
        internal double Raw { get; }
        internal int ListedRulingCost { get; }
        internal int RoyalQuote { get; }
        internal bool RoyalPrivilege { get; }
        internal double ResistanceContribution { get; }
        internal int ListedOrdinaryCost { get; }
        internal int BaselineRulingCost { get; }
        internal int IncrementalOverrideCost => System.Math.Max(0, ListedRulingCost - BaselineRulingCost);
        internal int PayableRulingCost { get; }
        internal int PayableOrdinaryCost { get; }
        internal int RulingRelief => ListedRulingCost - PayableRulingCost;
        internal int OrdinaryRelief => ListedOrdinaryCost - PayableOrdinaryCost;
        internal bool IsLowInfluenceFallback { get; }
        internal string FallbackReason => IsLowInfluenceFallback ? "NoAffordableCouncilRuling" : null;
        // Compatibility aliases for existing presentation/diagnostics; both always mean actual payment.
        internal int OverrideCost => PayableRulingCost;
        internal int OrdinaryCost => PayableOrdinaryCost;
        internal long TotalCost => (long)PayableOrdinaryCost + PayableRulingCost;
        internal double Stock { get; }
        internal string Blocked { get; }
        internal RulerPoliticalInterest Interest { get; }
        internal double Subjective { get; }
        internal SettlementRulerRelationAssessment RelationAssessment { get; }
        internal double RelationCost => RelationAssessment?.Cost ?? 0;
        internal double Net => (Interest?.Benefit ?? 0) - Subjective - RelationCost;

        /// <summary>Compares the displayed payment components before accepting a player confirmation.</summary>
        internal bool MatchesQuote(SettlementRulingEvaluation shown) => shown != null && Candidate == shown.Candidate &&
            IsOverride == shown.IsOverride && PayableRulingCost == shown.PayableRulingCost && PayableOrdinaryCost == shown.PayableOrdinaryCost &&
            ListedRulingCost == shown.ListedRulingCost && ListedOrdinaryCost == shown.ListedOrdinaryCost &&
            BaselineRulingCost == shown.BaselineRulingCost && IsLowInfluenceFallback == shown.IsLowInfluenceFallback && Blocked == shown.Blocked;
    }
}
