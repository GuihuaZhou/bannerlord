// Native daily finance adapter: only this prefix authorizes military management; native gold settlement continues unchanged.
using HarmonyLib;
using ModifiedArmy.PartyManagement.Finance.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using ModifiedArmy.PartyManagement.Finance.Contracts;

namespace ModifiedArmy.PartyManagement.Finance.Patches
{
    /// <summary>
    /// Replaces native AI war-party wage-limit evaluation with limits scaled
    /// to the mod's troop wages, including the same clan's garrisons.
    /// </summary>
    [HarmonyPatch(
        typeof(ClanVariablesCampaignBehavior),
        "MakeClanFinancialEvaluation")]
    public static class ClanFinancialEvaluationPatch
    {
        /// <summary>
        /// Replaces only the native wage-limit assignment pass. Actual wages
        /// remain owned by the registered PartyWageModel implementation.
        /// </summary>
        private static bool Prefix(Clan clan)
        {
            if (!ClanFinancialEvaluationService.IsManagedClan(clan))
                return true;
            ClanFinancialEvaluationService.RunNativeDailyEvaluation(clan);
            return false;
        }
    }
}
