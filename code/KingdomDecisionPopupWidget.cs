using System;
using System.Collections.Generic;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;

namespace TaleWorlds.MountAndBlade.GauntletUI.Widgets.Kingdom
{
	// Token: 0x02000139 RID: 313
	public class KingdomDecisionPopupWidget : Widget
	{
		// Token: 0x170005CE RID: 1486
		// (get) Token: 0x06001065 RID: 4197 RVA: 0x0002D2B1 File Offset: 0x0002B4B1
		// (set) Token: 0x06001066 RID: 4198 RVA: 0x0002D2B9 File Offset: 0x0002B4B9
		public int DelayAfterKingsDecision { get; set; } = 5;

		// Token: 0x06001067 RID: 4199 RVA: 0x0002D2C2 File Offset: 0x0002B4C2
		public KingdomDecisionPopupWidget(UIContext context) : base(context)
		{
		}

		// Token: 0x06001068 RID: 4200 RVA: 0x0002D2DD File Offset: 0x0002B4DD
		protected override void OnLateUpdate(float dt)
		{
			base.OnLateUpdate(dt);
			if (this._kingDecisionDoneTime != -1f && base.EventManager.Time - this._kingDecisionDoneTime > (float)this.DelayAfterKingsDecision)
			{
				this.ExecuteFinalDone();
			}
		}

		// Token: 0x06001069 RID: 4201 RVA: 0x0002D314 File Offset: 0x0002B514
		private void ExecuteFinalDone()
		{
			base.EventFired("FinalDone", Array.Empty<object>());
			this._kingDecisionDoneTime = -1f;
			List<Widget> allChildrenRecursive = base.GetAllChildrenRecursive(null);
			for (int i = 0; i < allChildrenRecursive.Count; i++)
			{
				KingdomDecisionOptionWidget kingdomDecisionOptionWidget;
				if ((kingdomDecisionOptionWidget = (allChildrenRecursive[i] as KingdomDecisionOptionWidget)) != null)
				{
					kingdomDecisionOptionWidget.OnFinalDone();
				}
			}
		}

		// Token: 0x0600106A RID: 4202 RVA: 0x0002D36C File Offset: 0x0002B56C
		private void OnKingsDecisionDone()
		{
			this._kingDecisionDoneTime = base.EventManager.Time;
			List<Widget> allChildrenRecursive = base.GetAllChildrenRecursive(null);
			for (int i = 0; i < allChildrenRecursive.Count; i++)
			{
				KingdomDecisionOptionWidget kingdomDecisionOptionWidget;
				if ((kingdomDecisionOptionWidget = (allChildrenRecursive[i] as KingdomDecisionOptionWidget)) != null)
				{
					kingdomDecisionOptionWidget.OnKingsDecisionDone();
				}
			}
		}

		// Token: 0x170005CF RID: 1487
		// (get) Token: 0x0600106B RID: 4203 RVA: 0x0002D3B9 File Offset: 0x0002B5B9
		// (set) Token: 0x0600106C RID: 4204 RVA: 0x0002D3C1 File Offset: 0x0002B5C1
		[Editor(false)]
		public bool IsKingsDecisionDone
		{
			get
			{
				return this._isKingsDecisionDone;
			}
			set
			{
				if (this._isKingsDecisionDone != value)
				{
					this._isKingsDecisionDone = value;
					base.OnPropertyChanged(value, "IsKingsDecisionDone");
					if (value)
					{
						this.OnKingsDecisionDone();
					}
				}
			}
		}

		// Token: 0x04000775 RID: 1909
		private float _kingDecisionDoneTime = -1f;

		// Token: 0x04000776 RID: 1910
		private bool _isKingsDecisionDone;
	}
}
