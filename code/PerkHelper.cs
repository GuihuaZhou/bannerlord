using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Helpers
{
	// Token: 0x0200001D RID: 29
	public static class PerkHelper
	{
		// Token: 0x060000FC RID: 252 RVA: 0x0000D650 File Offset: 0x0000B850
		public static void ClearPerksForSkill(Hero hero, SkillObject skill)
		{
			foreach (PerkObject perkObject in PerkObject.All)
			{
				if (perkObject.Skill == skill)
				{
					PerkHelper.ClearPermanentBonusesIfExists(hero, perkObject);
					hero.SetPerkValueInternal(perkObject, false);
				}
			}
			PartyBase.MainParty.MemberRoster.UpdateVersion();
			hero.HitPoints = MathF.Min(hero.HitPoints, hero.MaxHitPoints);
		}

		// Token: 0x060000FD RID: 253 RVA: 0x0000D6DC File Offset: 0x0000B8DC
		public static IEnumerable<PerkObject> GetCaptainPerksForTroopUsages(TroopUsageFlags troopUsageFlags, BattleEnvironment battleEnvironment = BattleEnvironment.Any)
		{
			List<PerkObject> list = new List<PerkObject>();
			foreach (PerkObject perkObject in PerkObject.All)
			{
				float num;
				if (perkObject.PrimaryRole == PartyRole.Captain && perkObject.PrimaryTroopUsageMask != TroopUsageFlags.Undefined && PerkHelper.TryGetPerkEffectBonus(perkObject, true, out num, battleEnvironment) && (perkObject.PrimaryTroopUsageMask == TroopUsageFlags.Any || troopUsageFlags.HasAllFlags(perkObject.PrimaryTroopUsageMask)))
				{
					list.Add(perkObject);
				}
				else if (perkObject.SecondaryRole == PartyRole.Captain && perkObject.SecondaryTroopUsageMask != TroopUsageFlags.Undefined && PerkHelper.TryGetPerkEffectBonus(perkObject, false, out num, battleEnvironment) && (perkObject.SecondaryTroopUsageMask == TroopUsageFlags.Any || troopUsageFlags.HasAllFlags(perkObject.SecondaryTroopUsageMask)))
				{
					list.Add(perkObject);
				}
			}
			return list;
		}

		// Token: 0x060000FE RID: 254 RVA: 0x0000D7B8 File Offset: 0x0000B9B8
		public static bool PlayerHasAnyItemDonationPerk()
		{
			return MobileParty.MainParty.HasPerk(DefaultPerks.Steward.GivingHands, false) || MobileParty.MainParty.HasPerk(DefaultPerks.Steward.PaidInPromise, true);
		}

		// Token: 0x060000FF RID: 255 RVA: 0x0000D7E0 File Offset: 0x0000B9E0
		public static bool TryGetPerkEffectBonus(PerkObject perk, bool isPrimary, out float bonus, BattleEnvironment battleEnvironment = BattleEnvironment.Any)
		{
			bonus = (isPrimary ? perk.PrimaryBonus : perk.SecondaryBonus);
			if (battleEnvironment == BattleEnvironment.Any)
			{
				return true;
			}
			PerkObject.EffectEnvironment effectEnvironment = isPrimary ? perk.PrimaryEffectEnvironment : perk.SecondaryEffectEnvironment;
			if (battleEnvironment == BattleEnvironment.Land)
			{
				if (effectEnvironment == PerkObject.EffectEnvironment.NavalOnly)
				{
					bonus = 0f;
					return false;
				}
				return true;
			}
			else
			{
				if (effectEnvironment == PerkObject.EffectEnvironment.LandOnly)
				{
					bonus = 0f;
					return false;
				}
				if (effectEnvironment == PerkObject.EffectEnvironment.NavalReduced)
				{
					bonus *= 0.5f;
				}
				return true;
			}
		}

		// Token: 0x06000100 RID: 256 RVA: 0x0000D848 File Offset: 0x0000BA48
		public static bool AddPerkBonusForParty(PerkObject perk, MobileParty party, bool isPrimaryBonus, ref ExplainedNumber stat, BattleEnvironment battleEnvironment = BattleEnvironment.Any)
		{
			if (party == null)
			{
				return false;
			}
			if (battleEnvironment == BattleEnvironment.Any)
			{
				battleEnvironment = party.CurrentBattleEnvironment;
			}
			float number;
			if (PerkHelper.TryGetPerkEffectBonus(perk, isPrimaryBonus, out number, battleEnvironment) && party.GetPerkOwnerHero(perk, !isPrimaryBonus) != null)
			{
				EffectIncrementType effectIncrementType = isPrimaryBonus ? perk.PrimaryIncrementType : perk.SecondaryIncrementType;
				PerkHelper.AddToStat(ref stat, effectIncrementType, number, perk.Name);
				return true;
			}
			return false;
		}

		// Token: 0x06000101 RID: 257 RVA: 0x0000D8A4 File Offset: 0x0000BAA4
		public static bool AddPerkBonusForCharacter(PerkObject perk, CharacterObject character, bool isPrimaryBonus, ref ExplainedNumber bonuses, BattleEnvironment battleEnvironment = BattleEnvironment.Any)
		{
			float number;
			if (character == null || !PerkHelper.TryGetPerkEffectBonus(perk, isPrimaryBonus, out number, battleEnvironment))
			{
				return false;
			}
			PartyRole partyRole = isPrimaryBonus ? perk.PrimaryRole : perk.SecondaryRole;
			EffectIncrementType effectIncrementType = isPrimaryBonus ? perk.PrimaryIncrementType : perk.SecondaryIncrementType;
			if (partyRole == PartyRole.Personal && character.GetPerkValue(perk))
			{
				PerkHelper.AddToStat(ref bonuses, effectIncrementType, number, perk.Name);
				return true;
			}
			if (partyRole == PartyRole.ClanLeader && character.IsHero)
			{
				Clan clan = character.HeroObject.Clan;
				if (((clan != null) ? clan.Leader : null) != null && character.HeroObject.Clan.Leader.GetPerkValue(perk))
				{
					PerkHelper.AddToStat(ref bonuses, effectIncrementType, number, perk.Name);
					return true;
				}
			}
			return false;
		}

		// Token: 0x06000102 RID: 258 RVA: 0x0000D954 File Offset: 0x0000BB54
		public static bool AddEpicPerkBonusForCharacter(PerkObject perk, CharacterObject character, SkillObject skillType, bool isPrimaryBonus, ref ExplainedNumber bonuses, int skillRequired, int effectiveSkill = -1, BattleEnvironment battleEnvironment = BattleEnvironment.Any)
		{
			if (character == null || !character.GetPerkValue(perk))
			{
				return false;
			}
			int num = (effectiveSkill >= 0) ? effectiveSkill : character.GetSkillValue(skillType);
			float num2;
			if (num > skillRequired && PerkHelper.TryGetPerkEffectBonus(perk, isPrimaryBonus, out num2, battleEnvironment))
			{
				EffectIncrementType effectIncrementType = isPrimaryBonus ? perk.PrimaryIncrementType : perk.SecondaryIncrementType;
				float number = num2 * (float)(num - skillRequired);
				PerkHelper.AddToStat(ref bonuses, effectIncrementType, number, perk.Name);
				return true;
			}
			return false;
		}

		// Token: 0x06000103 RID: 259 RVA: 0x0000D9C0 File Offset: 0x0000BBC0
		public static bool AddPerkBonusFromCaptain(PerkObject perk, CharacterObject captainCharacter, ref ExplainedNumber bonuses, BattleEnvironment battleEnvironment = BattleEnvironment.Any)
		{
			bool flag = perk.PrimaryRole == PartyRole.Captain;
			float number;
			if ((flag || perk.SecondaryRole == PartyRole.Captain) && captainCharacter != null && captainCharacter.GetPerkValue(perk) && PerkHelper.TryGetPerkEffectBonus(perk, flag, out number, battleEnvironment))
			{
				EffectIncrementType effectIncrementType = flag ? perk.PrimaryIncrementType : perk.SecondaryIncrementType;
				PerkHelper.AddToStat(ref bonuses, effectIncrementType, number, perk.Name);
				return true;
			}
			return false;
		}

		// Token: 0x06000104 RID: 260 RVA: 0x0000DA20 File Offset: 0x0000BC20
		public static bool AddPerkBonusForTown(PerkObject perk, Town town, bool isPrimaryBonus, ref ExplainedNumber bonuses)
		{
			Hero governor = town.Governor;
			if (governor != null && governor.GetPerkValue(perk) && governor.CurrentSettlement != null && governor.CurrentSettlement == town.Settlement)
			{
				EffectIncrementType effectIncrementType = isPrimaryBonus ? perk.PrimaryIncrementType : perk.SecondaryIncrementType;
				float number = isPrimaryBonus ? perk.PrimaryBonus : perk.SecondaryBonus;
				PerkHelper.AddToStat(ref bonuses, effectIncrementType, number, perk.Name);
				return true;
			}
			return false;
		}

		// Token: 0x06000105 RID: 261 RVA: 0x0000DA8C File Offset: 0x0000BC8C
		public static bool GetPerkValueForTown(PerkObject perk, Town town)
		{
			if (perk.PrimaryRole == PartyRole.ClanLeader || perk.SecondaryRole == PartyRole.ClanLeader)
			{
				Clan ownerClan = town.Owner.Settlement.OwnerClan;
				Hero hero = (ownerClan != null) ? ownerClan.Leader : null;
				if (hero != null && hero.GetPerkValue(perk))
				{
					return true;
				}
			}
			if (perk.PrimaryRole == PartyRole.Governor || perk.SecondaryRole == PartyRole.Governor)
			{
				Hero governor = town.Governor;
				if (governor != null && governor.GetPerkValue(perk) && governor.CurrentSettlement != null && governor.CurrentSettlement == town.Settlement)
				{
					return true;
				}
			}
			return false;
		}

		// Token: 0x06000106 RID: 262 RVA: 0x0000DB14 File Offset: 0x0000BD14
		public static List<PerkObject> GetGovernorPerksForHero(Hero hero)
		{
			List<PerkObject> list = new List<PerkObject>();
			foreach (PerkObject perkObject in PerkObject.All)
			{
				if ((perkObject.PrimaryRole == PartyRole.Governor || perkObject.SecondaryRole == PartyRole.Governor) && hero.GetPerkValue(perkObject))
				{
					list.Add(perkObject);
				}
			}
			return list;
		}

		// Token: 0x06000107 RID: 263 RVA: 0x0000DB88 File Offset: 0x0000BD88
		public static ValueTuple<TextObject, TextObject> GetGovernorEngineeringSkillEffectForHero(Hero governor)
		{
			if (governor != null && governor.GetSkillValue(DefaultSkills.Engineering) > 0)
			{
				SkillEffect townProjectBuildingBonus = DefaultSkillEffects.TownProjectBuildingBonus;
				int skillValue = governor.GetSkillValue(townProjectBuildingBonus.EffectedSkill);
				TextObject effectDescriptionForSkillLevel = SkillHelper.GetEffectDescriptionForSkillLevel(townProjectBuildingBonus, skillValue);
				return new ValueTuple<TextObject, TextObject>(DefaultSkills.Engineering.Name, effectDescriptionForSkillLevel);
			}
			return new ValueTuple<TextObject, TextObject>(TextObject.GetEmpty(), new TextObject("{=0rBsbw1T}No effect", null));
		}

		// Token: 0x06000108 RID: 264 RVA: 0x0000DBE8 File Offset: 0x0000BDE8
		public static int AvailablePerkCountOfHero(Hero hero)
		{
			MBList<PerkObject> mblist = new MBList<PerkObject>();
			foreach (PerkObject perkObject in PerkObject.All)
			{
				SkillObject skill = perkObject.Skill;
				if ((float)hero.GetSkillValue(skill) >= perkObject.RequiredSkillValue && !hero.GetPerkValue(perkObject) && (perkObject.AlternativePerk == null || !hero.GetPerkValue(perkObject.AlternativePerk)) && !mblist.Contains(perkObject.AlternativePerk))
				{
					mblist.Add(perkObject);
				}
			}
			return mblist.Count;
		}

		// Token: 0x06000109 RID: 265 RVA: 0x0000DC8C File Offset: 0x0000BE8C
		private static void ClearPermanentBonusesIfExists(Hero hero, PerkObject perk)
		{
			if (!hero.GetPerkValue(perk))
			{
				return;
			}
			if (perk == DefaultPerks.Crafting.VigorousSmith)
			{
				hero.HeroDeveloper.RemoveAttribute(DefaultCharacterAttributes.Vigor, 1);
				return;
			}
			if (perk == DefaultPerks.Crafting.StrongSmith)
			{
				hero.HeroDeveloper.RemoveAttribute(DefaultCharacterAttributes.Control, 1);
				return;
			}
			if (perk == DefaultPerks.Crafting.EnduringSmith)
			{
				hero.HeroDeveloper.RemoveAttribute(DefaultCharacterAttributes.Endurance, 1);
				return;
			}
			if (perk == DefaultPerks.Crafting.WeaponMasterSmith)
			{
				hero.HeroDeveloper.RemoveFocus(DefaultSkills.OneHanded, 1);
				hero.HeroDeveloper.RemoveFocus(DefaultSkills.TwoHanded, 1);
				return;
			}
			if (perk == DefaultPerks.Athletics.Durable)
			{
				hero.HeroDeveloper.RemoveAttribute(DefaultCharacterAttributes.Endurance, 1);
				return;
			}
			if (perk == DefaultPerks.Athletics.Steady)
			{
				hero.HeroDeveloper.RemoveAttribute(DefaultCharacterAttributes.Control, 1);
				return;
			}
			if (perk == DefaultPerks.Athletics.Strong)
			{
				hero.HeroDeveloper.RemoveAttribute(DefaultCharacterAttributes.Vigor, 1);
			}
		}

		// Token: 0x0600010A RID: 266 RVA: 0x0000DD69 File Offset: 0x0000BF69
		private static void AddToStat(ref ExplainedNumber stat, EffectIncrementType effectIncrementType, float number, TextObject text)
		{
			if (effectIncrementType == EffectIncrementType.Add)
			{
				stat.Add(number, text, null);
				return;
			}
			if (effectIncrementType == EffectIncrementType.AddFactor)
			{
				stat.AddFactor(number, text);
			}
		}

		// Token: 0x04000004 RID: 4
		public const float NavalMultiplier = 0.5f;
	}
}
