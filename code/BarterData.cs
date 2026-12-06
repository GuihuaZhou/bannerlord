using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem.BarterSystem.Barterables;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace TaleWorlds.CampaignSystem.BarterSystem
{
	// Token: 0x02000498 RID: 1176
	public class BarterData
	{
		// Token: 0x17000EC1 RID: 3777
		// (get) Token: 0x06004BBB RID: 19387 RVA: 0x001821B9 File Offset: 0x001803B9
		public IFaction OffererMapFaction
		{
			get
			{
				Hero offererHero = this.OffererHero;
				return ((offererHero != null) ? offererHero.MapFaction : null) ?? this.OffererParty.MapFaction;
			}
		}

		// Token: 0x17000EC2 RID: 3778
		// (get) Token: 0x06004BBC RID: 19388 RVA: 0x001821DC File Offset: 0x001803DC
		public IFaction OtherMapFaction
		{
			get
			{
				Hero otherHero = this.OtherHero;
				return ((otherHero != null) ? otherHero.MapFaction : null) ?? this.OtherParty.MapFaction;
			}
		}

		// Token: 0x17000EC3 RID: 3779
		// (get) Token: 0x06004BBD RID: 19389 RVA: 0x001821FF File Offset: 0x001803FF
		public bool IsAiBarter { get; }

		// Token: 0x06004BBE RID: 19390 RVA: 0x00182208 File Offset: 0x00180408
		public BarterData(Hero offerer, Hero other, PartyBase offererParty, PartyBase otherParty, BarterManager.BarterContextInitializer contextInitializer = null, int persuasionCostReduction = 0, bool isAiBarter = false)
		{
			this.OffererParty = offererParty;
			this.OtherParty = otherParty;
			this.OffererHero = offerer;
			this.OtherHero = other;
			this.ContextInitializer = contextInitializer;
			this.PersuasionCostReduction = persuasionCostReduction;
			this._barterables = new List<Barterable>(16);
			this._barterGroups = Campaign.Current.Models.DiplomacyModel.GetBarterGroups().ToList<BarterGroup>();
			this.IsAiBarter = isAiBarter;
		}

		// Token: 0x06004BBF RID: 19391 RVA: 0x0018227C File Offset: 0x0018047C
		public void AddBarterable<T>(Barterable barterable, bool isContextDependent = false)
		{
			foreach (BarterGroup barterGroup in this._barterGroups)
			{
				if (barterGroup is T)
				{
					barterable.Initialize(barterGroup, isContextDependent);
					this._barterables.Add(barterable);
					break;
				}
			}
		}

		// Token: 0x06004BC0 RID: 19392 RVA: 0x001822E8 File Offset: 0x001804E8
		public void AddBarterGroup(BarterGroup barterGroup)
		{
			this._barterGroups.Add(barterGroup);
		}

		// Token: 0x06004BC1 RID: 19393 RVA: 0x001822F6 File Offset: 0x001804F6
		public List<BarterGroup> GetBarterGroups()
		{
			return this._barterGroups;
		}

		// Token: 0x06004BC2 RID: 19394 RVA: 0x001822FE File Offset: 0x001804FE
		public List<Barterable> GetBarterables()
		{
			return this._barterables;
		}

		// Token: 0x06004BC3 RID: 19395 RVA: 0x00182308 File Offset: 0x00180508
		public BarterGroup GetBarterGroup<T>()
		{
			IEnumerable<T> source = this._barterGroups.OfType<T>();
			if (source.IsEmpty<T>())
			{
				return null;
			}
			return source.First<T>() as BarterGroup;
		}

		// Token: 0x06004BC4 RID: 19396 RVA: 0x0018233B File Offset: 0x0018053B
		public List<Barterable> GetOfferedBarterables()
		{
			return (from barterable in this.GetBarterables()
			where barterable.IsOffered
			select barterable).ToList<Barterable>();
		}

		// Token: 0x04001511 RID: 5393
		public readonly Hero OffererHero;

		// Token: 0x04001512 RID: 5394
		public readonly Hero OtherHero;

		// Token: 0x04001513 RID: 5395
		public readonly PartyBase OffererParty;

		// Token: 0x04001514 RID: 5396
		public readonly PartyBase OtherParty;

		// Token: 0x04001515 RID: 5397
		private List<Barterable> _barterables;

		// Token: 0x04001516 RID: 5398
		private List<BarterGroup> _barterGroups;

		// Token: 0x04001517 RID: 5399
		public readonly BarterManager.BarterContextInitializer ContextInitializer;

		// Token: 0x04001518 RID: 5400
		public readonly int PersuasionCostReduction;
	}
}
