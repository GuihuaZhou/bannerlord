// Eligibility gates are independent of scoring. Only the configured engine may consume a weekly decision.
using System;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Config;
using ModifiedPolitics.PoliticalBloc.Domain;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.PoliticalBloc.Models
{
    internal static class PoliticalBlocEligibilityModel
    {
        /// <summary>Membership is clan-based. Death of the individual leader is not an exit.</summary>
        internal static bool Valid(Clan c, Kingdom k) => k != null && !k.IsEliminated && c != null &&
            c.Kingdom == k && !c.IsEliminated && !c.IsClanTypeMercenary && !c.IsUnderMercenaryService;

        internal static bool Founder(ClanObservation c, BlocConfiguration rules, bool room) =>
            room && c.Available && !c.Player && c.Tier >= rules.Tier &&
            c.Influence > rules.Influence && !double.IsInfinity(c.Influence);
    }

    internal sealed class ClanPoliticalWillingnessModel
    {
        private readonly Func<IntentContext, BlocDecisionResult> _evaluate;
        internal ClanPoliticalWillingnessModel(Func<IntentContext, BlocDecisionResult> evaluate) => _evaluate = evaluate;

        /// <summary>Eligibility limits the option set before personal preference, without considering targets.</summary>
        internal BlocDecisionResult Evaluate(ClanObservation clan, BlocConfiguration rules, bool room, double fraction)
        {
            if (!clan.Available || clan.Player) return BlocDecisionResult.Block("Unavailable");
            bool mayFound = PoliticalBlocEligibilityModel.Founder(clan, rules, room);
            var choice = _evaluate(new IntentContext(clan, mayFound, fraction, rules));
            return !mayFound && choice.Intent == Intention.FoundBloc ? BlocDecisionResult.Block("CannotFound") : choice;
        }
    }

    internal sealed class ClanBlocRelationModel
    {
        private readonly Func<BlocContext, double?> _aggregate;
        internal ClanBlocRelationModel(Func<BlocContext, double?> aggregate) => _aggregate = aggregate;

        /// <summary>Use a hostile leader as a conclusive veto even when the overall relation is not yet known.</summary>
        internal BlocRelation Evaluate(BlocContext c, bool leaderOnly = false)
        {
            var realm = c.Realm;
            var leader = c.Target.Leader;
            if (!realm.Available(leader) || !c.Applicant.Available)
                return new BlocRelation(null, null, BlocDecisionResult.Pending("Unavailable"));
            int? direct = realm.Relation(c.Applicant.Id, leader);
            // Invitation and final consent use the leader's direct relationship only.
            if (leaderOnly)
                return new BlocRelation(direct, direct, !direct.HasValue ? BlocDecisionResult.Pending("RelationshipPending") :
                    direct < realm.Enemy ? BlocDecisionResult.Block("HostileLeader") : null);
            var members = c.Target.Members.Where(id => id != c.Applicant.Id).ToArray();
            if (direct < realm.Enemy)
                return new BlocRelation(direct, members.Length == 1 ? direct : null, BlocDecisionResult.Block("HostileLeader"));
            if (members.Length == 0 || !members.All(realm.Available))
                return new BlocRelation(direct, null, BlocDecisionResult.Pending("Unavailable"));
            double? overall = members.Length == 1 ? direct :
                members.Length == c.Target.Members.Length ? _aggregate(c) : _aggregate(new BlocContext(realm, c.Applicant,
                new BlocTarget(leader, members, c.Target.Invitation), c.Rules, c.IndependentFraction));
            if (overall.HasValue && (double.IsNaN(overall.Value) || Math.Abs(overall.Value) > 100.00000001))
                return new BlocRelation(direct, null, BlocDecisionResult.Pending("Unavailable"));
            if (overall < realm.Enemy)
                return new BlocRelation(direct, overall, BlocDecisionResult.Block("HostileBloc"));
            return new BlocRelation(direct, overall, direct.HasValue && overall.HasValue
                ? null : BlocDecisionResult.Pending("RelationshipPending"));
        }

        /// <summary>Only a known non-hostile relationship passes this gate.</summary>
        internal BlocDecisionResult Check(BlocContext c) => Evaluate(c).Veto;
    }
}
