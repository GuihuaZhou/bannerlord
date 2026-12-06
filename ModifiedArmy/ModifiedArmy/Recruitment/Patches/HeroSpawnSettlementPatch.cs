// Observes native clan spawn limits and delegates managed spawns to the creation coordinator.
using HarmonyLib;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using ModifiedArmy.Tool;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using ModifiedArmy.ForceManagement.Services;
using ModifiedArmy.PartyManagement.Services;
using ModifiedArmy.PartyManagement.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;

namespace ModifiedArmy.Recruitment.Patches
{
    /// <summary>
    /// Adapts the native commander/score-selected creation call to the managed
    /// creation coordinator. All non-managed callers retain the native method.
    /// </summary>
    [HarmonyPatch(typeof(HeroSpawnCampaignBehavior), "SpawnLordParty")]
    public static class HeroSpawnSettlementPatch
    {
        [HarmonyPrefix]
        private static bool CreateAtBoundClanBase(
            Hero hero, bool isNewGame, ref MobileParty __result)
        {
            if (!ManagedPartyPolicy.IsModManagedAiLeader(hero)) return true;
            __result = new PartyCreationCoordinator()
                .TryCreateManagedLordParty(hero, isNewGame);
            return false;
        }
    }

    [HarmonyPatch(typeof(HeroSpawnCampaignBehavior), "ConsiderSpawningLordParties")]
    internal static class ClanPartySpawnLimitTracePatch
    {
        /// <summary>Reads the original limit local and count stack value after their native evaluation.</summary>
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Observe(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var limit = AccessTools.Method(typeof(ClanTierModel), nameof(ClanTierModel.GetPartyLimitForTier));
            var parties = AccessTools.PropertyGetter(typeof(Clan), nameof(Clan.WarPartyComponents));
            var commander = AccessTools.Method(typeof(HeroSpawnCampaignBehavior), "GetBestAvailableCommander");
            var limitCalls = code.FindAll(op => op.Calls(limit));
            var partyCalls = code.FindAll(op => op.Calls(parties));
            var commanderCalls = code.FindAll(op => op.Calls(commander));
            if (limitCalls.Count != 1 || partyCalls.Count != 1 || commanderCalls.Count != 1)
                return Fallback(code);

            int limitIndex = code.IndexOf(limitCalls[0]);
            int countIndex = code.IndexOf(partyCalls[0]) + 1;
            int commanderIndex = code.IndexOf(commanderCalls[0]);
            if (limitIndex + 1 >= countIndex || countIndex >= commanderIndex ||
                !code[limitIndex + 1].IsStloc() ||
                !(code[countIndex].operand is System.Reflection.MethodInfo count) ||
                count.Name != "get_Count" || count.ReturnType != typeof(int) ||
                commander.ReturnType != typeof(Hero))
                return Fallback(code);

            var score = AccessTools.Method(typeof(HeroSpawnCampaignBehavior), "GetHeroPartyCommandScore");
            var scoreCalls = code.FindAll(op => op.Calls(score));
            if (scoreCalls.Count != 1 || score.ReturnType != typeof(float))
                return Fallback(code);
            int scoreIndex = code.IndexOf(scoreCalls[0]);
            if (scoreIndex <= commanderIndex || scoreIndex + 4 >= code.Count ||
                code[scoreIndex + 2].opcode != OpCodes.Add ||
                code[scoreIndex + 3].opcode != OpCodes.Ldc_R4 ||
                !Equals(code[scoreIndex + 3].operand, 100f))
                return Fallback(code);

            code.InsertRange(scoreIndex + 3, new[]
            {
                new CodeInstruction(OpCodes.Dup),
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PartyCreationDiagnostics),
                    nameof(PartyCreationDiagnostics.ScoreObserved)))
            });

            CodeInstruction store = code[limitIndex + 1];
            CodeInstruction load = store.operand is LocalBuilder local
                ? new CodeInstruction(OpCodes.Ldloc, local)
                : CodeInstruction.LoadLocal(store.LocalIndex());
            code.InsertRange(commanderIndex + 1, new[]
            {
                new CodeInstruction(OpCodes.Dup),
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PartyCreationDiagnostics),
                    nameof(PartyCreationDiagnostics.CommanderObserved)))
            });
            code.InsertRange(countIndex + 1, new[]
            {
                new CodeInstruction(OpCodes.Dup),
                load,
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Ldarg_2),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PartyCreationDiagnostics),
                    nameof(PartyCreationDiagnostics.ClanCheck)))
            });
            return code;
        }

        private static IEnumerable<CodeInstruction> Fallback(List<CodeInstruction> code)
        {
            ModLogger.FileError("[Party creation] Native spawn diagnostic IL did not match. Native checks remain active.");
            return code;
        }
    }
}
