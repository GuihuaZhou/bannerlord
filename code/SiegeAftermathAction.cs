using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace TaleWorlds.CampaignSystem.Actions
{
	// Token: 0x020004F0 RID: 1264
	public static class SiegeAftermathAction
	{
		// Token: 0x06004E08 RID: 19976 RVA: 0x0018B808 File Offset: 0x00189A08
		private static void ApplyInternal(MobileParty attackerParty, Settlement settlement, SiegeAftermathAction.SiegeAftermath aftermathType, Clan previousSettlementOwner, Dictionary<MobileParty, float> partyContributions)
		{
			CampaignEventDispatcher.Instance.OnSiegeAftermathApplied(attackerParty, settlement, aftermathType, previousSettlementOwner, partyContributions);
		}

		// Token: 0x06004E09 RID: 19977 RVA: 0x0018B81A File Offset: 0x00189A1A
		public static void ApplyAftermath(MobileParty attackerParty, Settlement settlement, SiegeAftermathAction.SiegeAftermath aftermathType, Clan previousSettlementOwner, Dictionary<MobileParty, float> partyContributions)
		{
			SiegeAftermathAction.ApplyInternal(attackerParty, settlement, aftermathType, previousSettlementOwner, partyContributions);
		}

		// Token: 0x020008F6 RID: 2294
		public enum SiegeAftermath
		{
			// Token: 0x040026D1 RID: 9937
			Devastate,
			// Token: 0x040026D2 RID: 9938
			Pillage,
			// Token: 0x040026D3 RID: 9939
			ShowMercy
		}
	}
}
