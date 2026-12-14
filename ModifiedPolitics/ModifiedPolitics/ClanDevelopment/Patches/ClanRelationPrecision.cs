// Clan development. Install only on observed native truncation. History remains campaign-owned.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using ModifiedPolitics.ClanDevelopment.Behaviors;
using ModifiedPolitics.ClanDevelopment.Services;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.ClanDevelopment.Patches
{
    internal static class ClanRelationPrecision
    {
        private const string Owner = "com.mod.ModifiedPolitics.ClanRelationPrecision";

        /// <summary>Reject empty sets, genuine declines, indirect relatives and unrelated clans in either order.</summary>
        internal static bool Correctable(ClanLineageService history, string a, string b, int value, IEnumerable<int> pairs)
        {
            if (value != 99 || history == null || a == b ||
                !(history.TryGetParentClanId(a, out var first) && first == b ||
                  history.TryGetParentClanId(b, out var second) && second == a)) return false;
            bool any = false;
            foreach (int pair in pairs)
            {
                if (pair != 100) return false;
                any = true;
            }
            return any;
        }

        private static IEnumerable<int> Contributions(Clan a, Clan b)
        {
            int age = Campaign.Current.Models.AgeModel.HeroComesOfAge;
            foreach (var left in a.AliveLords)
                if (left.Age > age)
                    foreach (var right in b.AliveLords)
                        if (right.Age > age) yield return left.GetBaseHeroRelation(right);
        }

        /// <summary>Probe on creation and on loading historical pairs. Never write personal relations here.</summary>
        internal static int Observe(Clan a, Clan b, ClanDevelopmentBehavior behavior)
        {
            int value = FactionManager.GetRelationBetweenClans(a, b);
            if (value != 99 || !Correctable(behavior.Lineages, a.StringId, b.StringId, value, Contributions(a,b))) return value;
            try
            {
                var target = AccessTools.Method(typeof(FactionManager), nameof(FactionManager.GetRelationBetweenClans),
                    new[] { typeof(Clan), typeof(Clan) });
                if (target == null || target.ReturnType != typeof(int)) throw new MissingMethodException();
                if (Harmony.GetPatchInfo(target)?.Owners.Contains(Owner) != true)
                    new Harmony(Owner).Patch(target, postfix: new HarmonyMethod(typeof(ClanRelationPrecision), nameof(Postfix)));
                return FactionManager.GetRelationBetweenClans(a, b);
            }
            catch (Exception ex)
            {
                behavior.ReportSystem("RelationPrecisionUnavailable: " + ex.GetType().Name);
                return value;
            }
        }

        /// <summary>Preserve the native result unless all current weighted inputs still equal the cap.</summary>
        private static void Postfix(Clan __0, Clan __1, ref int __result)
        {
            if (__result != 99 || Campaign.Current == null) return;
            var behavior = ClanDevelopmentBehavior.Current;
            if (behavior == null) return;
            try
            {
                if (Correctable(behavior.Lineages, __0.StringId, __1.StringId, __result, Contributions(__0,__1)))
                    __result = 100;
            }
            catch (Exception ex) { behavior.ReportSystem("RelationPrecisionSkipped: " + ex.GetType().Name); }
        }
    }
}
