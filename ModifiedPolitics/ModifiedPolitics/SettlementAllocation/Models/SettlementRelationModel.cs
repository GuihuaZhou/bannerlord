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

        /// <summary>Uses both final ballots; candidates who abstain receive no ordinary support relationship.</summary>
        internal static int OrdinaryPairDelta(ClanVote first, ClanVote second) => first == null || second == null ||
            first.Voter == second.Voter || first.VoteWeight == 0 || second.VoteWeight == 0 ? 0 :
            (first.Target == second.Target ? 1 : -1) * (Basis(first.VoteWeight) + Basis(second.VoteWeight));

        /// <summary>Preserves the royal response to the final ballot independently of ordinary camp relations.</summary>
        internal static int RoyalDelta(ClanVote vote, Clan recipient, bool town, bool overriding, IReadOnlyCollection<Clan> claimants) =>
            vote == null || vote.VoteWeight == 0 || vote.Voter == recipient ? 0 : vote.Target == recipient ?
            (town ? 2 : 1) * Basis(vote.VoteWeight) : overriding ? -Basis(vote.VoteWeight) :
            vote.Voter == vote.Target && claimants.Contains(vote.Voter) ? -vote.VoteWeight : 0;

        /// <summary>Shares the exact grant rule between full settlement and ruler-only previews.</summary>
        internal static int GrantDelta(Clan ruler, Clan other, Clan recipient, bool town) =>
            ruler != other && other == recipient ? town ? 10 : 5 : 0;

        /// <summary>Predicts one royal pair from the same three sources used by Calculate, without constructing N-squared plans.</summary>
        internal static (int Ordinary, int Royal, int Grant) RulerPair(ClanVote rulerVote, ClanVote otherVote,
            Clan ruler, Clan other, Clan recipient, bool town, bool overriding, IReadOnlyCollection<Clan> claimants) =>
            (OrdinaryPairDelta(rulerVote, otherVote), RoyalDelta(otherVote, recipient, town, overriding, claimants),
                GrantDelta(ruler, other, recipient, town));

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
            var positive = votes.Where(vote => vote.VoteWeight > 0).ToArray();
            for (int first = 0; first < positive.Length; first++)
                for (int second = first + 1; second < positive.Length; second++)
                    Add(positive[first].Voter, positive[second].Voter, OrdinaryPairDelta(positive[first], positive[second]), 0, 0);
            foreach (var vote in positive)
            {
                Add(ruler, vote.Voter, 0, RoyalDelta(vote, recipient, town, overriding, claimants), 0);
            }

            return Array.AsReadOnly(pairs.OrderBy(pair => pair.Key.First.StringId, StringComparer.Ordinal)
                .ThenBy(pair => pair.Key.Second.StringId, StringComparer.Ordinal)
                .Select(pair => new SettlementRelationChange(pair.Key.First, pair.Key.Second, pair.Value.Vote,
                    pair.Value.Royal, pair.Value.Grant, ClampDelta(pair.Value.Vote + pair.Value.Royal + pair.Value.Grant)))
                .Where(change => change.Delta != 0).ToArray());
        }
    }
}
