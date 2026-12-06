using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.Core;

namespace TaleWorlds.CampaignSystem
{
	// Token: 0x0200008D RID: 141
	public sealed class GameModels : GameModelsManager
	{
		// Token: 0x17000472 RID: 1138
		// (get) Token: 0x0600119D RID: 4509 RVA: 0x000559B2 File Offset: 0x00053BB2
		// (set) Token: 0x0600119E RID: 4510 RVA: 0x000559BA File Offset: 0x00053BBA
		public MapVisibilityModel MapVisibilityModel { get; private set; }

		// Token: 0x17000473 RID: 1139
		// (get) Token: 0x0600119F RID: 4511 RVA: 0x000559C3 File Offset: 0x00053BC3
		// (set) Token: 0x060011A0 RID: 4512 RVA: 0x000559CB File Offset: 0x00053BCB
		public InformationRestrictionModel InformationRestrictionModel { get; private set; }

		// Token: 0x17000474 RID: 1140
		// (get) Token: 0x060011A1 RID: 4513 RVA: 0x000559D4 File Offset: 0x00053BD4
		// (set) Token: 0x060011A2 RID: 4514 RVA: 0x000559DC File Offset: 0x00053BDC
		public PartySpeedModel PartySpeedCalculatingModel { get; private set; }

		// Token: 0x17000475 RID: 1141
		// (get) Token: 0x060011A3 RID: 4515 RVA: 0x000559E5 File Offset: 0x00053BE5
		// (set) Token: 0x060011A4 RID: 4516 RVA: 0x000559ED File Offset: 0x00053BED
		public PartyHealingModel PartyHealingModel { get; private set; }

		// Token: 0x17000476 RID: 1142
		// (get) Token: 0x060011A5 RID: 4517 RVA: 0x000559F6 File Offset: 0x00053BF6
		// (set) Token: 0x060011A6 RID: 4518 RVA: 0x000559FE File Offset: 0x00053BFE
		public CaravanModel CaravanModel { get; private set; }

		// Token: 0x17000477 RID: 1143
		// (get) Token: 0x060011A7 RID: 4519 RVA: 0x00055A07 File Offset: 0x00053C07
		// (set) Token: 0x060011A8 RID: 4520 RVA: 0x00055A0F File Offset: 0x00053C0F
		public PartyTrainingModel PartyTrainingModel { get; private set; }

		// Token: 0x17000478 RID: 1144
		// (get) Token: 0x060011A9 RID: 4521 RVA: 0x00055A18 File Offset: 0x00053C18
		// (set) Token: 0x060011AA RID: 4522 RVA: 0x00055A20 File Offset: 0x00053C20
		public BarterModel BarterModel { get; private set; }

		// Token: 0x17000479 RID: 1145
		// (get) Token: 0x060011AB RID: 4523 RVA: 0x00055A29 File Offset: 0x00053C29
		// (set) Token: 0x060011AC RID: 4524 RVA: 0x00055A31 File Offset: 0x00053C31
		public PersuasionModel PersuasionModel { get; private set; }

		// Token: 0x1700047A RID: 1146
		// (get) Token: 0x060011AD RID: 4525 RVA: 0x00055A3A File Offset: 0x00053C3A
		// (set) Token: 0x060011AE RID: 4526 RVA: 0x00055A42 File Offset: 0x00053C42
		public DefectionModel DefectionModel { get; private set; }

		// Token: 0x1700047B RID: 1147
		// (get) Token: 0x060011AF RID: 4527 RVA: 0x00055A4B File Offset: 0x00053C4B
		// (set) Token: 0x060011B0 RID: 4528 RVA: 0x00055A53 File Offset: 0x00053C53
		public CombatSimulationModel CombatSimulationModel { get; private set; }

		// Token: 0x1700047C RID: 1148
		// (get) Token: 0x060011B1 RID: 4529 RVA: 0x00055A5C File Offset: 0x00053C5C
		// (set) Token: 0x060011B2 RID: 4530 RVA: 0x00055A64 File Offset: 0x00053C64
		public CombatXpModel CombatXpModel { get; private set; }

		// Token: 0x1700047D RID: 1149
		// (get) Token: 0x060011B3 RID: 4531 RVA: 0x00055A6D File Offset: 0x00053C6D
		// (set) Token: 0x060011B4 RID: 4532 RVA: 0x00055A75 File Offset: 0x00053C75
		public GenericXpModel GenericXpModel { get; private set; }

		// Token: 0x1700047E RID: 1150
		// (get) Token: 0x060011B5 RID: 4533 RVA: 0x00055A7E File Offset: 0x00053C7E
		// (set) Token: 0x060011B6 RID: 4534 RVA: 0x00055A86 File Offset: 0x00053C86
		public TradeAgreementModel TradeAgreementModel { get; private set; }

		// Token: 0x1700047F RID: 1151
		// (get) Token: 0x060011B7 RID: 4535 RVA: 0x00055A8F File Offset: 0x00053C8F
		// (set) Token: 0x060011B8 RID: 4536 RVA: 0x00055A97 File Offset: 0x00053C97
		public SmithingModel SmithingModel { get; private set; }

		// Token: 0x17000480 RID: 1152
		// (get) Token: 0x060011B9 RID: 4537 RVA: 0x00055AA0 File Offset: 0x00053CA0
		// (set) Token: 0x060011BA RID: 4538 RVA: 0x00055AA8 File Offset: 0x00053CA8
		public PartyTradeModel PartyTradeModel { get; private set; }

		// Token: 0x17000481 RID: 1153
		// (get) Token: 0x060011BB RID: 4539 RVA: 0x00055AB1 File Offset: 0x00053CB1
		// (set) Token: 0x060011BC RID: 4540 RVA: 0x00055AB9 File Offset: 0x00053CB9
		public RansomValueCalculationModel RansomValueCalculationModel { get; private set; }

		// Token: 0x17000482 RID: 1154
		// (get) Token: 0x060011BD RID: 4541 RVA: 0x00055AC2 File Offset: 0x00053CC2
		// (set) Token: 0x060011BE RID: 4542 RVA: 0x00055ACA File Offset: 0x00053CCA
		public RaidModel RaidModel { get; private set; }

		// Token: 0x17000483 RID: 1155
		// (get) Token: 0x060011BF RID: 4543 RVA: 0x00055AD3 File Offset: 0x00053CD3
		// (set) Token: 0x060011C0 RID: 4544 RVA: 0x00055ADB File Offset: 0x00053CDB
		public MobilePartyFoodConsumptionModel MobilePartyFoodConsumptionModel { get; private set; }

		// Token: 0x17000484 RID: 1156
		// (get) Token: 0x060011C1 RID: 4545 RVA: 0x00055AE4 File Offset: 0x00053CE4
		// (set) Token: 0x060011C2 RID: 4546 RVA: 0x00055AEC File Offset: 0x00053CEC
		public PartyFoodBuyingModel PartyFoodBuyingModel { get; private set; }

