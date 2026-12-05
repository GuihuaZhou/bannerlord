using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Library.EventSystem;
using TaleWorlds.Localization;

namespace TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions
{
	// Token: 0x0200007A RID: 122
	public class DecisionOptionVM : ViewModel
	{
		// Token: 0x170002D1 RID: 721
		// (get) Token: 0x0600099C RID: 2460 RVA: 0x0002A8FA File Offset: 0x00028AFA
		// (set) Token: 0x0600099D RID: 2461 RVA: 0x0002A902 File Offset: 0x00028B02
		public DecisionOutcome Option { get; private set; }

		// Token: 0x170002D2 RID: 722
		// (get) Token: 0x0600099E RID: 2462 RVA: 0x0002A90B File Offset: 0x00028B0B
		// (set) Token: 0x0600099F RID: 2463 RVA: 0x0002A913 File Offset: 0x00028B13
		public KingdomDecision Decision { get; private set; }

		// Token: 0x060009A0 RID: 2464 RVA: 0x0002A91C File Offset: 0x00028B1C
		public DecisionOptionVM(DecisionOutcome option, KingdomDecision decision, KingdomElection kingdomDecisionMaker, Action<DecisionOptionVM> onSelect, Action<DecisionOptionVM> onSupportStrengthChange)
		{
			this._onSelect = onSelect;
			this._onSupportStrengthChange = onSupportStrengthChange;
			this._kingdomDecisionMaker = kingdomDecisionMaker;
			this.Decision = decision;
			this.CurrentSupportWeight = Supporter.SupportWeights.Choose;
			this.OptionHint = new HintViewModel();
			this.IsPlayerSupporter = !this._kingdomDecisionMaker.IsPlayerChooser;
			this.SupportersOfThisOption = new MBBindingList<DecisionSupporterVM>();
			this.Option = option;
			if (option != null)
			{
				Clan sponsorClan = option.SponsorClan;
				if (((sponsorClan != null) ? sponsorClan.Leader : null) != null)
				{
					this.Sponsor = new HeroVM(option.SponsorClan.Leader, false);
				}
				List<Supporter> supporterList = option.SupporterList;
				if (supporterList != null && supporterList.Count > 0)
				{
					foreach (Supporter supporter in option.SupporterList)
					{
						if (supporter.SupportWeight > Supporter.SupportWeights.StayNeutral)
						{
							if (supporter.Clan != option.SponsorClan)
							{
								this.SupportersOfThisOption.Add(new DecisionSupporterVM(supporter.Name, supporter.ImagePath, supporter.Clan, supporter.SupportWeight));
							}
							else
							{
								this.SponsorWeightImagePath = DecisionSupporterVM.GetSupporterWeightImagePath(supporter.SupportWeight);
							}
						}
					}
				}
				this.IsOptionForAbstain = false;
			}
			else
			{
				this.IsOptionForAbstain = true;
			}
			this.RefreshValues();
			this.RefreshSupportOptionEnabled();
			this.RefreshCanChooseOption();
		}

		// Token: 0x060009A1 RID: 2465 RVA: 0x0002AA94 File Offset: 0x00028C94
		public override void RefreshValues()
		{
			base.RefreshValues();
			if (this.Option != null)
			{
				this.Name = this.Option.GetDecisionTitle().ToString();
				this.Description = this.Option.GetDecisionDescription().ToString();
			}
			else
			{
				this.Name = GameTexts.FindText("str_abstain", null).ToString();
				this.Description = GameTexts.FindText(this.IsPlayerSupporter ? "str_kingdom_decision_abstain_desc" : "str_kingdom_decision_ruler_abstain_desc", null).ToString();
			}
			MBBindingList<DecisionSupporterVM> supportersOfThisOption = this.SupportersOfThisOption;
			if (supportersOfThisOption == null)
			{
				return;
			}
			supportersOfThisOption.ApplyActionOnAllItems(delegate(DecisionSupporterVM x)
			{
				x.RefreshValues();
			});
		}

