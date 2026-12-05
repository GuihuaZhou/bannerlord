using System;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace TaleWorlds.CampaignSystem.ViewModelCollection.Map.MapBar
{
	// Token: 0x02000062 RID: 98
	public class MapNavigationItemVM : ViewModel
	{
		// Token: 0x060006C7 RID: 1735 RVA: 0x000221D0 File Offset: 0x000203D0
		public MapNavigationItemVM(INavigationElement navigationElement)
		{
			this.NavigationElement = navigationElement;
			this.Tooltip = new BasicTooltipViewModel(() => this.GetTooltip());
			this.AlertTooltip = new BasicTooltipViewModel(() => this.GetAlertTooltip());
			this.ItemId = this.NavigationElement.StringId;
			this.RefreshStates(true);
			this.RefreshValues();
		}

		// Token: 0x060006C8 RID: 1736 RVA: 0x00022238 File Offset: 0x00020438
		private string GetTooltip()
		{
			NavigationPermissionItem permission = this.NavigationElement.Permission;
			if (permission.IsAuthorized || this.NavigationElement.IsActive)
			{
				TextObject tooltip = this.NavigationElement.Tooltip;
				if (tooltip == null)
				{
					return null;
				}
				return tooltip.ToString();
			}
			else
			{
				TextObject reasonString = permission.ReasonString;
				if (reasonString == null)
				{
					return null;
				}
				return reasonString.ToString();
			}
		}

		// Token: 0x060006C9 RID: 1737 RVA: 0x00022290 File Offset: 0x00020490
		private string GetAlertTooltip()
		{
			TextObject alertTooltip = this.NavigationElement.AlertTooltip;
			if (alertTooltip == null)
			{
				return null;
			}
			return alertTooltip.ToString();
		}

		// Token: 0x060006CA RID: 1738 RVA: 0x000222A8 File Offset: 0x000204A8
		public override void RefreshValues()
		{
			base.RefreshValues();
			this.AlertText = GameTexts.FindText("str_map_bar_alert", null).ToString();
		}

		// Token: 0x060006CB RID: 1739 RVA: 0x000222C8 File Offset: 0x000204C8
		public void RefreshStates(bool forceRefresh = false)
		{
			this.IsActive = this.NavigationElement.IsActive;
			this.HasAlert = this.NavigationElement.HasAlert;
			this.IsEnabled = this.NavigationElement.Permission.IsAuthorized;
		}

		// Token: 0x060006CC RID: 1740 RVA: 0x00022310 File Offset: 0x00020510
		public void ExecuteOpen()
		{
			this.NavigationElement.OpenView();
		}

		// Token: 0x060006CD RID: 1741 RVA: 0x0002231D File Offset: 0x0002051D
		public void ExecuteGoToLink()
		{
			this.NavigationElement.GoToLink();
		}

		// Token: 0x170001CB RID: 459
		// (get) Token: 0x060006CE RID: 1742 RVA: 0x0002232A File Offset: 0x0002052A
		// (set) Token: 0x060006CF RID: 1743 RVA: 0x00022332 File Offset: 0x00020532
		[DataSourceProperty]
		public bool IsEnabled
		{
			get
			{
				return this._isEnabled;
			}
			set
			{
				if (value != this._isEnabled)
				{
					this._isEnabled = value;
					base.OnPropertyChangedWithValue(value, "IsEnabled");
				}
			}
		}

		// Token: 0x170001CC RID: 460
		// (get) Token: 0x060006D0 RID: 1744 RVA: 0x00022350 File Offset: 0x00020550
		// (set) Token: 0x060006D1 RID: 1745 RVA: 0x00022358 File Offset: 0x00020558
		[DataSourceProperty]
		public bool IsActive
		{
			get
			{
				return this._isActive;
			}
			set
			{
				if (value != this._isActive)
				{
					this._isActive = value;
					base.OnPropertyChangedWithValue(value, "IsActive");
				}
			}
		}

		// Token: 0x170001CD RID: 461
		// (get) Token: 0x060006D2 RID: 1746 RVA: 0x00022376 File Offset: 0x00020576
		// (set) Token: 0x060006D3 RID: 1747 RVA: 0x0002237E File Offset: 0x0002057E
		[DataSourceProperty]
		public bool HasAlert
		{
			get
			{
				return this._hasAlert;
			}
			set
			{
				if (value != this._hasAlert)
				{
					this._hasAlert = value;
					base.OnPropertyChangedWithValue(value, "HasAlert");
				}
			}
		}

		// Token: 0x170001CE RID: 462
		// (get) Token: 0x060006D4 RID: 1748 RVA: 0x0002239C File Offset: 0x0002059C
		// (set) Token: 0x060006D5 RID: 1749 RVA: 0x000223A4 File Offset: 0x000205A4
		[DataSourceProperty]
		public string ItemId
		{
			get
			{
				return this._itemId;
			}
			set
			{
				if (value != this._itemId)
				{
					this._itemId = value;
					base.OnPropertyChangedWithValue<string>(value, "ItemId");
				}
			}
		}

		// Token: 0x170001CF RID: 463
		// (get) Token: 0x060006D6 RID: 1750 RVA: 0x000223C7 File Offset: 0x000205C7
		// (set) Token: 0x060006D7 RID: 1751 RVA: 0x000223CF File Offset: 0x000205CF
		[DataSourceProperty]
		public string AlertText
		{
			get
			{
				return this._alertText;
			}
			set
			{
				if (value != this._alertText)
				{
					this._alertText = value;
					base.OnPropertyChangedWithValue<string>(value, "AlertText");
				}
			}
		}

		// Token: 0x170001D0 RID: 464
		// (get) Token: 0x060006D8 RID: 1752 RVA: 0x000223F2 File Offset: 0x000205F2
		// (set) Token: 0x060006D9 RID: 1753 RVA: 0x000223FA File Offset: 0x000205FA
		[DataSourceProperty]
		public BasicTooltipViewModel Tooltip
		{
			get
			{
				return this._tooltip;
			}
			set
			{
				if (value != this._tooltip)
				{
					this._tooltip = value;
					base.OnPropertyChangedWithValue<BasicTooltipViewModel>(value, "Tooltip");
				}
			}
		}

		// Token: 0x170001D1 RID: 465
		// (get) Token: 0x060006DA RID: 1754 RVA: 0x00022418 File Offset: 0x00020618
		// (set) Token: 0x060006DB RID: 1755 RVA: 0x00022420 File Offset: 0x00020620
		[DataSourceProperty]
		public BasicTooltipViewModel AlertTooltip
		{
			get
			{
				return this._alertTooltip;
			}
			set
			{
				if (value != this._alertTooltip)
				{
					this._alertTooltip = value;
					base.OnPropertyChangedWithValue<BasicTooltipViewModel>(value, "AlertTooltip");
				}
			}
		}

		// Token: 0x040002E9 RID: 745
		public readonly INavigationElement NavigationElement;

		// Token: 0x040002EA RID: 746
		private bool _isEnabled;

		// Token: 0x040002EB RID: 747
		private bool _isActive;

		// Token: 0x040002EC RID: 748
		private bool _hasAlert;

		// Token: 0x040002ED RID: 749
		private string _itemId;

		// Token: 0x040002EE RID: 750
		private string _alertText;

		// Token: 0x040002EF RID: 751
		private BasicTooltipViewModel _tooltip;

		// Token: 0x040002F0 RID: 752
		private BasicTooltipViewModel _alertTooltip;
	}
}