		// Token: 0x17000485 RID: 1157
		// (get) Token: 0x060011C3 RID: 4547 RVA: 0x00055AF5 File Offset: 0x00053CF5
		// (set) Token: 0x060011C4 RID: 4548 RVA: 0x00055AFD File Offset: 0x00053CFD
		public PartyImpairmentModel PartyImpairmentModel { get; private set; }

		// Token: 0x17000486 RID: 1158
		// (get) Token: 0x060011C5 RID: 4549 RVA: 0x00055B06 File Offset: 0x00053D06
		// (set) Token: 0x060011C6 RID: 4550 RVA: 0x00055B0E File Offset: 0x00053D0E
		public PartyMoraleModel PartyMoraleModel { get; private set; }

		// Token: 0x17000487 RID: 1159
		// (get) Token: 0x060011C7 RID: 4551 RVA: 0x00055B17 File Offset: 0x00053D17
		// (set) Token: 0x060011C8 RID: 4552 RVA: 0x00055B1F File Offset: 0x00053D1F
		public PartyDesertionModel PartyDesertionModel { get; private set; }

		// Token: 0x17000488 RID: 1160
		// (get) Token: 0x060011C9 RID: 4553 RVA: 0x00055B28 File Offset: 0x00053D28
		// (set) Token: 0x060011CA RID: 4554 RVA: 0x00055B30 File Offset: 0x00053D30
		public PartyTransitionModel PartyTransitionModel { get; private set; }

		// Token: 0x17000489 RID: 1161
		// (get) Token: 0x060011CB RID: 4555 RVA: 0x00055B39 File Offset: 0x00053D39
		// (set) Token: 0x060011CC RID: 4556 RVA: 0x00055B41 File Offset: 0x00053D41
		public DiplomacyModel DiplomacyModel { get; private set; }

		// Token: 0x1700048A RID: 1162
		// (get) Token: 0x060011CD RID: 4557 RVA: 0x00055B4A File Offset: 0x00053D4A
		// (set) Token: 0x060011CE RID: 4558 RVA: 0x00055B52 File Offset: 0x00053D52
		public AllianceModel AllianceModel { get; private set; }

		// Token: 0x1700048B RID: 1163
		// (get) Token: 0x060011CF RID: 4559 RVA: 0x00055B5B File Offset: 0x00053D5B
		// (set) Token: 0x060011D0 RID: 4560 RVA: 0x00055B63 File Offset: 0x00053D63
		public MinorFactionsModel MinorFactionsModel { get; private set; }

		// Token: 0x1700048C RID: 1164
		// (get) Token: 0x060011D1 RID: 4561 RVA: 0x00055B6C File Offset: 0x00053D6C
		// (set) Token: 0x060011D2 RID: 4562 RVA: 0x00055B74 File Offset: 0x00053D74
		public HideoutModel HideoutModel { get; private set; }

		// Token: 0x1700048D RID: 1165
		// (get) Token: 0x060011D3 RID: 4563 RVA: 0x00055B7D File Offset: 0x00053D7D
		// (set) Token: 0x060011D4 RID: 4564 RVA: 0x00055B85 File Offset: 0x00053D85
		public KingdomCreationModel KingdomCreationModel { get; private set; }

		// Token: 0x1700048E RID: 1166
		// (get) Token: 0x060011D5 RID: 4565 RVA: 0x00055B8E File Offset: 0x00053D8E
		// (set) Token: 0x060011D6 RID: 4566 RVA: 0x00055B96 File Offset: 0x00053D96
		public KingdomDecisionPermissionModel KingdomDecisionPermissionModel { get; private set; }

		// Token: 0x1700048F RID: 1167
		// (get) Token: 0x060011D7 RID: 4567 RVA: 0x00055B9F File Offset: 0x00053D9F
		// (set) Token: 0x060011D8 RID: 4568 RVA: 0x00055BA7 File Offset: 0x00053DA7
		public EmissaryModel EmissaryModel { get; private set; }

		// Token: 0x17000490 RID: 1168
		// (get) Token: 0x060011D9 RID: 4569 RVA: 0x00055BB0 File Offset: 0x00053DB0
		// (set) Token: 0x060011DA RID: 4570 RVA: 0x00055BB8 File Offset: 0x00053DB8
		public CharacterDevelopmentModel CharacterDevelopmentModel { get; private set; }

		// Token: 0x17000491 RID: 1169
		// (get) Token: 0x060011DB RID: 4571 RVA: 0x00055BC1 File Offset: 0x00053DC1
		// (set) Token: 0x060011DC RID: 4572 RVA: 0x00055BC9 File Offset: 0x00053DC9
		public CharacterStatsModel CharacterStatsModel { get; private set; }

		// Token: 0x17000492 RID: 1170
		// (get) Token: 0x060011DD RID: 4573 RVA: 0x00055BD2 File Offset: 0x00053DD2
		// (set) Token: 0x060011DE RID: 4574 RVA: 0x00055BDA File Offset: 0x00053DDA
		public EncounterModel EncounterModel { get; private set; }

		// Token: 0x17000493 RID: 1171
		// (get) Token: 0x060011DF RID: 4575 RVA: 0x00055BE3 File Offset: 0x00053DE3
		// (set) Token: 0x060011E0 RID: 4576 RVA: 0x00055BEB File Offset: 0x00053DEB
		public SettlementPatrolModel SettlementPatrolModel { get; private set; }

		// Token: 0x17000494 RID: 1172
		// (get) Token: 0x060011E1 RID: 4577 RVA: 0x00055BF4 File Offset: 0x00053DF4
		// (set) Token: 0x060011E2 RID: 4578 RVA: 0x00055BFC File Offset: 0x00053DFC
		public ItemDiscardModel ItemDiscardModel { get; private set; }

		// Token: 0x17000495 RID: 1173
		// (get) Token: 0x060011E3 RID: 4579 RVA: 0x00055C05 File Offset: 0x00053E05
		// (set) Token: 0x060011E4 RID: 4580 RVA: 0x00055C0D File Offset: 0x00053E0D
		public ValuationModel ValuationModel { get; private set; }

		// Token: 0x17000496 RID: 1174
		// (get) Token: 0x060011E5 RID: 4581 RVA: 0x00055C16 File Offset: 0x00053E16
		// (set) Token: 0x060011E6 RID: 4582 RVA: 0x00055C1E File Offset: 0x00053E1E
		public PartySizeLimitModel PartySizeLimitModel { get; private set; }

		// Token: 0x17000497 RID: 1175
		// (get) Token: 0x060011E7 RID: 4583 RVA: 0x00055C27 File Offset: 0x00053E27
		// (set) Token: 0x060011E8 RID: 4584 RVA: 0x00055C2F File Offset: 0x00053E2F
		public PartyShipLimitModel PartyShipLimitModel { get; private set; }

		// Token: 0x17000498 RID: 1176
		// (get) Token: 0x060011E9 RID: 4585 RVA: 0x00055C38 File Offset: 0x00053E38
		// (set) Token: 0x060011EA RID: 4586 RVA: 0x00055C40 File Offset: 0x00053E40
		public InventoryCapacityModel InventoryCapacityModel { get; private set; }

