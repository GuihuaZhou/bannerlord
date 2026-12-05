using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.ViewModelCollection.Input;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Core.ViewModelCollection.Tutorial;
using TaleWorlds.Library;
using TaleWorlds.Library.EventSystem;
using TaleWorlds.Localization;

namespace TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions.ItemTypes
{
	// Token: 0x0200007F RID: 127
	public class DecisionItemBaseVM : ViewModel
	{
		// Token: 0x17000304 RID: 772
		// (get) Token: 0x06000A1D RID: 2589 RVA: 0x0002C027 File Offset: 0x0002A227
		// (set) Token: 0x06000A1E RID: 2590 RVA: 0x0002C02F File Offset: 0x0002A22F
		public KingdomElection KingdomDecisionMaker { get; private set; }

		// Token: 0x17000305 RID: 773
		// (get) Token: 0x06000A1F RID: 2591 RVA: 0x0002C038 File Offset: 0x0002A238
		private float _currentInfluenceCost
		{
			get
			{
				if (this._currentSelectedOption != null && !this._currentSelectedOption.IsOptionForAbstain)
				{
					if (!this.IsPlayerSupporter)
					{
						return (float)Campaign.Current.Models.ClanPoliticsModel.GetInfluenceRequiredToOverrideKingdomDecision(this.KingdomDecisionMaker.PossibleOutcomes.MaxBy((DecisionOutcome o) => o.WinChance), this._currentSelectedOption.Option, this._decision);
					}
					if (this._currentSelectedOption.CurrentSupportWeight != Supporter.SupportWeights.Choose)
					{
						return (float)this.KingdomDecisionMaker.GetInfluenceCostOfOutcome(this._currentSelectedOption.Option, Clan.PlayerClan, this._currentSelectedOption.CurrentSupportWeight);
					}
				}
				return 0f;
			}
		}

		// Token: 0x06000A20 RID: 2592 RVA: 0x0002C0F8 File Offset: 0x0002A2F8
		public DecisionItemBaseVM(KingdomDecision decision, Action onDecisionOver)
		{
			this._decision = decision;
			this._onDecisionOver = onDecisionOver;
			this.DecisionType = 0;
			this.DecisionOptionsList = new MBBindingList<DecisionOptionVM>();
			this.EndDecisionHint = new HintViewModel();
			CampaignEvents.KingdomDecisionConcluded.AddNonSerializedListener(this, new Action<KingdomDecision, DecisionOutcome, bool>(this.OnKingdomDecisionConcluded));
			this.RefreshValues();
			this.InitValues();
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
			eventManager.RegisterEvent<TutorialNotificationElementChangeEvent>(new Action<TutorialNotificationElementChangeEvent>(this.OnTutorialNotificationElementIDChange));
		}

		// Token: 0x06000A21 RID: 2593 RVA: 0x0002C190 File Offset: 0x0002A390
		private void OnKingdomDecisionConcluded(KingdomDecision decision, DecisionOutcome outcome, bool isPlayerInvolved)
		{
			if (decision == this._decision)
			{
				this.IsKingsDecisionOver = true;
				this.CurrentStageIndex = 1;
				foreach (DecisionOptionVM decisionOptionVM in this.DecisionOptionsList)
				{
					if (decisionOptionVM.Option == outcome)
					{
						decisionOptionVM.IsKingsOutcome = true;
					}
					decisionOptionVM.AfterKingChooseOutcome();
				}
			}
		}

		// Token: 0x06000A22 RID: 2594 RVA: 0x0002C204 File Offset: 0x0002A404
		public override void RefreshValues()
		{
			base.RefreshValues();
			this.DoneText = GameTexts.FindText("str_done", null).ToString();
			GameTexts.SetVariable("TOTAL_INFLUENCE", MathF.Round(Hero.MainHero.Clan.Influence));
			this.TotalInfluenceText = GameTexts.FindText("str_total_influence", null).ToString();
			this.RefreshInfluenceCost();
			MBBindingList<DecisionOptionVM> decisionOptionsList = this.DecisionOptionsList;
			if (decisionOptionsList == null)
			{
				return;
			}
			decisionOptionsList.ApplyActionOnAllItems(delegate(DecisionOptionVM x)
			{
				x.RefreshValues();
			});
		}

