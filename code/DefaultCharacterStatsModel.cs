using System;
using Helpers;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace TaleWorlds.CampaignSystem.GameComponents
{
	// Token: 0x02000109 RID: 265
	public class DefaultCharacterStatsModel : CharacterStatsModel
	{
		// Token: 0x17000660 RID: 1632
		// (get) Token: 0x06001777 RID: 6007 RVA: 0x0006D269 File Offset: 0x0006B469
		public override int MaxCharacterTier
		{
			get
			{
				return 6;
			}
		}

		// Token: 0x06001778 RID: 6008 RVA: 0x0006D26C File Offset: 0x0006B46C
		public override int WoundedHitPointLimit(Hero hero)
		{
			return 20;
		}

		// Token: 0x06001779 RID: 6009 RVA: 0x0006D270 File Offset: 0x0006B470
		public override int GetTier(CharacterObject character)
		{
			if (character.IsHero)
			{
				return 0;
			}
			return MathF.Min(MathF.Max(MathF.Ceiling(((float)character.Level - 5f) / 5f), 0), Campaign.Current.Models.CharacterStatsModel.MaxCharacterTier);
		}

		// Token: 0x0600177A RID: 6010 RVA: 0x0006D2C0 File Offset: 0x0006B4C0
		public override ExplainedNumber MaxHitpoints(CharacterObject character, bool includeDescriptions = false)
		{
			ExplainedNumber result = new ExplainedNumber(100f, includeDescriptions, null);
			PerkHelper.AddPerkBonusForCharacter(DefaultPerks.OneHanded.Trainer, character, true, ref result, BattleEnvironment.Any);
			PerkHelper.AddPerkBonusForCharacter(DefaultPerks.TwoHanded.ThickHides, character, true, ref result, BattleEnvironment.Any);
			PerkHelper.AddPerkBonusForCharacter(DefaultPerks.Medicine.DoctorsOath, character, false, ref result, BattleEnvironment.Any);
			PerkHelper.AddPerkBonusForCharacter(DefaultPerks.Medicine.FortitudeTonic, character, false, ref result, BattleEnvironment.Any);
			PerkHelper.AddPerkBonusForCharacter(DefaultPerks.Athletics.WellBuilt, character, true, ref result, BattleEnvironment.Any);
			PerkHelper.AddPerkBonusForCharacter(DefaultPerks.OneHanded.UnwaveringDefense, character, true, ref result, BattleEnvironment.Any);
			PerkHelper.AddPerkBonusForCharacter(DefaultPerks.Medicine.PreventiveMedicine, character, true, ref result, BattleEnvironment.Any);
			if (character.IsHero && character.HeroObject.PartyBelongedTo != null && character.HeroObject.PartyBelongedTo.LeaderHero != character.HeroObject)
			{
				PerkHelper.AddPerkBonusForParty(DefaultPerks.Medicine.FortitudeTonic, character.HeroObject.PartyBelongedTo, true, ref result, BattleEnvironment.Any);
			}
			PerkHelper.AddEpicPerkBonusForCharacter(DefaultPerks.Athletics.MightyBlow, character, DefaultSkills.Athletics, false, ref result, Campaign.Current.Models.CharacterDevelopmentModel.MaxSkillRequiredForEpicPerkBonus, -1, BattleEnvironment.Any);
			return result;
		}
	}
}
