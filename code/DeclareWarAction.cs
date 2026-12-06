using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace TaleWorlds.CampaignSystem.Actions
{
	// Token: 0x020004CE RID: 1230
	public static class DeclareWarAction
	{
		// Token: 0x06004D6F RID: 19823 RVA: 0x001881FC File Offset: 0x001863FC
		private static void ApplyInternal(IFaction faction1, IFaction faction2, DeclareWarAction.DeclareWarDetail declareWarDetail)
		{
			FactionManager.DeclareWar(faction1, faction2);
			if (faction1.IsKingdomFaction && (float)faction2.Fiefs.Count > 1f + (float)faction1.Fiefs.Count * 0.2f)
			{
				Kingdom kingdom = (Kingdom)faction1;
				kingdom.PoliticalStagnation = (int)((float)kingdom.PoliticalStagnation * 0.85f - 3f);
				if (kingdom.PoliticalStagnation < 0)
				{
					kingdom.PoliticalStagnation = 0;
				}
			}
			if (faction2.IsKingdomFaction && (float)faction1.Fiefs.Count > 1f + (float)faction2.Fiefs.Count * 0.2f)
			{
				Kingdom kingdom2 = (Kingdom)faction2;
				kingdom2.PoliticalStagnation = (int)((float)kingdom2.PoliticalStagnation * 0.85f - 3f);
				if (kingdom2.PoliticalStagnation < 0)
				{
					kingdom2.PoliticalStagnation = 0;
				}
			}
			if (faction1 == Hero.MainHero.MapFaction || faction2 == Hero.MainHero.MapFaction)
			{
				IFaction dirtySide = (faction1 == Hero.MainHero.MapFaction) ? faction2 : faction1;
				IEnumerable<Settlement> all = Settlement.All;
				Func<Settlement, bool> predicate;
				Func<Settlement, bool> <>9__0;
				if ((predicate = <>9__0) == null)
				{
					predicate = (<>9__0 = ((Settlement party) => party.IsVisible && party.MapFaction == dirtySide));
				}
				foreach (Settlement settlement in all.Where(predicate))
				{
					settlement.Party.SetVisualAsDirty();
				}
				IEnumerable<MobileParty> all2 = MobileParty.All;
				Func<MobileParty, bool> predicate2;
				Func<MobileParty, bool> <>9__1;
				if ((predicate2 = <>9__1) == null)
				{
					predicate2 = (<>9__1 = ((MobileParty party) => party.IsVisible && party.MapFaction == dirtySide));
				}
				foreach (MobileParty mobileParty in all2.Where(predicate2))
				{
					mobileParty.Party.SetVisualAsDirty();
				}
			}
			CampaignEventDispatcher.Instance.OnWarDeclared(faction1, faction2, declareWarDetail);
		}

		// Token: 0x06004D70 RID: 19824 RVA: 0x001883F8 File Offset: 0x001865F8
		public static void ApplyByKingdomDecision(IFaction faction1, IFaction faction2)
		{
			DeclareWarAction.ApplyInternal(faction1, faction2, DeclareWarAction.DeclareWarDetail.CausedByKingdomDecision);
		}

		// Token: 0x06004D71 RID: 19825 RVA: 0x00188402 File Offset: 0x00186602
		public static void ApplyByDefault(IFaction faction1, IFaction faction2)
		{
			DeclareWarAction.ApplyInternal(faction1, faction2, DeclareWarAction.DeclareWarDetail.Default);
		}

		// Token: 0x06004D72 RID: 19826 RVA: 0x0018840C File Offset: 0x0018660C
		public static void ApplyByPlayerHostility(IFaction faction1, IFaction faction2)
		{
			DeclareWarAction.ApplyInternal(faction1, faction2, DeclareWarAction.DeclareWarDetail.CausedByPlayerHostility);
		}

		// Token: 0x06004D73 RID: 19827 RVA: 0x00188416 File Offset: 0x00186616
		public static void ApplyByRebellion(IFaction faction1, IFaction faction2)
		{
			DeclareWarAction.ApplyInternal(faction1, faction2, DeclareWarAction.DeclareWarDetail.CausedByRebellion);
		}

		// Token: 0x06004D74 RID: 19828 RVA: 0x00188420 File Offset: 0x00186620
		public static void ApplyByCrimeRatingChange(IFaction faction1, IFaction faction2)
		{
			DeclareWarAction.ApplyInternal(faction1, faction2, DeclareWarAction.DeclareWarDetail.CausedByCrimeRatingChange);
		}

		// Token: 0x06004D75 RID: 19829 RVA: 0x0018842A File Offset: 0x0018662A
		public static void ApplyByKingdomCreation(IFaction faction1, IFaction faction2)
		{
			DeclareWarAction.ApplyInternal(faction1, faction2, DeclareWarAction.DeclareWarDetail.CausedByKingdomCreation);
		}

		// Token: 0x06004D76 RID: 19830 RVA: 0x00188434 File Offset: 0x00186634
		public static void ApplyByClaimOnThrone(IFaction faction1, IFaction faction2)
		{
			DeclareWarAction.ApplyInternal(faction1, faction2, DeclareWarAction.DeclareWarDetail.CausedByClaimOnThrone);
		}

		// Token: 0x06004D77 RID: 19831 RVA: 0x0018843E File Offset: 0x0018663E
		public static void ApplyByCallToWarAgreement(IFaction faction1, IFaction faction2)
		{
			DeclareWarAction.ApplyInternal(faction1, faction2, DeclareWarAction.DeclareWarDetail.CausedByCallToWarAgreement);
		}

		// Token: 0x06004D78 RID: 19832 RVA: 0x00188448 File Offset: 0x00186648
		public static void ApplyByQuest(IFaction faction1, IFaction faction2)
		{
			DeclareWarAction.ApplyInternal(faction1, faction2, DeclareWarAction.DeclareWarDetail.CausedByQuest);
		}

		// Token: 0x020008E4 RID: 2276
		public enum DeclareWarDetail
		{
			// Token: 0x0400267A RID: 9850
			Default,
			// Token: 0x0400267B RID: 9851
			CausedByPlayerHostility,
			// Token: 0x0400267C RID: 9852
			CausedByKingdomDecision,
			// Token: 0x0400267D RID: 9853
			CausedByRebellion,
			// Token: 0x0400267E RID: 9854
			CausedByCrimeRatingChange,
			// Token: 0x0400267F RID: 9855
			CausedByKingdomCreation,
			// Token: 0x04002680 RID: 9856
			CausedByClaimOnThrone,
			// Token: 0x04002681 RID: 9857
			CausedByCallToWarAgreement,
			// Token: 0x04002682 RID: 9858
			CausedByQuest
		}
	}
}
