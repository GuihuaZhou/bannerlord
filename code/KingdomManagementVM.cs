using System;
using System.Collections.Generic;
using System.Linq;
using Helpers;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection.Input;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Armies;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Clans;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Diplomacy;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Policies;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement
{
	// Token: 0x0200006A RID: 106
	public class KingdomManagementVM : ViewModel
	{
		// Token: 0x1700021E RID: 542
		// (get) Token: 0x060007AD RID: 1965 RVA: 0x0002410F File Offset: 0x0002230F
		// (set) Token: 0x060007AE RID: 1966 RVA: 0x00024117 File Offset: 0x00022317
		public Kingdom Kingdom { get; private set; }

		// Token: 0x060007AF RID: 1967 RVA: 0x00024120 File Offset: 0x00022320
		public KingdomManagementVM(Action onClose, Action onManageArmy, Action<Army> onShowArmyOnMap)
		{
			this._onClose = onClose;
			this._onShowArmyOnMap = onShowArmyOnMap;
			this.Army = new KingdomArmyVM(onManageArmy, new Action(this.OnRefreshDecision), this._onShowArmyOnMap);
			this.Settlement = this.CreateSettlementVM(new Action<KingdomDecision>(this.ForceDecideDecision), new Action<Settlement>(this.OnGrantFief));
			this.Clan = new KingdomClanVM(new Action<KingdomDecision>(this.ForceDecideDecision));
			this.Policy = new KingdomPoliciesVM(new Action<KingdomDecision>(this.ForceDecideDecision));
			this.Diplomacy = new KingdomDiplomacyVM(new Action<KingdomDecision>(this.ForceDecideDecision));
			this.GiftFief = new KingdomGiftFiefPopupVM(new Action(this.OnSettlementGranted));
			this.Decision = new KingdomDecisionsVM(new Action(this.OnRefresh));
			this._categoryCount = 5;
			this._leaveKingdomPermissionEvent = new LeaveKingdomPermissionEvent(new Action<bool, TextObject>(this.OnLeaveKingdomRequest));
			this._viewDataTracker = Campaign.Current.GetCampaignBehavior<IViewDataTracker>();
			int num = this._viewDataTracker.GetLastOpenedKingdomTabIndex();
			if (this._categoryCount <= num)
			{
				Debug.FailedAssert("Tab index is out of bounds", "C:\\BuildAgent\\work\\mb3\\Source\\Bannerlord\\TaleWorlds.CampaignSystem.ViewModelCollection\\KingdomManagement\\KingdomManagementVM.cs", ".ctor", 58);
				num = 0;
			}
			this.SetSelectedCategory(num);
			this.ChangeKingdomNameHint = new HintViewModel();
			this.RefreshValues();
		}

		// Token: 0x060007B0 RID: 1968 RVA: 0x00024269 File Offset: 0x00022469
		protected virtual KingdomSettlementVM CreateSettlementVM(Action<KingdomDecision> forceDecision, Action<Settlement> onGrantFief)
		{
			return new KingdomSettlementVM(forceDecision, onGrantFief);
		}

		// Token: 0x060007B1 RID: 1969 RVA: 0x00024274 File Offset: 0x00022474
		public override void RefreshValues()
		{
			base.RefreshValues();
			this.LeaderText = GameTexts.FindText("str_sort_by_leader_name_label", null).ToString();
			this.ClansText = GameTexts.FindText("str_encyclopedia_clans", null).ToString();
			this.FiefsText = GameTexts.FindText("str_fiefs", null).ToString();
			this.PoliciesText = GameTexts.FindText("str_policies", null).ToString();
			this.ArmiesText = GameTexts.FindText("str_armies", null).ToString();
			this.DiplomacyText = GameTexts.FindText("str_diplomatic_group", null).ToString();
			this.DoneText = GameTexts.FindText("str_done", null).ToString();
			this.RefreshDynamicKingdomProperties();
			this.Army.RefreshValues();
			this.Policy.RefreshValues();
			this.Clan.RefreshValues();
			this.Settlement.RefreshValues();
			this.Diplomacy.RefreshValues();
		}

		// Token: 0x060007B2 RID: 1970 RVA: 0x00024360 File Offset: 0x00022560
		private void RefreshDynamicKingdomProperties()
		{
			this.Name = ((Hero.MainHero.MapFaction == null) ? new TextObject("{=kQsXUvgO}You are not under a kingdom.", null).ToString() : Hero.MainHero.MapFaction.Name.ToString());
			this.PlayerHasKingdom = (Hero.MainHero.MapFaction is Kingdom);
			if (this.PlayerHasKingdom)
			{
				this.Kingdom = (Hero.MainHero.MapFaction as Kingdom);
				this.Leader = new HeroVM(this.Kingdom.Leader, false);
				this.KingdomBanner = new BannerImageIdentifierVM(this.Kingdom.Banner, true);
				this._isPlayerTheRuler = (this.Kingdom.Leader == Hero.MainHero);
				this.KingdomActionText = (this._isPlayerTheRuler ? GameTexts.FindText("str_abdicate_leadership", null).ToString() : GameTexts.FindText("str_leave_kingdom", null).ToString());
			}
			else
			{
				this.Kingdom = null;
				this.Leader = null;
				this.KingdomBanner = null;
				this._isPlayerTheRuler = false;
				this.KingdomActionText = string.Empty;
			}
			TextObject hintText;
			this.PlayerCanChangeKingdomName = this.GetCanChangeKingdomNameWithReason(out hintText);
			this.ChangeKingdomNameHint.HintText = hintText;
			List<TextObject> kingdomActionDisabledReasons;
			this.IsKingdomActionEnabled = this.GetIsKingdomActionEnabledWithReason(this._isPlayerTheRuler, out kingdomActionDisabledReasons);
			this.KingdomActionHint = new BasicTooltipViewModel(() => CampaignUIHelper.MergeTextObjectsWithNewline(kingdomActionDisabledReasons));
		}

		// Token: 0x060007B3 RID: 1971 RVA: 0x000244CC File Offset: 0x000226CC
		private bool GetCanChangeKingdomNameWithReason(out TextObject disabledReason)
		{
			if (!this.PlayerHasKingdom)
			{
				disabledReason = new TextObject("{=kQsXUvgO}You are not under a kingdom.", null);
				return false;
			}
			if (!this._isPlayerTheRuler)
			{
				disabledReason = new TextObject("{=HFZdseH9}Only the ruler of the kingdom can change its name.", null);
				return false;
			}
			TextObject textObject;
			if (!CampaignUIHelper.GetMapScreenActionIsEnabledWithReason(out textObject))
			{
				disabledReason = textObject;
				return false;
			}
			disabledReason = TextObject.GetEmpty();
			return true;
		}

		// Token: 0x060007B4 RID: 1972 RVA: 0x00024520 File Offset: 0x00022720
		private bool GetIsKingdomActionEnabledWithReason(bool isPlayerTheRuler, out List<TextObject> disabledReasons)
		{
			disabledReasons = new List<TextObject>();
			if (!this.PlayerHasKingdom)
			{
				disabledReasons.Add(new TextObject("{=kQsXUvgO}You are not under a kingdom.", null));
				return false;
			}
			List<TextObject> collection;
			if (isPlayerTheRuler && !Campaign.Current.Models.KingdomCreationModel.IsPlayerKingdomAbdicationPossible(out collection))
			{
				disabledReasons.AddRange(collection);
				return false;
			}
			if (!isPlayerTheRuler && MobileParty.MainParty.Army != null)
			{
				disabledReasons.Add(new TextObject("{=4Y8u4JKO}You can't leave the kingdom while in an army", null));
				return false;
			}
			Game.Current.EventManager.TriggerEvent<LeaveKingdomPermissionEvent>(this._leaveKingdomPermissionEvent);
			if (this._mostRecentLeaveKingdomPermission != null && !this._mostRecentLeaveKingdomPermission.GetValueOrDefault().Item1)
			{
				disabledReasons.Add((this._mostRecentLeaveKingdomPermission != null) ? this._mostRecentLeaveKingdomPermission.GetValueOrDefault().Item2 : null);
				return false;
			}
			TextObject item;
			if (!CampaignUIHelper.GetMapScreenActionIsEnabledWithReason(out item))
			{
				disabledReasons.Add(item);
				return false;
			}
			return true;
		}

		// Token: 0x060007B5 RID: 1973 RVA: 0x00024607 File Offset: 0x00022807
		public void OnRefresh()
		{
			this.RefreshDynamicKingdomProperties();
			this.Army.RefreshArmyList();
			this.Policy.RefreshPolicyList();
			this.Clan.RefreshClan();
			this.Settlement.RefreshSettlementList();
			this.Diplomacy.RefreshDiplomacyList();
		}

		// Token: 0x060007B6 RID: 1974 RVA: 0x00024646 File Offset: 0x00022846
		public void OnFrameTick()
		{
			KingdomDecisionsVM decision = this.Decision;
			if (decision == null)
			{
				return;
			}
			decision.OnFrameTick();
		}

		// Token: 0x060007B7 RID: 1975 RVA: 0x00024658 File Offset: 0x00022858
		private void OnRefreshDecision()
		{
			this.Decision.HandleNextDecision();
		}

		// Token: 0x060007B8 RID: 1976 RVA: 0x00024665 File Offset: 0x00022865
		private void ForceDecideDecision(KingdomDecision decision)
		{
			this.Decision.RefreshWith(decision);
		}

		// Token: 0x060007B9 RID: 1977 RVA: 0x00024674 File Offset: 0x00022874
		private void OnGrantFief(Settlement settlement)
		{
			if (this.Kingdom.Leader == Hero.MainHero)
			{
				this.GiftFief.OpenWith(settlement);
				return;
			}
			string titleText = new TextObject("{=eIGFuGOx}Give Settlement", null).ToString();
			string text = new TextObject("{=rkubGa4K}Are you sure want to give this settlement back to your kingdom?", null).ToString();
			InformationManager.ShowInquiry(new InquiryData(titleText, text, true, true, GameTexts.FindText("str_yes", null).ToString(), GameTexts.FindText("str_no", null).ToString(), delegate()
			{
				Campaign.Current.KingdomManager.RelinquishSettlementOwnership(settlement);
				this.ForceDecideDecision(this.Kingdom.UnresolvedDecisions[this.Kingdom.UnresolvedDecisions.Count - 1]);
			}, null, "", 0f, null, null, null), false, false);
		}

		// Token: 0x060007BA RID: 1978 RVA: 0x00024723 File Offset: 0x00022923
		private void OnSettlementGranted()
		{
			this.Settlement.RefreshSettlementList();
		}

		// Token: 0x060007BB RID: 1979 RVA: 0x00024730 File Offset: 0x00022930
		public void ExecuteClose()
		{
			this._onClose();
		}

		// Token: 0x060007BC RID: 1980 RVA: 0x0002473D File Offset: 0x0002293D
		private void ExecuteShowClan()
		{
			this.SetSelectedCategory(0);
		}

		// Token: 0x060007BD RID: 1981 RVA: 0x00024746 File Offset: 0x00022946
		private void ExecuteShowFiefs()
		{
			this.SetSelectedCategory(1);
		}

		// Token: 0x060007BE RID: 1982 RVA: 0x0002474F File Offset: 0x0002294F
		private void ExecuteShowPolicies()
		{
			if (this.PlayerHasKingdom)
			{
				this.SetSelectedCategory(2);
			}
		}

		// Token: 0x060007BF RID: 1983 RVA: 0x00024760 File Offset: 0x00022960
		private void ExecuteShowDiplomacy()
		{
			if (this.PlayerHasKingdom)
			{
				this.SetSelectedCategory(4);
			}
		}

		// Token: 0x060007C0 RID: 1984 RVA: 0x00024771 File Offset: 0x00022971
		private void ExecuteShowArmy()
		{
			this.SetSelectedCategory(3);
		}

		// Token: 0x060007C1 RID: 1985 RVA: 0x0002477C File Offset: 0x0002297C
		private void ExecuteKingdomAction()
		{
			if (this.IsKingdomActionEnabled)
			{
				if (this._isPlayerTheRuler)
				{
					GameTexts.SetVariable("WILL_DESTROY", (this.Kingdom.Clans.Count == 1) ? 1 : 0);
					InformationManager.ShowInquiry(new InquiryData(GameTexts.FindText("str_abdicate_leadership", null).ToString(), GameTexts.FindText("str_abdicate_leadership_question", null).ToString(), true, true, GameTexts.FindText("str_yes", null).ToString(), GameTexts.FindText("str_no", null).ToString(), new Action(this.OnConfirmAbdicateLeadership), null, "", 0f, null, null, null), false, false);
					return;
				}
				if (this._mostRecentLeaveKingdomPermission != null && this._mostRecentLeaveKingdomPermission.GetValueOrDefault().Item1 && ((this._mostRecentLeaveKingdomPermission != null) ? this._mostRecentLeaveKingdomPermission.GetValueOrDefault().Item2 : null) != null)
				{
					InformationManager.ShowInquiry(new InquiryData(new TextObject("{=3sxtCWPe}Leaving Kingdom", null).ToString(), (this._mostRecentLeaveKingdomPermission != null) ? this._mostRecentLeaveKingdomPermission.GetValueOrDefault().Item2.ToString() : null, true, true, GameTexts.FindText("str_yes", null).ToString(), GameTexts.FindText("str_no", null).ToString(), new Action(this.OnConfirmLeaveKingdom), null, "", 0f, null, null, null), false, false);
					return;
				}
				if (TaleWorlds.CampaignSystem.Clan.PlayerClan.Settlements.Count == 0)
				{
					if (TaleWorlds.CampaignSystem.Clan.PlayerClan.IsUnderMercenaryService)
					{
						TextObject textObject = new TextObject("{=b7muQ9mt}Are you sure you want to end your mercenary contract with the {KINGDOM_INFORMALNAME}?", null);
						textObject.SetTextVariable("KINGDOM_INFORMALNAME", this.Kingdom.InformalName);
						InformationManager.ShowInquiry(new InquiryData(new TextObject("{=3sxtCWPe}Leaving Kingdom", null).ToString(), textObject.ToString(), true, true, GameTexts.FindText("str_confirm", null).ToString(), GameTexts.FindText("str_cancel", null).ToString(), new Action(this.OnConfirmLeaveKingdom), null, "", 0f, null, null, null), false, false);
						return;
					}
					InformationManager.ShowInquiry(new InquiryData(new TextObject("{=3sxtCWPe}Leaving Kingdom", null).ToString(), new TextObject("{=BgqZWbga}The nobles of the realm will dislike you for abandoning your fealty. Are you sure you want to leave the Kingdom?", null).ToString(), true, true, GameTexts.FindText("str_confirm", null).ToString(), GameTexts.FindText("str_cancel", null).ToString(), new Action(this.OnConfirmLeaveKingdom), null, "", 0f, null, null, null), false, false);
					return;
				}
				else
				{
					List<InquiryElement> inquiryElements = new List<InquiryElement>
					{
						new InquiryElement("keep", new TextObject("{=z8h0BRAb}Keep all holdings", null).ToString(), null, true, new TextObject("{=lkJfq1ap}Owned settlements remain under your control but nobles will dislike this dishonorable act and the kingdom will declare war on you.", null).ToString()),
						new InquiryElement("dontkeep", new TextObject("{=JIr3Jc7b}Relinquish all holdings", null).ToString(), null, true, new TextObject("{=ZjaSde0X}Owned settlements are returned to the kingdom. This will avert a war and nobles will dislike you less for abandoning your fealty.", null).ToString())
					};
					MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(new TextObject("{=3sxtCWPe}Leaving Kingdom", null).ToString(), new TextObject("{=xtlIFKaa}Are you sure you want to leave the Kingdom?{newline}If so, choose how you want to leave the kingdom.", null).ToString(), inquiryElements, true, 1, 1, GameTexts.FindText("str_confirm", null).ToString(), string.Empty, new Action<List<InquiryElement>>(this.OnConfirmLeaveKingdomWithOption), null, "", false), false, false);
				}
			}
		}

		// Token: 0x060007C2 RID: 1986 RVA: 0x00024AB8 File Offset: 0x00022CB8
		private void OnLeaveKingdomRequest(bool isPossible, TextObject disabledReasonOrWarning)
		{
			this._mostRecentLeaveKingdomPermission = new ValueTuple<bool, TextObject>?(new ValueTuple<bool, TextObject>(isPossible, disabledReasonOrWarning));
		}

		// Token: 0x060007C3 RID: 1987 RVA: 0x00024ACC File Offset: 0x00022CCC
		private void OnConfirmAbdicateLeadership()
		{
			Campaign.Current.KingdomManager.AbdicateTheThrone(this.Kingdom);
			KingdomDecision kingdomDecision = this.Kingdom.UnresolvedDecisions.LastOrDefault<KingdomDecision>();
			if (kingdomDecision != null)
			{
				this.ForceDecideDecision(kingdomDecision);
				return;
			}
			this.ExecuteClose();
		}

		// Token: 0x060007C4 RID: 1988 RVA: 0x00024B10 File Offset: 0x00022D10
		private void OnConfirmLeaveKingdomWithOption(List<InquiryElement> obj)
		{
			InquiryElement inquiryElement = obj.FirstOrDefault<InquiryElement>();
			if (inquiryElement != null)
			{
				string a = inquiryElement.Identifier as string;
				if (a == "keep")
				{
					ChangeKingdomAction.ApplyByLeaveWithRebellionAgainstKingdom(TaleWorlds.CampaignSystem.Clan.PlayerClan, true);
				}
				else if (a == "dontkeep")
				{
					ChangeKingdomAction.ApplyByLeaveKingdom(TaleWorlds.CampaignSystem.Clan.PlayerClan, true);
				}
				this.ExecuteClose();
			}
		}

		// Token: 0x060007C5 RID: 1989 RVA: 0x00024B6B File Offset: 0x00022D6B
		private void OnConfirmLeaveKingdom()
		{
			if (TaleWorlds.CampaignSystem.Clan.PlayerClan.IsUnderMercenaryService)
			{
				ChangeKingdomAction.ApplyByLeaveKingdomAsMercenary(TaleWorlds.CampaignSystem.Clan.PlayerClan, true);
			}
			else
			{
				ChangeKingdomAction.ApplyByLeaveKingdom(TaleWorlds.CampaignSystem.Clan.PlayerClan, true);
			}
			this.ExecuteClose();
		}

		// Token: 0x060007C6 RID: 1990 RVA: 0x00024B98 File Offset: 0x00022D98
		private void ExecuteChangeKingdomName()
		{
			InformationManager.ShowTextInquiry(new TextInquiryData(GameTexts.FindText("str_change_kingdom_name", null).ToString(), string.Empty, true, true, GameTexts.FindText("str_done", null).ToString(), GameTexts.FindText("str_cancel", null).ToString(), new Action<string>(this.OnChangeKingdomNameDone), null, false, new Func<string, Tuple<bool, string>>(FactionHelper.IsKingdomNameApplicable), "", ""), false, false);
		}

		// Token: 0x060007C7 RID: 1991 RVA: 0x00024C0C File Offset: 0x00022E0C
		private void OnChangeKingdomNameDone(string newKingdomName)
		{
			TextObject variable = new TextObject(newKingdomName, null);
			TextObject textObject = GameTexts.FindText("str_generic_kingdom_name", null);
			TextObject textObject2 = GameTexts.FindText("str_generic_kingdom_short_name", null);
			TextObject textObject3 = GameTexts.FindText("str_generic_kingdom_formal_name", null);
			textObject.SetTextVariable("KINGDOM_NAME", variable);
			textObject2.SetTextVariable("KINGDOM_SHORT_NAME", variable);
			textObject3.SetTextVariable("KINGDOM_FORMAL_NAME", variable);
			this.Kingdom.ChangeKingdomName(textObject, textObject2, textObject3);
			this.OnRefresh();
			this.RefreshValues();
		}

		// Token: 0x060007C8 RID: 1992 RVA: 0x00024C86 File Offset: 0x00022E86
		public void SelectArmy(Army army)
		{
			this.SetSelectedCategory(3);
			this.Army.SelectArmy(army);
		}

		// Token: 0x060007C9 RID: 1993 RVA: 0x00024C9B File Offset: 0x00022E9B
		public void SelectSettlement(Settlement settlement)
		{
			this.SetSelectedCategory(1);
			this.Settlement.SelectSettlement(settlement);
		}

		// Token: 0x060007CA RID: 1994 RVA: 0x00024CB0 File Offset: 0x00022EB0
		public void SelectClan(Clan clan)
		{
			this.SetSelectedCategory(0);
			this.Clan.SelectClan(clan);
		}

		// Token: 0x060007CB RID: 1995 RVA: 0x00024CC5 File Offset: 0x00022EC5
		public void SelectPolicy(PolicyObject policy)
		{
			this.SetSelectedCategory(2);
			this.Policy.SelectPolicy(policy);
		}

		// Token: 0x060007CC RID: 1996 RVA: 0x00024CDA File Offset: 0x00022EDA
		public void SelectKingdom(Kingdom kingdom)
		{
			this.SetSelectedCategory(4);
			this.Diplomacy.SelectKingdom(kingdom);
		}

		// Token: 0x060007CD RID: 1997 RVA: 0x00024CF0 File Offset: 0x00022EF0
		public void SelectPreviousCategory()
		{
			int selectedCategory = (this._currentCategory == 0) ? (this._categoryCount - 1) : (this._currentCategory - 1);
			this.SetSelectedCategory(selectedCategory);
		}

		// Token: 0x060007CE RID: 1998 RVA: 0x00024D20 File Offset: 0x00022F20
		public void SelectNextCategory()
		{
			int selectedCategory = (this._currentCategory + 1) % this._categoryCount;
			this.SetSelectedCategory(selectedCategory);
		}

		// Token: 0x060007CF RID: 1999 RVA: 0x00024D44 File Offset: 0x00022F44
		private void SetSelectedCategory(int index)
		{
			this.Clan.Show = false;
			this.Settlement.Show = false;
			this.Policy.Show = false;
			this.Army.Show = false;
			this.Diplomacy.Show = false;
			this._currentCategory = index;
			if (index == 0)
			{
				this.Clan.Show = true;
				return;
			}
			if (index == 1)
			{
				this.Settlement.Show = true;
				return;
			}
			if (index == 2)
			{
				this.Policy.Show = true;
				return;
			}
			if (index == 3)
			{
				this.Army.Show = true;
				return;
			}
			this._currentCategory = 4;
			this.Diplomacy.Show = true;
		}

		// Token: 0x060007D0 RID: 2000 RVA: 0x00024DEC File Offset: 0x00022FEC
		public override void OnFinalize()
		{
			base.OnFinalize();
			this._viewDataTracker.SetLastOpenedKingdomTabIndex(this._currentCategory);
			this.DoneInputKey.OnFinalize();
			this.PreviousTabInputKey.OnFinalize();
			this.NextTabInputKey.OnFinalize();
			this.Decision.OnFinalize();
			this.Clan.OnFinalize();
		}

		// Token: 0x1700021F RID: 543
		// (get) Token: 0x060007D1 RID: 2001 RVA: 0x00024E47 File Offset: 0x00023047
		// (set) Token: 0x060007D2 RID: 2002 RVA: 0x00024E4F File Offset: 0x0002304F
		[DataSourceProperty]
		public BasicTooltipViewModel KingdomActionHint
		{
			get
			{
				return this._kingdomActionHint;
			}
			set
			{
				if (value != this._kingdomActionHint)
				{
					this._kingdomActionHint = value;
					base.OnPropertyChangedWithValue<BasicTooltipViewModel>(value, "KingdomActionHint");
				}
			}
		}

		// Token: 0x17000220 RID: 544
		// (get) Token: 0x060007D3 RID: 2003 RVA: 0x00024E6D File Offset: 0x0002306D
		// (set) Token: 0x060007D4 RID: 2004 RVA: 0x00024E75 File Offset: 0x00023075
		[DataSourceProperty]
		public BannerImageIdentifierVM KingdomBanner
		{
			get
			{
				return this._kingdomBanner;
			}
			set
			{
				if (value != this._kingdomBanner)
				{
					this._kingdomBanner = value;
					base.OnPropertyChangedWithValue<BannerImageIdentifierVM>(value, "KingdomBanner");
				}
			}
		}

		// Token: 0x17000221 RID: 545
		// (get) Token: 0x060007D5 RID: 2005 RVA: 0x00024E93 File Offset: 0x00023093
		// (set) Token: 0x060007D6 RID: 2006 RVA: 0x00024E9B File Offset: 0x0002309B
		[DataSourceProperty]
		public HeroVM Leader
		{
			get
			{
				return this._leader;
			}
			set
			{
				if (value != this._leader)
				{
					this._leader = value;
					base.OnPropertyChangedWithValue<HeroVM>(value, "Leader");
				}
			}
		}

		// Token: 0x17000222 RID: 546
		// (get) Token: 0x060007D7 RID: 2007 RVA: 0x00024EB9 File Offset: 0x000230B9
		// (set) Token: 0x060007D8 RID: 2008 RVA: 0x00024EC1 File Offset: 0x000230C1
		[DataSourceProperty]
		public KingdomArmyVM Army
		{
			get
			{
				return this._army;
			}
			set
			{
				if (value != this._army)
				{
					this._army = value;
					base.OnPropertyChangedWithValue<KingdomArmyVM>(value, "Army");
				}
			}
		}

		// Token: 0x17000223 RID: 547
		// (get) Token: 0x060007D9 RID: 2009 RVA: 0x00024EDF File Offset: 0x000230DF
		// (set) Token: 0x060007DA RID: 2010 RVA: 0x00024EE7 File Offset: 0x000230E7
		[DataSourceProperty]
		public KingdomSettlementVM Settlement
		{
			get
			{
				return this._settlement;
			}
			set
			{
				if (value != this._settlement)
				{
					this._settlement = value;
					base.OnPropertyChangedWithValue<KingdomSettlementVM>(value, "Settlement");
				}
			}
		}

		// Token: 0x17000224 RID: 548
		// (get) Token: 0x060007DB RID: 2011 RVA: 0x00024F05 File Offset: 0x00023105
		// (set) Token: 0x060007DC RID: 2012 RVA: 0x00024F0D File Offset: 0x0002310D
		[DataSourceProperty]
		public KingdomClanVM Clan
		{
			get
			{
				return this._clan;
			}
			set
			{
				if (value != this._clan)
				{
					this._clan = value;
					base.OnPropertyChangedWithValue<KingdomClanVM>(value, "Clan");
				}
			}
		}

		// Token: 0x17000225 RID: 549
		// (get) Token: 0x060007DD RID: 2013 RVA: 0x00024F2B File Offset: 0x0002312B
		// (set) Token: 0x060007DE RID: 2014 RVA: 0x00024F33 File Offset: 0x00023133
		[DataSourceProperty]
		public KingdomPoliciesVM Policy
		{
			get
			{
				return this._policy;
			}
			set
			{
				if (value != this._policy)
				{
					this._policy = value;
					base.OnPropertyChangedWithValue<KingdomPoliciesVM>(value, "Policy");
				}
			}
		}

		// Token: 0x17000226 RID: 550
		// (get) Token: 0x060007DF RID: 2015 RVA: 0x00024F51 File Offset: 0x00023151
		// (set) Token: 0x060007E0 RID: 2016 RVA: 0x00024F59 File Offset: 0x00023159
		[DataSourceProperty]
		public KingdomDiplomacyVM Diplomacy
		{
			get
			{
				return this._diplomacy;
			}
			set
			{
				if (value != this._diplomacy)
				{
					this._diplomacy = value;
					base.OnPropertyChangedWithValue<KingdomDiplomacyVM>(value, "Diplomacy");
				}
			}
		}

		// Token: 0x17000227 RID: 551
		// (get) Token: 0x060007E1 RID: 2017 RVA: 0x00024F77 File Offset: 0x00023177
		// (set) Token: 0x060007E2 RID: 2018 RVA: 0x00024F7F File Offset: 0x0002317F
		[DataSourceProperty]
		public KingdomGiftFiefPopupVM GiftFief
		{
			get
			{
				return this._giftFief;
			}
			set
			{
				if (value != this._giftFief)
				{
					this._giftFief = value;
					base.OnPropertyChangedWithValue<KingdomGiftFiefPopupVM>(value, "GiftFief");
				}
			}
		}

		// Token: 0x17000228 RID: 552
		// (get) Token: 0x060007E3 RID: 2019 RVA: 0x00024F9D File Offset: 0x0002319D
		// (set) Token: 0x060007E4 RID: 2020 RVA: 0x00024FA5 File Offset: 0x000231A5
		[DataSourceProperty]
		public KingdomDecisionsVM Decision
		{
			get
			{
				return this._decision;
			}
			set
			{
				if (value != this._decision)
				{
					this._decision = value;
					base.OnPropertyChangedWithValue<KingdomDecisionsVM>(value, "Decision");
				}
			}
		}

		// Token: 0x17000229 RID: 553
		// (get) Token: 0x060007E5 RID: 2021 RVA: 0x00024FC3 File Offset: 0x000231C3
		// (set) Token: 0x060007E6 RID: 2022 RVA: 0x00024FCB File Offset: 0x000231CB
		[DataSourceProperty]
		public HintViewModel ChangeKingdomNameHint
		{
			get
			{
				return this._changeKingdomNameHint;
			}
			set
			{
				if (value != this._changeKingdomNameHint)
				{
					this._changeKingdomNameHint = value;
					base.OnPropertyChangedWithValue<HintViewModel>(value, "ChangeKingdomNameHint");
				}
			}
		}

		// Token: 0x1700022A RID: 554
		// (get) Token: 0x060007E7 RID: 2023 RVA: 0x00024FE9 File Offset: 0x000231E9
		// (set) Token: 0x060007E8 RID: 2024 RVA: 0x00024FF1 File Offset: 0x000231F1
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

		// Token: 0x1700022B RID: 555
		// (get) Token: 0x060007E9 RID: 2025 RVA: 0x00025014 File Offset: 0x00023214
		// (set) Token: 0x060007EA RID: 2026 RVA: 0x0002501C File Offset: 0x0002321C
		[DataSourceProperty]
		public bool CanSwitchTabs
		{
			get
			{
				return this._canSwitchTabs;
			}
			set
			{
				if (value != this._canSwitchTabs)
				{
					this._canSwitchTabs = value;
					base.OnPropertyChangedWithValue(value, "CanSwitchTabs");
				}
			}
		}

		// Token: 0x1700022C RID: 556
		// (get) Token: 0x060007EB RID: 2027 RVA: 0x0002503A File Offset: 0x0002323A
		// (set) Token: 0x060007EC RID: 2028 RVA: 0x00025042 File Offset: 0x00023242
		[DataSourceProperty]
		public bool PlayerHasKingdom
		{
			get
			{
				return this._playerHasKingdom;
			}
			set
			{
				if (value != this._playerHasKingdom)
				{
					this._playerHasKingdom = value;
					base.OnPropertyChangedWithValue(value, "PlayerHasKingdom");
				}
			}
		}

		// Token: 0x1700022D RID: 557
		// (get) Token: 0x060007ED RID: 2029 RVA: 0x00025060 File Offset: 0x00023260
		// (set) Token: 0x060007EE RID: 2030 RVA: 0x00025068 File Offset: 0x00023268
		[DataSourceProperty]
		public bool IsKingdomActionEnabled
		{
			get
			{
				return this._isKingdomActionEnabled;
			}
			set
			{
				if (value != this._isKingdomActionEnabled)
				{
					this._isKingdomActionEnabled = value;
					base.OnPropertyChangedWithValue(value, "IsKingdomActionEnabled");
				}
			}
		}

		// Token: 0x1700022E RID: 558
		// (get) Token: 0x060007EF RID: 2031 RVA: 0x00025086 File Offset: 0x00023286
		// (set) Token: 0x060007F0 RID: 2032 RVA: 0x0002508E File Offset: 0x0002328E
		[DataSourceProperty]
		public bool PlayerCanChangeKingdomName
		{
			get
			{
				return this._playerCanChangeKingdomName;
			}
			set
			{
				if (value != this._playerCanChangeKingdomName)
				{
					this._playerCanChangeKingdomName = value;
					base.OnPropertyChangedWithValue(value, "PlayerCanChangeKingdomName");
				}
			}
		}

		// Token: 0x1700022F RID: 559
		// (get) Token: 0x060007F1 RID: 2033 RVA: 0x000250AC File Offset: 0x000232AC
		// (set) Token: 0x060007F2 RID: 2034 RVA: 0x000250B4 File Offset: 0x000232B4
		[DataSourceProperty]
		public string LeaderText
		{
			get
			{
				return this._leaderText;
			}
			set
			{
				if (value != this._leaderText)
				{
					this._leaderText = value;
					base.OnPropertyChangedWithValue<string>(value, "LeaderText");
				}
			}
		}

		// Token: 0x17000230 RID: 560
		// (get) Token: 0x060007F3 RID: 2035 RVA: 0x000250D7 File Offset: 0x000232D7
		// (set) Token: 0x060007F4 RID: 2036 RVA: 0x000250DF File Offset: 0x000232DF
		[DataSourceProperty]
		public string KingdomActionText
		{
			get
			{
				return this._kingdomActionText;
			}
			set
			{
				if (value != this._kingdomActionText)
				{
					this._kingdomActionText = value;
					base.OnPropertyChangedWithValue<string>(value, "KingdomActionText");
				}
			}
		}

		// Token: 0x17000231 RID: 561
		// (get) Token: 0x060007F5 RID: 2037 RVA: 0x00025102 File Offset: 0x00023302
		// (set) Token: 0x060007F6 RID: 2038 RVA: 0x0002510A File Offset: 0x0002330A
		[DataSourceProperty]
		public string ClansText
		{
			get
			{
				return this._clansText;
			}
			set
			{
				if (value != this._clansText)
				{
					this._clansText = value;
					base.OnPropertyChangedWithValue<string>(value, "ClansText");
				}
			}
		}

		// Token: 0x17000232 RID: 562
		// (get) Token: 0x060007F7 RID: 2039 RVA: 0x0002512D File Offset: 0x0002332D
		// (set) Token: 0x060007F8 RID: 2040 RVA: 0x00025135 File Offset: 0x00023335
		[DataSourceProperty]
		public string DiplomacyText
		{
			get
			{
				return this._diplomacyText;
			}
			set
			{
				if (value != this._diplomacyText)
				{
					this._diplomacyText = value;
					base.OnPropertyChangedWithValue<string>(value, "DiplomacyText");
				}
			}
		}

		// Token: 0x17000233 RID: 563
		// (get) Token: 0x060007F9 RID: 2041 RVA: 0x00025158 File Offset: 0x00023358
		// (set) Token: 0x060007FA RID: 2042 RVA: 0x00025160 File Offset: 0x00023360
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

		// Token: 0x17000234 RID: 564
		// (get) Token: 0x060007FB RID: 2043 RVA: 0x00025183 File Offset: 0x00023383
		// (set) Token: 0x060007FC RID: 2044 RVA: 0x0002518B File Offset: 0x0002338B
		[DataSourceProperty]
		public string FiefsText
		{
			get
			{
				return this._fiefsText;
			}
			set
			{
				if (value != this._fiefsText)
				{
					this._fiefsText = value;
					base.OnPropertyChangedWithValue<string>(value, "FiefsText");
				}
			}
		}

		// Token: 0x17000235 RID: 565
		// (get) Token: 0x060007FD RID: 2045 RVA: 0x000251AE File Offset: 0x000233AE
		// (set) Token: 0x060007FE RID: 2046 RVA: 0x000251B6 File Offset: 0x000233B6
		[DataSourceProperty]
		public string PoliciesText
		{
			get
			{
				return this._policiesText;
			}
			set
			{
				if (value != this._policiesText)
				{
					this._policiesText = value;
					base.OnPropertyChangedWithValue<string>(value, "PoliciesText");
				}
			}
		}

		// Token: 0x17000236 RID: 566
		// (get) Token: 0x060007FF RID: 2047 RVA: 0x000251D9 File Offset: 0x000233D9
		// (set) Token: 0x06000800 RID: 2048 RVA: 0x000251E1 File Offset: 0x000233E1
		[DataSourceProperty]
		public string ArmiesText
		{
			get
			{
				return this._armiesText;
			}
			set
			{
				if (value != this._armiesText)
				{
					this._armiesText = value;
					base.OnPropertyChangedWithValue<string>(value, "ArmiesText");
				}
			}
		}

		// Token: 0x06000801 RID: 2049 RVA: 0x00025204 File Offset: 0x00023404
		public void SetDoneInputKey(HotKey hotkey)
		{
			this.DoneInputKey = InputKeyItemVM.CreateFromHotKey(hotkey, true);
			this.Decision.SetDoneInputKey(hotkey);
			this.GiftFief.SetDoneInputKey(hotkey);
		}

		// Token: 0x06000802 RID: 2050 RVA: 0x0002522B File Offset: 0x0002342B
		public void SetCancelInputKey(HotKey hotkey)
		{
			this.GiftFief.SetCancelInputKey(hotkey);
		}

		// Token: 0x06000803 RID: 2051 RVA: 0x00025239 File Offset: 0x00023439
		public void SetPreviousTabInputKey(HotKey hotkey)
		{
			this.PreviousTabInputKey = InputKeyItemVM.CreateFromHotKey(hotkey, true);
		}

		// Token: 0x06000804 RID: 2052 RVA: 0x00025248 File Offset: 0x00023448
		public void SetNextTabInputKey(HotKey hotkey)
		{
			this.NextTabInputKey = InputKeyItemVM.CreateFromHotKey(hotkey, true);
		}

		// Token: 0x17000237 RID: 567
		// (get) Token: 0x06000805 RID: 2053 RVA: 0x00025257 File Offset: 0x00023457
		// (set) Token: 0x06000806 RID: 2054 RVA: 0x0002525F File Offset: 0x0002345F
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

		// Token: 0x17000238 RID: 568
		// (get) Token: 0x06000807 RID: 2055 RVA: 0x0002527D File Offset: 0x0002347D
		// (set) Token: 0x06000808 RID: 2056 RVA: 0x00025285 File Offset: 0x00023485
		public InputKeyItemVM PreviousTabInputKey
		{
			get
			{
				return this._previousTabInputKey;
			}
			set
			{
				if (value != this._previousTabInputKey)
				{
					this._previousTabInputKey = value;
					base.OnPropertyChangedWithValue<InputKeyItemVM>(value, "PreviousTabInputKey");
				}
			}
		}

		// Token: 0x17000239 RID: 569
		// (get) Token: 0x06000809 RID: 2057 RVA: 0x000252A3 File Offset: 0x000234A3
		// (set) Token: 0x0600080A RID: 2058 RVA: 0x000252AB File Offset: 0x000234AB
		public InputKeyItemVM NextTabInputKey
		{
			get
			{
				return this._nextTabInputKey;
			}
			set
			{
				if (value != this._nextTabInputKey)
				{
					this._nextTabInputKey = value;
					base.OnPropertyChangedWithValue<InputKeyItemVM>(value, "NextTabInputKey");
				}
			}
		}

		// Token: 0x0400034A RID: 842
		private readonly Action _onClose;

		// Token: 0x0400034B RID: 843
		private readonly Action<Army> _onShowArmyOnMap;

		// Token: 0x0400034C RID: 844
		private readonly int _categoryCount;

		// Token: 0x0400034D RID: 845
		private readonly LeaveKingdomPermissionEvent _leaveKingdomPermissionEvent;

		// Token: 0x0400034E RID: 846
		private ValueTuple<bool, TextObject>? _mostRecentLeaveKingdomPermission;

		// Token: 0x0400034F RID: 847
		private readonly IViewDataTracker _viewDataTracker;

		// Token: 0x04000350 RID: 848
		private bool _isPlayerTheRuler;

		// Token: 0x04000351 RID: 849
		private int _currentCategory;

		// Token: 0x04000353 RID: 851
		private KingdomArmyVM _army;

		// Token: 0x04000354 RID: 852
		private KingdomSettlementVM _settlement;

		// Token: 0x04000355 RID: 853
		private KingdomClanVM _clan;

		// Token: 0x04000356 RID: 854
		private KingdomPoliciesVM _policy;

		// Token: 0x04000357 RID: 855
		private KingdomDiplomacyVM _diplomacy;

		// Token: 0x04000358 RID: 856
		private KingdomGiftFiefPopupVM _giftFief;

		// Token: 0x04000359 RID: 857
		private BannerImageIdentifierVM _kingdomBanner;

		// Token: 0x0400035A RID: 858
		private HeroVM _leader;

		// Token: 0x0400035B RID: 859
		private KingdomDecisionsVM _decision;

		// Token: 0x0400035C RID: 860
		private HintViewModel _changeKingdomNameHint;

		// Token: 0x0400035D RID: 861
		private string _name;

		// Token: 0x0400035E RID: 862
		private bool _canSwitchTabs;

		// Token: 0x0400035F RID: 863
		private bool _playerHasKingdom;

		// Token: 0x04000360 RID: 864
		private bool _isKingdomActionEnabled;

		// Token: 0x04000361 RID: 865
		private bool _playerCanChangeKingdomName;

		// Token: 0x04000362 RID: 866
		private string _kingdomActionText;

		// Token: 0x04000363 RID: 867
		private string _leaderText;

		// Token: 0x04000364 RID: 868
		private string _clansText;

		// Token: 0x04000365 RID: 869
		private string _fiefsText;

		// Token: 0x04000366 RID: 870
		private string _policiesText;

		// Token: 0x04000367 RID: 871
		private string _armiesText;

		// Token: 0x04000368 RID: 872
		private string _diplomacyText;

		// Token: 0x04000369 RID: 873
		private string _doneText;

		// Token: 0x0400036A RID: 874
		private BasicTooltipViewModel _kingdomActionHint;

		// Token: 0x0400036B RID: 875
		private InputKeyItemVM _doneInputKey;

		// Token: 0x0400036C RID: 876
		private InputKeyItemVM _previousTabInputKey;

		// Token: 0x0400036D RID: 877
		private InputKeyItemVM _nextTabInputKey;
	}
}