		// Token: 0x06000A23 RID: 2595 RVA: 0x0002C298 File Offset: 0x0002A498
		protected virtual void InitValues()
		{
			this.DecisionOptionsList.Clear();
			this.KingdomDecisionMaker = new KingdomElection(this._decision);
			this.KingdomDecisionMaker.StartElection();
			this.CurrentStageIndex = ((!this.KingdomDecisionMaker.IsPlayerChooser) ? 0 : 1);
			this.IsPlayerSupporter = !this.KingdomDecisionMaker.IsPlayerChooser;
			this.KingdomDecisionMaker.DetermineOfficialSupport();
			foreach (DecisionOutcome decisionOutcome in this.KingdomDecisionMaker.PossibleOutcomes)
			{
				DecisionOptionVM item = new DecisionOptionVM(decisionOutcome, this._decision, this.KingdomDecisionMaker, new Action<DecisionOptionVM>(this.OnChangeVote), new Action<DecisionOptionVM>(this.OnSupportStrengthChange))
				{
					WinPercentage = MathF.Round(decisionOutcome.WinChance * 100f),
					InitialPercentage = MathF.Round(decisionOutcome.WinChance * 100f)
				};
				this.DecisionOptionsList.Add(item);
			}
			DecisionOptionVM item2 = new DecisionOptionVM(null, null, this.KingdomDecisionMaker, new Action<DecisionOptionVM>(this.OnChangeVote), new Action<DecisionOptionVM>(this.OnSupportStrengthChange));
			this.DecisionOptionsList.Add(item2);
			this.TitleText = this.KingdomDecisionMaker.GetTitle().ToString();
			this.DescriptionText = this.KingdomDecisionMaker.GetDescription().ToString();
			this.RefreshInfluenceCost();
			this.RefreshCanEndDecision();
			this.RefreshRelationChangeText();
			this.IsActive = true;
		}

		// Token: 0x06000A24 RID: 2596 RVA: 0x0002C424 File Offset: 0x0002A624
		private void OnChangeVote(DecisionOptionVM target)
		{
			if (this._currentSelectedOption != target)
			{
				if (this._currentSelectedOption != null)
				{
					this._currentSelectedOption.IsSelected = false;
				}
				this._currentSelectedOption = target;
				this._currentSelectedOption.IsSelected = true;
				if (this._currentSelectedOption.IsOptionForAbstain && !this.IsPlayerSupporter)
				{
					this.KingdomDecisionMaker.OnPlayerAbstainedAsRuler();
				}
				else
				{
					this.KingdomDecisionMaker.OnPlayerSupport(this._currentSelectedOption.Option, this._currentSelectedOption.CurrentSupportWeight);
				}
				this.RefreshWinPercentages();
				this.RefreshInfluenceCost();
				this.RefreshCanEndDecision();
				this.RefreshRelationChangeText();
			}
		}

		// Token: 0x06000A25 RID: 2597 RVA: 0x0002C4BF File Offset: 0x0002A6BF
		private void OnSupportStrengthChange(DecisionOptionVM option)
		{
			this.RefreshWinPercentages();
			this.RefreshCanEndDecision();
			this.RefreshRelationChangeText();
			this.RefreshInfluenceCost();
		}

