using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Helpers;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.AdvancedStartOptions;
using TaleWorlds.CampaignSystem.BarterSystem;
using TaleWorlds.CampaignSystem.BattleWreckages;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.Encyclopedia;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Handlers;
using TaleWorlds.CampaignSystem.Incidents;
using TaleWorlds.CampaignSystem.Issues;
using TaleWorlds.CampaignSystem.LogEntries;
using TaleWorlds.CampaignSystem.Map;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Buildings;
using TaleWorlds.CampaignSystem.Settlements.Locations;
using TaleWorlds.CampaignSystem.Settlements.Workshops;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.CampaignSystem.TournamentGames;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ModuleManager;
using TaleWorlds.ObjectSystem;
using TaleWorlds.SaveSystem;
using TaleWorlds.SaveSystem.Load;

namespace TaleWorlds.CampaignSystem
{
	// Token: 0x02000033 RID: 51
	public class Campaign : GameType
	{
		// Token: 0x1700001F RID: 31
		// (get) Token: 0x06000207 RID: 519 RVA: 0x00014E09 File Offset: 0x00013009
		// (set) Token: 0x06000208 RID: 520 RVA: 0x00014E10 File Offset: 0x00013010
		public static float MapDiagonal { get; private set; }

		// Token: 0x17000020 RID: 32
		// (get) Token: 0x06000209 RID: 521 RVA: 0x00014E18 File Offset: 0x00013018
		// (set) Token: 0x0600020A RID: 522 RVA: 0x00014E1F File Offset: 0x0001301F
		public static float MapDiagonalSquared { get; private set; }

		// Token: 0x17000021 RID: 33
		// (get) Token: 0x0600020B RID: 523 RVA: 0x00014E27 File Offset: 0x00013027
		// (set) Token: 0x0600020C RID: 524 RVA: 0x00014E2E File Offset: 0x0001302E
		public static Vec2 MapMinimumPosition { get; private set; }

		// Token: 0x17000022 RID: 34
		// (get) Token: 0x0600020D RID: 525 RVA: 0x00014E36 File Offset: 0x00013036
		// (set) Token: 0x0600020E RID: 526 RVA: 0x00014E3D File Offset: 0x0001303D
		public static Vec2 MapMaximumPosition { get; private set; }

		// Token: 0x17000023 RID: 35
		// (get) Token: 0x0600020F RID: 527 RVA: 0x00014E45 File Offset: 0x00013045
		// (set) Token: 0x06000210 RID: 528 RVA: 0x00014E4C File Offset: 0x0001304C
		public static float MapMaximumHeight { get; private set; }

		// Token: 0x06000211 RID: 529 RVA: 0x00014E54 File Offset: 0x00013054
		public float GetAverageDistanceBetweenClosestTwoTownsWithNavigationType(MobileParty.NavigationType navigationType)
		{
			return this._averageDistanceBetweenClosestTwoTowns[navigationType];
		}

		// Token: 0x17000024 RID: 36
		// (get) Token: 0x06000212 RID: 530 RVA: 0x00014E62 File Offset: 0x00013062
		// (set) Token: 0x06000213 RID: 531 RVA: 0x00014E6A File Offset: 0x0001306A
		[CachedData]
		public float AverageWage { get; private set; }

		// Token: 0x17000025 RID: 37
		// (get) Token: 0x06000214 RID: 532 RVA: 0x00014E73 File Offset: 0x00013073
		public string NewGameVersion
		{
			get
			{
				return this._newGameVersion;
			}
		}

		// Token: 0x17000026 RID: 38
		// (get) Token: 0x06000215 RID: 533 RVA: 0x00014E7B File Offset: 0x0001307B
		public MBReadOnlyList<string> PreviouslyUsedModules
		{
			get
			{
				return this._previouslyUsedModules;
			}
		}

		// Token: 0x17000027 RID: 39
		// (get) Token: 0x06000216 RID: 534 RVA: 0x00014E83 File Offset: 0x00013083
		public MBReadOnlyList<string> UsedGameVersions
		{
			get
			{
				return this._usedGameVersions;
			}
		}

		// Token: 0x17000028 RID: 40
		// (get) Token: 0x06000217 RID: 535 RVA: 0x00014E8B File Offset: 0x0001308B
		// (set) Token: 0x06000218 RID: 536 RVA: 0x00014E93 File Offset: 0x00013093
		[SaveableProperty(83)]
		public bool EnabledCheatsBefore { get; set; }

		// Token: 0x17000029 RID: 41
		// (get) Token: 0x06000219 RID: 537 RVA: 0x00014E9C File Offset: 0x0001309C
		// (set) Token: 0x0600021A RID: 538 RVA: 0x00014EA4 File Offset: 0x000130A4
		[SaveableProperty(82)]
		public string PlatformID { get; private set; }

		// Token: 0x1700002A RID: 42
		// (get) Token: 0x0600021B RID: 539 RVA: 0x00014EAD File Offset: 0x000130AD
		// (set) Token: 0x0600021C RID: 540 RVA: 0x00014EB5 File Offset: 0x000130B5
		internal CampaignEventDispatcher CampaignEventDispatcher { get; private set; }

		// Token: 0x1700002B RID: 43
		// (get) Token: 0x0600021D RID: 541 RVA: 0x00014EBE File Offset: 0x000130BE
		// (set) Token: 0x0600021E RID: 542 RVA: 0x00014EC6 File Offset: 0x000130C6
		[SaveableProperty(80)]
		public string UniqueGameId { get; private set; }

		// Token: 0x1700002C RID: 44
		// (get) Token: 0x0600021F RID: 543 RVA: 0x00014ECF File Offset: 0x000130CF
		// (set) Token: 0x06000220 RID: 544 RVA: 0x00014ED7 File Offset: 0x000130D7
		public SaveHandler SaveHandler { get; private set; }

		// Token: 0x1700002D RID: 45
		// (get) Token: 0x06000221 RID: 545 RVA: 0x00014EE0 File Offset: 0x000130E0
		public override bool SupportsSaving
		{
			get
			{
				return this.GameMode == CampaignGameMode.Campaign;
			}
		}

		// Token: 0x1700002E RID: 46
		// (get) Token: 0x06000222 RID: 546 RVA: 0x00014EEB File Offset: 0x000130EB
		// (set) Token: 0x06000223 RID: 547 RVA: 0x00014EF3 File Offset: 0x000130F3
		[SaveableProperty(211)]
		public CampaignObjectManager CampaignObjectManager { get; private set; }

		// Token: 0x1700002F RID: 47
		// (get) Token: 0x06000224 RID: 548 RVA: 0x00014EFC File Offset: 0x000130FC
		public AdvancedStartOptionsData AdvancedStartData
		{
			get
			{
				CampaignOptions options = this.Options;
				if (options == null)
				{
					return null;
				}
				return options.AdvancedStartOptionsData;
			}
		}

		// Token: 0x17000030 RID: 48
		// (get) Token: 0x06000225 RID: 549 RVA: 0x00014F0F File Offset: 0x0001310F
		public override bool IsDevelopment
		{
			get
			{
				return this.GameMode == CampaignGameMode.Tutorial;
			}
		}

		// Token: 0x17000031 RID: 49
		// (get) Token: 0x06000226 RID: 550 RVA: 0x00014F1A File Offset: 0x0001311A
		// (set) Token: 0x06000227 RID: 551 RVA: 0x00014F22 File Offset: 0x00013122
		[SaveableProperty(3)]
		public bool IsCraftingEnabled { get; set; } = true;

		// Token: 0x17000032 RID: 50
		// (get) Token: 0x06000228 RID: 552 RVA: 0x00014F2B File Offset: 0x0001312B
		// (set) Token: 0x06000229 RID: 553 RVA: 0x00014F33 File Offset: 0x00013133
		[SaveableProperty(4)]
		public bool IsBannerEditorEnabled { get; set; } = true;

		// Token: 0x17000033 RID: 51
		// (get) Token: 0x0600022A RID: 554 RVA: 0x00014F3C File Offset: 0x0001313C
		// (set) Token: 0x0600022B RID: 555 RVA: 0x00014F44 File Offset: 0x00013144
		[SaveableProperty(5)]
		public bool IsFaceGenEnabled { get; set; } = true;

		// Token: 0x17000034 RID: 52
		// (get) Token: 0x0600022C RID: 556 RVA: 0x00014F4D File Offset: 0x0001314D
		public ICampaignBehaviorManager CampaignBehaviorManager
		{
			get
			{
				return this._campaignBehaviorManager;
			}
		}

		// Token: 0x17000035 RID: 53
		// (get) Token: 0x0600022D RID: 557 RVA: 0x00014F55 File Offset: 0x00013155
		// (set) Token: 0x0600022E RID: 558 RVA: 0x00014F5D File Offset: 0x0001315D
		[SaveableProperty(8)]
		public QuestManager QuestManager { get; private set; }

		// Token: 0x17000036 RID: 54
		// (get) Token: 0x0600022F RID: 559 RVA: 0x00014F66 File Offset: 0x00013166
		// (set) Token: 0x06000230 RID: 560 RVA: 0x00014F6E File Offset: 0x0001316E
		[SaveableProperty(9)]
		public IssueManager IssueManager { get; private set; }

		// Token: 0x17000037 RID: 55
		// (get) Token: 0x06000231 RID: 561 RVA: 0x00014F77 File Offset: 0x00013177
		// (set) Token: 0x06000232 RID: 562 RVA: 0x00014F7F File Offset: 0x0001317F
		[SaveableProperty(345)]
		public IncidentManager IncidentManager { get; private set; }

		// Token: 0x17000038 RID: 56
		// (get) Token: 0x06000233 RID: 563 RVA: 0x00014F88 File Offset: 0x00013188
		// (set) Token: 0x06000234 RID: 564 RVA: 0x00014F90 File Offset: 0x00013190
		[SaveableProperty(11)]
		public FactionManager FactionManager { get; private set; }

		// Token: 0x17000039 RID: 57
		// (get) Token: 0x06000235 RID: 565 RVA: 0x00014F99 File Offset: 0x00013199
		// (set) Token: 0x06000236 RID: 566 RVA: 0x00014FA1 File Offset: 0x000131A1
		[SaveableProperty(12)]
		public CharacterRelationManager CharacterRelationManager { get; private set; }

		// Token: 0x1700003A RID: 58
		// (get) Token: 0x06000237 RID: 567 RVA: 0x00014FAA File Offset: 0x000131AA
		// (set) Token: 0x06000238 RID: 568 RVA: 0x00014FB2 File Offset: 0x000131B2
		[SaveableProperty(14)]
		public Romance Romance { get; private set; }

		// Token: 0x1700003B RID: 59
		// (get) Token: 0x06000239 RID: 569 RVA: 0x00014FBB File Offset: 0x000131BB
		// (set) Token: 0x0600023A RID: 570 RVA: 0x00014FC3 File Offset: 0x000131C3
		[SaveableProperty(16)]
		public PlayerCaptivity PlayerCaptivity { get; private set; }

		// Token: 0x1700003C RID: 60
		// (get) Token: 0x0600023B RID: 571 RVA: 0x00014FCC File Offset: 0x000131CC
		// (set) Token: 0x0600023C RID: 572 RVA: 0x00014FD4 File Offset: 0x000131D4
		[SaveableProperty(17)]
		internal Clan PlayerDefaultFaction { get; set; }

		// Token: 0x1700003D RID: 61
		// (get) Token: 0x0600023D RID: 573 RVA: 0x00014FDD File Offset: 0x000131DD
		// (set) Token: 0x0600023E RID: 574 RVA: 0x00014FE5 File Offset: 0x000131E5
		public CampaignMission.ICampaignMissionManager CampaignMissionManager { get; set; }

		// Token: 0x1700003E RID: 62
		// (get) Token: 0x0600023F RID: 575 RVA: 0x00014FEE File Offset: 0x000131EE
		// (set) Token: 0x06000240 RID: 576 RVA: 0x00014FF6 File Offset: 0x000131F6
		public ISkillLevelingManager SkillLevelingManager { get; set; }

		// Token: 0x1700003F RID: 63
		// (get) Token: 0x06000241 RID: 577 RVA: 0x00014FFF File Offset: 0x000131FF
		// (set) Token: 0x06000242 RID: 578 RVA: 0x00015007 File Offset: 0x00013207
		public IMapSceneCreator MapSceneCreator { get; set; }

		// Token: 0x17000040 RID: 64
		// (get) Token: 0x06000243 RID: 579 RVA: 0x00015010 File Offset: 0x00013210
		public override bool IsInventoryAccessibleAtMission
		{
			get
			{
				return this.GameMode == CampaignGameMode.Tutorial;
			}
		}

		// Token: 0x17000041 RID: 65
		// (get) Token: 0x06000244 RID: 580 RVA: 0x0001501B File Offset: 0x0001321B
		// (set) Token: 0x06000245 RID: 581 RVA: 0x00015023 File Offset: 0x00013223
		public GameMenuCallbackManager GameMenuCallbackManager { get; private set; }

		// Token: 0x17000042 RID: 66
		// (get) Token: 0x06000246 RID: 582 RVA: 0x0001502C File Offset: 0x0001322C
		// (set) Token: 0x06000247 RID: 583 RVA: 0x00015034 File Offset: 0x00013234
		public VisualCreator VisualCreator { get; set; }

		// Token: 0x17000043 RID: 67
		// (get) Token: 0x06000248 RID: 584 RVA: 0x0001503D File Offset: 0x0001323D
		// (set) Token: 0x06000249 RID: 585 RVA: 0x00015045 File Offset: 0x00013245
		[SaveableProperty(28)]
		public MapStateData MapStateData { get; private set; }

		// Token: 0x17000044 RID: 68
		// (get) Token: 0x0600024A RID: 586 RVA: 0x0001504E File Offset: 0x0001324E
		// (set) Token: 0x0600024B RID: 587 RVA: 0x00015056 File Offset: 0x00013256
		public DefaultPerks DefaultPerks { get; private set; }

		// Token: 0x17000045 RID: 69
		// (get) Token: 0x0600024C RID: 588 RVA: 0x0001505F File Offset: 0x0001325F
		// (set) Token: 0x0600024D RID: 589 RVA: 0x00015067 File Offset: 0x00013267
		public DefaultTraits DefaultTraits { get; private set; }

		// Token: 0x17000046 RID: 70
		// (get) Token: 0x0600024E RID: 590 RVA: 0x00015070 File Offset: 0x00013270
		// (set) Token: 0x0600024F RID: 591 RVA: 0x00015078 File Offset: 0x00013278
		public DefaultPolicies DefaultPolicies { get; private set; }

		// Token: 0x17000047 RID: 71
		// (get) Token: 0x06000250 RID: 592 RVA: 0x00015081 File Offset: 0x00013281
		// (set) Token: 0x06000251 RID: 593 RVA: 0x00015089 File Offset: 0x00013289
		public DefaultBuildingTypes DefaultBuildingTypes { get; private set; }

		// Token: 0x17000048 RID: 72
		// (get) Token: 0x06000252 RID: 594 RVA: 0x00015092 File Offset: 0x00013292
		// (set) Token: 0x06000253 RID: 595 RVA: 0x0001509A File Offset: 0x0001329A
		public DefaultIssueEffects DefaultIssueEffects { get; private set; }

		// Token: 0x17000049 RID: 73
		// (get) Token: 0x06000254 RID: 596 RVA: 0x000150A3 File Offset: 0x000132A3
		// (set) Token: 0x06000255 RID: 597 RVA: 0x000150AB File Offset: 0x000132AB
		public DefaultItems DefaultItems { get; private set; }

		// Token: 0x1700004A RID: 74
		// (get) Token: 0x06000256 RID: 598 RVA: 0x000150B4 File Offset: 0x000132B4
		// (set) Token: 0x06000257 RID: 599 RVA: 0x000150BC File Offset: 0x000132BC
		public DefaultFigureheads DefaultFigureheads { get; private set; }

		// Token: 0x1700004B RID: 75
		// (get) Token: 0x06000258 RID: 600 RVA: 0x000150C5 File Offset: 0x000132C5
		// (set) Token: 0x06000259 RID: 601 RVA: 0x000150CD File Offset: 0x000132CD
		public DefaultSiegeStrategies DefaultSiegeStrategies { get; private set; }

		// Token: 0x1700004C RID: 76
		// (get) Token: 0x0600025A RID: 602 RVA: 0x000150D6 File Offset: 0x000132D6
		// (set) Token: 0x0600025B RID: 603 RVA: 0x000150DE File Offset: 0x000132DE
		internal MBReadOnlyList<PerkObject> AllPerks { get; private set; }

		// Token: 0x1700004D RID: 77
		// (get) Token: 0x0600025C RID: 604 RVA: 0x000150E7 File Offset: 0x000132E7
		// (set) Token: 0x0600025D RID: 605 RVA: 0x000150EF File Offset: 0x000132EF
		public DefaultSkillEffects DefaultSkillEffects { get; private set; }

