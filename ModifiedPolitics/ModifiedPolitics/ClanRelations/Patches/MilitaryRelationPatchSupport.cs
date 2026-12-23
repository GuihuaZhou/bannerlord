// Military relations remain native-owned. These helpers validate IL and report
// installation only; they hold no campaign objects and perform no game-state writes.
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace ModifiedPolitics.ClanRelations.Patches
{
    internal static class MilitaryRelationPatchSupport
    {
        internal static readonly MethodInfo PlayerClan = AccessTools.PropertyGetter(typeof(Clan), nameof(Clan.PlayerClan));
        internal static readonly MethodInfo OwnerClan = AccessTools.PropertyGetter(typeof(Settlement), nameof(Settlement.OwnerClan));
        internal static readonly MethodInfo Relation = AccessTools.Method(typeof(ChangeRelationAction), nameof(ChangeRelationAction.ApplyRelationChangeBetweenHeroes));
        private static readonly HashSet<string> Reported = new HashSet<string>();

        /// <summary>Finds one owner/player equality gate with a caller-validated owner load.</summary>
        internal static int FindOwnerGate(List<CodeInstruction> code)
        {
            var reads = Enumerable.Range(0, code.Count).Where(i => code[i].Calls(PlayerClan)).ToList();
            if (reads.Count != 1) return -1;
            int at = reads[0];
            return at > 0 && at + 1 < code.Count && code[at - 1].Calls(OwnerClan)
                && IsEqualBranch(code[at + 1]) && code[at + 1].operand is Label ? at : -1;
        }

        internal static bool IsEqualBranch(CodeInstruction instruction) =>
            instruction.opcode == OpCodes.Beq || instruction.opcode == OpCodes.Beq_S;

        /// <summary>Nops retain the native labels and exception boundaries at each position.</summary>
        internal static void Nop(List<CodeInstruction> code, int start, int count)
        {
            for (int i = start; i < start + count; i++)
            {
                code[i].opcode = OpCodes.Nop;
                code[i].operand = null;
            }
        }

        /// <summary>Inserts code at the same branch/exception entry as the original instruction.</summary>
        internal static void InsertAtEntry(List<CodeInstruction> code, int index, List<CodeInstruction> added)
        {
            added[0].labels.AddRange(code[index].labels);
            added[0].blocks.AddRange(code[index].blocks);
            code[index].labels.Clear();
            code[index].blocks.Clear();
            code.InsertRange(index, added);
        }

        /// <summary>Removes the single settlement argument owner gate only after full validation.</summary>
        internal static IEnumerable<CodeInstruction> RemoveSettlementGate(
            IEnumerable<CodeInstruction> instructions, string key, string feature, int relationCalls)
        {
            var original = instructions.ToList();
            int at = FindOwnerGate(original);
            bool valid = at >= 2 && original[at - 2].opcode == OpCodes.Ldarg_1
                && original.Count(x => x.Calls(Relation)) == relationCalls;
            Report(key, feature, valid);
            if (!valid) return original;
            var patched = original.Select(x => new CodeInstruction(x)).ToList();
            Nop(patched, at - 2, 4);
            return patched;
        }

        /// <summary>One localized system result per patch; no per-event diagnostics.</summary>
        internal static void Report(string key, string feature, bool success)
        {
            lock (Reported)
                if (!Reported.Add(key)) return;
            var message = new TextObject(success
                ? "{=MP_MilitaryRelationReady}[Clan Relations] {FEATURE}: relation patch loaded; native formulas and event order retained."
                : "{=MP_MilitaryRelationRejected}[Clan Relations] {FEATURE}: relation patch not applied; reason=IL_PATTERN_MISMATCH; native instructions retained.")
                .SetTextVariable("FEATURE", new TextObject(feature));
            ReportInstallation(success, message);
        }

        // Harmony runs before the campaign language resources are available.
        private static readonly List<TextObject> Pending = new List<TextObject>();
        private static bool _languageReady;

        /// <summary>Keep failures immediate even when startup cannot reach the campaign.</summary>
        internal static void ReportInstallation(bool success, TextObject message)
        {
            if (!success) { ModLogger.FileError(message.ToString()); return; }
            if (_languageReady) ModLogger.FileInfo(message.ToString());
            else Pending.Add(message);
        }

        /// <summary>Render installation notices once when campaign resources are available.</summary>
        internal static void FlushReports()
        {
            _languageReady = true;
            foreach (var message in Pending) ModLogger.FileInfo(message.ToString());
            Pending.Clear();
        }
    }
}
