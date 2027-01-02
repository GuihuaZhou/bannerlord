// One campaign's formal assessments. Business services own matching and expose only
// attitudes to other clans. Simulations never receive this mutable cache.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.PoliticalStances.Domain;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.PoliticalStances.Services
{
    internal sealed class PoliticalStanceCache
    {
        private readonly Dictionary<Clan, List<IPoliticalStance>> _stances = new Dictionary<Clan, List<IPoliticalStance>>();

        /// <summary>Look up a business occurrence without creating an owner or evaluating options.</summary>
        internal T Find<T>(Clan owner, Func<T, bool> matches) where T : class, IPoliticalStance =>
            owner != null && _stances.TryGetValue(owner, out var list) ? list.OfType<T>().FirstOrDefault(matches) : null;

        /// <summary>Unknown owner, occurrence and target all mean unknown, even for a neutral-only issue.</summary>
        internal PoliticalAttitude? Attitude<T, TTarget>(Clan owner, Func<T, bool> matches, TTarget target)
            where T : PoliticalStance<TTarget>
        {
            var stance = Find(owner, matches);
            if (stance != null)
                foreach (var option in stance.Options)
                    if (EqualityComparer<TTarget>.Default.Equals(option.Target, target)) return option.Attitude;
            return null;
        }

        /// <summary>Evaluate only on a miss or explicit refresh. Publish a complete replacement in the original slot.</summary>
        internal T Ensure<T>(Clan owner, Func<T, bool> matches, Func<T, T> evaluate, bool refresh = false)
            where T : class, IPoliticalStance
        {
            var old = Find(owner, matches);
            if (old != null && !refresh) return old;
            var next = evaluate(old);
            if (next == null || !matches(next) || old != null && next.Id != old.Id)
                throw new InvalidOperationException("InvalidStanceReplacement");
            if (!_stances.TryGetValue(owner, out var list))
                _stances.Add(owner, list = new List<IPoliticalStance>());
            if (old == null) list.Add(next);
            else list[list.IndexOf(old)] = next;
            return next;
        }

        /// <summary>Snapshot before processing events that can replace or remove entries.</summary>
        internal T[] All<T>() where T : IPoliticalStance => _stances.Values.SelectMany(list => list).OfType<T>().ToArray();

        /// <summary>Drop matching owner/issue pairs and release empty clan keys.</summary>
        internal void Remove<T>(Func<Clan, T, bool> matches) where T : IPoliticalStance
        {
            foreach (var owner in _stances.Keys.ToArray())
            {
                var list = _stances[owner];
                list.RemoveAll(s => s is T typed && matches(owner, typed));
                if (list.Count == 0) _stances.Remove(owner);
            }
        }

        /// <summary>Campaign load discards all derived state before restoring authoritative data.</summary>
        internal void Clear() => _stances.Clear();
    }
}
