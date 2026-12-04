using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Helpers;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Buildings;
using TaleWorlds.CampaignSystem.Settlements.Workshops;
using TaleWorlds.CampaignSystem.ViewModelCollection.Input;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu.TownManagement
{
	// Token: 0x020000B1 RID: 177
	public class TownManagementVM : ViewModel
	{
		// Token: 0x0600109E RID: 4254 RVA: 0x00043A2C File Offset: 0x00041C2C
		public TownManagementVM()
		{
			this._settlement = Settlement.CurrentSettlement;
			Settlement settlement = this._settlement;
			if (((settlement != null) ? settlement.Town : null) == null)
			{
				Debug.FailedAssert("Town management initialized with null settlement and/or town!", "C:\\BuildAgent\\work\\mb3\\Source\\Bannerlord\\TaleWorlds.CampaignSystem.ViewModelCollection\\GameMenu\\TownManagement\\TownManagementVM.cs", ".ctor", 27);
				Debug.Print("Town management initialized with null settlement and/or town!", 0, Debug.DebugColor.White, 17592186044416UL);
			}
			this.ProjectSelection = new SettlementProjectSelectionVM(this._settlement, new Action(this.OnChangeInBuildingQueue));
			this.GovernorSelection = new SettlementGovernorSelectionVM(this._settlement, new Action<Hero>(this.OnGovernorSelectionDone));
			this.ReserveControl = new TownManagementReserveControlVM(this._settlement, new Action(this.OnReserveUpdated));
			this.MiddleFirstTextList = new MBBindingList<TownManagementDescriptionItemVM>();
			this.MiddleSecondTextList = new MBBindingList<TownManagementDescriptionItemVM>();
			this.Shops = new MBBindingList<TownManagementShopItemVM>();
			this.Villages = new MBBindingList<TownManagementVillageItemVM>();
			this.Show = false;
			this.IsTown = this._settlement.IsTown;
			this.IsThereCurrentProject = (this._settlement.Town.CurrentBuilding != null);
			this.CurrentGovernor = new HeroVM(this._settlement.Town.Governor ?? CampaignUIHelper.GetTeleportingGovernor(this._settlement, Campaign.Current.GetCampaignBehavior<ITeleportationCampaignBehavior>()), true);
			if (this.CurrentGovernor.Hero != null)
			{
				this.CurrentGovernorTooltip = new BasicTooltipViewModel(() => CampaignUIHelper.GetHeroGovernorEffectsTooltip(this.CurrentGovernor.Hero, this._settlement));
			}
			else
			{
				this.CurrentGovernorTooltip = new BasicTooltipViewModel(() => this.GetAssignGovernorTooltip());
			}
			this.UpdateGovernorSelectionProperties();
			this.RefreshCurrentDevelopment();
			this.RefreshTownManagementStats();
			foreach (Workshop workshop in this._settlement.Town.Workshops)
			{
				WorkshopType workshopType = workshop.WorkshopType;
				if (workshopType != null && !workshopType.IsHidden)
				{
					this.Shops.Add(new TownManagementShopItemVM(workshop));
				}
			}
			foreach (Village village in this._settlement.BoundVillages)
			{
				this.Villages.Add(new TownManagementVillageItemVM(village));
			}
			this.ConsumptionTooltip = new BasicTooltipViewModel(() => CampaignUIHelper.GetSettlementConsumptionTooltip(this._settlement));
			this.RefreshValues();
		}

		// Token: 0x0600109F RID: 4255 RVA: 0x00043C84 File Offset: 0x00041E84
		public override void RefreshValues()
		{
			base.RefreshValues();
			this.CurrentProjectText = new TextObject("{=qBq70qDq}Current Project", null).ToString();
			this.CompletionText = new TextObject("{=Rkh2k1OA}Completion:", null).ToString();
			this.ManageText = new TextObject("{=XseYJYka}Manage", null).ToString();
			this.DoneText = new TextObject("{=WiNRdfsm}Done", null).ToString();
			this.WallsText = new TextObject("{=LsZEdD2z}Walls", null).ToString();
			this.VillagesText = GameTexts.FindText("str_bound_village", null).ToString();
			this.ShopsInSettlementText = GameTexts.FindText("str_shops_in_settlement", null).ToString();
			this.GovernorText = GameTexts.FindText("str_sort_by_governor_label", null).ToString();
			this.MiddleFirstTextList.ApplyActionOnAllItems(delegate(TownManagementDescriptionItemVM x)
			{
				x.RefreshValues();
			});
			this.MiddleSecondTextList.ApplyActionOnAllItems(delegate(TownManagementDescriptionItemVM x)
			{
				x.RefreshValues();
			});
			this.ProjectSelection.RefreshValues();
			this.GovernorSelection.RefreshValues();
			this.ReserveControl.RefreshValues();
			this.Shops.ApplyActionOnAllItems(delegate(TownManagementShopItemVM x)
			{
				x.RefreshValues();
			});
			this.Villages.ApplyActionOnAllItems(delegate(TownManagementVillageItemVM x)
			{
				x.RefreshValues();
			});
			this.CurrentGovernor.RefreshValues();
		}

		// Token: 0x060010A0 RID: 4256 RVA: 0x00043E1C File Offset: 0x0004201C
		private void RefreshTownManagementStats()
		{
			this.MiddleFirstTextList.Clear();
			this.MiddleSecondTextList.Clear();
			ExplainedNumber taxExplanation = Campaign.Current.Models.SettlementTaxModel.CalculateTownTax(this._settlement.Town, true);
			int taxValue = MathF.Round(taxExplanation.ResultNumber);
			BasicTooltipViewModel hint = new BasicTooltipViewModel(() => CampaignUIHelper.GetTooltipForAccumulatingPropertyWithResult(GameTexts.FindText("str_town_management_population_tax", null).ToString(), (float)taxValue, ref taxExplanation));
			GameTexts.SetVariable("LEFT", GameTexts.FindText("str_town_management_population_tax", null));
			this.MiddleFirstTextList.Add(new TownManagementDescriptionItemVM(GameTexts.FindText("str_LEFT_colon", null), taxValue, 0, TownManagementDescriptionItemVM.DescriptionType.Gold, hint));
			BasicTooltipViewModel hint2 = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownDailyProductionTooltip(this._settlement.Town));
			this.MiddleFirstTextList.Add(new TownManagementDescriptionItemVM(GameTexts.FindText("str_town_management_daily_production", null), MathF.Round(Campaign.Current.Models.BuildingConstructionModel.CalculateDailyConstructionPower(this._settlement.Town, false).ResultNumber), 0, TownManagementDescriptionItemVM.DescriptionType.Production, hint2));
			BasicTooltipViewModel hint3 = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownProsperityTooltip(this._settlement.Town));
			this.MiddleFirstTextList.Add(new TownManagementDescriptionItemVM(GameTexts.FindText("str_town_management_prosperity", null), MathF.Round(this._settlement.Town.Prosperity), MathF.Round(Campaign.Current.Models.SettlementProsperityModel.CalculateProsperityChange(this._settlement.Town, false).ResultNumber), TownManagementDescriptionItemVM.DescriptionType.Prosperity, hint3));
			BasicTooltipViewModel hint4 = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownFoodTooltip(this._settlement.Town));
			this.MiddleFirstTextList.Add(new TownManagementDescriptionItemVM(GameTexts.FindText("str_town_management_food", null), MathF.Round(this._settlement.Town.FoodStocks), MathF.Round(Campaign.Current.Models.SettlementFoodModel.CalculateTownFoodStocksChange(this._settlement.Town, true, false).ResultNumber), TownManagementDescriptionItemVM.DescriptionType.Food, hint4));
			BasicTooltipViewModel hint5 = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownLoyaltyTooltip(this._settlement.Town));
			this.MiddleSecondTextList.Add(new TownManagementDescriptionItemVM(GameTexts.FindText("str_town_management_loyalty", null), MathF.Round(this._settlement.Town.Loyalty), MathF.Round(Campaign.Current.Models.SettlementLoyaltyModel.CalculateLoyaltyChange(this._settlement.Town, false).ResultNumber), TownManagementDescriptionItemVM.DescriptionType.Loyalty, hint5));
			BasicTooltipViewModel hint6 = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownSecurityTooltip(this._settlement.Town));
			this.MiddleSecondTextList.Add(new TownManagementDescriptionItemVM(GameTexts.FindText("str_town_management_security", null), MathF.Round(this._settlement.Town.Security), MathF.Round(Campaign.Current.Models.SettlementSecurityModel.CalculateSecurityChange(this._settlement.Town, false).ResultNumber), TownManagementDescriptionItemVM.DescriptionType.Security, hint6));
			BasicTooltipViewModel hint7 = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownMilitiaTooltip(this._settlement.Town));
			this.MiddleSecondTextList.Add(new TownManagementDescriptionItemVM(GameTexts.FindText("str_town_management_militia", null), MathF.Round(this._settlement.Militia), MathF.Round(Campaign.Current.Models.SettlementMilitiaModel.CalculateMilitiaChange(this._settlement, false).ResultNumber), TownManagementDescriptionItemVM.DescriptionType.Militia, hint7));
			BasicTooltipViewModel hint8 = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownGarrisonTooltip(this._settlement.Town));
			Collection<TownManagementDescriptionItemVM> middleSecondTextList = this.MiddleSecondTextList;
			TextObject title = GameTexts.FindText("str_town_management_garrison", null);
			MobileParty garrisonParty = this._settlement.Town.GarrisonParty;
			middleSecondTextList.Add(new TownManagementDescriptionItemVM(title, (garrisonParty != null) ? garrisonParty.Party.NumberOfAllMembers : 0, MathF.Round(SettlementHelper.GetGarrisonChangeExplainedNumber(this._settlement.Town).ResultNumber), TownManagementDescriptionItemVM.DescriptionType.Garrison, hint8));
		}

		// Token: 0x060010A1 RID: 4257 RVA: 0x000441DA File Offset: 0x000423DA
		private void OnChangeInBuildingQueue()
		{
			this.OnProjectSelectionDone();
			this.RefreshTownManagementStats();
		}

		// Token: 0x060010A2 RID: 4258 RVA: 0x000441E8 File Offset: 0x000423E8
		private void RefreshCurrentDevelopment()
		{
			if (this._settlement.Town.CurrentBuilding != null)
			{
				this.IsCurrentProjectDaily = this._settlement.Town.CurrentBuilding.BuildingType.IsDailyProject;
				if (!this.IsCurrentProjectDaily)
				{
					this.CurrentProjectProgress = (int)(BuildingHelper.GetProgressOfBuilding(this.ProjectSelection.CurrentSelectedProject.Building, this._settlement.Town) * 100f);
					this.ProjectSelection.CurrentSelectedProject.RefreshProductionText();
				}
			}
		}

		// Token: 0x060010A3 RID: 4259 RVA: 0x0004426C File Offset: 0x0004246C
		private void OnProjectSelectionDone()
		{
			List<Building> localDevelopmentList = this.ProjectSelection.LocalDevelopmentList;
			Building building = this.ProjectSelection.CurrentDailyDefault.Building;
			if (localDevelopmentList != null)
			{
				BuildingHelper.ChangeCurrentBuildingQueue(localDevelopmentList, this._settlement.Town);
			}
			if (building != this._settlement.Town.Buildings.FirstOrDefault((Building k) => k.IsCurrentlyDefault) && building != null)
			{
				BuildingHelper.ChangeDefaultBuilding(building, this._settlement.Town);
			}
			this.RefreshCurrentDevelopment();
		}

		// Token: 0x060010A4 RID: 4260 RVA: 0x000442FC File Offset: 0x000424FC
		private void OnGovernorSelectionDone(Hero selectedGovernor)
		{
			if (selectedGovernor != this.CurrentGovernor.Hero)
			{
				this.CurrentGovernor = new HeroVM(selectedGovernor, true);
				if (this.CurrentGovernor.Hero != null)
				{
					ChangeGovernorAction.Apply(this._settlement.Town, this.CurrentGovernor.Hero);
					this.CurrentGovernorTooltip = new BasicTooltipViewModel(() => CampaignUIHelper.GetHeroGovernorEffectsTooltip(selectedGovernor, this._settlement));
				}
				else
				{
					ChangeGovernorAction.RemoveGovernorOfIfExists(this._settlement.Town);
					this.CurrentGovernorTooltip = new BasicTooltipViewModel(() => this.GetAssignGovernorTooltip());
				}
			}
			this.UpdateGovernorSelectionProperties();
			this.RefreshTownManagementStats();
		}

		// Token: 0x060010A5 RID: 4261 RVA: 0x000443B8 File Offset: 0x000425B8
		private void UpdateGovernorSelectionProperties()
		{
			this.HasGovernor = (this.CurrentGovernor.Hero != null);
			TextObject hintText;
			this.IsGovernorSelectionEnabled = this.GetCanChangeGovernor(out hintText);
			this.GovernorSelectionDisabledHint = new HintViewModel(hintText, null);
		}

		// Token: 0x060010A6 RID: 4262 RVA: 0x000443F4 File Offset: 0x000425F4
		private bool GetCanChangeGovernor(out TextObject disabledReason)
		{
			HeroVM currentGovernor = this.CurrentGovernor;
			bool flag;
			if (currentGovernor == null)
			{
				flag = false;
			}
			else
			{
				Hero hero = currentGovernor.Hero;
				bool? flag2 = (hero != null) ? new bool?(hero.IsTraveling) : null;
				bool flag3 = true;
				flag = (flag2.GetValueOrDefault() == flag3 & flag2 != null);
			}
			if (flag)
			{
				disabledReason = new TextObject("{=qbqimqMb}{GOVERNOR.NAME} is on the way to be the new governor of {SETTLEMENT_NAME}", null);
				if (this.CurrentGovernor.Hero.CharacterObject != null)
				{
					StringHelpers.SetCharacterProperties("GOVERNOR", this.CurrentGovernor.Hero.CharacterObject, disabledReason, false);
				}
				TextObject textObject = disabledReason;
				string tag = "SETTLEMENT_NAME";
				TextObject name = this._settlement.Name;
				textObject.SetTextVariable(tag, ((name != null) ? name.ToString() : null) ?? string.Empty);
				return false;
			}
			disabledReason = TextObject.GetEmpty();
			return true;
		}

		// Token: 0x060010A7 RID: 4263 RVA: 0x000444B7 File Offset: 0x000426B7
		private void OnReserveUpdated()
		{
			this.RefreshCurrentDevelopment();
			this.RefreshTownManagementStats();
		}

		// Token: 0x060010A8 RID: 4264 RVA: 0x000444C5 File Offset: 0x000426C5
		public void ExecuteDone()
		{
			this.OnProjectSelectionDone();
			this.Show = false;
		}

		// Token: 0x060010A9 RID: 4265 RVA: 0x000444D4 File Offset: 0x000426D4
		public override void OnFinalize()
		{
			base.OnFinalize();
			this.DoneInputKey.OnFinalize();
		}

		// Token: 0x060010AA RID: 4266 RVA: 0x000444E7 File Offset: 0x000426E7
		private string GetAssignGovernorTooltip()
		{
			return GameTexts.FindText("str_clan_assign_governor", null).ToString();
		}

		// Token: 0x060010AB RID: 4267 RVA: 0x000444F9 File Offset: 0x000426F9
		public void SetDoneInputKey(HotKey hotKey)
		{
			this.DoneInputKey = InputKeyItemVM.CreateFromHotKey(hotKey, true);
		}

		// Token: 0x17000557 RID: 1367
		// (get) Token: 0x060010AC RID: 4268 RVA: 0x00044508 File Offset: 0x00042708
		// (set) Token: 0x060010AD RID: 4269 RVA: 0x00044510 File Offset: 0x00042710
		[DataSourceProperty]
		public InputKeyItemVM DoneInputKey
		{
			get
			{
				return this._doneInputKey;
			}
			set
			{
				if (value != this._doneInputKey)
				{
					this._doneInputKey = value;
					base.OnPropertyChangedWithValue<InputKeyItemVM>(value, "DoneInputKey");
				}
			}
		}

		// Token: 0x17000558 RID: 1368
		// (get) Token: 0x060010AE RID: 4270 RVA: 0x0004452E File Offset: 0x0004272E
		// (set) Token: 0x060010AF RID: 4271 RVA: 0x00044536 File Offset: 0x00042736
		[DataSourceProperty]
		public string CompletionText
		{
			get
			{
				return this._completionText;
			}
			set
			{
				if (value != this._completionText)
				{
					this._completionText = value;
					base.OnPropertyChangedWithValue<string>(value, "CompletionText");
				}
			}
		}

		// Token: 0x17000559 RID: 1369
		// (get) Token: 0x060010B0 RID: 4272 RVA: 0x00044559 File Offset: 0x00042759
		// (set) Token: 0x060010B1 RID: 4273 RVA: 0x00044561 File Offset: 0x00042761
		[DataSourceProperty]
		public string GovernorText
		{
			get
			{
				return this._governorText;
			}
			set
			{
				if (value != this._governorText)
				{
					this._governorText = value;
					base.OnPropertyChangedWithValue<string>(value, "GovernorText");
				}
			}
		}

		// Token: 0x1700055A RID: 1370
		// (get) Token: 0x060010B2 RID: 4274 RVA: 0x00044584 File Offset: 0x00042784
		// (set) Token: 0x060010B3 RID: 4275 RVA: 0x0004458C File Offset: 0x0004278C
		[DataSourceProperty]
		public string ManageText
		{
			get
			{
				return this._manageText;
			}
			set
			{
				if (value != this._manageText)
				{
					this._manageText = value;
					base.OnPropertyChangedWithValue<string>(value, "ManageText");
				}
			}
		}

		// Token: 0x1700055B RID: 1371
		// (get) Token: 0x060010B4 RID: 4276 RVA: 0x000445AF File Offset: 0x000427AF
		// (set) Token: 0x060010B5 RID: 4277 RVA: 0x000445B7 File Offset: 0x000427B7
		[DataSourceProperty]
		public string DoneText
		{
			get
			{
				return this._doneText;
			}
			set
			{
				if (value != this._doneText)
				{
					this._doneText = value;
					base.OnPropertyChangedWithValue<string>(value, "DoneText");
				}
			}
		}

		// Token: 0x1700055C RID: 1372
		// (get) Token: 0x060010B6 RID: 4278 RVA: 0x000445DA File Offset: 0x000427DA
		// (set) Token: 0x060010B7 RID: 4279 RVA: 0x000445E2 File Offset: 0x000427E2
		[DataSourceProperty]
		public string WallsText
		{
			get
			{
				return this._wallsText;
			}
			set
			{
				if (value != this._wallsText)
				{
					this._wallsText = value;
					base.OnPropertyChangedWithValue<string>(value, "WallsText");
				}
			}
		}

		// Token: 0x1700055D RID: 1373
		// (get) Token: 0x060010B8 RID: 4280 RVA: 0x00044605 File Offset: 0x00042805
		// (set) Token: 0x060010B9 RID: 4281 RVA: 0x0004460D File Offset: 0x0004280D
		[DataSourceProperty]
		public string CurrentProjectText
		{
			get
			{
				return this._currentProjectText;
			}
			set
			{
				if (value != this._currentProjectText)
				{
					this._currentProjectText = value;
					base.OnPropertyChangedWithValue<string>(value, "CurrentProjectText");
				}
			}
		}

		// Token: 0x1700055E RID: 1374
		// (get) Token: 0x060010BA RID: 4282 RVA: 0x00044630 File Offset: 0x00042830
		// (set) Token: 0x060010BB RID: 4283 RVA: 0x00044638 File Offset: 0x00042838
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

		// Token: 0x1700055F RID: 1375
		// (get) Token: 0x060010BC RID: 4284 RVA: 0x0004465B File Offset: 0x0004285B
		// (set) Token: 0x060010BD RID: 4285 RVA: 0x00044663 File Offset: 0x00042863
		[DataSourceProperty]
		public bool HasGovernor
		{
			get
			{
				return this._hasGovernor;
			}
			set
			{
				if (value != this._hasGovernor)
				{
					this._hasGovernor = value;
					base.OnPropertyChangedWithValue(value, "HasGovernor");
				}
			}
		}

		// Token: 0x17000560 RID: 1376
		// (get) Token: 0x060010BE RID: 4286 RVA: 0x00044681 File Offset: 0x00042881
		// (set) Token: 0x060010BF RID: 4287 RVA: 0x00044689 File Offset: 0x00042889
		[DataSourceProperty]
		public bool IsGovernorSelectionEnabled
		{
			get
			{
				return this._isGovernorSelectionEnabled;
			}
			set
			{
				if (value != this._isGovernorSelectionEnabled)
				{
					this._isGovernorSelectionEnabled = value;
					base.OnPropertyChangedWithValue(value, "IsGovernorSelectionEnabled");
				}
			}
		}

		// Token: 0x17000561 RID: 1377
		// (get) Token: 0x060010C0 RID: 4288 RVA: 0x000446A7 File Offset: 0x000428A7
		// (set) Token: 0x060010C1 RID: 4289 RVA: 0x000446AF File Offset: 0x000428AF
		[DataSourceProperty]
		public bool IsTown
		{
			get
			{
				return this._isTown;
			}
			set
			{
				if (value != this._isTown)
				{
					this._isTown = value;
					base.OnPropertyChangedWithValue(value, "IsTown");
				}
			}
		}

		// Token: 0x17000562 RID: 1378
		// (get) Token: 0x060010C2 RID: 4290 RVA: 0x000446CD File Offset: 0x000428CD
		// (set) Token: 0x060010C3 RID: 4291 RVA: 0x000446D5 File Offset: 0x000428D5
		[DataSourceProperty]
		public bool Show
		{
			get
			{
				return this._show;
			}
			set
			{
				if (value != this._show)
				{
					this._show = value;
					base.OnPropertyChangedWithValue(value, "Show");
				}
			}
		}

		// Token: 0x17000563 RID: 1379
		// (get) Token: 0x060010C4 RID: 4292 RVA: 0x000446F3 File Offset: 0x000428F3
		// (set) Token: 0x060010C5 RID: 4293 RVA: 0x000446FB File Offset: 0x000428FB
		[DataSourceProperty]
		public bool IsThereCurrentProject
		{
			get
			{
				return this._isThereCurrentProject;
			}
			set
			{
				if (value != this._isThereCurrentProject)
				{
					this._isThereCurrentProject = value;
					base.OnPropertyChangedWithValue(value, "IsThereCurrentProject");
				}
			}
		}

		// Token: 0x17000564 RID: 1380
		// (get) Token: 0x060010C6 RID: 4294 RVA: 0x00044719 File Offset: 0x00042919
		// (set) Token: 0x060010C7 RID: 4295 RVA: 0x00044721 File Offset: 0x00042921
		[DataSourceProperty]
		public bool IsSelectingGovernor
		{
			get
			{
				return this._isSelectingGovernor;
			}
			set
			{
				if (value != this._isSelectingGovernor)
				{
					this._isSelectingGovernor = value;
					base.OnPropertyChangedWithValue(value, "IsSelectingGovernor");
				}
			}
		}

		// Token: 0x17000565 RID: 1381
		// (get) Token: 0x060010C8 RID: 4296 RVA: 0x0004473F File Offset: 0x0004293F
		// (set) Token: 0x060010C9 RID: 4297 RVA: 0x00044747 File Offset: 0x00042947
		[DataSourceProperty]
		public MBBindingList<TownManagementDescriptionItemVM> MiddleFirstTextList
		{
			get
			{
				return this._middleLeftTextList;
			}
			set
			{
				if (value != this._middleLeftTextList)
				{
					this._middleLeftTextList = value;
					base.OnPropertyChanged("MiddleLeftTextList");
				}
			}
		}

		// Token: 0x17000566 RID: 1382
		// (get) Token: 0x060010CA RID: 4298 RVA: 0x00044764 File Offset: 0x00042964
		// (set) Token: 0x060010CB RID: 4299 RVA: 0x0004476C File Offset: 0x0004296C
		[DataSourceProperty]
		public MBBindingList<TownManagementDescriptionItemVM> MiddleSecondTextList
		{
			get
			{
				return this._middleRightTextList;
			}
			set
			{
				if (value != this._middleRightTextList)
				{
					this._middleRightTextList = value;
					base.OnPropertyChanged("MiddleRightTextList");
				}
			}
		}

		// Token: 0x17000567 RID: 1383
		// (get) Token: 0x060010CC RID: 4300 RVA: 0x00044789 File Offset: 0x00042989
		// (set) Token: 0x060010CD RID: 4301 RVA: 0x00044791 File Offset: 0x00042991
		[DataSourceProperty]
		public MBBindingList<TownManagementShopItemVM> Shops
		{
			get
			{
				return this._shops;
			}
			set
			{
				if (value != this._shops)
				{
					this._shops = value;
					base.OnPropertyChangedWithValue<MBBindingList<TownManagementShopItemVM>>(value, "Shops");
				}
			}
		}

		// Token: 0x17000568 RID: 1384
		// (get) Token: 0x060010CE RID: 4302 RVA: 0x000447AF File Offset: 0x000429AF
		// (set) Token: 0x060010CF RID: 4303 RVA: 0x000447B7 File Offset: 0x000429B7
		[DataSourceProperty]
		public MBBindingList<TownManagementVillageItemVM> Villages
		{
			get
			{
				return this._villages;
			}
			set
			{
				if (value != this._villages)
				{
					this._villages = value;
					base.OnPropertyChangedWithValue<MBBindingList<TownManagementVillageItemVM>>(value, "Villages");
				}
			}
		}

		// Token: 0x17000569 RID: 1385
		// (get) Token: 0x060010D0 RID: 4304 RVA: 0x000447D5 File Offset: 0x000429D5
		// (set) Token: 0x060010D1 RID: 4305 RVA: 0x000447DD File Offset: 0x000429DD
		[DataSourceProperty]
		public HintViewModel GovernorSelectionDisabledHint
		{
			get
			{
				return this._governorSelectionDisabledHint;
			}
			set
			{
				if (value != this._governorSelectionDisabledHint)
				{
					this._governorSelectionDisabledHint = value;
					base.OnPropertyChangedWithValue<HintViewModel>(value, "GovernorSelectionDisabledHint");
				}
			}
		}

		// Token: 0x1700056A RID: 1386
		// (get) Token: 0x060010D2 RID: 4306 RVA: 0x000447FB File Offset: 0x000429FB
		// (set) Token: 0x060010D3 RID: 4307 RVA: 0x00044803 File Offset: 0x00042A03
		[DataSourceProperty]
		public string VillagesText
		{
			get
			{
				return this._villagesText;
			}
			set
			{
				if (value != this._villagesText)
				{
					this._villagesText = value;
					base.OnPropertyChangedWithValue<string>(value, "VillagesText");
				}
			}
		}

		// Token: 0x1700056B RID: 1387
		// (get) Token: 0x060010D4 RID: 4308 RVA: 0x00044826 File Offset: 0x00042A26
		// (set) Token: 0x060010D5 RID: 4309 RVA: 0x0004482E File Offset: 0x00042A2E
		[DataSourceProperty]
		public string ShopsInSettlementText
		{
			get
			{
				return this._shopsInSettlementText;
			}
			set
			{
				if (value != this._shopsInSettlementText)
				{
					this._shopsInSettlementText = value;
					base.OnPropertyChangedWithValue<string>(value, "ShopsInSettlementText");
				}
			}
		}

		// Token: 0x1700056C RID: 1388
		// (get) Token: 0x060010D6 RID: 4310 RVA: 0x00044851 File Offset: 0x00042A51
		// (set) Token: 0x060010D7 RID: 4311 RVA: 0x00044859 File Offset: 0x00042A59
		[DataSourceProperty]
		public bool IsCurrentProjectDaily
		{
			get
			{
				return this._isCurrentProjectDaily;
			}
			set
			{
				if (value != this._isCurrentProjectDaily)
				{
					this._isCurrentProjectDaily = value;
					base.OnPropertyChangedWithValue(value, "IsCurrentProjectDaily");
				}
			}
		}

		// Token: 0x1700056D RID: 1389
		// (get) Token: 0x060010D8 RID: 4312 RVA: 0x00044877 File Offset: 0x00042A77
		// (set) Token: 0x060010D9 RID: 4313 RVA: 0x0004487F File Offset: 0x00042A7F
		[DataSourceProperty]
		public int CurrentProjectProgress
		{
			get
			{
				return this._currentProjectProgress;
			}
			set
			{
				if (value != this._currentProjectProgress)
				{
					this._currentProjectProgress = value;
					base.OnPropertyChangedWithValue(value, "CurrentProjectProgress");
				}
			}
		}

		// Token: 0x1700056E RID: 1390
		// (get) Token: 0x060010DA RID: 4314 RVA: 0x0004489D File Offset: 0x00042A9D
		// (set) Token: 0x060010DB RID: 4315 RVA: 0x000448A5 File Offset: 0x00042AA5
		[DataSourceProperty]
		public SettlementProjectSelectionVM ProjectSelection
		{
			get
			{
				return this._projectSelection;
			}
			set
			{
				if (value != this._projectSelection)
				{
					this._projectSelection = value;
					base.OnPropertyChangedWithValue<SettlementProjectSelectionVM>(value, "ProjectSelection");
				}
			}
		}

		// Token: 0x1700056F RID: 1391
		// (get) Token: 0x060010DC RID: 4316 RVA: 0x000448C3 File Offset: 0x00042AC3
		// (set) Token: 0x060010DD RID: 4317 RVA: 0x000448CB File Offset: 0x00042ACB
		[DataSourceProperty]
		public SettlementGovernorSelectionVM GovernorSelection
		{
			get
			{
				return this._governorSelection;
			}
			set
			{
				if (value != this._governorSelection)
				{
					this._governorSelection = value;
					base.OnPropertyChangedWithValue<SettlementGovernorSelectionVM>(value, "GovernorSelection");
				}
			}
		}

		// Token: 0x17000570 RID: 1392
		// (get) Token: 0x060010DE RID: 4318 RVA: 0x000448E9 File Offset: 0x00042AE9
		// (set) Token: 0x060010DF RID: 4319 RVA: 0x000448F1 File Offset: 0x00042AF1
		[DataSourceProperty]
		public TownManagementReserveControlVM ReserveControl
		{
			get
			{
				return this._reserveControl;
			}
			set
			{
				if (value != this._reserveControl)
				{
					this._reserveControl = value;
					base.OnPropertyChangedWithValue<TownManagementReserveControlVM>(value, "ReserveControl");
				}
			}
		}

		// Token: 0x17000571 RID: 1393
		// (get) Token: 0x060010E0 RID: 4320 RVA: 0x0004490F File Offset: 0x00042B0F
		// (set) Token: 0x060010E1 RID: 4321 RVA: 0x00044917 File Offset: 0x00042B17
		[DataSourceProperty]
		public BasicTooltipViewModel CurrentGovernorTooltip
		{
			get
			{
				return this._currentGovernorTooltip;
			}
			set
			{
				if (value != this._currentGovernorTooltip)
				{
					this._currentGovernorTooltip = value;
					base.OnPropertyChangedWithValue<BasicTooltipViewModel>(value, "CurrentGovernorTooltip");
				}
			}
		}

		// Token: 0x17000572 RID: 1394
		// (get) Token: 0x060010E2 RID: 4322 RVA: 0x00044935 File Offset: 0x00042B35
		// (set) Token: 0x060010E3 RID: 4323 RVA: 0x0004493D File Offset: 0x00042B3D
		[DataSourceProperty]
		public HeroVM CurrentGovernor
		{
			get
			{
				return this._currentGovernor;
			}
			set
			{
				if (value != this._currentGovernor)
				{
					this._currentGovernor = value;
					base.OnPropertyChangedWithValue<HeroVM>(value, "CurrentGovernor");
				}
			}
		}

		// Token: 0x17000573 RID: 1395
		// (get) Token: 0x060010E4 RID: 4324 RVA: 0x0004495B File Offset: 0x00042B5B
		// (set) Token: 0x060010E5 RID: 4325 RVA: 0x00044963 File Offset: 0x00042B63
		[DataSourceProperty]
		public BasicTooltipViewModel ConsumptionTooltip
		{
			get
			{
				return this._consumptionTooltip;
			}
			set
			{
				if (value != this._consumptionTooltip)
				{
					this._consumptionTooltip = value;
					base.OnPropertyChangedWithValue<BasicTooltipViewModel>(value, "ConsumptionTooltip");
				}
			}
		}

		// Token: 0x0400078C RID: 1932
		private readonly Settlement _settlement;

		// Token: 0x0400078D RID: 1933
		private InputKeyItemVM _doneInputKey;

		// Token: 0x0400078E RID: 1934
		private bool _isThereCurrentProject;

		// Token: 0x0400078F RID: 1935
		private bool _isSelectingGovernor;

		// Token: 0x04000790 RID: 1936
		private SettlementProjectSelectionVM _projectSelection;

		// Token: 0x04000791 RID: 1937
		private SettlementGovernorSelectionVM _governorSelection;

		// Token: 0x04000792 RID: 1938
		private TownManagementReserveControlVM _reserveControl;

		// Token: 0x04000793 RID: 1939
		private MBBindingList<TownManagementDescriptionItemVM> _middleLeftTextList;

		// Token: 0x04000794 RID: 1940
		private MBBindingList<TownManagementDescriptionItemVM> _middleRightTextList;

		// Token: 0x04000795 RID: 1941
		private MBBindingList<TownManagementShopItemVM> _shops;

		// Token: 0x04000796 RID: 1942
		private MBBindingList<TownManagementVillageItemVM> _villages;

		// Token: 0x04000797 RID: 1943
		private HintViewModel _governorSelectionDisabledHint;

		// Token: 0x04000798 RID: 1944
		private bool _show;

		// Token: 0x04000799 RID: 1945
		private bool _isTown;

		// Token: 0x0400079A RID: 1946
		private bool _hasGovernor;

		// Token: 0x0400079B RID: 1947
		private bool _isGovernorSelectionEnabled;

		// Token: 0x0400079C RID: 1948
		private string _titleText;

		// Token: 0x0400079D RID: 1949
		private bool _isCurrentProjectDaily;

		// Token: 0x0400079E RID: 1950
		private int _currentProjectProgress;

		// Token: 0x0400079F RID: 1951
		private string _currentProjectText;

		// Token: 0x040007A0 RID: 1952
		private HeroVM _currentGovernor;

		// Token: 0x040007A1 RID: 1953
		private BasicTooltipViewModel _currentGovernorTooltip;

		// Token: 0x040007A2 RID: 1954
		private string _manageText;

		// Token: 0x040007A3 RID: 1955
		private string _doneText;

		// Token: 0x040007A4 RID: 1956
		private string _wallsText;

		// Token: 0x040007A5 RID: 1957
		private string _completionText;

		// Token: 0x040007A6 RID: 1958
		private string _villagesText;

		// Token: 0x040007A7 RID: 1959
		private string _shopsInSettlementText;

		// Token: 0x040007A8 RID: 1960
		private BasicTooltipViewModel _consumptionTooltip;

		// Token: 0x040007A9 RID: 1961
		private string _governorText;
	}
}
