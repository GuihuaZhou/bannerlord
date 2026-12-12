// Configuration publication owns immutable scalar policies only; Campaign start clears all staged and published XML data.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace ModifiedPolitics.ClanInfluence.Config
{
    internal sealed class ClanInfluenceConfigManager
    {
        internal static ClanInfluenceConfigManager Instance { get; } = new ClanInfluenceConfigManager();
        private readonly Dictionary<string, InfluenceDecayPolicy> _pending = new Dictionary<string, InfluenceDecayPolicy>(StringComparer.Ordinal);
        private IReadOnlyDictionary<string, InfluenceDecayPolicy> _published;
        private static readonly string[] RequiredCultures = { "empire", "aserai", "vlandia", "sturgia", "khuzait", "battania", "nord" };
        internal bool IsReady => _published != null;
        internal IEnumerable<InfluenceDecayPolicy> Policies => _published?.Values ?? Enumerable.Empty<InfluenceDecayPolicy>();

        /// <summary>Removes old-campaign data before loading; no partial configuration is visible to the patch.</summary>
        internal void Clear() { _published = null; _pending.Clear(); }

        /// <summary>Stages one fully parsed row; duplicate cultures are configuration errors.</summary>
        internal void Stage(InfluenceDecayPolicy policy)
        {
            if (policy == null || _pending.ContainsKey(policy.CultureId)) throw new InvalidOperationException("DuplicateOrMissingInfluenceCulture");
            _pending.Add(policy.CultureId, policy);
        }

        /// <summary>Publishes the complete validated set atomically, preserving no fallback thresholds.</summary>
        internal void Publish()
        {
            if (RequiredCultures.Any(culture => !_pending.ContainsKey(culture)))
                throw new InvalidOperationException("IncompleteInfluenceCultureConfiguration");
            _published = new ReadOnlyDictionary<string, InfluenceDecayPolicy>(new Dictionary<string, InfluenceDecayPolicy>(_pending, StringComparer.Ordinal));
            _pending.Clear();
        }

        internal bool TryGet(string culture, out InfluenceDecayPolicy policy)
        {
            policy = null;
            return culture != null && _published != null && _published.TryGetValue(culture, out policy);
        }
    }
}