		// Token: 0x1700004E RID: 78
		// (get) Token: 0x0600025E RID: 606 RVA: 0x000150F8 File Offset: 0x000132F8
		// (set) Token: 0x0600025F RID: 607 RVA: 0x00015100 File Offset: 0x00013300
		public DefaultVillageTypes DefaultVillageTypes { get; private set; }

		// Token: 0x1700004F RID: 79
		// (get) Token: 0x06000260 RID: 608 RVA: 0x00015109 File Offset: 0x00013309
		// (set) Token: 0x06000261 RID: 609 RVA: 0x00015111 File Offset: 0x00013311
		internal MBReadOnlyList<TraitObject> AllTraits { get; private set; }

		// Token: 0x17000050 RID: 80
		// (get) Token: 0x06000262 RID: 610 RVA: 0x0001511A File Offset: 0x0001331A
		// (set) Token: 0x06000263 RID: 611 RVA: 0x00015122 File Offset: 0x00013322
		internal MBReadOnlyList<MBEquipmentRoster> AllEquipmentRosters { get; private set; }

		// Token: 0x17000051 RID: 81
		// (get) Token: 0x06000264 RID: 612 RVA: 0x0001512B File Offset: 0x0001332B
		// (set) Token: 0x06000265 RID: 613 RVA: 0x00015133 File Offset: 0x00013333
		public DefaultCulturalFeats DefaultFeats { get; private set; }

		// Token: 0x17000052 RID: 82
		// (get) Token: 0x06000266 RID: 614 RVA: 0x0001513C File Offset: 0x0001333C
		// (set) Token: 0x06000267 RID: 615 RVA: 0x00015144 File Offset: 0x00013344
		public DefaultPersonalityTraitEffects DefaultPersonalityTraitEffects { get; private set; }

		// Token: 0x17000053 RID: 83
		// (get) Token: 0x06000268 RID: 616 RVA: 0x0001514D File Offset: 0x0001334D
		// (set) Token: 0x06000269 RID: 617 RVA: 0x00015155 File Offset: 0x00013355
		internal MBReadOnlyList<PolicyObject> AllPolicies { get; private set; }

		// Token: 0x17000054 RID: 84
		// (get) Token: 0x0600026A RID: 618 RVA: 0x0001515E File Offset: 0x0001335E
		// (set) Token: 0x0600026B RID: 619 RVA: 0x00015166 File Offset: 0x00013366
		internal MBReadOnlyList<BuildingType> AllBuildingTypes { get; private set; }

		// Token: 0x17000055 RID: 85
		// (get) Token: 0x0600026C RID: 620 RVA: 0x0001516F File Offset: 0x0001336F
		// (set) Token: 0x0600026D RID: 621 RVA: 0x00015177 File Offset: 0x00013377
		internal MBReadOnlyList<IssueEffect> AllIssueEffects { get; private set; }

		// Token: 0x17000056 RID: 86
		// (get) Token: 0x0600026E RID: 622 RVA: 0x00015180 File Offset: 0x00013380
		// (set) Token: 0x0600026F RID: 623 RVA: 0x00015188 File Offset: 0x00013388
		internal MBReadOnlyList<SiegeStrategy> AllSiegeStrategies { get; private set; }

		// Token: 0x17000057 RID: 87
		// (get) Token: 0x06000270 RID: 624 RVA: 0x00015191 File Offset: 0x00013391
		// (set) Token: 0x06000271 RID: 625 RVA: 0x00015199 File Offset: 0x00013399
		internal MBReadOnlyList<VillageType> AllVillageTypes { get; private set; }

		// Token: 0x17000058 RID: 88
		// (get) Token: 0x06000272 RID: 626 RVA: 0x000151A2 File Offset: 0x000133A2
		// (set) Token: 0x06000273 RID: 627 RVA: 0x000151AA File Offset: 0x000133AA
		internal MBReadOnlyList<SkillEffect> AllSkillEffects { get; private set; }

		// Token: 0x17000059 RID: 89
		// (get) Token: 0x06000274 RID: 628 RVA: 0x000151B3 File Offset: 0x000133B3
		// (set) Token: 0x06000275 RID: 629 RVA: 0x000151BB File Offset: 0x000133BB
		internal MBReadOnlyList<FeatObject> AllFeats { get; private set; }

		// Token: 0x1700005A RID: 90
		// (get) Token: 0x06000276 RID: 630 RVA: 0x000151C4 File Offset: 0x000133C4
		// (set) Token: 0x06000277 RID: 631 RVA: 0x000151CC File Offset: 0x000133CC
		internal MBReadOnlyList<SkillObject> AllSkills { get; private set; }

		// Token: 0x1700005B RID: 91
		// (get) Token: 0x06000278 RID: 632 RVA: 0x000151D5 File Offset: 0x000133D5
		// (set) Token: 0x06000279 RID: 633 RVA: 0x000151DD File Offset: 0x000133DD
		internal MBReadOnlyList<SiegeEngineType> AllSiegeEngineTypes { get; private set; }

		// Token: 0x1700005C RID: 92
		// (get) Token: 0x0600027A RID: 634 RVA: 0x000151E6 File Offset: 0x000133E6
		// (set) Token: 0x0600027B RID: 635 RVA: 0x000151EE File Offset: 0x000133EE
		internal MBReadOnlyList<ItemCategory> AllItemCategories { get; private set; }

		// Token: 0x1700005D RID: 93
		// (get) Token: 0x0600027C RID: 636 RVA: 0x000151F7 File Offset: 0x000133F7
		// (set) Token: 0x0600027D RID: 637 RVA: 0x000151FF File Offset: 0x000133FF
		internal MBReadOnlyList<CharacterAttribute> AllCharacterAttributes { get; private set; }

		// Token: 0x1700005E RID: 94
		// (get) Token: 0x0600027E RID: 638 RVA: 0x00015208 File Offset: 0x00013408
		// (set) Token: 0x0600027F RID: 639 RVA: 0x00015210 File Offset: 0x00013410
		internal MBReadOnlyList<ItemObject> AllItems { get; private set; }

		// Token: 0x1700005F RID: 95
		// (get) Token: 0x06000280 RID: 640 RVA: 0x00015219 File Offset: 0x00013419
		// (set) Token: 0x06000281 RID: 641 RVA: 0x00015221 File Offset: 0x00013421
		public float EstimatedMaximumLordPartySpeedExceptPlayer { get; set; }

		// Token: 0x17000060 RID: 96
		// (get) Token: 0x06000282 RID: 642 RVA: 0x0001522A File Offset: 0x0001342A
		// (set) Token: 0x06000283 RID: 643 RVA: 0x00015232 File Offset: 0x00013432
		public float EstimatedAverageLordPartySpeed { get; set; }

		// Token: 0x17000061 RID: 97
		// (get) Token: 0x06000284 RID: 644 RVA: 0x0001523B File Offset: 0x0001343B
		// (set) Token: 0x06000285 RID: 645 RVA: 0x00015243 File Offset: 0x00013443
		public float EstimatedAverageCaravanPartySpeed { get; set; }

		// Token: 0x17000062 RID: 98
		// (get) Token: 0x06000286 RID: 646 RVA: 0x0001524C File Offset: 0x0001344C
		// (set) Token: 0x06000287 RID: 647 RVA: 0x00015254 File Offset: 0x00013454
		public float EstimatedAverageVillagerPartySpeed { get; set; }

		// Token: 0x17000063 RID: 99
		// (get) Token: 0x06000288 RID: 648 RVA: 0x0001525D File Offset: 0x0001345D
		// (set) Token: 0x06000289 RID: 649 RVA: 0x00015265 File Offset: 0x00013465
		public float EstimatedAverageBanditPartySpeed { get; set; }

		// Token: 0x17000064 RID: 100
		// (get) Token: 0x0600028A RID: 650 RVA: 0x0001526E File Offset: 0x0001346E
		// (set) Token: 0x0600028B RID: 651 RVA: 0x00015276 File Offset: 0x00013476
		public float EstimatedAverageLordPartyNavalSpeed { get; set; }

		// Token: 0x17000065 RID: 101
		// (get) Token: 0x0600028C RID: 652 RVA: 0x0001527F File Offset: 0x0001347F
		// (set) Token: 0x0600028D RID: 653 RVA: 0x00015287 File Offset: 0x00013487
		public float EstimatedAverageCaravanPartyNavalSpeed { get; set; }

		// Token: 0x17000066 RID: 102
		// (get) Token: 0x0600028E RID: 654 RVA: 0x00015290 File Offset: 0x00013490
		// (set) Token: 0x0600028F RID: 655 RVA: 0x00015298 File Offset: 0x00013498
		public float EstimatedAverageVillagerPartyNavalSpeed { get; set; }

		// Token: 0x17000067 RID: 103
		// (get) Token: 0x06000290 RID: 656 RVA: 0x000152A1 File Offset: 0x000134A1
		// (set) Token: 0x06000291 RID: 657 RVA: 0x000152A9 File Offset: 0x000134A9
		public float EstimatedAverageBanditPartyNavalSpeed { get; set; }

		// Token: 0x17000068 RID: 104
		// (get) Token: 0x06000292 RID: 658 RVA: 0x000152B2 File Offset: 0x000134B2
		// (set) Token: 0x06000293 RID: 659 RVA: 0x000152BA File Offset: 0x000134BA
		[SaveableProperty(100)]
		internal MapTimeTracker MapTimeTracker { get; private set; }

		// Token: 0x17000069 RID: 105
		// (get) Token: 0x06000294 RID: 660 RVA: 0x000152C3 File Offset: 0x000134C3
		// (set) Token: 0x06000295 RID: 661 RVA: 0x000152CB File Offset: 0x000134CB
		public bool TimeControlModeLock { get; private set; }

		// Token: 0x1700006A RID: 106
		// (get) Token: 0x06000296 RID: 662 RVA: 0x000152D4 File Offset: 0x000134D4
		// (set) Token: 0x06000297 RID: 663 RVA: 0x000152DC File Offset: 0x000134DC
		public CampaignTimeControlMode TimeControlMode
		{
			get
			{
				return this._timeControlMode;
			}
			set
			{
				if (!this.TimeControlModeLock && value != this._timeControlMode)
				{
					this._timeControlMode = value;
				}
			}
		}

		// Token: 0x1700006B RID: 107
		// (get) Token: 0x06000298 RID: 664 RVA: 0x000152F6 File Offset: 0x000134F6
		// (set) Token: 0x06000299 RID: 665 RVA: 0x000152FE File Offset: 0x000134FE
		public bool IsMapTooltipLongForm { get; set; }

		// Token: 0x1700006C RID: 108
		// (get) Token: 0x0600029A RID: 666 RVA: 0x00015307 File Offset: 0x00013507
		// (set) Token: 0x0600029B RID: 667 RVA: 0x0001530F File Offset: 0x0001350F
		public float SpeedUpMultiplier { get; set; } = 4f;

		// Token: 0x1700006D RID: 109
		// (get) Token: 0x0600029C RID: 668 RVA: 0x00015318 File Offset: 0x00013518
		public float CampaignDt
		{
			get
			{
				return this._dt;
			}
		}

		// Token: 0x1700006E RID: 110
		// (get) Token: 0x0600029D RID: 669 RVA: 0x00015320 File Offset: 0x00013520
		// (set) Token: 0x0600029E RID: 670 RVA: 0x00015328 File Offset: 0x00013528
		public bool TrueSight { get; set; }

		// Token: 0x1700006F RID: 111
		// (get) Token: 0x0600029F RID: 671 RVA: 0x00015331 File Offset: 0x00013531
		// (set) Token: 0x060002A0 RID: 672 RVA: 0x00015338 File Offset: 0x00013538
		public static Campaign Current { get; private set; }

		// Token: 0x17000070 RID: 112
		// (get) Token: 0x060002A1 RID: 673 RVA: 0x00015340 File Offset: 0x00013540
		// (set) Token: 0x060002A2 RID: 674 RVA: 0x00015348 File Offset: 0x00013548
		[SaveableProperty(37)]
		public CampaignGameMode GameMode { get; private set; }

		// Token: 0x17000071 RID: 113
		// (get) Token: 0x060002A3 RID: 675 RVA: 0x00015351 File Offset: 0x00013551
		// (set) Token: 0x060002A4 RID: 676 RVA: 0x00015359 File Offset: 0x00013559
		[SaveableProperty(38)]
		public float PlayerProgress { get; private set; }

		// Token: 0x17000072 RID: 114
		// (get) Token: 0x060002A5 RID: 677 RVA: 0x00015362 File Offset: 0x00013562
		// (set) Token: 0x060002A6 RID: 678 RVA: 0x0001536A File Offset: 0x0001356A
		public GameMenuManager GameMenuManager { get; private set; }

		// Token: 0x17000073 RID: 115
		// (get) Token: 0x060002A7 RID: 679 RVA: 0x00015373 File Offset: 0x00013573
		public GameModels Models
		{
			get
			{
				return this._gameModels;
			}
		}

		// Token: 0x17000074 RID: 116
		// (get) Token: 0x060002A8 RID: 680 RVA: 0x0001537B File Offset: 0x0001357B
		// (set) Token: 0x060002A9 RID: 681 RVA: 0x00015383 File Offset: 0x00013583
		public SandBoxManager SandBoxManager { get; private set; }

		// Token: 0x17000075 RID: 117
		// (get) Token: 0x060002AA RID: 682 RVA: 0x0001538C File Offset: 0x0001358C
		public Campaign.GameLoadingType CampaignGameLoadingType
		{
			get
			{
				return this._gameLoadingType;
			}
		}

		// Token: 0x060002AB RID: 683 RVA: 0x00015394 File Offset: 0x00013594
		public Campaign(CampaignGameMode gameMode, AdvancedStartOptionsData startOptions)
		{
			this.GameMode = gameMode;
			this.Options = new CampaignOptions(startOptions);
			this.CampaignObjectManager = new CampaignObjectManager();
			this.CurrentConversationContext = ConversationContext.Default;
			this.QuestManager = new QuestManager();
			this.IssueManager = new IssueManager();
			this.IncidentManager = new IncidentManager();
			this.FactionManager = new FactionManager();
			this.CharacterRelationManager = new CharacterRelationManager();
			this.Romance = new Romance();
			this.PlayerCaptivity = new PlayerCaptivity();
			this.BarterManager = new BarterManager();
			this.GameMenuCallbackManager = new GameMenuCallbackManager();
			this._campaignPeriodicEventManager = new CampaignPeriodicEventManager();
			this._tickData = new CampaignTickCacheDataStore();
		}

		// Token: 0x17000076 RID: 118
		// (get) Token: 0x060002AC RID: 684 RVA: 0x00015494 File Offset: 0x00013694
		// (set) Token: 0x060002AD RID: 685 RVA: 0x0001549C File Offset: 0x0001369C
		[SaveableProperty(40)]
		public SiegeEventManager SiegeEventManager { get; internal set; }

		// Token: 0x17000077 RID: 119
		// (get) Token: 0x060002AE RID: 686 RVA: 0x000154A5 File Offset: 0x000136A5
		// (set) Token: 0x060002AF RID: 687 RVA: 0x000154AD File Offset: 0x000136AD
		[SaveableProperty(41)]
		public MapEventManager MapEventManager { get; internal set; }

		// Token: 0x17000078 RID: 120
		// (get) Token: 0x060002B0 RID: 688 RVA: 0x000154B6 File Offset: 0x000136B6
		// (set) Token: 0x060002B1 RID: 689 RVA: 0x000154BE File Offset: 0x000136BE
		[SaveableProperty(43)]
		public MapTrackerManager MapTrackerManager { get; internal set; }

		// Token: 0x060002B2 RID: 690 RVA: 0x000154C7 File Offset: 0x000136C7
		public void AddCustomManager<T>() where T : ICustomSystemManager, new()
		{
			this._customManagers.Add(Activator.CreateInstance<T>());
		}

		// Token: 0x060002B3 RID: 691 RVA: 0x000154E0 File Offset: 0x000136E0
		public T GetCustomManager<T>() where T : ICustomSystemManager
		{
			foreach (ICustomSystemManager customSystemManager in this._customManagers)
			{
				if (customSystemManager.GetType() == typeof(T))
				{
					return (T)((object)customSystemManager);
				}
			}
			return default(T);
		}

		// Token: 0x17000079 RID: 121
		// (get) Token: 0x060002B4 RID: 692 RVA: 0x00015558 File Offset: 0x00013758
		// (set) Token: 0x060002B5 RID: 693 RVA: 0x00015560 File Offset: 0x00013760
		internal CampaignEvents CampaignEvents { get; private set; }

		// Token: 0x1700007A RID: 122
		// (get) Token: 0x060002B6 RID: 694 RVA: 0x0001556C File Offset: 0x0001376C
		public MenuContext CurrentMenuContext
		{
			get
			{
				GameStateManager gameStateManager = base.CurrentGame.GameStateManager;
				TutorialState tutorialState = gameStateManager.ActiveState as TutorialState;
				if (tutorialState != null)
				{
					return tutorialState.MenuContext;
				}
				MapState mapState = gameStateManager.ActiveState as MapState;
				if (mapState != null)
				{
					return mapState.MenuContext;
				}
				GameState activeState = gameStateManager.ActiveState;
				MapState mapState2;
				if (((activeState != null) ? activeState.Predecessor : null) != null && (mapState2 = (gameStateManager.ActiveState.Predecessor as MapState)) != null)
				{
					return mapState2.MenuContext;
				}
				return null;
			}
		}