		// Token: 0x060009A2 RID: 2466 RVA: 0x0002AB48 File Offset: 0x00028D48
		private void ExecuteShowSupporterTooltip()
		{
			DecisionOutcome option = this.Option;
			if (option != null && option.SupporterList.Count > 0)
			{
				List<TooltipProperty> list = new List<TooltipProperty>();
				this._kingdomDecisionMaker.DetermineOfficialSupport();
				foreach (Supporter supporter in this.Option.SupporterList)
				{
					if (supporter.SupportWeight > Supporter.SupportWeights.StayNeutral && !supporter.IsPlayer)
					{
						int influenceCost = this.Decision.GetInfluenceCost(this.Option, supporter.Clan, supporter.SupportWeight);
						GameTexts.SetVariable("AMOUNT", influenceCost);
						GameTexts.SetVariable("INFLUENCE_ICON", "{=!}<img src=\"General\\Icons\\Influence@2x\" extend=\"5\">");
						list.Add(new TooltipProperty(supporter.Name.ToString(), GameTexts.FindText("str_amount_with_influence_icon", null).ToString(), 0, false, TooltipProperty.TooltipPropertyFlags.None, null));
					}
				}
				InformationManager.ShowTooltip(typeof(List<TooltipProperty>), new object[]
				{
					list
				});
			}
		}

		// Token: 0x060009A3 RID: 2467 RVA: 0x0002AC58 File Offset: 0x00028E58
		private void ExecuteHideSupporterTooltip()
		{
			MBInformationManager.HideInformations();
		}

		// Token: 0x060009A4 RID: 2468 RVA: 0x0002AC60 File Offset: 0x00028E60
		private void RefreshSupportOptionEnabled()
		{
			int influenceCostOfOutcome = this._kingdomDecisionMaker.GetInfluenceCostOfOutcome(this.Option, Clan.PlayerClan, Supporter.SupportWeights.SlightlyFavor);
			int influenceCostOfOutcome2 = this._kingdomDecisionMaker.GetInfluenceCostOfOutcome(this.Option, Clan.PlayerClan, Supporter.SupportWeights.StronglyFavor);
			int influenceCostOfOutcome3 = this._kingdomDecisionMaker.GetInfluenceCostOfOutcome(this.Option, Clan.PlayerClan, Supporter.SupportWeights.FullyPush);
			this.SupportOption1Text = influenceCostOfOutcome.ToString();
			this.SupportOption2Text = influenceCostOfOutcome2.ToString();
			this.SupportOption3Text = influenceCostOfOutcome3.ToString();
			this.IsSupportOption1Enabled = ((float)influenceCostOfOutcome <= Clan.PlayerClan.Influence && !this.IsOptionForAbstain);
			this.IsSupportOption2Enabled = ((float)influenceCostOfOutcome2 <= Clan.PlayerClan.Influence && !this.IsOptionForAbstain);
			this.IsSupportOption3Enabled = ((float)influenceCostOfOutcome3 <= Clan.PlayerClan.Influence && !this.IsOptionForAbstain);
		}

		// Token: 0x060009A5 RID: 2469 RVA: 0x0002AD3C File Offset: 0x00028F3C
		private void OnSupportStrengthChange(int index)
		{
			if (!this.IsOptionForAbstain)
			{
				switch (index)
				{
				case 0:
					this.CurrentSupportWeight = Supporter.SupportWeights.SlightlyFavor;
					break;
				case 1:
					this.CurrentSupportWeight = Supporter.SupportWeights.StronglyFavor;
					break;
				case 2:
					this.CurrentSupportWeight = Supporter.SupportWeights.FullyPush;
					break;
				}
				this._kingdomDecisionMaker.OnPlayerSupport((!this.IsOptionForAbstain) ? this.Option : null, this.CurrentSupportWeight);
				this._onSupportStrengthChange(this);
			}
		}

