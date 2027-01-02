// Political assessments are immutable campaign snapshots. Only the cache knows the owner.
// Business types identify occurrences independently of the snapshot's stable stance ID.
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.PoliticalStances.Domain
{
    internal enum PoliticalStanceType { SettlementAllocation, War, Peace, Policy, Office }
    internal enum PoliticalAttitude { Oppose, Neutral, Support }

    internal interface IPoliticalStance
    {
        Guid Id { get; }
        PoliticalStanceType Type { get; }
        CampaignTime CreatedAt { get; }
        CampaignTime EvaluatedAt { get; }
    }

    internal readonly struct StanceOption<T>
    {
        /// <summary>Both threshold boundaries belong to the neutral interval.</summary>
        internal StanceOption(T target, double score, double opposeBelow, double supportAbove)
        {
            if (target is null || double.IsNaN(score) || double.IsInfinity(score) || !(opposeBelow <= supportAbove))
                throw new ArgumentException("InvalidStanceOption");
            Target = target;
            Score = score;
            Attitude = score > supportAbove ? PoliticalAttitude.Support :
                score < opposeBelow ? PoliticalAttitude.Oppose : PoliticalAttitude.Neutral;
        }

        internal T Target { get; }
        internal double Score { get; }
        internal PoliticalAttitude Attitude { get; }
    }

    internal abstract class PoliticalStance<T> : IPoliticalStance
    {
        protected PoliticalStance(CampaignTime now, IEnumerable<StanceOption<T>> options, PoliticalStance<T> previous)
        {
            var snapshot = options.ToArray();
            if (snapshot.Select(o => o.Target).Distinct().Count() != snapshot.Length)
                throw new ArgumentException("DuplicateStanceTarget");
            Options = Array.AsReadOnly(snapshot);
            Id = previous?.Id ?? Guid.NewGuid();
            CreatedAt = previous?.CreatedAt ?? now;
            EvaluatedAt = now;
        }

        public Guid Id { get; }
        public abstract PoliticalStanceType Type { get; }
        public CampaignTime CreatedAt { get; }
        public CampaignTime EvaluatedAt { get; }
        internal IReadOnlyList<StanceOption<T>> Options { get; }
    }
}
