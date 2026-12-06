// Observes native clan spawn limits and delegates managed spawns to the creation coordinator.
using HarmonyLib;
using ModifiedArmy.ForceManagement.Services;
using ModifiedArmy.PartyManagement.Services;
using ModifiedArmy.PartyManagement.Diagnostics;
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
}

namespace ModifiedArmy.Recruitment.Patches
{
    [HarmonyPatch(typeof(HeroSpawnCampaignBehavior), "ConsiderSpawningLordParties")]
    internal static class ClanPartySpawnLimitTracePatch
    {
        [HarmonyPrefix]
        private static void TraceMissingParties(Clan clan)
        {
            if (clan == null || clan.WarPartyComponents.Count != 0 ||
                !PartyCreationDiagnostics.TraceEnabled(clan))
                return;

            int limit = Campaign.Current.Models.ClanTierModel.GetPartyLimitForTier(clan, clan.Tier);
            if (limit <= 0)
                PartyCreationDiagnostics.AtClanLimit(clan, 0, limit);
        }
    }
}