		// Token: 0x060009A6 RID: 2470 RVA: 0x0002ADAC File Offset: 0x00028FAC
		public void AfterKingChooseOutcome()
		{
			this._hasKingChoosen = true;
			this.RefreshCanChooseOption();
		}

		// Token: 0x060009A7 RID: 2471 RVA: 0x0002ADBC File Offset: 0x00028FBC
		private void RefreshCanChooseOption()
		{
			if (this._hasKingChoosen)
			{
				this.CanBeChosen = false;
				return;
			}
			if (this.IsOptionForAbstain)
			{
				this.CanBeChosen = true;
				return;
			}
			if (this.IsPlayerSupporter)
			{
				this.CanBeChosen = ((float)this._kingdomDecisionMaker.GetInfluenceCostOfOutcome(this.Option, Clan.PlayerClan, Supporter.SupportWeights.SlightlyFavor) <= Clan.PlayerClan.Influence);
			}
			else
			{
				int influenceCostOfOutcome = this._kingdomDecisionMaker.GetInfluenceCostOfOutcome(this.Option, Clan.PlayerClan, Supporter.SupportWeights.Choose);
				this.CanBeChosen = ((float)influenceCostOfOutcome <= Clan.PlayerClan.Influence || influenceCostOfOutcome == 0);
			}
			this.OptionHint.HintText = (this.CanBeChosen ? TextObject.GetEmpty() : new TextObject("{=Xmw93W6a}Not Enough Influence", null));
		}

		// Token: 0x060009A8 RID: 2472 RVA: 0x0002AE78 File Offset: 0x00029078
		private void ExecuteSelection()
		{
			this._onSelect(this);
			Game game = Game.Current;
			if (game == null)
			{
				return;
			}
			EventManager eventManager = game.EventManager;
			if (eventManager == null)
			{
				return;
			}
			eventManager.TriggerEvent<PlayerSelectedAKingdomDecisionOptionEvent>(new PlayerSelectedAKingdomDecisionOptionEvent(this.Option));
		}

		// Token: 0x170002D3 RID: 723
		// (get) Token: 0x060009A9 RID: 2473 RVA: 0x0002AEAA File Offset: 0x000290AA
		// (set) Token: 0x060009AA RID: 2474 RVA: 0x0002AEB2 File Offset: 0x000290B2
		[DataSourceProperty]
		public HintViewModel OptionHint
		{
			get
			{
				return this._optionHint;
			}
			set
			{
				if (value != this._optionHint)
				{
					this._optionHint = value;
					base.OnPropertyChangedWithValue<HintViewModel>(value, "OptionHint");
				}
			}
		}

		// Token: 0x170002D4 RID: 724
		// (get) Token: 0x060009AB RID: 2475 RVA: 0x0002AED0 File Offset: 0x000290D0
		// (set) Token: 0x060009AC RID: 2476 RVA: 0x0002AED8 File Offset: 0x000290D8
		[DataSourceProperty]
		public MBBindingList<DecisionSupporterVM> SupportersOfThisOption
		{
			get
			{
				return this._supportersOfThisOption;
			}
			set
			{
				if (value != this._supportersOfThisOption)
				{
					this._supportersOfThisOption = value;
					base.OnPropertyChangedWithValue<MBBindingList<DecisionSupporterVM>>(value, "SupportersOfThisOption");
				}
			}
		}

		// Token: 0x170002D5 RID: 725
		// (get) Token: 0x060009AD RID: 2477 RVA: 0x0002AEF6 File Offset: 0x000290F6
		// (set) Token: 0x060009AE RID: 2478 RVA: 0x0002AEFE File Offset: 0x000290FE
		[DataSourceProperty]
		public HeroVM Sponsor
		{
			get
			{
				return this._sponsor;
			}
			set
			{
				if (value != this._sponsor)
				{
					this._sponsor = value;
					base.OnPropertyChangedWithValue<HeroVM>(value, "Sponsor");
				}
			}
		}

