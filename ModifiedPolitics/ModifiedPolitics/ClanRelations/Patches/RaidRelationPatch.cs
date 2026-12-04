// Native raid behavior owns relation mutations. Move only the player-owner gate
// to the notable block, preserving clan/notable formulas, native order and saves.
using System.Collections.Generic;
using System;
using ModifiedPolitics.ClanRelations.Diagnostics;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.Core;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedPolitics.ClanRelations.Patches
{
    [HarmonyPatch(typeof(CharacterRelationCampaignBehavior), "OnRaidCompleted")]
    internal static class RaidRelationPatch
    {
        /// <summary>Snapshots the eligible raider/owner relation, excluding village notables.</summary>
        private static void Prefix(BattleSideEnum __0, RaidEventComponent __1, out MilitaryRelationDiagnostics __state) =>
            __state = MilitaryRelationDiagnostics.Raid(__0, __1);

        /// <summary>Observes completion without replacing a native failure.</summary>
        private static Exception Finalizer(Exception __exception, MilitaryRelationDiagnostics __state)
        {
            __state?.Finish(__exception);
            return __exception;
        }

        /// <summary>
        /// Validates both relation calls and the notable entry before moving the guard.
        /// Existing branches to the notable entry must enter the relocated guard too.
        /// No extra relation call is introduced, including for original player raids.
        /// </summary>
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var original = instructions.ToList();
            int at = MilitaryRelationPatchSupport.FindOwnerGate(original);
            var calls = Enumerable.Range(0, original.Count)
                .Where(i => original[i].Calls(MilitaryRelationPatchSupport.Relation)).ToList();
            var settlement = AccessTools.PropertyGetter(typeof(PartyBase), nameof(PartyBase.Settlement));
            var notables = AccessTools.PropertyGetter(typeof(Settlement), nameof(Settlement.Notables));
            int entry = calls.Count == 2 ? calls[0] + 1 : -1;
            bool valid = at >= 3 && original[at - 3].IsLdloc() && original[at - 2].Calls(settlement)
                && entry > at + 1 && entry + 5 < original.Count
                && original[entry].IsLdloc() && original[entry + 1].opcode == OpCodes.Ldc_I4_0
                && (original[entry + 2].opcode == OpCodes.Bge_S || original[entry + 2].opcode == OpCodes.Bge)
                && original[entry + 3].opcode == original[at - 3].opcode
                && Equals(original[entry + 3].operand, original[at - 3].operand)
                && original[entry + 4].Calls(settlement) && original[entry + 5].Calls(notables)
                && original.Last().opcode == OpCodes.Ret
                && original.Last().labels.Contains((Label)original[at + 1].operand);
            MilitaryRelationPatchSupport.Report("Raid", "{=MP_MilitaryRelationRaid}Village raid", valid);
            if (!valid) return original;
            var patched = original.Select(x => new CodeInstruction(x)).ToList();
            var guard = original.Skip(at - 3).Take(5).Select(x => new CodeInstruction(x.opcode, x.operand)).ToList();
            // Relocation can enlarge branch distances; use the long equality branch.
            guard[4].opcode = OpCodes.Beq;
            MilitaryRelationPatchSupport.Nop(patched, at - 3, 5);
            MilitaryRelationPatchSupport.InsertAtEntry(patched, entry, guard);
            return patched;
        }
    }
}
