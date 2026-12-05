using System;
using System.Linq;
using SandBox.View.Map.Navigation.NavigationElements;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace SandBox.View.Map.Navigation
{
	// Token: 0x02000069 RID: 105
	public class MapNavigationHandler : INavigationHandler
	{
		// Token: 0x06000494 RID: 1172 RVA: 0x0002508F File Offset: 0x0002328F
		public INavigationElement[] GetElements()
		{
			return this._elements;
		}

		// Token: 0x17000087 RID: 135
		// (get) Token: 0x06000495 RID: 1173 RVA: 0x00025097 File Offset: 0x00023297
		// (set) Token: 0x06000496 RID: 1174 RVA: 0x0002509F File Offset: 0x0002329F
		public bool IsNavigationLocked { get; set; }

		// Token: 0x17000088 RID: 136
		// (get) Token: 0x06000497 RID: 1175 RVA: 0x000250A8 File Offset: 0x000232A8
		public bool IsEscapeMenuActive
		{
			get
			{
				return this._elements.Any(delegate(INavigationElement e)
				{
					EscapeMenuNavigationElement escapeMenuNavigationElement;
					return (escapeMenuNavigationElement = (e as EscapeMenuNavigationElement)) != null && escapeMenuNavigationElement.IsActive;
				});
			}
		}

		// Token: 0x06000498 RID: 1176 RVA: 0x000250D4 File Offset: 0x000232D4
		public MapNavigationHandler()
		{
			this._game = Game.Current;
			this._elements = this.OnCreateElements();
		}

		// Token: 0x06000499 RID: 1177 RVA: 0x000250F4 File Offset: 0x000232F4
		public bool IsAnyElementActive()
		{
			for (int i = 0; i < this._elements.Length; i++)
			{
				if (this._elements[i].IsActive)
				{
					return true;
				}
			}
			return false;
		}

		// Token: 0x0600049A RID: 1178 RVA: 0x00025128 File Offset: 0x00023328
		protected virtual INavigationElement[] OnCreateElements()
		{
			return new INavigationElement[]
			{
				new EscapeMenuNavigationElement(this),
				new CharacterDeveloperNavigationElement(this),
				new InventoryNavigationElement(this),
				new PartyNavigationElement(this),
				new QuestsNavigationElement(this),
				new ClanNavigationElement(this),
				new KingdomNavigationElement(this)
			};
		}

		// Token: 0x0600049B RID: 1179 RVA: 0x0002517C File Offset: 0x0002337C
		public INavigationElement GetElement(string id)
		{
			for (int i = 0; i < this._elements.Length; i++)
			{
				if (this._elements[i].StringId == id)
				{
					return this._elements[i];
				}
			}
			return null;
		}

		// Token: 0x04000239 RID: 569
		protected readonly Game _game;

		// Token: 0x0400023A RID: 570
		private INavigationElement[] _elements;
	}
}