		// Token: 0x170002D6 RID: 726
		// (get) Token: 0x060009AF RID: 2479 RVA: 0x0002AF1C File Offset: 0x0002911C
		// (set) Token: 0x060009B0 RID: 2480 RVA: 0x0002AF24 File Offset: 0x00029124
		[DataSourceProperty]
		public string Name
		{
			get
			{
				return this._name;
			}
			set
			{
				if (value != this._name)
				{
					this._name = value;
					base.OnPropertyChangedWithValue<string>(value, "Name");
				}
			}
		}

		// Token: 0x170002D7 RID: 727
		// (get) Token: 0x060009B1 RID: 2481 RVA: 0x0002AF47 File Offset: 0x00029147
		// (set) Token: 0x060009B2 RID: 2482 RVA: 0x0002AF4F File Offset: 0x0002914F
		[DataSourceProperty]
		public string SponsorWeightImagePath
		{
			get
			{
				return this._sponsorWeightImagePath;
			}
			set
			{
				if (value != this._sponsorWeightImagePath)
				{
					this._sponsorWeightImagePath = value;
					base.OnPropertyChangedWithValue<string>(value, "SponsorWeightImagePath");
				}
			}
		}

		// Token: 0x170002D8 RID: 728
		// (get) Token: 0x060009B3 RID: 2483 RVA: 0x0002AF72 File Offset: 0x00029172
		// (set) Token: 0x060009B4 RID: 2484 RVA: 0x0002AF7A File Offset: 0x0002917A
		[DataSourceProperty]
		public bool CanBeChosen
		{
			get
			{
				return this._canBeChosen;
			}
			set
			{
				if (value != this._canBeChosen)
				{
					this._canBeChosen = value;
					base.OnPropertyChangedWithValue(value, "CanBeChosen");
				}
			}
		}

		// Token: 0x170002D9 RID: 729
		// (get) Token: 0x060009B5 RID: 2485 RVA: 0x0002AF98 File Offset: 0x00029198
		// (set) Token: 0x060009B6 RID: 2486 RVA: 0x0002AFA0 File Offset: 0x000291A0
		[DataSourceProperty]
		public bool IsKingsOutcome
		{
			get
			{
				return this._isKingsOutcome;
			}
			set
			{
				if (value != this._isKingsOutcome)
				{
					this._isKingsOutcome = value;
					base.OnPropertyChangedWithValue(value, "IsKingsOutcome");
				}
			}
		}

		// Token: 0x170002DA RID: 730
		// (get) Token: 0x060009B7 RID: 2487 RVA: 0x0002AFBE File Offset: 0x000291BE
		// (set) Token: 0x060009B8 RID: 2488 RVA: 0x0002AFC6 File Offset: 0x000291C6
		[DataSourceProperty]
		public bool IsPlayerSupporter
		{
			get
			{
				return this._isPlayerSupporter;
			}
			set
			{
				if (value != this._isPlayerSupporter)
				{
					this._isPlayerSupporter = value;
					base.OnPropertyChangedWithValue(value, "IsPlayerSupporter");
				}
			}
		}

		// Token: 0x170002DB RID: 731
		// (get) Token: 0x060009B9 RID: 2489 RVA: 0x0002AFE4 File Offset: 0x000291E4
		// (set) Token: 0x060009BA RID: 2490 RVA: 0x0002AFEC File Offset: 0x000291EC
		[DataSourceProperty]
		public bool IsHighlightEnabled
		{
			get
			{
				return this._isHighlightEnabled;
			}
			set
			{
				if (value != this._isHighlightEnabled)
				{
					this._isHighlightEnabled = value;
					base.OnPropertyChangedWithValue(value, "IsHighlightEnabled");
				}
			}
		}

