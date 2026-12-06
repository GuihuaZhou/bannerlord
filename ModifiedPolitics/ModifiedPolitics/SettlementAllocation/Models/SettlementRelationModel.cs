// Fief relationships are planned from validated votes; only the resolution service writes native relations.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal static class SettlementRelationModel
    {
        /// <summary>Uses the standard vote tier regardless of commitment or actual influence charged.</summary>
        internal static int VoteDelta(int weight, bool supports) =>
            (supports ? 1 : -1) * Basis(weight);

        private static int Basis(int weight) => SettlementOverrideCostModel.Investment(weight) / 20;

        internal static int ClampDelta(long delta) => (int)Math.Max(-10, Math.Min(10, delta));

        /// <summary>Clips a planned change against live native bounds and rejects corrupt baseline values.</summary>
        internal static int ClampTarget(int before, int delta)
        {
            if (before < -100 || before > 100)
                throw new InvalidOperationException("Invalid native relationship baseline.");

            return (int)Math.Max(-100, Math.Min(100, before + (long)delta));
        }

        /// <summary>Captures the original leaders and computes a single immutable plan after the ruling is final.</summary>
        internal static IReadOnlyList<SettlementRelationChange> Calculate(SettlementElectionResult election,
            IReadOnlyList<ClanVote> votes, Clan ruler, Clan recipient, bool overriding)
        {
            var settlement = election.Decision.Settlement;
            if (!settlement.IsTown && !settlement.IsCastle)
                throw new InvalidOperationException("Relationship settlement requires a town or castle.");

            return Calculate(election.ClaimantClans, votes, ruler, recipient, settlement.IsTown, overriding, clan =>
            {
                var leader = clan.Leader;
                if (leader == null || leader.IsDead || leader.Clan != clan)
                    throw new InvalidOperationException("Invalid clan leader for fief relationship settlement: " + clan.Name);
                return leader;
            });
        }

        /// <summary>Accumulates all three sources by unordered hero identity before applying the per-decision limit.</summary>
        internal static IReadOnlyList<SettlementRelationChange> Calculate(IReadOnlyList<Clan> claimants,
            IReadOnlyList<ClanVote> votes, Clan ruler, Clan recipient, bool town, bool overriding, Func<Clan, Hero> leader)
        {
            var pairs = new Dictionary<(Hero First, Hero Second), (long Vote, long Royal, long Grant)>();
            var identities = new Dictionary<string, Hero>(StringComparer.Ordinal);

            void Add(Clan from, Clan to, int ordinary, int royal, int grant)
            {
                if (from == to || (ordinary == 0 && royal == 0 && grant == 0))
                    return;

                var first = leader(from);
                var second = leader(to);
                if (ReferenceEquals(first, second))
                    return;

                var key = string.CompareOrdinal(first.StringId, second.StringId) < 0 ? (first, second) : (second, first);
                foreach (var hero in new[] { first, second })
                {
                    if (string.IsNullOrEmpty(hero.StringId) ||
                        (identities.TryGetValue(hero.StringId, out var existing) && !ReferenceEquals(existing, hero)))
                        throw new InvalidOperationException("Ambiguous hero identity in fief relationship settlement.");
                    identities[hero.StringId] = hero;
                }

                pairs.TryGetValue(key, out var previous);
                pairs[key] = (previous.Vote + ordinary, previous.Royal + royal, previous.Grant + grant);
            }

            Add(ruler, recipient, 0, 0, town ? 10 : 5);
            foreach (var vote in votes)
            {
                if (vote.VoteWeight == 0)
                    continue;
                foreach (var candidate in claimants)
                    Add(vote.Voter, candidate, VoteDelta(vote.VoteWeight, vote.Target == candidate), 0, 0);

                if (vote.Voter == recipient)
                    continue;

                int basis = Basis(vote.VoteWeight);
                int royal = vote.Target == recipient ? (town ? 2 : 1) * basis :
                    overriding ? -basis : vote.Voter == vote.Target && claimants.Contains(vote.Voter) ? -vote.VoteWeight : 0;
                Add(ruler, vote.Voter, 0, royal, 0);
            }

            return Array.AsReadOnly(pairs.OrderBy(pair => pair.Key.First.StringId, StringComparer.Ordinal)
                .ThenBy(pair => pair.Key.Second.StringId, StringComparer.Ordinal)
                .Select(pair => new SettlementRelationChange(pair.Key.First, pair.Key.Second, pair.Value.Vote,
                    pair.Value.Royal, pair.Value.Grant, ClampDelta(pair.Value.Vote + pair.Value.Royal + pair.Value.Grant)))
                .Where(change => change.Delta != 0).ToArray());
        }
    }
}
