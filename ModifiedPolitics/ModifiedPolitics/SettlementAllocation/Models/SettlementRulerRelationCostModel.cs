// Royal political scoring compares effective native relation changes; it cannot alter influence costs or campaign state.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal static class SettlementRulerRelationCostModel
    {
        internal const double Conversion = 5;
        internal const double MinWeight = 0.5;
        internal const double MaxWeight = 2;

        /// <summary>Bounds the frozen pre-award relative strength, without normalizing away opposition headcount.</summary>
        internal static double Weight(double strength)
        {
            if (double.IsNaN(strength) || double.IsInfinity(strength) || strength < 0)
                throw new ArgumentOutOfRangeException(nameof(strength));
            return Math.Max(MinWeight, Math.Min(MaxWeight, strength));
        }

        /// <summary>Reads each relevant actual relationship once and evaluates only ruler pairs in O(MN), using settlement's rules.</summary>
        internal static Dictionary<Clan, SettlementRulerRelationAssessment> Evaluate(IReadOnlyList<Clan> eligible,
            IReadOnlyList<Clan> claimants, IReadOnlyList<ClanVote> votes, Clan ruler, IReadOnlyList<Clan> candidates,
            Clan baseline, IReadOnlyList<Clan> highest, bool town, Func<Clan, int> relation, Func<Clan, double> strength)
        {
            var result = new Dictionary<Clan, SettlementRulerRelationAssessment>();
            if (baseline == null)
            {
                foreach (var candidate in candidates) result.Add(candidate, new SettlementRulerRelationAssessment(Array.Empty<SettlementRulerRelationDetail>(), 0));
                return result;
            }
            var highestSet = new HashSet<Clan>(highest);
            var candidateSet = new HashSet<Clan>(candidates);
            var claimantSet = new HashSet<Clan>(claimants);
            var ballots = votes.Where(vote => vote.VoteWeight > 0).ToDictionary(vote => vote.Voter);
            ballots.TryGetValue(ruler, out var rulerVote);
            var others = eligible.Where(clan => clan != ruler).Distinct().OrderBy(clan => clan.StringId, StringComparer.Ordinal)
                .Where(clan => ballots.ContainsKey(clan) || candidateSet.Contains(clan)).ToArray();
            var before = others.ToDictionary(clan => clan, relation);
            var weights = others.ToDictionary(clan => clan, clan => Weight(strength(clan)));
            (int Ordinary, int Royal, int Grant) Pair(Clan other, Clan recipient)
            {
                ballots.TryGetValue(other, out var ballot);
                return SettlementRelationModel.RulerPair(rulerVote, ballot, ruler, other, recipient, town,
                    !highestSet.Contains(recipient), claimantSet);
            }
            int Effective(Clan other, (int Ordinary, int Royal, int Grant) pair) =>
                SettlementRelationModel.ClampTarget(before[other], SettlementRelationModel.ClampDelta((long)pair.Ordinary + pair.Royal + pair.Grant)) - before[other];
            var baselineDeltas = others.ToDictionary(clan => clan, clan => Effective(clan, Pair(clan, baseline)));
            foreach (var candidate in candidates)
            {
                var details = others.Select(other =>
                {
                    var pair = Pair(other, candidate);
                    return new SettlementRulerRelationDetail(other, before[other], weights[other], pair.Ordinary, pair.Royal, pair.Grant,
                        baselineDeltas[other], Effective(other, pair));
                }).ToArray();
                result.Add(candidate, new SettlementRulerRelationAssessment(details,
                    candidate == baseline ? 0 : Conversion * details.Sum(detail => detail.WeightedLoss)));
            }
            return result;
        }
    }
}