		// Token: 0x06000A26 RID: 2598 RVA: 0x0002C4DC File Offset: 0x0002A6DC
		private void RefreshWinPercentages()
		{
			this.KingdomDecisionMaker.DetermineOfficialSupport();
			using (List<DecisionOutcome>.Enumerator enumerator = this.KingdomDecisionMaker.PossibleOutcomes.GetEnumerator())
			{
				while (enumerator.MoveNext())
				{
					DecisionOutcome option = enumerator.Current;
					DecisionOptionVM decisionOptionVM = this.DecisionOptionsList.FirstOrDefault((DecisionOptionVM c) => c.Option == option);
					if (decisionOptionVM == null)
					{
						Debug.FailedAssert("Couldn't find option to update win chance for!", "C:\\BuildAgent\\work\\mb3\\Source\\Bannerlord\\TaleWorlds.CampaignSystem.ViewModelCollection\\KingdomManagement\\Decisions\\ItemTypes\\DecisionItemBaseVM.cs", "RefreshWinPercentages", 190);
					}
					else
					{
						decisionOptionVM.WinPercentage = (int)MathF.Round(option.WinChance * 100f, 2);
					}
				}
			}
			int num = (from d in this.DecisionOptionsList
			where !d.IsOptionForAbstain
			select d).Sum((DecisionOptionVM d) => d.WinPercentage);
			if (num != 100)
			{
				int num2 = 100 - num;
				List<DecisionOptionVM> list = (from opt in this.DecisionOptionsList
				where opt.Sponsor != null
				select opt).ToList<DecisionOptionVM>();
				int num3 = (from opt in list
				select opt.WinPercentage).Sum();
				if (num3 == 0)
				{
					int num4 = num2 / list.Count;
					foreach (DecisionOptionVM decisionOptionVM2 in list)
					{
						decisionOptionVM2.WinPercentage += num4;
					}
					list[0].WinPercentage += num2 - num4 * list.Count;
					return;
				}
				int num5 = 0;
				foreach (DecisionOptionVM decisionOptionVM3 in (from opt in list
				where opt.WinPercentage > 0
				select opt).ToList<DecisionOptionVM>())
				{
					int num6 = MathF.Floor((float)num2 * ((float)decisionOptionVM3.WinPercentage / (float)num3));
					decisionOptionVM3.WinPercentage += num6;
					num5 += num6;
				}
				list[0].WinPercentage += num2 - num5;
			}
		}

		// Token: 0x06000A27 RID: 2599 RVA: 0x0002C778 File Offset: 0x0002A978
		private void RefreshInfluenceCost()
		{
			if (this._currentInfluenceCost > 0f)
			{
				GameTexts.SetVariable("AMOUNT", this._currentInfluenceCost);
				GameTexts.SetVariable("INFLUENCE_ICON", "{=!}<img src=\"General\\Icons\\Influence@2x\" extend=\"5\">");
				this.InfluenceCostText = GameTexts.FindText(this.IsPlayerSupporter ? "str_decision_influence_cost" : "str_decision_ruler_influence_cost", null).ToString();
				return;
			}
			this.InfluenceCostText = "";
		}

		// Token: 0x06000A28 RID: 2600 RVA: 0x0002C7E4 File Offset: 0x0002A9E4
		private void RefreshRelationChangeText()
		{
			this.RelationChangeText = "";
			DecisionOptionVM currentSelectedOption = this._currentSelectedOption;
			if (currentSelectedOption != null && !currentSelectedOption.IsOptionForAbstain)
			{
				DecisionOptionVM currentSelectedOption2 = this._currentSelectedOption;
				if (currentSelectedOption2 == null || currentSelectedOption2.CurrentSupportWeight > Supporter.SupportWeights.Choose)
				{
					foreach (DecisionOptionVM decisionOptionVM in this.DecisionOptionsList)
					{
						DecisionOutcome option = decisionOptionVM.Option;
						if (((option != null) ? option.SponsorClan : null) != null && decisionOptionVM.Option.SponsorClan != Clan.PlayerClan)
						{
							bool flag = this._currentSelectedOption == decisionOptionVM;
							GameTexts.SetVariable("HERO_NAME", decisionOptionVM.Option.SponsorClan.Leader.EncyclopediaLinkWithName);
							string text = flag ? GameTexts.FindText("str_decision_relation_increase", null).ToString() : GameTexts.FindText("str_decision_relation_decrease", null).ToString();
							if (string.IsNullOrEmpty(this.RelationChangeText))
							{
								this.RelationChangeText = text;
							}
							else
							{
								GameTexts.SetVariable("newline", "\n");
								GameTexts.SetVariable("STR1", this.RelationChangeText);
								GameTexts.SetVariable("STR2", text);
								this.RelationChangeText = GameTexts.FindText("str_string_newline_string", null).ToString();
							}
						}
					}
				}
			}
		}

