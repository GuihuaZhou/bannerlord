// Settlement claim presentation. The coordinator owns responses and native removal owns the notice.
using ModifiedPolitics.SettlementAllocation.Behaviors;
using ModifiedPolitics.SettlementAllocation.Notifications;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.Map.MapNotificationTypes;

namespace ModifiedPolitics.SettlementAllocation.Presentation
{
    public sealed class SettlementClaimNotificationItemVM : MapNotificationItemBaseVM
    {
        private readonly SettlementClaimMapNotification _notice;
        private readonly SettlementAllocationBehavior _behavior;
        private bool _ending;

        public SettlementClaimNotificationItemVM(SettlementClaimMapNotification data) : base(data)
        {
            _notice = data;
            _behavior = Campaign.Current?.GetCampaignBehavior<SettlementAllocationBehavior>();
            NotificationIdentifier = "vote";
            TitleText = data.TitleText.ToString();
            DescriptionText = data.DescriptionText.ToString();
            SoundId = data.SoundEventPath;
            ForceInspection = false;
            _onInspect = () => _behavior?.Coordinator.OpenClaimInquiry(data);
            if (_behavior != null)
                _behavior.ClaimNoticeEnded += OnClaimNoticeEnded;
        }

        /// <summary>Routes native user removal through the same validation as an inquiry response.</summary>
        internal bool BeforeRemove()
        {
            if (_ending || _behavior == null || !_behavior.Coordinator.IsClaimNoticeValid(_notice.Settlement))
                return true;

            _behavior.Coordinator.DeclineClaim(_notice);
            return false;
        }

        private void OnClaimNoticeEnded(SettlementClaimMapNotification notice)
        {
            if (!ReferenceEquals(notice, _notice))
                return;

            _ending = true;
            ExecuteRemove();
        }

        public override void OnFinalize()
        {
            if (_behavior != null)
                _behavior.ClaimNoticeEnded -= OnClaimNoticeEnded;
            base.OnFinalize();
        }
    }
}
