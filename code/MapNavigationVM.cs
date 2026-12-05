using System;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;

namespace TaleWorlds.CampaignSystem.ViewModelCollection.Map.MapBar
{
	// Token: 0x02000063 RID: 99
	public class MapNavigationVM : ViewModel
	{
		// Token: 0x060006DE RID: 1758 RVA: 0x00022450 File Offset: 0x00020650
		public MapNavigationVM(INavigationHandler navigationHandler, Func<MapBarShortcuts> getMapBarShortcuts)
		{
			this._navigationHandler = navigationHandler;
			this._getMapBarShortcuts = getMapBarShortcuts;
			this._viewDataTracker = Campaign.Current.GetCampaignBehavior<IViewDataTracker>();
			this.NavigationItems = new MBBindingList<MapNavigationItemVM>();
			INavigationElement[] elements = navigationHandler.GetElements();
			for (int i = 0; i < elements.Length; i++)
			{
				this.NavigationItems.Add(new MapNavigationItemVM(elements[i]));
			}
			this.RefreshValues();
		}

		// Token: 0x060006DF RID: 1759 RVA: 0x000224BC File Offset: 0x000206BC
		public override void RefreshValues()
		{
			base.RefreshValues();
			this._shortcuts = this._getMapBarShortcuts();
			this.EncyclopediaHint = new HintViewModel(GameTexts.FindText("str_encyclopedia", null), null);
			this.CampHint = new HintViewModel(GameTexts.FindText("str_camp", null), null);
			this.FinanceHint = new HintViewModel(GameTexts.FindText("str_finance", null), null);
			this.CenterCameraHint = new HintViewModel(GameTexts.FindText("str_return_to_hero", null), null);
			this.Refresh();
			this.NavigationItems.ApplyActionOnAllItems(delegate(MapNavigationItemVM n)
			{
				n.RefreshValues();
			});
		}

		// Token: 0x060006E0 RID: 1760 RVA: 0x0002256C File Offset: 0x0002076C
		public override void OnFinalize()
		{
			base.OnFinalize();
			this._navigationHandler = null;
			this._getMapBarShortcuts = null;
			this.NavigationItems.ApplyActionOnAllItems(delegate(MapNavigationItemVM n)
			{
				n.OnFinalize();
			});
		}

		// Token: 0x060006E1 RID: 1761 RVA: 0x000225AC File Offset: 0x000207AC
		public void Refresh()
		{
			this.RefreshStates();
			this._viewDataTracker.UpdatePartyNotification();
		}

		// Token: 0x060006E2 RID: 1762 RVA: 0x000225BF File Offset: 0x000207BF
		public void Tick()
		{
			this.RefreshStates();
		}

		// Token: 0x060006E3 RID: 1763 RVA: 0x000225C7 File Offset: 0x000207C7
		protected virtual void RefreshStates()
		{
			this.NavigationItems.ApplyActionOnAllItems(delegate(MapNavigationItemVM n)
			{
				n.RefreshStates(false);
			});
		}

		// Token: 0x060006E4 RID: 1764 RVA: 0x000225F3 File Offset: 0x000207F3
		public void ExecuteOpenQuests()
		{
			this._navigationHandler.OpenQuests();
		}

		// Token: 0x060006E5 RID: 1765 RVA: 0x00022600 File Offset: 0x00020800
		public void ExecuteOpenInventory()
		{
			this._navigationHandler.OpenInventory();
		}

		// Token: 0x060006E6 RID: 1766 RVA: 0x0002260D File Offset: 0x0002080D
		public void ExecuteOpenParty()
		{
			this._navigationHandler.OpenParty();
		}

		// Token: 0x060006E7 RID: 1767 RVA: 0x0002261A File Offset: 0x0002081A
		public void ExecuteOpenCharacterDeveloper()
		{
			this._navigationHandler.OpenCharacterDeveloper();
		}

		// Token: 0x060006E8 RID: 1768 RVA: 0x00022627 File Offset: 0x00020827
		public void ExecuteOpenKingdom()
		{
			this._navigationHandler.OpenKingdom();
		}

		// Token: 0x060006E9 RID: 1769 RVA: 0x00022634 File Offset: 0x00020834
		public void ExecuteOpenClan()
		{
			this._navigationHandler.OpenClan();
		}

		// Token: 0x060006EA RID: 1770 RVA: 0x00022641 File Offset: 0x00020841
		public void ExecuteOpenEscapeMenu()
		{
			this._navigationHandler.OpenEscapeMenu();
		}