		// Token: 0x170002DC RID: 732
		// (get) Token: 0x060009BB RID: 2491 RVA: 0x0002B00A File Offset: 0x0002920A
		// (set) Token: 0x060009BC RID: 2492 RVA: 0x0002B012 File Offset: 0x00029212
		[DataSourceProperty]
		public int WinPercentage
		{
			get
			{
				return this._winPercentage;
			}
			set
			{
				if (value != this._winPercentage)
				{
					this._winPercentage = value;
					base.OnPropertyChangedWithValue(value, "WinPercentage");
					GameTexts.SetVariable("NUMBER", value);
					this.WinPercentageStr = GameTexts.FindText("str_NUMBER_percent", null).ToString();
				}
			}
		}

		// Token: 0x170002DD RID: 733
		// (get) Token: 0x060009BD RID: 2493 RVA: 0x0002B051 File Offset: 0x00029251
		// (set) Token: 0x060009BE RID: 2494 RVA: 0x0002B059 File Offset: 0x00029259
		[DataSourceProperty]
		public string WinPercentageStr
		{
			get
			{
				return this._winPercentageStr;
			}
			set
			{
				if (value != this._winPercentageStr)
				{
					this._winPercentageStr = value;
					base.OnPropertyChangedWithValue<string>(value, "WinPercentageStr");
				}
			}
		}

		// Token: 0x170002DE RID: 734
		// (get) Token: 0x060009BF RID: 2495 RVA: 0x0002B07C File Offset: 0x0002927C
		// (set) Token: 0x060009C0 RID: 2496 RVA: 0x0002B084 File Offset: 0x00029284
		[DataSourceProperty]
		public string Description
		{
			get
			{
				return this._description;
			}
			set
			{
				if (value != this._description)
				{
					this._description = value;
					base.OnPropertyChangedWithValue<string>(value, "Description");
				}
			}
		}

		// Token: 0x170002DF RID: 735
		// (get) Token: 0x060009C1 RID: 2497 RVA: 0x0002B0A7 File Offset: 0x000292A7
		// (set) Token: 0x060009C2 RID: 2498 RVA: 0x0002B0AF File Offset: 0x000292AF
		[DataSourceProperty]
		public int InitialPercentage
		{
			get
			{
				return this._initialPercentage;
			}
			set
			{
				if (value != this._initialPercentage)
				{
					this._initialPercentage = value;
					base.OnPropertyChangedWithValue(value, "InitialPercentage");
				}
			}
		}

		// Token: 0x170002E0 RID: 736
		// (get) Token: 0x060009C3 RID: 2499 RVA: 0x0002B0CD File Offset: 0x000292CD
		// (set) Token: 0x060009C4 RID: 2500 RVA: 0x0002B0D5 File Offset: 0x000292D5
		[DataSourceProperty]
		public int InfluenceCost
		{
			get
			{
				return this._influenceCost;
			}
			set
			{
				if (value != this._influenceCost)
				{
					this._influenceCost = value;
					base.OnPropertyChangedWithValue(value, "InfluenceCost");
				}
			}
		}

		// Token: 0x170002E1 RID: 737
		// (get) Token: 0x060009C5 RID: 2501 RVA: 0x0002B0F3 File Offset: 0x000292F3
		// (set) Token: 0x060009C6 RID: 2502 RVA: 0x0002B0FB File Offset: 0x000292FB
		[DataSourceProperty]
		public bool IsSelected
		{
			get
			{
				return this._isSelected;
			}
			set
			{
				if (value != this._isSelected)
				{
					this._isSelected = value;
					base.OnPropertyChangedWithValue(value, "IsSelected");
				}
			}
		}

		// Token: 0x170002E2 RID: 738
		// (get) Token: 0x060009C7 RID: 2503 RVA: 0x0002B119 File Offset: 0x00029319
		// (set) Token: 0x060009C8 RID: 2504 RVA: 0x0002B121 File Offset: 0x00029321
		[DataSourceProperty]
		public bool IsOptionForAbstain
		{
			get
			{
				return this._isOptionForAbstain;
			}
			set
			{
				if (value != this._isOptionForAbstain)
				{
					this._isOptionForAbstain = value;
					base.OnPropertyChangedWithValue(value, "IsOptionForAbstain");
				}
			}
		}

