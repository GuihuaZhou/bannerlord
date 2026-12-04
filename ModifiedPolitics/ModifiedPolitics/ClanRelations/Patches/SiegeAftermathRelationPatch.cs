// Native siege aftermath owns relations, rewards, traits and serialized state.
// These adapters alter only relation identity gates and the acting leader argument.
using System.Collections.Generic;
using System;
using ModifiedPolitics.ClanRelations.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;

namespace ModifiedPolitics.ClanRelations.Patches
{
    [HarmonyPatch(typeof(SiegeAftermathCampaignBehavior), "OnSettlementOwnerChanged")]
    internal static class SiegeCaptureRelationPatch
    {
        /// <summary>Captures old-owner relations before native capture penalties and callbacks.</summary>
        private static void Prefix(Settlement __0, Hero __3, Hero __4,
            ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail __5, out MilitaryRelationDiagnostics __state) =>
            __state = MilitaryRelationDiagnostics.Capture(__0, __3, __4, __5);

        /// <summary>Observes completion without replacing a native failure.</summary>
        private static Exception Finalizer(Exception __exception, MilitaryRelationDiagnostics __state)
        {
            __state?.Finish(__exception);
            return __exception;
        }

        /// <summary>Leaves native capture conditions and -10/-6 writes in their original order.</summary>
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
            MilitaryRelationPatchSupport.RemoveSettlementGate(instructions, "Capture",
                "{=MP_MilitaryRelationCapture}Settlement capture", 2);
    }

    [HarmonyPatch(typeof(SiegeAftermathCampaignBehavior), "OnSiegeAftermathApplied")]
    internal static class SiegeAftermathRelationPatch
    {
        /// <summary>Observes eligible owner/participant pairs without modifying the contribution list.</summary>
        private static void Prefix(MobileParty __0, Settlement __1, SiegeAftermathAction.SiegeAftermath __2,
            Clan __3, Dictionary<MobileParty, float> __4, out MilitaryRelationDiagnostics __state) =>
            __state = MilitaryRelationDiagnostics.Aftermath(__0, __1, __2, __3, __4);

        /// <summary>Reports bounded net results, preserving native failure propagation.</summary>
        private static Exception Finalizer(Exception __exception, MilitaryRelationDiagnostics __state)
        {
            __state?.Finish(__exception);
            return __exception;
        }

        /// <summary>
        /// Requires both MainParty gates and the exact lord relation call sequence.
        /// The first gate becomes a leader null check; the second (trait XP) is untouched.
        /// Injects the acting leader and drops only the obsolete affectRelatives argument.
        /// </summary>
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var original = instructions.ToList();
            var mainParty = AccessTools.PropertyGetter(typeof(MobileParty), nameof(MobileParty.MainParty));
            var leader = AccessTools.PropertyGetter(typeof(MobileParty), nameof(MobileParty.LeaderHero));
            var playerRelation = AccessTools.Method(typeof(ChangeRelationAction), nameof(ChangeRelationAction.ApplyPlayerRelation));
            var lordFormula = AccessTools.Method(typeof(SiegeAftermathCampaignBehavior), "GetSiegeAftermathRelationChangeWithLord");
            var gates = Enumerable.Range(0, original.Count).Where(i => original[i].Calls(mainParty)).ToList();
            var calls = Enumerable.Range(0, original.Count).Where(i => original[i].Calls(playerRelation)).ToList();
            int gate = gates.Count == 2 ? gates[0] : -1;
            int call = calls.Count == 1 ? calls[0] : -1;
            bool valid = gate > 0 && call > gate + 5 && call + 1 < original.Count && gates[1] > call
                && original[gate - 1].opcode == OpCodes.Ldarg_1
                && (original[gate + 1].opcode == OpCodes.Bne_Un_S || original[gate + 1].opcode == OpCodes.Bne_Un)
                && original[gate + 2].IsLdloc() && original[gate + 3].opcode == OpCodes.Ldarg_1
                && MilitaryRelationPatchSupport.IsEqualBranch(original[gate + 4])
                && original[call - 9].Calls(lordFormula) && original[call - 5].IsLdloc()
                && original[call - 4].Calls(leader) && original[call - 3].IsLdloc()
                && original[call - 2].opcode == OpCodes.Ldc_I4_1 && original[call - 1].opcode == OpCodes.Ldc_I4_1
                && original[gates[1] - 1].opcode == OpCodes.Ldarg_1;
            MilitaryRelationPatchSupport.Report("Aftermath", "{=MP_MilitaryRelationAftermath}Siege aftermath", valid);
            if (!valid) return original;
            var patched = original.Select(x => new CodeInstruction(x)).ToList();
            patched[gate].opcode = OpCodes.Callvirt;
            patched[gate].operand = leader;
            patched[gate + 1].opcode = OpCodes.Brfalse;
            MilitaryRelationPatchSupport.Nop(patched, call - 2, 1);
            patched[call].operand = MilitaryRelationPatchSupport.Relation;
            MilitaryRelationPatchSupport.InsertAtEntry(patched, call - 5, new List<CodeInstruction>
            {
                new CodeInstruction(OpCodes.Ldarg_1), new CodeInstruction(OpCodes.Callvirt, leader)
            });
            return patched;
        }
    }
}
