// Guards the native exile expiry dictionary without introducing save state.
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;

namespace ModifiedDiplomacy.Clans
{
    [HarmonyPatch(typeof(FactionDiscontinuationCampaignBehavior), "CanClanBeDiscontinued")]
    internal static class ClanDiscontinuationPatch
    {
        private static void Postfix(Clan clan, ref bool __result)
        {
            if (__result && ExiledClanPolicy.IsExiledClan(clan))
            {
                __result = false;
                ExiledClanDiagnostics.Info("Protected", clan);
            }
        }
    }

    [HarmonyPatch(typeof(FactionDiscontinuationCampaignBehavior), "DiscontinueClan")]
    internal static class ClanExpiryPatch
    {
        private static bool Prefix(Clan clan, Dictionary<Clan, CampaignTime> ____independentClans)
        {
            if (!ExiledClanPolicy.IsExiledClan(clan))
                return true;

            if (____independentClans.Remove(clan))
                ExiledClanDiagnostics.Info("DeadlineRemoved", clan, details: "trigger=Expiry");
            return false;
        }
    }

    [HarmonyPatch(typeof(FactionDiscontinuationCampaignBehavior), "OnGameLoadFinished")]
    internal static class ClanExpiryLoadPatch
    {
        private static void Postfix(Dictionary<Clan, CampaignTime> ____independentClans)
        {
            foreach (Clan clan in ____independentClans.Keys.Where(ExiledClanPolicy.IsExiledClan).ToArray())
            {
                bool expired = ____independentClans[clan].IsPast;
                ____independentClans.Remove(clan);
                ExiledClanDiagnostics.Info("DeadlineRemoved", clan, details: $"trigger=Load expired={expired}");
            }
        }
    }
}