		// Token: 0x1700007B RID: 123
		// (get) Token: 0x060002B7 RID: 695 RVA: 0x000155E1 File Offset: 0x000137E1
		// (set) Token: 0x060002B8 RID: 696 RVA: 0x000155E9 File Offset: 0x000137E9
		internal List<MBCampaignEvent> CustomPeriodicCampaignEvents { get; private set; }

		// Token: 0x1700007C RID: 124
		// (get) Token: 0x060002B9 RID: 697 RVA: 0x000155F2 File Offset: 0x000137F2
		// (set) Token: 0x060002BA RID: 698 RVA: 0x000155FA File Offset: 0x000137FA
		public bool IsMainPartyWaiting
		{
			get
			{
				return this._isMainPartyWaiting;
			}
			private set
			{
				this._isMainPartyWaiting = value;
			}
		}

		// Token: 0x1700007D RID: 125
		// (get) Token: 0x060002BB RID: 699 RVA: 0x00015603 File Offset: 0x00013803
		// (set) Token: 0x060002BC RID: 700 RVA: 0x0001560B File Offset: 0x0001380B
		[SaveableProperty(45)]
		private int _curMapFrame { get; set; }

		// Token: 0x1700007E RID: 126
		// (get) Token: 0x060002BD RID: 701 RVA: 0x00015614 File Offset: 0x00013814
		internal LocatorGrid<Settlement> SettlementLocator
		{
			get
			{
				LocatorGrid<Settlement> result;
				if ((result = this._settlementLocator) == null)
				{
					result = (this._settlementLocator = new LocatorGrid<Settlement>(5f, 32, 32));
				}
				return result;
			}
		}

		// Token: 0x1700007F RID: 127
		// (get) Token: 0x060002BE RID: 702 RVA: 0x00015644 File Offset: 0x00013844
		internal LocatorGrid<MobileParty> MobilePartyLocator
		{
			get
			{
				LocatorGrid<MobileParty> result;
				if ((result = this._mobilePartyLocator) == null)
				{
					result = (this._mobilePartyLocator = new LocatorGrid<MobileParty>(5f, 32, 32));
				}
				return result;
			}
		}

		// Token: 0x17000080 RID: 128
		// (get) Token: 0x060002BF RID: 703 RVA: 0x00015672 File Offset: 0x00013872
		public IMapScene MapSceneWrapper
		{
			get
			{
				return this._mapSceneWrapper;
			}
		}

		// Token: 0x17000081 RID: 129
		// (get) Token: 0x060002C0 RID: 704 RVA: 0x0001567A File Offset: 0x0001387A
		// (set) Token: 0x060002C1 RID: 705 RVA: 0x00015682 File Offset: 0x00013882
		[SaveableProperty(54)]
		public PlayerEncounter PlayerEncounter { get; internal set; }

		// Token: 0x17000082 RID: 130
		// (get) Token: 0x060002C2 RID: 706 RVA: 0x0001568B File Offset: 0x0001388B
		// (set) Token: 0x060002C3 RID: 707 RVA: 0x00015693 File Offset: 0x00013893
		[CachedData]
		internal LocationEncounter LocationEncounter { get; set; }

		// Token: 0x17000083 RID: 131
		// (get) Token: 0x060002C4 RID: 708 RVA: 0x0001569C File Offset: 0x0001389C
		// (set) Token: 0x060002C5 RID: 709 RVA: 0x000156A4 File Offset: 0x000138A4
		internal NameGenerator NameGenerator { get; private set; }

		// Token: 0x17000084 RID: 132
		// (get) Token: 0x060002C6 RID: 710 RVA: 0x000156AD File Offset: 0x000138AD
		// (set) Token: 0x060002C7 RID: 711 RVA: 0x000156B5 File Offset: 0x000138B5
		[SaveableProperty(58)]
		public BarterManager BarterManager { get; private set; }

		// Token: 0x17000085 RID: 133
		// (get) Token: 0x060002C8 RID: 712 RVA: 0x000156BE File Offset: 0x000138BE
		// (set) Token: 0x060002C9 RID: 713 RVA: 0x000156C6 File Offset: 0x000138C6
		[SaveableProperty(69)]
		public bool IsMainHeroDisguised { get; set; }

		// Token: 0x17000086 RID: 134
		// (get) Token: 0x060002CA RID: 714 RVA: 0x000156CF File Offset: 0x000138CF
		// (set) Token: 0x060002CB RID: 715 RVA: 0x000156D7 File Offset: 0x000138D7
		public Equipment DeadBattleEquipment { get; set; }

		// Token: 0x17000087 RID: 135
		// (get) Token: 0x060002CC RID: 716 RVA: 0x000156E0 File Offset: 0x000138E0
		// (set) Token: 0x060002CD RID: 717 RVA: 0x000156E8 File Offset: 0x000138E8
		public Equipment DeadCivilianEquipment { get; set; }

		// Token: 0x17000088 RID: 136
		// (get) Token: 0x060002CE RID: 718 RVA: 0x000156F1 File Offset: 0x000138F1
		// (set) Token: 0x060002CF RID: 719 RVA: 0x000156F9 File Offset: 0x000138F9
		public Equipment DefaultStealthEquipment { get; private set; }

		// Token: 0x060002D0 RID: 720 RVA: 0x00015704 File Offset: 0x00013904
		public void InitializeMainParty()
		{
			this.InitializeSinglePlayerReferences();
			CampaignVec2 position = NavigationHelper.FindReachablePointAroundPosition(this.Settlements.Find((Settlement x) => x.IsTown).GatePosition, MobileParty.MainParty.NavigationCapability, 20f, 0f, false);
			this.MainParty.InitializeMobilePartyAtPosition(base.CurrentGame.ObjectManager.GetObject<PartyTemplateObject>("main_hero_party_template"), position);
			LordPartyComponent.ConvertPartyToLordParty(this.MainParty, Hero.MainHero, Hero.MainHero);
		}

		// Token: 0x060002D1 RID: 721 RVA: 0x00015798 File Offset: 0x00013998
		[LoadInitializationCallback]
		private void OnLoad(MetaData metaData, ObjectLoadData objectLoadData)
		{
			this._campaignEntitySystem = new EntitySystem<CampaignEntityComponent>();
			this.PlayerFormationPreferences = this._playerFormationPreferences.GetReadOnlyDictionary<CharacterObject, FormationClass>();
			this.SpeedUpMultiplier = 4f;
			if (this.IncidentManager == null)
			{
				this.IncidentManager = new IncidentManager();
			}
			if (this.UniqueGameId == null && MBSaveLoad.IsUpdatingGameVersion && MBSaveLoad.LastLoadedGameVersion < ApplicationVersion.FromString("v1.2.2", 0))
			{
				this.UniqueGameId = "oldSave";
			}
			if (MBSaveLoad.LastLoadedGameVersion < ApplicationVersion.FromString("v1.3.0", 0))
			{
				if (this._previouslyUsedModules == null)
				{
					this._previouslyUsedModules = new MBList<string>();
				}
				MBList<string> source = new MBList<string>(this._previouslyUsedModules);
				this._previouslyUsedModules.Clear();
				if (source.Any<string>())
				{
					this._previouslyUsedModules.Add(string.Join(MBSaveLoad.ModuleCodeSeperator.ToString(), from x in source
					select x + MBSaveLoad.ModuleVersionSeperator.ToString() + ApplicationVersion.Empty.ToString()));
				}
			}
			if (MBSaveLoad.IsUpdatingGameVersion && MBSaveLoad.LastLoadedGameVersion < ApplicationVersion.FromString("v1.3.0", 0))
			{
				this.UnlockedFigureheadsByMainHero = new List<Figurehead>();
				this._customManagers = new List<ICustomSystemManager>();
				this.MapTrackerManager = new MapTrackerManager();
			}
		}

		// Token: 0x060002D2 RID: 722 RVA: 0x000158DC File Offset: 0x00013ADC
		private void InitializeForSavedGame()
		{
			foreach (Settlement settlement in Settlement.All)
			{
				settlement.Party.OnFinishLoadState();
			}
			foreach (MobileParty mobileParty in this.MobileParties.ToList<MobileParty>())
			{
				mobileParty.Party.OnFinishLoadState();
			}
			foreach (Settlement settlement2 in Settlement.All)
			{
				settlement2.OnFinishLoadState();
			}
			foreach (BattleWreckage battleWreckage in this.Wreckages)
			{
				battleWreckage.UpdateVisibility();
			}
			this.GameMenuCallbackManager = new GameMenuCallbackManager();
			this.GameMenuCallbackManager.OnGameLoad();
			this.IssueManager.InitializeForSavedGame();
			this.MinSettlementX = float.MaxValue;
			this.MinSettlementY = float.MaxValue;
			this.MaxSettlementX = float.MinValue;
			this.MaxSettlementY = float.MinValue;
			foreach (Settlement settlement3 in Settlement.All)
			{
				if (settlement3.Position.X < this.MinSettlementX)
				{
					this.MinSettlementX = settlement3.Position.X;
				}
				if (settlement3.Position.Y < this.MinSettlementY)
				{
					this.MinSettlementY = settlement3.Position.Y;
				}
				if (settlement3.Position.X > this.MaxSettlementX)
				{
					this.MaxSettlementX = settlement3.Position.X;
				}
				if (settlement3.Position.Y > this.MaxSettlementY)
				{
					this.MaxSettlementY = settlement3.Position.Y;
				}
			}
		}

		// Token: 0x060002D3 RID: 723 RVA: 0x00015B34 File Offset: 0x00013D34
		private void OnGameLoaded(CampaignGameStarter starter)
		{
			TroopRoster.CalculateCachedStatsOnLoad();
			this._tickData = new CampaignTickCacheDataStore();
			base.ObjectManager.PreAfterLoad();
			this.CampaignObjectManager.PreAfterLoad();
			this.IssueManager.PreAfterLoad();
			this.QuestManager.PreAfterLoad();
			base.ObjectManager.AfterLoad();
			this.CampaignObjectManager.AfterLoad();
			this.CharacterRelationManager.AfterLoad();
			this.FactionManager.AfterLoad();
			CampaignEventDispatcher.Instance.OnGameEarlyLoaded(starter);
			CampaignEventDispatcher.Instance.OnGameLoaded(starter);
			this.InitializeForSavedGame();
			this._tickData.InitializeDataCache();
			MobileParty mainParty = MobileParty.MainParty;
			this._wasPlayerAnchorMovingToPoint = (((mainParty != null) ? mainParty.Anchor : null) != null && MobileParty.MainParty.Anchor.ArrivalTime != CampaignTime.Zero);
		}

		// Token: 0x060002D4 RID: 724 RVA: 0x00015C08 File Offset: 0x00013E08
		private void OnDataLoadFinished(CampaignGameStarter starter)
		{
			this._towns = new MBList<Town>();
			this._castles = new MBList<Town>();
			this._villages = new MBList<Village>();
			this._hideouts = new MBList<Hideout>();
			for (int i = 0; i < Settlement.All.Count; i++)
			{
				Settlement settlement = Settlement.All[i];
				if (settlement.IsTown)
				{
					this._towns.Add(settlement.Town);
				}
				else if (settlement.IsCastle)
				{
					this._castles.Add(settlement.Town);
				}
				else if (settlement.IsVillage)
				{
					this._villages.Add(settlement.Village);
				}
				else if (settlement.IsHideout)
				{
					this._hideouts.Add(settlement.Hideout);
				}
			}
			this._campaignPeriodicEventManager.InitializeTickers();
			this.CreateCampaignEvents();
		}

		// Token: 0x060002D5 RID: 725 RVA: 0x00015CE0 File Offset: 0x00013EE0
		private void OnSessionStart(CampaignGameStarter starter)
		{
			CampaignEventDispatcher.Instance.OnSessionStart(starter);
			CampaignEventDispatcher.Instance.OnAfterSessionStart(starter);
			CampaignEvents.DailyTickSettlementEvent.AddNonSerializedListener(this, new Action<Settlement>(this.DailyTickSettlement));
			this.ConversationManager.Build();
			foreach (Settlement settlement in this.Settlements)
			{
				settlement.OnSessionStart();
			}
			this.IsCraftingEnabled = true;
			this.IsBannerEditorEnabled = true;
			this.IsFaceGenEnabled = true;
			this.MapEventManager.OnAfterLoad();
			this.SiegeEventManager.OnAfterLoad();
			this.KingdomManager.RegisterEvents();
			this.KingdomManager.OnSessionStart();
			this.CampaignInformationManager.RegisterEvents();
			this.IncidentManager.RegisterEvents();
		}

		// Token: 0x060002D6 RID: 726 RVA: 0x00015DC0 File Offset: 0x00013FC0
		private void DailyTickSettlement(Settlement settlement)
		{
			if (settlement.IsVillage)
			{
				settlement.Village.DailyTick();
				return;
			}
			if (settlement.Town != null)
			{
				settlement.Town.DailyTick();
			}
		}

		// Token: 0x060002D7 RID: 727 RVA: 0x00015DE9 File Offset: 0x00013FE9
		internal void HourlyTick(MBCampaignEvent campaignEvent, object[] delegateParams)
		{
			CampaignEventDispatcher.Instance.HourlyTick();
			MapState mapState = Game.Current.GameStateManager.ActiveState as MapState;
			if (mapState == null)
			{
				return;
			}
			mapState.OnHourlyTick();
		}

		// Token: 0x060002D8 RID: 728 RVA: 0x00015E13 File Offset: 0x00014013
		internal void QuarterHourlyTick(MBCampaignEvent campaignEvent, object[] delegateParams)
		{
			CampaignEventDispatcher.Instance.QuarterHourlyTick();
		}

		// Token: 0x060002D9 RID: 729 RVA: 0x00015E20 File Offset: 0x00014020
		internal void DailyTick(MBCampaignEvent campaignEvent, object[] delegateParams)
		{
			this.PlayerProgress = (this.PlayerProgress + this.Models.PlayerProgressionModel.GetPlayerProgress()) / 2f;
			Debug.Print("Before Daily Tick: " + CampaignTime.Now.ToString(), 0, Debug.DebugColor.White, 17592186044416UL);
			CampaignEventDispatcher.Instance.DailyTick();
			if ((int)this.Models.CampaignTimeModel.CampaignStartTime.ElapsedDaysUntilNow % CampaignTime.DaysInWeek == 0)
			{
				CampaignEventDispatcher.Instance.WeeklyTick();
				this.OnWeeklyTick();
			}
		}

		// Token: 0x060002DA RID: 730 RVA: 0x00015EB9 File Offset: 0x000140B9
		public void WaitAsyncTasks()
		{
			if (this.CampaignLateAITickTask != null)
			{
				this.CampaignLateAITickTask.Wait();
			}
		}

		// Token: 0x060002DB RID: 731 RVA: 0x00015ECE File Offset: 0x000140CE
		private void OnWeeklyTick()
		{
			this.LogEntryHistory.DeleteOutdatedLogs();
		}

		// Token: 0x060002DC RID: 732 RVA: 0x00015EDC File Offset: 0x000140DC
		public CampaignTimeControlMode GetSimplifiedTimeControlMode()
		{
			switch (this.TimeControlMode)
			{
			case CampaignTimeControlMode.Stop:
				return CampaignTimeControlMode.Stop;
			case CampaignTimeControlMode.UnstoppablePlay:
				return CampaignTimeControlMode.UnstoppablePlay;
			case CampaignTimeControlMode.UnstoppableFastForward:
			case CampaignTimeControlMode.UnstoppableFastForwardForPartyWaitTime:
				return CampaignTimeControlMode.UnstoppableFastForward;
			case CampaignTimeControlMode.StoppablePlay:
				if (!this.IsMainPartyWaiting)
				{
					return CampaignTimeControlMode.StoppablePlay;
				}
				return CampaignTimeControlMode.Stop;
			case CampaignTimeControlMode.StoppableFastForward:
				if (!this.IsMainPartyWaiting)
				{
					return CampaignTimeControlMode.StoppableFastForward;
				}
				return CampaignTimeControlMode.Stop;
			default:
				return CampaignTimeControlMode.Stop;
			}
		}

		// Token: 0x060002DD RID: 733 RVA: 0x00015F30 File Offset: 0x00014130
		private void CheckMainPartyNeedsUpdate()
		{
			MobileParty.MainParty.Ai.CheckPartyNeedsUpdate();
			AnchorPoint anchor = MobileParty.MainParty.Anchor;
			bool flag = anchor != null && anchor.IsMovingToPoint;
			if (this._wasPlayerAnchorMovingToPoint != flag)
			{
				this._wasPlayerAnchorMovingToPoint = flag;
				AnchorPoint anchor2 = MobileParty.MainParty.Anchor;
				if (anchor2 == null)
				{
					return;
				}
				anchor2.TryUpdatePlayerAnchorInfo();
			}
		}

