// Preserve native willingness for marshal elections. Native elections still check balances and spend influence.
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using ModifiedPolitics.HeroOffices.Decisions;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Localization;

namespace ModifiedPolitics.HeroOffices.Patches
{
    [HarmonyPatch(typeof(KingdomDecision), nameof(KingdomDecision.DetermineSupportOption))]
    internal static class MarshalSupportThresholdPatch
    {
        /// <summary>Only redirect the three constant tiers. The variable tier is the affordability loop.</summary>
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var quote = AccessTools.Method(typeof(KingdomDecision), nameof(KingdomDecision.GetInfluenceCostOfSupport));
            var calls = Enumerable.Range(0, code.Count).Where(i => code[i].Calls(quote)).ToArray();
            if (calls.Length != 4 || calls[0] == 0 ||
                !code[calls[0] - 1].LoadsConstant((int)Supporter.SupportWeights.FullyPush) ||
                !code[calls[1] - 1].LoadsConstant((int)Supporter.SupportWeights.StronglyFavor) ||
                !code[calls[2] - 1].LoadsConstant((int)Supporter.SupportWeights.SlightlyFavor) ||
                !code[calls[3] - 1].IsLdloc())
            {
                ModLogger.FileError(new TextObject("{=MP_MarshalThresholdMismatch}Marshal vote thresholds could not be matched, support strength will use voting costs.").ToString());
                return code;
            }

            var threshold = AccessTools.Method(typeof(MarshalSupportThresholdPatch), nameof(Threshold));
            foreach (int i in calls.Take(3))
                code[i] = new CodeInstruction(code[i]) { opcode = OpCodes.Call, operand = threshold };
            return code;
        }

        /// <summary>All other decisions keep their own native quote including any decision-specific overrides.</summary>
        private static int Threshold(KingdomDecision decision, Clan clan, Supporter.SupportWeights weight) =>
            decision is MarshalOfficeDecision marshal
                ? marshal.GetWillingnessThreshold(clan, weight)
                : decision.GetInfluenceCostOfSupport(clan, weight);
    }
}
