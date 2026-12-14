// Queries the behavior-owned parent ledger; registration is internal and is used only after verified split writes.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.ClanDevelopment.Domain;
using TaleWorlds.CampaignSystem;
namespace ModifiedPolitics.ClanDevelopment.Services
{
    public sealed class ClanLineageService
    {
        private readonly Dictionary<string, ClanLineageData> _records;
        private readonly Func<string, bool> _currentClanExists;
        internal ClanLineageService(Dictionary<string, ClanLineageData> records, Func<string, bool> currentClanExists)
        { _records = records; _currentClanExists = currentClanExists; }

        private static bool Id(string id) => !string.IsNullOrWhiteSpace(id);
        private static bool Valid(ClanLineageData data) => data != null && Id(data.ParentClanId) &&
            Id(data.BranchRootHeroId) && Id(data.FoundingLeaderHeroId) && data.FoundedTime.ToDays >= 0 &&
            !double.IsNaN(data.FoundedTime.ToDays) && !double.IsInfinity(data.FoundedTime.ToDays);
        private bool Known(string id) => Id(id) && (_records.ContainsKey(id) || _currentClanExists(id) ||
            _records.Values.Any(row => Valid(row) && row.ParentClanId == id));

        /// <summary>Iteratively validates a complete chain; invalid history remains saved but cannot masquerade as a root.</summary>
        private bool TryPath(string id, out List<string> path)
        {
            path = new List<string>();
            if (!Known(id)) return false;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            while (true)
            {
                if (!Id(id) || !seen.Add(id)) return false;
                path.Add(id);
                if (!_records.TryGetValue(id, out var row)) return true;
                if (!Valid(row)) return false;
                id = row.ParentClanId;
            }
        }

        /// <summary>Returns a detached metadata copy only for a valid chain.</summary>
        public bool TryGetLineageRecord(string clanId, out ClanLineageData record)
        {
            record = null;
            if (!TryPath(clanId, out _) || !_records.TryGetValue(clanId, out var row)) return false;
            record = row.Copy(); return true;
        }
        /// <summary>Historical parent IDs need not resolve to a living native clan.</summary>
        public bool TryGetParentClanId(string clanId, out string parentId)
        { parentId = null; if (!TryGetLineageRecord(clanId, out var row)) return false; parentId = row.ParentClanId; return true; }
        /// <summary>Unknown IDs and cyclic chains have no queryable root.</summary>
        public bool TryGetRootClanId(string clanId, out string rootId)
        { rootId = null; if (!TryPath(clanId, out var path)) return false; rootId = path[path.Count - 1]; return true; }
        /// <summary>Roots are generation zero; generation counts authoritative parent edges.</summary>
        public bool TryGetBranchGeneration(string clanId, out int generation)
        { generation = 0; if (!TryPath(clanId, out var path)) return false; generation = path.Count - 1; return true; }
        /// <summary>Returns a sorted detached array, excluding malformed branches.</summary>
        public IReadOnlyList<string> GetDirectBranchIds(string clanId)
        {
            if (!TryPath(clanId, out _)) return Array.Empty<string>();
            return _records.Where(pair => pair.Value?.ParentClanId == clanId && TryPath(pair.Key, out _))
                .Select(pair => pair.Key).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        }
        /// <summary>Traverses iteratively with a visited set, never recursing through corrupt save data.</summary>
        public IReadOnlyList<string> GetAllDescendantClanIds(string clanId)
        {
            var result = new HashSet<string>(StringComparer.Ordinal);
            if (!TryPath(clanId, out _)) return Array.Empty<string>();
            var pending = new Stack<string>(); pending.Push(clanId);
            while (pending.Count > 0)
                foreach (var child in GetDirectBranchIds(pending.Pop()))
                    if (result.Add(child)) pending.Push(child);
            return result.OrderBy(id => id, StringComparer.Ordinal).ToArray();
        }
        /// <summary>Finds the nearest shared parent, including a known node itself.</summary>
        public bool TryGetCommonAncestorId(string a, string b, out string commonId)
        {
            commonId = null;
            if (!TryPath(a, out var first) || !TryPath(b, out var second)) return false;
            var ancestors = new HashSet<string>(second, StringComparer.Ordinal);
            commonId = first.FirstOrDefault(ancestors.Contains); return commonId != null;
        }
        /// <summary>Political kingdom and survival do not alter historical lineage.</summary>
        public bool IsSameLineage(string a, string b) => TryGetRootClanId(a, out var rootA) &&
            TryGetRootClanId(b, out var rootB) && rootA == rootB;
        /// <summary>A node is never its own strict descendant.</summary>
        public bool IsDescendantClan(string clanId, string ancestorId) => clanId != ancestorId &&
            TryPath(clanId, out var path) && TryPath(ancestorId, out _) && path.Contains(ancestorId);

        /// <summary>Future split integration only: validates everything before one insert; identical replay is a no-op.</summary>
        internal bool TryRegisterLineage(string childId, string parentId, string rootHeroId, string leaderHeroId,
            CampaignTime time, out string reason)
        {
            reason = "InvalidLineageInput";
            var proposed = new ClanLineageData { ParentClanId = parentId, BranchRootHeroId = rootHeroId,
                FoundingLeaderHeroId = leaderHeroId, FoundedTime = time };
            if (!Id(childId) || childId == parentId || !Valid(proposed)) return false;
            if (_records.TryGetValue(childId, out var old))
            {
                if (Valid(old) && old.ParentClanId == parentId && old.BranchRootHeroId == rootHeroId &&
                    old.FoundingLeaderHeroId == leaderHeroId && old.FoundedTime.Equals(time) && TryPath(childId, out _))
                { reason = null; return true; }
                reason = "ConflictingLineageRecord"; return false;
            }
            if (!_currentClanExists(childId)) { reason = "UnknownChildClan"; return false; }
            if (_records.Values.Any(row => row != null && row.ParentClanId == childId))
            { reason = "HistoricalIdCollision"; return false; }
            if (!TryPath(parentId, out var path) || path.Contains(childId)) { reason = "InvalidParentChain"; return false; }
            _records.Add(childId, proposed); reason = null; return true;
        }

        /// <summary>Validation reports corruption without deleting or repairing authoritative history.</summary>
        internal string[] InvalidRecordIds() => _records.Keys.Where(id => !TryPath(id, out _)).OrderBy(id => id, StringComparer.Ordinal).ToArray();
    }
}