		// Token: 0x060002DE RID: 734 RVA: 0x00015F88 File Offset: 0x00014188
		private void TickMapTime(float realDt)
		{
			float num = 0f;
			float speedUpMultiplier = this.SpeedUpMultiplier;
			float num2 = 0.25f * realDt;
			this.IsMainPartyWaiting = MobileParty.MainParty.ComputeIsWaiting();
			switch (this.TimeControlMode)
			{
			case CampaignTimeControlMode.Stop:
			case CampaignTimeControlMode.FastForwardStop:
				break;
			case CampaignTimeControlMode.UnstoppablePlay:
				num = num2;
				break;
			case CampaignTimeControlMode.UnstoppableFastForward:
			case CampaignTimeControlMode.UnstoppableFastForwardForPartyWaitTime:
				num = num2 * speedUpMultiplier;
				break;
			case CampaignTimeControlMode.StoppablePlay:
				if (!this.IsMainPartyWaiting)
				{
					num = num2;
				}
				break;
			case CampaignTimeControlMode.StoppableFastForward:
				if (!this.IsMainPartyWaiting)
				{
					num = num2 * speedUpMultiplier;
				}
				break;
			default:
				throw new ArgumentOutOfRangeException();
			}
			this._dt = num;
			this.MapTimeTracker.Tick(4320f * num);
		}

		// Token: 0x060002DF RID: 735 RVA: 0x00016028 File Offset: 0x00014228
		public void OnGameOver()
		{
			if (CampaignOptions.IsIronmanMode)
			{
				this.SaveHandler.QuickSaveCurrentGame();
			}
		}

		// Token: 0x060002E0 RID: 736 RVA: 0x0001603C File Offset: 0x0001423C
		internal void RealTick(float realDt)
		{
			this.WaitAsyncTasks();
			this.CheckMainPartyNeedsUpdate();
			this.TickMapTime(realDt);
			foreach (CampaignEntityComponent campaignEntityComponent in this._campaignEntitySystem.GetComponents())
			{
				campaignEntityComponent.OnTick(realDt, this._dt);
			}
			if (!this.GameStarted)
			{
				this.GameStarted = true;
				this._tickData.InitializeDataCache();
				this.SiegeEventManager.Tick(this._dt);
			}
			this._tickData.RealTick(this._dt, realDt);
			this.SiegeEventManager.Tick(this._dt);
		}

		// Token: 0x17000089 RID: 137
		// (get) Token: 0x060002E1 RID: 737 RVA: 0x000160FC File Offset: 0x000142FC
		public static float CurrentTime
		{
			get
			{
				return (float)CampaignTime.Now.ToHours;
			}
		}

		// Token: 0x060002E2 RID: 738 RVA: 0x00016118 File Offset: 0x00014318
		public void SetTimeSpeed(int speed)
		{
			switch (speed)
			{
			case 0:
				if (this.TimeControlMode == CampaignTimeControlMode.UnstoppableFastForward || this.TimeControlMode == CampaignTimeControlMode.StoppableFastForward)
				{
					this.TimeControlMode = CampaignTimeControlMode.FastForwardStop;
					return;
				}
				if (this.TimeControlMode != CampaignTimeControlMode.FastForwardStop && this.TimeControlMode != CampaignTimeControlMode.Stop)
				{
					this.TimeControlMode = CampaignTimeControlMode.Stop;
					return;
				}
				break;
			case 1:
				if (((this.TimeControlMode == CampaignTimeControlMode.Stop || this.TimeControlMode == CampaignTimeControlMode.FastForwardStop) && this.MainParty.DefaultBehavior == AiBehavior.Hold) || this.IsMainPartyWaiting || (MobileParty.MainParty.Army != null && MobileParty.MainParty.Army.LeaderParty != MobileParty.MainParty))
				{
					this.TimeControlMode = CampaignTimeControlMode.UnstoppablePlay;
					return;
				}
				this.TimeControlMode = CampaignTimeControlMode.StoppablePlay;
				return;
			case 2:
				if (((this.TimeControlMode == CampaignTimeControlMode.Stop || this.TimeControlMode == CampaignTimeControlMode.FastForwardStop) && this.MainParty.DefaultBehavior == AiBehavior.Hold) || this.IsMainPartyWaiting || (MobileParty.MainParty.Army != null && MobileParty.MainParty.Army.LeaderParty != MobileParty.MainParty))
				{
					this.TimeControlMode = CampaignTimeControlMode.UnstoppableFastForward;
					return;
				}
				this.TimeControlMode = CampaignTimeControlMode.StoppableFastForward;
				break;
			default:
				return;
			}
		}

		// Token: 0x060002E3 RID: 739 RVA: 0x00016220 File Offset: 0x00014420
		public static void LateAITick()
		{
			Campaign.Current.LateAITickAux();
		}

		// Token: 0x060002E4 RID: 740 RVA: 0x0001622C File Offset: 0x0001442C
		internal void LateAITickAux()
		{
			if (this._dt > 0f || this.CurrentTickCount < 3)
			{
				this.PartiesThink(this._dt);
			}
		}

		// Token: 0x060002E5 RID: 741 RVA: 0x00016250 File Offset: 0x00014450
		internal void Tick()
		{
			int curMapFrame = this._curMapFrame;
			this._curMapFrame = curMapFrame + 1;
			this.CurrentTickCount++;
			if (this._dt > 0f || this.CurrentTickCount < 3)
			{
				CampaignEventDispatcher.Instance.Tick(this._dt);
				this._campaignPeriodicEventManager.OnTick(this._dt);
				this.MapEventManager.Tick();
				this._lastNonZeroDtFrame = this._curMapFrame;
				this._campaignPeriodicEventManager.MobilePartyHourlyTick();
			}
			if (this._dt > 0f)
			{
				this._campaignPeriodicEventManager.TickPeriodicEvents();
			}
			this._tickData.Tick();
			Campaign.Current.PlayerCaptivity.Update(this._dt);
			if (this._dt > 0f || (MobileParty.MainParty.MapEvent == null && this._curMapFrame == this._lastNonZeroDtFrame + 1))
			{
				EncounterManager.Tick(this._dt);
				MapState mapState = Game.Current.GameStateManager.ActiveState as MapState;
				if (mapState != null && mapState.AtMenu && !mapState.MenuContext.GameMenu.IsWaitActive)
				{
					this._dt = 0f;
				}
			}
			if (this._dt > 0f || this.CurrentTickCount < 3)
			{
				this._campaignPeriodicEventManager.TickPartialHourlyAi();
			}
			MapState mapState2;
			if ((mapState2 = (Game.Current.GameStateManager.ActiveState as MapState)) != null && mapState2.NextIncident != null)
			{
				if (mapState2.NextIncident.CanIncidentBeInvoked())
				{
					mapState2.StartIncident(mapState2.NextIncident);
				}
				mapState2.NextIncident = null;
			}
			MapState mapState3;
			if ((mapState3 = (Game.Current.GameStateManager.ActiveState as MapState)) != null && !mapState3.AtMenu)
			{
				string genericStateMenu = this.Models.EncounterGameMenuModel.GetGenericStateMenu();
				if (!string.IsNullOrEmpty(genericStateMenu))
				{
					GameMenu.ActivateGameMenu(genericStateMenu);
				}
			}
		}

		// Token: 0x060002E6 RID: 742 RVA: 0x00016420 File Offset: 0x00014620
		private void CreateCampaignEvents()
		{
			long numTicks = (CampaignTime.Now - Campaign.Current.Models.CampaignTimeModel.CampaignStartTime).NumTicks;
			CampaignTime initialWait = CampaignTime.Days(1f);
			if (numTicks % CampaignTime.TimeTicksPerDay != 0L)
			{
				initialWait = CampaignTime.Days((float)(numTicks % CampaignTime.TimeTicksPerDay) / (float)CampaignTime.TimeTicksPerDay);
			}
			this._dailyTickEvent = CampaignPeriodicEventManager.CreatePeriodicEvent(CampaignTime.Days(1f), initialWait);
			this._dailyTickEvent.AddHandler(new MBCampaignEvent.CampaignEventDelegate(this.DailyTick));
			CampaignTime initialWait2 = CampaignTime.Hours(0.5f);
			if (numTicks % CampaignTime.TimeTicksPerHour != 0L)
			{
				initialWait2 = CampaignTime.Hours((float)(numTicks % CampaignTime.TimeTicksPerHour) / (float)CampaignTime.TimeTicksPerHour);
			}
			this._hourlyTickEvent = CampaignPeriodicEventManager.CreatePeriodicEvent(CampaignTime.Hours(1f), initialWait2);
			this._hourlyTickEvent.AddHandler(new MBCampaignEvent.CampaignEventDelegate(this.HourlyTick));
			initialWait2 = CampaignTime.Hours(0.125f);
			if (numTicks % (CampaignTime.TimeTicksPerHour / 4L) != 0L)
			{
				initialWait2 = CampaignTime.Hours((float)(numTicks % (CampaignTime.TimeTicksPerHour / 4L)) / (float)(CampaignTime.TimeTicksPerHour / 4L));
			}
			this._QuarterHourlyTickEvent = CampaignPeriodicEventManager.CreatePeriodicEvent(CampaignTime.Hours(0.25f), initialWait2);
			this._QuarterHourlyTickEvent.AddHandler(new MBCampaignEvent.CampaignEventDelegate(this.QuarterHourlyTick));
		}

		// Token: 0x060002E7 RID: 743 RVA: 0x00016560 File Offset: 0x00014760
		private void PartiesThink(float dt)
		{
			for (int i = 0; i < this.MobileParties.Count; i++)
			{
				this.MobileParties[i].Ai.Tick(dt);
			}
		}

		// Token: 0x060002E8 RID: 744 RVA: 0x0001659C File Offset: 0x0001479C
		public TComponent GetEntityComponent<TComponent>() where TComponent : CampaignEntityComponent
		{
			EntitySystem<CampaignEntityComponent> campaignEntitySystem = this._campaignEntitySystem;
			if (campaignEntitySystem == null)
			{
				return default(TComponent);
			}
			return campaignEntitySystem.GetComponent<TComponent>();
		}

		// Token: 0x060002E9 RID: 745 RVA: 0x000165C2 File Offset: 0x000147C2
		public TComponent AddEntityComponent<TComponent>() where TComponent : CampaignEntityComponent, new()
		{
			return this._campaignEntitySystem.AddComponent<TComponent>();
		}

		// Token: 0x060002EA RID: 746 RVA: 0x000165CF File Offset: 0x000147CF
		public void RemoveEntityComponent<TComponent>() where TComponent : CampaignEntityComponent
		{
			this._campaignEntitySystem.RemoveComponent<TComponent>();
		}

		// Token: 0x060002EB RID: 747 RVA: 0x000165DC File Offset: 0x000147DC
		public void RemoveEntityComponent<TComponent>(TComponent component) where TComponent : CampaignEntityComponent
		{
			this._campaignEntitySystem.RemoveComponent(component);
		}

		// Token: 0x060002EC RID: 748 RVA: 0x000165EF File Offset: 0x000147EF
		public List<TComponent> GetComponents<TComponent>() where TComponent : CampaignEntityComponent
		{
			return this._campaignEntitySystem.GetComponents<TComponent>();
		}

		// Token: 0x1700008A RID: 138
		// (get) Token: 0x060002ED RID: 749 RVA: 0x000165FC File Offset: 0x000147FC
		public MBReadOnlyList<CampaignEntityComponent> CampaignEntityComponents
		{
			get
			{
				return this._campaignEntitySystem.Components;
			}
		}

		// Token: 0x060002EE RID: 750 RVA: 0x00016609 File Offset: 0x00014809
		public T GetCampaignBehavior<T>()
		{
			return this._campaignBehaviorManager.GetBehavior<T>();
		}

		// Token: 0x060002EF RID: 751 RVA: 0x00016616 File Offset: 0x00014816
		public IEnumerable<T> GetCampaignBehaviors<T>()
		{
			return this._campaignBehaviorManager.GetBehaviors<T>();
		}

		// Token: 0x060002F0 RID: 752 RVA: 0x00016623 File Offset: 0x00014823
		public void AddCampaignBehaviorManager(ICampaignBehaviorManager manager)
		{
			this._campaignBehaviorManager = manager;
		}

		// Token: 0x1700008B RID: 139
		// (get) Token: 0x060002F1 RID: 753 RVA: 0x0001662C File Offset: 0x0001482C
		public MBReadOnlyList<Hero> AliveHeroes
		{
			get
			{
				return this.CampaignObjectManager.AliveHeroes;
			}
		}

		// Token: 0x1700008C RID: 140
		// (get) Token: 0x060002F2 RID: 754 RVA: 0x00016639 File Offset: 0x00014839
		public MBReadOnlyList<Hero> DeadOrDisabledHeroes
		{
			get
			{
				return this.CampaignObjectManager.DeadOrDisabledHeroes;
			}
		}

		// Token: 0x1700008D RID: 141
		// (get) Token: 0x060002F3 RID: 755 RVA: 0x00016646 File Offset: 0x00014846
		public MBReadOnlyList<MobileParty> MobileParties
		{
			get
			{
				return this.CampaignObjectManager.MobileParties;
			}
		}

		// Token: 0x1700008E RID: 142
		// (get) Token: 0x060002F4 RID: 756 RVA: 0x00016653 File Offset: 0x00014853
		public MBReadOnlyList<MobileParty> CaravanParties
		{
			get
			{
				return this.CampaignObjectManager.CaravanParties;
			}
		}

		// Token: 0x1700008F RID: 143
		// (get) Token: 0x060002F5 RID: 757 RVA: 0x00016660 File Offset: 0x00014860
		public MBReadOnlyList<MobileParty> PatrolParties
		{
			get
			{
				return this.CampaignObjectManager.PatrolParties;
			}
		}

		// Token: 0x17000090 RID: 144
		// (get) Token: 0x060002F6 RID: 758 RVA: 0x0001666D File Offset: 0x0001486D
		public MBReadOnlyList<MobileParty> VillagerParties
		{
			get
			{
				return this.CampaignObjectManager.VillagerParties;
			}
		}

		// Token: 0x17000091 RID: 145
		// (get) Token: 0x060002F7 RID: 759 RVA: 0x0001667A File Offset: 0x0001487A
		public MBReadOnlyList<MobileParty> MilitiaParties
		{
			get
			{
				return this.CampaignObjectManager.MilitiaParties;
			}
		}

		// Token: 0x17000092 RID: 146
		// (get) Token: 0x060002F8 RID: 760 RVA: 0x00016687 File Offset: 0x00014887
		public MBReadOnlyList<MobileParty> GarrisonParties
		{
			get
			{
				return this.CampaignObjectManager.GarrisonParties;
			}
		}

		// Token: 0x17000093 RID: 147
		// (get) Token: 0x060002F9 RID: 761 RVA: 0x00016694 File Offset: 0x00014894
		public MBReadOnlyList<MobileParty> CustomParties
		{
			get
			{
				return this.CampaignObjectManager.CustomParties;
			}
		}

		// Token: 0x17000094 RID: 148
		// (get) Token: 0x060002FA RID: 762 RVA: 0x000166A1 File Offset: 0x000148A1
		public MBReadOnlyList<MobileParty> LordParties
		{
			get
			{
				return this.CampaignObjectManager.LordParties;
			}
		}

		// Token: 0x17000095 RID: 149
		// (get) Token: 0x060002FB RID: 763 RVA: 0x000166AE File Offset: 0x000148AE
		public MBReadOnlyList<MobileParty> BanditParties
		{
			get
			{
				return this.CampaignObjectManager.BanditParties;
			}
		}

		// Token: 0x17000096 RID: 150
		// (get) Token: 0x060002FC RID: 764 RVA: 0x000166BB File Offset: 0x000148BB
		public MBReadOnlyList<MobileParty> PartiesWithoutPartyComponent
		{
			get
			{
				return this.CampaignObjectManager.PartiesWithoutPartyComponent;
			}
		}

		// Token: 0x17000097 RID: 151
		// (get) Token: 0x060002FD RID: 765 RVA: 0x000166C8 File Offset: 0x000148C8
		public MBReadOnlyList<BattleWreckage> Wreckages
		{
			get
			{
				return this.CampaignObjectManager.Wreckages;
			}
		}

		// Token: 0x17000098 RID: 152
		// (get) Token: 0x060002FE RID: 766 RVA: 0x000166D5 File Offset: 0x000148D5
		public MBReadOnlyList<Settlement> Settlements
		{
			get
			{
				return this.CampaignObjectManager.Settlements;
			}
		}

		// Token: 0x17000099 RID: 153
		// (get) Token: 0x060002FF RID: 767 RVA: 0x000166E2 File Offset: 0x000148E2
		public IEnumerable<IFaction> Factions
		{
			get
			{
				return this.CampaignObjectManager.Factions;
			}
		}

