// Clan development. Detached family facts live only during planning and never enter campaign saves.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ModifiedPolitics.ClanDevelopment.Models
{
    internal sealed class Relative
    {
        internal string Id;
        internal bool Member, Dead, Adult, Protected, Founder, Active, MarriedOutside;
        internal string Block;
        internal int Score;
        internal float Age;
        internal Relative Spouse;
        internal readonly List<Relative> Parents = new List<Relative>();
        internal readonly List<Relative> Former = new List<Relative>();
    }

    internal sealed class Family
    {
        internal Relative Root, Leader;
        internal Relative[] Members;
        internal int Adults, Distance;
    }

    internal sealed class Holding
    {
        internal string Id;
        internal bool Castle, Besieged, Pending;
        internal float Prosperity;
    }

    internal static class ClanSplitSelectionModel
    {
        /// <summary>Choose first, then veto the entire operation if the selected site cannot be gifted.</summary>
        internal static string ChooseLand(bool kingdom, Holding[] sites, out string reason)
        {
            reason = null;
            if (!kingdom || sites.Length < 2) return null;
            var site = sites.OrderByDescending(x => x.Castle).ThenBy(x => x.Prosperity)
                .ThenBy(x => x.Id, StringComparer.Ordinal).First();
            if (site.Besieged) reason = "FiefUnderSiege";
            else if (site.Pending) reason = "FiefPending";
            return site.Id;
        }

        /// <summary>Use both localized display and stable token to avoid reusing a culture name.</summary>
        internal static bool Available(string token, string display, string[] tokens, string[] names) =>
            !string.IsNullOrWhiteSpace(display) && !names.Contains(display) &&
            (string.IsNullOrEmpty(token) || token == "!" || token == "*" || !tokens.Contains(token));

        /// <summary>Return a sentinel when the culture's legal icons are exhausted.</summary>
        internal static int FreeIcon(int[] pool, int[] used) =>
            pool.Where(i => i >= 0 && !used.Contains(i)).OrderBy(i => i).DefaultIfEmpty(-1).First();

        /// <summary>Both adult and total population must remain balanced without splitting households.</summary>
        internal static bool Balanced(int adults, int total, int moving, int size) =>
            adults > 8 && moving >= 2 && size >= 3 && adults - moving >= Math.Max(3, moving)
            && total - size >= Math.Max(4, size);

        internal const int MaxParentContribution = 150000;

        /// <summary>Reject invalid plans before registration and limit payment to the current leader balance.</summary>
        internal static int Payment(int planned, int balance)
        {
            if (planned < 0 || planned > MaxParentContribution)
                throw new ArgumentOutOfRangeException(nameof(planned), planned, "InvalidParentContribution");
            return Math.Min(planned, Math.Max(0, balance));
        }

        /// <summary>Use the leader's available balance and truncate only after widening.</summary>
        internal static int Grant(int gold, int moving, int adults) =>
            (int)Math.Min(MaxParentContribution, (long)Math.Max(0, gold) * moving / adults / 2);

        /// <summary>Walk only ancestral paths leading to living members. Breadth first distances survive pedigree collapse.</summary>
        internal static Family Select(Relative[] graph, out string reason) => Evaluate(graph, null, out reason);

        /// <summary>Expose each household outcome for diagnostics without changing the selection order.</summary>
        internal static Family Evaluate(Relative[] graph, Action<Relative, Relative[], string, Relative> report, out string reason)
        {
            var people = graph.Where(x => x.Member).ToArray();
            int adults = people.Count(x => x.Adult);
            var children = graph.SelectMany(x => x.Parents.Select(parent => new { parent, x }))
                .ToLookup(edge => edge.parent, edge => edge.x);
            var choices = new List<Family>();
            reason = "NoEligibleBranch";
            foreach (var root in graph.Where(x => x.Member || x.Dead).OrderBy(x => x.Id, StringComparer.Ordinal))
            {
                var depth = new Dictionary<Relative, int> { [root] = 0 };
                var queue = new Queue<Relative>();
                queue.Enqueue(root);
                while (queue.Count > 0)
                {
                    var node = queue.Dequeue();
                    foreach (var child in children[node])
                    {
                        if (depth.ContainsKey(child)) continue;
                        depth.Add(child, depth[node] + 1);
                        queue.Enqueue(child);
                    }
                }
                var set = new HashSet<Relative>(depth.Keys.Where(x => x.Member));
                if (set.Count == 0 || string.IsNullOrWhiteSpace(root.Id)) continue;
                foreach (var dead in depth.Keys.Where(x => x.Dead))
                    foreach (var widow in dead.Former.Concat(new[] { dead.Spouse }))
                        if (widow?.Member == true && !widow.MarriedOutside && (widow.Spouse == null || widow.Spouse == dead || set.Contains(widow.Spouse))
                            && (widow.Spouse == dead || widow.Former.Contains(dead) || children[dead].Any(c => c.Parents.Contains(widow))))
                            set.Add(widow);

                // Close current marriages and dependent children only. Never pull in a spouse's ancestors.
                int previous;
                do
                {
                    previous = set.Count;
                    foreach (var person in people)
                    {
                        if (person.Spouse?.Member == true && (set.Contains(person) || set.Contains(person.Spouse)))
                        { set.Add(person); set.Add(person.Spouse); }
                        if (!person.Adult && person.Parents.Any(set.Contains)) set.Add(person);
                    }
                } while (previous != set.Count);
                var ordered = set.OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();
                var protectedMember = ordered.FirstOrDefault(x => x.Protected);
                if (protectedMember != null) { reason = "ProtectedHeir"; report?.Invoke(root, ordered, reason, protectedMember); continue; }
                if (set.Any(x => !x.Adult && x.Parents.Any(p => p.Member && !set.Contains(p))))
                { reason = "FamilyClosureConflict"; report?.Invoke(root, ordered, reason, null); continue; }
                int moving = set.Count(x => x.Adult);
                if (!Balanced(adults, people.Length, moving, set.Count)) { reason = "PopulationImbalance"; report?.Invoke(root, ordered, reason, null); continue; }
                var members = ordered;
                // Temporary conflicts are checked only after ranking the complete structural candidates.
                var leader = members.Where(x => x.Founder && x.Adult)
                    .OrderBy(x => depth.TryGetValue(x, out int d) ? d : int.MaxValue)
                    .ThenByDescending(x => x.Active).ThenByDescending(x => x.Score)
                    .ThenByDescending(x => x.Age).ThenBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();
                if (leader == null) { reason = "NoFounder"; report?.Invoke(root, ordered, reason, null); continue; }
                report?.Invoke(root, ordered, "Eligible", leader);
                choices.Add(new Family { Root = root, Members = members, Leader = leader, Adults = moving,
                    Distance = depth.Where(pair => pair.Key.Member).Min(pair => pair.Value) });
            }
            var result = choices.GroupBy(x => string.Join("\0", x.Members.Select(m => m.Id)))
                .Select(g => g.OrderBy(x => x.Distance).ThenBy(x => x.Root.Id, StringComparer.Ordinal).First())
                .OrderBy(x => Math.Abs(adults - x.Adults - 8)).ThenByDescending(x => x.Members.Length)
                .ThenBy(x => x.Root.Id, StringComparer.Ordinal).FirstOrDefault();
            if (result != null) reason = null;
            return result;
        }
    }
}
