using System;
using TaleWorlds.Localization;

namespace TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement
{
	// Token: 0x02000120 RID: 288
	public readonly struct ClanCardSelectionItemPropertyInfo
	{
		// Token: 0x06001A60 RID: 6752 RVA: 0x00063CE8 File Offset: 0x00061EE8
		public ClanCardSelectionItemPropertyInfo(TextObject title, TextObject value)
		{
			this.Title = title;
			this.Value = value;
		}

		// Token: 0x06001A61 RID: 6753 RVA: 0x00063D08 File Offset: 0x00061F08
		public ClanCardSelectionItemPropertyInfo(TextObject value)
		{
			this.Title = null;
			this.Value = value;
		}

		// Token: 0x06001A62 RID: 6754 RVA: 0x00063D25 File Offset: 0x00061F25
		public static TextObject CreateLabeledValueText(TextObject label, TextObject value)
		{
			TextObject textObject = new TextObject("{=!}<span style=\"Label\">{LABEL}</span>: {VALUE}", null);
			textObject.SetTextVariable("LABEL", label);
			textObject.SetTextVariable("VALUE", value);
			return textObject;
		}

		// Token: 0x06001A63 RID: 6755 RVA: 0x00063D4C File Offset: 0x00061F4C
		public static TextObject CreateActionGoldChangeText(int goldChange)
		{
			if (goldChange != 0)
			{
				bool flag = goldChange > 0;
				string arg = flag ? "PositiveChange" : "NegativeChange";
				TextObject textObject = flag ? new TextObject("{=8N1EdPB3}You will earn {GOLD}{GOLD_ICON}", null) : new TextObject("{=kjaACKUq}This action will cost {GOLD}{GOLD_ICON}", null);
				textObject.SetTextVariable("GOLD", string.Format("<span style=\"{0}\">{1}</span>", arg, Math.Abs(goldChange)));
				textObject.SetTextVariable("GOLD_ICON", "{=!}<img src=\"General\\Icons\\Coin@2x\" extend=\"6\">");
				return textObject;
			}
			return TextObject.GetEmpty();
		}

		// Token: 0x04000C13 RID: 3091
		public readonly TextObject Title;

		// Token: 0x04000C14 RID: 3092
		public readonly TextObject Value;
	}
}