		// Token: 0x17000499 RID: 1177
		// (get) Token: 0x060011EB RID: 4587 RVA: 0x00055C49 File Offset: 0x00053E49
		// (set) Token: 0x060011EC RID: 4588 RVA: 0x00055C51 File Offset: 0x00053E51
		public PartyWageModel PartyWageModel { get; private set; }

		// Token: 0x1700049A RID: 1178
		// (get) Token: 0x060011ED RID: 4589 RVA: 0x00055C5A File Offset: 0x00053E5A
		// (set) Token: 0x060011EE RID: 4590 RVA: 0x00055C62 File Offset: 0x00053E62
		public VillageProductionCalculatorModel VillageProductionCalculatorModel { get; private set; }

		// Token: 0x1700049B RID: 1179
		// (get) Token: 0x060011EF RID: 4591 RVA: 0x00055C6B File Offset: 0x00053E6B
		// (set) Token: 0x060011F0 RID: 4592 RVA: 0x00055C73 File Offset: 0x00053E73
		public VolunteerModel VolunteerModel { get; private set; }

		// Token: 0x1700049C RID: 1180
		// (get) Token: 0x060011F1 RID: 4593 RVA: 0x00055C7C File Offset: 0x00053E7C
		// (set) Token: 0x060011F2 RID: 4594 RVA: 0x00055C84 File Offset: 0x00053E84
		public RomanceModel RomanceModel { get; private set; }

		// Token: 0x1700049D RID: 1181
		// (get) Token: 0x060011F3 RID: 4595 RVA: 0x00055C8D File Offset: 0x00053E8D
		// (set) Token: 0x060011F4 RID: 4596 RVA: 0x00055C95 File Offset: 0x00053E95
		public MobilePartyAIModel MobilePartyAIModel { get; private set; }

		// Token: 0x1700049E RID: 1182
		// (get) Token: 0x060011F5 RID: 4597 RVA: 0x00055C9E File Offset: 0x00053E9E
		// (set) Token: 0x060011F6 RID: 4598 RVA: 0x00055CA6 File Offset: 0x00053EA6
		public ArmyManagementCalculationModel ArmyManagementCalculationModel { get; private set; }

		// Token: 0x1700049F RID: 1183
		// (get) Token: 0x060011F7 RID: 4599 RVA: 0x00055CAF File Offset: 0x00053EAF
		// (set) Token: 0x060011F8 RID: 4600 RVA: 0x00055CB7 File Offset: 0x00053EB7
		public BanditDensityModel BanditDensityModel { get; private set; }

		// Token: 0x170004A0 RID: 1184
		// (get) Token: 0x060011F9 RID: 4601 RVA: 0x00055CC0 File Offset: 0x00053EC0
		// (set) Token: 0x060011FA RID: 4602 RVA: 0x00055CC8 File Offset: 0x00053EC8
		public EncounterGameMenuModel EncounterGameMenuModel { get; private set; }

		// Token: 0x170004A1 RID: 1185
		// (get) Token: 0x060011FB RID: 4603 RVA: 0x00055CD1 File Offset: 0x00053ED1
		// (set) Token: 0x060011FC RID: 4604 RVA: 0x00055CD9 File Offset: 0x00053ED9
		public BattleRewardModel BattleRewardModel { get; private set; }

		// Token: 0x170004A2 RID: 1186
		// (get) Token: 0x060011FD RID: 4605 RVA: 0x00055CE2 File Offset: 0x00053EE2
		// (set) Token: 0x060011FE RID: 4606 RVA: 0x00055CEA File Offset: 0x00053EEA
		public MapTrackModel MapTrackModel { get; private set; }

		// Token: 0x170004A3 RID: 1187
		// (get) Token: 0x060011FF RID: 4607 RVA: 0x00055CF3 File Offset: 0x00053EF3
		// (set) Token: 0x06001200 RID: 4608 RVA: 0x00055CFB File Offset: 0x00053EFB
		public MapDistanceModel MapDistanceModel { get; private set; }

		// Token: 0x170004A4 RID: 1188
		// (get) Token: 0x06001201 RID: 4609 RVA: 0x00055D04 File Offset: 0x00053F04
		// (set) Token: 0x06001202 RID: 4610 RVA: 0x00055D0C File Offset: 0x00053F0C
		public PartyNavigationModel PartyNavigationModel { get; private set; }

		// Token: 0x170004A5 RID: 1189
		// (get) Token: 0x06001203 RID: 4611 RVA: 0x00055D15 File Offset: 0x00053F15
		// (set) Token: 0x06001204 RID: 4612 RVA: 0x00055D1D File Offset: 0x00053F1D
		public MapWeatherModel MapWeatherModel { get; private set; }

		// Token: 0x170004A6 RID: 1190
		// (get) Token: 0x06001205 RID: 4613 RVA: 0x00055D26 File Offset: 0x00053F26
		// (set) Token: 0x06001206 RID: 4614 RVA: 0x00055D2E File Offset: 0x00053F2E
		public TargetScoreCalculatingModel TargetScoreCalculatingModel { get; private set; }

		// Token: 0x170004A7 RID: 1191
		// (get) Token: 0x06001207 RID: 4615 RVA: 0x00055D37 File Offset: 0x00053F37
		// (set) Token: 0x06001208 RID: 4616 RVA: 0x00055D3F File Offset: 0x00053F3F
		public TradeItemPriceFactorModel TradeItemPriceFactorModel { get; private set; }

		// Token: 0x170004A8 RID: 1192
		// (get) Token: 0x06001209 RID: 4617 RVA: 0x00055D48 File Offset: 0x00053F48
		// (set) Token: 0x0600120A RID: 4618 RVA: 0x00055D50 File Offset: 0x00053F50
		public SettlementEconomyModel SettlementEconomyModel { get; private set; }

		// Token: 0x170004A9 RID: 1193
		// (get) Token: 0x0600120B RID: 4619 RVA: 0x00055D59 File Offset: 0x00053F59
		// (set) Token: 0x0600120C RID: 4620 RVA: 0x00055D61 File Offset: 0x00053F61
		public SettlementFoodModel SettlementFoodModel { get; private set; }

		// Token: 0x170004AA RID: 1194
		// (get) Token: 0x0600120D RID: 4621 RVA: 0x00055D6A File Offset: 0x00053F6A
		// (set) Token: 0x0600120E RID: 4622 RVA: 0x00055D72 File Offset: 0x00053F72
		public SettlementValueModel SettlementValueModel { get; private set; }

		// Token: 0x170004AB RID: 1195
		// (get) Token: 0x0600120F RID: 4623 RVA: 0x00055D7B File Offset: 0x00053F7B
		// (set) Token: 0x06001210 RID: 4624 RVA: 0x00055D83 File Offset: 0x00053F83
		public SettlementMilitiaModel SettlementMilitiaModel { get; private set; }

		// Token: 0x170004AC RID: 1196
		// (get) Token: 0x06001211 RID: 4625 RVA: 0x00055D8C File Offset: 0x00053F8C
		// (set) Token: 0x06001212 RID: 4626 RVA: 0x00055D94 File Offset: 0x00053F94
		public SettlementLoyaltyModel SettlementLoyaltyModel { get; private set; }

