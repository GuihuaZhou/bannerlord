// New campaign only. Native code creates the party and owns the event loop.
// Replace only its roster fill, then provision the resulting live roster.
using HarmonyLib;
using ModifiedArmy.Garrison.Services;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedArmy.Garrison.Patches
{
    [HarmonyPatch(typeof(GarrisonTroopsCampaignBehavior), "FillGarrisonPartyOnNewGame")]
    internal static class NewGameGarrisonPatch
    {
        /// <summary>Always suppress the default template, including at level zero.</summary>
        private static bool Prefix(Town __0)
        {
            NewGameGarrisonService.Initialize(__0);
            return false;
        }
    }
}
