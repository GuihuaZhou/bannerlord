// Native siege construction owns relation writes and event dispatch. Only its
// player-owner gate is removed; no notification, siege state or save data changes.
using System.Collections.Generic;
using System;
using ModifiedPolitics.ClanRelations.Diagnostics;
using HarmonyLib;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;

namespace ModifiedPolitics.ClanRelations.Patches
{
    [HarmonyPatch(typeof(SiegeEvent), MethodType.Constructor, new[] { typeof(Settlement), typeof(MobileParty) })]
    internal static class SiegeRelationPatch
    {
        /// <summary>Snapshots only supplied parties before the constructor mutates siege state.</summary>
        private static void Prefix(Settlement __0, MobileParty __1, out MilitaryRelationDiagnostics __state) =>
            __state = MilitaryRelationDiagnostics.Siege(__0, __1);

        /// <summary>Observes completion and preserves the original exception, if any.</summary>
        private static Exception Finalizer(Exception __exception, MilitaryRelationDiagnostics __state)
        {
            __state?.Finish(__exception);
            return __exception;
        }

        /// <summary>Preserves native leader/owner null checks, -5 and notification arguments.</summary>
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
            MilitaryRelationPatchSupport.RemoveSettlementGate(instructions, "Siege",
                "{=MP_MilitaryRelationSiege}Siege initiation", 1);
    }
}
