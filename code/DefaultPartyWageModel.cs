using System;
using Helpers;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Buildings;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace TaleWorlds.CampaignSystem.GameComponents
{
	// Token: 0x02000145 RID: 325
	public class DefaultPartyWageModel : PartyWageModel
	{
		// Token: 0x170006B4 RID: 1716
		// (get) Token: 0x06001A1F RID: 6687 RVA: 0x000834BD File Offset: 0x000816BD
		public override int MaxWagePaymentLimit
		{
			get
			{
				return 10000;
			}
		}

		// Token: 0x06001A20 RID: 6688 RVA: 0x000834C4 File Offset: 0x000816C4
		public override int GetCharacterWage(CharacterObject character)
		{
			int num;
			switch (character.Tier)
			{
			case 0:
				num = 1;
				break;
			case 1:
				num = 2;
				break;
			case 2:
				num = 3;
				break;
			case 3:
				num = 5;
				break;
			case 4:
				num = 8;
				break;
			case 5:
				num = 12;
				break;
			case 6:
				num = 17;
				break;
			default:
				num = 23;
				break;
			}
			if (character.Occupation == Occupation.Mercenary)
			{
				num = (int)((float)num * 1.5f);
			}
			return num;
		}

		// Token: 0x06001A21 RID: 6689 RVA: 0x00083534 File Offset: 0x00081734
		public override ExplainedNumber GetTotalWage(MobileParty mobileParty, TroopRoster troopRoster, bool includeDescriptions = false)
		{
			int num = 0;
			int num2 = 0;
			int num3 = 0;
			int num4 = 0;
			int num5 = 0;
			int num6 = 0;
			bool flag = !mobileParty.HasPerk(DefaultPerks.Steward.AidCorps, false);
			int num7 = 0;
			int num8 = 0;
			for (int i = 0; i < troopRoster.Count; i++)
			{
				TroopRosterElement elementCopyAtIndex = troopRoster.GetElementCopyAtIndex(i);
				CharacterObject character = elementCopyAtIndex.Character;
				if (!flag)
				{
					int number = elementCopyAtIndex.Number;
					int woundedNumber = elementCopyAtIndex.WoundedNumber;
				}
				else
				{
					int number2 = elementCopyAtIndex.Number;
				}
				if (character.IsHero)
				{
					bool flag2 = mobileParty.IsMainParty && character.HeroObject.Clan == Clan.PlayerClan && character.HeroObject.Occupation == Occupation.Lord;
					Hero heroObject = elementCopyAtIndex.Character.HeroObject;
					Clan clan = character.HeroObject.Clan;
					if (heroObject != ((clan != null) ? clan.Leader : null) && !flag2)
					{
						if (mobileParty.LeaderHero != null && mobileParty.LeaderHero.GetPerkValue(DefaultPerks.Steward.PaidInPromise))
						{
							int num9 = MathF.Round((float)character.TroopWage * (1f + DefaultPerks.Steward.PaidInPromise.PrimaryBonus));
							num += num9;
						}
						else
						{
							num += character.TroopWage;
						}
					}
				}
				else
				{
					int num10 = character.TroopWage * elementCopyAtIndex.Number;
					num += num10;
					if (character.Culture.IsBandit)
					{
						num6 += num10;
					}
					if (character.IsInfantry)
					{
						num2 += num10;
					}
					if (character.IsMounted)
					{
						num3 += num10;
					}
					if (character.Occupation == Occupation.CaravanGuard)
					{
						num7 += num10;
					}
					if (character.Occupation == Occupation.Mercenary)
					{
						num8 += num10;
					}
					if (character.IsRanged)
					{
						num4 += num10;
						if (character.Tier >= 4)
						{
							num5 += num10;
						}
					}
				}
			}
			if (mobileParty.LeaderHero != null && mobileParty.LeaderHero.GetPerkValue(DefaultPerks.Roguery.DeepPockets))
			{
				num -= num6;
				ExplainedNumber explainedNumber = new ExplainedNumber((float)num6, false, null);
				PerkHelper.AddPerkBonusForCharacter(DefaultPerks.Roguery.DeepPockets, mobileParty.LeaderHero.CharacterObject, false, ref explainedNumber, mobileParty.CurrentBattleEnvironment);
				num += (int)explainedNumber.ResultNumber;
			}
			if (num5 > 0)
			{
				num -= num5;
				ExplainedNumber explainedNumber2 = new ExplainedNumber((float)num5, false, null);
				PerkHelper.AddPerkBonusForParty(DefaultPerks.Crossbow.PickedShots, mobileParty, true, ref explainedNumber2, BattleEnvironment.Any);
				num += (int)explainedNumber2.ResultNumber;
			}
			ExplainedNumber result = new ExplainedNumber((float)num, includeDescriptions, null);
			result.LimitMin(0f);
			ExplainedNumber explainedNumber3 = new ExplainedNumber(1f, false, null);
			if (mobileParty.IsGarrison)
			{
				Settlement currentSettlement = mobileParty.CurrentSettlement;
				if (((currentSettlement != null) ? currentSettlement.Town : null) != null)
				{
					if (mobileParty.CurrentSettlement.IsFortification)
					{
						PerkHelper.AddPerkBonusForTown(DefaultPerks.OneHanded.MilitaryTradition, mobileParty.CurrentSettlement.Town, false, ref result);
						PerkHelper.AddPerkBonusForTown(DefaultPerks.TwoHanded.Berserker, mobileParty.CurrentSettlement.Town, false, ref result);
						PerkHelper.AddPerkBonusForTown(DefaultPerks.Steward.DrillSergant, mobileParty.CurrentSettlement.Town, false, ref result);
						float troopRatio = (float)num2 / result.BaseNumber;
						this.CalculatePartialGarrisonWageReduction(troopRatio, mobileParty, DefaultPerks.Polearm.StandardBearer, ref result, true);
						float troopRatio2 = (float)num4 / result.BaseNumber;
						this.CalculatePartialGarrisonWageReduction(troopRatio2, mobileParty, DefaultPerks.Crossbow.PeasantLeader, ref result, true);
						float troopRatio3 = (float)num3 / result.BaseNumber;
						this.CalculatePartialGarrisonWageReduction(troopRatio3, mobileParty, DefaultPerks.Riding.CavalryTactics, ref result, true);
					}
					if (mobileParty.CurrentSettlement.IsCastle)
					{
						PerkHelper.AddPerkBonusForTown(DefaultPerks.Bow.HunterClan, mobileParty.CurrentSettlement.Town, false, ref result);
						PerkHelper.AddPerkBonusForTown(DefaultPerks.Steward.StiffUpperLip, mobileParty.CurrentSettlement.Town, false, ref result);
					}
					FeatHelper.ApplyCultureFeat(mobileParty.CurrentSettlement.Owner.Culture, DefaultCulturalFeats.EmpireGarrisonWageFeat, ref result);
					mobileParty.CurrentSettlement.Town.AddEffectOfBuildings(BuildingEffectEnum.GarrisonWageReduction, ref explainedNumber3);
				}
			}
			float value = (mobileParty.LeaderHero != null && mobileParty.LeaderHero.Clan.Kingdom != null && !mobileParty.LeaderHero.Clan.IsUnderMercenaryService && mobileParty.LeaderHero.Clan.Kingdom.ActivePolicies.Contains(DefaultPolicies.MilitaryCoronae)) ? 0.1f : 0f;
			if (mobileParty.HasPerk(DefaultPerks.Trade.SwordForBarter, true))
			{
				float num11 = (float)num7 / result.BaseNumber;
				if (num11 > 0f)
				{
					float value2 = DefaultPerks.Trade.SwordForBarter.SecondaryBonus * num11;
					result.AddFactor(value2, DefaultPerks.Trade.SwordForBarter.Name);
				}
			}
			if (mobileParty.HasPerk(DefaultPerks.Steward.Contractors, false))
			{
				float num12 = (float)num8 / result.BaseNumber;
				if (num12 > 0f)
				{
					result.AddFactor(DefaultPerks.Steward.Contractors.PrimaryBonus * num12, DefaultPerks.Steward.Contractors.Name);
				}
			}
			if (mobileParty.HasPerk(DefaultPerks.Trade.MercenaryConnections, true))
			{
				float num13 = (float)num8 / result.BaseNumber;
				if (num13 > 0f)
				{
					result.AddFactor(DefaultPerks.Trade.MercenaryConnections.SecondaryBonus * num13, DefaultPerks.Trade.MercenaryConnections.Name);
				}
			}
			result.AddFactor(value, DefaultPolicies.MilitaryCoronae.Name);
			result.AddFactor(explainedNumber3.ResultNumber - 1f, this._buildingEffects);
			FeatHelper.ApplyCultureFeat(mobileParty.Party, DefaultCulturalFeats.AseraiIncreasedWageFeat, ref result);
			PerkHelper.AddPerkBonusForParty(DefaultPerks.Steward.Frugal, mobileParty, true, ref result, BattleEnvironment.Any);
			if (mobileParty.Army != null)
			{
				PerkHelper.AddPerkBonusForParty(DefaultPerks.Steward.EfficientCampaigner, mobileParty, false, ref result, BattleEnvironment.Any);
			}
			if (mobileParty.SiegeEvent != null && mobileParty.SiegeEvent.BesiegerCamp.HasInvolvedPartyForEventType(mobileParty.Party, MapEvent.BattleTypes.Siege))
			{
				PerkHelper.AddPerkBonusForParty(DefaultPerks.Steward.MasterOfWarcraft, mobileParty, true, ref result, BattleEnvironment.Any);
			}
			if (mobileParty.EffectiveQuartermaster != null)
			{
				PerkHelper.AddEpicPerkBonusForCharacter(DefaultPerks.Steward.PriceOfLoyalty, mobileParty.EffectiveQuartermaster.CharacterObject, DefaultSkills.Steward, true, ref result, Campaign.Current.Models.CharacterDevelopmentModel.MaxSkillRequiredForEpicPerkBonus, -1, mobileParty.CurrentBattleEnvironment);
			}
			if (mobileParty.CurrentSettlement != null)
			{
				PerkHelper.AddPerkBonusForParty(DefaultPerks.Trade.ContentTrades, mobileParty, false, ref result, BattleEnvironment.Any);
			}
			if (mobileParty.LeaderHero != null)
			{
				TraitEffectHelper.ApplyTraitEffect(mobileParty.LeaderHero, DefaultPersonalityTraitEffects.GenerosityUpkeepReductionEffect, ref result);
			}
			else if (mobileParty.IsGarrison)
			{
				Settlement currentSettlement2 = mobileParty.CurrentSettlement;
				Hero hero;
				if (currentSettlement2 == null)
				{
					hero = null;
				}
				else
				{
					Town town = currentSettlement2.Town;
					hero = ((town != null) ? town.Governor : null);
				}
				Hero hero2 = hero;
				if (hero2 != null && hero2.CurrentSettlement == mobileParty.CurrentSettlement)
				{
					TraitEffectHelper.ApplyTraitEffect(hero2, DefaultPersonalityTraitEffects.GenerosityUpkeepReductionEffect, ref result);
				}
			}
			return result;
		}

		// Token: 0x06001A22 RID: 6690 RVA: 0x00083B68 File Offset: 0x00081D68
		private void CalculatePartialGarrisonWageReduction(float troopRatio, MobileParty mobileParty, PerkObject perk, ref ExplainedNumber garrisonWageReductionMultiplier, bool isSecondaryEffect)
		{
			if (troopRatio > 0f && mobileParty.CurrentSettlement.Town.Governor != null && PerkHelper.GetPerkValueForTown(perk, mobileParty.CurrentSettlement.Town))
			{
				garrisonWageReductionMultiplier.AddFactor(isSecondaryEffect ? (perk.SecondaryBonus * troopRatio) : (perk.PrimaryBonus * troopRatio), perk.Name);
			}
		}

		// Token: 0x06001A23 RID: 6691 RVA: 0x00083BC8 File Offset: 0x00081DC8
		public override ExplainedNumber GetTroopRecruitmentCost(CharacterObject troop, Hero buyerHero, bool withoutItemCost = false)
		{
			ExplainedNumber result;
			if (troop.Level <= 1)
			{
				result = new ExplainedNumber(10f, false, null);
			}
			else if (troop.Level <= 6)
			{
				result = new ExplainedNumber(20f, false, null);
			}
			else if (troop.Level <= 11)
			{
				result = new ExplainedNumber(50f, false, null);
			}
			else if (troop.Level <= 16)
			{
				result = new ExplainedNumber(100f, false, null);
			}
			else if (troop.Level <= 21)
			{
				result = new ExplainedNumber(200f, false, null);
			}
			else if (troop.Level <= 26)
			{
				result = new ExplainedNumber(400f, false, null);
			}
			else if (troop.Level <= 31)
			{
				result = new ExplainedNumber(600f, false, null);
			}
			else if (troop.Level <= 36)
			{
				result = new ExplainedNumber(1000f, false, null);
			}
			else
			{
				result = new ExplainedNumber(1500f, false, null);
			}
			if (troop.Equipment.Horse.Item != null && !withoutItemCost)
			{
				if (troop.Level < 26)
				{
					result.Add(150f, null, null);
				}
				else
				{
					result.Add(500f, null, null);
				}
			}
			bool flag = troop.Occupation == Occupation.Mercenary || troop.Occupation == Occupation.Gangster || troop.Occupation == Occupation.CaravanGuard;
			if (flag)
			{
				result.Add(result.BaseNumber * 2f, null, null);
			}
			if (buyerHero != null)
			{
				MobileParty partyBelongedTo = buyerHero.PartyBelongedTo;
				if (partyBelongedTo != null)
				{
					if (troop.Tier >= 2)
					{
						PerkHelper.AddPerkBonusForParty(DefaultPerks.Throwing.HeadHunter, partyBelongedTo, false, ref result, BattleEnvironment.Any);
					}
					if (troop.IsInfantry)
					{
						PerkHelper.AddPerkBonusForParty(DefaultPerks.OneHanded.ChinkInTheArmor, partyBelongedTo, false, ref result, BattleEnvironment.Any);
						PerkHelper.AddPerkBonusForParty(DefaultPerks.TwoHanded.ShowOfStrength, partyBelongedTo, false, ref result, BattleEnvironment.Any);
						PerkHelper.AddPerkBonusForParty(DefaultPerks.Polearm.HardyFrontline, partyBelongedTo, false, ref result, BattleEnvironment.Any);
					}
					else if (troop.IsRanged)
					{
						PerkHelper.AddPerkBonusForParty(DefaultPerks.Bow.RenownedArcher, partyBelongedTo, false, ref result, BattleEnvironment.Any);
						PerkHelper.AddPerkBonusForParty(DefaultPerks.Crossbow.Piercer, partyBelongedTo, false, ref result, BattleEnvironment.Any);
					}
					PerkHelper.AddPerkBonusForParty(DefaultPerks.Steward.Frugal, partyBelongedTo, false, ref result, BattleEnvironment.Any);
				}
				if (troop.IsMounted)
				{
					FeatHelper.ApplyCultureFeat(buyerHero.Culture, DefaultCulturalFeats.KhuzaitRecruitUpgradeFeat, ref result);
				}
				if (flag)
				{
					PerkHelper.AddPerkBonusForCharacter(DefaultPerks.Trade.SwordForBarter, buyerHero.CharacterObject, true, ref result, BattleEnvironment.Any);
					PerkHelper.AddPerkBonusForCharacter(DefaultPerks.Charm.SlickNegotiator, buyerHero.CharacterObject, true, ref result, BattleEnvironment.Any);
				}
			}
			result.LimitMin(1f);
			return result;
		}

		// Token: 0x040008AC RID: 2220
		private readonly TextObject _cultureText = GameTexts.FindText("str_culture", null);

		// Token: 0x040008AD RID: 2221
		private readonly TextObject _buildingEffects = GameTexts.FindText("str_building_effects", null);

		// Token: 0x040008AE RID: 2222
		private const float MercenaryWageFactor = 1.5f;
	}
}
