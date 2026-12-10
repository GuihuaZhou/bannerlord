// Lord-party creation adapters: the coordinator owns creation/reservations;
// this patch preserves native scoring and gates only at an empty loop-entry stack.
using HarmonyLib;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using ModifiedArmy.Tool;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using ModifiedArmy.ForceManagement.Services;
using ModifiedArmy.PartyManagement.Services;
using ModifiedArmy.PartyManagement.Diagnostics;
using ModifiedArmy.PartyManagement.Finance.Services;
using ModifiedArmy.PartyManagement.Finance.Models;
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
        /// <summary>Skips managed clan work before commander discovery; direct spawns still reserve formally.</summary>
        [HarmonyPrefix]
        private static bool HasCreationAllocation(Clan clan) => CanSpawn(clan);

        /// <summary>Pure read shared by the entry gate and each native loop iteration.</summary>
        internal static bool CanSpawn(Clan clan) =>
            !ClanFinancialEvaluationService.IsManagedClan(clan) || clan.IsRebelClan ||
            ClanFinancialEvaluationService.GetUnallocatedWageBudget(clan)
                >= ClanMilitaryManagementModel.NewPartyInitialWageLimit;

        /// <summary>Checks the native call shape before injecting a stack-balanced loop gate and read-only observations.</summary>
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Observe(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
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
            // Current DLL uses an instance call: ldarg.0, ldarg.1, call.
            // The gate must precede BOTH loads. Branching to ret after loading
            // this leaves a receiver on the evaluation stack and invalidates IL.
            int receiverLoads = commander.IsStatic ? 1 : 2;
            int loopHeader = commanderIndex - receiverLoads;
            int last = code.Count - 1;
            if (loopHeader < 0 || code[commanderIndex - 1].opcode != OpCodes.Ldarg_1 ||
                (!commander.IsStatic && code[loopHeader].opcode != OpCodes.Ldarg_0) ||
                commander.GetParameters().Length != 1 ||
                commander.GetParameters()[0].ParameterType != typeof(Clan) ||
                code[loopHeader].labels.Count == 0 ||
                code[last].opcode != OpCodes.Ret || code.Any(op => op.blocks.Count > 0))
                return Fallback(code);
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
            int header = code.FindIndex(op => op.Calls(commander)) - receiverLoads;
            Label exit = generator.DefineLabel();
            code[code.Count - 1].labels.Add(exit);
            var gate = new CodeInstruction(OpCodes.Ldarg_1);
            gate.labels.AddRange(code[header].labels);
            code[header].labels.Clear();
            code.InsertRange(header, new[]
            {
                gate,
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ClanPartySpawnLimitTracePatch), nameof(CanSpawn))),
                new CodeInstruction(OpCodes.Brfalse, exit)
            });
            return code;
        }

        private static IEnumerable<CodeInstruction> Fallback(List<CodeInstruction> code)
        {
            ModLogger.FileError("[Party creation] HeroSpawnCampaignBehavior.ConsiderSpawningLordParties loop wage gate/diagnostic IL did not match. Entry gate and formal reservation remain active; loop gate is unavailable.");
            return code;
        }
    }
}
