// Settlement claim map adapters. Registration uses the native factory and manual removal is claim-specific.
using System;
using System.Linq;
using HarmonyLib;
using ModifiedPolitics.Tool;
using TaleWorlds.Localization;
using TaleWorlds.Core;
using ModifiedPolitics.SettlementAllocation.Services;
using ModifiedPolitics.SettlementAllocation.Notifications;
using ModifiedPolitics.SettlementAllocation.Presentation;
using TaleWorlds.CampaignSystem.ViewModelCollection.Map;
using TaleWorlds.CampaignSystem.ViewModelCollection.Map.MapNotificationTypes;

namespace ModifiedPolitics.SettlementAllocation.Patches
{
    [HarmonyPatch(typeof(MapNotificationVM), "PopulateTypeDictionary")]
    internal static class SettlementClaimNotificationRegistrationPatch
    {
        private static readonly Lazy<bool> Installation = new Lazy<bool>(VerifyInstallation);
        internal static bool IsInstalled => Installation.Value;

        private static bool VerifyInstallation()
        {
            var registration = AccessTools.Method(typeof(MapNotificationVM), "PopulateTypeDictionary");
            var removal = AccessTools.Method(typeof(MapNotificationItemBaseVM), nameof(MapNotificationItemBaseVM.ExecuteRemove));
            var registered = registration != null && Harmony.GetPatchInfo(registration)?.Postfixes.Any(
                patch => patch.PatchMethod.DeclaringType == typeof(SettlementClaimNotificationRegistrationPatch)) == true;
            var intercepted = removal != null && Harmony.GetPatchInfo(removal)?.Prefixes.Any(
                patch => patch.PatchMethod.DeclaringType == typeof(ManualRemovalPatch)) == true;
            var factory = AccessTools.Method(typeof(MapNotificationVM), "GetNotificationFromData");
            var filtersStaleNotices = factory != null && Harmony.GetPatchInfo(factory)?.Prefixes.Any(
                patch => patch.PatchMethod.DeclaringType == typeof(NoticeFactoryPatch)) == true;
            if (registered && intercepted && filtersStaleNotices && SettlementAllocationService.CanSetTriggerTime)
                return true;

            ModLogger.FileError(new TextObject("{=MP_ClaimHooksFailed}[Settlement Allocation] Required claim notice hooks or the native trigger setter are unavailable.").ToString());
            return false;
        }

        [HarmonyPostfix]
        private static void Postfix(MapNotificationVM __instance)
        {
            __instance.RegisterMapNotificationType(typeof(SettlementClaimMapNotification),
                typeof(SettlementClaimNotificationItemVM));
        }

        [HarmonyPatch(typeof(MapNotificationVM), "GetNotificationFromData")]
        private static class NoticeFactoryPatch
        {
            /// <summary>Skips stale claim notices delivered after the saved notice has ended.</summary>
            [HarmonyPrefix]
            private static bool Prefix(InformationData data) =>
                !(data is SettlementClaimMapNotification claim) || claim.IsValid();
        }

        [HarmonyPatch(typeof(MapNotificationItemBaseVM), nameof(MapNotificationItemBaseVM.ExecuteRemove))]
        private static class ManualRemovalPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(MapNotificationItemBaseVM __instance) =>
                !(__instance is SettlementClaimNotificationItemVM claim) || claim.BeforeRemove();
        }
    }
}
