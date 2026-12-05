using System;
using TaleWorlds.Library.EventSystem;
using TaleWorlds.Localization;

namespace SandBox.View.Map.Navigation.NavigationElements
{
	// Token: 0x0200006D RID: 109
	public class ClanScreenPermissionEvent : EventBase
	{
		// Token: 0x17000091 RID: 145
		// (get) Token: 0x060004C5 RID: 1221 RVA: 0x00025B12 File Offset: 0x00023D12
		// (set) Token: 0x060004C6 RID: 1222 RVA: 0x00025B1A File Offset: 0x00023D1A
		public Action<bool, TextObject> IsClanScreenAvailable { get; private set; }

		// Token: 0x060004C7 RID: 1223 RVA: 0x00025B23 File Offset: 0x00023D23
		public ClanScreenPermissionEvent(Action<bool, TextObject> isClanScreenAvailable)
		{
			this.IsClanScreenAvailable = isClanScreenAvailable;
		}
	}
}
