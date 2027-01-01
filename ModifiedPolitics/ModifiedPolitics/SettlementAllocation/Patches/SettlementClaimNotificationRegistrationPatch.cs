// Settlement claim map adapters. Registration uses the native factory and manual removal is claim-specific.
using System;
using System.Linq;
using HarmonyLib;
using ModifiedPolitics.Tool;
using TaleWorlds.Localization;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.MapNotificationTypes;
using ModifiedPolitics.SettlementAllocation.Coordinators;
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
            var publish = AccessTools.Method(typeof(CampaignInformationManager), nameof(CampaignInformationManager.NewMapNoticeAdded));
            var filtersNativeNotices = publish != null && Harmony.GetPatchInfo(publish)?.Prefixes.Any(
                patch => patch.PatchMethod.DeclaringType == typeof(NativeNoticePatch)) == true;
            var conclusion = AccessTools.Method(typeof(KingdomVoteNotificationItemVM), "OnDecisionConcluded");
            var preservesResult = conclusion != null && Harmony.GetPatchInfo(conclusion)?.Prefixes.Any(
                patch => patch.PatchMethod.DeclaringType == typeof(ResultNoticeLifetimePatch)) == true;
            var inspect = AccessTools.Method(typeof(KingdomVoteNotificationItemVM), "OnInspect");
            var opensKingdomVote = inspect != null && Harmony.GetPatchInfo(inspect)?.Prefixes.Any(
                patch => patch.PatchMethod.DeclaringType == typeof(KingdomVoteInspectPatch)) == true;
            if (registered && intercepted && filtersStaleNotices && filtersNativeNotices && preservesResult &&
                opensKingdomVote && SettlementAllocationService.CanSetTriggerTime)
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
                data is SettlementClaimMapNotification || data is SettlementElectionMapNotification
                    ? data.IsValid()
                    : !IsManagedVoteNotice(data) || IsOffQueue((KingdomDecisionMapNotification)data) || IsReadyVote((KingdomDecisionMapNotification)data);
        }

        private static bool IsManagedVoteNotice(InformationData data) =>
            data is KingdomDecisionMapNotification vote &&
            SettlementAllocationCoordinator.Current?.Handles(vote.Decision) == true;

        // The publication hook rejects start notices before they can enter the saved list.
        // At VM creation, a queued decision still represents a stale start notice.
        private static bool IsOffQueue(KingdomDecisionMapNotification notice) =>
            notice.Decision?.Kingdom is Kingdom kingdom && !kingdom.UnresolvedDecisions.Contains(notice.Decision);

        private static bool IsReadyVote(KingdomDecisionMapNotification notice) =>
            notice.Decision is SettlementClaimantDecision decision &&
            SettlementAllocationCoordinator.Current?.CanOpenElection(decision) == true;

        [HarmonyPatch(typeof(KingdomVoteNotificationItemVM), "OnInspect")]
        private static class KingdomVoteInspectPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(KingdomVoteNotificationItemVM __instance)
            {
                if (!(__instance.Data is KingdomDecisionMapNotification notice) || !IsReadyVote(notice) ||
                    !(notice.Decision is SettlementClaimantDecision decision) ||
                    SettlementAllocationCoordinator.Current?.IsScheduledKingdomVote(decision) != true)
                    return true;
                if (!TaleWorlds.CampaignSystem.ViewModelCollection.CampaignUIHelper.GetMapScreenActionIsEnabledWithReason(out _)) return true;
                FactionCouncilScreen.ShowKingdom(decision);
                return false;
            }
        }

        [HarmonyPatch(typeof(KingdomVoteNotificationItemVM), "OnDecisionConcluded")]
        private static class ResultNoticeLifetimePatch
        {
            [HarmonyPrefix]
            private static bool Prefix(KingdomVoteNotificationItemVM __instance, KingdomDecision decision) =>
                !SettlementAllocationPatches.IsDispatchingConclusion(decision) ||
                !(__instance.Data is KingdomDecisionMapNotification notice) ||
                !ReferenceEquals(notice.Decision, decision) || !IsOffQueue(notice);
        }

        [HarmonyPatch(typeof(CampaignInformationManager), nameof(CampaignInformationManager.NewMapNoticeAdded))]
        private static class NativeNoticePatch
        {
            [HarmonyPrefix]
            private static bool Prefix(InformationData informationData) => !IsManagedVoteNotice(informationData) ||
                SettlementAllocationPatches.IsDispatchingConclusion(((KingdomDecisionMapNotification)informationData).Decision) ||
                IsReadyVote((KingdomDecisionMapNotification)informationData);
        }

        [HarmonyPatch(typeof(MapNotificationItemBaseVM), nameof(MapNotificationItemBaseVM.ExecuteRemove))]
        private static class ManualRemovalPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(MapNotificationItemBaseVM __instance)
            {

                return !(__instance is SettlementClaimNotificationItemVM claim) || claim.BeforeRemove();
            }
        }
    }
}
