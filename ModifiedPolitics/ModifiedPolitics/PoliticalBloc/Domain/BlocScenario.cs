// One weekly observation. No mutable engine or save objects escape into policy calculations.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Config;
using ModifiedPolitics.PoliticalBloc.Models;

namespace ModifiedPolitics.PoliticalBloc.Domain
{
    internal enum Intention { Independent, SeekMembership, FoundBloc }
    internal enum Assessment { NotEvaluated, Ineligible, Declined, Willing }

    internal sealed class ClanObservation
    {
        internal string Id, Culture;
        internal int Tier, Adults, Holdings, Gold;
        internal double Influence, Power, Economy, RelativePower, FiefDemand, CountDemand, ValueDemand;
        internal readonly Dictionary<string, DiplomaticAttitudeResult> Attitudes = new Dictionary<string, DiplomaticAttitudeResult>();
        internal bool Player, Available = true;
        internal int Authoritarian, Oligarchic, Egalitarian, Valor, Honor, Generosity, Mercy, Calculating;
        internal int Charm, Leadership, Tactics, Steward;
        internal float Age;
    }

    internal sealed class RealmObservation
    {
        internal string Kingdom, Ruler;
        internal int Enemy;
        internal readonly Dictionary<string, ClanObservation> Clans = new Dictionary<string, ClanObservation>();
        internal Func<string, string, int?> Relation;
        internal Func<string, string, int?> LineageDistance;
        internal double AverageAdults;
        internal Func<string, bool> StillMember;
        internal bool Available(string id) => id != null && Clans.TryGetValue(id, out var c) && c.Available;
    }

    internal sealed class BlocTarget
    {
        internal readonly string Leader;
        internal readonly string[] Members;
        internal readonly bool Invitation;
        internal BlocTarget(string leader, string[] members, bool invitation)
        {
            Leader = leader;
            Members = members;
            Invitation = invitation;
        }
    }

    /// <summary>Personal intent gets no target, invitation or prospective supporter list.</summary>
    internal sealed class IntentContext
    {
        internal readonly ClanObservation Clan;
        internal readonly bool CanFound;
        internal readonly double IndependentFraction;
        internal readonly BlocConfiguration Rules;
        internal CulturalLevel Autonomy => Rules.Culture(Clan.Culture, "NobleAutonomy");

        internal IntentContext(ClanObservation clan, bool canFound, double fraction, BlocConfiguration rules)
        {
            Rules = rules;
            Clan = clan;
            CanFound = canFound;
            IndependentFraction = fraction;
        }
    }

    /// <summary>Missing relations are distinct from neutral relations. The score is never used as a vote.</summary>
    internal sealed class BlocRelation
    {
        internal readonly int? Leader;
        internal readonly double? Overall;
        internal readonly BlocDecisionResult Veto;

        internal BlocRelation(int? leader, double? overall, BlocDecisionResult veto)
        {
            Leader = leader;
            Overall = overall;
            Veto = veto;
        }
    }

    internal sealed class BlocContext
    {
        internal readonly RealmObservation Realm;
        internal readonly ClanObservation Applicant;
        internal readonly BlocTarget Target;
        internal readonly BlocConfiguration Rules;
        internal readonly double IndependentFraction;
        internal ClanObservation Leader => Realm.Clans[Target.Leader];
        internal bool TracePairs;
        internal BlocRelation Relation { get; }
        private IReadOnlyDictionary<string, double> _weights;
        internal IReadOnlyDictionary<string, double> Weights => _weights ??= BlocMemberWeightModel.Normalize(
            Target.Members.ToDictionary(id => id, id => Realm.Clans[id].Power), Target.Leader,
            Royal, Applicant.Id, Rules.Scores);
        internal bool Royal => Target.Leader == Realm.Ruler;
        internal double ProjectedFraction => Target.Members.Append(Applicant.Id).Distinct()
            .Sum(id => Realm.Clans[id].Power) / 100d;

        /// <summary>Pass the exact gate inputs forward without recalculating member weights.</summary>
        internal BlocContext WithRelation(BlocRelation result) =>
            new BlocContext(Realm, Applicant, Target, Rules, IndependentFraction, result) { _weights = this._weights, TracePairs = this.TracePairs };

        /// <summary>Use current membership and a shared kingdom denominator for every attempted admission.</summary>
        internal BlocContext(RealmObservation realm, ClanObservation applicant, BlocTarget target,
            BlocConfiguration rules, double fraction, BlocRelation relation = null)
        {
            Relation = relation;
            Realm = realm;
            Applicant = applicant;
            Target = target;
            Rules = rules;
            IndependentFraction = fraction;
        }
    }
}