		// Token: 0x170004AD RID: 1197
		// (get) Token: 0x06001213 RID: 4627 RVA: 0x00055D9D File Offset: 0x00053F9D
		// (set) Token: 0x06001214 RID: 4628 RVA: 0x00055DA5 File Offset: 0x00053FA5
		public SettlementSecurityModel SettlementSecurityModel { get; private set; }

		// Token: 0x170004AE RID: 1198
		// (get) Token: 0x06001215 RID: 4629 RVA: 0x00055DAE File Offset: 0x00053FAE
		// (set) Token: 0x06001216 RID: 4630 RVA: 0x00055DB6 File Offset: 0x00053FB6
		public SettlementProsperityModel SettlementProsperityModel { get; private set; }

		// Token: 0x170004AF RID: 1199
		// (get) Token: 0x06001217 RID: 4631 RVA: 0x00055DBF File Offset: 0x00053FBF
		// (set) Token: 0x06001218 RID: 4632 RVA: 0x00055DC7 File Offset: 0x00053FC7
		public SettlementGarrisonModel SettlementGarrisonModel { get; private set; }

		// Token: 0x170004B0 RID: 1200
		// (get) Token: 0x06001219 RID: 4633 RVA: 0x00055DD0 File Offset: 0x00053FD0
		// (set) Token: 0x0600121A RID: 4634 RVA: 0x00055DD8 File Offset: 0x00053FD8
		public ClanTierModel ClanTierModel { get; private set; }

		// Token: 0x170004B1 RID: 1201
		// (get) Token: 0x0600121B RID: 4635 RVA: 0x00055DE1 File Offset: 0x00053FE1
		// (set) Token: 0x0600121C RID: 4636 RVA: 0x00055DE9 File Offset: 0x00053FE9
		public VassalRewardsModel VassalRewardsModel { get; private set; }

		// Token: 0x170004B2 RID: 1202
		// (get) Token: 0x0600121D RID: 4637 RVA: 0x00055DF2 File Offset: 0x00053FF2
		// (set) Token: 0x0600121E RID: 4638 RVA: 0x00055DFA File Offset: 0x00053FFA
		public ClanPoliticsModel ClanPoliticsModel { get; private set; }

		// Token: 0x170004B3 RID: 1203
		// (get) Token: 0x0600121F RID: 4639 RVA: 0x00055E03 File Offset: 0x00054003
		// (set) Token: 0x06001220 RID: 4640 RVA: 0x00055E0B File Offset: 0x0005400B
		public ClanFinanceModel ClanFinanceModel { get; private set; }

		// Token: 0x170004B4 RID: 1204
		// (get) Token: 0x06001221 RID: 4641 RVA: 0x00055E14 File Offset: 0x00054014
		// (set) Token: 0x06001222 RID: 4642 RVA: 0x00055E1C File Offset: 0x0005401C
		public SettlementTaxModel SettlementTaxModel { get; private set; }

		// Token: 0x170004B5 RID: 1205
		// (get) Token: 0x06001223 RID: 4643 RVA: 0x00055E25 File Offset: 0x00054025
		// (set) Token: 0x06001224 RID: 4644 RVA: 0x00055E2D File Offset: 0x0005402D
		public HeroAgentLocationModel HeroAgentLocationModel { get; private set; }

		// Token: 0x170004B6 RID: 1206
		// (get) Token: 0x06001225 RID: 4645 RVA: 0x00055E36 File Offset: 0x00054036
		// (set) Token: 0x06001226 RID: 4646 RVA: 0x00055E3E File Offset: 0x0005403E
		public HeirSelectionCalculationModel HeirSelectionCalculationModel { get; private set; }

		// Token: 0x170004B7 RID: 1207
		// (get) Token: 0x06001227 RID: 4647 RVA: 0x00055E47 File Offset: 0x00054047
		// (set) Token: 0x06001228 RID: 4648 RVA: 0x00055E4F File Offset: 0x0005404F
		public HeroDeathProbabilityCalculationModel HeroDeathProbabilityCalculationModel { get; private set; }

		// Token: 0x170004B8 RID: 1208
		// (get) Token: 0x06001229 RID: 4649 RVA: 0x00055E58 File Offset: 0x00054058
		// (set) Token: 0x0600122A RID: 4650 RVA: 0x00055E60 File Offset: 0x00054060
		public BuildingConstructionModel BuildingConstructionModel { get; private set; }

		// Token: 0x170004B9 RID: 1209
		// (get) Token: 0x0600122B RID: 4651 RVA: 0x00055E69 File Offset: 0x00054069
		// (set) Token: 0x0600122C RID: 4652 RVA: 0x00055E71 File Offset: 0x00054071
		public BuildingEffectModel BuildingEffectModel { get; private set; }

		// Token: 0x170004BA RID: 1210
		// (get) Token: 0x0600122D RID: 4653 RVA: 0x00055E7A File Offset: 0x0005407A
		// (set) Token: 0x0600122E RID: 4654 RVA: 0x00055E82 File Offset: 0x00054082
		public WallHitPointCalculationModel WallHitPointCalculationModel { get; private set; }

		// Token: 0x170004BB RID: 1211
		// (get) Token: 0x0600122F RID: 4655 RVA: 0x00055E8B File Offset: 0x0005408B
		// (set) Token: 0x06001230 RID: 4656 RVA: 0x00055E93 File Offset: 0x00054093
		public MarriageModel MarriageModel { get; private set; }

		// Token: 0x170004BC RID: 1212
		// (get) Token: 0x06001231 RID: 4657 RVA: 0x00055E9C File Offset: 0x0005409C
		// (set) Token: 0x06001232 RID: 4658 RVA: 0x00055EA4 File Offset: 0x000540A4
		public AgeModel AgeModel { get; private set; }

		// Token: 0x170004BD RID: 1213
		// (get) Token: 0x06001233 RID: 4659 RVA: 0x00055EAD File Offset: 0x000540AD
		// (set) Token: 0x06001234 RID: 4660 RVA: 0x00055EB5 File Offset: 0x000540B5
		public PlayerProgressionModel PlayerProgressionModel { get; private set; }

		// Token: 0x170004BE RID: 1214
		// (get) Token: 0x06001235 RID: 4661 RVA: 0x00055EBE File Offset: 0x000540BE
		// (set) Token: 0x06001236 RID: 4662 RVA: 0x00055EC6 File Offset: 0x000540C6
		public DailyTroopXpBonusModel DailyTroopXpBonusModel { get; private set; }

		// Token: 0x170004BF RID: 1215
		// (get) Token: 0x06001237 RID: 4663 RVA: 0x00055ECF File Offset: 0x000540CF
		// (set) Token: 0x06001238 RID: 4664 RVA: 0x00055ED7 File Offset: 0x000540D7
		public PregnancyModel PregnancyModel { get; private set; }

