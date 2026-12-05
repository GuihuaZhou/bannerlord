using System;
using TaleWorlds.CampaignSystem.MapNotificationTypes;

namespace TaleWorlds.CampaignSystem.ViewModelCollection.Map.MapNotificationTypes
{
	// Token: 0x02000055 RID: 85
	public class RansomNotificationItemVM : MapNotificationItemBaseVM
	{
		// Token: 0x06000661 RID: 1633 RVA: 0x00020C50 File Offset: 0x0001EE50
		public RansomNotificationItemVM(RansomOfferMapNotification data) : base(data)
		{
			RansomNotificationItemVM <>4__this = this;
			this._hero = data.CaptiveHero;
			this._onInspect = delegate()
			{
				<>4__this._playerInspectedNotification = true;
				CampaignEventDispatcher.Instance.OnRansomOfferedToPlayer(data.CaptiveHero);
				<>4__this.ExecuteRemove();
			};
			CampaignEvents.OnRansomOfferCancelledEvent.AddNonSerializedListener(this, new Action<Hero>(this.OnRansomOfferCancelled));
			base.NotificationIdentifier = "ransom";
		}

		// Token: 0x06000662 RID: 1634 RVA: 0x00020CC2 File Offset: 0x0001EEC2
		private void OnRansomOfferCancelled(Hero captiveHero)
		{
			if (captiveHero == this._hero)
			{
				base.ExecuteRemove();
			}
		}

		// Token: 0x06000663 RID: 1635 RVA: 0x00020CD3 File Offset: 0x0001EED3
		public override void OnFinalize()
		{
			base.OnFinalize();
			CampaignEvents.OnRansomOfferCancelledEvent.ClearListeners(this);
			if (!this._playerInspectedNotification)
			{
				CampaignEventDispatcher.Instance.OnRansomOfferCancelled(this._hero);
			}
		}

		// Token: 0x040002B0 RID: 688
		private bool _playerInspectedNotification;

		// Token: 0x040002B1 RID: 689
		private Hero _hero;
	}
}
