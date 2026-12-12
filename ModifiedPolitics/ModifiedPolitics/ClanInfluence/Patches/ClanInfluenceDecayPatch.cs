// Minimal adapter preserves native political income and its single daily settlement; no influence actions belong in this patch.
using System;
using HarmonyLib;
using ModifiedPolitics.ClanInfluence.Behaviors;
using ModifiedPolitics.ClanInfluence.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;

namespace ModifiedPolitics.ClanInfluence.Patches
{
    [HarmonyPatch(typeof(DefaultClanPoliticsModel), nameof(DefaultClanPoliticsModel.CalculateInfluenceChange), new Type[] { typeof(Clan), typeof(bool) })]
    internal static class ClanInfluenceDecayPatch
    {
        /// <summary>Shares the same read-only result for tooltip and daily evaluation; native actions apply it once later.</summary>
        [HarmonyPostfix]
        private static void ApplyDecay(Clan clan, ref ExplainedNumber __result)
        {
            if (!ClanInfluenceDecayModel.TryEvaluate(clan, out var evaluation, out var reason))
            {
                ClanInfluenceDiagnosticsBehavior.Current?.ObserveProblem(clan, reason);
                return;
            }
            if (!ClanInfluenceDecayModel.TryApply(ref __result, evaluation.Decay, out reason))
                ClanInfluenceDiagnosticsBehavior.Current?.ObserveProblem(clan, reason);
        }
    }
}
