// Inputs to phase-three formulas. Unknown signals stay nullable, explicit extension points stay neutral.
using System;
using System.Collections.Generic;
using ModifiedPolitics.PoliticalBloc.Domain;

namespace ModifiedPolitics.PoliticalBloc.Models
{
    /// <summary>Evidence is local to a clan and a specific foreign realm. Untracked history remains unknown.</summary>
    internal sealed class DiplomaticContext
    {
        internal ClanObservation Clan { get; }
        internal string ForeignKingdom { get; }
        internal double? ExposedFiefValueFraction { get; set; }
        internal double? RelativeBorderStrength { get; set; }
        internal double? ExpansionOpportunity { get; set; }
        internal double? FiefDemand { get; set; }
        internal double? DomesticStrength { get; set; }
        internal double? ForeignStrength { get; set; }
        internal int? DomesticWars { get; set; }
        internal int? ForeignWars { get; set; }
        internal double? WarProgress { get; set; }
        internal bool? Allied { get; set; }
        internal bool? Trading { get; set; }
        internal double? Tribute { get; set; }
        internal double? PersonalRelations { get; set; }
        internal double? HomelandInterest { get; set; }
        internal double? HistoricalClaims { get; set; }

        internal DiplomaticContext(ClanObservation clan, string foreignKingdom)
        {
            Clan = clan ?? throw new ArgumentNullException(nameof(clan));
            if (string.IsNullOrWhiteSpace(foreignKingdom)) throw new ArgumentException(nameof(foreignKingdom));
            ForeignKingdom = foreignKingdom;
        }
    }

    internal static class BlocMemberWeightModel
    {
        /// <summary>Independent leader weight, capped ordinary member power and hostility distribution are pending.</summary>
        internal static double? AggregateRelation(BlocContext context) => null;
    }

    internal static class BlocExpansionModel
    {
        /// <summary>All independent clans contribute, regardless of current AI intention or eligibility.</summary>
        internal static double IndependentFraction(double power, double independentPower) =>
            independentPower > 0 ? power / independentPower : 0;

        /// <summary>ProjectedFraction and Rules.SoftThreshold are inputs, never hard assignment limits.</summary>
        internal static double? Evaluate(BlocContext context) => null;
    }

    internal static class BlocLeadershipThreatModel
    {
        /// <summary>Relative power and ambition share one threat calculation with leader-specific tolerance.</summary>
        internal static double? Evaluate(BlocContext context, double? applicantAmbition, double? leaderTolerance) => null;
    }

    internal static class BlocResourceCompetitionModel
    {
        /// <summary>No resource competition before the dedicated land and office model.</summary>
        internal static double CalculateAdmissionAdjustment(BlocContext context) => 0d;
    }

    internal static class BlocExpulsionDecisionModel
    {
        /// <summary>Reserved for an explicit expulsion decision, outside the voluntary exit path.</summary>
        internal static bool ShouldExpel(BlocContext context) => false;
    }

    internal static class BlocSuccessionModel
    {
        /// <summary>Ordinary organizations dissolve when the leading clan disappears.</summary>
        internal static string Successor(string formerLeader, IReadOnlyList<string> remaining) => null;
    }

    /// <summary>One contract per independent political factor. Callers can distinguish missing data from neutrality.</summary>
    internal static class PoliticalInputs
    {
        internal static double? HeroPoliticalAmbition(ClanObservation clan) => null;
        internal static double? ClanPoliticalSatisfaction(ClanObservation clan, double? officeStanding) => null;
        internal static double? ClanPoliticalIdeology(ClanObservation a, ClanObservation b) => null;
        internal static double? ClanEconomicInterest(ClanObservation clan, double? balance) => null;
        internal static double? ClanGeopoliticalInterest(ClanObservation a, ClanObservation b, int? sharedBorders) => null;
        /// <summary>No kingdom-wide war preference is substituted for bilateral evidence.</summary>
        internal static double? ClanDiplomaticAttitude(DiplomaticContext context) => null;
        internal static bool? SameLineage(RealmObservation realm, string a, string b) => realm.SameLineage?.Invoke(a, b);
    }
}
