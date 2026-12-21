// Diplomacy participation adapts native voting, preserving native costs and higher support tiers.
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Library;
using ModifiedPolitics.Models.WarDisposition.Rules;

namespace ModifiedPolitics.Patch.WarDisposition.Decisions
{
    [HarmonyPatch(typeof(KingdomDecision), nameof(KingdomDecision.DetermineSupportOption))]
    internal static class DiplomacyParticipationPatch
    {
        /// <summary>Restores minimum affordable support only after the mod has returned a positive preference.</summary>
        private static void Postfix(KingdomDecision __instance, Supporter supporter,
            MBReadOnlyList<DecisionOutcome> possibleOutcomes, bool calculateRelationshipEffect,
            ref Supporter.SupportWeights supportWeightOfSelectedOutcome, ref DecisionOutcome __result)
        {
            if (supporter.IsPlayer || !WarDispositionClanEligibility.IsEligible(supporter.Clan)
                || !(__instance is MakePeaceKingdomDecision || __instance is DeclareWarDecision
                    || __instance is AcceptCallToWarAgreementDecision))
                return;
            var manager = Campaign.Current?.GetCampaignBehavior<ModifiedPolitics.Models.WarDisposition.WarDispositionManager>();
            if (manager == null || !manager.TryGetData(supporter.Clan, out _)) return;
            // Native logic already leaves zero/zero outcomes neutral and selects positive outcomes.
            if (__result != null)
            {
                manager.DecisionDiagnostics.Vote(__instance, supporter.Clan, __result,
                    supportWeightOfSelectedOutcome, calculateRelationshipEffect, "Native");
                return;
            }
            foreach (var outcome in possibleOutcomes)
            {
                if (__instance.DetermineSupport(supporter.Clan, outcome) <= 0f) continue;
                int cost = __instance.GetInfluenceCostOfSupport(supporter.Clan, Supporter.SupportWeights.SlightlyFavor);
                if (supporter.Clan.Influence < cost)
                {
                    manager.DecisionDiagnostics.Vote(__instance, supporter.Clan, null,
                        supportWeightOfSelectedOutcome, calculateRelationshipEffect, "Funds");
                    return;
                }
                supportWeightOfSelectedOutcome = Supporter.SupportWeights.SlightlyFavor;
                __result = outcome;
                manager.DecisionDiagnostics.Vote(__instance, supporter.Clan, __result,
                    supportWeightOfSelectedOutcome, calculateRelationshipEffect, "Minimum");
                return;
            }
            manager.DecisionDiagnostics.Vote(__instance, supporter.Clan, null,
                supportWeightOfSelectedOutcome, calculateRelationshipEffect, "Abstain");
        }
    }
}