		// Token: 0x1700009A RID: 154
		// (get) Token: 0x06000300 RID: 768 RVA: 0x000166EF File Offset: 0x000148EF
		public MBReadOnlyList<Kingdom> Kingdoms
		{
			get
			{
				return this.CampaignObjectManager.Kingdoms;
			}
		}

		// Token: 0x1700009B RID: 155
		// (get) Token: 0x06000301 RID: 769 RVA: 0x000166FC File Offset: 0x000148FC
		public MBReadOnlyList<Clan> Clans
		{
			get
			{
				return this.CampaignObjectManager.Clans;
			}
		}

		// Token: 0x1700009C RID: 156
		// (get) Token: 0x06000302 RID: 770 RVA: 0x00016709 File Offset: 0x00014909
		public MBReadOnlyList<CharacterObject> Characters
		{
			get
			{
				return this._characters;
			}
		}

		// Token: 0x1700009D RID: 157
		// (get) Token: 0x06000303 RID: 771 RVA: 0x00016711 File Offset: 0x00014911
		public MBReadOnlyList<WorkshopType> Workshops
		{
			get
			{
				return this._workshops;
			}
		}

		// Token: 0x1700009E RID: 158
		// (get) Token: 0x06000304 RID: 772 RVA: 0x00016719 File Offset: 0x00014919
		public MBReadOnlyList<ItemModifier> ItemModifiers
		{
			get
			{
				return this._itemModifiers;
			}
		}

		// Token: 0x1700009F RID: 159
		// (get) Token: 0x06000305 RID: 773 RVA: 0x00016721 File Offset: 0x00014921
		public MBReadOnlyList<ItemModifierGroup> ItemModifierGroups
		{
			get
			{
				return this._itemModifierGroups;
			}
		}

		// Token: 0x170000A0 RID: 160
		// (get) Token: 0x06000306 RID: 774 RVA: 0x00016729 File Offset: 0x00014929
		public MBReadOnlyList<Concept> Concepts
		{
			get
			{
				return this._concepts;
			}
		}

		// Token: 0x170000A1 RID: 161
		// (get) Token: 0x06000307 RID: 775 RVA: 0x00016731 File Offset: 0x00014931
		// (set) Token: 0x06000308 RID: 776 RVA: 0x00016739 File Offset: 0x00014939
		[SaveableProperty(60)]
		public MobileParty MainParty { get; private set; }

		// Token: 0x170000A2 RID: 162
		// (get) Token: 0x06000309 RID: 777 RVA: 0x00016742 File Offset: 0x00014942
		// (set) Token: 0x0600030A RID: 778 RVA: 0x0001674A File Offset: 0x0001494A
		public PartyBase CameraFollowParty
		{
			get
			{
				return this._cameraFollowParty;
			}
			set
			{
				this._cameraFollowParty = value;
			}
		}

		// Token: 0x170000A3 RID: 163
		// (get) Token: 0x0600030B RID: 779 RVA: 0x00016753 File Offset: 0x00014953
		// (set) Token: 0x0600030C RID: 780 RVA: 0x0001675B File Offset: 0x0001495B
		[SaveableProperty(62)]
		public CampaignInformationManager CampaignInformationManager { get; set; }

		// Token: 0x170000A4 RID: 164
		// (get) Token: 0x0600030D RID: 781 RVA: 0x00016764 File Offset: 0x00014964
		// (set) Token: 0x0600030E RID: 782 RVA: 0x0001676C File Offset: 0x0001496C
		[SaveableProperty(63)]
		public VisualTrackerManager VisualTrackerManager { get; set; }

		// Token: 0x170000A5 RID: 165
		// (get) Token: 0x0600030F RID: 783 RVA: 0x00016775 File Offset: 0x00014975
		public LogEntryHistory LogEntryHistory
		{
			get
			{
				return this._logEntryHistory;
			}
		}

		// Token: 0x170000A6 RID: 166
		// (get) Token: 0x06000310 RID: 784 RVA: 0x0001677D File Offset: 0x0001497D
		// (set) Token: 0x06000311 RID: 785 RVA: 0x00016785 File Offset: 0x00014985
		public EncyclopediaManager EncyclopediaManager { get; private set; }

		// Token: 0x170000A7 RID: 167
		// (get) Token: 0x06000312 RID: 786 RVA: 0x0001678E File Offset: 0x0001498E
		// (set) Token: 0x06000313 RID: 787 RVA: 0x00016796 File Offset: 0x00014996
		public ConversationManager ConversationManager { get; private set; }

		// Token: 0x170000A8 RID: 168
		// (get) Token: 0x06000314 RID: 788 RVA: 0x0001679F File Offset: 0x0001499F
		public bool IsDay
		{
			get
			{
				return !this.IsNight;
			}
		}

		// Token: 0x170000A9 RID: 169
		// (get) Token: 0x06000315 RID: 789 RVA: 0x000167AC File Offset: 0x000149AC
		public bool IsNight
		{
			get
			{
				return CampaignTime.Now.IsNightTime;
			}
		}

		// Token: 0x06000316 RID: 790 RVA: 0x000167C6 File Offset: 0x000149C6
		internal int GeneratePartyId(PartyBase party)
		{
			int lastPartyIndex = this._lastPartyIndex;
			this._lastPartyIndex++;
			return lastPartyIndex;
		}

		// Token: 0x06000317 RID: 791 RVA: 0x000167DC File Offset: 0x000149DC
		private void LoadMapScene()
		{
			this._mapSceneWrapper = this.MapSceneCreator.CreateMapScene();
			this._mapSceneWrapper.SetSceneLevels(new List<string>
			{
				"level_1",
				"level_2",
				"level_3",
				"siege",
				"raid",
				"burned"
			});
			this._mapSceneWrapper.Load();
			Vec2 mapMinimumPosition;
			Vec2 mapMaximumPosition;
			float mapMaximumHeight;
			this._mapSceneWrapper.GetMapBorders(out mapMinimumPosition, out mapMaximumPosition, out mapMaximumHeight);
			Campaign.MapMinimumPosition = mapMinimumPosition;
			Campaign.MapMaximumPosition = mapMaximumPosition;
			Campaign.MapMaximumHeight = mapMaximumHeight;
			Campaign.MapDiagonal = Campaign.MapMinimumPosition.Distance(Campaign.MapMaximumPosition);
			Campaign.MapDiagonalSquared = Campaign.MapDiagonal * Campaign.MapDiagonal;
			Campaign.PlayerRegionSwitchCostFromLandToSea = (int)(Campaign.MapDiagonal * (float)this.Models.MapDistanceModel.RegionSwitchCostFromLandToSea * 0.2f);
			Campaign.PathFindingMaxCostLimit = Math.Max(Campaign.PlayerRegionSwitchCostFromLandToSea * 100, (int)(Campaign.MapDiagonal * 500f));
			this._mapSceneWrapper.AfterLoad();
		}

		// Token: 0x06000318 RID: 792 RVA: 0x000168F0 File Offset: 0x00014AF0
		private void InitializeCachedLists()
		{
			MBObjectManager objectManager = Game.Current.ObjectManager;
			this._characters = objectManager.GetObjectTypeList<CharacterObject>();
			this._workshops = objectManager.GetObjectTypeList<WorkshopType>();
			this._itemModifiers = objectManager.GetObjectTypeList<ItemModifier>();
			this._itemModifierGroups = objectManager.GetObjectTypeList<ItemModifierGroup>();
			this._concepts = objectManager.GetObjectTypeList<Concept>();
		}

		// Token: 0x06000319 RID: 793 RVA: 0x00016944 File Offset: 0x00014B44
		private void InitializeDefaultEquipments()
		{
			this.DeadBattleEquipment = Game.Current.ObjectManager.GetObject<MBEquipmentRoster>("default_battle_equipment_roster_neutral").DefaultEquipment;
			this.DeadCivilianEquipment = Game.Current.ObjectManager.GetObject<MBEquipmentRoster>("default_civilian_equipment_roster_neutral").DefaultEquipment;
			this.DefaultStealthEquipment = Game.Current.ObjectManager.GetObject<MBEquipmentRoster>("default_stealth_equipment_roster").DefaultEquipment;
		}

		// Token: 0x0600031A RID: 794 RVA: 0x000169B0 File Offset: 0x00014BB0
		public override void OnDestroy()
		{
			this.WaitAsyncTasks();
			GameTexts.ClearInstance();
			IMapScene mapSceneWrapper = this._mapSceneWrapper;
			if (mapSceneWrapper != null)
			{
				mapSceneWrapper.Destroy();
			}
			ConversationManager.Clear();
			MBTextManager.ClearAll();
			GameSceneDataManager.Destroy();
			this.CampaignInformationManager.DeRegisterEvents();
			ICampaignBehaviorManager campaignBehaviorManager = this._campaignBehaviorManager;
			if (campaignBehaviorManager != null)
			{
				campaignBehaviorManager.ClearBehaviors();
			}
			MBSaveLoad.OnGameDestroy();
			Campaign.Current = null;
		}

		// Token: 0x0600031B RID: 795 RVA: 0x00016A0F File Offset: 0x00014C0F
		public void InitializeSinglePlayerReferences()
		{
			this.IsSinglePlayerReferencesInitialized = true;
			this.InitializeGamePlayReferences();
		}

		// Token: 0x0600031C RID: 796 RVA: 0x00016A20 File Offset: 0x00014C20
		private void CreateLists()
		{
			this.AllPerks = MBObjectManager.Instance.GetObjectTypeList<PerkObject>();
			this.AllTraits = MBObjectManager.Instance.GetObjectTypeList<TraitObject>();
			this.AllEquipmentRosters = MBObjectManager.Instance.GetObjectTypeList<MBEquipmentRoster>();
			this.AllPolicies = MBObjectManager.Instance.GetObjectTypeList<PolicyObject>();
			this.AllBuildingTypes = MBObjectManager.Instance.GetObjectTypeList<BuildingType>();
			this.AllIssueEffects = MBObjectManager.Instance.GetObjectTypeList<IssueEffect>();
			this.AllSiegeStrategies = MBObjectManager.Instance.GetObjectTypeList<SiegeStrategy>();
			this.AllVillageTypes = MBObjectManager.Instance.GetObjectTypeList<VillageType>();
			this.AllSkillEffects = MBObjectManager.Instance.GetObjectTypeList<SkillEffect>();
			this.AllFeats = MBObjectManager.Instance.GetObjectTypeList<FeatObject>();
			this.AllSkills = MBObjectManager.Instance.GetObjectTypeList<SkillObject>();
			this.AllSiegeEngineTypes = MBObjectManager.Instance.GetObjectTypeList<SiegeEngineType>();
			this.AllItemCategories = MBObjectManager.Instance.GetObjectTypeList<ItemCategory>();
			this.AllCharacterAttributes = MBObjectManager.Instance.GetObjectTypeList<CharacterAttribute>();
			this.AllItems = MBObjectManager.Instance.GetObjectTypeList<ItemObject>();
		}

		// Token: 0x0600031D RID: 797 RVA: 0x00016B20 File Offset: 0x00014D20
		private void CheckMapUpdate()
		{
			uint sceneXmlCrc = this.MapSceneWrapper.GetSceneXmlCrc();
			uint sceneNavigationMeshCrc = this.MapSceneWrapper.GetSceneNavigationMeshCrc();
			if (sceneXmlCrc != this._campaignMapSceneXmlCrc || sceneNavigationMeshCrc != this._campaignMapSceneNavigationMeshCrc)
			{
				this.CalculateCachedValues();
				foreach (Settlement settlement in this.Settlements)
				{
					settlement.CheckPositionsForMapChangeAndUpdateIfNeeded();
				}
				foreach (MapEvent mapEvent in this.MapEventManager.MapEvents)
				{
					mapEvent.CheckPositionsForMapChangeAndUpdateIfNeeded();
				}
				foreach (Kingdom kingdom in this.Kingdoms)
				{
					foreach (Army army in kingdom.Armies)
					{
						army.CheckPositionsForMapChangeAndUpdateIfNeeded();
					}
				}
				foreach (MobileParty mobileParty in this.MobileParties)
				{
					mobileParty.CheckPositionsForMapChangeAndUpdateIfNeeded();
					mobileParty.CheckAiForMapChangeAndUpdateIfNeeded();
				}
				this._campaignMapSceneXmlCrc = sceneXmlCrc;
				this._campaignMapSceneNavigationMeshCrc = sceneNavigationMeshCrc;
			}
		}

		// Token: 0x0600031E RID: 798 RVA: 0x00016CB8 File Offset: 0x00014EB8
		private void CalculateCachedValues()
		{
			this.EstimatedMaximumLordPartySpeedExceptPlayer = 10f;
			this.EstimatedAverageLordPartySpeed = 3.36f;
			this.EstimatedAverageCaravanPartySpeed = 4.2f;
			this.EstimatedAverageVillagerPartySpeed = 3.43f;
			this.EstimatedAverageBanditPartySpeed = 3.41f;
			this.EstimatedAverageLordPartyNavalSpeed = this.EstimatedAverageLordPartySpeed * 1.2f;
			this.EstimatedAverageCaravanPartyNavalSpeed = 3.53f;
			this.EstimatedAverageVillagerPartyNavalSpeed = 4.01f;
			this.EstimatedAverageBanditPartyNavalSpeed = 3.57f;
			this.CalculateAverageDistanceBetweenTowns();
			this.CalculateAverageWage();
		}

		// Token: 0x0600031F RID: 799 RVA: 0x00016D3C File Offset: 0x00014F3C
		private void CalculateAverageWage()
		{
			float num = 0f;
			float num2 = 0f;
			foreach (CultureObject cultureObject in MBObjectManager.Instance.GetObjectTypeList<CultureObject>())
			{
				if (cultureObject.IsMainCulture)
				{
					foreach (PartyTemplateStack partyTemplateStack in cultureObject.DefaultPartyTemplate.Stacks)
					{
						int troopWage = partyTemplateStack.Character.TroopWage;
						float num3 = (float)(partyTemplateStack.MaxValue + partyTemplateStack.MinValue) * 0.5f;
						num += (float)troopWage * num3;
						num2 += num3;
					}
				}
			}
			if (num2 > 0f)
			{
				this.AverageWage = num / num2;
			}
		}

		// Token: 0x06000320 RID: 800 RVA: 0x00016E2C File Offset: 0x0001502C
		private void CalculateAverageDistanceBetweenTowns()
		{
			this._averageDistanceBetweenClosestTwoTowns = new Dictionary<MobileParty.NavigationType, float>();
			float num = 0f;
			float num2 = 0f;
			float num3 = 0f;
			int num4 = 0;
			foreach (Town town in this.AllTowns)
			{
				float num5 = float.MaxValue;
				float num6 = float.MaxValue;
				float num7 = float.MaxValue;
				foreach (Town town2 in this.AllTowns)
				{
					if (town != town2)
					{
						float distance = Campaign.Current.Models.MapDistanceModel.GetDistance(town.Settlement, town2.Settlement, false, false, MobileParty.NavigationType.Default);
						if (distance < Campaign.MapDiagonal && distance < num6)
						{
							num6 = distance;
						}
						if (town.Settlement.HasPort && town2.Settlement.HasPort)
						{
							float distance2 = Campaign.Current.Models.MapDistanceModel.GetDistance(town.Settlement, town2.Settlement, true, true, MobileParty.NavigationType.Naval);
							if (distance2 < Campaign.MapDiagonal && distance2 < num7)
							{
								num7 = distance2;
							}
						}
						float num8 = Campaign.Current.Models.MapDistanceModel.GetDistance(town.Settlement, town2.Settlement, false, false, MobileParty.NavigationType.All);
						if (town.Settlement.HasPort)
						{
							float distance3 = Campaign.Current.Models.MapDistanceModel.GetDistance(town.Settlement, town2.Settlement, true, false, MobileParty.NavigationType.All);
							if (distance3 < Campaign.MapDiagonal && distance3 < num8)
							{
								num8 = distance3;
							}
						}
						if (town2.Settlement.HasPort)
						{
							float distance4 = Campaign.Current.Models.MapDistanceModel.GetDistance(town.Settlement, town2.Settlement, false, true, MobileParty.NavigationType.All);
							if (distance4 < Campaign.MapDiagonal && distance4 < num8)
							{
								num8 = distance4;
							}
						}
						if (town.Settlement.HasPort && town2.Settlement.HasPort)
						{
							float distance5 = Campaign.Current.Models.MapDistanceModel.GetDistance(town.Settlement, town2.Settlement, true, true, MobileParty.NavigationType.All);
							if (distance5 < Campaign.MapDiagonal && distance5 < num8)
							{
								num8 = distance5;
							}
						}
						if (num8 < num5)
						{
							num5 = num8;
						}
					}
				}
				if (num5 < Campaign.MapDiagonal)
				{
					num += num5;
				}
				if (num7 < Campaign.MapDiagonal)
				{
					num2 += num7;
				}
				if (num6 < Campaign.MapDiagonal)
				{
					num3 += num6;
				}
				num4++;
			}
			this._averageDistanceBetweenClosestTwoTowns.Add(MobileParty.NavigationType.Default, num3 / (float)num4);
			this._averageDistanceBetweenClosestTwoTowns.Add(MobileParty.NavigationType.Naval, num2 / (float)num4);
			this._averageDistanceBetweenClosestTwoTowns.Add(MobileParty.NavigationType.All, num / (float)num4);
		}