		// Token: 0x06000A29 RID: 2601 RVA: 0x0002C940 File Offset: 0x0002AB40
		private void RefreshCanEndDecision()
		{
			bool flag = this._currentSelectedOption != null && (!this.IsPlayerSupporter || this._currentSelectedOption.CurrentSupportWeight > Supporter.SupportWeights.Choose);
			bool flag2 = this._currentInfluenceCost <= Clan.PlayerClan.Influence || this._currentInfluenceCost == 0f;
			DecisionOptionVM currentSelectedOption = this._currentSelectedOption;
			bool flag3 = currentSelectedOption != null && currentSelectedOption.IsOptionForAbstain;
			this.CanEndDecision = (!this._finalSelectionDone && (flag3 || (flag && flag2)));
			if (this.CanEndDecision)
			{
				this.EndDecisionHint.HintText = TextObject.GetEmpty();
				return;
			}
			if (flag)
			{
				if (!flag2)
				{
					this.EndDecisionHint.HintText = GameTexts.FindText("str_decision_not_enough_influence", null);
				}
				return;
			}
			if (this.IsPlayerSupporter)
			{
				this.EndDecisionHint.HintText = GameTexts.FindText("str_decision_need_to_select_an_option_and_support", null);
				return;
			}
			this.EndDecisionHint.HintText = GameTexts.FindText("str_decision_need_to_select_an_outcome", null);
		}

		// Token: 0x06000A2A RID: 2602 RVA: 0x0002CA2D File Offset: 0x0002AC2D
		protected void ExecuteLink(string link)
		{
			Campaign.Current.EncyclopediaManager.GoToLink(link);
		}

		// Token: 0x06000A2B RID: 2603 RVA: 0x0002CA40 File Offset: 0x0002AC40
		protected void ExecuteShowStageTooltip()
		{
			if (!this.IsPlayerSupporter)
			{
				MBInformationManager.ShowHint(GameTexts.FindText("str_decision_second_stage_player_decider", null).ToString());
				return;
			}
			if (this.CurrentStageIndex == 0)
			{
				MBInformationManager.ShowHint(GameTexts.FindText("str_decision_first_stage_player_supporter", null).ToString());
				return;
			}
			MBInformationManager.ShowHint(GameTexts.FindText("str_decision_second_stage_player_supporter", null).ToString());
		}

		// Token: 0x06000A2C RID: 2604 RVA: 0x0002CA9E File Offset: 0x0002AC9E
		protected void ExecuteHideStageTooltip()
		{
			MBInformationManager.HideInformations();
		}

		// Token: 0x06000A2D RID: 2605 RVA: 0x0002CAA5 File Offset: 0x0002ACA5
		public void ExecuteFinalSelection()
		{
			if (this.CanEndDecision)
			{
				this.KingdomDecisionMaker.ApplySelection();
				this._finalSelectionDone = true;
				this.RefreshCanEndDecision();
			}
		}

		// Token: 0x06000A2E RID: 2606 RVA: 0x0002CAC8 File Offset: 0x0002ACC8
		protected void ExecuteDone()
		{
			TextObject chosenOutcomeText = this.KingdomDecisionMaker.GetChosenOutcomeText();
			this.IsActive = false;
			InformationManager.ShowInquiry(new InquiryData(GameTexts.FindText("str_decision_outcome", null).ToString(), chosenOutcomeText.ToString(), true, false, GameTexts.FindText("str_ok", null).ToString(), "", delegate()
			{
				this._onDecisionOver();
			}, null, "", 0f, null, null, null), false, false);
			CampaignEvents.KingdomDecisionConcluded.ClearListeners(this);
			this._currentSelectedOption = null;
		}

		// Token: 0x06000A2F RID: 2607 RVA: 0x0002CB4D File Offset: 0x0002AD4D
		public override void OnFinalize()
		{
			base.OnFinalize();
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
			eventManager.UnregisterEvent<TutorialNotificationElementChangeEvent>(new Action<TutorialNotificationElementChangeEvent>(this.OnTutorialNotificationElementIDChange));
		}

