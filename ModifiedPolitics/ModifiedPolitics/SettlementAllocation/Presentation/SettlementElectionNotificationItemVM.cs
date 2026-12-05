// The map item navigates to the native kingdom screen. Dismissal has no voting effect.
using ModifiedPolitics.SettlementAllocation.Behaviors;
using ModifiedPolitics.SettlementAllocation.Notifications;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.CampaignSystem.ViewModelCollection.Map.MapNotificationTypes;

namespace ModifiedPolitics.SettlementAllocation.Presentation
{
    public sealed class SettlementElectionNotificationItemVM : MapNotificationItemBaseVM
    {
        private readonly SettlementElectionMapNotification _notice;
        private readonly SettlementAllocationBehavior _behavior;

        public SettlementElectionNotificationItemVM(SettlementElectionMapNotification notice) : base(notice)
        {
            _notice = notice;
            _behavior = Campaign.Current?.GetCampaignBehavior<SettlementAllocationBehavior>();
            NotificationIdentifier = "vote";
            TitleText = notice.TitleText.ToString();
            DescriptionText = notice.DescribeCurrent().ToString();
            SoundId = notice.SoundEventPath;
            _onInspect = Inspect;
            if (_behavior != null)
                _behavior.ElectionNoticeEnded += End;
        }

        private void Inspect()
        {
            if (!_notice.IsValid())
            {
                ExecuteRemove();
                return;
            }

            if (CampaignUIHelper.GetMapScreenActionIsEnabledWithReason(out var reason))
                NavigationHandler?.OpenKingdom(_notice.Decision);
            else
                SettlementElectionVM.ShowMessage(reason);
        }

        /// <summary>Suppresses republication in this campaign session without recording a vote.</summary>
        internal void Dismiss() => _behavior?.Coordinator.DismissElectionNotice(_notice.Decision);

        private void End(SettlementElectionMapNotification notice)
        {
            if (ReferenceEquals(_notice, notice))
                ExecuteRemove();
        }

        public override void OnFinalize()
        {
            if (_behavior != null)
                _behavior.ElectionNoticeEnded -= End;
            base.OnFinalize();
        }
    }
}