		// Token: 0x06000321 RID: 801 RVA: 0x00017120 File Offset: 0x00015320
		public void InitializeGamePlayReferences()
		{
			base.CurrentGame.PlayerTroop = base.CurrentGame.ObjectManager.GetObject<CharacterObject>("main_hero");
			if (Hero.MainHero.Mother != null)
			{
				Hero.MainHero.Mother.SetHasMet();
			}
			if (Hero.MainHero.Father != null)
			{
				Hero.MainHero.Father.SetHasMet();
			}
			this.PlayerDefaultFaction = this.CampaignObjectManager.Find<Clan>("player_faction");
			Hero.MainHero.ChangeState(Hero.CharacterStates.Active);
		}

		// Token: 0x06000322 RID: 802 RVA: 0x000171A4 File Offset: 0x000153A4
		private void InitializeScenes()
		{
			foreach (ModuleInfo moduleInfo in ModuleHelper.GetActiveModules())
			{
				string str = ModuleHelper.GetModuleFullPath(moduleInfo.Id) + "ModuleData/";
				string path = str + "sp_battle_scenes.xml";
				string path2 = str + "conversation_scenes.xml";
				string path3 = str + "meeting_scenes.xml";
				if (File.Exists(path))
				{
					GameSceneDataManager.Instance.LoadSPBattleScenes(path);
				}
				if (File.Exists(path2))
				{
					GameSceneDataManager.Instance.LoadConversationScenes(path2);
				}
				if (File.Exists(path3))
				{
					GameSceneDataManager.Instance.LoadMeetingScenes(path3);
				}
			}
		}

		// Token: 0x06000323 RID: 803 RVA: 0x00017260 File Offset: 0x00015460
		public void SetLoadingParameters(Campaign.GameLoadingType gameLoadingType)
		{
			Campaign.Current = this;
			this._gameLoadingType = gameLoadingType;
			if (gameLoadingType == Campaign.GameLoadingType.SavedCampaign)
			{
				Campaign.Current.GameStarted = true;
			}
		}

		// Token: 0x06000324 RID: 804 RVA: 0x0001727E File Offset: 0x0001547E
		public void AddCampaignEventReceiver(CampaignEventReceiver receiver)
		{
			this.CampaignEventDispatcher.AddCampaignEventReceiver(receiver);
		}

		// Token: 0x06000325 RID: 805 RVA: 0x0001728C File Offset: 0x0001548C
		protected override void OnInitialize()
		{
			this.CampaignEvents = new CampaignEvents();
			this.CustomPeriodicCampaignEvents = new List<MBCampaignEvent>();
			this.CampaignEventDispatcher = new CampaignEventDispatcher(new CampaignEventReceiver[]
			{
				this.CampaignEvents,
				this.IssueManager,
				this.QuestManager
			});
			this.SandBoxManager = Game.Current.AddGameHandler<SandBoxManager>();
			this.SaveHandler = new SaveHandler();
			this.VisualCreator = new VisualCreator();
			this.GameMenuManager = new GameMenuManager();
			this._towns = new MBList<Town>();
			this._castles = new MBList<Town>();
			this._villages = new MBList<Village>();
			this._hideouts = new MBList<Hideout>();
			if (this._gameLoadingType != Campaign.GameLoadingType.Editor)
			{
				this.CreateManagers();
			}
			CampaignGameStarter campaignGameStarter = new CampaignGameStarter(this.GameMenuManager, this.ConversationManager);
			this.SandBoxManager.Initialize(campaignGameStarter);
			base.GameManager.InitializeGameStarter(base.CurrentGame, campaignGameStarter);
			GameSceneDataManager.Initialize();
			if (this._gameLoadingType == Campaign.GameLoadingType.NewCampaign || this._gameLoadingType == Campaign.GameLoadingType.SavedCampaign)
			{
				this.InitializeScenes();
			}
			base.GameManager.OnGameStart(base.CurrentGame, campaignGameStarter);
			base.CurrentGame.SetBasicModels(campaignGameStarter.Models);
			this._gameModels = base.CurrentGame.AddGameModelsManager<GameModels>(campaignGameStarter.Models);
			CampaignTime.Initialize();
			base.CurrentGame.CreateGameManager();
			if (this._gameLoadingType == Campaign.GameLoadingType.SavedCampaign)
			{
				this.InitializeDefaultCampaignObjects();
			}
			else
			{
				this.MapTimeTracker = new MapTimeTracker(this.Models.CampaignTimeModel.CampaignStartTime);
			}
			base.GameManager.BeginGameStart(base.CurrentGame);
			if (this._gameLoadingType != Campaign.GameLoadingType.SavedCampaign)
			{
				this.OnNewCampaignStart();
			}
			this.CreateLists();
			this.InitializeBasicObjectXmls();
			if (this._gameLoadingType != Campaign.GameLoadingType.SavedCampaign)
			{
				base.GameManager.OnNewCampaignStart(base.CurrentGame, campaignGameStarter);
			}
			this.SandBoxManager.OnCampaignStart(campaignGameStarter, base.GameManager, this._gameLoadingType == Campaign.GameLoadingType.SavedCampaign);
			if (this._gameLoadingType == Campaign.GameLoadingType.NewCampaign || this._gameLoadingType == Campaign.GameLoadingType.SavedCampaign)
			{
				this.DetermineSavedStats(this._gameLoadingType);
			}
			if (this._gameLoadingType != Campaign.GameLoadingType.SavedCampaign)
			{
				this.AddCampaignBehaviorManager(new CampaignBehaviorManager(campaignGameStarter.CampaignBehaviors));
				base.GameManager.OnAfterCampaignStart(base.CurrentGame);
			}
			else
			{
				base.GameManager.OnGameLoaded(base.CurrentGame, campaignGameStarter);
				this._campaignBehaviorManager.InitializeCampaignBehaviors(campaignGameStarter.CampaignBehaviors);
				this._campaignBehaviorManager.LoadBehaviorData();
				this._campaignBehaviorManager.RegisterEvents();
			}
			foreach (INonReadyObjectHandler nonReadyObjectHandler in this.GetCampaignBehaviors<INonReadyObjectHandler>())
			{
				nonReadyObjectHandler.OnBeforeNonReadyObjectsDeleted();
			}
			if (this._gameLoadingType != Campaign.GameLoadingType.Tutorial)
			{
				campaignGameStarter.UnregisterNonReadyObjects();
			}
			if (this._gameLoadingType == Campaign.GameLoadingType.SavedCampaign)
			{
				this.InitializeCampaignObjectsOnAfterLoad();
			}
			else if (this._gameLoadingType == Campaign.GameLoadingType.NewCampaign || this._gameLoadingType == Campaign.GameLoadingType.Tutorial)
			{
				this.CampaignObjectManager.InitializeOnNewGame();
			}
			this.InitializeCachedLists();
			this.InitializeDefaultEquipments();
			this.NameGenerator.Initialize();
			base.CurrentGame.OnGameStart();
			base.GameManager.OnGameInitializationFinished(base.CurrentGame);
		}

		// Token: 0x06000326 RID: 806 RVA: 0x0001759C File Offset: 0x0001579C
		private void CalculateCachedStatsOnLoad()
		{
			ItemRoster.CalculateCachedStatsOnLoad();
		}

		// Token: 0x06000327 RID: 807 RVA: 0x000175A3 File Offset: 0x000157A3
		private void InitializeBasicObjectXmls()
		{
			base.ObjectManager.LoadXML("SPCultures", false);
			base.ObjectManager.LoadXML("Concepts", false);
		}

		// Token: 0x06000328 RID: 808 RVA: 0x000175C8 File Offset: 0x000157C8
		private void InitializeDefaultCampaignObjects()
		{
			base.CurrentGame.InitializeDefaultGameObjects();
			this.DefaultItems = new DefaultItems();
			base.CurrentGame.LoadBasicFiles();
			base.ObjectManager.LoadXML("Items", false);
			base.ObjectManager.LoadXML("EquipmentRosters", false);
			base.ObjectManager.LoadXML("partyTemplates", false);
			WeaponDescription @object = MBObjectManager.Instance.GetObject<WeaponDescription>("OneHandedBastardSwordAlternative");
			if (@object != null)
			{
				@object.IsHiddenFromUI = true;
			}
			WeaponDescription object2 = MBObjectManager.Instance.GetObject<WeaponDescription>("OneHandedBastardAxeAlternative");
			if (object2 != null)
			{
				object2.IsHiddenFromUI = true;
			}
			this.DefaultIssueEffects = new DefaultIssueEffects();
			this.DefaultTraits = new DefaultTraits();
			this.DefaultPolicies = new DefaultPolicies();
			this.DefaultPerks = new DefaultPerks();
			this.DefaultBuildingTypes = new DefaultBuildingTypes();
			this.DefaultVillageTypes = new DefaultVillageTypes();
			this.DefaultSiegeStrategies = new DefaultSiegeStrategies();
			this.DefaultSkillEffects = new DefaultSkillEffects();
			this.DefaultFeats = new DefaultCulturalFeats();
			this.DefaultPersonalityTraitEffects = new DefaultPersonalityTraitEffects();
			this.DefaultFigureheads = new DefaultFigureheads();
		}

		// Token: 0x06000329 RID: 809 RVA: 0x000176D6 File Offset: 0x000158D6
		private void InitializeManagers()
		{
			this.KingdomManager = new KingdomManager();
			this.CampaignInformationManager = new CampaignInformationManager();
			this.VisualTrackerManager = new VisualTrackerManager();
			this.MapTrackerManager = new MapTrackerManager();
			this.TournamentManager = new TournamentManager();
		}

		// Token: 0x0600032A RID: 810 RVA: 0x00017710 File Offset: 0x00015910
		private void InitializeCampaignObjectsOnAfterLoad()
		{
			this.CampaignObjectManager.InitializeOnLoad();
			this.FactionManager.PreAfterLoad();
			List<PerkObject> collection = (from x in this.AllPerks
			where !x.IsTrash
			select x).ToList<PerkObject>();
			this.AllPerks = new MBReadOnlyList<PerkObject>(collection);
			this.LogEntryHistory.OnAfterLoad();
			foreach (Kingdom kingdom in this.Kingdoms)
			{
				foreach (Army army in kingdom.Armies)
				{
					army.OnAfterLoad();
				}
			}
		}

		// Token: 0x0600032B RID: 811 RVA: 0x000177F8 File Offset: 0x000159F8
		private void OnNewCampaignStart()
		{
			Game.Current.PlayerTroop = null;
			this.MapStateData = new MapStateData();
			this.InitializeDefaultCampaignObjects();
			this.MainParty = MBObjectManager.Instance.CreateObject<MobileParty>("player_party");
			this.InitializeManagers();
		}

		// Token: 0x0600032C RID: 812 RVA: 0x00017831 File Offset: 0x00015A31
		protected override void BeforeRegisterTypes(MBObjectManager objectManager)
		{
			objectManager.RegisterType<FeatObject>("feat", "Feats", 0U, true, false);
		}

		// Token: 0x0600032D RID: 813 RVA: 0x00017848 File Offset: 0x00015A48
		protected override void OnRegisterTypes(MBObjectManager objectManager)
		{
			objectManager.RegisterType<MobileParty>("MobileParty", "MobileParties", 14U, true, true);
			objectManager.RegisterType<CharacterObject>("NPCCharacter", "NPCCharacters", 16U, true, false);
			if (this.GameMode == CampaignGameMode.Tutorial)
			{
				objectManager.RegisterType<BasicCharacterObject>("NPCCharacter", "MPCharacters", 43U, true, false);
			}
			objectManager.RegisterType<CultureObject>("Culture", "SPCultures", 17U, true, false);
			objectManager.RegisterType<Clan>("Faction", "Factions", 18U, true, true);
			objectManager.RegisterType<PerkObject>("Perk", "Perks", 19U, true, false);
			objectManager.RegisterType<Kingdom>("Kingdom", "Kingdoms", 20U, true, true);
			objectManager.RegisterType<TraitObject>("Trait", "Traits", 21U, true, false);
			objectManager.RegisterType<VillageType>("VillageType", "VillageTypes", 22U, true, false);
			objectManager.RegisterType<BuildingType>("BuildingType", "BuildingTypes", 23U, true, false);
			objectManager.RegisterType<PartyTemplateObject>("PartyTemplate", "partyTemplates", 24U, true, false);
			objectManager.RegisterType<Settlement>("Settlement", "Settlements", 25U, true, false);
			objectManager.RegisterType<WorkshopType>("WorkshopType", "WorkshopTypes", 26U, true, false);
			objectManager.RegisterType<Village>("Village", "Components", 27U, true, false);
			objectManager.RegisterType<Hideout>("Hideout", "Components", 30U, true, false);
			objectManager.RegisterType<Town>("Town", "Components", 31U, true, false);
			objectManager.RegisterType<Hero>("Hero", "Heroes", 32U, true, true);
			objectManager.RegisterType<MenuContext>("MenuContext", "MenuContexts", 35U, true, false);
			objectManager.RegisterType<PolicyObject>("Policy", "Policies", 36U, true, false);
			objectManager.RegisterType<Concept>("Concept", "Concepts", 37U, true, false);
			objectManager.RegisterType<IssueEffect>("IssueEffect", "IssueEffects", 39U, true, false);
			objectManager.RegisterType<SiegeStrategy>("SiegeStrategy", "SiegeStrategies", 40U, true, false);
			objectManager.RegisterType<SkillEffect>("SkillEffect", "SkillEffects", 53U, true, false);
			objectManager.RegisterType<LocationComplexTemplate>("LocationComplexTemplate", "LocationComplexTemplates", 42U, true, false);
			objectManager.RegisterType<RetirementSettlementComponent>("RetirementSettlementComponent", "Components", 56U, true, false);
			objectManager.RegisterType<MissionShipObject>("MissionShip", "MissionShips", 57U, true, false);
			objectManager.RegisterType<ShipHull>("ShipHull", "ShipHulls", 58U, true, false);
			objectManager.RegisterType<ShipSlot>("ShipSlot", "ShipSlots", 59U, true, false);
			objectManager.RegisterType<ShipUpgradePiece>("ShipUpgradePiece", "ShipUpgradePieces", 60U, true, false);
			objectManager.RegisterType<Incident>("Incident", "Incidents", 62U, true, false);
			objectManager.RegisterType<Figurehead>("Figurehead", "Figureheads", 63U, true, false);
			objectManager.RegisterType<ShipPhysicsReference>("ShipPhysicsReference", "ShipPhysicsReferences", 64U, true, false);
			objectManager.RegisterType<TraitEffectObject>("trait_effect", "TraitEffects", 65U, true, false);
		}

		// Token: 0x0600032E RID: 814 RVA: 0x00017AF2 File Offset: 0x00015CF2
		private void CreateManagers()
		{
			this.EncyclopediaManager = new EncyclopediaManager();
			this.ConversationManager = new ConversationManager();
			this.NameGenerator = new NameGenerator();
			this.SkillLevelingManager = new DefaultSkillLevelingManager();
		}

		// Token: 0x0600032F RID: 815 RVA: 0x00017B20 File Offset: 0x00015D20
		private void OnNewGameCreated(CampaignGameStarter gameStarter)
		{
			this.OnNewGameCreatedInternal();
			GameManagerBase gameManager = base.GameManager;
			if (gameManager != null)
			{
				gameManager.OnNewGameCreated(base.CurrentGame, gameStarter);
			}
			CampaignEventDispatcher.Instance.OnNewGameCreated(gameStarter);
			this.OnAfterNewGameCreatedInternal();
		}

		// Token: 0x06000330 RID: 816 RVA: 0x00017B54 File Offset: 0x00015D54
		private void OnNewGameCreatedInternal()
		{
			this.UniqueGameId = MiscHelper.GenerateCampaignId(12);
			this._newGameVersion = MBSaveLoad.CurrentVersion.ToString();
			this.PlatformID = ApplicationPlatform.CurrentPlatform.ToString();
			this.PlayerTraitDeveloper = new PropertyOwner<PropertyObject>();
			TraitLevelingHelper.UpdateTraitXPAccordingToTraitLevels();
			this.TimeControlMode = CampaignTimeControlMode.Stop;
			this._campaignEntitySystem = new EntitySystem<CampaignEntityComponent>();
			this.SiegeEventManager = new SiegeEventManager();
			this.MapEventManager = new MapEventManager();
			this.MinSettlementX = float.MaxValue;
			this.MinSettlementY = float.MaxValue;
			this.MaxSettlementX = float.MinValue;
			this.MaxSettlementY = float.MinValue;
			foreach (Settlement settlement in Settlement.All)
			{
				if (settlement.Position.X < this.MinSettlementX)
				{
					this.MinSettlementX = settlement.Position.X;
				}
				if (settlement.Position.Y < this.MinSettlementY)
				{
					this.MinSettlementY = settlement.Position.Y;
				}
				if (settlement.Position.X > this.MaxSettlementX)
				{
					this.MaxSettlementX = settlement.Position.X;
				}
				if (settlement.Position.Y > this.MaxSettlementY)
				{
					this.MaxSettlementY = settlement.Position.Y;
				}
			}
			this.CampaignBehaviorManager.RegisterEvents();
			this.CameraFollowParty = this.MainParty.Party;
		}

