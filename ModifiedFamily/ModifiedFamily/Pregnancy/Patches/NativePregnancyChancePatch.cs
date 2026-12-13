// Minimal default-model adapter; native behavior owns pregnancy execution and all save state.
using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using ModifiedFamily.Pregnancy.Behaviors;
using ModifiedFamily.Pregnancy.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.GameComponents;
namespace ModifiedFamily.Pregnancy.Patches
{
    [HarmonyPatch(typeof(DefaultPregnancyModel), nameof(DefaultPregnancyModel.GetDailyChanceOfPregnancyForHero), new[] { typeof(Hero) })]
    internal static class NativePregnancyChancePatch
    {
        private static readonly MethodInfo Target = AccessTools.DeclaredMethod(typeof(DefaultPregnancyModel),
            nameof(DefaultPregnancyModel.GetDailyChanceOfPregnancyForHero), new[] { typeof(Hero) });
        private static readonly MethodInfo PrefixMethod = AccessTools.DeclaredMethod(typeof(NativePregnancyChancePatch), nameof(Prefix));

        /// <summary>Reads the current campaign on every call and detects patches installed after our own startup.</summary>
        internal static bool CheckCompatibility()
        {
            var campaign = TaleWorlds.CampaignSystem.Campaign.Current; var models = campaign?.Models; var model = models?.PregnancyModel;
            var info = Target == null ? null : Harmony.GetPatchInfo(Target);
            bool installed = info?.Prefixes.Any(patch => patch.PatchMethod == PrefixMethod) == true;
            string reason = !installed ? "PregnancyPatchNotInstalled" : model == null ? "MissingPregnancyModel" :
                model.GetType() != typeof(DefaultPregnancyModel) ? "UnsupportedPregnancyModel: " + model.GetType().FullName : null;
            if (reason == null)
            {
                var conflicts = info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers).Concat(info.Finalizers)
                    .Where(patch => patch.PatchMethod != PrefixMethod).ToArray();
                if (conflicts.Length > 0)
                    reason = "ConflictingHarmonyPatch: owners=" + string.Join(",", conflicts.Select(patch => patch.owner).Distinct());
            }
            if (reason == null) return true;
            PregnancyDiagnosticsBehavior.Current?.ReportSystem(reason); return false;
        }

        /// <summary>All valid female couples use one policy; incomplete default-model inputs return zero before unsafe native reads.</summary>
        private static bool Prefix(DefaultPregnancyModel __instance, Hero hero, ref float __result)
        {
            if (!CheckCompatibility()) return true;
            var campaign = TaleWorlds.CampaignSystem.Campaign.Current; var models = campaign?.Models;
            if (!ReferenceEquals(models?.PregnancyModel, __instance)) return true;
            Clan clan = null;
            try
            {
                if (hero == null) { __result = 0; return false; }
                clan = hero.Clan;
                var spouse = hero.Spouse;
                var character = hero.CharacterObject;
                var spouseCharacter = spouse?.CharacterObject;
                var children = hero.Children;
                float age = hero.Age;
                // Spouse age is only an input-sanity check, never a fertility parameter.
                float spouseAge = spouse?.Age ?? float.NaN;
                var perk = DefaultPerks.Charm.Virile;
                if (spouse == null || character == null || spouseCharacter == null ||
                    children == null || !hero.IsAlive || !spouse.IsAlive || character.IsTemplate || spouseCharacter.IsTemplate ||
                    hero.HeroDeveloper == null || spouse.HeroDeveloper == null || perk == null ||
                    float.IsNaN(age) || float.IsInfinity(age) || age < 0 ||
                    float.IsNaN(spouseAge) || float.IsInfinity(spouseAge) || spouseAge < 0)
                {
                    __result = 0; PregnancyDiagnosticsBehavior.Current?.ReportInput(clan, hero, "IncompletePregnancyInput"); return false;
                }
                // Native daily ticks already select women; retain unrelated direct male-query semantics.
                if (!hero.IsFemale) { PregnancyDiagnosticsBehavior.Current?.ClearInput(clan, hero); return true; }
                int childCount = CurrentCoupleChildrenModel.Count(hero, spouse);
                int historicalCount = children.Count(child => child != null);
                bool virile = hero.GetPerkValue(perk) || spouse.GetPerkValue(perk);
                __result = AiPregnancyChanceModel.Calculate(age, childCount, virile, perk.PrimaryBonus);
                PregnancyDiagnosticsBehavior.Current?.ClearInput(clan, hero);
                PregnancyDiagnosticsBehavior.Current?.ReportCalculation(hero, spouse, age, historicalCount, childCount, virile, perk.PrimaryBonus, __result);
                return false;
            }
            catch (Exception exception) when (exception is NullReferenceException || exception is InvalidOperationException || exception is ArgumentException)
            {
                __result = 0;
                PregnancyDiagnosticsBehavior.Current?.ReportInput(clan, hero, "PregnancyInputReadFailed: " + exception);
                return false;
            }
        }
    }
}