		// Token: 0x170004C0 RID: 1216
		// (get) Token: 0x06001239 RID: 4665 RVA: 0x00055EE0 File Offset: 0x000540E0
		// (set) Token: 0x0600123A RID: 4666 RVA: 0x00055EE8 File Offset: 0x000540E8
		public NotablePowerModel NotablePowerModel { get; private set; }

		// Token: 0x170004C1 RID: 1217
		// (get) Token: 0x0600123B RID: 4667 RVA: 0x00055EF1 File Offset: 0x000540F1
		// (set) Token: 0x0600123C RID: 4668 RVA: 0x00055EF9 File Offset: 0x000540F9
		public MilitaryPowerModel MilitaryPowerModel { get; private set; }

		// Token: 0x170004C2 RID: 1218
		// (get) Token: 0x0600123D RID: 4669 RVA: 0x00055F02 File Offset: 0x00054102
		// (set) Token: 0x0600123E RID: 4670 RVA: 0x00055F0A File Offset: 0x0005410A
		public PrisonerDonationModel PrisonerDonationModel { get; private set; }

		// Token: 0x170004C3 RID: 1219
		// (get) Token: 0x0600123F RID: 4671 RVA: 0x00055F13 File Offset: 0x00054113
		// (set) Token: 0x06001240 RID: 4672 RVA: 0x00055F1B File Offset: 0x0005411B
		public NotableSpawnModel NotableSpawnModel { get; private set; }

		// Token: 0x170004C4 RID: 1220
		// (get) Token: 0x06001241 RID: 4673 RVA: 0x00055F24 File Offset: 0x00054124
		// (set) Token: 0x06001242 RID: 4674 RVA: 0x00055F2C File Offset: 0x0005412C
		public TournamentModel TournamentModel { get; private set; }

		// Token: 0x170004C5 RID: 1221
		// (get) Token: 0x06001243 RID: 4675 RVA: 0x00055F35 File Offset: 0x00054135
		// (set) Token: 0x06001244 RID: 4676 RVA: 0x00055F3D File Offset: 0x0005413D
		public CrimeModel CrimeModel { get; private set; }

		// Token: 0x170004C6 RID: 1222
		// (get) Token: 0x06001245 RID: 4677 RVA: 0x00055F46 File Offset: 0x00054146
		// (set) Token: 0x06001246 RID: 4678 RVA: 0x00055F4E File Offset: 0x0005414E
		public DisguiseDetectionModel DisguiseDetectionModel { get; private set; }

		// Token: 0x170004C7 RID: 1223
		// (get) Token: 0x06001247 RID: 4679 RVA: 0x00055F57 File Offset: 0x00054157
		// (set) Token: 0x06001248 RID: 4680 RVA: 0x00055F5F File Offset: 0x0005415F
		public BribeCalculationModel BribeCalculationModel { get; private set; }

		// Token: 0x170004C8 RID: 1224
		// (get) Token: 0x06001249 RID: 4681 RVA: 0x00055F68 File Offset: 0x00054168
		// (set) Token: 0x0600124A RID: 4682 RVA: 0x00055F70 File Offset: 0x00054170
		public TroopSacrificeModel TroopSacrificeModel { get; private set; }

		// Token: 0x170004C9 RID: 1225
		// (get) Token: 0x0600124B RID: 4683 RVA: 0x00055F79 File Offset: 0x00054179
		// (set) Token: 0x0600124C RID: 4684 RVA: 0x00055F81 File Offset: 0x00054181
		public SiegeStrategyActionModel SiegeStrategyActionModel { get; private set; }

		// Token: 0x170004CA RID: 1226
		// (get) Token: 0x0600124D RID: 4685 RVA: 0x00055F8A File Offset: 0x0005418A
		// (set) Token: 0x0600124E RID: 4686 RVA: 0x00055F92 File Offset: 0x00054192
		public SiegeEventModel SiegeEventModel { get; private set; }

		// Token: 0x170004CB RID: 1227
		// (get) Token: 0x0600124F RID: 4687 RVA: 0x00055F9B File Offset: 0x0005419B
		// (set) Token: 0x06001250 RID: 4688 RVA: 0x00055FA3 File Offset: 0x000541A3
		public SiegeAftermathModel SiegeAftermathModel { get; private set; }

		// Token: 0x170004CC RID: 1228
		// (get) Token: 0x06001251 RID: 4689 RVA: 0x00055FAC File Offset: 0x000541AC
		// (set) Token: 0x06001252 RID: 4690 RVA: 0x00055FB4 File Offset: 0x000541B4
		public SiegeLordsHallFightModel SiegeLordsHallFightModel { get; private set; }

		// Token: 0x170004CD RID: 1229
		// (get) Token: 0x06001253 RID: 4691 RVA: 0x00055FBD File Offset: 0x000541BD
		// (set) Token: 0x06001254 RID: 4692 RVA: 0x00055FC5 File Offset: 0x000541C5
		public CompanionHiringPriceCalculationModel CompanionHiringPriceCalculationModel { get; private set; }

		// Token: 0x170004CE RID: 1230
		// (get) Token: 0x06001255 RID: 4693 RVA: 0x00055FCE File Offset: 0x000541CE
		// (set) Token: 0x06001256 RID: 4694 RVA: 0x00055FD6 File Offset: 0x000541D6
		public BuildingScoreCalculationModel BuildingScoreCalculationModel { get; private set; }

		// Token: 0x170004CF RID: 1231
		// (get) Token: 0x06001257 RID: 4695 RVA: 0x00055FDF File Offset: 0x000541DF
		// (set) Token: 0x06001258 RID: 4696 RVA: 0x00055FE7 File Offset: 0x000541E7
		public SettlementAccessModel SettlementAccessModel { get; private set; }

		// Token: 0x170004D0 RID: 1232
		// (get) Token: 0x06001259 RID: 4697 RVA: 0x00055FF0 File Offset: 0x000541F0
		// (set) Token: 0x0600125A RID: 4698 RVA: 0x00055FF8 File Offset: 0x000541F8
		public IssueModel IssueModel { get; private set; }

		// Token: 0x170004D1 RID: 1233
		// (get) Token: 0x0600125B RID: 4699 RVA: 0x00056001 File Offset: 0x00054201
		// (set) Token: 0x0600125C RID: 4700 RVA: 0x00056009 File Offset: 0x00054209
		public PrisonerRecruitmentCalculationModel PrisonerRecruitmentCalculationModel { get; private set; }

		// Token: 0x170004D2 RID: 1234
		// (get) Token: 0x0600125D RID: 4701 RVA: 0x00056012 File Offset: 0x00054212
		// (set) Token: 0x0600125E RID: 4702 RVA: 0x0005601A File Offset: 0x0005421A
		public PartyTroopUpgradeModel PartyTroopUpgradeModel { get; private set; }

		// Token: 0x170004D3 RID: 1235
		// (get) Token: 0x0600125F RID: 4703 RVA: 0x00056023 File Offset: 0x00054223
		// (set) Token: 0x06001260 RID: 4704 RVA: 0x0005602B File Offset: 0x0005422B
		public TavernMercenaryTroopsModel TavernMercenaryTroopsModel { get; private set; }

