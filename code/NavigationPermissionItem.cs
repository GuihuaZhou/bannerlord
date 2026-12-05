using System;
using TaleWorlds.Localization;

namespace TaleWorlds.CampaignSystem
{
	// Token: 0x0200009C RID: 156
	public struct NavigationPermissionItem
	{
		// Token: 0x17000533 RID: 1331
		// (get) Token: 0x06001331 RID: 4913 RVA: 0x00057F90 File Offset: 0x00056190
		// (set) Token: 0x06001332 RID: 4914 RVA: 0x00057F98 File Offset: 0x00056198
		public bool IsAuthorized { get; private set; }

		// Token: 0x17000534 RID: 1332
		// (get) Token: 0x06001333 RID: 4915 RVA: 0x00057FA1 File Offset: 0x000561A1
		// (set) Token: 0x06001334 RID: 4916 RVA: 0x00057FA9 File Offset: 0x000561A9
		public TextObject ReasonString { get; private set; }

		// Token: 0x06001335 RID: 4917 RVA: 0x00057FB2 File Offset: 0x000561B2
		public NavigationPermissionItem(bool isAuthorized, TextObject reasonString)
		{
			this.IsAuthorized = isAuthorized;
			this.ReasonString = reasonString;
		}
	}
}
