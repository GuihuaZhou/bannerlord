// Clan relations remain owned and persisted by the native campaign system.
// This adapter removes only the two player-only election gates; native effects,
// relation formulas, event dispatch and save identities remain authoritative.
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using ModifiedPolitics.ClanRelations.Diagnostics;
using System;

namespace ModifiedPolitics.ClanRelations.Patches
{
    [HarmonyPatch(typeof(KingdomElection), "ApplyChosenOutcome")]
    internal static class KingdomElectionRelationPatch
    {
        private static bool _reported;

        /// <summary>Captures read-only, invocation-scoped diagnostics before native effects.</summary>
        private static void Prefix(KingdomDecision ____decision, out ElectionRelationDiagnostics __state)
        {
            __state = ElectionRelationDiagnostics.Begin(____decision);
        }

        /// <summary>Reports completion or partial failure without suppressing the native exception.</summary>
        private static Exception Finalizer(Exception __exception, ElectionRelationDiagnostics __state)
        {
            __state?.Finish(__exception);
            return __exception;
        }

        /// <summary>
        /// Validates both native supporter/player comparisons before changing either.
        /// Nops preserve labels and exception boundaries without changing the preceding
        /// self-relation guard or the following native calculation and mutation order.
        /// A changed or competing IL layout leaves the complete input untouched.
        /// </summary>
        private static IEnumerable<CodeInstruction> Transpiler(
            IEnumerable<CodeInstruction> instructions)
        {
            var original = instructions.ToList();
            var playerClan = AccessTools.PropertyGetter(typeof(Clan), nameof(Clan.PlayerClan));
            var supporterClan = AccessTools.Field(typeof(Supporter), nameof(Supporter.Clan));
            var leader = AccessTools.PropertyGetter(typeof(Clan), nameof(Clan.Leader));
            var matches = new List<int>();
            int playerReads = original.Count(instruction => instruction.Calls(playerClan));

            for (int i = 2; i + 5 < original.Count; i++)
            {
                if (original[i - 2].Calls(leader)
                    && (original[i - 1].opcode == OpCodes.Beq_S || original[i - 1].opcode == OpCodes.Beq)
                    && original[i].IsLdloc()
                    && original[i + 1].opcode == OpCodes.Ldfld
                    && Equals(original[i + 1].operand, supporterClan)
                    && original[i + 2].Calls(playerClan)
                    && (original[i + 3].opcode == OpCodes.Bne_Un_S || original[i + 3].opcode == OpCodes.Bne_Un)
                    && original[i + 4].opcode == OpCodes.Ldarg_0
                    && original[i + 5].opcode == original[i].opcode
                    && Equals(original[i + 5].operand, original[i].operand))
                {
                    matches.Add(i);
                }
            }

            if (playerReads != 2 || matches.Count != 2)
            {
                Report(false, playerReads, matches.Count);
                return original;
            }

            var patched = original.Select(instruction => new CodeInstruction(instruction)).ToList();
            foreach (int start in matches)
            {
                for (int i = start; i < start + 4; i++)
                {
                    patched[i].opcode = OpCodes.Nop;
                    patched[i].operand = null;
                }
            }

            Report(true, playerReads, matches.Count);
            return patched;
        }

        /// <summary>Reports installation validation once, without per-election logging.</summary>
        private static void Report(bool success, int playerReads, int matches)
        {
            if (_reported)
                return;
            _reported = true;

            if (success)
                MilitaryRelationPatchSupport.ReportInstallation(true, new TaleWorlds.Localization.TextObject("{=MP_RelationPatchReady}[Clan Relations] Election relation patch loaded; player-only gates removed: 2."));
            else
                ModLogger.FileError(new TaleWorlds.Localization.TextObject("{=MP_RelationPatchRejected}[Clan Relations] Election relation patch rejected; reason=IL_PATTERN_MISMATCH; player clan reads={READS}; matched gates={MATCHES}; expected=2. Native instructions retained.")
                    .SetTextVariable("READS", playerReads).SetTextVariable("MATCHES", matches).ToString());
        }
    }
}
