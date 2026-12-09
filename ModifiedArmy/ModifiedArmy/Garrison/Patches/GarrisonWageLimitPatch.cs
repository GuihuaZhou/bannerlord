using HarmonyLib;
using ModifiedArmy.PartyManagement.Finance.Contracts;
using ModifiedArmy.PartyManagement.Finance.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;

namespace ModifiedArmy.Garrison.Patches
{
    /// <summary>
    /// Replaces the vanilla AI garrison wage-limit update. The original
    /// calculation scales the limit with prosperity and food potential, which
    /// can make a strategically important poor settlement dismiss its troops.
    /// </summary>
    [HarmonyPatch(
        typeof(ClanVariablesCampaignBehavior),
        "UpdateClanSettlementsPaymentLimit")]
    public static class GarrisonWageLimitPatch
    {
        private static bool Prefix(Clan clan)
        {
            if (!ClanFinancialEvaluationService.IsManagedClan(clan)) return true;
            // The preceding native MakeClanFinancialEvaluation call is the
            // authoritative daily coordinator entry. Suppress only the native
            // garrison overwrite here; do not evaluate or grow a second time.
            return false;
        }
    }
}