		// Token: 0x170004D4 RID: 1236
		// (get) Token: 0x06001261 RID: 4705 RVA: 0x00056034 File Offset: 0x00054234
		// (set) Token: 0x06001262 RID: 4706 RVA: 0x0005603C File Offset: 0x0005423C
		public WorkshopModel WorkshopModel { get; private set; }

		// Token: 0x170004D5 RID: 1237
		// (get) Token: 0x06001263 RID: 4707 RVA: 0x00056045 File Offset: 0x00054245
		// (set) Token: 0x06001264 RID: 4708 RVA: 0x0005604D File Offset: 0x0005424D
		public DifficultyModel DifficultyModel { get; private set; }

		// Token: 0x170004D6 RID: 1238
		// (get) Token: 0x06001265 RID: 4709 RVA: 0x00056056 File Offset: 0x00054256
		// (set) Token: 0x06001266 RID: 4710 RVA: 0x0005605E File Offset: 0x0005425E
		public LocationModel LocationModel { get; private set; }

		// Token: 0x170004D7 RID: 1239
		// (get) Token: 0x06001267 RID: 4711 RVA: 0x00056067 File Offset: 0x00054267
		// (set) Token: 0x06001268 RID: 4712 RVA: 0x0005606F File Offset: 0x0005426F
		public PrisonBreakModel PrisonBreakModel { get; private set; }

		// Token: 0x170004D8 RID: 1240
		// (get) Token: 0x06001269 RID: 4713 RVA: 0x00056078 File Offset: 0x00054278
		// (set) Token: 0x0600126A RID: 4714 RVA: 0x00056080 File Offset: 0x00054280
		public BattleCaptainModel BattleCaptainModel { get; private set; }

		// Token: 0x170004D9 RID: 1241
		// (get) Token: 0x0600126B RID: 4715 RVA: 0x00056089 File Offset: 0x00054289
		// (set) Token: 0x0600126C RID: 4716 RVA: 0x00056091 File Offset: 0x00054291
		public BannerItemModel BannerItemModel { get; private set; }

		// Token: 0x170004DA RID: 1242
		// (get) Token: 0x0600126D RID: 4717 RVA: 0x0005609A File Offset: 0x0005429A
		// (set) Token: 0x0600126E RID: 4718 RVA: 0x000560A2 File Offset: 0x000542A2
		public DelayedTeleportationModel DelayedTeleportationModel { get; private set; }

		// Token: 0x170004DB RID: 1243
		// (get) Token: 0x0600126F RID: 4719 RVA: 0x000560AB File Offset: 0x000542AB
		// (set) Token: 0x06001270 RID: 4720 RVA: 0x000560B3 File Offset: 0x000542B3
		public TroopSupplierProbabilityModel TroopSupplierProbabilityModel { get; private set; }

		// Token: 0x170004DC RID: 1244
		// (get) Token: 0x06001271 RID: 4721 RVA: 0x000560BC File Offset: 0x000542BC
		// (set) Token: 0x06001272 RID: 4722 RVA: 0x000560C4 File Offset: 0x000542C4
		public CutsceneSelectionModel CutsceneSelectionModel { get; private set; }

		// Token: 0x170004DD RID: 1245
		// (get) Token: 0x06001273 RID: 4723 RVA: 0x000560CD File Offset: 0x000542CD
		// (set) Token: 0x06001274 RID: 4724 RVA: 0x000560D5 File Offset: 0x000542D5
		public EquipmentSelectionModel EquipmentSelectionModel { get; private set; }

		// Token: 0x170004DE RID: 1246
		// (get) Token: 0x06001275 RID: 4725 RVA: 0x000560DE File Offset: 0x000542DE
		// (set) Token: 0x06001276 RID: 4726 RVA: 0x000560E6 File Offset: 0x000542E6
		public AlleyModel AlleyModel { get; private set; }

		// Token: 0x170004DF RID: 1247
		// (get) Token: 0x06001277 RID: 4727 RVA: 0x000560EF File Offset: 0x000542EF
		// (set) Token: 0x06001278 RID: 4728 RVA: 0x000560F7 File Offset: 0x000542F7
		public VoiceOverModel VoiceOverModel { get; private set; }

		// Token: 0x170004E0 RID: 1248
		// (get) Token: 0x06001279 RID: 4729 RVA: 0x00056100 File Offset: 0x00054300
		// (set) Token: 0x0600127A RID: 4730 RVA: 0x00056108 File Offset: 0x00054308
		public CampaignTimeModel CampaignTimeModel { get; private set; }

		// Token: 0x170004E1 RID: 1249
		// (get) Token: 0x0600127B RID: 4731 RVA: 0x00056111 File Offset: 0x00054311
		// (set) Token: 0x0600127C RID: 4732 RVA: 0x00056119 File Offset: 0x00054319
		public VillageTradeModel VillageTradeModel { get; private set; }

		// Token: 0x170004E2 RID: 1250
		// (get) Token: 0x0600127D RID: 4733 RVA: 0x00056122 File Offset: 0x00054322
		// (set) Token: 0x0600127E RID: 4734 RVA: 0x0005612A File Offset: 0x0005432A
		public HeroCreationModel HeroCreationModel { get; private set; }

		// Token: 0x170004E3 RID: 1251
		// (get) Token: 0x0600127F RID: 4735 RVA: 0x00056133 File Offset: 0x00054333
		// (set) Token: 0x06001280 RID: 4736 RVA: 0x0005613B File Offset: 0x0005433B
		public CampaignShipDamageModel CampaignShipDamageModel { get; private set; }

		// Token: 0x170004E4 RID: 1252
		// (get) Token: 0x06001281 RID: 4737 RVA: 0x00056144 File Offset: 0x00054344
		// (set) Token: 0x06001282 RID: 4738 RVA: 0x0005614C File Offset: 0x0005434C
		public CampaignShipParametersModel CampaignShipParametersModel { get; private set; }

		// Token: 0x170004E5 RID: 1253
		// (get) Token: 0x06001283 RID: 4739 RVA: 0x00056155 File Offset: 0x00054355
		// (set) Token: 0x06001284 RID: 4740 RVA: 0x0005615D File Offset: 0x0005435D
		public BuildingModel BuildingModel { get; private set; }

		// Token: 0x170004E6 RID: 1254
		// (get) Token: 0x06001285 RID: 4741 RVA: 0x00056166 File Offset: 0x00054366
		// (set) Token: 0x06001286 RID: 4742 RVA: 0x0005616E File Offset: 0x0005436E
		public ShipCostModel ShipCostModel { get; private set; }

		// Token: 0x170004E7 RID: 1255
		// (get) Token: 0x06001287 RID: 4743 RVA: 0x00056177 File Offset: 0x00054377
		// (set) Token: 0x06001288 RID: 4744 RVA: 0x0005617F File Offset: 0x0005437F
		public ShipStatModel ShipStatModel { get; private set; }