		// Token: 0x060006EB RID: 1771 RVA: 0x0002264E File Offset: 0x0002084E
		public void ExecuteOpenMainHeroKingdomEncyclopedia()
		{
			if (Hero.MainHero.MapFaction != null)
			{
				Campaign.Current.EncyclopediaManager.GoToLink(Hero.MainHero.MapFaction.EncyclopediaLink);
			}
		}

		// Token: 0x170001D2 RID: 466
		// (get) Token: 0x060006EC RID: 1772 RVA: 0x0002267A File Offset: 0x0002087A
		// (set) Token: 0x060006ED RID: 1773 RVA: 0x00022682 File Offset: 0x00020882
		[DataSourceProperty]
		public MBBindingList<MapNavigationItemVM> NavigationItems
		{
			get
			{
				return this._navigationItems;
			}
			set
			{
				if (value != this._navigationItems)
				{
					this._navigationItems = value;
					base.OnPropertyChangedWithValue<MBBindingList<MapNavigationItemVM>>(value, "NavigationItems");
				}
			}
		}

		// Token: 0x170001D3 RID: 467
		// (get) Token: 0x060006EE RID: 1774 RVA: 0x000226A0 File Offset: 0x000208A0
		// (set) Token: 0x060006EF RID: 1775 RVA: 0x000226A8 File Offset: 0x000208A8
		[DataSourceProperty]
		public HintViewModel FinanceHint
		{
			get
			{
				return this._financeHint;
			}
			set
			{
				if (value != this._financeHint)
				{
					this._financeHint = value;
					base.OnPropertyChangedWithValue<HintViewModel>(value, "FinanceHint");
				}
			}
		}

		// Token: 0x170001D4 RID: 468
		// (get) Token: 0x060006F0 RID: 1776 RVA: 0x000226C6 File Offset: 0x000208C6
		// (set) Token: 0x060006F1 RID: 1777 RVA: 0x000226CE File Offset: 0x000208CE
		[DataSourceProperty]
		public HintViewModel EncyclopediaHint
		{
			get
			{
				return this._encyclopediaHint;
			}
			set
			{
				if (value != this._encyclopediaHint)
				{
					this._encyclopediaHint = value;
					base.OnPropertyChangedWithValue<HintViewModel>(value, "EncyclopediaHint");
				}
			}
		}

		// Token: 0x170001D5 RID: 469
		// (get) Token: 0x060006F2 RID: 1778 RVA: 0x000226EC File Offset: 0x000208EC
		// (set) Token: 0x060006F3 RID: 1779 RVA: 0x000226F4 File Offset: 0x000208F4
		[DataSourceProperty]
		public HintViewModel CenterCameraHint
		{
			get
			{
				return this._centerCameraHint;
			}
			set
			{
				if (value != this._centerCameraHint)
				{
					this._centerCameraHint = value;
					base.OnPropertyChangedWithValue<HintViewModel>(value, "CenterCameraHint");
				}
			}
		}

		// Token: 0x170001D6 RID: 470
		// (get) Token: 0x060006F4 RID: 1780 RVA: 0x00022712 File Offset: 0x00020912
		// (set) Token: 0x060006F5 RID: 1781 RVA: 0x0002271A File Offset: 0x0002091A
		[DataSourceProperty]
		public HintViewModel CampHint
		{
			get
			{
				return this._campHint;
			}
			set
			{
				if (value != this._campHint)
				{
					this._campHint = value;
					base.OnPropertyChangedWithValue<HintViewModel>(value, "CampHint");
				}
			}
		}

		// Token: 0x040002F1 RID: 753
		protected INavigationHandler _navigationHandler;

		// Token: 0x040002F2 RID: 754
		protected Func<MapBarShortcuts> _getMapBarShortcuts;

		// Token: 0x040002F3 RID: 755
		protected MapBarShortcuts _shortcuts;

		// Token: 0x040002F4 RID: 756
		protected readonly IViewDataTracker _viewDataTracker;

		// Token: 0x040002F5 RID: 757
		private MBBindingList<MapNavigationItemVM> _navigationItems;

		// Token: 0x040002F6 RID: 758
		private HintViewModel _encyclopediaHint;

		// Token: 0x040002F7 RID: 759
		private HintViewModel _financeHint;

		// Token: 0x040002F8 RID: 760
		private HintViewModel _centerCameraHint;

		// Token: 0x040002F9 RID: 761
		private HintViewModel _campHint;
	}
}
