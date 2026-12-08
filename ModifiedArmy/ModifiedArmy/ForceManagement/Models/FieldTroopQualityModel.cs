// Field troop quality policy. Rosters remain authoritative and untouched;
// this model only evaluates regular troops for optimization comparisons.
using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Roster;

namespace ModifiedArmy.ForceManagement.Models
{
    public sealed class TroopQualityResult
    {
        public int RegularCount { get; internal set; }
        public int LowCount { get; internal set; }
        public int MiddleCount { get; internal set; }
        public int HighCount { get; internal set; }
        public long QualityTotal { get; internal set; }
        public float AverageQuality => RegularCount <= 0 ? 0f :
            QualityTotal / (float)RegularCount;
        public IReadOnlyDictionary<int, int> TierCounts { get; internal set; }
    }

    public static class FieldTroopQualityModel
    {
        public static int GetTierScore(CharacterObject troop)
        {
            int tier = troop?.Tier ?? 0;
            if (tier <= 1) return 10;
            if (tier == 2) return 20;
            if (tier == 3) return 40;
            if (tier == 4) return 65;
            if (tier == 5) return 85;
            return 100;
        }

        public static TroopQualityResult EvaluateRoster(TroopRoster roster)
        {
            var tiers = new Dictionary<int, int>();
            var result = new TroopQualityResult { TierCounts = tiers };
            if (roster == null) return result;
            foreach (TroopRosterElement element in roster.GetTroopRoster())
            {
                CharacterObject troop = element.Character;
                int count = Math.Max(0, element.Number);
                if (troop == null || troop.IsHero || count <= 0) continue;
                int tier = troop.Tier;
                int score = GetTierScore(troop);
                result.RegularCount += count;
                result.QualityTotal += (long)count * score;
                tiers[tier] = tiers.TryGetValue(tier, out int old) ?
                    old + count : count;
                if (tier <= 3) result.LowCount += count;
                else if (tier == 4) result.MiddleCount += count;
                else result.HighCount += count;
            }
            return result;
        }
    }
}
