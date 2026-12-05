using System;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;

namespace TaleWorlds.MountAndBlade.GauntletUI.Widgets.Kingdom
{
	// Token: 0x02000133 RID: 307
	public class DecisionSupporterGridWidget : GridWidget
	{
		// Token: 0x170005B4 RID: 1460
		// (get) Token: 0x0600101A RID: 4122 RVA: 0x0002C931 File Offset: 0x0002AB31
		// (set) Token: 0x0600101B RID: 4123 RVA: 0x0002C939 File Offset: 0x0002AB39
		public int VisibleCount { get; set; } = 4;

		// Token: 0x170005B5 RID: 1461
		// (get) Token: 0x0600101C RID: 4124 RVA: 0x0002C942 File Offset: 0x0002AB42
		// (set) Token: 0x0600101D RID: 4125 RVA: 0x0002C94A File Offset: 0x0002AB4A
		public TextWidget MoreTextWidget { get; set; }

		// Token: 0x0600101E RID: 4126 RVA: 0x0002C953 File Offset: 0x0002AB53
		public DecisionSupporterGridWidget(UIContext context) : base(context)
		{
		}

		// Token: 0x0600101F RID: 4127 RVA: 0x0002C963 File Offset: 0x0002AB63
		protected override void OnChildAdded(Widget child)
		{
			base.OnChildAdded(child);
			child.IsVisible = (child.GetSiblingIndex() < this.VisibleCount);
			this.UpdateMoreText();
		}

		// Token: 0x06001020 RID: 4128 RVA: 0x0002C988 File Offset: 0x0002AB88
		private void UpdateMoreText()
		{
			if (this.MoreTextWidget != null)
			{
				this.MoreTextWidget.IsVisible = (base.ChildCount > this.VisibleCount);
				if (this.MoreTextWidget.IsVisible)
				{
					this.MoreTextWidget.Text = "+" + (base.ChildCount - this.VisibleCount);
				}
			}
		}
	}
}
