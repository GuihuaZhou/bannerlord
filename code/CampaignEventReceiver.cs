using System;
using System.Collections.Generic;
using Helpers;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.BarterSystem;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.CampaignSystem.CharacterCreationContent;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Conversation.Persuasion;
using TaleWorlds.CampaignSystem.CraftingSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Incidents;
using TaleWorlds.CampaignSystem.Issues;
using TaleWorlds.CampaignSystem.Map;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Buildings;
using TaleWorlds.CampaignSystem.Settlements.Workshops;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace TaleWorlds.CampaignSystem
{
	// Token: 0x02000040 RID: 64
	public abstract class CampaignEventReceiver
	{
		// Token: 0x06000523 RID: 1315 RVA: 0x00022BF3 File Offset: 0x00020DF3
		public virtual void RemoveListeners(object o)
		{
		}

		// Token: 0x06000524 RID: 1316 RVA: 0x00022BF5 File Offset: 0x00020DF5
		public virtual void OnCharacterCreationIsOver()
		{
		}

		// Token: 0x06000525 RID: 1317 RVA: 0x00022BF7 File Offset: 0x00020DF7
		public virtual void OnHeroLevelledUp(Hero hero, bool shouldNotify = true)
		{
		}

		// Token: 0x06000526 RID: 1318 RVA: 0x00022BF9 File Offset: 0x00020DF9
		public virtual void OnHomeHideoutChanged(BanditPartyComponent banditPartyComponent, Hideout oldHomeHideout)
		{
		}

		// Token: 0x06000527 RID: 1319 RVA: 0x00022BFB File Offset: 0x00020DFB
		public virtual void OnHeroGainedSkill(Hero hero, SkillObject skill, int change = 1, bool shouldNotify = true)
		{
		}

		// Token: 0x06000528 RID: 1320 RVA: 0x00022BFD File Offset: 0x00020DFD
		public virtual void OnHeroCreated(Hero hero, bool isBornNaturally = false)
		{
		}

		// Token: 0x06000529 RID: 1321 RVA: 0x00022BFF File Offset: 0x00020DFF
		public virtual void OnHeroActivated(Hero hero, Hero.CharacterStates previousState)
		{
		}

		// Token: 0x0600052A RID: 1322 RVA: 0x00022C01 File Offset: 0x00020E01
		public virtual void OnHeroWounded(Hero woundedHero)
		{
		}

		// Token: 0x0600052B RID: 1323 RVA: 0x00022C03 File Offset: 0x00020E03
		public virtual void OnHeroRelationChanged(Hero effectiveHero, Hero effectiveHeroGainedRelationWith, int relationChange, bool showNotification, ChangeRelationAction.ChangeRelationDetail detail, Hero originalHero, Hero originalGainedRelationWith)
		{
		}

		// Token: 0x0600052C RID: 1324 RVA: 0x00022C05 File Offset: 0x00020E05
		public virtual void OnQuestLogAdded(QuestBase quest, bool hideInformation)
		{
		}

		// Token: 0x0600052D RID: 1325 RVA: 0x00022C07 File Offset: 0x00020E07
		public virtual void OnIssueLogAdded(IssueBase issue, bool hideInformation)
		{
		}

		// Token: 0x0600052E RID: 1326 RVA: 0x00022C09 File Offset: 0x00020E09
		public virtual void OnClanTierChanged(Clan clan, bool shouldNotify = true)
		{
		}

		// Token: 0x0600052F RID: 1327 RVA: 0x00022C0B File Offset: 0x00020E0B
		public virtual void OnClanChangedKingdom(Clan clan, Kingdom oldKingdom, Kingdom newKingdom, ChangeKingdomAction.ChangeKingdomActionDetail actionDetail, bool showNotification = true)
		{
		}

		// Token: 0x06000530 RID: 1328 RVA: 0x00022C0D File Offset: 0x00020E0D
		public virtual void OnClanDefected(Clan clan, Kingdom oldKingdom, Kingdom newKingdom)
		{
		}

		// Token: 0x06000531 RID: 1329 RVA: 0x00022C0F File Offset: 0x00020E0F
		public virtual void OnClanCreated(Clan clan, bool isCompanion)
		{
		}

		// Token: 0x06000532 RID: 1330 RVA: 0x00022C11 File Offset: 0x00020E11
		public virtual void OnHeroJoinedParty(Hero hero, MobileParty mobileParty)
		{
		}

		// Token: 0x06000533 RID: 1331 RVA: 0x00022C13 File Offset: 0x00020E13
		public virtual void OnKingdomDecisionAdded(KingdomDecision decision, bool isPlayerInvolved)
		{
		}

		// Token: 0x06000534 RID: 1332 RVA: 0x00022C15 File Offset: 0x00020E15
		public virtual void OnKingdomDecisionCancelled(KingdomDecision decision, bool isPlayerInvolved)
		{
		}

		// Token: 0x06000535 RID: 1333 RVA: 0x00022C17 File Offset: 0x00020E17
		public virtual void OnKingdomDecisionConcluded(KingdomDecision decision, DecisionOutcome chosenOutcome, bool isPlayerInvolved)
		{
		}

		// Token: 0x06000536 RID: 1334 RVA: 0x00022C19 File Offset: 0x00020E19
		public virtual void OnHeroOrPartyTradedGold(ValueTuple<Hero, PartyBase> giver, ValueTuple<Hero, PartyBase> recipient, ValueTuple<int, string> goldAmount, bool showNotification)
		{
		}

		// Token: 0x06000537 RID: 1335 RVA: 0x00022C1B File Offset: 0x00020E1B
		public virtual void OnHeroOrPartyGaveItem(ValueTuple<Hero, PartyBase> giver, ValueTuple<Hero, PartyBase> receiver, ItemRosterElement itemRosterElement, bool showNotification)
		{
		}

		// Token: 0x06000538 RID: 1336 RVA: 0x00022C1D File Offset: 0x00020E1D
		public virtual void OnBanditPartyRecruited(MobileParty banditParty)
		{
		}

		// Token: 0x06000539 RID: 1337 RVA: 0x00022C1F File Offset: 0x00020E1F
		public virtual void OnArmyCreated(Army army)
		{
		}

		// Token: 0x0600053A RID: 1338 RVA: 0x00022C21 File Offset: 0x00020E21
		public virtual void OnPartyAttachedAnotherParty(MobileParty mobileParty)
		{
		}

		// Token: 0x0600053B RID: 1339 RVA: 0x00022C23 File Offset: 0x00020E23
		public virtual void OnNearbyPartyAddedToPlayerMapEvent(MobileParty mobileParty)
		{
		}

		// Token: 0x0600053C RID: 1340 RVA: 0x00022C25 File Offset: 0x00020E25
		public virtual void OnArmyDispersed(Army army, Army.ArmyDispersionReason reason, bool isPlayersArmy)
		{
		}

		// Token: 0x0600053D RID: 1341 RVA: 0x00022C27 File Offset: 0x00020E27
		public virtual void OnArmyGathered(Army army, IMapPoint gatheringPoint)
		{
		}

		// Token: 0x0600053E RID: 1342 RVA: 0x00022C29 File Offset: 0x00020E29
		public virtual void OnPerkOpened(Hero hero, PerkObject perk)
		{
		}

		// Token: 0x0600053F RID: 1343 RVA: 0x00022C2B File Offset: 0x00020E2B
		public virtual void OnPerkReset(Hero hero, PerkObject perk)
		{
		}

		// Token: 0x06000540 RID: 1344 RVA: 0x00022C2D File Offset: 0x00020E2D
		public virtual void OnPlayerTraitChanged(TraitObject trait, int previousLevel)
		{
		}

		// Token: 0x06000541 RID: 1345 RVA: 0x00022C2F File Offset: 0x00020E2F
		public virtual void OnVillageStateChanged(Village village, Village.VillageStates oldState, Village.VillageStates newState, MobileParty raiderParty)
		{
		}

		// Token: 0x06000542 RID: 1346 RVA: 0x00022C31 File Offset: 0x00020E31
		public virtual void OnSettlementEntered(MobileParty party, Settlement settlement, Hero hero)
		{
		}

		// Token: 0x06000543 RID: 1347 RVA: 0x00022C33 File Offset: 0x00020E33
		public virtual void OnAfterSettlementEntered(MobileParty party, Settlement settlement, Hero hero)
		{
		}

		// Token: 0x06000544 RID: 1348 RVA: 0x00022C35 File Offset: 0x00020E35
		public virtual void OnBeforeSettlementEntered(MobileParty party, Settlement settlement, Hero hero)
		{
		}

		// Token: 0x06000545 RID: 1349 RVA: 0x00022C37 File Offset: 0x00020E37
		public virtual void OnMercenaryTroopChangedInTown(Town town, CharacterObject oldTroopType, CharacterObject newTroopType)
		{
		}

		// Token: 0x06000546 RID: 1350 RVA: 0x00022C39 File Offset: 0x00020E39
		public virtual void OnMercenaryNumberChangedInTown(Town town, int oldNumber, int newNumber)
		{
		}

		// Token: 0x06000547 RID: 1351 RVA: 0x00022C3B File Offset: 0x00020E3B
		public virtual void OnAlleyOwnerChanged(Alley alley, Hero newOwner, Hero oldOwner)
		{
		}

		// Token: 0x06000548 RID: 1352 RVA: 0x00022C3D File Offset: 0x00020E3D
		public virtual void OnAlleyClearedByPlayer(Alley alley)
		{
		}

		// Token: 0x06000549 RID: 1353 RVA: 0x00022C3F File Offset: 0x00020E3F
		public virtual void OnAlleyOccupiedByPlayer(Alley alley, TroopRoster troops)
		{
		}

		// Token: 0x0600054A RID: 1354 RVA: 0x00022C41 File Offset: 0x00020E41
		public virtual void OnRomanticStateChanged(Hero hero1, Hero hero2, Romance.RomanceLevelEnum romanceLevel)
		{
		}

		// Token: 0x0600054B RID: 1355 RVA: 0x00022C43 File Offset: 0x00020E43
		public virtual void OnBeforeHeroesMarried(Hero hero1, Hero hero2, bool showNotification = true)
		{
		}

		// Token: 0x0600054C RID: 1356 RVA: 0x00022C45 File Offset: 0x00020E45
		public virtual void OnPlayerEliminatedFromTournament(int round, Town town)
		{
		}

		// Token: 0x0600054D RID: 1357 RVA: 0x00022C47 File Offset: 0x00020E47
		public virtual void OnPlayerStartedTournamentMatch(Town town)
		{
		}

		// Token: 0x0600054E RID: 1358 RVA: 0x00022C49 File Offset: 0x00020E49
		public virtual void OnTournamentStarted(Town town)
		{
		}

		// Token: 0x0600054F RID: 1359 RVA: 0x00022C4B File Offset: 0x00020E4B
		public virtual void OnTournamentFinished(CharacterObject winner, MBReadOnlyList<CharacterObject> participants, Town town, ItemObject prize)
		{
		}

		// Token: 0x06000550 RID: 1360 RVA: 0x00022C4D File Offset: 0x00020E4D
		public virtual void OnTournamentCancelled(Town town)
		{
		}

		// Token: 0x06000551 RID: 1361 RVA: 0x00022C4F File Offset: 0x00020E4F
		public virtual void OnWarDeclared(IFaction faction1, IFaction faction2, DeclareWarAction.DeclareWarDetail declareWarDetail)
		{
		}

		// Token: 0x06000552 RID: 1362 RVA: 0x00022C51 File Offset: 0x00020E51
		public virtual void OnMakePeace(IFaction side1Faction, IFaction side2Faction, MakePeaceAction.MakePeaceDetail detail)
		{
		}

		// Token: 0x06000553 RID: 1363 RVA: 0x00022C53 File Offset: 0x00020E53
		public virtual void OnKingdomCreated(Kingdom createdKingdom)
		{
		}

		// Token: 0x06000554 RID: 1364 RVA: 0x00022C55 File Offset: 0x00020E55
		public virtual void OnHeroOccupationChanged(Hero hero, Occupation oldOccupation)
		{
		}

		// Token: 0x06000555 RID: 1365 RVA: 0x00022C57 File Offset: 0x00020E57
		public virtual void OnKingdomDestroyed(Kingdom kingdom)
		{
		}

		// Token: 0x06000556 RID: 1366 RVA: 0x00022C59 File Offset: 0x00020E59
		public virtual void CanKingdomBeDiscontinued(Kingdom kingdom, ref bool result)
		{
		}

		// Token: 0x06000557 RID: 1367 RVA: 0x00022C5B File Offset: 0x00020E5B
		public virtual void OnBarterAccepted(Hero offererHero, Hero otherHero, List<Barterable> barters)
		{
		}

		// Token: 0x06000558 RID: 1368 RVA: 0x00022C5D File Offset: 0x00020E5D
		public virtual void OnBarterCanceled(Hero offererHero, Hero otherHero, List<Barterable> barters)
		{
		}

		// Token: 0x06000559 RID: 1369 RVA: 0x00022C5F File Offset: 0x00020E5F
		public virtual void OnStartBattle(PartyBase attackerParty, PartyBase defenderParty, object subject, bool showNotification)
		{
		}

		// Token: 0x0600055A RID: 1370 RVA: 0x00022C61 File Offset: 0x00020E61
		public virtual void OnRebellionFinished(Settlement settlement, Clan oldOwnerClan)
		{
		}

		// Token: 0x0600055B RID: 1371 RVA: 0x00022C63 File Offset: 0x00020E63
		public virtual void TownRebelliousStateChanged(Town town, bool rebelliousState)
		{
		}

		// Token: 0x0600055C RID: 1372 RVA: 0x00022C65 File Offset: 0x00020E65
		public virtual void OnRebelliousClanDisbandedAtSettlement(Settlement settlement, Clan clan)
		{
		}

		// Token: 0x0600055D RID: 1373 RVA: 0x00022C67 File Offset: 0x00020E67
		public virtual void OnItemsLooted(MobileParty mobileParty, ItemRoster items)
		{
		}

		// Token: 0x0600055E RID: 1374 RVA: 0x00022C69 File Offset: 0x00020E69
		public virtual void OnMobilePartyDestroyed(MobileParty mobileParty, PartyBase destroyerParty)
		{
		}

		// Token: 0x0600055F RID: 1375 RVA: 0x00022C6B File Offset: 0x00020E6B
		public virtual void OnMobilePartyCreated(MobileParty party)
		{
		}

		// Token: 0x06000560 RID: 1376 RVA: 0x00022C6D File Offset: 0x00020E6D
		public virtual void OnMapInteractableCreated(IInteractablePoint interactable)
		{
		}

		// Token: 0x06000561 RID: 1377 RVA: 0x00022C6F File Offset: 0x00020E6F
		public virtual void OnMapInteractableDestroyed(IInteractablePoint interactable)
		{
		}

		// Token: 0x06000562 RID: 1378 RVA: 0x00022C71 File Offset: 0x00020E71
		public virtual void OnMobilePartyQuestStatusChanged(MobileParty party, bool isUsedByQuest)
		{
		}

		// Token: 0x06000563 RID: 1379 RVA: 0x00022C73 File Offset: 0x00020E73
		public virtual void OnHeroKilled(Hero victim, Hero killer, KillCharacterAction.KillCharacterActionDetail detail, bool showNotification = true)
		{
		}

		// Token: 0x06000564 RID: 1380 RVA: 0x00022C75 File Offset: 0x00020E75
		public virtual void OnBeforeHeroKilled(Hero victim, Hero killer, KillCharacterAction.KillCharacterActionDetail detail, bool showNotification = true)
		{
		}

		// Token: 0x06000565 RID: 1381 RVA: 0x00022C77 File Offset: 0x00020E77
		public virtual void OnChildEducationCompleted(Hero hero, int age)
		{
		}

		// Token: 0x06000566 RID: 1382 RVA: 0x00022C79 File Offset: 0x00020E79
		public virtual void OnHeroComesOfAge(Hero hero)
		{
		}

		// Token: 0x06000567 RID: 1383 RVA: 0x00022C7B File Offset: 0x00020E7B
		public virtual void OnHeroReachesTeenAge(Hero hero)
		{
		}

		// Token: 0x06000568 RID: 1384 RVA: 0x00022C7D File Offset: 0x00020E7D
		public virtual void OnHeroGrowsOutOfInfancy(Hero hero)
		{
		}

		// Token: 0x06000569 RID: 1385 RVA: 0x00022C7F File Offset: 0x00020E7F
		public virtual void OnCharacterDefeated(Hero winner, Hero loser)
		{
		}

		// Token: 0x0600056A RID: 1386 RVA: 0x00022C81 File Offset: 0x00020E81
		public virtual void OnHeroPrisonerTaken(PartyBase capturer, Hero prisoner)
		{
		}

		// Token: 0x0600056B RID: 1387 RVA: 0x00022C83 File Offset: 0x00020E83
		public virtual void OnHeroPrisonerReleased(Hero prisoner, PartyBase party, IFaction capturerFaction, EndCaptivityDetail detail, bool showNotification = true)
		{
		}

		// Token: 0x0600056C RID: 1388 RVA: 0x00022C85 File Offset: 0x00020E85
		public virtual void OnCharacterBecameFugitive(Hero hero, bool showNotification)
		{
		}

		// Token: 0x0600056D RID: 1389 RVA: 0x00022C87 File Offset: 0x00020E87
		public virtual void OnPlayerMetHero(Hero hero)
		{
		}

		// Token: 0x0600056E RID: 1390 RVA: 0x00022C89 File Offset: 0x00020E89
		public virtual void OnPlayerLearnsAboutHero(Hero hero)
		{
		}

		// Token: 0x0600056F RID: 1391 RVA: 0x00022C8B File Offset: 0x00020E8B
		public virtual void OnRenownGained(Hero hero, int gainedRenown, bool doNotNotify)
		{
		}

		// Token: 0x06000570 RID: 1392 RVA: 0x00022C8D File Offset: 0x00020E8D
		public virtual void OnCrimeRatingChanged(IFaction kingdom, float deltaCrimeAmount)
		{
		}

		// Token: 0x06000571 RID: 1393 RVA: 0x00022C8F File Offset: 0x00020E8F
		public virtual void OnNewCompanionAdded(Hero newCompanion)
		{
		}

		// Token: 0x06000572 RID: 1394 RVA: 0x00022C91 File Offset: 0x00020E91
		public virtual void OnAfterMissionStarted(IMission iMission)
		{
		}

		// Token: 0x06000573 RID: 1395 RVA: 0x00022C93 File Offset: 0x00020E93
		public virtual void OnGameMenuOpened(MenuCallbackArgs args)
		{
		}

		// Token: 0x06000574 RID: 1396 RVA: 0x00022C95 File Offset: 0x00020E95
		public virtual void OnVillageBecomeNormal(Village village)
		{
		}

		// Token: 0x06000575 RID: 1397 RVA: 0x00022C97 File Offset: 0x00020E97
		public virtual void OnVillageBeingRaided(Village village)
		{
		}

		// Token: 0x06000576 RID: 1398 RVA: 0x00022C99 File Offset: 0x00020E99
		public virtual void OnVillageLooted(Village village)
		{
		}

		// Token: 0x06000577 RID: 1399 RVA: 0x00022C9B File Offset: 0x00020E9B
		public virtual void OnAgentJoinedConversation(IAgent agent)
		{
		}

		// Token: 0x06000578 RID: 1400 RVA: 0x00022C9D File Offset: 0x00020E9D
		public virtual void OnConversationEnded(IEnumerable<CharacterObject> characters)
		{
		}

		// Token: 0x06000579 RID: 1401 RVA: 0x00022C9F File Offset: 0x00020E9F
		public virtual void OnMapEventEnded(MapEvent mapEvent)
		{
		}

		// Token: 0x0600057A RID: 1402 RVA: 0x00022CA1 File Offset: 0x00020EA1
		public virtual void OnMapEventStarted(MapEvent mapEvent, PartyBase attackerParty, PartyBase defenderParty)
		{
		}

		// Token: 0x0600057B RID: 1403 RVA: 0x00022CA3 File Offset: 0x00020EA3
		public virtual void OnRansomOfferedToPlayer(Hero captiveHero)
		{
		}

		// Token: 0x0600057C RID: 1404 RVA: 0x00022CA5 File Offset: 0x00020EA5
		public virtual void OnPrisonersChangeInSettlement(Settlement settlement, FlattenedTroopRoster prisonerRoster, Hero prisonerHero, bool takenFromDungeon)
		{
		}

		// Token: 0x0600057D RID: 1405 RVA: 0x00022CA7 File Offset: 0x00020EA7
		public virtual void OnMissionStarted(IMission mission)
		{
		}

		// Token: 0x0600057E RID: 1406 RVA: 0x00022CA9 File Offset: 0x00020EA9
		public virtual void OnRansomOfferCancelled(Hero captiveHero)
		{
		}

		// Token: 0x0600057F RID: 1407 RVA: 0x00022CAB File Offset: 0x00020EAB
		public virtual void OnPeaceOfferedToPlayer(IFaction opponentFaction, int tributeAmount, int tributeDuration)
		{
		}

		// Token: 0x06000580 RID: 1408 RVA: 0x00022CAD File Offset: 0x00020EAD
		public virtual void OnTradeAgreementSigned(Kingdom kingdom, Kingdom other)
		{
		}

		// Token: 0x06000581 RID: 1409 RVA: 0x00022CAF File Offset: 0x00020EAF
		public virtual void OnPeaceOfferResolved(IFaction opponentFaction)
		{
		}

		// Token: 0x06000582 RID: 1410 RVA: 0x00022CB1 File Offset: 0x00020EB1
		public virtual void OnMarriageOfferedToPlayer(Hero suitor, Hero maiden)
		{
		}

		// Token: 0x06000583 RID: 1411 RVA: 0x00022CB3 File Offset: 0x00020EB3
		public virtual void OnMarriageOfferCanceled(Hero suitor, Hero maiden)
		{
		}

		// Token: 0x06000584 RID: 1412 RVA: 0x00022CB5 File Offset: 0x00020EB5
		public virtual void OnVassalOrMercenaryServiceOfferedToPlayer(Kingdom offeredKingdom)
		{
		}

		// Token: 0x06000585 RID: 1413 RVA: 0x00022CB7 File Offset: 0x00020EB7
		public virtual void OnVassalOrMercenaryServiceOfferCanceled(Kingdom offeredKingdom)
		{
		}

		// Token: 0x06000586 RID: 1414 RVA: 0x00022CB9 File Offset: 0x00020EB9
		public virtual void OnPlayerBoardGameOver(Hero opposingHero, BoardGameHelper.BoardGameState state)
		{
		}

		// Token: 0x06000587 RID: 1415 RVA: 0x00022CBB File Offset: 0x00020EBB
		public virtual void OnCommonAreaStateChanged(Alley alley, Alley.AreaState oldState, Alley.AreaState newState)
		{
		}

		// Token: 0x06000588 RID: 1416 RVA: 0x00022CBD File Offset: 0x00020EBD
		public virtual void BeforeMissionOpened()
		{
		}

		// Token: 0x06000589 RID: 1417 RVA: 0x00022CBF File Offset: 0x00020EBF
		public virtual void OnPartyRemoved(PartyBase party)
		{
		}

		// Token: 0x0600058A RID: 1418 RVA: 0x00022CC1 File Offset: 0x00020EC1
		public virtual void OnPartySizeChanged(PartyBase party)
		{
		}

		// Token: 0x0600058B RID: 1419 RVA: 0x00022CC3 File Offset: 0x00020EC3
		public virtual void OnSettlementOwnerChanged(Settlement settlement, bool openToClaim, Hero newOwner, Hero oldOwner, Hero capturerHero, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
		{
		}

		// Token: 0x0600058C RID: 1420 RVA: 0x00022CC5 File Offset: 0x00020EC5
		public virtual void OnGovernorChanged(Town fortification, Hero oldGovernor, Hero newGovernor)
		{
		}

		// Token: 0x0600058D RID: 1421 RVA: 0x00022CC7 File Offset: 0x00020EC7
		public virtual void OnSettlementLeft(MobileParty party, Settlement settlement)
		{
		}

		// Token: 0x0600058E RID: 1422 RVA: 0x00022CC9 File Offset: 0x00020EC9
		public virtual void Tick(float dt)
		{
		}

		// Token: 0x0600058F RID: 1423 RVA: 0x00022CCB File Offset: 0x00020ECB
		public virtual void OnSessionStart(CampaignGameStarter campaignGameStarter)
		{
		}

		// Token: 0x06000590 RID: 1424 RVA: 0x00022CCD File Offset: 0x00020ECD
		public virtual void OnAfterSessionStart(CampaignGameStarter campaignGameStarter)
		{
		}

		// Token: 0x06000591 RID: 1425 RVA: 0x00022CCF File Offset: 0x00020ECF
		public virtual void OnNewGameCreated(CampaignGameStarter campaignGameStarter)
		{
		}

		// Token: 0x06000592 RID: 1426 RVA: 0x00022CD1 File Offset: 0x00020ED1
		public virtual void OnGameLoaded(CampaignGameStarter campaignGameStarter)
		{
		}

		// Token: 0x06000593 RID: 1427 RVA: 0x00022CD3 File Offset: 0x00020ED3
		public virtual void OnGameEarlyLoaded(CampaignGameStarter campaignGameStarter)
		{
		}

		// Token: 0x06000594 RID: 1428 RVA: 0x00022CD5 File Offset: 0x00020ED5
		public virtual void OnPlayerTradeProfit(int profit)
		{
		}

		// Token: 0x06000595 RID: 1429 RVA: 0x00022CD7 File Offset: 0x00020ED7
		public virtual void OnRulingClanChanged(Kingdom kingdom, Clan oldRulingClan)
		{
		}

		// Token: 0x06000596 RID: 1430 RVA: 0x00022CD9 File Offset: 0x00020ED9
		public virtual void OnPrisonerReleased(FlattenedTroopRoster roster)
		{
		}

		// Token: 0x06000597 RID: 1431 RVA: 0x00022CDB File Offset: 0x00020EDB
		public virtual void OnGameLoadFinished()
		{
		}

		// Token: 0x06000598 RID: 1432 RVA: 0x00022CDD File Offset: 0x00020EDD
		public virtual void OnPartyJoinedArmy(MobileParty mobileParty)
		{
		}

		// Token: 0x06000599 RID: 1433 RVA: 0x00022CDF File Offset: 0x00020EDF
		public virtual void OnPartyRemovedFromArmy(MobileParty mobileParty)
		{
		}

		// Token: 0x0600059A RID: 1434 RVA: 0x00022CE1 File Offset: 0x00020EE1
		public virtual void OnArmyOverlaySetDirty()
		{
		}

		// Token: 0x0600059B RID: 1435 RVA: 0x00022CE3 File Offset: 0x00020EE3
		public virtual void OnPlayerDesertedBattle(int sacrificedMenCount)
		{
		}

		// Token: 0x0600059C RID: 1436 RVA: 0x00022CE5 File Offset: 0x00020EE5
		public virtual void OnPlayerArmyLeaderChangedBehavior()
		{
		}

		// Token: 0x0600059D RID: 1437 RVA: 0x00022CE7 File Offset: 0x00020EE7
		public virtual void MissionTick(float dt)
		{
		}

		// Token: 0x0600059E RID: 1438 RVA: 0x00022CE9 File Offset: 0x00020EE9
		public virtual void OnChildConceived(Hero mother)
		{
		}

		// Token: 0x0600059F RID: 1439 RVA: 0x00022CEB File Offset: 0x00020EEB
		public virtual void OnGivenBirth(Hero mother, List<Hero> aliveChildren, int stillbornCount)
		{
		}

		// Token: 0x060005A0 RID: 1440 RVA: 0x00022CED File Offset: 0x00020EED
		public virtual void OnUnitRecruited(CharacterObject character, int amount)
		{
		}

		// Token: 0x060005A1 RID: 1441 RVA: 0x00022CEF File Offset: 0x00020EEF
		public virtual void OnPlayerBattleEnd(MapEvent mapEvent)
		{
		}

		// Token: 0x060005A2 RID: 1442 RVA: 0x00022CF1 File Offset: 0x00020EF1
		public virtual void OnMissionEnded(IMission mission)
		{
		}

		// Token: 0x060005A3 RID: 1443 RVA: 0x00022CF3 File Offset: 0x00020EF3
		public virtual void TickPartialHourlyAi(MobileParty party)
		{
		}

		// Token: 0x060005A4 RID: 1444 RVA: 0x00022CF5 File Offset: 0x00020EF5
		public virtual void QuarterDailyPartyTick(MobileParty party)
		{
		}

		// Token: 0x060005A5 RID: 1445 RVA: 0x00022CF7 File Offset: 0x00020EF7
		public virtual void AiHourlyTick(MobileParty party, PartyThinkParams partyThinkParams)
		{
		}

		// Token: 0x060005A6 RID: 1446 RVA: 0x00022CF9 File Offset: 0x00020EF9
		public virtual void HourlyTick()
		{
		}

		// Token: 0x060005A7 RID: 1447 RVA: 0x00022CFB File Offset: 0x00020EFB
		public virtual void QuarterHourlyTick()
		{
		}

		// Token: 0x060005A8 RID: 1448 RVA: 0x00022CFD File Offset: 0x00020EFD
		public virtual void HourlyTickParty(MobileParty mobileParty)
		{
		}

		// Token: 0x060005A9 RID: 1449 RVA: 0x00022CFF File Offset: 0x00020EFF
		public virtual void HourlyTickSettlement(Settlement settlement)
		{
		}

		// Token: 0x060005AA RID: 1450 RVA: 0x00022D01 File Offset: 0x00020F01
		public virtual void HourlyTickClan(Clan clan)
		{
		}

		// Token: 0x060005AB RID: 1451 RVA: 0x00022D03 File Offset: 0x00020F03
		public virtual void DailyTick()
		{
		}

		// Token: 0x060005AC RID: 1452 RVA: 0x00022D05 File Offset: 0x00020F05
		public virtual void DailyTickParty(MobileParty mobileParty)
		{
		}

		// Token: 0x060005AD RID: 1453 RVA: 0x00022D07 File Offset: 0x00020F07
		public virtual void DailyTickTown(Town town)
		{
		}

		// Token: 0x060005AE RID: 1454 RVA: 0x00022D09 File Offset: 0x00020F09
		public virtual void DailyTickSettlement(Settlement settlement)
		{
		}

		// Token: 0x060005AF RID: 1455 RVA: 0x00022D0B File Offset: 0x00020F0B
		public virtual void DailyTickClan(Clan clan)
		{
		}

		// Token: 0x060005B0 RID: 1456 RVA: 0x00022D0D File Offset: 0x00020F0D
		public virtual void OnPlayerBodyPropertiesChanged()
		{
		}

		// Token: 0x060005B1 RID: 1457 RVA: 0x00022D0F File Offset: 0x00020F0F
		public virtual void WeeklyTick()
		{
		}

		// Token: 0x060005B2 RID: 1458 RVA: 0x00022D11 File Offset: 0x00020F11
		public virtual void CollectAvailableTutorials(ref List<CampaignTutorial> tutorials)
		{
		}

		// Token: 0x060005B3 RID: 1459 RVA: 0x00022D13 File Offset: 0x00020F13
		public virtual void DailyTickHero(Hero hero)
		{
		}

		// Token: 0x060005B4 RID: 1460 RVA: 0x00022D15 File Offset: 0x00020F15
		public virtual void OnTutorialCompleted(string tutorial)
		{
		}

		// Token: 0x060005B5 RID: 1461 RVA: 0x00022D17 File Offset: 0x00020F17
		public virtual void OnBuildingLevelChanged(Town town, Building building, int levelChange)
		{
		}

		// Token: 0x060005B6 RID: 1462 RVA: 0x00022D19 File Offset: 0x00020F19
		public virtual void BeforeGameMenuOpened(MenuCallbackArgs args)
		{
		}

		// Token: 0x060005B7 RID: 1463 RVA: 0x00022D1B File Offset: 0x00020F1B
		public virtual void AfterGameMenuInitialized(MenuCallbackArgs args)
		{
		}

		// Token: 0x060005B8 RID: 1464 RVA: 0x00022D1D File Offset: 0x00020F1D
		public virtual void OnBarterablesRequested(BarterData args)
		{
		}

		// Token: 0x060005B9 RID: 1465 RVA: 0x00022D1F File Offset: 0x00020F1F
		public virtual void OnPartyVisibilityChanged(PartyBase party)
		{
		}

		// Token: 0x060005BA RID: 1466 RVA: 0x00022D21 File Offset: 0x00020F21
		public virtual void OnCompanionRemoved(Hero companion, RemoveCompanionAction.RemoveCompanionDetail detail)
		{
		}

		// Token: 0x060005BB RID: 1467 RVA: 0x00022D23 File Offset: 0x00020F23
		public virtual void TrackDetected(Track track)
		{
		}

		// Token: 0x060005BC RID: 1468 RVA: 0x00022D25 File Offset: 0x00020F25
		public virtual void TrackLost(Track track)
		{
		}

		// Token: 0x060005BD RID: 1469 RVA: 0x00022D27 File Offset: 0x00020F27
		public virtual void LocationCharactersAreReadyToSpawn(Dictionary<string, int> unusedUsablePointCount)
		{
		}

		// Token: 0x060005BE RID: 1470 RVA: 0x00022D29 File Offset: 0x00020F29
		public virtual void LocationCharactersSimulated()
		{
		}

		// Token: 0x060005BF RID: 1471 RVA: 0x00022D2B File Offset: 0x00020F2B
		public virtual void OnBeforePlayerAgentSpawn(ref MatrixFrame spawnFrame)
		{
		}

		// Token: 0x060005C0 RID: 1472 RVA: 0x00022D2D File Offset: 0x00020F2D
		public virtual void OnPlayerAgentSpawned()
		{
		}

		// Token: 0x060005C1 RID: 1473 RVA: 0x00022D2F File Offset: 0x00020F2F
		public virtual void OnPlayerUpgradedTroops(CharacterObject upgradeFromTroop, CharacterObject upgradeToTroop, int number)
		{
		}

		// Token: 0x060005C2 RID: 1474 RVA: 0x00022D31 File Offset: 0x00020F31
		public virtual void OnHeroCombatHit(CharacterObject attackerTroop, CharacterObject attackedTroop, PartyBase party, WeaponComponentData usedWeapon, bool isFatal, int xp)
		{
		}

		// Token: 0x060005C3 RID: 1475 RVA: 0x00022D33 File Offset: 0x00020F33
		public virtual void OnCharacterPortraitPopUpOpened(CharacterObject character)
		{
		}

		// Token: 0x060005C4 RID: 1476 RVA: 0x00022D35 File Offset: 0x00020F35
		public virtual void OnCharacterPortraitPopUpClosed()
		{
		}

		// Token: 0x060005C5 RID: 1477 RVA: 0x00022D37 File Offset: 0x00020F37
		public virtual void OnPlayerStartTalkFromMenu(Hero hero)
		{
		}

		// Token: 0x060005C6 RID: 1478 RVA: 0x00022D39 File Offset: 0x00020F39
		public virtual void OnGameMenuOptionSelected(GameMenu gameMenu, GameMenuOption gameMenuOption)
		{
		}

		// Token: 0x060005C7 RID: 1479 RVA: 0x00022D3B File Offset: 0x00020F3B
		public virtual void OnPlayerStartRecruitment(CharacterObject recruitTroopCharacter)
		{
		}

		// Token: 0x060005C8 RID: 1480 RVA: 0x00022D3D File Offset: 0x00020F3D
		public virtual void OnBeforePlayerCharacterChanged(Hero oldPlayer, Hero newPlayer)
		{
		}

		// Token: 0x060005C9 RID: 1481 RVA: 0x00022D3F File Offset: 0x00020F3F
		public virtual void OnPlayerCharacterChanged(Hero oldPlayer, Hero newPlayer, MobileParty newMainParty, bool isMainPartyChanged)
		{
		}

		// Token: 0x060005CA RID: 1482 RVA: 0x00022D41 File Offset: 0x00020F41
		public virtual void OnClanLeaderChanged(Hero oldLeader, Hero newLeader)
		{
		}

		// Token: 0x060005CB RID: 1483 RVA: 0x00022D43 File Offset: 0x00020F43
		public virtual void OnSiegeEventStarted(SiegeEvent siegeEvent)
		{
		}

		// Token: 0x060005CC RID: 1484 RVA: 0x00022D45 File Offset: 0x00020F45
		public virtual void OnPlayerSiegeStarted()
		{
		}

		// Token: 0x060005CD RID: 1485 RVA: 0x00022D47 File Offset: 0x00020F47
		public virtual void OnSiegeEventEnded(SiegeEvent siegeEvent)
		{
		}

		// Token: 0x060005CE RID: 1486 RVA: 0x00022D49 File Offset: 0x00020F49
		public virtual void OnSiegeAftermathApplied(MobileParty attackerParty, Settlement settlement, SiegeAftermathAction.SiegeAftermath aftermathType, Clan previousSettlementOwner, Dictionary<MobileParty, float> partyContributions)
		{
		}

		// Token: 0x060005CF RID: 1487 RVA: 0x00022D4B File Offset: 0x00020F4B
		public virtual void OnSiegeBombardmentHit(MobileParty besiegerParty, Settlement besiegedSettlement, BattleSideEnum side, SiegeEngineType weapon, SiegeBombardTargets target)
		{
		}

		// Token: 0x060005D0 RID: 1488 RVA: 0x00022D4D File Offset: 0x00020F4D
		public virtual void OnSiegeBombardmentWallHit(MobileParty besiegerParty, Settlement besiegedSettlement, BattleSideEnum side, SiegeEngineType weapon, bool isWallCracked)
		{
		}

		// Token: 0x060005D1 RID: 1489 RVA: 0x00022D4F File Offset: 0x00020F4F
		public virtual void OnSiegeEngineDestroyed(MobileParty besiegerParty, Settlement besiegedSettlement, BattleSideEnum side, SiegeEngineType destroyedEngine)
		{
		}

		// Token: 0x060005D2 RID: 1490 RVA: 0x00022D51 File Offset: 0x00020F51
		public virtual void OnTradeRumorIsTaken(List<TradeRumor> newRumors, Settlement sourceSettlement = null)
		{
		}

		// Token: 0x060005D3 RID: 1491 RVA: 0x00022D53 File Offset: 0x00020F53
		public virtual void OnCheckForIssue(Hero hero)
		{
		}

		// Token: 0x060005D4 RID: 1492 RVA: 0x00022D55 File Offset: 0x00020F55
		public virtual void OnIssueUpdated(IssueBase issue, IssueBase.IssueUpdateDetails details, Hero issueSolver)
		{
		}

		// Token: 0x060005D5 RID: 1493 RVA: 0x00022D57 File Offset: 0x00020F57
		public virtual void OnTroopsDeserted(MobileParty mobileParty, TroopRoster desertedTroops)
		{
		}

		// Token: 0x060005D6 RID: 1494 RVA: 0x00022D59 File Offset: 0x00020F59
		public virtual void OnTroopRecruited(Hero recruiterHero, Settlement recruitmentSettlement, Hero recruitmentSource, CharacterObject troop, int amount)
		{
		}

		// Token: 0x060005D7 RID: 1495 RVA: 0x00022D5B File Offset: 0x00020F5B
		public virtual void OnTroopGivenToSettlement(Hero giverHero, Settlement recipientSettlement, TroopRoster roster)
		{
		}

		// Token: 0x060005D8 RID: 1496 RVA: 0x00022D5D File Offset: 0x00020F5D
		public virtual void OnItemSold(PartyBase receiverParty, PartyBase payerParty, ItemRosterElement itemRosterElement, int number, Settlement currentSettlement)
		{
		}

		// Token: 0x060005D9 RID: 1497 RVA: 0x00022D5F File Offset: 0x00020F5F
		public virtual void OnCaravanTransactionCompleted(MobileParty caravanParty, Town town, List<ValueTuple<EquipmentElement, int>> itemRosterElements)
		{
		}

		// Token: 0x060005DA RID: 1498 RVA: 0x00022D61 File Offset: 0x00020F61
		public virtual void OnPrisonerSold(PartyBase sellerParty, PartyBase buyerParty, TroopRoster prisoners)
		{
		}

		// Token: 0x060005DB RID: 1499 RVA: 0x00022D63 File Offset: 0x00020F63
		public virtual void OnPartyDisbanded(MobileParty disbandParty, Settlement relatedSettlement)
		{
		}

		// Token: 0x060005DC RID: 1500 RVA: 0x00022D65 File Offset: 0x00020F65
		public virtual void OnPartyDisbandStarted(MobileParty disbandParty)
		{
		}

		// Token: 0x060005DD RID: 1501 RVA: 0x00022D67 File Offset: 0x00020F67
		public virtual void OnPartyDisbandCanceled(MobileParty disbandParty)
		{
		}

		// Token: 0x060005DE RID: 1502 RVA: 0x00022D69 File Offset: 0x00020F69
		public virtual void OnHideoutSpotted(PartyBase party, PartyBase hideoutParty)
		{
		}

		// Token: 0x060005DF RID: 1503 RVA: 0x00022D6B File Offset: 0x00020F6B
		public virtual void OnHideoutDeactivated(Settlement hideout)
		{
		}

		// Token: 0x060005E0 RID: 1504 RVA: 0x00022D6D File Offset: 0x00020F6D
		public virtual void OnHideoutBattleCompleted(BattleSideEnum winnerSide, HideoutEventComponent hideoutEventComponent, HideoutEventComponent.HideoutBattleEndState battleEndState)
		{
		}

		// Token: 0x060005E1 RID: 1505 RVA: 0x00022D6F File Offset: 0x00020F6F
		public virtual void OnPlayerInventoryExchange(List<ValueTuple<ItemRosterElement, int>> purchasedItems, List<ValueTuple<ItemRosterElement, int>> soldItems, bool isTrading)
		{
		}

		// Token: 0x060005E2 RID: 1506 RVA: 0x00022D71 File Offset: 0x00020F71
		public virtual void OnItemsDiscardedByPlayer(ItemRoster roster)
		{
		}

		// Token: 0x060005E3 RID: 1507 RVA: 0x00022D73 File Offset: 0x00020F73
		public virtual void OnPersuasionProgressCommitted(Tuple<PersuasionOptionArgs, PersuasionOptionResult> progress)
		{
		}

		// Token: 0x060005E4 RID: 1508 RVA: 0x00022D75 File Offset: 0x00020F75
		public virtual void OnHeroSharedFoodWithAnother(Hero supporterHero, Hero supportedHero, float influence)
		{
		}

		// Token: 0x060005E5 RID: 1509 RVA: 0x00022D77 File Offset: 0x00020F77
		public virtual void OnQuestCompleted(QuestBase quest, QuestBase.QuestCompleteDetails detail)
		{
		}

		// Token: 0x060005E6 RID: 1510 RVA: 0x00022D79 File Offset: 0x00020F79
		public virtual void OnQuestStarted(QuestBase quest)
		{
		}

		// Token: 0x060005E7 RID: 1511 RVA: 0x00022D7B File Offset: 0x00020F7B
		public virtual void OnItemProduced(ItemObject itemObject, Settlement settlement, int count)
		{
		}

		// Token: 0x060005E8 RID: 1512 RVA: 0x00022D7D File Offset: 0x00020F7D
		public virtual void OnItemConsumed(ItemObject itemObject, Settlement settlement, int count)
		{
		}

		// Token: 0x060005E9 RID: 1513 RVA: 0x00022D7F File Offset: 0x00020F7F
		public virtual void OnPartyConsumedFood(MobileParty party)
		{
		}

		// Token: 0x060005EA RID: 1514 RVA: 0x00022D81 File Offset: 0x00020F81
		public virtual void SiegeCompleted(Settlement siegeSettlement, MobileParty attackerParty, bool isWin, MapEvent.BattleTypes battleType)
		{
		}

		// Token: 0x060005EB RID: 1515 RVA: 0x00022D83 File Offset: 0x00020F83
		public virtual void AfterSiegeCompleted(Settlement siegeSettlement, MobileParty attackerParty, bool isWin, MapEvent.BattleTypes battleType)
		{
		}

		// Token: 0x060005EC RID: 1516 RVA: 0x00022D85 File Offset: 0x00020F85
		public virtual void SiegeEngineBuilt(SiegeEvent siegeEvent, BattleSideEnum side, SiegeEngineType siegeEngine)
		{
		}

		// Token: 0x060005ED RID: 1517 RVA: 0x00022D87 File Offset: 0x00020F87
		public virtual void RaidCompleted(BattleSideEnum winnerSide, RaidEventComponent raidEvent)
		{
		}

		// Token: 0x060005EE RID: 1518 RVA: 0x00022D89 File Offset: 0x00020F89
		public virtual void ForceSuppliesCompleted(BattleSideEnum winnerSide, ForceSuppliesEventComponent forceSuppliesEvent)
		{
		}

		// Token: 0x060005EF RID: 1519 RVA: 0x00022D8B File Offset: 0x00020F8B
		public virtual void ForceVolunteersCompleted(BattleSideEnum winnerSide, ForceVolunteersEventComponent forceVolunteersEvent)
		{
		}

		// Token: 0x060005F0 RID: 1520 RVA: 0x00022D8D File Offset: 0x00020F8D
		public virtual void OnBeforeMainCharacterDied(Hero victim, Hero killer, KillCharacterAction.KillCharacterActionDetail detail, bool showNotification = true)
		{
		}

		// Token: 0x060005F1 RID: 1521 RVA: 0x00022D8F File Offset: 0x00020F8F
		public virtual void OnGameOver()
		{
		}

		// Token: 0x060005F2 RID: 1522 RVA: 0x00022D91 File Offset: 0x00020F91
		public virtual void OnClanDestroyed(Clan destroyedClan)
		{
		}

		// Token: 0x060005F3 RID: 1523 RVA: 0x00022D93 File Offset: 0x00020F93
		public virtual void OnNewIssueCreated(IssueBase issue)
		{
		}

		// Token: 0x060005F4 RID: 1524 RVA: 0x00022D95 File Offset: 0x00020F95
		public virtual void OnIssueOwnerChanged(IssueBase issue, Hero oldOwner)
		{
		}

		// Token: 0x060005F5 RID: 1525 RVA: 0x00022D97 File Offset: 0x00020F97
		public virtual void OnNewItemCrafted(ItemObject itemObject)
		{
		}

		// Token: 0x060005F6 RID: 1526 RVA: 0x00022D99 File Offset: 0x00020F99
		public virtual void OnWorkshopInitialized(Workshop workshop)
		{
		}

		// Token: 0x060005F7 RID: 1527 RVA: 0x00022D9B File Offset: 0x00020F9B
		public virtual void OnWorkshopOwnerChanged(Workshop workshop, Hero oldOwner)
		{
		}

		// Token: 0x060005F8 RID: 1528 RVA: 0x00022D9D File Offset: 0x00020F9D
		public virtual void OnWorkshopTypeChanged(Workshop workshop)
		{
		}

		// Token: 0x060005F9 RID: 1529 RVA: 0x00022D9F File Offset: 0x00020F9F
		public virtual void CraftingPartUnlocked(CraftingPiece craftingPiece)
		{
		}

		// Token: 0x060005FA RID: 1530 RVA: 0x00022DA1 File Offset: 0x00020FA1
		public virtual void OnNewItemCrafted(ItemObject itemObject, ItemModifier overriddenItemModifier, bool isCraftingOrderItem)
		{
		}

		// Token: 0x060005FB RID: 1531 RVA: 0x00022DA3 File Offset: 0x00020FA3
		public virtual void OnEquipmentSmeltedByHero(Hero hero, EquipmentElement equipmentElement)
		{
		}

		// Token: 0x060005FC RID: 1532 RVA: 0x00022DA5 File Offset: 0x00020FA5
		public virtual void OnBeforeSave()
		{
		}

		// Token: 0x060005FD RID: 1533 RVA: 0x00022DA7 File Offset: 0x00020FA7
		public virtual void OnMainPartyPrisonerRecruited(FlattenedTroopRoster roster)
		{
		}

		// Token: 0x060005FE RID: 1534 RVA: 0x00022DA9 File Offset: 0x00020FA9
		public virtual void OnPrisonerTaken(FlattenedTroopRoster roster)
		{
		}

		// Token: 0x060005FF RID: 1535 RVA: 0x00022DAB File Offset: 0x00020FAB
		public virtual void OnPrisonerDonatedToSettlement(MobileParty donatingParty, FlattenedTroopRoster donatedPrisoners, Settlement donatedSettlement)
		{
		}

		// Token: 0x06000600 RID: 1536 RVA: 0x00022DAD File Offset: 0x00020FAD
		public virtual void CanMoveToSettlement(Hero hero, ref bool result)
		{
		}

		// Token: 0x06000601 RID: 1537 RVA: 0x00022DAF File Offset: 0x00020FAF
		public virtual void OnHeroChangedClan(Hero hero, Clan oldClan)
		{
		}

		// Token: 0x06000602 RID: 1538 RVA: 0x00022DB1 File Offset: 0x00020FB1
		public virtual void CanHeroDie(Hero hero, KillCharacterAction.KillCharacterActionDetail causeOfDeath, ref bool result)
		{
		}

		// Token: 0x06000603 RID: 1539 RVA: 0x00022DB3 File Offset: 0x00020FB3
		public virtual void CanHeroBeReleased(Hero prisoner, ref bool result)
		{
		}

		// Token: 0x06000604 RID: 1540 RVA: 0x00022DB5 File Offset: 0x00020FB5
		public virtual void CanPlayerMeetWithHeroAfterConversation(Hero hero, ref bool result)
		{
		}

		// Token: 0x06000605 RID: 1541 RVA: 0x00022DB7 File Offset: 0x00020FB7
		public virtual void CanHeroBecomePrisoner(Hero hero, ref bool result)
		{
		}

		// Token: 0x06000606 RID: 1542 RVA: 0x00022DB9 File Offset: 0x00020FB9
		public virtual void CanBeGovernorOrHavePartyRole(Hero hero, ref bool result)
		{
		}

		// Token: 0x06000607 RID: 1543 RVA: 0x00022DBB File Offset: 0x00020FBB
		public virtual void OnSaveOver(bool isSuccessful, string saveName)
		{
		}

		// Token: 0x06000608 RID: 1544 RVA: 0x00022DBD File Offset: 0x00020FBD
		public virtual void CollectMetadataEntries(List<KeyValuePair<string, string>> pairs)
		{
		}

		// Token: 0x06000609 RID: 1545 RVA: 0x00022DBF File Offset: 0x00020FBF
		public virtual void OnSaveStarted()
		{
		}

		// Token: 0x0600060A RID: 1546 RVA: 0x00022DC1 File Offset: 0x00020FC1
		public virtual void CanHeroMarry(Hero hero, ref bool result)
		{
		}

		// Token: 0x0600060B RID: 1547 RVA: 0x00022DC3 File Offset: 0x00020FC3
		public virtual void OnHeroTeleportationRequested(Hero hero, Settlement targetSettlement, MobileParty targetParty, TeleportHeroAction.TeleportationDetail detail)
		{
		}

		// Token: 0x0600060C RID: 1548 RVA: 0x00022DC5 File Offset: 0x00020FC5
		public virtual void OnPartyLeaderChangeOfferCanceled(MobileParty party)
		{
		}

		// Token: 0x0600060D RID: 1549 RVA: 0x00022DC7 File Offset: 0x00020FC7
		public virtual void OnPartyLeaderChanged(MobileParty mobileParty, Hero oldLeader)
		{
		}

		// Token: 0x0600060E RID: 1550 RVA: 0x00022DC9 File Offset: 0x00020FC9
		public virtual void OnClanInfluenceChanged(Clan clan, float change)
		{
		}

		// Token: 0x0600060F RID: 1551 RVA: 0x00022DCB File Offset: 0x00020FCB
		public virtual void OnPlayerPartyKnockedOrKilledTroop(CharacterObject strikedTroop)
		{
		}

		// Token: 0x06000610 RID: 1552 RVA: 0x00022DCD File Offset: 0x00020FCD
		public virtual void OnPlayerEarnedGoldFromAsset(DefaultClanFinanceModel.AssetIncomeType incomeType, int incomeAmount)
		{
		}

		// Token: 0x06000611 RID: 1553 RVA: 0x00022DCF File Offset: 0x00020FCF
		public virtual void OnClanEarnedGoldFromTribute(Clan receiverClan, IFaction payingFaction)
		{
		}

		// Token: 0x06000612 RID: 1554 RVA: 0x00022DD1 File Offset: 0x00020FD1
		public virtual void OnCollectLootItems(PartyBase winnerParty, ItemRoster gainedLoots)
		{
		}

		// Token: 0x06000613 RID: 1555 RVA: 0x00022DD3 File Offset: 0x00020FD3
		public virtual void OnLootDistributedToParty(PartyBase winnerParty, PartyBase defeatedParty, ItemRoster lootedItems)
		{
		}

		// Token: 0x06000614 RID: 1556 RVA: 0x00022DD5 File Offset: 0x00020FD5
		public virtual void OnPlayerJoinedTournament(Town town, bool isParticipant)
		{
		}

		// Token: 0x06000615 RID: 1557 RVA: 0x00022DD7 File Offset: 0x00020FD7
		public virtual void OnConfigChanged()
		{
		}

		// Token: 0x06000616 RID: 1558 RVA: 0x00022DD9 File Offset: 0x00020FD9
		public virtual void OnMobilePartyRaftStateChanged(MobileParty mobileParty)
		{
		}

		// Token: 0x06000617 RID: 1559 RVA: 0x00022DDB File Offset: 0x00020FDB
		public virtual void OnCharacterCreationInitialized(CharacterCreationManager characterCreationManager)
		{
		}

		// Token: 0x06000618 RID: 1560 RVA: 0x00022DDD File Offset: 0x00020FDD
		public virtual void OnShipDestroyed(PartyBase owner, Ship ship, DestroyShipAction.ShipDestroyDetail detail)
		{
		}

		// Token: 0x06000619 RID: 1561 RVA: 0x00022DDF File Offset: 0x00020FDF
		public virtual void OnShipOwnerChanged(Ship ship, PartyBase oldOwner, ChangeShipOwnerAction.ShipOwnerChangeDetail shipOwnerChangeDetail)
		{
		}

		// Token: 0x0600061A RID: 1562 RVA: 0x00022DE1 File Offset: 0x00020FE1
		public virtual void CanHaveUnlockedUpgradePiece(Ship ship, ChangeShipOwnerAction.ShipOwnerChangeDetail detail, ref bool canHaveUpgradePiece)
		{
		}

		// Token: 0x0600061B RID: 1563 RVA: 0x00022DE3 File Offset: 0x00020FE3
		public virtual void OnFigureheadUnlocked(Figurehead figurehead)
		{
		}

		// Token: 0x0600061C RID: 1564 RVA: 0x00022DE5 File Offset: 0x00020FE5
		public virtual void OnShipRepaired(Ship ship, Settlement repairPort)
		{
		}

		// Token: 0x0600061D RID: 1565 RVA: 0x00022DE7 File Offset: 0x00020FE7
		public virtual void OnPartyLeftArmy(MobileParty party, Army army)
		{
		}

		// Token: 0x0600061E RID: 1566 RVA: 0x00022DE9 File Offset: 0x00020FE9
		public virtual void OnIncidentResolved(Incident incident)
		{
		}

		// Token: 0x0600061F RID: 1567 RVA: 0x00022DEB File Offset: 0x00020FEB
		public virtual void OnPartyAddedToMapEvent(PartyBase partyBase)
		{
		}

		// Token: 0x06000620 RID: 1568 RVA: 0x00022DED File Offset: 0x00020FED
		public virtual void OnMobilePartyNavigationStateChanged(MobileParty mobileParty)
		{
		}

		// Token: 0x06000621 RID: 1569 RVA: 0x00022DEF File Offset: 0x00020FEF
		public virtual void OnMobilePartyJoinedToSiegeEvent(MobileParty mobileParty)
		{
		}

		// Token: 0x06000622 RID: 1570 RVA: 0x00022DF1 File Offset: 0x00020FF1
		public virtual void OnMobilePartyLeftSiegeEvent(MobileParty mobileParty)
		{
		}

		// Token: 0x06000623 RID: 1571 RVA: 0x00022DF3 File Offset: 0x00020FF3
		public virtual void OnBlockadeActivated(SiegeEvent siegeEvent)
		{
		}

		// Token: 0x06000624 RID: 1572 RVA: 0x00022DF5 File Offset: 0x00020FF5
		public virtual void OnBlockadeDeactivated(SiegeEvent siegeEvent)
		{
		}

		// Token: 0x06000625 RID: 1573 RVA: 0x00022DF7 File Offset: 0x00020FF7
		public virtual void OnShipCreated(Ship ship, Settlement createdSettlement)
		{
		}

		// Token: 0x06000626 RID: 1574 RVA: 0x00022DF9 File Offset: 0x00020FF9
		public virtual void OnMercenaryServiceStarted(Clan mercenaryClan, StartMercenaryServiceAction.StartMercenaryServiceActionDetails details)
		{
		}

		// Token: 0x06000627 RID: 1575 RVA: 0x00022DFB File Offset: 0x00020FFB
		public virtual void OnMercenaryServiceEnded(Clan mercenaryClan, EndMercenaryServiceAction.EndMercenaryServiceActionDetails details)
		{
		}

		// Token: 0x06000628 RID: 1576 RVA: 0x00022DFD File Offset: 0x00020FFD
		public virtual void OnAllianceStarted(Kingdom kingdom1, Kingdom kingdom2)
		{
		}

		// Token: 0x06000629 RID: 1577 RVA: 0x00022DFF File Offset: 0x00020FFF
		public virtual void OnAllianceEnded(Kingdom kingdom1, Kingdom kingdom2)
		{
		}

		// Token: 0x0600062A RID: 1578 RVA: 0x00022E01 File Offset: 0x00021001
		public virtual void OnCallToWarAgreementStarted(Kingdom callingKingdom, Kingdom calledKingdom, Kingdom kingdomToCallToWarAgainst)
		{
		}

		// Token: 0x0600062B RID: 1579 RVA: 0x00022E03 File Offset: 0x00021003
		public virtual void OnCallToWarAgreementEnded(Kingdom callingKingdom, Kingdom calledKingdom, Kingdom kingdomToCallToWarAgainst)
		{
		}

		// Token: 0x0600062C RID: 1580 RVA: 0x00022E05 File Offset: 0x00021005
		public virtual void OnPartyEncounter(PartyBase attacker, PartyBase defender)
		{
		}

		// Token: 0x0600062D RID: 1581 RVA: 0x00022E07 File Offset: 0x00021007
		public virtual void OnBloodFeudStateChanged(Clan clan, Hero executedHero, ChangeBloodFeudStateAction.ChangeBloodFeudActionDetail detail)
		{
		}

		// Token: 0x0600062E RID: 1582 RVA: 0x00022E09 File Offset: 0x00021009
		public virtual void OnDeathMarkAdded(Hero hero, Hero killerHero)
		{
		}

		// Token: 0x0600062F RID: 1583 RVA: 0x00022E0B File Offset: 0x0002100B
		public virtual void CanHeroLeadParty(Hero hero, ref bool result)
		{
		}

		// Token: 0x06000630 RID: 1584 RVA: 0x00022E0D File Offset: 0x0002100D
		public virtual void OnCraftingOrderCompleted(Town town, CraftingOrder craftingOrder, ItemObject craftedItem, Hero completerHero)
		{
		}

		// Token: 0x06000631 RID: 1585 RVA: 0x00022E0F File Offset: 0x0002100F
		public virtual void OnItemsRefined(Hero hero, Crafting.RefiningFormula refineFormula)
		{
		}

		// Token: 0x06000632 RID: 1586 RVA: 0x00022E11 File Offset: 0x00021011
		public virtual void OnMapEventContinuityNeedsUpdate(IFaction faction)
		{
		}

		// Token: 0x06000633 RID: 1587 RVA: 0x00022E13 File Offset: 0x00021013
		public virtual void OnHeirSelectionOver(Hero selectedHeir)
		{
		}

		// Token: 0x06000634 RID: 1588 RVA: 0x00022E15 File Offset: 0x00021015
		public virtual void OnHeirSelectionRequested(Dictionary<Hero, int> heirApparents)
		{
		}

		// Token: 0x06000635 RID: 1589 RVA: 0x00022E17 File Offset: 0x00021017
		public virtual void OnMainPartyStarving()
		{
		}

		// Token: 0x06000636 RID: 1590 RVA: 0x00022E19 File Offset: 0x00021019
		public virtual void OnHeroGetsBusy(Hero hero, HeroGetsBusyReasons heroGetsBusyReason)
		{
		}

		// Token: 0x06000637 RID: 1591 RVA: 0x00022E1B File Offset: 0x0002101B
		public virtual void CanHeroEquipmentBeChanged(Hero hero, ref bool result)
		{
		}

		// Token: 0x06000638 RID: 1592 RVA: 0x00022E1D File Offset: 0x0002101D
		public virtual void CanHaveCampaignIssues(Hero hero, ref bool result)
		{
		}

		// Token: 0x06000639 RID: 1593 RVA: 0x00022E1F File Offset: 0x0002101F
		public virtual void IsSettlementBusy(Settlement settlement, object asker, ref int flags)
		{
		}

		// Token: 0x0600063A RID: 1594 RVA: 0x00022E21 File Offset: 0x00021021
		public virtual void OnHeroUnregistered(Hero hero)
		{
		}
	}
}