		// Token: 0x06000A30 RID: 2608 RVA: 0x0002CB7C File Offset: 0x0002AD7C
		private void OnTutorialNotificationElementIDChange(TutorialNotificationElementChangeEvent obj)
		{
			if (this._latestTutorialElementID != obj.NewNotificationElementID)
			{
				this._latestTutorialElementID = obj.NewNotificationElementID;
				if (this._isDecisionOptionsHighlightEnabled && this._latestTutorialElementID != this._decisionOptionsHighlightID)
				{
					this.SetOptionsHighlight(false);
					this._isDecisionOptionsHighlightEnabled = false;
					return;
				}
				if (!this._isDecisionOptionsHighlightEnabled && this._latestTutorialElementID == this._decisionOptionsHighlightID)
				{
					this.SetOptionsHighlight(true);
					this._isDecisionOptionsHighlightEnabled = true;
				}
			}
		}

		// Token: 0x06000A31 RID: 2609 RVA: 0x0002CBFC File Offset: 0x0002ADFC
		private void SetOptionsHighlight(bool state)
		{
			for (int i = 0; i < this.DecisionOptionsList.Count; i++)
			{
				DecisionOptionVM decisionOptionVM = this.DecisionOptionsList[i];
				if (decisionOptionVM.CanBeChosen)
				{
					decisionOptionVM.IsHighlightEnabled = state;
				}
			}
		}

		// Token: 0x06000A32 RID: 2610 RVA: 0x0002CC3B File Offset: 0x0002AE3B
		public void SetDoneInputKey(InputKeyItemVM inputKeyItemVM)
		{
			this.DoneInputKey = inputKeyItemVM;
		}

		// Token: 0x17000306 RID: 774
		// (get) Token: 0x06000A33 RID: 2611 RVA: 0x0002CC44 File Offset: 0x0002AE44
		// (set) Token: 0x06000A34 RID: 2612 RVA: 0x0002CC4C File Offset: 0x0002AE4C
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

		// Token: 0x17000307 RID: 775
		// (get) Token: 0x06000A35 RID: 2613 RVA: 0x0002CC6A File Offset: 0x0002AE6A
		// (set) Token: 0x06000A36 RID: 2614 RVA: 0x0002CC72 File Offset: 0x0002AE72
		[DataSourceProperty]
		public HintViewModel EndDecisionHint
		{
			get
			{
				return this._endDecisionHint;
			}
			set
			{
				if (value != this._endDecisionHint)
				{
					this._endDecisionHint = value;
					base.OnPropertyChangedWithValue<HintViewModel>(value, "EndDecisionHint");
				}
			}
		}

		// Token: 0x17000308 RID: 776
		// (get) Token: 0x06000A37 RID: 2615 RVA: 0x0002CC90 File Offset: 0x0002AE90
		// (set) Token: 0x06000A38 RID: 2616 RVA: 0x0002CC98 File Offset: 0x0002AE98
		[DataSourceProperty]
		public int DecisionType
		{
			get
			{
				return this._decisionType;
			}
			set
			{
				if (value != this._decisionType)
				{
					this._decisionType = value;
					base.OnPropertyChangedWithValue(value, "DecisionType");
				}
			}
		}

		// Token: 0x17000309 RID: 777
		// (get) Token: 0x06000A39 RID: 2617 RVA: 0x0002CCB6 File Offset: 0x0002AEB6
		// (set) Token: 0x06000A3A RID: 2618 RVA: 0x0002CCBE File Offset: 0x0002AEBE
		[DataSourceProperty]
		public string TotalInfluenceText
		{
			get
			{
				return this._totalInfluenceText;
			}
			set
			{
				if (value != this._totalInfluenceText)
				{
					this._totalInfluenceText = value;
					base.OnPropertyChangedWithValue<string>(value, "TotalInfluenceText");
				}
			}
		}

