using System;
using TaleWorlds.Library;

namespace TaleWorlds.CampaignSystem.Actions
{
	// Token: 0x020004C8 RID: 1224
	public static class ChangeRelationAction
	{
		// Token: 0x06004D51 RID: 19793 RVA: 0x00187D04 File Offset: 0x00185F04
		private static void ApplyInternal(Hero originalHero, Hero originalGainedRelationWith, int relationChange, bool showQuickNotification, ChangeRelationAction.ChangeRelationDetail detail)
		{
			relationChange = Campaign.Current.Models.DiplomacyModel.GetEffectiveRelationChange(originalHero, originalGainedRelationWith, relationChange);
			if (relationChange != 0)
			{
				Hero hero;
				Hero hero2;
				Campaign.Current.Models.DiplomacyModel.GetHeroesForEffectiveRelation(originalHero, originalGainedRelationWith, out hero, out hero2);
				int value = CharacterRelationManager.GetHeroRelation(hero, hero2) + relationChange;
				value = MBMath.ClampInt(value, -100, 100);
				hero.SetPersonalRelation(hero2, value);
				CampaignEventDispatcher.Instance.OnHeroRelationChanged(hero, hero2, relationChange, showQuickNotification, detail, originalHero, originalGainedRelationWith);
			}
		}

		// Token: 0x06004D52 RID: 19794 RVA: 0x00187D78 File Offset: 0x00185F78
		private static void ApplyInternalBySet(Hero originalHero, Hero originalGainedRelationWith, int relationAmount, bool showQuickNotification, ChangeRelationAction.ChangeRelationDetail detail)
		{
			Hero hero;
			Hero hero2;
			Campaign.Current.Models.DiplomacyModel.GetHeroesForEffectiveRelation(originalHero, originalGainedRelationWith, out hero, out hero2);
			int heroRelation = CharacterRelationManager.GetHeroRelation(hero, hero2);
			int num = relationAmount - heroRelation;
			if (num != 0)
			{
				hero.SetPersonalRelation(hero2, relationAmount);
				CampaignEventDispatcher.Instance.OnHeroRelationChanged(hero, hero2, num, showQuickNotification, detail, originalHero, originalGainedRelationWith);
			}
		}

		// Token: 0x06004D53 RID: 19795 RVA: 0x00187DC8 File Offset: 0x00185FC8
		public static void ApplyPlayerRelation(Hero gainedRelationWith, int relation, bool affectRelatives = true, bool showQuickNotification = true)
		{
			ChangeRelationAction.ApplyInternal(Hero.MainHero, gainedRelationWith, relation, showQuickNotification, ChangeRelationAction.ChangeRelationDetail.Default);
		}

		// Token: 0x06004D54 RID: 19796 RVA: 0x00187DD8 File Offset: 0x00185FD8
		public static void ApplyRelationChangeBetweenHeroes(Hero hero, Hero gainedRelationWith, int relationChange, bool showQuickNotification = true)
		{
			ChangeRelationAction.ApplyInternal(hero, gainedRelationWith, relationChange, showQuickNotification, ChangeRelationAction.ChangeRelationDetail.Default);
		}

		// Token: 0x06004D55 RID: 19797 RVA: 0x00187DE4 File Offset: 0x00185FE4
		public static void ApplyEmissaryRelation(Hero emissary, Hero gainedRelationWith, int relationChange, bool showQuickNotification = true)
		{
			ChangeRelationAction.ApplyInternal(emissary, gainedRelationWith, relationChange, showQuickNotification, ChangeRelationAction.ChangeRelationDetail.Emissary);
		}

		// Token: 0x06004D56 RID: 19798 RVA: 0x00187DF0 File Offset: 0x00185FF0
		public static void SetRelationBetweenHeroes(Hero hero, Hero gainedRelationWith, int newRelation, bool showQuickNotification = true)
		{
			ChangeRelationAction.ApplyInternalBySet(hero, gainedRelationWith, newRelation, showQuickNotification, ChangeRelationAction.ChangeRelationDetail.Default);
		}

		// Token: 0x020008E2 RID: 2274
		public enum ChangeRelationDetail
		{
			// Token: 0x0400266D RID: 9837
			Default,
			// Token: 0x0400266E RID: 9838
			Emissary
		}
	}
}
