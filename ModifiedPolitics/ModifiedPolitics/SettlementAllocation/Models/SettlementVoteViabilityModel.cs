// A turn-local view of weighted votes. Both self retention and outside support use the same projected rank.
using System;
using System.Collections.Generic;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal readonly struct SettlementVoteProjection
    {
        internal SettlementVoteProjection(int votes, int rank, int gap, int limit)
        {
            Votes = votes;
            Rank = rank;
            Gap = gap;
            Limit = limit;
        }

        internal int Votes { get; }
        internal int Rank { get; }
        internal int Gap { get; }
        internal int Limit { get; }
        internal bool Allowed => Votes > 0 && Rank <= 4 && Gap <= Limit;
    }

    internal sealed class SettlementVoteViabilityModel
    {
        // Only four distinct higher scores matter. Rank 5 represents fifth or worse.
        private readonly int[] _leaders = new int[4];
        private readonly int _round;

        /// <summary>Build once after removing the old ballot. Tied camps occupy a single rank.</summary>
        internal SettlementVoteViabilityModel(int round, IEnumerable<int> totals)
        {
            if (round < 1 || round > 3) throw new ArgumentOutOfRangeException(nameof(round));
            _round = round;
            foreach (int score in totals)
            {
                if (score < 0) throw new InvalidOperationException("NegativeCooperationTally");
                int next = score;
                for (int i = 0; i < _leaders.Length && next > 0; i++)
                {
                    if (next == _leaders[i]) break;
                    if (next > _leaders[i]) (next, _leaders[i]) = (_leaders[i], next);
                }
            }
        }

        /// <summary>The target's old tally cannot outrank its own projection after a positive addition.</summary>
        internal SettlementVoteProjection Project(int projectedVotes)
        {
            int rank = 1;
            foreach (int score in _leaders)
                if (score > projectedVotes) rank++;
            int gap = Math.Max(0, _leaders[0] - projectedVotes);
            int basis = rank switch
            {
                2 => _round == 1 ? 3 : 2,
                3 => _round == 3 ? 1 : 2,
                4 => _round == 1 ? 1 : 0,
                _ => 0
            };
            int limit = rank == 5 ? -1 : rank == 1 ? 0 : basis + projectedVotes / 4;
            return new SettlementVoteProjection(projectedVotes, rank, gap, limit);
        }
    }
}
