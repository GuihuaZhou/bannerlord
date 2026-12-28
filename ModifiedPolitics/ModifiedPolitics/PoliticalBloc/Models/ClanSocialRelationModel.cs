// The weekly realm owns clan relations. Classify each third party once per comparison, including bloc members.
using ModifiedPolitics.PoliticalBloc.Domain;

namespace ModifiedPolitics.PoliticalBloc.Models
{
    internal enum SocialTie { Ordinary, Enemy, Friend }

    internal static class ClanSocialRelationModel
    {
        /// <summary>Exactly the two boundaries remain ordinary relations.</summary>
        internal static SocialTie Classify(int relation, int enemy, double friend) =>
            relation < enemy ? SocialTie.Enemy : relation > friend ? SocialTie.Friend : SocialTie.Ordinary;

        /// <summary>Missing evidence never counts as a tie. Each category has its own power curve.</summary>
        internal static (double Enemies, double Friends, double Conflict, int Unknown) Compare(
            ClanObservation a, ClanObservation b, BlocContext c, PairEvidence evidence)
        {
            double enemies = 0, friends = 0, conflict = 0;
            int unknown = 0;
            var realm = c.Realm;
            var s = c.Rules.Scores;
            foreach (var third in realm.Clans.Values)
            {
                if (third.Id == a.Id || third.Id == b.Id) continue;
                int? left = realm.Relation(a.Id, third.Id), right = realm.Relation(b.Id, third.Id);
                if (!left.HasValue || !right.HasValue) { unknown++; continue; }
                var x = Classify(left.Value, realm.Enemy, s.FriendAbove);
                var y = Classify(right.Value, realm.Enemy, s.FriendAbove);
                if (x == SocialTie.Ordinary || y == SocialTie.Ordinary) continue;
                if (x != y) conflict += third.Power;
                else if (x == SocialTie.Enemy) enemies += third.Power;
                else friends += third.Power;
                evidence?.Ties.Add((third.Id, left.Value, right.Value, x != y ? "Rivalries" :
                    x == SocialTie.Enemy ? "Enemies" : "Friends"));
            }
            return (enemies, friends, conflict, unknown);
        }
    }
}