		// Token: 0x06000331 RID: 817 RVA: 0x00017D14 File Offset: 0x00015F14
		private void OnAfterNewGameCreatedInternal()
		{
			Hero.MainHero.ChangeState(Hero.CharacterStates.Active);
			this._playerFormationPreferences = new Dictionary<CharacterObject, FormationClass>();
			this.PlayerFormationPreferences = this._playerFormationPreferences.GetReadOnlyDictionary<CharacterObject, FormationClass>();
		}

		// Token: 0x06000332 RID: 818 RVA: 0x00017D40 File Offset: 0x00015F40
		protected override void DoLoadingForGameType(GameTypeLoadingStates gameTypeLoadingState, out GameTypeLoadingStates nextState)
		{
			nextState = GameTypeLoadingStates.None;
			switch (gameTypeLoadingState)
			{
			case GameTypeLoadingStates.InitializeFirstStep:
				base.CurrentGame.Initialize();
				nextState = GameTypeLoadingStates.WaitSecondStep;
				return;
			case GameTypeLoadingStates.WaitSecondStep:
				nextState = GameTypeLoadingStates.LoadVisualsThirdState;
				return;
			case GameTypeLoadingStates.LoadVisualsThirdState:
				if (this.GameMode == CampaignGameMode.Campaign)
				{
					this.LoadMapScene();
				}
				nextState = GameTypeLoadingStates.PostInitializeFourthState;
				return;
			case GameTypeLoadingStates.PostInitializeFourthState:
			{
				CampaignGameStarter gameStarter = this.SandBoxManager.GameStarter;
				if (this._gameLoadingType == Campaign.GameLoadingType.SavedCampaign)
				{
					this.CheckMapUpdate();
					this.OnDataLoadFinished(gameStarter);
					this.CalculateCachedValues();
					this.CalculateCachedStatsOnLoad();
					base.GameManager.OnAfterGameLoaded(base.CurrentGame);
					this.OnGameLoaded(gameStarter);
					this.OnSessionStart(gameStarter);
					foreach (Hero hero in Hero.AllAliveHeroes)
					{
						hero.CheckInvalidEquipmentsAndReplaceIfNeeded();
					}
					using (List<Hero>.Enumerator enumerator = Hero.DeadOrDisabledHeroes.GetEnumerator())
					{
						while (enumerator.MoveNext())
						{
							Hero hero2 = enumerator.Current;
							hero2.CheckInvalidEquipmentsAndReplaceIfNeeded();
						}
						goto IL_19D;
					}
				}
				if (this._gameLoadingType == Campaign.GameLoadingType.NewCampaign)
				{
					this._campaignMapSceneXmlCrc = this.MapSceneWrapper.GetSceneXmlCrc();
					this._campaignMapSceneNavigationMeshCrc = this.MapSceneWrapper.GetSceneNavigationMeshCrc();
					this.OnDataLoadFinished(gameStarter);
					this.CalculateCachedValues();
					MBSaveLoad.OnNewGame();
					this.InitializeMainParty();
					foreach (Settlement settlement in Settlement.All)
					{
						settlement.OnGameCreated();
					}
					MBObjectManager.Instance.RemoveTemporaryTypes();
					this.OnNewGameCreated(gameStarter);
					this.OnSessionStart(gameStarter);
					Debug.Print("Finished starting a new game.", 0, Debug.DebugColor.White, 17592186044416UL);
				}
				IL_19D:
				base.GameManager.OnAfterGameInitializationFinished(base.CurrentGame, gameStarter);
				return;
			}
			default:
				return;
			}
		}

		// Token: 0x06000333 RID: 819 RVA: 0x00017F24 File Offset: 0x00016124
		private void DetermineSavedStats(Campaign.GameLoadingType gameLoadingType)
		{
			if (this._previouslyUsedModules == null)
			{
				this._previouslyUsedModules = new MBList<string>();
			}
			if (this._usedGameVersions == null)
			{
				this._usedGameVersions = new MBList<string>();
			}
			string text = MBSaveLoad.CurrentVersion.ToString();
			string text2 = string.Join(MBSaveLoad.ModuleCodeSeperator.ToString(), from x in ModuleHelper.GetActiveModules()
			select x.Id + MBSaveLoad.ModuleVersionSeperator.ToString() + x.Version);
			if (this._usedGameVersions.Count <= 0 || this._usedGameVersions.Last<string>() != text)
			{
				this._usedGameVersions.Add(text);
			}
			if (this._previouslyUsedModules.LastOrDefault<string>() != text2)
			{
				this._previouslyUsedModules.Add(text2);
			}
		}

		// Token: 0x06000334 RID: 820 RVA: 0x00017FF3 File Offset: 0x000161F3
		public override void OnMissionIsStarting(string missionName, MissionInitializerRecord rec)
		{
			if (rec.PlayingInCampaignMode)
			{
				CampaignEventDispatcher.Instance.BeforeMissionOpened();
			}
		}

		// Token: 0x06000335 RID: 821 RVA: 0x00018007 File Offset: 0x00016207
		public override void InitializeParameters()
		{
			ManagedParameters.Instance.Initialize(ModuleHelper.GetXmlPath("Native", "managed_campaign_parameters"));
		}

		// Token: 0x06000336 RID: 822 RVA: 0x00018022 File Offset: 0x00016222
		public void SetTimeControlModeLock(bool isLocked)
		{
			this.TimeControlModeLock = isLocked;
		}

		// Token: 0x170000AA RID: 170
		// (get) Token: 0x06000337 RID: 823 RVA: 0x0001802B File Offset: 0x0001622B
		public override bool IsPartyWindowAccessibleAtMission
		{
			get
			{
				return this.GameMode == CampaignGameMode.Tutorial;
			}
		}

		// Token: 0x170000AB RID: 171
		// (get) Token: 0x06000338 RID: 824 RVA: 0x00018036 File Offset: 0x00016236
		internal MBReadOnlyList<Town> AllTowns
		{
			get
			{
				return this._towns;
			}
		}

		// Token: 0x170000AC RID: 172
		// (get) Token: 0x06000339 RID: 825 RVA: 0x0001803E File Offset: 0x0001623E
		internal MBReadOnlyList<Town> AllCastles
		{
			get
			{
				return this._castles;
			}
		}

		// Token: 0x170000AD RID: 173
		// (get) Token: 0x0600033A RID: 826 RVA: 0x00018046 File Offset: 0x00016246
		internal MBReadOnlyList<Village> AllVillages
		{
			get
			{
				return this._villages;
			}
		}

		// Token: 0x170000AE RID: 174
		// (get) Token: 0x0600033B RID: 827 RVA: 0x0001804E File Offset: 0x0001624E
		internal MBReadOnlyList<Hideout> AllHideouts
		{
			get
			{
				return this._hideouts;
			}
		}

		// Token: 0x0600033C RID: 828 RVA: 0x00018058 File Offset: 0x00016258
		public void OnPlayerCharacterChanged(out bool isMainPartyChanged)
		{
			isMainPartyChanged = false;
			if (MobileParty.MainParty != Hero.MainHero.PartyBelongedTo)
			{
				isMainPartyChanged = true;
			}
			this.MainParty = Hero.MainHero.PartyBelongedTo;
			if (Hero.MainHero.CurrentSettlement != null && !Hero.MainHero.IsPrisoner)
			{
				if (this.MainParty == null)
				{
					LeaveSettlementAction.ApplyForCharacterOnly(Hero.MainHero);
				}
				else
				{
					LeaveSettlementAction.ApplyForParty(this.MainParty);
				}
			}
			if (Hero.MainHero.IsFugitive)
			{
				Hero.MainHero.ChangeState(Hero.CharacterStates.Active);
			}
			this.PlayerTraitDeveloper = new PropertyOwner<PropertyObject>();
			TraitLevelingHelper.UpdateTraitXPAccordingToTraitLevels();
			if (this.MainParty == null)
			{
				this.MainParty = MobileParty.CreateParty("player_party_" + Hero.MainHero.StringId, null);
				LordPartyComponent.ConvertPartyToLordParty(this.MainParty, Hero.MainHero, Hero.MainHero);
				isMainPartyChanged = true;
				CampaignVec2 position;
				if (Hero.MainHero.IsPrisoner)
				{
					this.MainParty.RemovePartyLeader();
					PartyBase partyBelongedToAsPrisoner = Hero.MainHero.PartyBelongedToAsPrisoner;
					if (partyBelongedToAsPrisoner.IsMobile)
					{
						position = partyBelongedToAsPrisoner.MobileParty.Position;
					}
					else
					{
						position = partyBelongedToAsPrisoner.Settlement.GatePosition;
					}
					this.MainParty.IsActive = false;
				}
				else
				{
					CampaignVec2 campaignPosition = Hero.MainHero.GetCampaignPosition();
					position = ((campaignPosition.IsValid() && campaignPosition != CampaignVec2.Zero) ? campaignPosition : SettlementHelper.GetBestSettlementToSpawnAround(Hero.MainHero).GatePosition);
					this.MainParty.IsActive = true;
					this.MainParty.MemberRoster.AddToCounts(Hero.MainHero.CharacterObject, 1, true, 0, 0, true, -1);
				}
				this.MainParty.InitializeMobilePartyAtPosition(position);
			}
			PartyBase.MainParty.ItemRoster.UpdateVersion();
			PartyBase.MainParty.MemberRoster.UpdateVersion();
			PartyBase.MainParty.PrisonRoster.UpdateVersion();
			if (MobileParty.MainParty.IsActive)
			{
				PartyBase.MainParty.SetAsCameraFollowParty();
			}
			if (Hero.MainHero.Mother != null)
			{
				Hero.MainHero.Mother.SetHasMet();
			}
			if (Hero.MainHero.Father != null)
			{
				Hero.MainHero.Father.SetHasMet();
			}
			this.MainParty.SetWagePaymentLimit(Campaign.Current.Models.PartyWageModel.MaxWagePaymentLimit);
		}

		// Token: 0x0600033D RID: 829 RVA: 0x00018284 File Offset: 0x00016484
		public void SetPlayerFormationPreference(CharacterObject character, FormationClass formation)
		{
			if (!this._playerFormationPreferences.ContainsKey(character))
			{
				this._playerFormationPreferences.Add(character, formation);
				return;
			}
			this._playerFormationPreferences[character] = formation;
		}

		// Token: 0x0600033E RID: 830 RVA: 0x000182AF File Offset: 0x000164AF
		public override void OnStateChanged(GameState oldState)
		{
		}

		// Token: 0x0600033F RID: 831 RVA: 0x000182B1 File Offset: 0x000164B1
		public void UnlockFigurehead(Figurehead figurehead)
		{
			this.UnlockedFigureheadsByMainHero.Add(figurehead);
			CampaignEventDispatcher.Instance.OnFigureheadUnlocked(figurehead);
		}

		// Token: 0x170000AF RID: 175
		// (get) Token: 0x06000340 RID: 832 RVA: 0x000182CA File Offset: 0x000164CA
		// (set) Token: 0x06000341 RID: 833 RVA: 0x000182D2 File Offset: 0x000164D2
		[SaveableProperty(68)]
		public PropertyOwner<PropertyObject> PlayerTraitDeveloper { get; private set; }

		// Token: 0x170000B0 RID: 176
		// (get) Token: 0x06000342 RID: 834 RVA: 0x000182DB File Offset: 0x000164DB
		// (set) Token: 0x06000343 RID: 835 RVA: 0x000182E3 File Offset: 0x000164E3
		[SaveableProperty(98)]
		public PlayerDataForNavalAutoTravel PlayerDataForNavalAutoTravel { get; set; }

		// Token: 0x06000344 RID: 836 RVA: 0x000182EC File Offset: 0x000164EC
		internal static void AutoGeneratedStaticCollectObjectsCampaign(object o, List<object> collectedObjects)
		{
			((Campaign)o).AutoGeneratedInstanceCollectObjects(collectedObjects);
		}

		// Token: 0x06000345 RID: 837 RVA: 0x000182FC File Offset: 0x000164FC
		protected override void AutoGeneratedInstanceCollectObjects(List<object> collectedObjects)
		{
			base.AutoGeneratedInstanceCollectObjects(collectedObjects);
			collectedObjects.Add(this.Options);
			collectedObjects.Add(this.TournamentManager);
			collectedObjects.Add(this.UnlockedFigureheadsByMainHero);
			collectedObjects.Add(this.KingdomManager);
			collectedObjects.Add(this._campaignPeriodicEventManager);
			collectedObjects.Add(this._previouslyUsedModules);
			collectedObjects.Add(this._usedGameVersions);
			collectedObjects.Add(this._campaignBehaviorManager);
			collectedObjects.Add(this._customManagers);
			collectedObjects.Add(this._cameraFollowParty);
			collectedObjects.Add(this._logEntryHistory);
			collectedObjects.Add(this._playerFormationPreferences);
			collectedObjects.Add(this.CampaignObjectManager);
			collectedObjects.Add(this.QuestManager);
			collectedObjects.Add(this.IssueManager);
			collectedObjects.Add(this.IncidentManager);
			collectedObjects.Add(this.FactionManager);
			collectedObjects.Add(this.CharacterRelationManager);
			collectedObjects.Add(this.Romance);
			collectedObjects.Add(this.PlayerCaptivity);
			collectedObjects.Add(this.PlayerDefaultFaction);
			collectedObjects.Add(this.MapStateData);
			collectedObjects.Add(this.MapTimeTracker);
			collectedObjects.Add(this.SiegeEventManager);
			collectedObjects.Add(this.MapEventManager);
			collectedObjects.Add(this.MapTrackerManager);
			collectedObjects.Add(this.PlayerEncounter);
			collectedObjects.Add(this.BarterManager);
			collectedObjects.Add(this.MainParty);
			collectedObjects.Add(this.CampaignInformationManager);
			collectedObjects.Add(this.VisualTrackerManager);
			collectedObjects.Add(this.PlayerTraitDeveloper);
			collectedObjects.Add(this.PlayerDataForNavalAutoTravel);
		}

		// Token: 0x06000346 RID: 838 RVA: 0x0001849C File Offset: 0x0001669C
		internal static object AutoGeneratedGetMemberValueEnabledCheatsBefore(object o)
		{
			return ((Campaign)o).EnabledCheatsBefore;
		}

		// Token: 0x06000347 RID: 839 RVA: 0x000184AE File Offset: 0x000166AE
		internal static object AutoGeneratedGetMemberValuePlatformID(object o)
		{
			return ((Campaign)o).PlatformID;
		}

		// Token: 0x06000348 RID: 840 RVA: 0x000184BB File Offset: 0x000166BB
		internal static object AutoGeneratedGetMemberValueUniqueGameId(object o)
		{
			return ((Campaign)o).UniqueGameId;
		}

		// Token: 0x06000349 RID: 841 RVA: 0x000184C8 File Offset: 0x000166C8
		internal static object AutoGeneratedGetMemberValueCampaignObjectManager(object o)
		{
			return ((Campaign)o).CampaignObjectManager;
		}

		// Token: 0x0600034A RID: 842 RVA: 0x000184D5 File Offset: 0x000166D5
		internal static object AutoGeneratedGetMemberValueIsCraftingEnabled(object o)
		{
			return ((Campaign)o).IsCraftingEnabled;
		}

		// Token: 0x0600034B RID: 843 RVA: 0x000184E7 File Offset: 0x000166E7
		internal static object AutoGeneratedGetMemberValueIsBannerEditorEnabled(object o)
		{
			return ((Campaign)o).IsBannerEditorEnabled;
		}

		// Token: 0x0600034C RID: 844 RVA: 0x000184F9 File Offset: 0x000166F9
		internal static object AutoGeneratedGetMemberValueIsFaceGenEnabled(object o)
		{
			return ((Campaign)o).IsFaceGenEnabled;
		}

		// Token: 0x0600034D RID: 845 RVA: 0x0001850B File Offset: 0x0001670B
		internal static object AutoGeneratedGetMemberValueQuestManager(object o)
		{
			return ((Campaign)o).QuestManager;
		}

		// Token: 0x0600034E RID: 846 RVA: 0x00018518 File Offset: 0x00016718
		internal static object AutoGeneratedGetMemberValueIssueManager(object o)
		{
			return ((Campaign)o).IssueManager;
		}

		// Token: 0x0600034F RID: 847 RVA: 0x00018525 File Offset: 0x00016725
		internal static object AutoGeneratedGetMemberValueIncidentManager(object o)
		{
			return ((Campaign)o).IncidentManager;
		}

		// Token: 0x06000350 RID: 848 RVA: 0x00018532 File Offset: 0x00016732
		internal static object AutoGeneratedGetMemberValueFactionManager(object o)
		{
			return ((Campaign)o).FactionManager;
		}

