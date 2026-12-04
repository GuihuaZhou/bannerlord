using System;
using System.Linq;
using Helpers;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Issues;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Buildings;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace TaleWorlds.CampaignSystem.GameComponents
{
	// Token: 0x02000157 RID: 343
	public class DefaultSettlementProsperityModel : SettlementProsperityModel
	{
		// Token: 0x06001AB9 RID: 6841 RVA: 0x0008786C File Offset: 0x00085A6C
		public override ExplainedNumber CalculateProsperityChange(Town fortification, bool includeDescriptions = false)
		{
			ExplainedNumber result = new ExplainedNumber(0f, includeDescriptions, null);
			this.CalculateProsperityChangeInternal(fortification, ref result);
			return result;
		}

		// Token: 0x06001ABA RID: 6842 RVA: 0x00087894 File Offset: 0x00085A94
		public override ExplainedNumber CalculateHearthChange(Village village, bool includeDescriptions = false)
		{
			ExplainedNumber result = new ExplainedNumber(0f, includeDescriptions, null);
			this.CalculateHearthChangeInternal(village, ref result, includeDescriptions);
			return result;
		}

		// Token: 0x06001ABB RID: 6843 RVA: 0x000878BC File Offset: 0x00085ABC
		private void CalculateHearthChangeInternal(Village village, ref ExplainedNumber result, bool includeDescriptions)
		{
			if (village.VillageState == Village.VillageStates.Normal)
			{
				result = new ExplainedNumber((village.Hearth < 300f) ? 4f : ((village.Hearth < 600f) ? 1.2f : 0.2f), includeDescriptions, null);
			}
			if (village.VillageState == Village.VillageStates.Looted)
			{
				result.Add(-1f, DefaultSettlementProsperityModel.RaidedText, null);
			}
			if (village.Settlement.OwnerClan != null && village.Settlement.OwnerClan.Kingdom != null && village.Settlement.OwnerClan.Kingdom.ActivePolicies.Contains(DefaultPolicies.GrazingRights))
			{
				result.Add(-0.25f, DefaultPolicies.GrazingRights.Name, null);
			}
			if (village.Bound != null && village.VillageState == Village.VillageStates.Normal)
			{
				PerkHelper.AddPerkBonusForTown(DefaultPerks.Medicine.BushDoctor, village.Bound.Town, true, ref result);
				PerkHelper.AddPerkBonusForTown(DefaultPerks.Athletics.Energetic, village.Bound.Town, false, ref result);
				PerkHelper.AddPerkBonusForTown(DefaultPerks.Steward.AidCorps, village.Bound.Town, false, ref result);
				if (village.Bound.IsFortification)
				{
					village.Bound.Town.AddEffectOfBuildings(BuildingEffectEnum.VillageHeartsPerDay, ref result);
				}
			}
			if (village.Settlement.OwnerClan.Culture.HasFeat(DefaultCulturalFeats.EmpireVillageHearthFeat) && result.ResultNumber >= 0f)
			{
				result.AddFactor(DefaultCulturalFeats.EmpireVillageHearthFeat.EffectBonus, GameTexts.FindText("str_culture", null));
			}
			Settlement bound = village.Bound;
			Hero hero;
			if (bound == null)
			{
				hero = null;
			}
			else
			{
				Town town = bound.Town;
				hero = ((town != null) ? town.Governor : null);
			}
			Hero hero2 = hero;
			if (hero2 != null)
			{
				Settlement currentSettlement = hero2.CurrentSettlement;
				Town town2 = (currentSettlement != null) ? currentSettlement.Town : null;
				Settlement bound2 = village.Bound;
				if (town2 == ((bound2 != null) ? bound2.Town : null) && result.ResultNumber >= 0f)
				{
					TraitEffectHelper.ApplyTraitEffect(hero2, DefaultPersonalityTraitEffects.MercyHearthGrowthEffect, ref result);
				}
			}
			Campaign.Current.Models.IssueModel.GetIssueEffectsOfSettlement(DefaultIssueEffects.VillageHearth, village.Settlement, ref result);
		}

		// Token: 0x06001ABC RID: 6844 RVA: 0x00087AB8 File Offset: 0x00085CB8
		private void CalculateProsperityChangeInternal(Town fortification, ref ExplainedNumber explainedNumber)
		{
			float foodChange = fortification.FoodChange;
			if (fortification.Owner.IsStarving)
			{
				ExplainedNumber explainedNumber2 = new ExplainedNumber((float)((foodChange < 0f) ? ((int)foodChange) : 0), false, null);
				PerkHelper.AddPerkBonusForTown(DefaultPerks.Medicine.HelpingHands, fortification, false, ref explainedNumber2);
				explainedNumber.Add(explainedNumber2.ResultNumber * 0.5f, DefaultSettlementProsperityModel.FoodShortageText, null);
			}
			if (fortification.IsTown)
			{
				if (fortification.Prosperity < 250f)
				{
					explainedNumber.Add(6f, DefaultSettlementProsperityModel.HousingCostsText, null);
				}
				else if (fortification.Prosperity < 500f)
				{
					explainedNumber.Add(5f, DefaultSettlementProsperityModel.HousingCostsText, null);
				}
				else if (fortification.Prosperity < 750f)
				{
					explainedNumber.Add(4f, DefaultSettlementProsperityModel.HousingCostsText, null);
				}
				else if (fortification.Prosperity < 1000f)
				{
					explainedNumber.Add(3f, DefaultSettlementProsperityModel.HousingCostsText, null);
				}
				else if (fortification.Prosperity < 1250f)
				{
					explainedNumber.Add(2f, DefaultSettlementProsperityModel.HousingCostsText, null);
				}
				else if (fortification.Prosperity < 1500f)
				{
					explainedNumber.Add(1f, DefaultSettlementProsperityModel.HousingCostsText, null);
				}
				if (fortification.Prosperity > 21000f)
				{
					explainedNumber.Add(-6f, DefaultSettlementProsperityModel.HousingCostsText, null);
				}
				else if (fortification.Prosperity > 18000f)
				{
					explainedNumber.Add(-5f, DefaultSettlementProsperityModel.HousingCostsText, null);
				}
				else if (fortification.Prosperity > 15000f)
				{
					explainedNumber.Add(-4f, DefaultSettlementProsperityModel.HousingCostsText, null);
				}
				else if (fortification.Prosperity > 12000f)
				{
					explainedNumber.Add(-3f, DefaultSettlementProsperityModel.HousingCostsText, null);
				}
				else if (fortification.Prosperity > 9000f)
				{
					explainedNumber.Add(-2f, DefaultSettlementProsperityModel.HousingCostsText, null);
				}
				else if (fortification.Prosperity > 6000f)
				{
					explainedNumber.Add(-1f, DefaultSettlementProsperityModel.HousingCostsText, null);
				}
			}
			int num = fortification.FoodStocksUpperLimit();
			int num2 = (int)(fortification.FoodStocks + foodChange) - num;
			if (num2 > 0)
			{
				explainedNumber.Add((float)num2 * 0.1f, this.SurplusFoodText, null);
			}
			if (fortification.IsTown)
			{
				int num3 = fortification.SoldItems.Sum(delegate(Town.SellLog x)
				{
					if (x.Category.Properties != ItemCategory.Property.BonusToProsperity)
					{
						return 0;
					}
					return x.Number;
				});
				if (num3 > 0)
				{
					explainedNumber.Add((float)num3 * 0.1f, DefaultSettlementProsperityModel.ProsperityFromMarketText, null);
				}
			}
			PerkHelper.AddPerkBonusForTown(DefaultPerks.Medicine.PristineStreets, fortification, true, ref explainedNumber);
			if (PerkHelper.GetPerkValueForTown(DefaultPerks.Engineering.Apprenticeship, fortification))
			{
				float num4 = 0f;
				foreach (Building building in from x in fortification.Buildings
				where !x.BuildingType.IsDailyProject && x.CurrentLevel > 0
				select x)
				{
					num4 += DefaultPerks.Engineering.Apprenticeship.SecondaryBonus;
				}
				if (num4 > 0f && explainedNumber.ResultNumber > 0f)
				{
					explainedNumber.AddFactor(num4, DefaultPerks.Engineering.Apprenticeship.Name);
				}
			}
			fortification.AddEffectOfBuildings(BuildingEffectEnum.Prosperity, ref explainedNumber);
			foreach (Building building2 in fortification.Buildings)
			{
				if (building2.CurrentLevel > 0 && !building2.BuildingType.IsMilitaryProject && !building2.BuildingType.IsDailyProject)
				{
					PerkHelper.AddPerkBonusForTown(DefaultPerks.Medicine.CleanInfrastructure, fortification, true, ref explainedNumber);
				}
			}
			if (fortification.Loyalty > (float)Campaign.Current.Models.SettlementLoyaltyModel.ThresholdForProsperityBoost && foodChange > 0f)
			{
				explainedNumber.Add(Campaign.Current.Models.SettlementLoyaltyModel.HighLoyaltyProsperityEffect, this.LoyaltyText, null);
			}
			else if (fortification.Loyalty <= (float)Campaign.Current.Models.SettlementLoyaltyModel.ThresholdForProsperityPenalty)
			{
				explainedNumber.Add((float)Campaign.Current.Models.SettlementLoyaltyModel.LowLoyaltyProsperityEffect, this.LoyaltyText, null);
			}
			if ((fortification.IsTown || fortification.IsCastle) && !fortification.CurrentBuilding.IsCurrentlyDefault && fortification.Governor != null && fortification.Governor.GetPerkValue(DefaultPerks.Trade.TrickleDown))
			{
				explainedNumber.Add(DefaultPerks.Trade.TrickleDown.SecondaryBonus, DefaultPerks.Trade.TrickleDown.Name, null);
			}
			if (fortification.Settlement.OwnerClan.Kingdom != null && fortification.IsTown)
			{
				if (fortification.Settlement.OwnerClan.Kingdom.ActivePolicies.Contains(DefaultPolicies.RoadTolls))
				{
					explainedNumber.Add(-0.2f, DefaultPolicies.RoadTolls.Name, null);
				}
				if (fortification.Settlement.OwnerClan.Kingdom.RulingClan == fortification.Settlement.OwnerClan && fortification.Settlement.OwnerClan.Kingdom.ActivePolicies.Contains(DefaultPolicies.ImperialTowns))
				{
					explainedNumber.Add(1f, DefaultPolicies.ImperialTowns.Name, null);
				}
				if (fortification.Settlement.OwnerClan.Kingdom.ActivePolicies.Contains(DefaultPolicies.CrownDuty))
				{
					explainedNumber.Add(-1f, DefaultPolicies.CrownDuty.Name, null);
				}
				if (fortification.Settlement.OwnerClan.Kingdom.ActivePolicies.Contains(DefaultPolicies.WarTax))
				{
					explainedNumber.Add(-1f, DefaultPolicies.WarTax.Name, null);
				}
			}
			this.GetSettlementProsperityChangeDueToIssues(fortification.Settlement, ref explainedNumber);
		}

		// Token: 0x06001ABD RID: 6845 RVA: 0x0008805C File Offset: 0x0008625C
		private void GetSettlementProsperityChangeDueToIssues(Settlement settlement, ref ExplainedNumber result)
		{
			Campaign.Current.Models.IssueModel.GetIssueEffectsOfSettlement(DefaultIssueEffects.SettlementProsperity, settlement, ref result);
		}

		// Token: 0x040008D9 RID: 2265
		private readonly TextObject SurplusFoodText = GameTexts.FindText("str_surplus_food", null);

		// Token: 0x040008DA RID: 2266
		private readonly TextObject LoyaltyText = GameTexts.FindText("str_loyalty", null);

		// Token: 0x040008DB RID: 2267
		private static readonly TextObject FoodShortageText = new TextObject("{=qTFKvGSg}Food Shortage", null);

		// Token: 0x040008DC RID: 2268
		private static readonly TextObject ProsperityFromMarketText = new TextObject("{=RNT5hMVb}Goods From Market", null);

		// Token: 0x040008DD RID: 2269
		private static readonly TextObject RaidedText = new TextObject("{=RVas572P}Raided", null);

		// Token: 0x040008DE RID: 2270
		private static readonly TextObject HousingCostsText = new TextObject("{=ByRAgJy4}Housing Costs", null);
	}
}
