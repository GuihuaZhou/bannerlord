using System;
using TaleWorlds.CampaignSystem.ViewModelCollection.Input;
using TaleWorlds.Core;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace TaleWorlds.CampaignSystem.ViewModelCollection.Map.MapNotificationTypes
{
	// Token: 0x0200004B RID: 75
	public class MapNotificationItemBaseVM : ViewModel
	{
		// Token: 0x170001A7 RID: 423
		// (get) Token: 0x06000612 RID: 1554 RVA: 0x0001FD64 File Offset: 0x0001DF64
		// (set) Token: 0x06000613 RID: 1555 RVA: 0x0001FD6C File Offset: 0x0001DF6C
		public INavigationHandler NavigationHandler { get; private set; }

		// Token: 0x170001A8 RID: 424
		// (get) Token: 0x06000614 RID: 1556 RVA: 0x0001FD75 File Offset: 0x0001DF75
		// (set) Token: 0x06000615 RID: 1557 RVA: 0x0001FD7D File Offset: 0x0001DF7D
		private protected Action<CampaignVec2> FastMoveCameraToPosition { protected get; private set; }

		// Token: 0x170001A9 RID: 425
		// (get) Token: 0x06000616 RID: 1558 RVA: 0x0001FD86 File Offset: 0x0001DF86
		// (set) Token: 0x06000617 RID: 1559 RVA: 0x0001FD8E File Offset: 0x0001DF8E
		public InformationData Data { get; private set; }

		// Token: 0x06000618 RID: 1560 RVA: 0x0001FD98 File Offset: 0x0001DF98
		public MapNotificationItemBaseVM(InformationData data)
		{
			this.Data = data;
			this.ForceInspection = false;
			this.SoundId = data.SoundEventPath;
			this.RefreshValues();
		}

		// Token: 0x06000619 RID: 1561 RVA: 0x0001FDE8 File Offset: 0x0001DFE8
		public override void RefreshValues()
		{
			base.RefreshValues();
			TextObject titleText = this.Data.TitleText;
			this.TitleText = ((titleText != null) ? titleText.ToString() : null);
			TextObject descriptionText = this.Data.DescriptionText;
			this.DescriptionText = ((descriptionText != null) ? descriptionText.ToString() : null);
			this._removeHintText = this._removeHintTextObject.ToString();
		}

		// Token: 0x0600061A RID: 1562 RVA: 0x0001FE46 File Offset: 0x0001E046
		public void SetNavigationHandler(INavigationHandler navigationHandler)
		{
			this.NavigationHandler = navigationHandler;
		}

		// Token: 0x0600061B RID: 1563 RVA: 0x0001FE4F File Offset: 0x0001E04F
		public void SetFastMoveCameraToPosition(Action<CampaignVec2> fastMoveCameraToPosition)
		{
			this.FastMoveCameraToPosition = fastMoveCameraToPosition;
		}

		// Token: 0x0600061C RID: 1564 RVA: 0x0001FE58 File Offset: 0x0001E058
		public void ExecuteAction()
		{
			Action onInspect = this._onInspect;
			if (onInspect == null)
			{
				return;
			}
			onInspect();
		}

		// Token: 0x0600061D RID: 1565 RVA: 0x0001FE6A File Offset: 0x0001E06A
		public void ExecuteRemove()
		{
			Action<MapNotificationItemBaseVM> onRemove = this.OnRemove;
			if (onRemove != null)
			{
				onRemove(this);
			}
			Action<MapNotificationItemBaseVM> onFocus = this.OnFocus;
			if (onFocus == null)
			{
				return;
			}
			onFocus(null);
		}

		// Token: 0x0600061E RID: 1566 RVA: 0x0001FE8F File Offset: 0x0001E08F
		public void ExecuteSetFocused()
		{
			this.IsFocused = true;
			Action<MapNotificationItemBaseVM> onFocus = this.OnFocus;
			if (onFocus == null)
			{
				return;
			}
			onFocus(this);
		}

		// Token: 0x0600061F RID: 1567 RVA: 0x0001FEA9 File Offset: 0x0001E0A9
		public void ExecuteSetUnfocused()
		{
			this.IsFocused = false;
			Action<MapNotificationItemBaseVM> onFocus = this.OnFocus;
			if (onFocus == null)
			{
				return;
			}
			onFocus(null);
		}

		// Token: 0x06000620 RID: 1568 RVA: 0x0001FEC3 File Offset: 0x0001E0C3
		public virtual void ManualRefreshRelevantStatus()
		{
		}

		// Token: 0x06000621 RID: 1569 RVA: 0x0001FEC5 File Offset: 0x0001E0C5
		internal void GoToMapPosition(CampaignVec2 position)
		{
			Action<CampaignVec2> fastMoveCameraToPosition = this.FastMoveCameraToPosition;
			if (fastMoveCameraToPosition == null)
			{
				return;
			}
			fastMoveCameraToPosition(position);
		}

		// Token: 0x06000622 RID: 1570 RVA: 0x0001FED8 File Offset: 0x0001E0D8
		public void SetRemoveInputKey(HotKey hotKey)
		{
			this.RemoveInputKey = InputKeyItemVM.CreateFromHotKey(hotKey, true);
		}

		// Token: 0x170001AA RID: 426
		// (get) Token: 0x06000623 RID: 1571 RVA: 0x0001FEE7 File Offset: 0x0001E0E7
		// (set) Token: 0x06000624 RID: 1572 RVA: 0x0001FEEF File Offset: 0x0001E0EF
		[DataSourceProperty]
		public InputKeyItemVM RemoveInputKey
		{
			get
			{
				return this._removeInputKey;
			}
			set
			{
				if (value != this._removeInputKey)
				{
					this._removeInputKey = value;
					base.OnPropertyChangedWithValue<InputKeyItemVM>(value, "RemoveInputKey");
				}
			}
		}

		// Token: 0x170001AB RID: 427
		// (get) Token: 0x06000625 RID: 1573 RVA: 0x0001FF0D File Offset: 0x0001E10D
		// (set) Token: 0x06000626 RID: 1574 RVA: 0x0001FF15 File Offset: 0x0001E115
		[DataSourceProperty]
		public bool IsFocused
		{
			get
			{
				return this._isFocused;
			}
			set
			{
				if (value != this._isFocused)
				{
					this._isFocused = value;
					base.OnPropertyChangedWithValue(value, "IsFocused");
					Action<MapNotificationItemBaseVM> onFocus = this.OnFocus;
					if (onFocus == null)
					{
						return;
					}
					onFocus(this);
				}
			}
		}

		// Token: 0x170001AC RID: 428
		// (get) Token: 0x06000627 RID: 1575 RVA: 0x0001FF44 File Offset: 0x0001E144
		// (set) Token: 0x06000628 RID: 1576 RVA: 0x0001FF4C File Offset: 0x0001E14C
		[DataSourceProperty]
		public string NotificationIdentifier
		{
			get
			{
				return this._notificationIdentifier;
			}
			set
			{
				if (value != this._notificationIdentifier)
				{
					this._notificationIdentifier = value;
					base.OnPropertyChangedWithValue<string>(value, "NotificationIdentifier");
				}
			}
		}

		// Token: 0x170001AD RID: 429
		// (get) Token: 0x06000629 RID: 1577 RVA: 0x0001FF6F File Offset: 0x0001E16F
		// (set) Token: 0x0600062A RID: 1578 RVA: 0x0001FF77 File Offset: 0x0001E177
		[DataSourceProperty]
		public string TitleText
		{
			get
			{
				return this._titleText;
			}
			set
			{
				if (value != this._titleText)
				{
					this._titleText = value;
					base.OnPropertyChangedWithValue<string>(value, "TitleText");
				}
			}
		}

		// Token: 0x170001AE RID: 430
		// (get) Token: 0x0600062B RID: 1579 RVA: 0x0001FF9A File Offset: 0x0001E19A
		// (set) Token: 0x0600062C RID: 1580 RVA: 0x0001FFA2 File Offset: 0x0001E1A2
		[DataSourceProperty]
		public bool ForceInspection
		{
			get
			{
				return this._forceInspection;
			}
			set
			{
				if (value != this._forceInspection)
				{
					Game game = Game.Current;
					if (game != null && !game.IsDevelopmentMode)
					{
						this._forceInspection = value;
						base.OnPropertyChangedWithValue(value, "ForceInspection");
					}
				}
			}
		}

		// Token: 0x170001AF RID: 431
		// (get) Token: 0x0600062D RID: 1581 RVA: 0x0001FFD6 File Offset: 0x0001E1D6
		// (set) Token: 0x0600062E RID: 1582 RVA: 0x0001FFDE File Offset: 0x0001E1DE
		[DataSourceProperty]
		public string DescriptionText
		{
			get
			{
				return this._descriptionText;
			}
			set
			{
				if (value != this._descriptionText)
				{
					this._descriptionText = value;
					base.OnPropertyChangedWithValue<string>(value, "DescriptionText");
				}
			}
		}

		// Token: 0x170001B0 RID: 432
		// (get) Token: 0x0600062F RID: 1583 RVA: 0x00020001 File Offset: 0x0001E201
		// (set) Token: 0x06000630 RID: 1584 RVA: 0x00020009 File Offset: 0x0001E209
		[DataSourceProperty]
		public string SoundId
		{
			get
			{
				return this._soundId;
			}
			set
			{
				if (value != this._soundId)
				{
					this._soundId = value;
					base.OnPropertyChangedWithValue<string>(value, "SoundId");
				}
			}
		}

		// Token: 0x0400028A RID: 650
		internal Action<MapNotificationItemBaseVM> OnRemove;

		// Token: 0x0400028B RID: 651
		internal Action<MapNotificationItemBaseVM> OnFocus;

		// Token: 0x0400028C RID: 652
		protected Action _onInspect;

		// Token: 0x0400028E RID: 654
		private readonly TextObject _removeHintTextObject = new TextObject("{=Bcs9s2tC}Right Click to Remove", null);

		// Token: 0x0400028F RID: 655
		private string _removeHintText;

		// Token: 0x04000290 RID: 656
		private InputKeyItemVM _removeInputKey;

		// Token: 0x04000291 RID: 657
		private bool _isFocused;

		// Token: 0x04000292 RID: 658
		private string _titleText;

		// Token: 0x04000293 RID: 659
		private string _descriptionText;

		// Token: 0x04000294 RID: 660
		private string _soundId;

		// Token: 0x04000295 RID: 661
		private bool _forceInspection;

		// Token: 0x04000296 RID: 662
		private string _notificationIdentifier = "Default";
	}
}
