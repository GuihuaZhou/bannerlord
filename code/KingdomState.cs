using System;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace TaleWorlds.CampaignSystem.GameState
{
	// Token: 0x020003B0 RID: 944
	public class KingdomState : GameState
	{
		// Token: 0x17000CCB RID: 3275
		// (get) Token: 0x060036F1 RID: 14065 RVA: 0x000DF858 File Offset: 0x000DDA58
		public override bool IsMenuState
		{
			get
			{
				return true;
			}
		}

		// Token: 0x17000CCC RID: 3276
		// (get) Token: 0x060036F2 RID: 14066 RVA: 0x000DF85B File Offset: 0x000DDA5B
		// (set) Token: 0x060036F3 RID: 14067 RVA: 0x000DF863 File Offset: 0x000DDA63
		public Army InitialSelectedArmy { get; private set; }

		// Token: 0x17000CCD RID: 3277
		// (get) Token: 0x060036F4 RID: 14068 RVA: 0x000DF86C File Offset: 0x000DDA6C
		// (set) Token: 0x060036F5 RID: 14069 RVA: 0x000DF874 File Offset: 0x000DDA74
		public Settlement InitialSelectedSettlement { get; private set; }

		// Token: 0x17000CCE RID: 3278
		// (get) Token: 0x060036F6 RID: 14070 RVA: 0x000DF87D File Offset: 0x000DDA7D
		// (set) Token: 0x060036F7 RID: 14071 RVA: 0x000DF885 File Offset: 0x000DDA85
		public Clan InitialSelectedClan { get; private set; }

		// Token: 0x17000CCF RID: 3279
		// (get) Token: 0x060036F8 RID: 14072 RVA: 0x000DF88E File Offset: 0x000DDA8E
		// (set) Token: 0x060036F9 RID: 14073 RVA: 0x000DF896 File Offset: 0x000DDA96
		public PolicyObject InitialSelectedPolicy { get; private set; }

		// Token: 0x17000CD0 RID: 3280
		// (get) Token: 0x060036FA RID: 14074 RVA: 0x000DF89F File Offset: 0x000DDA9F
		// (set) Token: 0x060036FB RID: 14075 RVA: 0x000DF8A7 File Offset: 0x000DDAA7
		public Kingdom InitialSelectedKingdom { get; private set; }

		// Token: 0x17000CD1 RID: 3281
		// (get) Token: 0x060036FC RID: 14076 RVA: 0x000DF8B0 File Offset: 0x000DDAB0
		// (set) Token: 0x060036FD RID: 14077 RVA: 0x000DF8B8 File Offset: 0x000DDAB8
		public KingdomDecision InitialSelectedDecision { get; private set; }

		// Token: 0x17000CD2 RID: 3282
		// (get) Token: 0x060036FE RID: 14078 RVA: 0x000DF8C1 File Offset: 0x000DDAC1
		// (set) Token: 0x060036FF RID: 14079 RVA: 0x000DF8C9 File Offset: 0x000DDAC9
		public IKingdomStateHandler Handler
		{
			get
			{
				return this._handler;
			}
			set
			{
				this._handler = value;
			}
		}

		// Token: 0x06003700 RID: 14080 RVA: 0x000DF8D2 File Offset: 0x000DDAD2
		public KingdomState()
		{
		}

		// Token: 0x06003701 RID: 14081 RVA: 0x000DF8DA File Offset: 0x000DDADA
		public KingdomState(KingdomDecision initialSelectedDecision)
		{
			this.InitialSelectedDecision = initialSelectedDecision;
		}

		// Token: 0x06003702 RID: 14082 RVA: 0x000DF8E9 File Offset: 0x000DDAE9
		public KingdomState(Army initialSelectedArmy)
		{
			this.InitialSelectedArmy = initialSelectedArmy;
		}

		// Token: 0x06003703 RID: 14083 RVA: 0x000DF8F8 File Offset: 0x000DDAF8
		public KingdomState(Settlement initialSelectedSettlement)
		{
			this.InitialSelectedSettlement = initialSelectedSettlement;
		}

		// Token: 0x06003704 RID: 14084 RVA: 0x000DF908 File Offset: 0x000DDB08
		public KingdomState(IFaction initialSelectedFaction)
		{
			Clan initialSelectedClan;
			if ((initialSelectedClan = (initialSelectedFaction as Clan)) != null)
			{
				this.InitialSelectedClan = initialSelectedClan;
				return;
			}
			Kingdom initialSelectedKingdom;
			if ((initialSelectedKingdom = (initialSelectedFaction as Kingdom)) != null)
			{
				this.InitialSelectedKingdom = initialSelectedKingdom;
			}
		}

		// Token: 0x06003705 RID: 14085 RVA: 0x000DF93E File Offset: 0x000DDB3E
		public KingdomState(PolicyObject initialSelectedPolicy)
		{
			this.InitialSelectedPolicy = initialSelectedPolicy;
		}

		// Token: 0x04000F74 RID: 3956
		private IKingdomStateHandler _handler;
	}
}