		// Token: 0x170002E3 RID: 739
		// (get) Token: 0x060009C9 RID: 2505 RVA: 0x0002B13F File Offset: 0x0002933F
		// (set) Token: 0x060009CA RID: 2506 RVA: 0x0002B147 File Offset: 0x00029347
		[DataSourceProperty]
		public Supporter.SupportWeights CurrentSupportWeight
		{
			get
			{
				return this._currentSupportWeight;
			}
			set
			{
				if (value != this._currentSupportWeight)
				{
					this._currentSupportWeight = value;
					base.OnPropertyChanged("CurrentSupportWeight");
					this.CurrentSupportWeightIndex = (int)value;
				}
			}
		}

		// Token: 0x170002E4 RID: 740
		// (get) Token: 0x060009CB RID: 2507 RVA: 0x0002B16B File Offset: 0x0002936B
		// (set) Token: 0x060009CC RID: 2508 RVA: 0x0002B173 File Offset: 0x00029373
		[DataSourceProperty]
		public int CurrentSupportWeightIndex
		{
			get
			{
				return this._currentSupportWeightIndex;
			}
			set
			{
				if (value != this._currentSupportWeightIndex)
				{
					this._currentSupportWeightIndex = value;
					base.OnPropertyChangedWithValue(value, "CurrentSupportWeightIndex");
				}
			}
		}

		// Token: 0x170002E5 RID: 741
		// (get) Token: 0x060009CD RID: 2509 RVA: 0x0002B191 File Offset: 0x00029391
		// (set) Token: 0x060009CE RID: 2510 RVA: 0x0002B199 File Offset: 0x00029399
		[DataSourceProperty]
		public string SupportOption1Text
		{
			get
			{
				return this._supportOption1Text;
			}
			set
			{
				if (value != this._supportOption1Text)
				{
					this._supportOption1Text = value;
					base.OnPropertyChangedWithValue<string>(value, "SupportOption1Text");
				}
			}
		}

		// Token: 0x170002E6 RID: 742
		// (get) Token: 0x060009CF RID: 2511 RVA: 0x0002B1BC File Offset: 0x000293BC
		// (set) Token: 0x060009D0 RID: 2512 RVA: 0x0002B1C4 File Offset: 0x000293C4
		[DataSourceProperty]
		public string SupportOption2Text
		{
			get
			{
				return this._supportOption2Text;
			}
			set
			{
				if (value != this._supportOption2Text)
				{
					this._supportOption2Text = value;
					base.OnPropertyChangedWithValue<string>(value, "SupportOption2Text");
				}
			}
		}

		// Token: 0x170002E7 RID: 743
		// (get) Token: 0x060009D1 RID: 2513 RVA: 0x0002B1E7 File Offset: 0x000293E7
		// (set) Token: 0x060009D2 RID: 2514 RVA: 0x0002B1EF File Offset: 0x000293EF
		[DataSourceProperty]
		public string SupportOption3Text
		{
			get
			{
				return this._supportOption3Text;
			}
			set
			{
				if (value != this._supportOption3Text)
				{
					this._supportOption3Text = value;
					base.OnPropertyChangedWithValue<string>(value, "SupportOption3Text");
				}
			}
		}

		// Token: 0x170002E8 RID: 744
		// (get) Token: 0x060009D3 RID: 2515 RVA: 0x0002B212 File Offset: 0x00029412
		// (set) Token: 0x060009D4 RID: 2516 RVA: 0x0002B21A File Offset: 0x0002941A
		[DataSourceProperty]
		public bool IsSupportOption1Enabled
		{
			get
			{
				return this._isSupportOption1Enabled;
			}
			set
			{
				if (value != this._isSupportOption1Enabled)
				{
					this._isSupportOption1Enabled = value;
					base.OnPropertyChangedWithValue(value, "IsSupportOption1Enabled");
				}
			}
		}

