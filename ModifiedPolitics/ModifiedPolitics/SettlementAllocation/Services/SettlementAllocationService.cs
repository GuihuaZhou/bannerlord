// Settlement allocation mutations through native kingdom and campaign event APIs.
using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using ModifiedPolitics.SettlementAllocation.Notifications;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Services
{
    internal sealed class SettlementAllocationService
    {
        private static readonly MethodInfo TriggerSetter =
            AccessTools.PropertySetter(typeof(KingdomDecision), nameof(KingdomDecision.TriggerTime));

        internal static bool CanSetTriggerTime => TriggerSetter != null;

        /// <summary>Writes the native saved time before the caller commits the associated claim state.</summary>
        internal bool TrySetTriggerTime(SettlementClaimantDecision decision, CampaignTime time)
        {
            try
            {
                TriggerSetter.Invoke(decision, new object[] { time });
                return true;
            }
            catch (Exception exception)
            {
                SettlementAllocationDiagnostics.TimeFailed(decision, exception);
                return false;
            }
        }

        /// <summary>Creates a notice only if the native save manager does not already have it.</summary>
        internal void EnsureNotice(SettlementClaimantDecision decision)
        {
            var manager = Campaign.Current.CampaignInformationManager;
            if (manager.InformationDataExists<SettlementClaimMapNotification>(
                notice => notice.Settlement == decision.Settlement))
                return;

            manager.NewMapNoticeAdded(new SettlementClaimMapNotification(decision.Settlement, decision.Kingdom));
            SettlementAllocationDiagnostics.ClaimStage(decision, "NoticeCreated");
        }

        /// <summary>Uses the live VM when present and the native removal event otherwise.</summary>
        internal void RemoveNotice(Settlement settlement, Action<SettlementClaimMapNotification> endNotice)
        {
            var manager = Campaign.Current.CampaignInformationManager;
            SettlementClaimMapNotification found = null;
            if (!manager.InformationDataExists<SettlementClaimMapNotification>(notice =>
            {
                if (notice.Settlement != settlement)
                    return false;
                found = notice;
                return true;
            }))
                return;

            endNotice(found);
            if (manager.InformationDataExists<SettlementClaimMapNotification>(notice => ReferenceEquals(notice, found)))
                MBInformationManager.MapNoticeRemoved(found);
        }

        /// <summary>Removes obsolete formal vote notices through the native information manager.</summary>
        internal void PruneElectionNotices()
        {
            var manager = Campaign.Current.CampaignInformationManager;
            var obsolete = new System.Collections.Generic.List<SettlementElectionMapNotification>();
            manager.InformationDataExists<SettlementElectionMapNotification>(notice =>
            {
                obsolete.Add(notice);
                return false;
            });
            foreach (var notice in obsolete)
                MBInformationManager.MapNoticeRemoved(notice);
        }

        /// <summary>Pauses the campaign and presents the explicitly requested player inquiry.</summary>
        internal void ShowClaimInquiry(SettlementClaimMapNotification notice, Action accept, Action decline)
        {
            Campaign.Current.TimeControlMode = CampaignTimeControlMode.Stop;
            InformationManager.ShowInquiry(new InquiryData(notice.TitleText.ToString(), notice.DescriptionText.ToString(),
                true, true, new TaleWorlds.Localization.TextObject("{=MP_Participate}Participate").ToString(), new TaleWorlds.Localization.TextObject("{=MP_Forego}Pass").ToString(),
                accept, decline));
        }


        /// <summary>Removes the native decision before publishing its cancellation event.</summary>
        internal void Cancel(SettlementClaimantDecision decision, Action clearClaimState)
        {
            var kingdom = decision.Kingdom;
            bool playerInvolved = decision.Kingdom.RulingClan?.Leader?.IsHumanPlayerCharacter == true
                || decision.DetermineSupporters().Any(supporter => supporter.IsPlayer);
            kingdom.RemoveDecision(decision);
            clearClaimState();
            CampaignEventDispatcher.Instance.OnKingdomDecisionCancelled(decision, playerInvolved);
        }
    }
}
