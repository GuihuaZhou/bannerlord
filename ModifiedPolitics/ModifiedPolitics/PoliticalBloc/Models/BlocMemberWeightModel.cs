// Read-only political voice for one roster. Political power itself remains owned by the realm snapshot.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Config;
using ModifiedPolitics.PoliticalBloc.Domain;

namespace ModifiedPolitics.PoliticalBloc.Models
{
    public static class BlocMemberWeightModel
    {
        /// <summary>Normalize a snapshot of clan power after exclusions. Never use voice as kingdom power.</summary>
        public static IReadOnlyDictionary<string, double> GetMemberWeights(IReadOnlyDictionary<string, double> power,
            string leader, bool royal, string excludedClan = null) =>
            Normalize(power, leader, royal, excludedClan, BlocConfiguration.Current.Scores);

        /// <summary>Query a previously normalized roster, returning zero for nonmembers.</summary>
        public static double GetMemberWeight(IReadOnlyDictionary<string, double> weights, string clan) =>
            weights.TryGetValue(clan, out var value) ? value : 0;

        /// <summary>Apply a score once per member, preserving a missing measurement as unknown.</summary>
        public static double? EvaluateWeighted(IReadOnlyDictionary<string, double> weights, Func<string, double?> evaluate)
        {
            if (weights.Count == 0) return null;
            double result = 0;
            foreach (var entry in weights)
            {
                var score = evaluate(entry.Key);
                if (!score.HasValue) return null;
                result += entry.Value * score.Value;
            }
            return result;
        }

        /// <summary>When all power is zero, only identity multipliers distinguish members.</summary>
        internal static IReadOnlyDictionary<string, double> Normalize(IReadOnlyDictionary<string, double> power,
            string leader, bool royal, string excluded, BlocScoring s)
        {
            double multiplier = royal ? s.RoyalLeaderMultiplier : s.LeaderMultiplier;
            var result = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var item in power)
            {
                if (item.Key == excluded) continue;
                if (item.Value < 0 || double.IsNaN(item.Value) || double.IsInfinity(item.Value))
                    throw new ArgumentOutOfRangeException(nameof(power));
                result.Add(item.Key, Math.Pow(item.Value, s.PowerExponent) * (item.Key == leader ? multiplier : 1));
            }
            double total = result.Values.Sum();
            foreach (var id in result.Keys.ToArray())
                result[id] = total > 0 ? result[id] / total :
                    (id == leader ? multiplier : 1) / (result.Count + (result.ContainsKey(leader) ? multiplier - 1 : 0));
            return new ReadOnlyDictionary<string, double>(result);
        }

        /// <summary>Subtract the hostility boundary before averaging to keep exact boundary ties neutral.</summary>
        internal static double? AggregateRelation(BlocContext c) =>
            c.Realm.Enemy + EvaluateWeighted(c.Weights, id => c.Realm.Relation(c.Applicant.Id, id) - c.Realm.Enemy);
    }
}
