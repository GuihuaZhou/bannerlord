using System;
using System.Collections.Generic;
using TaleWorlds.Localization;

namespace TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement
{
	// Token: 0x02000125 RID: 293
	public readonly struct ClanCardSelectionInfo
	{
		// Token: 0x06001A8B RID: 6795 RVA: 0x000643C5 File Offset: 0x000625C5
		public ClanCardSelectionInfo(TextObject title, IEnumerable<ClanCardSelectionItemInfo> items, Action<List<object>, Action> onClosedAction, bool isMultiSelection, int minimumSelection = 1, int maximumSelection = 0)
		{
			this.Title = title;
			this.Items = items;
			this.OnClosedAction = onClosedAction;
			this.IsMultiSelection = isMultiSelection;
			this.MinimumSelection = minimumSelection;
			this.MaximumSelection = maximumSelection;
		}

		// Token: 0x04000C3D RID: 3133
		public readonly TextObject Title;

		// Token: 0x04000C3E RID: 3134
		public readonly IEnumerable<ClanCardSelectionItemInfo> Items;

		// Token: 0x04000C3F RID: 3135
		public readonly Action<List<object>, Action> OnClosedAction;

		// Token: 0x04000C40 RID: 3136
		public readonly bool IsMultiSelection;

		// Token: 0x04000C41 RID: 3137
		public readonly int MinimumSelection;

		// Token: 0x04000C42 RID: 3138
		public readonly int MaximumSelection;
	}
}
