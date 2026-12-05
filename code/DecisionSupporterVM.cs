using System;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions
{
	// Token: 0x0200007C RID: 124
	public class DecisionSupporterVM : ViewModel
	{
		// Token: 0x060009DC RID: 2524 RVA: 0x0002B2A4 File Offset: 0x000294A4
		public DecisionSupporterVM(TextObject name, string imagePath, Clan clan, Supporter.SupportWeights weight)
		{
			this._nameObj = name;
			this._clan = clan;
			this._weight = weight;
			this.SupportWeightImagePath = DecisionSupporterVM.GetSupporterWeightImagePath(weight);
			this.RefreshValues();
			this._hero = Hero.FindFirst((Hero H) => H.Name == name);
			if (this._hero != null)
			{
				this.Visual = new CharacterImageIdentifierVM(CampaignUIHelper.GetCharacterCode(this._hero.CharacterObject, false));
				return;
			}
			this.Visual = new CharacterImageIdentifierVM(null);
		}

		// Token: 0x060009DD RID: 2525 RVA: 0x0002B33A File Offset: 0x0002953A
		public override void RefreshValues()
		{
			base.RefreshValues();
			this.Name = this._nameObj.ToString();
		}

		// Token: 0x060009DE RID: 2526 RVA: 0x0002B353 File Offset: 0x00029553
		private void ExecuteBeginHint()
		{
			if (this._hero != null)
			{
				InformationManager.ShowTooltip(typeof(Hero), new object[]
				{
					this._hero,
					false
				});
			}
		}

		// Token: 0x060009DF RID: 2527 RVA: 0x0002B384 File Offset: 0x00029584
		private void ExecuteEndHint()
		{
			MBInformationManager.HideInformations();
		}

		// Token: 0x060009E0 RID: 2528 RVA: 0x0002B38B File Offset: 0x0002958B
		internal static string GetSupporterWeightImagePath(Supporter.SupportWeights weight)
		{
			switch (weight)
			{
			case Supporter.SupportWeights.SlightlyFavor:
				return "SPKingdom\\voter_strength1";
			case Supporter.SupportWeights.StronglyFavor:
				return "SPKingdom\\voter_strength2";
			case Supporter.SupportWeights.FullyPush:
				return "SPKingdom\\voter_strength3";
			}
			return string.Empty;
		}

		// Token: 0x170002EC RID: 748
		// (get) Token: 0x060009E1 RID: 2529 RVA: 0x0002B3C0 File Offset: 0x000295C0
		// (set) Token: 0x060009E2 RID: 2530 RVA: 0x0002B3C8 File Offset: 0x000295C8
		[DataSourceProperty]
		public CharacterImageIdentifierVM Visual
		{
			get
			{
				return this._visual;
			}
			set
			{
				if (value != this._visual)
				{
					this._visual = value;
					base.OnPropertyChangedWithValue<CharacterImageIdentifierVM>(value, "Visual");
				}
			}
		}

		// Token: 0x170002ED RID: 749
		// (get) Token: 0x060009E3 RID: 2531 RVA: 0x0002B3E6 File Offset: 0x000295E6
		// (set) Token: 0x060009E4 RID: 2532 RVA: 0x0002B3EE File Offset: 0x000295EE
		[DataSourceProperty]
		public int SupportStrength
		{
			get
			{
				return this._supportStrength;
			}
			set
			{
				if (value != this._supportStrength)
				{
					this._supportStrength = value;
					base.OnPropertyChangedWithValue(value, "SupportStrength");
				}
			}
		}

		// Token: 0x170002EE RID: 750
		// (get) Token: 0x060009E5 RID: 2533 RVA: 0x0002B40C File Offset: 0x0002960C
		// (set) Token: 0x060009E6 RID: 2534 RVA: 0x0002B414 File Offset: 0x00029614
		[DataSourceProperty]
		public string SupportWeightImagePath
		{
			get
			{
				return this._supportWeightImagePath;
			}
			set
			{
				if (value != this._supportWeightImagePath)
				{
					this._supportWeightImagePath = value;
					base.OnPropertyChangedWithValue<string>(value, "SupportWeightImagePath");
				}
			}
		}

		// Token: 0x170002EF RID: 751
		// (get) Token: 0x060009E7 RID: 2535 RVA: 0x0002B437 File Offset: 0x00029637
		// (set) Token: 0x060009E8 RID: 2536 RVA: 0x0002B43F File Offset: 0x0002963F
		[DataSourceProperty]
		public string Name
		{
			get
			{
				return this._name;
			}
			set
			{
				if (value != this._name)
				{
					this._name = value;
					base.OnPropertyChanged("string");
				}
			}
		}

		// Token: 0x04000455 RID: 1109
		private Supporter.SupportWeights _weight;

		// Token: 0x04000456 RID: 1110
		private Clan _clan;

		// Token: 0x04000457 RID: 1111
		private TextObject _nameObj;

		// Token: 0x04000458 RID: 1112
		private Hero _hero;

		// Token: 0x04000459 RID: 1113
		private CharacterImageIdentifierVM _visual;

		// Token: 0x0400045A RID: 1114
		private string _name;

		// Token: 0x0400045B RID: 1115
		private int _supportStrength;

		// Token: 0x0400045C RID: 1116
		private string _supportWeightImagePath;
	}
}
