using System;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;

namespace TaleWorlds.CampaignSystem.GameComponents
{
	// Token: 0x02000148 RID: 328
	public class DefaultPregnancyModel : PregnancyModel
	{
		// Token: 0x170006B5 RID: 1717
		// (get) Token: 0x06001A31 RID: 6705 RVA: 0x000844D0 File Offset: 0x000826D0
		public override float PregnancyDurationInDays
		{
			get
			{
				return (float)((Campaign.Current.Options.AccelerationMode == GameAccelerationMode.Fast) ? 18 : 36);
			}
		}

		// Token: 0x170006B6 RID: 1718
		// (get) Token: 0x06001A32 RID: 6706 RVA: 0x000844EB File Offset: 0x000826EB
		public override float MaternalMortalityProbabilityInLabor
		{
			get
			{
				return 0.015f;
			}
		}

		// Token: 0x170006B7 RID: 1719
		// (get) Token: 0x06001A33 RID: 6707 RVA: 0x000844F2 File Offset: 0x000826F2
		public override float StillbirthProbability
		{
			get
			{
				return 0.01f;
			}
		}

		// Token: 0x170006B8 RID: 1720
		// (get) Token: 0x06001A34 RID: 6708 RVA: 0x000844F9 File Offset: 0x000826F9
		public override float DeliveringFemaleOffspringProbability
		{
			get
			{
				return 0.51f;
			}
		}

		// Token: 0x170006B9 RID: 1721
		// (get) Token: 0x06001A35 RID: 6709 RVA: 0x00084500 File Offset: 0x00082700
		public override float DeliveringTwinsProbability
		{
			get
			{
				return 0.03f;
			}
		}

		// Token: 0x06001A36 RID: 6710 RVA: 0x00084507 File Offset: 0x00082707
		private bool IsHeroAgeSuitableForPregnancy(Hero hero)
		{
			return hero.Age >= 18f && hero.Age <= 45f;
		}

		// Token: 0x06001A37 RID: 6711 RVA: 0x00084528 File Offset: 0x00082728
		public override float GetDailyChanceOfPregnancyForHero(Hero hero)
		{
			int num = hero.Children.Count + 1;
			float num2 = (float)(4 + 4 * hero.Clan.Tier);
			int count = hero.Clan.AliveLords.Count;
			float num3 = (hero != Hero.MainHero && hero.Spouse != Hero.MainHero) ? Math.Min(1f, (2f * num2 - (float)count) / num2) : 1f;
			float num4 = (1.2f - (hero.Age - 18f) * 0.04f) / (float)(num * num) * 0.12f * num3;
			float baseNumber = (hero.Spouse != null && this.IsHeroAgeSuitableForPregnancy(hero)) ? num4 : 0f;
			ExplainedNumber explainedNumber = new ExplainedNumber(baseNumber, false, null);
			bool perkValue = hero.GetPerkValue(DefaultPerks.Charm.Virile);
			bool perkValue2 = hero.Spouse.GetPerkValue(DefaultPerks.Charm.Virile);
			if (perkValue || perkValue2)
			{
				explainedNumber.AddFactor(DefaultPerks.Charm.Virile.PrimaryBonus, DefaultPerks.Charm.Virile.Name);
			}
			return explainedNumber.ResultNumber;
		}

		// Token: 0x040008AF RID: 2223
		private const int MinPregnancyAge = 18;

		// Token: 0x040008B0 RID: 2224
		private const int MaxPregnancyAge = 45;
	}
}