		// Token: 0x1700030A RID: 778
		// (get) Token: 0x06000A3B RID: 2619 RVA: 0x0002CCE1 File Offset: 0x0002AEE1
		// (set) Token: 0x06000A3C RID: 2620 RVA: 0x0002CCE9 File Offset: 0x0002AEE9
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

		// Token: 0x1700030B RID: 779
		// (get) Token: 0x06000A3D RID: 2621 RVA: 0x0002CD07 File Offset: 0x0002AF07
		// (set) Token: 0x06000A3E RID: 2622 RVA: 0x0002CD0F File Offset: 0x0002AF0F
		[DataSourceProperty]
		public int CurrentStageIndex
		{
			get
			{
				return this._currentStageIndex;
			}
			set
			{
				if (value != this._currentStageIndex)
				{
					this._currentStageIndex = value;
					base.OnPropertyChangedWithValue(value, "CurrentStageIndex");
				}
			}
		}

		// Token: 0x1700030C RID: 780
		// (get) Token: 0x06000A3F RID: 2623 RVA: 0x0002CD2D File Offset: 0x0002AF2D
		// (set) Token: 0x06000A40 RID: 2624 RVA: 0x0002CD35 File Offset: 0x0002AF35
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

		// Token: 0x1700030D RID: 781
		// (get) Token: 0x06000A41 RID: 2625 RVA: 0x0002CD53 File Offset: 0x0002AF53
		// (set) Token: 0x06000A42 RID: 2626 RVA: 0x0002CD5B File Offset: 0x0002AF5B
		[DataSourceProperty]
		public bool CanEndDecision
		{
			get
			{
				return this._canEndDecision;
			}
			set
			{
				if (value != this._canEndDecision)
				{
					this._canEndDecision = value;
					base.OnPropertyChangedWithValue(value, "CanEndDecision");
				}
			}
		}

		// Token: 0x1700030E RID: 782
		// (get) Token: 0x06000A43 RID: 2627 RVA: 0x0002CD79 File Offset: 0x0002AF79
		// (set) Token: 0x06000A44 RID: 2628 RVA: 0x0002CD81 File Offset: 0x0002AF81
		[DataSourceProperty]
		public bool IsKingsDecisionOver
		{
			get
			{
				return this._isKingsDecisionOver;
			}
			set
			{
				if (value != this._isKingsDecisionOver)
				{
					this._isKingsDecisionOver = value;
					base.OnPropertyChangedWithValue(value, "IsKingsDecisionOver");
				}
			}
		}

		// Token: 0x1700030F RID: 783
		// (get) Token: 0x06000A45 RID: 2629 RVA: 0x0002CD9F File Offset: 0x0002AF9F
		// (set) Token: 0x06000A46 RID: 2630 RVA: 0x0002CDA7 File Offset: 0x0002AFA7
		[DataSourceProperty]
		public string RelationChangeText
		{
			get
			{
				return this._increaseRelationText;
			}
			set
			{
				if (value != this._increaseRelationText)
				{
					this._increaseRelationText = value;
					base.OnPropertyChangedWithValue<string>(value, "RelationChangeText");
				}
			}
		}

		// Token: 0x17000310 RID: 784
		// (get) Token: 0x06000A47 RID: 2631 RVA: 0x0002CDCA File Offset: 0x0002AFCA
		// (set) Token: 0x06000A48 RID: 2632 RVA: 0x0002CDD2 File Offset: 0x0002AFD2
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

		// Token: 0x17000311 RID: 785
		// (get) Token: 0x06000A49 RID: 2633 RVA: 0x0002CDF5 File Offset: 0x0002AFF5
		// (set) Token: 0x06000A4A RID: 2634 RVA: 0x0002CDFD File Offset: 0x0002AFFD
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

		// Token: 0x17000312 RID: 786
		// (get) Token: 0x06000A4B RID: 2635 RVA: 0x0002CE20 File Offset: 0x0002B020
		// (set) Token: 0x06000A4C RID: 2636 RVA: 0x0002CE28 File Offset: 0x0002B028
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