		// Token: 0x170004E8 RID: 1256
		// (get) Token: 0x06001289 RID: 4745 RVA: 0x00056188 File Offset: 0x00054388
		// (set) Token: 0x0600128A RID: 4746 RVA: 0x00056190 File Offset: 0x00054390
		public SceneModel SceneModel { get; private set; }

		// Token: 0x170004E9 RID: 1257
		// (get) Token: 0x0600128B RID: 4747 RVA: 0x00056199 File Offset: 0x00054399
		// (set) Token: 0x0600128C RID: 4748 RVA: 0x000561A1 File Offset: 0x000543A1
		public BodyPropertiesModel BodyPropertiesModel { get; private set; }

		// Token: 0x170004EA RID: 1258
		// (get) Token: 0x0600128D RID: 4749 RVA: 0x000561AA File Offset: 0x000543AA
		// (set) Token: 0x0600128E RID: 4750 RVA: 0x000561B2 File Offset: 0x000543B2
		public IncidentModel IncidentModel { get; private set; }

		// Token: 0x170004EB RID: 1259
		// (get) Token: 0x0600128F RID: 4751 RVA: 0x000561BB File Offset: 0x000543BB
		// (set) Token: 0x06001290 RID: 4752 RVA: 0x000561C3 File Offset: 0x000543C3
		public FleetManagementModel FleetManagementModel { get; private set; }

		// Token: 0x170004EC RID: 1260
		// (get) Token: 0x06001291 RID: 4753 RVA: 0x000561CC File Offset: 0x000543CC
		// (set) Token: 0x06001292 RID: 4754 RVA: 0x000561D4 File Offset: 0x000543D4
		public ClanMemberPartyRoleModel ClanMemberPartyRoleModel { get; private set; }

		// Token: 0x170004ED RID: 1261
		// (get) Token: 0x06001293 RID: 4755 RVA: 0x000561DD File Offset: 0x000543DD
		// (set) Token: 0x06001294 RID: 4756 RVA: 0x000561E5 File Offset: 0x000543E5
		public BattleWreckageModel BattleWreckageModel { get; private set; }

		// Token: 0x170004EE RID: 1262
		// (get) Token: 0x06001295 RID: 4757 RVA: 0x000561EE File Offset: 0x000543EE
		// (set) Token: 0x06001296 RID: 4758 RVA: 0x000561F6 File Offset: 0x000543F6
		public ShipDistributionModel ShipDistributionModel { get; private set; }

		// Token: 0x170004EF RID: 1263
		// (get) Token: 0x06001297 RID: 4759 RVA: 0x000561FF File Offset: 0x000543FF
		// (set) Token: 0x06001298 RID: 4760 RVA: 0x00056207 File Offset: 0x00054407
		public FerryModel FerryModel { get; private set; }