		// Token: 0x06000351 RID: 849 RVA: 0x0001853F File Offset: 0x0001673F
		internal static object AutoGeneratedGetMemberValueCharacterRelationManager(object o)
		{
			return ((Campaign)o).CharacterRelationManager;
		}

		// Token: 0x06000352 RID: 850 RVA: 0x0001854C File Offset: 0x0001674C
		internal static object AutoGeneratedGetMemberValueRomance(object o)
		{
			return ((Campaign)o).Romance;
		}

		// Token: 0x06000353 RID: 851 RVA: 0x00018559 File Offset: 0x00016759
		internal static object AutoGeneratedGetMemberValuePlayerCaptivity(object o)
		{
			return ((Campaign)o).PlayerCaptivity;
		}

		// Token: 0x06000354 RID: 852 RVA: 0x00018566 File Offset: 0x00016766
		internal static object AutoGeneratedGetMemberValuePlayerDefaultFaction(object o)
		{
			return ((Campaign)o).PlayerDefaultFaction;
		}

		// Token: 0x06000355 RID: 853 RVA: 0x00018573 File Offset: 0x00016773
		internal static object AutoGeneratedGetMemberValueMapStateData(object o)
		{
			return ((Campaign)o).MapStateData;
		}

		// Token: 0x06000356 RID: 854 RVA: 0x00018580 File Offset: 0x00016780
		internal static object AutoGeneratedGetMemberValueMapTimeTracker(object o)
		{
			return ((Campaign)o).MapTimeTracker;
		}

		// Token: 0x06000357 RID: 855 RVA: 0x0001858D File Offset: 0x0001678D
		internal static object AutoGeneratedGetMemberValueGameMode(object o)
		{
			return ((Campaign)o).GameMode;
		}

		// Token: 0x06000358 RID: 856 RVA: 0x0001859F File Offset: 0x0001679F
		internal static object AutoGeneratedGetMemberValuePlayerProgress(object o)
		{
			return ((Campaign)o).PlayerProgress;
		}

		// Token: 0x06000359 RID: 857 RVA: 0x000185B1 File Offset: 0x000167B1
		internal static object AutoGeneratedGetMemberValueSiegeEventManager(object o)
		{
			return ((Campaign)o).SiegeEventManager;
		}

		// Token: 0x0600035A RID: 858 RVA: 0x000185BE File Offset: 0x000167BE
		internal static object AutoGeneratedGetMemberValueMapEventManager(object o)
		{
			return ((Campaign)o).MapEventManager;
		}

		// Token: 0x0600035B RID: 859 RVA: 0x000185CB File Offset: 0x000167CB
		internal static object AutoGeneratedGetMemberValueMapTrackerManager(object o)
		{
			return ((Campaign)o).MapTrackerManager;
		}

		// Token: 0x0600035C RID: 860 RVA: 0x000185D8 File Offset: 0x000167D8
		internal static object AutoGeneratedGetMemberValue_curMapFrame(object o)
		{
			return ((Campaign)o)._curMapFrame;
		}

		// Token: 0x0600035D RID: 861 RVA: 0x000185EA File Offset: 0x000167EA
		internal static object AutoGeneratedGetMemberValuePlayerEncounter(object o)
		{
			return ((Campaign)o).PlayerEncounter;
		}

		// Token: 0x0600035E RID: 862 RVA: 0x000185F7 File Offset: 0x000167F7
		internal static object AutoGeneratedGetMemberValueBarterManager(object o)
		{
			return ((Campaign)o).BarterManager;
		}

		// Token: 0x0600035F RID: 863 RVA: 0x00018604 File Offset: 0x00016804
		internal static object AutoGeneratedGetMemberValueIsMainHeroDisguised(object o)
		{
			return ((Campaign)o).IsMainHeroDisguised;
		}

		// Token: 0x06000360 RID: 864 RVA: 0x00018616 File Offset: 0x00016816
		internal static object AutoGeneratedGetMemberValueMainParty(object o)
		{
			return ((Campaign)o).MainParty;
		}

		// Token: 0x06000361 RID: 865 RVA: 0x00018623 File Offset: 0x00016823
		internal static object AutoGeneratedGetMemberValueCampaignInformationManager(object o)
		{
			return ((Campaign)o).CampaignInformationManager;
		}

		// Token: 0x06000362 RID: 866 RVA: 0x00018630 File Offset: 0x00016830
		internal static object AutoGeneratedGetMemberValueVisualTrackerManager(object o)
		{
			return ((Campaign)o).VisualTrackerManager;
		}

		// Token: 0x06000363 RID: 867 RVA: 0x0001863D File Offset: 0x0001683D
		internal static object AutoGeneratedGetMemberValuePlayerTraitDeveloper(object o)
		{
			return ((Campaign)o).PlayerTraitDeveloper;
		}

		// Token: 0x06000364 RID: 868 RVA: 0x0001864A File Offset: 0x0001684A
		internal static object AutoGeneratedGetMemberValuePlayerDataForNavalAutoTravel(object o)
		{
			return ((Campaign)o).PlayerDataForNavalAutoTravel;
		}

		// Token: 0x06000365 RID: 869 RVA: 0x00018657 File Offset: 0x00016857
		internal static object AutoGeneratedGetMemberValueOptions(object o)
		{
			return ((Campaign)o).Options;
		}

		// Token: 0x06000366 RID: 870 RVA: 0x00018664 File Offset: 0x00016864
		internal static object AutoGeneratedGetMemberValueTournamentManager(object o)
		{
			return ((Campaign)o).TournamentManager;
		}

		// Token: 0x06000367 RID: 871 RVA: 0x00018671 File Offset: 0x00016871
		internal static object AutoGeneratedGetMemberValueIsSinglePlayerReferencesInitialized(object o)
		{
			return ((Campaign)o).IsSinglePlayerReferencesInitialized;
		}

		// Token: 0x06000368 RID: 872 RVA: 0x00018683 File Offset: 0x00016883
		internal static object AutoGeneratedGetMemberValueLastTimeControlMode(object o)
		{
			return ((Campaign)o).LastTimeControlMode;
		}

		// Token: 0x06000369 RID: 873 RVA: 0x00018695 File Offset: 0x00016895
		internal static object AutoGeneratedGetMemberValueMainHeroIllDays(object o)
		{
			return ((Campaign)o).MainHeroIllDays;
		}

		// Token: 0x0600036A RID: 874 RVA: 0x000186A7 File Offset: 0x000168A7
		internal static object AutoGeneratedGetMemberValueUnlockedFigureheadsByMainHero(object o)
		{
			return ((Campaign)o).UnlockedFigureheadsByMainHero;
		}

		// Token: 0x0600036B RID: 875 RVA: 0x000186B4 File Offset: 0x000168B4
		internal static object AutoGeneratedGetMemberValueKingdomManager(object o)
		{
			return ((Campaign)o).KingdomManager;
		}

		// Token: 0x0600036C RID: 876 RVA: 0x000186C1 File Offset: 0x000168C1
		internal static object AutoGeneratedGetMemberValue_campaignPeriodicEventManager(object o)
		{
			return ((Campaign)o)._campaignPeriodicEventManager;
		}

		// Token: 0x0600036D RID: 877 RVA: 0x000186CE File Offset: 0x000168CE
		internal static object AutoGeneratedGetMemberValue_isMainPartyWaiting(object o)
		{
			return ((Campaign)o)._isMainPartyWaiting;
		}

		// Token: 0x0600036E RID: 878 RVA: 0x000186E0 File Offset: 0x000168E0
		internal static object AutoGeneratedGetMemberValue_newGameVersion(object o)
		{
			return ((Campaign)o)._newGameVersion;
		}

		// Token: 0x0600036F RID: 879 RVA: 0x000186ED File Offset: 0x000168ED
		internal static object AutoGeneratedGetMemberValue_previouslyUsedModules(object o)
		{
			return ((Campaign)o)._previouslyUsedModules;
		}

		// Token: 0x06000370 RID: 880 RVA: 0x000186FA File Offset: 0x000168FA
		internal static object AutoGeneratedGetMemberValue_campaignMapSceneXmlCrc(object o)
		{
			return ((Campaign)o)._campaignMapSceneXmlCrc;
		}

		// Token: 0x06000371 RID: 881 RVA: 0x0001870C File Offset: 0x0001690C
		internal static object AutoGeneratedGetMemberValue_campaignMapSceneNavigationMeshCrc(object o)
		{
			return ((Campaign)o)._campaignMapSceneNavigationMeshCrc;
		}

		// Token: 0x06000372 RID: 882 RVA: 0x0001871E File Offset: 0x0001691E
		internal static object AutoGeneratedGetMemberValue_usedGameVersions(object o)
		{
			return ((Campaign)o)._usedGameVersions;
		}

		// Token: 0x06000373 RID: 883 RVA: 0x0001872B File Offset: 0x0001692B
		internal static object AutoGeneratedGetMemberValue_campaignBehaviorManager(object o)
		{
			return ((Campaign)o)._campaignBehaviorManager;
		}

		// Token: 0x06000374 RID: 884 RVA: 0x00018738 File Offset: 0x00016938
		internal static object AutoGeneratedGetMemberValue_customManagers(object o)
		{
			return ((Campaign)o)._customManagers;
		}

		// Token: 0x06000375 RID: 885 RVA: 0x00018745 File Offset: 0x00016945
		internal static object AutoGeneratedGetMemberValue_lastPartyIndex(object o)
		{
			return ((Campaign)o)._lastPartyIndex;
		}

		// Token: 0x06000376 RID: 886 RVA: 0x00018757 File Offset: 0x00016957
		internal static object AutoGeneratedGetMemberValue_cameraFollowParty(object o)
		{
			return ((Campaign)o)._cameraFollowParty;
		}

		// Token: 0x06000377 RID: 887 RVA: 0x00018764 File Offset: 0x00016964
		internal static object AutoGeneratedGetMemberValue_logEntryHistory(object o)
		{
			return ((Campaign)o)._logEntryHistory;
		}

		// Token: 0x06000378 RID: 888 RVA: 0x00018771 File Offset: 0x00016971
		internal static object AutoGeneratedGetMemberValue_playerFormationPreferences(object o)
		{
			return ((Campaign)o)._playerFormationPreferences;
		}

		// Token: 0x0400003A RID: 58
		public const float ConfigTimeMultiplier = 0.25f;

		// Token: 0x0400003B RID: 59
		private EntitySystem<CampaignEntityComponent> _campaignEntitySystem;

		// Token: 0x04000041 RID: 65
		public static int PlayerRegionSwitchCostFromLandToSea;

		// Token: 0x04000042 RID: 66
		public static int PathFindingMaxCostLimit;

		// Token: 0x04000043 RID: 67
		public ITask CampaignLateAITickTask;

		// Token: 0x04000044 RID: 68
		[SaveableField(210)]
		private CampaignPeriodicEventManager _campaignPeriodicEventManager;

		// Token: 0x04000045 RID: 69
		private Dictionary<MobileParty.NavigationType, float> _averageDistanceBetweenClosestTwoTowns;

		// Token: 0x04000047 RID: 71
		[SaveableField(53)]
		private bool _isMainPartyWaiting;

		// Token: 0x04000048 RID: 72
		[SaveableField(344)]
		private string _newGameVersion;

		// Token: 0x04000049 RID: 73
		[SaveableField(78)]
		private MBList<string> _previouslyUsedModules;

		// Token: 0x0400004A RID: 74
		[SaveableField(85)]
		private uint _campaignMapSceneXmlCrc;

		// Token: 0x0400004B RID: 75
		[SaveableField(86)]
		private uint _campaignMapSceneNavigationMeshCrc;

		// Token: 0x0400004C RID: 76
		[SaveableField(81)]
		private MBList<string> _usedGameVersions;

		// Token: 0x04000052 RID: 82
		[SaveableField(7)]
		private ICampaignBehaviorManager _campaignBehaviorManager;

		// Token: 0x04000054 RID: 84
		private CampaignTickCacheDataStore _tickData;

		// Token: 0x04000055 RID: 85
		[SaveableField(2)]
		public readonly CampaignOptions Options;

		// Token: 0x04000056 RID: 86
		public MBReadOnlyDictionary<CharacterObject, FormationClass> PlayerFormationPreferences;

		// Token: 0x04000057 RID: 87
		[SaveableField(13)]
		public ITournamentManager TournamentManager;

		// Token: 0x04000058 RID: 88
		public float MinSettlementX;

		// Token: 0x04000059 RID: 89
		public float MaxSettlementX;

		// Token: 0x0400005A RID: 90
		public float MinSettlementY;

		// Token: 0x0400005B RID: 91
		public float MaxSettlementY;

		// Token: 0x0400005C RID: 92
		[SaveableField(27)]
		public bool IsSinglePlayerReferencesInitialized;

		// Token: 0x0400005D RID: 93
		private LocatorGrid<MobileParty> _mobilePartyLocator;

		// Token: 0x0400005E RID: 94
		private LocatorGrid<Settlement> _settlementLocator;

		// Token: 0x0400005F RID: 95
		private GameModels _gameModels;

		// Token: 0x04000062 RID: 98
		[SaveableField(31)]
		public CampaignTimeControlMode LastTimeControlMode = CampaignTimeControlMode.UnstoppablePlay;

		// Token: 0x04000063 RID: 99
		private IMapScene _mapSceneWrapper;

		// Token: 0x04000064 RID: 100
		public bool GameStarted;

		// Token: 0x04000066 RID: 102
		private Campaign.GameLoadingType _gameLoadingType;

		// Token: 0x04000067 RID: 103
		public ConversationContext CurrentConversationContext;

		// Token: 0x04000068 RID: 104
		[CachedData]
		private float _dt;

		// Token: 0x0400006C RID: 108
		private CampaignTimeControlMode _timeControlMode;

		// Token: 0x0400006D RID: 109
		public int CurrentTickCount;

		// Token: 0x0400009D RID: 157
		[SaveableField(30)]
		public int MainHeroIllDays = -1;

		// Token: 0x040000A8 RID: 168
		private bool _wasPlayerAnchorMovingToPoint;

		// Token: 0x040000AB RID: 171
		[SaveableField(42)]
		private List<ICustomSystemManager> _customManagers = new List<ICustomSystemManager>();

		// Token: 0x040000AF RID: 175
		private MBCampaignEvent _dailyTickEvent;

		// Token: 0x040000B0 RID: 176
		private MBCampaignEvent _hourlyTickEvent;

		// Token: 0x040000B1 RID: 177
		private MBCampaignEvent _QuarterHourlyTickEvent;

		// Token: 0x040000B3 RID: 179
		[CachedData]
		private int _lastNonZeroDtFrame;

		// Token: 0x040000B4 RID: 180
		public int DefaultWeatherNodeDimension;

		// Token: 0x040000BD RID: 189
		[SaveableField(333)]
		public List<Figurehead> UnlockedFigureheadsByMainHero = new List<Figurehead>();

		// Token: 0x040000BE RID: 190
		private MBList<Town> _towns;

		// Token: 0x040000BF RID: 191
		private MBList<Town> _castles;

		// Token: 0x040000C0 RID: 192
		private MBList<Village> _villages;

		// Token: 0x040000C1 RID: 193
		private MBList<Hideout> _hideouts;

		// Token: 0x040000C2 RID: 194
		private MBReadOnlyList<CharacterObject> _characters;

		// Token: 0x040000C3 RID: 195
		private MBReadOnlyList<WorkshopType> _workshops;

		// Token: 0x040000C4 RID: 196
		private MBReadOnlyList<ItemModifier> _itemModifiers;

		// Token: 0x040000C5 RID: 197
		private MBReadOnlyList<Concept> _concepts;

		// Token: 0x040000C6 RID: 198
		private MBReadOnlyList<ItemModifierGroup> _itemModifierGroups;

		// Token: 0x040000C7 RID: 199
		[SaveableField(79)]
		private int _lastPartyIndex;

		// Token: 0x040000C9 RID: 201
		[SaveableField(61)]
		private PartyBase _cameraFollowParty;

		// Token: 0x040000CC RID: 204
		[SaveableField(64)]
		private readonly LogEntryHistory _logEntryHistory = new LogEntryHistory();

		// Token: 0x040000CF RID: 207
		[SaveableField(65)]
		public KingdomManager KingdomManager;

		// Token: 0x040000D1 RID: 209
		[SaveableField(77)]
		private Dictionary<CharacterObject, FormationClass> _playerFormationPreferences;

		// Token: 0x02000524 RID: 1316
		[Flags]
		public enum PartyRestFlags : uint
		{
			// Token: 0x04001698 RID: 5784
			None = 0U,
			// Token: 0x04001699 RID: 5785
			SafeMode = 1U
		}

		// Token: 0x02000525 RID: 1317
		public enum GameLoadingType
		{
			// Token: 0x0400169B RID: 5787
			Tutorial,
			// Token: 0x0400169C RID: 5788
			NewCampaign,
			// Token: 0x0400169D RID: 5789
			SavedCampaign,
			// Token: 0x0400169E RID: 5790
			Editor
		}
	}
}
