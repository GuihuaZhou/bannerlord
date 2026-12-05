using System;

namespace TaleWorlds.CampaignSystem.Actions
{
	// Token: 0x020004BF RID: 1215
	public static class ChangeClanInfluenceAction
	{
		// Token: 0x06004D27 RID: 19751 RVA: 0x00186BE1 File Offset: 0x00184DE1
		private static void ApplyInternal(Clan clan, float amount)
		{
			clan.Influence += amount;
			CampaignEventDispatcher.Instance.OnClanInfluenceChanged(clan, amount);
		}

		// Token: 0x06004D28 RID: 19752 RVA: 0x00186BFD File Offset: 0x00184DFD
		public static void Apply(Clan clan, float amount)
		{
			ChangeClanInfluenceAction.ApplyInternal(clan, amount);
		}
	}
}