		// Token: 0x17000313 RID: 787
		// (get) Token: 0x06000A4D RID: 2637 RVA: 0x0002CE4B File Offset: 0x0002B04B
		// (set) Token: 0x06000A4E RID: 2638 RVA: 0x0002CE53 File Offset: 0x0002B053
		[DataSourceProperty]
		public string InfluenceCostText
		{
			get
			{
				return this._influenceCostText;
			}
			set
			{
				if (value != this._influenceCostText)
				{
					this._influenceCostText = value;
					base.OnPropertyChangedWithValue<string>(value, "InfluenceCostText");
				}
			}
		}

		// Token: 0x17000314 RID: 788
		// (get) Token: 0x06000A4F RID: 2639 RVA: 0x0002CE76 File Offset: 0x0002B076
		// (set) Token: 0x06000A50 RID: 2640 RVA: 0x0002CE7E File Offset: 0x0002B07E
		[DataSourceProperty]
		public MBBindingList<DecisionOptionVM> DecisionOptionsList
		{
			get
			{
				return this._decisionOptionsList;
			}
			set
			{
				if (value != this._decisionOptionsList)
				{
					this._decisionOptionsList = value;
					base.OnPropertyChangedWithValue<MBBindingList<DecisionOptionVM>>(value, "DecisionOptionsList");
				}
			}
		}

		// Token: 0x04000474 RID: 1140
		protected readonly KingdomDecision _decision;

		// Token: 0x04000475 RID: 1141
		private readonly Action _onDecisionOver;

		// Token: 0x04000476 RID: 1142
		private DecisionOptionVM _currentSelectedOption;

		// Token: 0x04000477 RID: 1143
		private bool _finalSelectionDone;

		// Token: 0x04000478 RID: 1144
		private bool _isDecisionOptionsHighlightEnabled;

		// Token: 0x04000479 RID: 1145
		private string _decisionOptionsHighlightID = "DecisionOptions";

		// Token: 0x0400047A RID: 1146
		private string _latestTutorialElementID;

		// Token: 0x0400047B RID: 1147
		private InputKeyItemVM _doneInputKey;

		// Token: 0x0400047C RID: 1148
		private int _decisionType;

		// Token: 0x0400047D RID: 1149
		private bool _isActive;

		// Token: 0x0400047E RID: 1150
		private bool _isPlayerSupporter;

		// Token: 0x0400047F RID: 1151
		private bool _canEndDecision;

		// Token: 0x04000480 RID: 1152
		private bool _isKingsDecisionOver;

		// Token: 0x04000481 RID: 1153
		private int _currentStageIndex = -1;

		// Token: 0x04000482 RID: 1154
		private string _titleText;

		// Token: 0x04000483 RID: 1155
		private string _doneText;

		// Token: 0x04000484 RID: 1156
		private string _descriptionText;

		// Token: 0x04000485 RID: 1157
		private string _influenceCostText;

		// Token: 0x04000486 RID: 1158
		private string _totalInfluenceText;

		// Token: 0x04000487 RID: 1159
		private string _increaseRelationText;

		// Token: 0x04000488 RID: 1160
		private HintViewModel _endDecisionHint;

		// Token: 0x04000489 RID: 1161
		private MBBindingList<DecisionOptionVM> _decisionOptionsList;

		// Token: 0x020001E2 RID: 482
		protected enum DecisionTypes
		{
			// Token: 0x0400116B RID: 4459
			Default,
			// Token: 0x0400116C RID: 4460
			Settlement,
			// Token: 0x0400116D RID: 4461
			ExpelClan,
			// Token: 0x0400116E RID: 4462
			Policy,
			// Token: 0x0400116F RID: 4463
			DeclareWar,
			// Token: 0x04001170 RID: 4464
			MakePeace,
			// Token: 0x04001171 RID: 4465
			KingSelection,
			// Token: 0x04001172 RID: 4466
			StartAlliance,
			// Token: 0x04001173 RID: 4467
			AcceptCallToWarAgreement,
			// Token: 0x04001174 RID: 4468
			ProposeCallToWarAgreement,
			// Token: 0x04001175 RID: 4469
			Trade
		}
	}
}
