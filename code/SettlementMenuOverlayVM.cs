using System;
using System.Collections.Generic;
using System.Linq;
using Helpers;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Locations;
using TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement;
using TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu.Events;
using TaleWorlds.CampaignSystem.ViewModelCollection.Quests;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Core.ViewModelCollection.Generic;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Core.ViewModelCollection.Tutorial;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu.Overlay
{
	// Token: 0x020000C2 RID: 194
	[MenuOverlay("SettlementMenuOverlay")]
	public class SettlementMenuOverlayVM : GameMenuOverlay
	{
		// Token: 0x060012C2 RID: 4802 RVA: 0x0004C0D4 File Offset: 0x0004A2D4
		public SettlementMenuOverlayVM(GameMenu.MenuOverlayType type)
		{
			this._type = type;
			this._overlayTalkItem = null;
			base.IsInitializationOver = false;
			this._settlement = Settlement.CurrentSettlement;
			this.CharacterList = new MBBindingList<GameMenuPartyItemVM>();
			this.PartyList = new MBBindingList<GameMenuPartyItemVM>();
			this.IssueList = new MBBindingList<StringItemWithHintVM>();
			base.CurrentOverlayType = 0;
			this.CardSelectionPopup = new ClanCardSelectionPopupVM();
			this.CardSelectionPopup.IsVisible = false;
			this.CrimeHint = new BasicTooltipViewModel(() => this.GetCrimeTooltip());
			if (Settlement.CurrentSettlement.IsFortification)
			{
				this.RemainingFoodHint = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownFoodTooltip(this._settlement.Town));
				this.LoyaltyHint = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownLoyaltyTooltip(this._settlement.Town));
				this.MilitasHint = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownMilitiaTooltip(this._settlement.Town));
				this.ProsperityHint = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownProsperityTooltip(this._settlement.Town));
				this.WallsHint = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownWallsTooltip(this._settlement.Town));
				this.GarrisonHint = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownGarrisonTooltip(this._settlement.Town));
				this.SecurityHint = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownSecurityTooltip(this._settlement.Town));
			}
			else
			{
				this.MilitasHint = new BasicTooltipViewModel(() => CampaignUIHelper.GetVillageMilitiaTooltip(this._settlement.Village));
				this.LoyaltyHint = new BasicTooltipViewModel();
				this.WallsHint = new BasicTooltipViewModel();
				this.ProsperityHint = new BasicTooltipViewModel(() => CampaignUIHelper.GetVillageProsperityTooltip(this._settlement.Village));
			}
			this.UpdateSettlementOwnerBanner();
			this._contextMenuItem = null;
			base.IsInitializationOver = true;
			CampaignEvents.AfterSettlementEntered.AddNonSerializedListener(this, new Action<MobileParty, Settlement, Hero>(this.OnSettlementEntered));
			CampaignEvents.OnSettlementLeftEvent.AddNonSerializedListener(this, new Action<MobileParty, Settlement>(this.OnSettlementLeft));
			CampaignEvents.OnQuestCompletedEvent.AddNonSerializedListener(this, new Action<QuestBase, QuestBase.QuestCompleteDetails>(this.OnQuestCompleted));
			CampaignEvents.WarDeclared.AddNonSerializedListener(this, new Action<IFaction, IFaction, DeclareWarAction.DeclareWarDetail>(this.OnWarDeclared));
			CampaignEvents.MakePeace.AddNonSerializedListener(this, new Action<IFaction, IFaction, MakePeaceAction.MakePeaceDetail>(this.OnPeaceDeclared));
			CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, new Action<Settlement, bool, Hero, Hero, Hero, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail>(this.OnSettlementOwnerChanged));
			CampaignEvents.TownRebelliosStateChanged.AddNonSerializedListener(this, new Action<Town, bool>(this.OnTownRebelliousStateChanged));
			Game.Current.EventManager.RegisterEvent<TutorialNotificationElementChangeEvent>(new Action<TutorialNotificationElementChangeEvent>(this.OnTutorialNotificationElementIDChange));
			this.RefreshValues();
		}

		// Token: 0x060012C3 RID: 4803 RVA: 0x0004C334 File Offset: 0x0004A534
		private List<TooltipProperty> GetCrimeTooltip()
		{
			Game game = Game.Current;
			if (game != null)
			{
				game.EventManager.TriggerEvent<CrimeValueInspectedInSettlementOverlayEvent>(new CrimeValueInspectedInSettlementOverlayEvent());
			}
			return CampaignUIHelper.GetCrimeTooltip(this._settlement);
		}

		// Token: 0x060012C4 RID: 4804 RVA: 0x0004C35B File Offset: 0x0004A55B
		public override void RefreshValues()
		{
			base.RefreshValues();
			this.PartyFilterHint = new HintViewModel(GameTexts.FindText("str_parties", null), null);
			this.CharacterFilterHint = new HintViewModel(GameTexts.FindText("str_characters", null), null);
			this.Refresh();
		}

		// Token: 0x060012C5 RID: 4805 RVA: 0x0004C398 File Offset: 0x0004A598
		protected override void ExecuteOnSetAsActiveContextMenuItem(GameMenuPartyItemVM troop)
		{
			base.ExecuteOnSetAsActiveContextMenuItem(troop);
			base.ContextList.Clear();
			this.IssueList.Clear();
			if (this._contextMenuItem.Character != null && (!this._contextMenuItem.Character.IsHero || !this._contextMenuItem.Character.HeroObject.IsPrisoner))
			{
				bool isEnabled = true;
				TextObject hint = TextObject.GetEmpty();
				this._mostRecentOverlayTalkPermission = null;
				Game.Current.EventManager.TriggerEvent<SettlementOverlayTalkPermissionEvent>(new SettlementOverlayTalkPermissionEvent(this._contextMenuItem.Character.HeroObject, new Action<bool, TextObject>(this.OnSettlementOverlayTalkPermissionResult)));
				if (this._mostRecentOverlayTalkPermission != null)
				{
					isEnabled = this._mostRecentOverlayTalkPermission.Item1;
					hint = this._mostRecentOverlayTalkPermission.Item2;
				}
				this._overlayTalkItem = new GameMenuOverlayActionVM(new Action<object>(base.ExecuteTroopAction), GameTexts.FindText("str_menu_overlay_context_list", "Conversation").ToString(), isEnabled, GameMenuOverlay.MenuOverlayContextList.Conversation, hint);
				base.ContextList.Add(this._overlayTalkItem);
				bool isEnabled2 = true;
				TextObject hint2 = TextObject.GetEmpty();
				this._mostRecentOverlayQuickTalkPermission = null;
				Game.Current.EventManager.TriggerEvent<SettlementOverylayQuickTalkPermissionEvent>(new SettlementOverylayQuickTalkPermissionEvent(this._contextMenuItem.Character.HeroObject, new Action<bool, TextObject>(this.OnSettlementOverlayQuickTalkPermissionResult)));
				if (this._mostRecentOverlayQuickTalkPermission != null)
				{
					isEnabled2 = this._mostRecentOverlayQuickTalkPermission.Item1;
					hint2 = this._mostRecentOverlayQuickTalkPermission.Item2;
				}
				this._overlayQuickTalkItem = new GameMenuOverlayActionVM(new Action<object>(base.ExecuteTroopAction), GameTexts.FindText("str_menu_overlay_context_list", "QuickConversation").ToString(), isEnabled2, GameMenuOverlay.MenuOverlayContextList.QuickConversation, hint2);
				base.ContextList.Add(this._overlayQuickTalkItem);
				foreach (QuestMarkerVM questMarkerVM in troop.Quests)
				{
					if (questMarkerVM.IssueQuestFlag != CampaignUIHelper.IssueQuestFlags.None)
					{
						GameTexts.SetVariable("STR2", questMarkerVM.QuestTitle);
						string content = string.Empty;
						if (questMarkerVM.IssueQuestFlag == CampaignUIHelper.IssueQuestFlags.ActiveIssue)
						{
							content = "{=!}<img src=\"General\\Icons\\icon_issue_active_square\" extend=\"4\">";
						}
						else if (questMarkerVM.IssueQuestFlag == CampaignUIHelper.IssueQuestFlags.AvailableIssue)
						{
							content = "{=!}<img src=\"General\\Icons\\icon_issue_available_square\" extend=\"4\">";
						}
						else if (questMarkerVM.IssueQuestFlag == CampaignUIHelper.IssueQuestFlags.ActiveStoryQuest)
						{
							content = "{=!}<img src=\"General\\Icons\\icon_story_quest_active_square\" extend=\"4\">";
						}
						else if (questMarkerVM.IssueQuestFlag == CampaignUIHelper.IssueQuestFlags.TrackedIssue)
						{
							content = "{=!}<img src=\"General\\Icons\\issue_target_icon\" extend=\"4\">";
						}
						else if (questMarkerVM.IssueQuestFlag == CampaignUIHelper.IssueQuestFlags.TrackedStoryQuest)
						{
							content = "{=!}<img src=\"General\\Icons\\quest_target_icon\" extend=\"4\">";
						}
						GameTexts.SetVariable("STR1", content);
						string text = GameTexts.FindText("str_STR1_STR2", null).ToString();
						this.IssueList.Add(new StringItemWithHintVM(text, questMarkerVM.QuestHint.HintText));
					}
				}
				if (this._contextMenuItem.Character.IsHero)
				{
					MobileParty partyBelongedTo = this._contextMenuItem.Character.HeroObject.PartyBelongedTo;
					if (((partyBelongedTo != null) ? partyBelongedTo.Army : null) != null && this._contextMenuItem.Character.HeroObject.PartyBelongedTo.Army.LeaderParty == this._contextMenuItem.Character.HeroObject.PartyBelongedTo && MobileParty.MainParty.Army == null && DiplomacyHelper.IsSameFactionAndNotEliminated(this._contextMenuItem.Character.HeroObject.MapFaction, Hero.MainHero.MapFaction))
					{
						GameMenuOverlayActionVM item = new GameMenuOverlayActionVM(new Action<object>(base.ExecuteTroopAction), GameTexts.FindText("str_menu_overlay_context_list", "JoinArmy").ToString(), true, GameMenuOverlay.MenuOverlayContextList.JoinArmy, null);
						base.ContextList.Add(item);
					}
				}
				if (this._contextMenuItem.Character.IsHero && this._contextMenuItem.Character.HeroObject.PartyBelongedTo == null && this._contextMenuItem.Character.HeroObject.Clan == Clan.PlayerClan && this._contextMenuItem.Character.HeroObject.Age > (float)Campaign.Current.Models.AgeModel.HeroComesOfAge && !Campaign.Current.GetCampaignBehavior<IAlleyCampaignBehavior>().IsHeroAlleyLeaderOfAnyPlayerAlley(this._contextMenuItem.Character.HeroObject))
				{
					GameMenuOverlayActionVM item2 = new GameMenuOverlayActionVM(new Action<object>(base.ExecuteTroopAction), GameTexts.FindText("str_menu_overlay_context_list", "TakeToParty").ToString(), true, GameMenuOverlay.MenuOverlayContextList.TakeToParty, null);
					base.ContextList.Add(item2);
				}
				CampaignEventDispatcher.Instance.OnCharacterPortraitPopUpOpened(this._contextMenuItem.Character);
				return;
			}
			if (this._contextMenuItem.Party != null)
			{
				Hero owner = this._contextMenuItem.Party.Owner;
				if (((owner != null) ? owner.Clan : null) == Hero.MainHero.Clan)
				{
					MobileParty mobileParty = this._contextMenuItem.Party.MobileParty;
					if (mobileParty != null && !mobileParty.IsMainParty)
					{
						MobileParty mobileParty2 = this._contextMenuItem.Party.MobileParty;
						if (mobileParty2 != null && mobileParty2.IsGarrison)
						{
							this._overlayTalkItem = new GameMenuOverlayActionVM(new Action<object>(base.ExecuteTroopAction), GameTexts.FindText("str_menu_overlay_context_list", "ManageGarrison").ToString(), true, GameMenuOverlay.MenuOverlayContextList.ManageGarrison, null);
							base.ContextList.Add(this._overlayTalkItem);
							goto IL_685;
						}
					}
				}
				if (this._contextMenuItem.Party.MapFaction == Hero.MainHero.MapFaction)
				{
					MobileParty mobileParty3 = this._contextMenuItem.Party.MobileParty;
					if (mobileParty3 != null && !mobileParty3.IsMainParty && (this._contextMenuItem.Party.MobileParty == null || (!this._contextMenuItem.Party.MobileParty.IsVillager && !this._contextMenuItem.Party.MobileParty.IsCaravan && !this._contextMenuItem.Party.MobileParty.IsPatrolParty && !this._contextMenuItem.Party.MobileParty.IsMilitia)))
					{
						if (this._contextMenuItem.Party.MobileParty.ActualClan == Clan.PlayerClan)
						{
							this._overlayTalkItem = new GameMenuOverlayActionVM(new Action<object>(base.ExecuteTroopAction), GameTexts.FindText("str_menu_overlay_context_list", "ManageTroops").ToString(), true, GameMenuOverlay.MenuOverlayContextList.ManageTroops, null);
							base.ContextList.Add(this._overlayTalkItem);
						}
						else
						{
							this._overlayTalkItem = new GameMenuOverlayActionVM(new Action<object>(base.ExecuteTroopAction), GameTexts.FindText("str_menu_overlay_context_list", "DonateTroops").ToString(), true, GameMenuOverlay.MenuOverlayContextList.DonateTroops, null);
							base.ContextList.Add(this._overlayTalkItem);
						}
					}
				}
				IL_685:
				if (this._contextMenuItem.Party.LeaderHero != null && this._contextMenuItem.Party.LeaderHero != Hero.MainHero)
				{
					bool flag = this.CharacterList.Any((GameMenuPartyItemVM c) => c.Character == this._contextMenuItem.Party.LeaderHero.CharacterObject);
					TextObject hintText = (!flag) ? GameTexts.FindText("str_menu_overlay_cant_talk_to_party_leader", null) : TextObject.GetEmpty();
					base.ContextList.Add(new StringItemWithEnabledAndHintVM(new Action<object>(base.ExecuteTroopAction), GameTexts.FindText("str_menu_overlay_context_list", "ConverseWithLeader").ToString(), flag, GameMenuOverlay.MenuOverlayContextList.ConverseWithLeader, hintText));
				}
				CharacterObject visualPartyLeader = CampaignUIHelper.GetVisualPartyLeader(this._contextMenuItem.Party);
				if (visualPartyLeader != null)
				{
					CampaignEventDispatcher.Instance.OnCharacterPortraitPopUpOpened(visualPartyLeader);
				}
			}
		}

		// Token: 0x060012C6 RID: 4806 RVA: 0x0004CAF4 File Offset: 0x0004ACF4
		private void OnSettlementOverlayTalkPermissionResult(bool isAvailable, TextObject reasonStr)
		{
			this._mostRecentOverlayTalkPermission = new Tuple<bool, TextObject>(isAvailable, reasonStr);
		}

		// Token: 0x060012C7 RID: 4807 RVA: 0x0004CB03 File Offset: 0x0004AD03
		private void OnSettlementOverlayQuickTalkPermissionResult(bool isAvailable, TextObject reasonStr)
		{
			this._mostRecentOverlayQuickTalkPermission = new Tuple<bool, TextObject>(isAvailable, reasonStr);
		}

		// Token: 0x060012C8 RID: 4808 RVA: 0x0004CB12 File Offset: 0x0004AD12
		private void OnSettlementOverlayLeaveCharacterPermissionResult(bool isAvailable, TextObject reasonStr)
		{
			this._mostRecentOverlayLeaveCharacterPermission = new Tuple<bool, TextObject>(isAvailable, reasonStr);
		}

		// Token: 0x060012C9 RID: 4809 RVA: 0x0004CB21 File Offset: 0x0004AD21
		public override void ExecuteOnOverlayClosed()
		{
			base.ExecuteOnOverlayClosed();
			this.InitLists();
			base.ContextList.Clear();
		}

		// Token: 0x060012CA RID: 4810 RVA: 0x0004CB3A File Offset: 0x0004AD3A
		private void ExecuteCloseTooltip()
		{
			MBInformationManager.HideInformations();
		}

		// Token: 0x060012CB RID: 4811 RVA: 0x0004CB41 File Offset: 0x0004AD41
		private void ExecuteOpenTooltip()
		{
			InformationManager.ShowTooltip(typeof(Settlement), new object[]
			{
				this._settlement,
				true
			});
		}

		// Token: 0x060012CC RID: 4812 RVA: 0x0004CB6A File Offset: 0x0004AD6A
		private void ExecuteSettlementLink()
		{
			Campaign.Current.EncyclopediaManager.GoToLink(this._settlement.EncyclopediaLink);
		}

		// Token: 0x060012CD RID: 4813 RVA: 0x0004CB88 File Offset: 0x0004AD88
		private bool Contains(MBBindingList<GameMenuPartyItemVM> list, CharacterObject character)
		{
			using (IEnumerator<GameMenuPartyItemVM> enumerator = list.GetEnumerator())
			{
				while (enumerator.MoveNext())
				{
					if (enumerator.Current.Character == character)
					{
						return true;
					}
				}
			}
			return false;
		}

		// Token: 0x060012CE RID: 4814 RVA: 0x0004CBD8 File Offset: 0x0004ADD8
		public override void UpdateOverlayType(GameMenu.MenuOverlayType newType)
		{
			this._type = newType;
			base.UpdateOverlayType(newType);
		}

		// Token: 0x060012CF RID: 4815 RVA: 0x0004CBE8 File Offset: 0x0004ADE8
		private void InitLists()
		{
			this.UpdateCharacterList();
			this.UpdatePartyList();
		}

		// Token: 0x060012D0 RID: 4816 RVA: 0x0004CBF8 File Offset: 0x0004ADF8
		private void UpdateCharacterList()
		{
			if (this._type == GameMenu.MenuOverlayType.SettlementWithCharacters || this._type == GameMenu.MenuOverlayType.SettlementWithBoth)
			{
				Dictionary<Hero, bool> dictionary = new Dictionary<Hero, bool>();
				foreach (LocationCharacter locationCharacter in Campaign.Current.GameMenuManager.MenuLocations.SelectMany((Location l) => l.GetCharacterList()))
				{
					if (Campaign.Current.Models.HeroAgentLocationModel.WillBeListedInOverlay(locationCharacter) && !dictionary.ContainsKey(locationCharacter.Character.HeroObject))
					{
						dictionary.Add(locationCharacter.Character.HeroObject, locationCharacter.UseCivilianEquipment);
					}
				}
				for (int i = this.CharacterList.Count - 1; i >= 0; i--)
				{
					GameMenuPartyItemVM gameMenuPartyItemVM = this.CharacterList[i];
					if (!dictionary.ContainsKey(gameMenuPartyItemVM.Character.HeroObject))
					{
						this.CharacterList.RemoveAt(i);
					}
				}
				using (Dictionary<Hero, bool>.Enumerator enumerator2 = dictionary.GetEnumerator())
				{
					while (enumerator2.MoveNext())
					{
						KeyValuePair<Hero, bool> heroKvp = enumerator2.Current;
						if (!this.CharacterList.Any((GameMenuPartyItemVM x) => x.Character == heroKvp.Key.CharacterObject))
						{
							GameMenuPartyItemVM item = new GameMenuPartyItemVM(new Action<GameMenuPartyItemVM>(this.ExecuteOnSetAsActiveContextMenuItem), heroKvp.Key.CharacterObject, heroKvp.Value);
							this.CharacterList.Add(item);
						}
					}
				}
				this.CharacterList.Sort(new SettlementMenuOverlayVM.CharacterComparer());
				return;
			}
			this.CharacterList.Clear();
		}

		// Token: 0x060012D1 RID: 4817 RVA: 0x0004CDC8 File Offset: 0x0004AFC8
		private void UpdatePartyList()
		{
			if (this._type == GameMenu.MenuOverlayType.SettlementWithBoth || this._type == GameMenu.MenuOverlayType.SettlementWithParties)
			{
				SettlementMenuOverlayVM.<>c__DisplayClass22_0 CS$<>8__locals1 = new SettlementMenuOverlayVM.<>c__DisplayClass22_0();
				Settlement settlement = MobileParty.MainParty.CurrentSettlement ?? MobileParty.MainParty.LastVisitedSettlement;
				CS$<>8__locals1.partiesInSettlement = new List<MobileParty>();
				foreach (MobileParty mobileParty in settlement.Parties)
				{
					if (this.WillBeListed(mobileParty))
					{
						CS$<>8__locals1.partiesInSettlement.Add(mobileParty);
					}
				}
				for (int j = this.PartyList.Count - 1; j >= 0; j--)
				{
					GameMenuPartyItemVM gameMenuPartyItemVM = this.PartyList[j];
					if (!CS$<>8__locals1.partiesInSettlement.Contains(gameMenuPartyItemVM.Party.MobileParty))
					{
						this.PartyList.RemoveAt(j);
					}
				}
				int i2;
				int i;
				for (i = 0; i < CS$<>8__locals1.partiesInSettlement.Count; i = i2 + 1)
				{
					if (!this.PartyList.Any((GameMenuPartyItemVM x) => x.Party == CS$<>8__locals1.partiesInSettlement[i].Party))
					{
						GameMenuPartyItemVM item = new GameMenuPartyItemVM(new Action<GameMenuPartyItemVM>(this.ExecuteOnSetAsActiveContextMenuItem), CS$<>8__locals1.partiesInSettlement[i].Party, false);
						this.PartyList.Add(item);
					}
					i2 = i;
				}
				this.PartyList.Sort(new SettlementMenuOverlayVM.PartyComparer());
				return;
			}
			this.PartyList.Clear();
		}

		// Token: 0x060012D2 RID: 4818 RVA: 0x0004CF70 File Offset: 0x0004B170
		private void UpdateList<TListItem, TElement>(MBBindingList<TListItem> listToUpdate, IEnumerable<TElement> listInSettlement, IComparer<TListItem> comparer, Func<TListItem, TElement> getElementFromListItem, Func<TElement, bool> doesSettlementHasElement, Func<TElement, TListItem> createListItem)
		{
			HashSet<TElement> hashSet = new HashSet<TElement>();
			for (int i = 0; i < listToUpdate.Count; i++)
			{
				TListItem arg = listToUpdate[i];
				TElement telement = getElementFromListItem(arg);
				if (doesSettlementHasElement(telement))
				{
					hashSet.Add(telement);
				}
				else
				{
					listToUpdate.RemoveAt(i);
					i--;
				}
			}
			foreach (TElement telement2 in listInSettlement)
			{
				if (!hashSet.Contains(telement2))
				{
					listToUpdate.Add(createListItem(telement2));
					hashSet.Add(telement2);
				}
			}
			listToUpdate.Sort(comparer);
		}

		// Token: 0x060012D3 RID: 4819 RVA: 0x0004D028 File Offset: 0x0004B228
		private bool WillBeListed(MobileParty mobileParty)
		{
			return mobileParty != null && mobileParty.IsActive;
		}

		// Token: 0x060012D4 RID: 4820 RVA: 0x0004D038 File Offset: 0x0004B238
		private bool WillBeListed(CharacterObject character)
		{
			Settlement settlement = (MobileParty.MainParty.CurrentSettlement != null) ? MobileParty.MainParty.CurrentSettlement : MobileParty.MainParty.LastVisitedSettlement;
			return character.IsHero && character.HeroObject.PartyBelongedTo != MobileParty.MainParty && character.HeroObject.CurrentSettlement == settlement;
		}

		// Token: 0x060012D5 RID: 4821 RVA: 0x0004D094 File Offset: 0x0004B294
		private void UpdateSettlementOwnerBanner()
		{
			Banner banner = null;
			IFaction mapFaction = this._settlement.MapFaction;
			if (mapFaction != null && mapFaction.IsKingdomFaction && ((Kingdom)this._settlement.MapFaction).RulingClan == this._settlement.OwnerClan)
			{
				banner = this._settlement.OwnerClan.Kingdom.Banner;
			}
			else
			{
				Clan ownerClan = this._settlement.OwnerClan;
				if (((ownerClan != null) ? ownerClan.Banner : null) != null)
				{
					banner = this._settlement.OwnerClan.Banner;
				}
			}
			if (banner != null)
			{
				this.SettlementOwnerBanner = new BannerImageIdentifierVM(banner, true);
				return;
			}
			this.SettlementOwnerBanner = new BannerImageIdentifierVM(null, false);
		}

		// Token: 0x060012D6 RID: 4822 RVA: 0x0004D140 File Offset: 0x0004B340
		private void UpdateProperties()
		{
			Settlement currentSettlement = (MobileParty.MainParty.CurrentSettlement != null) ? MobileParty.MainParty.CurrentSettlement : MobileParty.MainParty.LastVisitedSettlement;
			this.IsFortification = currentSettlement.IsFortification;
			IFaction mapFaction = currentSettlement.MapFaction;
			this.IsCrimeEnabled = (mapFaction != null && mapFaction.MainHeroCrimeRating > 0f);
			IFaction mapFaction2 = currentSettlement.MapFaction;
			this.CrimeLbl = ((int)((mapFaction2 != null) ? new float?(mapFaction2.MainHeroCrimeRating) : null).Value).ToString();
			IFaction mapFaction3 = currentSettlement.MapFaction;
			this.CrimeChangeAmount = (int)((mapFaction3 != null) ? new float?(mapFaction3.DailyCrimeRatingChange) : null).Value;
			this.RemainingFoodText = (currentSettlement.IsFortification ? ((int)currentSettlement.Town.FoodStocks).ToString() : "-");
			this.FoodChangeAmount = ((currentSettlement.Town != null) ? ((int)currentSettlement.Town.FoodChange) : 0);
			this.MilitasLbl = ((int)currentSettlement.Militia).ToString();
			Town town = currentSettlement.Town;
			int num;
			if (town == null)
			{
				Village village = currentSettlement.Village;
				num = (int)((village != null) ? village.MilitiaChange : 0f);
			}
			else
			{
				num = (int)town.MilitiaChange;
			}
			this.MilitiaChangeAmount = num;
			this.IsLoyaltyRebellionWarning = (currentSettlement.IsTown && currentSettlement.Town.Loyalty < (float)Campaign.Current.Models.SettlementLoyaltyModel.RebelliousStateStartLoyaltyThreshold);
			if (currentSettlement.IsFortification)
			{
				this.ProsperityLbl = ((int)currentSettlement.Town.Prosperity).ToString();
				this.ProsperityChangeAmount = (int)currentSettlement.Town.ProsperityChange;
				MobileParty garrisonParty = currentSettlement.Town.GarrisonParty;
				this.GarrisonLbl = (((garrisonParty != null) ? garrisonParty.Party.NumberOfAllMembers.ToString() : null) ?? "0");
				this.GarrisonChangeAmount = (int)SettlementHelper.GetGarrisonChangeExplainedNumber(currentSettlement.Town).ResultNumber;
				MobileParty garrisonParty2 = currentSettlement.Town.GarrisonParty;
				this.GarrisonAmount = ((garrisonParty2 != null) ? garrisonParty2.Party.NumberOfAllMembers : 0);
				this.IsNoGarrisonWarning = (this.GarrisonAmount < 1);
				this.WallsLbl = currentSettlement.Town.GetWallLevel().ToString();
				this.WallsLevel = currentSettlement.Town.GetWallLevel();
				this.LoyaltyLbl = ((int)currentSettlement.Town.Loyalty).ToString();
				this.LoyaltyChangeAmount = (int)currentSettlement.Town.LoyaltyChange;
				this.SecurityLbl = ((int)currentSettlement.Town.Security).ToString();
				this.SecurityChangeAmount = (int)currentSettlement.Town.SecurityChange;
			}
			else
			{
				this.GarrisonLbl = "-";
				this.GarrisonChangeAmount = 0;
				this.WallsLbl = "-";
				this.WallsLevel = 1;
				this.LoyaltyLbl = "-";
				this.LoyaltyChangeAmount = 0;
				this.SecurityLbl = "-";
				this.SecurityChangeAmount = 0;
				if (currentSettlement.IsVillage)
				{
					this.ProsperityLbl = ((int)currentSettlement.Village.Hearth).ToString();
					this.ProsperityChangeAmount = (int)currentSettlement.Village.HearthChange;
				}
			}
			this.SettlementNameLbl = currentSettlement.Name + ((currentSettlement.IsVillage && currentSettlement.Village.VillageState != Village.VillageStates.Normal) ? ("(" + currentSettlement.Village.VillageState.ToString() + ")") : "");
			Game.Current.EventManager.TriggerEvent<SettlementOverlayLeaveCharacterPermissionEvent>(new SettlementOverlayLeaveCharacterPermissionEvent(new Action<bool, TextObject>(this.OnSettlementOverlayLeaveCharacterPermissionResult)));
			if (currentSettlement.IsVillage)
			{
				this.CanAssignMembers = false;
				this.AssignMembersHint = new HintViewModel(new TextObject("{=4p0M9T0N}Cannot assign members in a village.", null), null);
				return;
			}
			if (this._mostRecentOverlayLeaveCharacterPermission != null)
			{
				this.CanAssignMembers = this._mostRecentOverlayLeaveCharacterPermission.Item1;
				this.AssignMembersHint = (this.CanAssignMembers ? new HintViewModel(new TextObject("{=GSiE1FPj}Assing Member(s)", null), null) : new HintViewModel(this._mostRecentOverlayLeaveCharacterPermission.Item2, null));
				return;
			}
			this.CanAssignMembers = Clan.PlayerClan.Heroes.Any((Hero hero) => currentSettlement == hero.StayingInSettlement || (!hero.CharacterObject.IsPlayerCharacter && MobileParty.MainParty.MemberRoster.Contains(hero.CharacterObject)));
			if (!this.CanAssignMembers)
			{
				this.AssignMembersHint = new HintViewModel(new TextObject("{=zbyqlOX3}Assign members. Need at least 1 companion.", null), null);
				return;
			}
			this.AssignMembersHint = new HintViewModel(new TextObject("{=ahp6nVg0}Assign Member(s)", null), null);
		}

		// Token: 0x060012D7 RID: 4823 RVA: 0x0004D664 File Offset: 0x0004B864
		private void OnTutorialNotificationElementIDChange(TutorialNotificationElementChangeEvent obj)
		{
			this._latestTutorialElementID = obj.NewNotificationElementID;
			if (this._latestTutorialElementID != null)
			{
				if (this._latestTutorialElementID != "")
				{
					if (this._latestTutorialElementID == "ApplicapleCompanion" && !this._isCompanionHighlightApplied)
					{
						this._isCompanionHighlightApplied = this.SetPartyItemHighlightState(this._latestTutorialElementID, true);
					}
					else if (this._latestTutorialElementID != "ApplicapleCompanion" && this._isCompanionHighlightApplied)
					{
						this._isCompanionHighlightApplied = this.SetPartyItemHighlightState("ApplicapleCompanion", false);
					}
					if (this._latestTutorialElementID == "ApplicableQuestGivers" && !this._isQuestGiversHighlightApplied)
					{
						this._isQuestGiversHighlightApplied = this.SetPartyItemHighlightState(this._latestTutorialElementID, true);
					}
					else if (this._latestTutorialElementID != "ApplicableQuestGivers" && this._isQuestGiversHighlightApplied)
					{
						this._isCompanionHighlightApplied = this.SetPartyItemHighlightState("ApplicableQuestGivers", false);
					}
					if (this._latestTutorialElementID == "ApplicableNotable" && !this._isNotableHighlightApplied)
					{
						this._isNotableHighlightApplied = this.SetPartyItemHighlightState(this._latestTutorialElementID, true);
					}
					else if (this._latestTutorialElementID != "ApplicableNotable" && this._isNotableHighlightApplied)
					{
						this._isNotableHighlightApplied = this.SetPartyItemHighlightState("ApplicableNotable", false);
					}
					if (this._latestTutorialElementID == "CrimeLabel" && !this.IsCrimeLabelHighlightEnabled)
					{
						this.IsCrimeLabelHighlightEnabled = true;
					}
					else if (this._latestTutorialElementID != "CrimeLabel" && this.IsCrimeLabelHighlightEnabled)
					{
						this.IsCrimeLabelHighlightEnabled = false;
					}
					if (this._latestTutorialElementID == "OverlayTalkButton" && !this._isTalkItemHighlightApplied)
					{
						if (this._overlayTalkItem != null)
						{
							this._overlayTalkItem.IsHiglightEnabled = true;
							this._isTalkItemHighlightApplied = true;
							return;
						}
					}
					else if (this._latestTutorialElementID != "OverlayTalkButton" && this._isTalkItemHighlightApplied && this._overlayTalkItem != null)
					{
						this._overlayTalkItem.IsHiglightEnabled = false;
						this._isTalkItemHighlightApplied = true;
						return;
					}
				}
				else
				{
					if (this._isCompanionHighlightApplied)
					{
						this._isCompanionHighlightApplied = !this.SetPartyItemHighlightState("ApplicapleCompanion", false);
					}
					if (this._isNotableHighlightApplied)
					{
						this._isNotableHighlightApplied = !this.SetPartyItemHighlightState("ApplicableNotable", false);
					}
					if (this._isQuestGiversHighlightApplied)
					{
						this._isQuestGiversHighlightApplied = !this.SetPartyItemHighlightState("ApplicableQuestGivers", false);
					}
					if (this.IsCrimeLabelHighlightEnabled)
					{
						this.IsCrimeLabelHighlightEnabled = false;
					}
					if (this._isTalkItemHighlightApplied && this._overlayTalkItem != null)
					{
						this._overlayTalkItem.IsHiglightEnabled = false;
						this._isTalkItemHighlightApplied = false;
						return;
					}
				}
			}
			else
			{
				if (this._isCompanionHighlightApplied)
				{
					this._isCompanionHighlightApplied = !this.SetPartyItemHighlightState("ApplicapleCompanion", false);
				}
				if (this._isNotableHighlightApplied)
				{
					this._isNotableHighlightApplied = !this.SetPartyItemHighlightState("ApplicableNotable", false);
				}
				if (this._isQuestGiversHighlightApplied)
				{
					this._isQuestGiversHighlightApplied = !this.SetPartyItemHighlightState("ApplicableQuestGivers", false);
				}
				if (this._isTalkItemHighlightApplied && this._overlayTalkItem != null)
				{
					this._overlayTalkItem.IsHiglightEnabled = false;
					this._isTalkItemHighlightApplied = false;
				}
				if (this.IsCrimeLabelHighlightEnabled)
				{
					this.IsCrimeLabelHighlightEnabled = false;
				}
			}
		}

		// Token: 0x060012D8 RID: 4824 RVA: 0x0004D984 File Offset: 0x0004BB84
		private bool SetPartyItemHighlightState(string condition, bool state)
		{
			bool result = false;
			foreach (GameMenuPartyItemVM gameMenuPartyItemVM in this.CharacterList)
			{
				if (condition == "ApplicapleCompanion" && gameMenuPartyItemVM.Character.IsHero && gameMenuPartyItemVM.Character.HeroObject.IsWanderer && !gameMenuPartyItemVM.Character.HeroObject.IsPlayerCompanion)
				{
					gameMenuPartyItemVM.IsHighlightEnabled = state;
					result = true;
				}
				else if (condition == "ApplicableNotable" && gameMenuPartyItemVM.Character.IsHero && gameMenuPartyItemVM.Character.HeroObject.IsNotable && !gameMenuPartyItemVM.Character.HeroObject.IsPlayerCompanion)
				{
					gameMenuPartyItemVM.IsHighlightEnabled = state;
					result = true;
				}
			}
			return result;
		}

		// Token: 0x060012D9 RID: 4825 RVA: 0x0004DA64 File Offset: 0x0004BC64
		public override void Refresh()
		{
			base.IsInitializationOver = false;
			this.InitLists();
			this.UpdateProperties();
			foreach (GameMenuPartyItemVM gameMenuPartyItemVM in this.CharacterList)
			{
				gameMenuPartyItemVM.RefreshProperties();
			}
			foreach (GameMenuPartyItemVM gameMenuPartyItemVM2 in this.PartyList)
			{
				gameMenuPartyItemVM2.RefreshProperties();
			}
			base.IsInitializationOver = true;
			base.Refresh();
		}

		// Token: 0x060012DA RID: 4826 RVA: 0x0004DB08 File Offset: 0x0004BD08
		public void ExecuteAddCompanion()
		{
			Settlement settlement = this._settlement;
			if (((settlement != null) ? settlement.Town : null) != null)
			{
				TextObject textObject = GameTexts.FindText("str_send_members", null);
				textObject.SetTextVariable("SETTLEMENT_NAME", this._settlement.Name);
				ClanCardSelectionInfo info = new ClanCardSelectionInfo(textObject, this.GetSendMembersCandidates(), new Action<List<object>, Action>(this.OnAssignMembersToSettlement), true, 1, 0);
				ClanCardSelectionPopupVM cardSelectionPopup = this.CardSelectionPopup;
				if (cardSelectionPopup == null)
				{
					return;
				}
				cardSelectionPopup.Open(info);
			}
		}

		// Token: 0x060012DB RID: 4827 RVA: 0x0004DB7A File Offset: 0x0004BD7A
		private IEnumerable<ClanCardSelectionItemInfo> GetSendMembersCandidates()
		{
			foreach (Hero hero in from m in MobileParty.MainParty.MemberRoster.GetTroopRoster()
			where m.Character.IsHero && !m.Character.IsPlayerCharacter && m.Character.HeroObject.CanMoveToSettlement()
			select m.Character.HeroObject)
			{
				SkillObject charm = DefaultSkills.Charm;
				int skillValue = hero.GetSkillValue(charm);
				CharacterImageIdentifier image = new CharacterImageIdentifier(CampaignUIHelper.GetCharacterCode(hero.CharacterObject, false));
				yield return new ClanCardSelectionItemInfo(hero, hero.Name, image, CardSelectionItemSpriteType.Skill, charm.StringId.ToLower(), skillValue.ToString(), this.GetSendMembersCandidateProperties(hero), false, null, null, false);
			}
			IEnumerator<Hero> enumerator = null;
			yield break;
			yield break;
		}

		// Token: 0x060012DC RID: 4828 RVA: 0x0004DB8A File Offset: 0x0004BD8A
		private IEnumerable<ClanCardSelectionItemPropertyInfo> GetSendMembersCandidateProperties(Hero hero)
		{
			TextObject textObject = new TextObject("{=otaUtXMX}+{AMOUNT} relation chance with notables per day.", null);
			int emissaryRelationBonusForMainClan = Campaign.Current.Models.EmissaryModel.EmissaryRelationBonusForMainClan;
			textObject.SetTextVariable("AMOUNT", emissaryRelationBonusForMainClan);
			yield return new ClanCardSelectionItemPropertyInfo(textObject);
			yield break;
		}

		// Token: 0x060012DD RID: 4829 RVA: 0x0004DB94 File Offset: 0x0004BD94
		private void OnAssignMembersToSettlement(List<object> leftMembers, Action closePopup)
		{
			Settlement settlement = (MobileParty.MainParty.CurrentSettlement != null) ? MobileParty.MainParty.CurrentSettlement : MobileParty.MainParty.LastVisitedSettlement;
			if (closePopup != null)
			{
				closePopup();
			}
			foreach (object obj in leftMembers)
			{
				if (obj is Hero)
				{
					Hero hero = obj as Hero;
					PartyBase.MainParty.MemberRoster.RemoveTroop(hero.CharacterObject, 1, default(UniqueTroopDescriptor), 0);
					if (hero.CharacterObject.IsHero && !settlement.HeroesWithoutParty.Contains(hero.CharacterObject.HeroObject))
					{
						EnterSettlementAction.ApplyForCharacterOnly(hero.CharacterObject.HeroObject, settlement);
					}
				}
			}
			if (leftMembers.Count > 0)
			{
				this.InitLists();
			}
		}

		// Token: 0x060012DE RID: 4830 RVA: 0x0004DC7C File Offset: 0x0004BE7C
		public override void OnFinalize()
		{
			base.OnFinalize();
			CampaignEventDispatcher.Instance.RemoveListeners(this);
			Game.Current.EventManager.UnregisterEvent<TutorialNotificationElementChangeEvent>(new Action<TutorialNotificationElementChangeEvent>(this.OnTutorialNotificationElementIDChange));
		}

		// Token: 0x060012DF RID: 4831 RVA: 0x0004DCAC File Offset: 0x0004BEAC
		private void OnSettlementEntered(MobileParty arg1, Settlement arg2, Hero arg3)
		{
			Settlement settlement = (MobileParty.MainParty.CurrentSettlement != null) ? MobileParty.MainParty.CurrentSettlement : MobileParty.MainParty.LastVisitedSettlement;
			if (arg2 == settlement)
			{
				this.InitLists();
			}
		}

		// Token: 0x060012E0 RID: 4832 RVA: 0x0004DCE8 File Offset: 0x0004BEE8
		private void OnSettlementLeft(MobileParty arg1, Settlement arg2)
		{
			Settlement settlement = (MobileParty.MainParty.CurrentSettlement != null) ? MobileParty.MainParty.CurrentSettlement : MobileParty.MainParty.LastVisitedSettlement;
			if (arg2 == settlement)
			{
				this.InitLists();
			}
		}

		// Token: 0x060012E1 RID: 4833 RVA: 0x0004DD24 File Offset: 0x0004BF24
		private void OnQuestCompleted(QuestBase arg1, QuestBase.QuestCompleteDetails arg2)
		{
			Settlement settlement = (MobileParty.MainParty.CurrentSettlement != null) ? MobileParty.MainParty.CurrentSettlement : MobileParty.MainParty.LastVisitedSettlement;
			Hero questGiver = arg1.QuestGiver;
			if (((questGiver != null) ? questGiver.CurrentSettlement : null) != null && arg1.QuestGiver.CurrentSettlement == settlement)
			{
				this.Refresh();
			}
		}

		// Token: 0x060012E2 RID: 4834 RVA: 0x0004DD7C File Offset: 0x0004BF7C
		private void OnPeaceDeclared(IFaction faction1, IFaction faction2, MakePeaceAction.MakePeaceDetail detail)
		{
			this.OnPeaceOrWarDeclared(faction1, faction2);
		}

		// Token: 0x060012E3 RID: 4835 RVA: 0x0004DD86 File Offset: 0x0004BF86
		private void OnWarDeclared(IFaction faction1, IFaction faction2, DeclareWarAction.DeclareWarDetail reason)
		{
			this.OnPeaceOrWarDeclared(faction1, faction2);
		}

		// Token: 0x060012E4 RID: 4836 RVA: 0x0004DD90 File Offset: 0x0004BF90
		private void OnPeaceOrWarDeclared(IFaction arg1, IFaction arg2)
		{
			Hero mainHero = Hero.MainHero;
			bool flag;
			if (mainHero == null)
			{
				flag = (null != null);
			}
			else
			{
				Settlement currentSettlement = mainHero.CurrentSettlement;
				flag = (((currentSettlement != null) ? currentSettlement.MapFaction : null) != null);
			}
			bool flag2;
			if (flag)
			{
				Hero mainHero2 = Hero.MainHero;
				if (((mainHero2 != null) ? mainHero2.CurrentSettlement.MapFaction : null) != arg1)
				{
					Hero mainHero3 = Hero.MainHero;
					flag2 = (((mainHero3 != null) ? mainHero3.CurrentSettlement.MapFaction : null) == arg2);
				}
				else
				{
					flag2 = true;
				}
			}
			else
			{
				flag2 = false;
			}
			Hero mainHero4 = Hero.MainHero;
			bool flag3;
			if (((mainHero4 != null) ? mainHero4.MapFaction : null) != arg1)
			{
				Hero mainHero5 = Hero.MainHero;
				flag3 = (((mainHero5 != null) ? mainHero5.MapFaction : null) == arg2);
			}
			else
			{
				flag3 = true;
			}
			bool flag4 = flag3;
			if (flag2 || flag4)
			{
				this.InitLists();
			}
		}

		// Token: 0x060012E5 RID: 4837 RVA: 0x0004DE2A File Offset: 0x0004C02A
		private void OnSettlementOwnerChanged(Settlement settlement, bool openToClaim, Hero newOwner, Hero previousOwner, Hero capturerHero, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
		{
			if (settlement == this._settlement || (this._settlement.IsVillage && settlement.BoundVillages.Contains(this._settlement.Village)))
			{
				this.UpdateSettlementOwnerBanner();
			}
		}

		// Token: 0x060012E6 RID: 4838 RVA: 0x0004DE60 File Offset: 0x0004C060
		private void OnTownRebelliousStateChanged(Town town, bool isRebellious)
		{
			if (this._settlement.IsTown && this._settlement.Town == town)
			{
				this.IsLoyaltyRebellionWarning = (isRebellious || town.Loyalty < (float)Campaign.Current.Models.SettlementLoyaltyModel.RebelliousStateStartLoyaltyThreshold);
			}
		}

		// Token: 0x1700061A RID: 1562
		// (get) Token: 0x060012E7 RID: 4839 RVA: 0x0004DEB1 File Offset: 0x0004C0B1
		// (set) Token: 0x060012E8 RID: 4840 RVA: 0x0004DEB9 File Offset: 0x0004C0B9
		[DataSourceProperty]
		public ClanCardSelectionPopupVM CardSelectionPopup
		{
			get
			{
				return this._cardSelectionPopup;
			}
			set
			{
				if (value != this._cardSelectionPopup)
				{
					this._cardSelectionPopup = value;
					base.OnPropertyChangedWithValue<ClanCardSelectionPopupVM>(value, "CardSelectionPopup");
				}
			}
		}

		// Token: 0x1700061B RID: 1563
		// (get) Token: 0x060012E9 RID: 4841 RVA: 0x0004DED7 File Offset: 0x0004C0D7
		// (set) Token: 0x060012EA RID: 4842 RVA: 0x0004DEDF File Offset: 0x0004C0DF
		[DataSourceProperty]
		public string RemainingFoodText
		{
			get
			{
				return this._remainingFoodText;
			}
			set
			{
				if (value != this._remainingFoodText)
				{
					this._remainingFoodText = value;
					base.OnPropertyChangedWithValue<string>(value, "RemainingFoodText");
				}
			}
		}

		// Token: 0x1700061C RID: 1564
		// (get) Token: 0x060012EB RID: 4843 RVA: 0x0004DF02 File Offset: 0x0004C102
		// (set) Token: 0x060012EC RID: 4844 RVA: 0x0004DF0A File Offset: 0x0004C10A
		[DataSourceProperty]
		public int ProsperityChangeAmount
		{
			get
			{
				return this._prosperityChangeAmount;
			}
			set
			{
				if (value != this._prosperityChangeAmount)
				{
					this._prosperityChangeAmount = value;
					base.OnPropertyChangedWithValue(value, "ProsperityChangeAmount");
				}
			}
		}

		// Token: 0x1700061D RID: 1565
		// (get) Token: 0x060012ED RID: 4845 RVA: 0x0004DF28 File Offset: 0x0004C128
		// (set) Token: 0x060012EE RID: 4846 RVA: 0x0004DF30 File Offset: 0x0004C130
		[DataSourceProperty]
		public int MilitiaChangeAmount
		{
			get
			{
				return this._militiaChangeAmount;
			}
			set
			{
				if (value != this._militiaChangeAmount)
				{
					this._militiaChangeAmount = value;
					base.OnPropertyChangedWithValue(value, "MilitiaChangeAmount");
				}
			}
		}

		// Token: 0x1700061E RID: 1566
		// (get) Token: 0x060012EF RID: 4847 RVA: 0x0004DF4E File Offset: 0x0004C14E
		// (set) Token: 0x060012F0 RID: 4848 RVA: 0x0004DF56 File Offset: 0x0004C156
		[DataSourceProperty]
		public int GarrisonChangeAmount
		{
			get
			{
				return this._garrisonChangeAmount;
			}
			set
			{
				if (value != this._garrisonChangeAmount)
				{
					this._garrisonChangeAmount = value;
					base.OnPropertyChangedWithValue(value, "GarrisonChangeAmount");
				}
			}
		}

		// Token: 0x1700061F RID: 1567
		// (get) Token: 0x060012F1 RID: 4849 RVA: 0x0004DF74 File Offset: 0x0004C174
		// (set) Token: 0x060012F2 RID: 4850 RVA: 0x0004DF7C File Offset: 0x0004C17C
		[DataSourceProperty]
		public int GarrisonAmount
		{
			get
			{
				return this._garrisonAmount;
			}
			set
			{
				if (value != this._garrisonAmount)
				{
					this._garrisonAmount = value;
					base.OnPropertyChangedWithValue(value, "GarrisonAmount");
				}
			}
		}

		// Token: 0x17000620 RID: 1568
		// (get) Token: 0x060012F3 RID: 4851 RVA: 0x0004DF9A File Offset: 0x0004C19A
		// (set) Token: 0x060012F4 RID: 4852 RVA: 0x0004DFA2 File Offset: 0x0004C1A2
		[DataSourceProperty]
		public int CrimeChangeAmount
		{
			get
			{
				return this._crimeChangeAmount;
			}
			set
			{
				if (value != this._crimeChangeAmount)
				{
					this._crimeChangeAmount = value;
					base.OnPropertyChangedWithValue(value, "CrimeChangeAmount");
				}
			}
		}

		// Token: 0x17000621 RID: 1569
		// (get) Token: 0x060012F5 RID: 4853 RVA: 0x0004DFC0 File Offset: 0x0004C1C0
		// (set) Token: 0x060012F6 RID: 4854 RVA: 0x0004DFC8 File Offset: 0x0004C1C8
		[DataSourceProperty]
		public int LoyaltyChangeAmount
		{
			get
			{
				return this._loyaltyChangeAmount;
			}
			set
			{
				if (value != this._loyaltyChangeAmount)
				{
					this._loyaltyChangeAmount = value;
					base.OnPropertyChangedWithValue(value, "LoyaltyChangeAmount");
				}
			}
		}

		// Token: 0x17000622 RID: 1570
		// (get) Token: 0x060012F7 RID: 4855 RVA: 0x0004DFE6 File Offset: 0x0004C1E6
		// (set) Token: 0x060012F8 RID: 4856 RVA: 0x0004DFEE File Offset: 0x0004C1EE
		[DataSourceProperty]
		public int SecurityChangeAmount
		{
			get
			{
				return this._securityChangeAmount;
			}
			set
			{
				if (value != this._securityChangeAmount)
				{
					this._securityChangeAmount = value;
					base.OnPropertyChangedWithValue(value, "SecurityChangeAmount");
				}
			}
		}

		// Token: 0x17000623 RID: 1571
		// (get) Token: 0x060012F9 RID: 4857 RVA: 0x0004E00C File Offset: 0x0004C20C
		// (set) Token: 0x060012FA RID: 4858 RVA: 0x0004E014 File Offset: 0x0004C214
		[DataSourceProperty]
		public int FoodChangeAmount
		{
			get
			{
				return this._foodChangeAmount;
			}
			set
			{
				if (value != this._foodChangeAmount)
				{
					this._foodChangeAmount = value;
					base.OnPropertyChangedWithValue(value, "FoodChangeAmount");
				}
			}
		}

		// Token: 0x17000624 RID: 1572
		// (get) Token: 0x060012FB RID: 4859 RVA: 0x0004E032 File Offset: 0x0004C232
		// (set) Token: 0x060012FC RID: 4860 RVA: 0x0004E03A File Offset: 0x0004C23A
		[DataSourceProperty]
		public BasicTooltipViewModel RemainingFoodHint
		{
			get
			{
				return this._remainingFoodHint;
			}
			set
			{
				if (value != this._remainingFoodHint)
				{
					this._remainingFoodHint = value;
					base.OnPropertyChangedWithValue<BasicTooltipViewModel>(value, "RemainingFoodHint");
				}
			}
		}

		// Token: 0x17000625 RID: 1573
		// (get) Token: 0x060012FD RID: 4861 RVA: 0x0004E058 File Offset: 0x0004C258
		// (set) Token: 0x060012FE RID: 4862 RVA: 0x0004E060 File Offset: 0x0004C260
		[DataSourceProperty]
		public BasicTooltipViewModel SecurityHint
		{
			get
			{
				return this._securityHint;
			}
			set
			{
				if (value != this._securityHint)
				{
					this._securityHint = value;
					base.OnPropertyChangedWithValue<BasicTooltipViewModel>(value, "SecurityHint");
				}
			}
		}

		// Token: 0x17000626 RID: 1574
		// (get) Token: 0x060012FF RID: 4863 RVA: 0x0004E07E File Offset: 0x0004C27E
		// (set) Token: 0x06001300 RID: 4864 RVA: 0x0004E086 File Offset: 0x0004C286
		[DataSourceProperty]
		public HintViewModel PartyFilterHint
		{
			get
			{
				return this._partyFilterHint;
			}
			set
			{
				if (value != this._partyFilterHint)
				{
					this._partyFilterHint = value;
					base.OnPropertyChangedWithValue<HintViewModel>(value, "PartyFilterHint");
				}
			}
		}

		// Token: 0x17000627 RID: 1575
		// (get) Token: 0x06001301 RID: 4865 RVA: 0x0004E0A4 File Offset: 0x0004C2A4
		// (set) Token: 0x06001302 RID: 4866 RVA: 0x0004E0AC File Offset: 0x0004C2AC
		[DataSourceProperty]
		public HintViewModel CharacterFilterHint
		{
			get
			{
				return this._characterFilterHint;
			}
			set
			{
				if (value != this._characterFilterHint)
				{
					this._characterFilterHint = value;
					base.OnPropertyChangedWithValue<HintViewModel>(value, "CharacterFilterHint");
				}
			}
		}

		// Token: 0x17000628 RID: 1576
		// (get) Token: 0x06001303 RID: 4867 RVA: 0x0004E0CA File Offset: 0x0004C2CA
		// (set) Token: 0x06001304 RID: 4868 RVA: 0x0004E0D2 File Offset: 0x0004C2D2
		[DataSourceProperty]
		public BasicTooltipViewModel MilitasHint
		{
			get
			{
				return this._militasHint;
			}
			set
			{
				if (value != this._militasHint)
				{
					this._militasHint = value;
					base.OnPropertyChangedWithValue<BasicTooltipViewModel>(value, "MilitasHint");
				}
			}
		}

		// Token: 0x17000629 RID: 1577
		// (get) Token: 0x06001305 RID: 4869 RVA: 0x0004E0F0 File Offset: 0x0004C2F0
		// (set) Token: 0x06001306 RID: 4870 RVA: 0x0004E0F8 File Offset: 0x0004C2F8
		[DataSourceProperty]
		public BasicTooltipViewModel GarrisonHint
		{
			get
			{
				return this._garrisonHint;
			}
			set
			{
				if (value != this._garrisonHint)
				{
					this._garrisonHint = value;
					base.OnPropertyChangedWithValue<BasicTooltipViewModel>(value, "GarrisonHint");
				}
			}
		}

		// Token: 0x1700062A RID: 1578
		// (get) Token: 0x06001307 RID: 4871 RVA: 0x0004E116 File Offset: 0x0004C316
		// (set) Token: 0x06001308 RID: 4872 RVA: 0x0004E11E File Offset: 0x0004C31E
		[DataSourceProperty]
		public BasicTooltipViewModel ProsperityHint
		{
			get
			{
				return this._prosperityHint;
			}
			set
			{
				if (value != this._prosperityHint)
				{
					this._prosperityHint = value;
					base.OnPropertyChangedWithValue<BasicTooltipViewModel>(value, "ProsperityHint");
				}
			}
		}

		// Token: 0x1700062B RID: 1579
		// (get) Token: 0x06001309 RID: 4873 RVA: 0x0004E13C File Offset: 0x0004C33C
		// (set) Token: 0x0600130A RID: 4874 RVA: 0x0004E144 File Offset: 0x0004C344
		[DataSourceProperty]
		public BasicTooltipViewModel LoyaltyHint
		{
			get
			{
				return this._loyaltyHint;
			}
			set
			{
				if (value != this._loyaltyHint)
				{
					this._loyaltyHint = value;
					base.OnPropertyChangedWithValue<BasicTooltipViewModel>(value, "LoyaltyHint");
				}
			}
		}

		// Token: 0x1700062C RID: 1580
		// (get) Token: 0x0600130B RID: 4875 RVA: 0x0004E162 File Offset: 0x0004C362
		// (set) Token: 0x0600130C RID: 4876 RVA: 0x0004E16A File Offset: 0x0004C36A
		[DataSourceProperty]
		public BasicTooltipViewModel WallsHint
		{
			get
			{
				return this._wallsHint;
			}
			set
			{
				if (value != this._wallsHint)
				{
					this._wallsHint = value;
					base.OnPropertyChangedWithValue<BasicTooltipViewModel>(value, "WallsHint");
				}
			}
		}

		// Token: 0x1700062D RID: 1581
		// (get) Token: 0x0600130D RID: 4877 RVA: 0x0004E188 File Offset: 0x0004C388
		// (set) Token: 0x0600130E RID: 4878 RVA: 0x0004E190 File Offset: 0x0004C390
		[DataSourceProperty]
		public BasicTooltipViewModel CrimeHint
		{
			get
			{
				return this._crimeHint;
			}
			set
			{
				if (value != this._crimeHint)
				{
					this._crimeHint = value;
					base.OnPropertyChangedWithValue<BasicTooltipViewModel>(value, "CrimeHint");
				}
			}
		}

		// Token: 0x1700062E RID: 1582
		// (get) Token: 0x0600130F RID: 4879 RVA: 0x0004E1AE File Offset: 0x0004C3AE
		// (set) Token: 0x06001310 RID: 4880 RVA: 0x0004E1B6 File Offset: 0x0004C3B6
		[DataSourceProperty]
		public HintViewModel AssignMembersHint
		{
			get
			{
				return this._assignMembersHint;
			}
			set
			{
				if (value != this._assignMembersHint)
				{
					this._assignMembersHint = value;
					base.OnPropertyChangedWithValue<HintViewModel>(value, "AssignMembersHint");
				}
			}
		}

		// Token: 0x1700062F RID: 1583
		// (get) Token: 0x06001311 RID: 4881 RVA: 0x0004E1D4 File Offset: 0x0004C3D4
		// (set) Token: 0x06001312 RID: 4882 RVA: 0x0004E1DC File Offset: 0x0004C3DC
		[DataSourceProperty]
		public BannerImageIdentifierVM SettlementOwnerBanner
		{
			get
			{
				return this._settlementOwnerBanner;
			}
			set
			{
				if (value != this._settlementOwnerBanner)
				{
					this._settlementOwnerBanner = value;
					base.OnPropertyChangedWithValue<BannerImageIdentifierVM>(value, "SettlementOwnerBanner");
				}
			}
		}

		// Token: 0x17000630 RID: 1584
		// (get) Token: 0x06001313 RID: 4883 RVA: 0x0004E1FA File Offset: 0x0004C3FA
		// (set) Token: 0x06001314 RID: 4884 RVA: 0x0004E202 File Offset: 0x0004C402
		[DataSourceProperty]
		public MBBindingList<GameMenuPartyItemVM> CharacterList
		{
			get
			{
				return this._characterList;
			}
			set
			{
				if (value != this._characterList)
				{
					this._characterList = value;
					base.OnPropertyChangedWithValue<MBBindingList<GameMenuPartyItemVM>>(value, "CharacterList");
				}
			}
		}

		// Token: 0x17000631 RID: 1585
		// (get) Token: 0x06001315 RID: 4885 RVA: 0x0004E220 File Offset: 0x0004C420
		// (set) Token: 0x06001316 RID: 4886 RVA: 0x0004E228 File Offset: 0x0004C428
		[DataSourceProperty]
		public MBBindingList<GameMenuPartyItemVM> PartyList
		{
			get
			{
				return this._partyList;
			}
			set
			{
				if (value != this._partyList)
				{
					this._partyList = value;
					base.OnPropertyChangedWithValue<MBBindingList<GameMenuPartyItemVM>>(value, "PartyList");
				}
			}
		}

		// Token: 0x17000632 RID: 1586
		// (get) Token: 0x06001317 RID: 4887 RVA: 0x0004E246 File Offset: 0x0004C446
		// (set) Token: 0x06001318 RID: 4888 RVA: 0x0004E24E File Offset: 0x0004C44E
		[DataSourceProperty]
		public MBBindingList<StringItemWithHintVM> IssueList
		{
			get
			{
				return this._issueList;
			}
			set
			{
				if (value != this._issueList)
				{
					this._issueList = value;
					base.OnPropertyChangedWithValue<MBBindingList<StringItemWithHintVM>>(value, "IssueList");
				}
			}
		}

		// Token: 0x17000633 RID: 1587
		// (get) Token: 0x06001319 RID: 4889 RVA: 0x0004E26C File Offset: 0x0004C46C
		// (set) Token: 0x0600131A RID: 4890 RVA: 0x0004E274 File Offset: 0x0004C474
		[DataSourceProperty]
		public string MilitasLbl
		{
			get
			{
				return this._militasLbl;
			}
			set
			{
				if (value != this._militasLbl)
				{
					this._militasLbl = value;
					base.OnPropertyChangedWithValue<string>(value, "MilitasLbl");
				}
			}
		}

		// Token: 0x17000634 RID: 1588
		// (get) Token: 0x0600131B RID: 4891 RVA: 0x0004E297 File Offset: 0x0004C497
		// (set) Token: 0x0600131C RID: 4892 RVA: 0x0004E29F File Offset: 0x0004C49F
		[DataSourceProperty]
		public string GarrisonLbl
		{
			get
			{
				return this._garrisonLbl;
			}
			set
			{
				if (value != this._garrisonLbl)
				{
					this._garrisonLbl = value;
					base.OnPropertyChangedWithValue<string>(value, "GarrisonLbl");
				}
			}
		}

		// Token: 0x17000635 RID: 1589
		// (get) Token: 0x0600131D RID: 4893 RVA: 0x0004E2C2 File Offset: 0x0004C4C2
		// (set) Token: 0x0600131E RID: 4894 RVA: 0x0004E2CA File Offset: 0x0004C4CA
		[DataSourceProperty]
		public string CrimeLbl
		{
			get
			{
				return this._crimeLbl;
			}
			set
			{
				if (value != this._crimeLbl)
				{
					this._crimeLbl = value;
					base.OnPropertyChangedWithValue<string>(value, "CrimeLbl");
				}
			}
		}

		// Token: 0x17000636 RID: 1590
		// (get) Token: 0x0600131F RID: 4895 RVA: 0x0004E2ED File Offset: 0x0004C4ED
		// (set) Token: 0x06001320 RID: 4896 RVA: 0x0004E2F5 File Offset: 0x0004C4F5
		[DataSourceProperty]
		public bool CanAssignMembers
		{
			get
			{
				return this._canAssignMembers;
			}
			set
			{
				if (value != this._canAssignMembers)
				{
					this._canAssignMembers = value;
					base.OnPropertyChangedWithValue(value, "CanAssignMembers");
				}
			}
		}

		// Token: 0x17000637 RID: 1591
		// (get) Token: 0x06001321 RID: 4897 RVA: 0x0004E313 File Offset: 0x0004C513
		// (set) Token: 0x06001322 RID: 4898 RVA: 0x0004E31B File Offset: 0x0004C51B
		[DataSourceProperty]
		public string ProsperityLbl
		{
			get
			{
				return this._prosperityLbl;
			}
			set
			{
				if (value != this._prosperityLbl)
				{
					this._prosperityLbl = value;
					base.OnPropertyChangedWithValue<string>(value, "ProsperityLbl");
				}
			}
		}

		// Token: 0x17000638 RID: 1592
		// (get) Token: 0x06001323 RID: 4899 RVA: 0x0004E33E File Offset: 0x0004C53E
		// (set) Token: 0x06001324 RID: 4900 RVA: 0x0004E346 File Offset: 0x0004C546
		[DataSourceProperty]
		public string LoyaltyLbl
		{
			get
			{
				return this._loyaltyLbl;
			}
			set
			{
				if (value != this._loyaltyLbl)
				{
					this._loyaltyLbl = value;
					base.OnPropertyChangedWithValue<string>(value, "LoyaltyLbl");
				}
			}
		}

		// Token: 0x17000639 RID: 1593
		// (get) Token: 0x06001325 RID: 4901 RVA: 0x0004E369 File Offset: 0x0004C569
		// (set) Token: 0x06001326 RID: 4902 RVA: 0x0004E371 File Offset: 0x0004C571
		[DataSourceProperty]
		public string SecurityLbl
		{
			get
			{
				return this._securityLbl;
			}
			set
			{
				if (value != this._securityLbl)
				{
					this._securityLbl = value;
					base.OnPropertyChangedWithValue<string>(value, "SecurityLbl");
				}
			}
		}

		// Token: 0x1700063A RID: 1594
		// (get) Token: 0x06001327 RID: 4903 RVA: 0x0004E394 File Offset: 0x0004C594
		// (set) Token: 0x06001328 RID: 4904 RVA: 0x0004E39C File Offset: 0x0004C59C
		[DataSourceProperty]
		public string WallsLbl
		{
			get
			{
				return this._wallsLbl;
			}
			set
			{
				if (value != this._wallsLbl)
				{
					this._wallsLbl = value;
					base.OnPropertyChangedWithValue<string>(value, "WallsLbl");
				}
			}
		}

		// Token: 0x1700063B RID: 1595
		// (get) Token: 0x06001329 RID: 4905 RVA: 0x0004E3BF File Offset: 0x0004C5BF
		// (set) Token: 0x0600132A RID: 4906 RVA: 0x0004E3C7 File Offset: 0x0004C5C7
		[DataSourceProperty]
		public int WallsLevel
		{
			get
			{
				return this._wallsLevel;
			}
			set
			{
				if (value != this._wallsLevel)
				{
					this._wallsLevel = value;
					base.OnPropertyChangedWithValue(value, "WallsLevel");
				}
			}
		}

		// Token: 0x1700063C RID: 1596
		// (get) Token: 0x0600132B RID: 4907 RVA: 0x0004E3E5 File Offset: 0x0004C5E5
		// (set) Token: 0x0600132C RID: 4908 RVA: 0x0004E3ED File Offset: 0x0004C5ED
		[DataSourceProperty]
		public string SettlementNameLbl
		{
			get
			{
				return this._settlementNameLbl;
			}
			set
			{
				if (value != this._settlementNameLbl)
				{
					this._settlementNameLbl = value;
					base.OnPropertyChangedWithValue<string>(value, "SettlementNameLbl");
				}
			}
		}

		// Token: 0x1700063D RID: 1597
		// (get) Token: 0x0600132D RID: 4909 RVA: 0x0004E410 File Offset: 0x0004C610
		// (set) Token: 0x0600132E RID: 4910 RVA: 0x0004E418 File Offset: 0x0004C618
		[DataSourceProperty]
		public bool IsFortification
		{
			get
			{
				return this._isFortification;
			}
			set
			{
				if (value != this._isFortification)
				{
					this._isFortification = value;
					base.OnPropertyChangedWithValue(value, "IsFortification");
				}
			}
		}

		// Token: 0x1700063E RID: 1598
		// (get) Token: 0x0600132F RID: 4911 RVA: 0x0004E436 File Offset: 0x0004C636
		// (set) Token: 0x06001330 RID: 4912 RVA: 0x0004E43E File Offset: 0x0004C63E
		[DataSourceProperty]
		public bool IsCrimeEnabled
		{
			get
			{
				return this._isCrimeEnabled;
			}
			set
			{
				if (value != this._isCrimeEnabled)
				{
					this._isCrimeEnabled = value;
					base.OnPropertyChangedWithValue(value, "IsCrimeEnabled");
				}
			}
		}

		// Token: 0x1700063F RID: 1599
		// (get) Token: 0x06001331 RID: 4913 RVA: 0x0004E45C File Offset: 0x0004C65C
		// (set) Token: 0x06001332 RID: 4914 RVA: 0x0004E464 File Offset: 0x0004C664
		[DataSourceProperty]
		public bool IsNoGarrisonWarning
		{
			get
			{
				return this._isNoGarrisonWarning;
			}
			set
			{
				if (value != this._isNoGarrisonWarning)
				{
					this._isNoGarrisonWarning = value;
					base.OnPropertyChangedWithValue(value, "IsNoGarrisonWarning");
				}
			}
		}

		// Token: 0x17000640 RID: 1600
		// (get) Token: 0x06001333 RID: 4915 RVA: 0x0004E482 File Offset: 0x0004C682
		// (set) Token: 0x06001334 RID: 4916 RVA: 0x0004E48A File Offset: 0x0004C68A
		[DataSourceProperty]
		public bool IsCrimeLabelHighlightEnabled
		{
			get
			{
				return this._isCrimeLabelHighlightEnabled;
			}
			set
			{
				if (value != this._isCrimeLabelHighlightEnabled)
				{
					this._isCrimeLabelHighlightEnabled = value;
					base.OnPropertyChangedWithValue(value, "IsCrimeLabelHighlightEnabled");
				}
			}
		}

		// Token: 0x17000641 RID: 1601
		// (get) Token: 0x06001335 RID: 4917 RVA: 0x0004E4A8 File Offset: 0x0004C6A8
		// (set) Token: 0x06001336 RID: 4918 RVA: 0x0004E4B0 File Offset: 0x0004C6B0
		[DataSourceProperty]
		public bool IsLoyaltyRebellionWarning
		{
			get
			{
				return this._isLoyaltyRebellionWarning;
			}
			set
			{
				if (value != this._isLoyaltyRebellionWarning)
				{
					this._isLoyaltyRebellionWarning = value;
					base.OnPropertyChangedWithValue(value, "IsLoyaltyRebellionWarning");
				}
			}
		}

		// Token: 0x17000642 RID: 1602
		// (get) Token: 0x06001337 RID: 4919 RVA: 0x0004E4CE File Offset: 0x0004C6CE
		// (set) Token: 0x06001338 RID: 4920 RVA: 0x0004E4D6 File Offset: 0x0004C6D6
		[DataSourceProperty]
		public bool IsShipyardEnabled
		{
			get
			{
				return this._isShipyardEnabled;
			}
			set
			{
				if (value != this._isShipyardEnabled)
				{
					this._isShipyardEnabled = value;
					base.OnPropertyChangedWithValue(value, "IsShipyardEnabled");
				}
			}
		}

		// Token: 0x17000643 RID: 1603
		// (get) Token: 0x06001339 RID: 4921 RVA: 0x0004E4F4 File Offset: 0x0004C6F4
		// (set) Token: 0x0600133A RID: 4922 RVA: 0x0004E4FC File Offset: 0x0004C6FC
		[DataSourceProperty]
		public string ShipyardLbl
		{
			get
			{
				return this._shipyardLbl;
			}
			set
			{
				if (value != this._shipyardLbl)
				{
					this._shipyardLbl = value;
					base.OnPropertyChangedWithValue<string>(value, "ShipyardLbl");
				}
			}
		}

		// Token: 0x17000644 RID: 1604
		// (get) Token: 0x0600133B RID: 4923 RVA: 0x0004E51F File Offset: 0x0004C71F
		// (set) Token: 0x0600133C RID: 4924 RVA: 0x0004E527 File Offset: 0x0004C727
		[DataSourceProperty]
		public BasicTooltipViewModel ShipyardHint
		{
			get
			{
				return this._shipyardHint;
			}
			set
			{
				if (value != this._shipyardHint)
				{
					this._shipyardHint = value;
					base.OnPropertyChangedWithValue<BasicTooltipViewModel>(value, "ShipyardHint");
				}
			}
		}

		// Token: 0x04000881 RID: 2177
		protected readonly Settlement _settlement;

		// Token: 0x04000882 RID: 2178
		private GameMenu.MenuOverlayType _type;

		// Token: 0x04000883 RID: 2179
		private GameMenuOverlayActionVM _overlayTalkItem;

		// Token: 0x04000884 RID: 2180
		private GameMenuOverlayActionVM _overlayQuickTalkItem;

		// Token: 0x04000885 RID: 2181
		private Tuple<bool, TextObject> _mostRecentOverlayTalkPermission;

		// Token: 0x04000886 RID: 2182
		private Tuple<bool, TextObject> _mostRecentOverlayQuickTalkPermission;

		// Token: 0x04000887 RID: 2183
		private Tuple<bool, TextObject> _mostRecentOverlayLeaveCharacterPermission;

		// Token: 0x04000888 RID: 2184
		private string _latestTutorialElementID;

		// Token: 0x04000889 RID: 2185
		private bool _isCompanionHighlightApplied;

		// Token: 0x0400088A RID: 2186
		private bool _isQuestGiversHighlightApplied;

		// Token: 0x0400088B RID: 2187
		private bool _isNotableHighlightApplied;

		// Token: 0x0400088C RID: 2188
		private bool _isTalkItemHighlightApplied;

		// Token: 0x0400088D RID: 2189
		private string _militasLbl;

		// Token: 0x0400088E RID: 2190
		private string _garrisonLbl;

		// Token: 0x0400088F RID: 2191
		private bool _isNoGarrisonWarning;

		// Token: 0x04000890 RID: 2192
		private bool _isLoyaltyRebellionWarning;

		// Token: 0x04000891 RID: 2193
		private bool _isCrimeLabelHighlightEnabled;

		// Token: 0x04000892 RID: 2194
		private string _crimeLbl;

		// Token: 0x04000893 RID: 2195
		private string _prosperityLbl;

		// Token: 0x04000894 RID: 2196
		private string _loyaltyLbl;

		// Token: 0x04000895 RID: 2197
		private string _securityLbl;

		// Token: 0x04000896 RID: 2198
		private string _wallsLbl;

		// Token: 0x04000897 RID: 2199
		private string _settlementNameLbl;

		// Token: 0x04000898 RID: 2200
		private string _remainingFoodText = "";

		// Token: 0x04000899 RID: 2201
		private int _wallsLevel;

		// Token: 0x0400089A RID: 2202
		private int _prosperityChangeAmount;

		// Token: 0x0400089B RID: 2203
		private int _militiaChangeAmount;

		// Token: 0x0400089C RID: 2204
		private int _garrisonChangeAmount;

		// Token: 0x0400089D RID: 2205
		private int _garrisonAmount;

		// Token: 0x0400089E RID: 2206
		private int _crimeChangeAmount;

		// Token: 0x0400089F RID: 2207
		private int _loyaltyChangeAmount;

		// Token: 0x040008A0 RID: 2208
		private int _securityChangeAmount;

		// Token: 0x040008A1 RID: 2209
		private int _foodChangeAmount;

		// Token: 0x040008A2 RID: 2210
		private MBBindingList<GameMenuPartyItemVM> _characterList;

		// Token: 0x040008A3 RID: 2211
		private MBBindingList<GameMenuPartyItemVM> _partyList;

		// Token: 0x040008A4 RID: 2212
		private MBBindingList<StringItemWithHintVM> _issueList;

		// Token: 0x040008A5 RID: 2213
		private bool _isFortification;

		// Token: 0x040008A6 RID: 2214
		private bool _isCrimeEnabled;

		// Token: 0x040008A7 RID: 2215
		private bool _canAssignMembers;

		// Token: 0x040008A8 RID: 2216
		private BasicTooltipViewModel _remainingFoodHint;

		// Token: 0x040008A9 RID: 2217
		private BasicTooltipViewModel _militasHint;

		// Token: 0x040008AA RID: 2218
		private BasicTooltipViewModel _garrisonHint;

		// Token: 0x040008AB RID: 2219
		private BasicTooltipViewModel _prosperityHint;

		// Token: 0x040008AC RID: 2220
		private BasicTooltipViewModel _loyaltyHint;

		// Token: 0x040008AD RID: 2221
		private BasicTooltipViewModel _securityHint;

		// Token: 0x040008AE RID: 2222
		private BasicTooltipViewModel _wallsHint;

		// Token: 0x040008AF RID: 2223
		private BasicTooltipViewModel _crimeHint;

		// Token: 0x040008B0 RID: 2224
		private HintViewModel _characterFilterHint;

		// Token: 0x040008B1 RID: 2225
		private HintViewModel _partyFilterHint;

		// Token: 0x040008B2 RID: 2226
		private HintViewModel _assignMembersHint;

		// Token: 0x040008B3 RID: 2227
		private BannerImageIdentifierVM _settlementOwnerBanner;

		// Token: 0x040008B4 RID: 2228
		private ClanCardSelectionPopupVM _cardSelectionPopup;

		// Token: 0x040008B5 RID: 2229
		private bool _isShipyardEnabled;

		// Token: 0x040008B6 RID: 2230
		private string _shipyardLbl;

		// Token: 0x040008B7 RID: 2231
		private BasicTooltipViewModel _shipyardHint;

		// Token: 0x0200023B RID: 571
		private class CharacterComparer : IComparer<GameMenuPartyItemVM>
		{
			// Token: 0x060025FC RID: 9724 RVA: 0x000828AE File Offset: 0x00080AAE
			public int Compare(GameMenuPartyItemVM x, GameMenuPartyItemVM y)
			{
				return CampaignUIHelper.GetHeroCompareSortIndex(x.Character.HeroObject, y.Character.HeroObject);
			}
		}

		// Token: 0x0200023C RID: 572
		private class PartyComparer : IComparer<GameMenuPartyItemVM>
		{
			// Token: 0x060025FE RID: 9726 RVA: 0x000828D3 File Offset: 0x00080AD3
			public int Compare(GameMenuPartyItemVM x, GameMenuPartyItemVM y)
			{
				return CampaignUIHelper.MobilePartyPrecedenceComparerInstance.Compare(x.Party.MobileParty, y.Party.MobileParty);
			}
		}
	}
}
