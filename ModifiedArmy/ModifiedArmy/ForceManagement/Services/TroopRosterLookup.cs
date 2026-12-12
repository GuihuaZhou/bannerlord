// Force-management roster reads. The supplied live roster remains authoritative;
// this helper never repairs batches, changes counts, or introduces saved state.
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Roster;

namespace ModifiedArmy.ForceManagement.Services
{
    internal static class TroopRosterLookup
    {
        /// <summary>Returns false for a missing row before any Character-dependent getter is read.
        /// A default TroopRosterElement is not safe to query for wounded counts.</summary>
        internal static bool TryGet(IEnumerable<TroopRosterElement> rows,
            CharacterObject troop, out TroopRosterElement row)
        {
            row = default;
            if (rows == null || troop == null) return false;
            foreach (var candidate in rows)
            {
                if (candidate.Character == null || candidate.Character != troop) continue;
                if (candidate.Number < 0 ||
                    (troop.IsHero && troop.HeroObject == null)) return false;
                row = candidate;
                return true;
            }
            return false;
        }
    }
}