		// Token: 0x06001299 RID: 4761 RVA: 0x00056210 File Offset: 0x00054410
		private void GetSpecificGameBehaviors()
		{
			if (Campaign.Current.GameMode == CampaignGameMode.Campaign || Campaign.Current.GameMode == CampaignGameMode.Tutorial)
			{
				this.CharacterDevelopmentModel = base.GetGameModel<CharacterDevelopmentModel>();
				this.CharacterStatsModel = base.GetGameModel<CharacterStatsModel>();
				this.EncounterModel = base.GetGameModel<EncounterModel>();
				this.SettlementPatrolModel = base.GetGameModel<SettlementPatrolModel>();
				this.ItemDiscardModel = base.GetGameModel<ItemDiscardModel>();
				this.ValuationModel = base.GetGameModel<ValuationModel>();
				this.MapVisibilityModel = base.GetGameModel<MapVisibilityModel>();
				this.InformationRestrictionModel = base.GetGameModel<InformationRestrictionModel>();
				this.PartySpeedCalculatingModel = base.GetGameModel<PartySpeedModel>();
				this.PartyHealingModel = base.GetGameModel<PartyHealingModel>();
				this.CaravanModel = base.GetGameModel<CaravanModel>();
				this.PartyTrainingModel = base.GetGameModel<PartyTrainingModel>();
				this.PartyTradeModel = base.GetGameModel<PartyTradeModel>();
				this.RansomValueCalculationModel = base.GetGameModel<RansomValueCalculationModel>();
				this.RaidModel = base.GetGameModel<RaidModel>();
				this.CombatSimulationModel = base.GetGameModel<CombatSimulationModel>();
				this.CombatXpModel = base.GetGameModel<CombatXpModel>();
				this.GenericXpModel = base.GetGameModel<GenericXpModel>();
				this.TradeAgreementModel = base.GetGameModel<TradeAgreementModel>();
				this.SmithingModel = base.GetGameModel<SmithingModel>();
				this.MobilePartyFoodConsumptionModel = base.GetGameModel<MobilePartyFoodConsumptionModel>();
				this.PartyImpairmentModel = base.GetGameModel<PartyImpairmentModel>();
				this.PartyFoodBuyingModel = base.GetGameModel<PartyFoodBuyingModel>();
				this.PartyMoraleModel = base.GetGameModel<PartyMoraleModel>();
				this.PartyDesertionModel = base.GetGameModel<PartyDesertionModel>();
				this.HideoutModel = base.GetGameModel<HideoutModel>();
				this.DiplomacyModel = base.GetGameModel<DiplomacyModel>();
				this.AllianceModel = base.GetGameModel<AllianceModel>();
				this.PartyTransitionModel = base.GetGameModel<PartyTransitionModel>();
				this.MinorFactionsModel = base.GetGameModel<MinorFactionsModel>();
				this.KingdomCreationModel = base.GetGameModel<KingdomCreationModel>();
				this.EmissaryModel = base.GetGameModel<EmissaryModel>();
				this.KingdomDecisionPermissionModel = base.GetGameModel<KingdomDecisionPermissionModel>();
				this.VillageProductionCalculatorModel = base.GetGameModel<VillageProductionCalculatorModel>();
				this.RomanceModel = base.GetGameModel<RomanceModel>();
				this.VolunteerModel = base.GetGameModel<VolunteerModel>();
				this.ArmyManagementCalculationModel = base.GetGameModel<ArmyManagementCalculationModel>();
				this.BanditDensityModel = base.GetGameModel<BanditDensityModel>();
				this.EncounterGameMenuModel = base.GetGameModel<EncounterGameMenuModel>();
				this.BattleRewardModel = base.GetGameModel<BattleRewardModel>();
				this.MapTrackModel = base.GetGameModel<MapTrackModel>();
				this.MapDistanceModel = base.GetGameModel<MapDistanceModel>();
				this.PartyNavigationModel = base.GetGameModel<PartyNavigationModel>();
				this.MapWeatherModel = base.GetGameModel<MapWeatherModel>();
				this.TargetScoreCalculatingModel = base.GetGameModel<TargetScoreCalculatingModel>();
				this.PartySizeLimitModel = base.GetGameModel<PartySizeLimitModel>();
				this.PartyShipLimitModel = base.GetGameModel<PartyShipLimitModel>();
				this.PartyWageModel = base.GetGameModel<PartyWageModel>();
				this.PlayerProgressionModel = base.GetGameModel<PlayerProgressionModel>();
				this.InventoryCapacityModel = base.GetGameModel<InventoryCapacityModel>();
				this.TradeItemPriceFactorModel = base.GetGameModel<TradeItemPriceFactorModel>();
				this.SettlementValueModel = base.GetGameModel<SettlementValueModel>();
				this.SettlementEconomyModel = base.GetGameModel<SettlementEconomyModel>();
				this.SettlementMilitiaModel = base.GetGameModel<SettlementMilitiaModel>();
				this.SettlementFoodModel = base.GetGameModel<SettlementFoodModel>();
				this.SettlementLoyaltyModel = base.GetGameModel<SettlementLoyaltyModel>();
				this.SettlementSecurityModel = base.GetGameModel<SettlementSecurityModel>();
				this.SettlementProsperityModel = base.GetGameModel<SettlementProsperityModel>();
				this.SettlementGarrisonModel = base.GetGameModel<SettlementGarrisonModel>();
				this.SettlementTaxModel = base.GetGameModel<SettlementTaxModel>();
				this.HeroAgentLocationModel = base.GetGameModel<HeroAgentLocationModel>();
				this.BarterModel = base.GetGameModel<BarterModel>();
				this.PersuasionModel = base.GetGameModel<PersuasionModel>();
				this.DefectionModel = base.GetGameModel<DefectionModel>();
				this.ClanTierModel = base.GetGameModel<ClanTierModel>();
				this.VassalRewardsModel = base.GetGameModel<VassalRewardsModel>();
				this.ClanPoliticsModel = base.GetGameModel<ClanPoliticsModel>();
				this.ClanFinanceModel = base.GetGameModel<ClanFinanceModel>();
				this.HeirSelectionCalculationModel = base.GetGameModel<HeirSelectionCalculationModel>();
				this.HeroDeathProbabilityCalculationModel = base.GetGameModel<HeroDeathProbabilityCalculationModel>();
				this.BuildingConstructionModel = base.GetGameModel<BuildingConstructionModel>();
				this.BuildingEffectModel = base.GetGameModel<BuildingEffectModel>();
				this.WallHitPointCalculationModel = base.GetGameModel<WallHitPointCalculationModel>();
				this.MarriageModel = base.GetGameModel<MarriageModel>();
				this.AgeModel = base.GetGameModel<AgeModel>();
				this.DailyTroopXpBonusModel = base.GetGameModel<DailyTroopXpBonusModel>();
				this.PregnancyModel = base.GetGameModel<PregnancyModel>();
				this.NotablePowerModel = base.GetGameModel<NotablePowerModel>();
				this.NotableSpawnModel = base.GetGameModel<NotableSpawnModel>();
				this.TournamentModel = base.GetGameModel<TournamentModel>();
				this.SiegeStrategyActionModel = base.GetGameModel<SiegeStrategyActionModel>();
				this.SiegeEventModel = base.GetGameModel<SiegeEventModel>();
				this.SiegeAftermathModel = base.GetGameModel<SiegeAftermathModel>();
				this.SiegeLordsHallFightModel = base.GetGameModel<SiegeLordsHallFightModel>();
				this.CrimeModel = base.GetGameModel<CrimeModel>();
				this.DisguiseDetectionModel = base.GetGameModel<DisguiseDetectionModel>();
				this.BribeCalculationModel = base.GetGameModel<BribeCalculationModel>();
				this.CompanionHiringPriceCalculationModel = base.GetGameModel<CompanionHiringPriceCalculationModel>();
				this.TroopSacrificeModel = base.GetGameModel<TroopSacrificeModel>();
				this.BuildingScoreCalculationModel = base.GetGameModel<BuildingScoreCalculationModel>();
				this.SettlementAccessModel = base.GetGameModel<SettlementAccessModel>();
				this.IssueModel = base.GetGameModel<IssueModel>();
				this.PrisonerRecruitmentCalculationModel = base.GetGameModel<PrisonerRecruitmentCalculationModel>();
				this.PartyTroopUpgradeModel = base.GetGameModel<PartyTroopUpgradeModel>();
				this.TavernMercenaryTroopsModel = base.GetGameModel<TavernMercenaryTroopsModel>();
				this.WorkshopModel = base.GetGameModel<WorkshopModel>();
				this.DifficultyModel = base.GetGameModel<DifficultyModel>();
				this.LocationModel = base.GetGameModel<LocationModel>();
				this.MilitaryPowerModel = base.GetGameModel<MilitaryPowerModel>();
				this.PrisonerDonationModel = base.GetGameModel<PrisonerDonationModel>();
				this.PrisonBreakModel = base.GetGameModel<PrisonBreakModel>();
				this.BattleCaptainModel = base.GetGameModel<BattleCaptainModel>();
				this.BannerItemModel = base.GetGameModel<BannerItemModel>();
				this.DelayedTeleportationModel = base.GetGameModel<DelayedTeleportationModel>();
				this.TroopSupplierProbabilityModel = base.GetGameModel<TroopSupplierProbabilityModel>();
				this.CutsceneSelectionModel = base.GetGameModel<CutsceneSelectionModel>();
				this.EquipmentSelectionModel = base.GetGameModel<EquipmentSelectionModel>();
				this.AlleyModel = base.GetGameModel<AlleyModel>();
				this.VoiceOverModel = base.GetGameModel<VoiceOverModel>();
				this.CampaignTimeModel = base.GetGameModel<CampaignTimeModel>();
				this.VillageTradeModel = base.GetGameModel<VillageTradeModel>();
				this.PartyNavigationModel = base.GetGameModel<PartyNavigationModel>();
				this.MobilePartyAIModel = base.GetGameModel<MobilePartyAIModel>();
				this.HeroCreationModel = base.GetGameModel<HeroCreationModel>();
				this.CampaignShipDamageModel = base.GetGameModel<CampaignShipDamageModel>();
				this.CampaignShipParametersModel = base.GetGameModel<CampaignShipParametersModel>();
				this.BuildingModel = base.GetGameModel<BuildingModel>();
				this.ShipCostModel = base.GetGameModel<ShipCostModel>();
				this.SceneModel = base.GetGameModel<SceneModel>();
				this.IncidentModel = base.GetGameModel<IncidentModel>();
				this.BodyPropertiesModel = base.GetGameModel<BodyPropertiesModel>();
				this.FleetManagementModel = base.GetGameModel<FleetManagementModel>();
				this.ShipStatModel = base.GetGameModel<ShipStatModel>();
				this.ClanMemberPartyRoleModel = base.GetGameModel<ClanMemberPartyRoleModel>();
				this.BattleWreckageModel = base.GetGameModel<BattleWreckageModel>();
				this.ShipDistributionModel = base.GetGameModel<ShipDistributionModel>();
				this.FerryModel = base.GetGameModel<FerryModel>();
			}
		}

		// Token: 0x0600129A RID: 4762 RVA: 0x0005682E File Offset: 0x00054A2E
		public GameModels(IEnumerable<GameModel> inputComponents) : base(inputComponents)
		{
			this.GetSpecificGameBehaviors();
		}
	}
}
