// Lord-party creation adapters: the coordinator owns creation/reservations;
// this patch retains native selection and bypasses aggregate scoring only for managed clans.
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
        private static bool Managed(Clan clan) =>
            ClanFinancialEvaluationService.IsManagedClan(clan) && !clan.IsRebelClan;

        /// <summary>The native loop bound is stale after callbacks. Check capacity before finance.</summary>
        internal static bool CanSpawn(Clan clan) => !Managed(clan) ||
            PartyCreationCoordinator.HasVacancy(clan) && ClanFinancialEvaluationService.CanCreateManagedParty(clan);

        /// <summary>Checks the native call shape before injecting a stack-balanced loop gate and read-only observations.</summary>
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Observe(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var code = instructions.Select(op => new CodeInstruction(op)).ToList();
            var limit = AccessTools.Method(typeof(ClanTierModel), nameof(ClanTierModel.GetPartyLimitForTier));
            var parties = AccessTools.PropertyGetter(typeof(Clan), nameof(Clan.WarPartyComponents));
            var commander = AccessTools.Method(typeof(HeroSpawnCampaignBehavior), "GetBestAvailableCommander");
            if (limit == null || parties == null || commander == null) return Fallback(code);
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
            var aggregate = AccessTools.Method(typeof(HeroSpawnCampaignBehavior), "CalculateScoreToCreateParty");
            var spawn = AccessTools.Method(typeof(HeroSpawnCampaignBehavior), "SpawnLordParty");
            var items = AccessTools.Method(typeof(HeroSpawnCampaignBehavior), "GiveInitialItemsToParty");
            if (score == null || aggregate == null || spawn == null || items == null ||
                score.IsStatic || aggregate.IsStatic || spawn.IsStatic || items.IsStatic || commander.IsStatic ||
                aggregate.ReturnType != typeof(float) || spawn.ReturnType != typeof(MobileParty) ||
                code.Count(x => x.Calls(aggregate)) != 1 || code.Count(x => x.Calls(spawn)) != 1 ||
                code.Count(x => x.Calls(items)) != 1) return Fallback(code);
            var scoreCalls = code.FindAll(op => op.Calls(score));
            if (scoreCalls.Count != 1 || score.ReturnType != typeof(float))
                return Fallback(code);
            int scoreIndex = code.IndexOf(scoreCalls[0]);
            if (scoreIndex <= commanderIndex || scoreIndex + 4 >= code.Count ||
                code[scoreIndex + 2].opcode != OpCodes.Add ||
                code[scoreIndex + 3].opcode != OpCodes.Ldc_R4 ||
                !Equals(code[scoreIndex + 3].operand, 100f))
                return Fallback(code);

            // Match the installed instance-method block, including local identities,
            // null exit and both back edges. No mutation until the entire shape matches.
            int start = commanderIndex + 4;
            int create = scoreIndex + 5;
            int give = create + 7;
            if (start <= countIndex || give + 3 >= last || scoreIndex != start + 6 ||
                !code[commanderIndex + 1].IsStloc() || !code[start - 2].IsLdloc() ||
                code[start - 1].opcode != OpCodes.Brfalse_S || !(code[start - 1].operand is Label noLeader) || !code[last].labels.Contains(noLeader) ||
                code[start].opcode != OpCodes.Ldarg_0 || code[start + 1].opcode != OpCodes.Ldarg_1 ||
                !code[start + 2].Calls(aggregate) || !code[start + 3].IsStloc() ||
                code[start + 4].opcode != OpCodes.Ldarg_0 || !code[start + 5].IsLdloc() ||
                !code[scoreIndex + 1].IsLdloc() || !Equals(code[start + 3].operand, code[scoreIndex + 1].operand) ||
                code[create - 1].opcode != OpCodes.Ble_Un_S || code[create].opcode != OpCodes.Ldarg_0 ||
                !code[create + 1].IsLdloc() || code[create + 2].opcode != OpCodes.Ldarg_2 ||
                !code[create + 3].Calls(spawn) || !code[create + 4].IsStloc() || !code[create + 5].IsLdloc() ||
                code[create + 6].opcode != OpCodes.Brfalse_S || code[give].opcode != OpCodes.Ldarg_0 ||
                !code[give + 1].IsLdloc() || !code[give + 2].Calls(items) ||
                !(code[create - 1].operand is Label lowScore) || !code[give + 3].labels.Contains(lowScore) ||
                !(code[create + 6].operand is Label noParty) || !code[give + 3].labels.Contains(noParty) ||
                new[] { start - 2, start + 5, create + 1 }.Any(i => !Equals(code[i].operand, code[start - 3].operand)) ||
                new[] { create + 5, give + 1 }.Any(i => !Equals(code[i].operand, code[create + 4].operand)) ||
                code.Skip(start).Take(give + 3 - start).Any(x => x.labels.Count != 0))
                return Fallback(code);

            var managed = AccessTools.Method(typeof(ClanPartySpawnLimitTracePatch), nameof(Managed));
            Label exit = generator.DefineLabel();
            Label spawnEntry = generator.DefineLabel();
            Label giveEntry = generator.DefineLabel();
            code[last].labels.Add(exit);
            code[create].labels.Add(spawnEntry);
            code[give].labels.Add(giveEntry);
            // Consume the party exactly once. Native null resumes the loop, managed null stops.
            code[give - 1].opcode = OpCodes.Br;
            code.InsertRange(give - 1, new[] {
                new CodeInstruction(OpCodes.Brtrue, giveEntry),
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Call, managed),
                new CodeInstruction(OpCodes.Brtrue, exit)
            });
            code.InsertRange(start, new[] {
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Call, managed),
                new CodeInstruction(OpCodes.Brtrue, spawnEntry)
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
            ModLogger.FileError("[Party creation] HeroSpawnCampaignBehavior.ConsiderSpawningLordParties loop wage gate/diagnostic IL did not match. Native scoring retained. Formal wage reservation and minimum preview remain active.");
            return code;
        }
    }
}