		// Token: 0x170002E9 RID: 745
		// (get) Token: 0x060009D5 RID: 2517 RVA: 0x0002B238 File Offset: 0x00029438
		// (set) Token: 0x060009D6 RID: 2518 RVA: 0x0002B240 File Offset: 0x00029440
		[DataSourceProperty]
		public bool IsSupportOption2Enabled
		{
			get
			{
				return this._isSupportOption2Enabled;
			}
			set
			{
				if (value != this._isSupportOption2Enabled)
				{
					this._isSupportOption2Enabled = value;
					base.OnPropertyChangedWithValue(value, "IsSupportOption2Enabled");
				}
			}
		}

		// Token: 0x170002EA RID: 746
		// (get) Token: 0x060009D7 RID: 2519 RVA: 0x0002B25E File Offset: 0x0002945E
		// (set) Token: 0x060009D8 RID: 2520 RVA: 0x0002B266 File Offset: 0x00029466
		[DataSourceProperty]
		public bool IsSupportOption3Enabled
		{
			get
			{
				return this._isSupportOption3Enabled;
			}
			set
			{
				if (value != this._isSupportOption3Enabled)
				{
					this._isSupportOption3Enabled = value;
					base.OnPropertyChangedWithValue(value, "IsSupportOption3Enabled");
				}
			}
		}

		// Token: 0x04000438 RID: 1080
		private readonly Action<DecisionOptionVM> _onSelect;

		// Token: 0x04000439 RID: 1081
		private readonly Action<DecisionOptionVM> _onSupportStrengthChange;

		// Token: 0x0400043A RID: 1082
		private readonly KingdomElection _kingdomDecisionMaker;

		// Token: 0x0400043B RID: 1083
		private bool _hasKingChoosen;

		// Token: 0x0400043C RID: 1084
		private MBBindingList<DecisionSupporterVM> _supportersOfThisOption;

		// Token: 0x0400043D RID: 1085
		private HeroVM _sponsor;

		// Token: 0x0400043E RID: 1086
		private bool _isOptionForAbstain;

		// Token: 0x0400043F RID: 1087
		private bool _isPlayerSupporter;

		// Token: 0x04000440 RID: 1088
		private bool _isSelected;

		// Token: 0x04000441 RID: 1089
		private bool _canBeChosen;

		// Token: 0x04000442 RID: 1090
		private bool _isKingsOutcome;

		// Token: 0x04000443 RID: 1091
		private bool _isHighlightEnabled;

		// Token: 0x04000444 RID: 1092
		private int _winPercentage = -1;

		// Token: 0x04000445 RID: 1093
		private int _influenceCost;

		// Token: 0x04000446 RID: 1094
		private int _initialPercentage = -99;

		// Token: 0x04000447 RID: 1095
		private int _currentSupportWeightIndex;

		// Token: 0x04000448 RID: 1096
		private string _name;

		// Token: 0x04000449 RID: 1097
		private string _description;

		// Token: 0x0400044A RID: 1098
		private string _winPercentageStr;

		// Token: 0x0400044B RID: 1099
		private string _sponsorWeightImagePath;

		// Token: 0x0400044C RID: 1100
		private Supporter.SupportWeights _currentSupportWeight;

		// Token: 0x0400044D RID: 1101
		private string _supportOption1Text;

		// Token: 0x0400044E RID: 1102
		private bool _isSupportOption1Enabled;

		// Token: 0x0400044F RID: 1103
		private string _supportOption2Text;

		// Token: 0x04000450 RID: 1104
		private bool _isSupportOption2Enabled;

		// Token: 0x04000451 RID: 1105
		private string _supportOption3Text;

		// Token: 0x04000452 RID: 1106
		private bool _isSupportOption3Enabled;

		// Token: 0x04000453 RID: 1107
		private HintViewModel _optionHint;
	}
}
