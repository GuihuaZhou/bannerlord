using System;
using System.Linq;
using Helpers;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Buildings;
using TaleWorlds.CampaignSystem.Settlements.Workshops;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace TaleWorlds.CampaignSystem.GameComponents
{
	// Token: 0x0200010A RID: 266
	public class DefaultClanFinanceModel : ClanFinanceModel
	{
		// Token: 0x17000661 RID: 1633
		// (get) Token: 0x0600177C RID: 6012 RVA: 0x0006D3C5 File Offset: 0x0006B5C5
		private ITradeAgreementsCampaignBehavior TradeAgreementsBehavior
		{
			get
			{
				if (this._tradeAgreementsCampaignBehavior == null)
				{
					this._tradeAgreementsCampaignBehavior = Campaign.Current.GetCampaignBehavior<ITradeAgreementsCampaignBehavior>();
				}
				return this._tradeAgreementsCampaignBehavior;
			}
		}

		// Token: 0x17000662 RID: 1634
		// (get) Token: 0x0600177D RID: 6013 RVA: 0x0006D3E5 File Offset: 0x0006B5E5
		public override int PartyGoldLowerThreshold
		{
			get
			{
				return 5000;
			}
		}

		// Token: 0x0600177E RID: 6014 RVA: 0x0006D3EC File Offset: 0x0006B5EC
		public override ExplainedNumber CalculateClanGoldChange(Clan clan, bool includeDescriptions = false, bool applyWithdrawals = false, bool includeDetails = false)
		{
			ExplainedNumber result = new ExplainedNumber(0f, includeDescriptions, null);
			this.CalculateClanIncomeInternal(clan, ref result, applyWithdrawals, includeDetails);
			this.CalculateClanExpensesInternal(clan, ref result, applyWithdrawals, includeDetails);
			return result;
		}

		// Token: 0x0600177F RID: 6015 RVA: 0x0006D420 File Offset: 0x0006B620
		public override ExplainedNumber CalculateClanIncome(Clan clan, bool includeDescriptions = false, bool applyWithdrawals = false, bool includeDetails = false)
		{
			ExplainedNumber result = new ExplainedNumber(0f, includeDescriptions, null);
			this.CalculateClanIncomeInternal(clan, ref result, applyWithdrawals, includeDetails);
			return result;
		}

		// Token: 0x06001780 RID: 6016 RVA: 0x0006D448 File Offset: 0x0006B648
		private void CalculateClanIncomeInternal(Clan clan, ref ExplainedNumber goldChange, bool applyWithdrawals = false, bool includeDetails = false)
		{
			if (clan.IsEliminated)
			{
				return;
			}
			Kingdom kingdom = clan.Kingdom;
			if (((kingdom != null) ? kingdom.RulingClan : null) == clan)
			{
				this.AddRulingClanIncome(clan, ref goldChange, applyWithdrawals, includeDetails);
			}
			if (clan != Clan.PlayerClan && (!clan.MapFaction.IsKingdomFaction || clan.IsUnderMercenaryService) && clan.Fiefs.Count == 0)
			{
				int num = clan.Tier * (80 + (clan.IsUnderMercenaryService ? 40 : 0));
				goldChange.Add((float)num, null, null);
			}
			this.AddMercenaryIncome(clan, ref goldChange, applyWithdrawals);
			this.AddSettlementIncome(clan, ref goldChange, applyWithdrawals, includeDetails);
			this.CalculateHeroIncomeFromWorkshops(clan.Leader, ref goldChange, applyWithdrawals);
			this.AddIncomeFromParties(clan, ref goldChange, applyWithdrawals, includeDetails);
			if (clan == Clan.PlayerClan)
			{
				this.AddPlayerClanIncomeFromOwnedAlleys(ref goldChange);
			}
			if (!clan.IsUnderMercenaryService)
			{
				this.AddIncomeFromTribute(clan, ref goldChange, applyWithdrawals, includeDetails);
				this.AddIncomeFromCallToWarAgrements(clan, ref goldChange, applyWithdrawals);
				if (clan.Kingdom != null && this.TradeAgreementsBehavior != null)
				{
					this.AddIncomeFromTradeAgreements(clan, ref goldChange, applyWithdrawals, includeDetails);
				}
			}
			if (clan.Gold < 30000 && clan.Kingdom != null && clan.Leader != Hero.MainHero && !clan.IsUnderMercenaryService)
			{
				this.AddIncomeFromKingdomBudget(clan, ref goldChange, applyWithdrawals);
			}
			Hero leader = clan.Leader;
			if (leader != null && leader.GetPerkValue(DefaultPerks.Trade.SpringOfGold))
			{
				int num2 = MathF.Min(1000, MathF.Round((float)clan.Leader.Gold * DefaultPerks.Trade.SpringOfGold.PrimaryBonus));
				goldChange.Add((float)num2, DefaultPerks.Trade.SpringOfGold.Name, null);
			}
		}

		// Token: 0x06001781 RID: 6017 RVA: 0x0006D5C4 File Offset: 0x0006B7C4
		public void CalculateClanExpensesInternal(Clan clan, ref ExplainedNumber goldChange, bool applyWithdrawals = false, bool includeDetails = false)
		{
			this.AddExpensesFromPartiesAndGarrisons(clan, ref goldChange, applyWithdrawals, includeDetails);
			if (!clan.IsUnderMercenaryService)
			{
				this.AddExpensesForHiredMercenaries(clan, ref goldChange, applyWithdrawals);
				this.AddExpensesForTributes(clan, ref goldChange, applyWithdrawals);
			}
			this.AddExpensesForAutoRecruitment(clan, ref goldChange, applyWithdrawals);
			if (clan.Gold > 100000 && clan.Kingdom != null && clan.Leader != Hero.MainHero && !clan.IsUnderMercenaryService)
			{
				int num = (int)(((float)clan.Gold - 100000f) * 0.01f);
				if (applyWithdrawals)
				{
					clan.Kingdom.KingdomBudgetWallet += num;
				}
				goldChange.Add((float)(-(float)num), DefaultClanFinanceModel._kingdomBudgetText, null);
			}
			if (clan.DebtToKingdom > 0)
			{
				this.AddPaymentForDebts(clan, ref goldChange, applyWithdrawals);
			}
			if (Clan.PlayerClan == clan)
			{
				this.AddPlayerExpenseForWorkshops(ref goldChange);
			}
			if (!clan.IsUnderMercenaryService)
			{
				this.AddExpensesForCallToWarAgreements(clan, ref goldChange, applyWithdrawals);
			}
		}

		// Token: 0x06001782 RID: 6018 RVA: 0x0006D698 File Offset: 0x0006B898
		private void AddPlayerExpenseForWorkshops(ref ExplainedNumber goldChange)
		{
			int num = 0;
			foreach (Workshop workshop in Hero.MainHero.OwnedWorkshops)
			{
				if (workshop.Capital < Campaign.Current.Models.WorkshopModel.CapitalLowLimit)
				{
					num -= workshop.Expense;
				}
			}
			goldChange.Add((float)num, DefaultClanFinanceModel._shopExpenseText, null);
		}

		// Token: 0x06001783 RID: 6019 RVA: 0x0006D720 File Offset: 0x0006B920
		public override ExplainedNumber CalculateClanExpenses(Clan clan, bool includeDescriptions = false, bool applyWithdrawals = false, bool includeDetails = false)
		{
			ExplainedNumber result = new ExplainedNumber(0f, includeDescriptions, null);
			this.CalculateClanExpensesInternal(clan, ref result, applyWithdrawals, includeDetails);
			return result;
		}

		// Token: 0x06001784 RID: 6020 RVA: 0x0006D748 File Offset: 0x0006B948
		private void AddPaymentForDebts(Clan clan, ref ExplainedNumber goldChange, bool applyWithdrawals)
		{
			if (clan.Kingdom != null && clan.DebtToKingdom > 0)
			{
				int num = clan.DebtToKingdom;
				if (applyWithdrawals)
				{
					num = MathF.Min(num, (int)((float)clan.Gold + goldChange.ResultNumber));
					clan.DebtToKingdom -= num;
				}
				goldChange.Add((float)(-(float)num), DefaultClanFinanceModel._debtText, null);
			}
		}

		// Token: 0x06001785 RID: 6021 RVA: 0x0006D7A4 File Offset: 0x0006B9A4
		private void AddRulingClanIncome(Clan clan, ref ExplainedNumber goldChange, bool applyWithdrawals, bool includeDetails)
		{
			ExplainedNumber explainedNumber = new ExplainedNumber(0f, goldChange.IncludeDescriptions, null);
			Kingdom kingdom = clan.Kingdom;
			if (kingdom.ActivePolicies.Contains(DefaultPolicies.LandTax))
			{
				float num = 0f;
				foreach (Village village in kingdom.Villages)
				{
					if (!village.IsOwnerUnassigned && village.Settlement.OwnerClan != clan && village.VillageState != Village.VillageStates.Looted && village.VillageState != Village.VillageStates.BeingRaided)
					{
						int num2 = (int)((float)village.TradeTaxAccumulated / this.RevenueSmoothenFraction());
						num += (float)num2 * 0.05f;
					}
				}
				if (num > 1E-05f)
				{
					explainedNumber.Add((float)((int)num), DefaultPolicies.LandTax.Name, null);
				}
			}
			if (kingdom.ActivePolicies.Contains(DefaultPolicies.WarTax))
			{
				float num3 = 0f;
				foreach (Town town in kingdom.Fiefs)
				{
					num3 += Campaign.Current.Models.SettlementTaxModel.CalculateTownTax(town, false).ResultNumber;
				}
				int num4 = (int)(num3 * 0.05f);
				explainedNumber.Add((float)num4, DefaultPolicies.WarTax.Name, null);
			}
			if (kingdom.ActivePolicies.Contains(DefaultPolicies.CrownDuty))
			{
				foreach (Town town2 in kingdom.Fiefs)
				{
					int num5 = (int)((float)town2.TradeTaxAccumulated * 0.05f);
					explainedNumber.Add((float)num5, DefaultPolicies.CrownDuty.Name, null);
					if (applyWithdrawals)
					{
						town2.TradeTaxAccumulated -= num5;
					}
				}
			}
			if (kingdom.ActivePolicies.Contains(DefaultPolicies.DebasementOfTheCurrency))
			{
				int count = kingdom.Fiefs.Count;
				explainedNumber.Add((float)(count * 100), DefaultPolicies.DebasementOfTheCurrency.Name, null);
			}
			int num6 = 0;
			int num7 = 0;
			foreach (Settlement settlement in clan.Settlements)
			{
				if (settlement.IsTown)
				{
					if (kingdom.ActivePolicies.Contains(DefaultPolicies.RoadTolls))
					{
						int num8 = settlement.Town.TradeTaxAccumulated / 30;
						if (applyWithdrawals)
						{
							settlement.Town.TradeTaxAccumulated -= num8;
						}
						num6 += num8;
					}
					if (kingdom.ActivePolicies.Contains(DefaultPolicies.StateMonopolies))
					{
						num7 += (int)((float)settlement.Town.Workshops.Sum((Workshop t) => t.ProfitMade) * 0.05f);
					}
					if (num6 > 0)
					{
						explainedNumber.Add((float)num6, DefaultPolicies.RoadTolls.Name, null);
					}
					if (num7 > 0)
					{
						explainedNumber.Add((float)num7, DefaultPolicies.StateMonopolies.Name, null);
					}
				}
			}
			if (!explainedNumber.ResultNumber.ApproximatelyEqualsTo(0f, 1E-05f))
			{
				if (!includeDetails)
				{
					goldChange.Add(explainedNumber.ResultNumber, GameTexts.FindText("str_policies", null), null);
					return;
				}
				goldChange.AddFromExplainedNumber(explainedNumber, GameTexts.FindText("str_policies", null));
			}
		}

		// Token: 0x06001786 RID: 6022 RVA: 0x0006DB48 File Offset: 0x0006BD48
		private void AddExpensesForHiredMercenaries(Clan clan, ref ExplainedNumber goldChange, bool applyWithdrawals)
		{
			Kingdom kingdom = clan.Kingdom;
			if (kingdom != null)
			{
				float num = DefaultClanFinanceModel.CalculateShareFactor(clan);
				if (kingdom.MercenaryWallet < 0)
				{
					int num2 = (int)((float)(-(float)kingdom.MercenaryWallet) * num);
					DefaultClanFinanceModel.ApplyShareForExpenses(clan, ref goldChange, applyWithdrawals, num2, DefaultClanFinanceModel._mercenaryExpensesText);
					if (applyWithdrawals)
					{
						kingdom.MercenaryWallet += num2;
					}
				}
			}
		}

		// Token: 0x06001787 RID: 6023 RVA: 0x0006DB9C File Offset: 0x0006BD9C
		private void AddExpensesForTributes(Clan clan, ref ExplainedNumber goldChange, bool applyWithdrawals)
		{
			Kingdom kingdom = clan.Kingdom;
			if (kingdom != null)
			{
				float num = DefaultClanFinanceModel.CalculateShareFactor(clan);
				if (kingdom.TributeWallet < 0)
				{
					int num2 = (int)((float)(-(float)kingdom.TributeWallet) * num);
					DefaultClanFinanceModel.ApplyShareForExpenses(clan, ref goldChange, applyWithdrawals, num2, DefaultClanFinanceModel._tributeExpensesText);
					if (applyWithdrawals)
					{
						kingdom.TributeWallet += num2;
					}
				}
			}
		}

		// Token: 0x06001788 RID: 6024 RVA: 0x0006DBF0 File Offset: 0x0006BDF0
		private void AddExpensesForCallToWarAgreements(Clan clan, ref ExplainedNumber goldChange, bool applyWithdrawals)
		{
			Kingdom kingdom = clan.Kingdom;
			if (kingdom != null && kingdom.CallToWarWallet < 0)
			{
				float num = DefaultClanFinanceModel.CalculateShareFactor(clan);
				int num2 = (int)((float)(-(float)kingdom.CallToWarWallet) * num);
				int num3 = num2;
				int num4 = (int)((float)clan.Gold + goldChange.ResultNumber);
				if (applyWithdrawals && num4 - num3 < 5000)
				{
					num3 = MathF.Max(0, num4 - 5000);
					clan.DebtToKingdom += num2 - num3;
				}
				DefaultClanFinanceModel.ApplyShareForExpenses(clan, ref goldChange, applyWithdrawals, num3, DefaultClanFinanceModel._callToWarExpenses);
				if (applyWithdrawals)
				{
					kingdom.CallToWarWallet += num2;
				}
			}
		}

		// Token: 0x06001789 RID: 6025 RVA: 0x0006DC84 File Offset: 0x0006BE84
		private static void ApplyShareForExpenses(Clan clan, ref ExplainedNumber goldChange, bool applyWithdrawals, int expenseShare, TextObject mercenaryExpensesText)
		{
			if (applyWithdrawals)
			{
				int num = (int)((float)clan.Gold + goldChange.ResultNumber);
				if (expenseShare > num)
				{
					int num2 = expenseShare - num;
					expenseShare = num;
					clan.DebtToKingdom += num2;
				}
			}
			goldChange.Add((float)(-(float)expenseShare), mercenaryExpensesText, null);
		}

		// Token: 0x0600178A RID: 6026 RVA: 0x0006DCCC File Offset: 0x0006BECC
		private void AddSettlementIncome(Clan clan, ref ExplainedNumber goldChange, bool applyWithdrawals, bool includeDetails)
		{
			ExplainedNumber explainedNumber = new ExplainedNumber(0f, goldChange.IncludeDescriptions, null);
			foreach (Town town in clan.Fiefs)
			{
				ExplainedNumber explainedNumber2 = Campaign.Current.Models.SettlementTaxModel.CalculateTownTax(town, false);
				ExplainedNumber explainedNumber3 = Campaign.Current.Models.ClanFinanceModel.CalculateTownIncomeFromTariffs(clan, town, applyWithdrawals);
				int num = Campaign.Current.Models.ClanFinanceModel.CalculateTownIncomeFromProjects(town);
				if (explainedNumber.IncludeDescriptions)
				{
					explainedNumber.Add((float)((int)explainedNumber2.ResultNumber), Game.Current.GameTextManager.FindText(DefaultClanFinanceModel._townTaxStr, null), town.Name);
					explainedNumber.Add((float)((int)explainedNumber3.ResultNumber), Game.Current.GameTextManager.FindText(DefaultClanFinanceModel._tariffTaxStr, null), town.Name);
					explainedNumber.Add((float)num, DefaultClanFinanceModel._projectsIncomeText, null);
				}
				else
				{
					explainedNumber.Add((float)((int)explainedNumber2.ResultNumber), null, null);
					explainedNumber.Add((float)((int)explainedNumber3.ResultNumber), null, null);
					explainedNumber.Add((float)num, null, null);
				}
				foreach (Village village in town.Villages)
				{
					int num2 = this.CalculateVillageIncome(clan, village, applyWithdrawals);
					explainedNumber.Add((float)num2, village.Name, null);
				}
			}
			if (!includeDetails)
			{
				goldChange.Add(explainedNumber.ResultNumber, DefaultClanFinanceModel._settlementIncome, null);
				return;
			}
			goldChange.AddFromExplainedNumber(explainedNumber, DefaultClanFinanceModel._settlementIncome);
		}

		// Token: 0x0600178B RID: 6027 RVA: 0x0006DEB0 File Offset: 0x0006C0B0
		public override ExplainedNumber CalculateTownIncomeFromTariffs(Clan clan, Town town, bool applyWithdrawals = false)
		{
			ExplainedNumber result = new ExplainedNumber((float)((int)((float)town.TradeTaxAccumulated / this.RevenueSmoothenFraction())), false, null);
			int num = MathF.Round(result.ResultNumber);
			PerkHelper.AddPerkBonusForTown(DefaultPerks.Trade.ContentTrades, town, true, ref result);
			PerkHelper.AddPerkBonusForTown(DefaultPerks.Crossbow.Steady, town, false, ref result);
			PerkHelper.AddPerkBonusForTown(DefaultPerks.Roguery.SaltTheEarth, town, false, ref result);
			PerkHelper.AddPerkBonusForTown(DefaultPerks.Steward.GivingHands, town, false, ref result);
			this.CalculateSettlementProjectTariffBonuses(town, ref result);
			if (applyWithdrawals)
			{
				town.TradeTaxAccumulated -= num;
				if (clan == Clan.PlayerClan)
				{
					CampaignEventDispatcher.Instance.OnPlayerEarnedGoldFromAsset(DefaultClanFinanceModel.AssetIncomeType.Taxes, (int)result.ResultNumber);
				}
			}
			return result;
		}

		// Token: 0x0600178C RID: 6028 RVA: 0x0006DF55 File Offset: 0x0006C155
		private void CalculateSettlementProjectTariffBonuses(Town town, ref ExplainedNumber result)
		{
			town.AddEffectOfBuildings(BuildingEffectEnum.TariffIncome, ref result);
		}

		// Token: 0x0600178D RID: 6029 RVA: 0x0006DF60 File Offset: 0x0006C160
		public override int CalculateTownIncomeFromProjects(Town town)
		{
			ExplainedNumber explainedNumber = default(ExplainedNumber);
			if (town.CurrentDefaultBuilding != null && town.Governor != null)
			{
				PerkHelper.AddPerkBonusForTown(DefaultPerks.Engineering.ArchitecturalCommisions, town, false, ref explainedNumber);
			}
			town.AddEffectOfBuildings(BuildingEffectEnum.DenarByBoundVillageHeartPerDay, ref explainedNumber);
			return (int)explainedNumber.ResultNumber;
		}

		// Token: 0x0600178E RID: 6030 RVA: 0x0006DFA8 File Offset: 0x0006C1A8
		public override int CalculateVillageIncome(Clan clan, Village village, bool applyWithdrawals = false)
		{
			int num = (village.VillageState == Village.VillageStates.Looted || village.VillageState == Village.VillageStates.BeingRaided) ? 0 : ((int)((float)village.TradeTaxAccumulated / this.RevenueSmoothenFraction()));
			int num2 = num;
			if (clan.Kingdom != null && clan.Kingdom.RulingClan != clan && clan.Kingdom.ActivePolicies.Contains(DefaultPolicies.LandTax))
			{
				num -= (int)(0.05f * (float)num);
			}
			if (village.Bound.Town != null && village.Bound.Town.Governor != null && village.Bound.Town.Governor.GetPerkValue(DefaultPerks.Scouting.ForestKin))
			{
				int num3 = MathF.Round((float)num * DefaultPerks.Scouting.ForestKin.SecondaryBonus);
				num += num3;
			}
			Settlement bound = village.Bound;
			bool flag;
			if (bound == null)
			{
				flag = (null != null);
			}
			else
			{
				Town town = bound.Town;
				flag = (((town != null) ? town.Governor : null) != null);
			}
			if (flag && village.Bound.Town.Governor.GetPerkValue(DefaultPerks.Steward.Logistician))
			{
				num += MathF.Round((float)num * DefaultPerks.Steward.Logistician.SecondaryBonus);
			}
			if (applyWithdrawals)
			{
				village.TradeTaxAccumulated -= num2;
				if (clan == Clan.PlayerClan)
				{
					CampaignEventDispatcher.Instance.OnPlayerEarnedGoldFromAsset(DefaultClanFinanceModel.AssetIncomeType.Taxes, num);
				}
			}
			return num;
		}

		// Token: 0x0600178F RID: 6031 RVA: 0x0006E0E0 File Offset: 0x0006C2E0
		private static float CalculateShareFactor(Clan clan)
		{
			Kingdom kingdom = clan.Kingdom;
			int num = kingdom.Fiefs.Sum(delegate(Town x)
			{
				if (!x.IsCastle)
				{
					return 3;
				}
				return 1;
			}) + 1 + kingdom.Clans.Count;
			return (float)(clan.Fiefs.Sum(delegate(Town x)
			{
				if (!x.IsCastle)
				{
					return 3;
				}
				return 1;
			}) + ((clan == kingdom.RulingClan) ? 1 : 0) + 1) / (float)num;
		}

		// Token: 0x06001790 RID: 6032 RVA: 0x0006E16C File Offset: 0x0006C36C
		private void AddMercenaryIncome(Clan clan, ref ExplainedNumber goldChange, bool applyWithdrawals)
		{
			if (clan.IsUnderMercenaryService && clan.Leader != null && clan.Kingdom != null)
			{
				int num = MathF.Ceiling(clan.Influence * (1f / Campaign.Current.Models.ClanFinanceModel.RevenueSmoothenFraction())) * clan.MercenaryAwardMultiplier;
				if (applyWithdrawals)
				{
					clan.Kingdom.MercenaryWallet -= num;
				}
				goldChange.Add((float)num, DefaultClanFinanceModel._mercenaryText, null);
			}
		}

		// Token: 0x06001791 RID: 6033 RVA: 0x0006E1E4 File Offset: 0x0006C3E4
		private void AddIncomeFromKingdomBudget(Clan clan, ref ExplainedNumber goldChange, bool applyWithdrawals)
		{
			int num = (clan.Gold < 5000) ? 2000 : ((clan.Gold < 10000) ? 1500 : ((clan.Gold < 20000) ? 1000 : 500));
			num *= ((clan.Kingdom.KingdomBudgetWallet > 1000000) ? 2 : 1);
			num *= ((clan.Leader == clan.Kingdom.Leader) ? 2 : 1);
			int num2 = MathF.Min(clan.Kingdom.KingdomBudgetWallet, num);
			if (applyWithdrawals)
			{
				clan.Kingdom.KingdomBudgetWallet -= num2;
			}
			goldChange.Add((float)num2, DefaultClanFinanceModel._kingdomSupportText, null);
		}

		// Token: 0x06001792 RID: 6034 RVA: 0x0006E29C File Offset: 0x0006C49C
		private void AddPlayerClanIncomeFromOwnedAlleys(ref ExplainedNumber goldChange)
		{
			int num = 0;
			foreach (Alley alley in Hero.MainHero.OwnedAlleys)
			{
				num += Campaign.Current.Models.AlleyModel.GetDailyIncomeOfAlley(alley);
			}
			goldChange.Add((float)num, DefaultClanFinanceModel._alleyText, null);
		}

		// Token: 0x06001793 RID: 6035 RVA: 0x0006E314 File Offset: 0x0006C514
		private void AddIncomeFromTribute(Clan clan, ref ExplainedNumber goldChange, bool applyWithdrawals, bool includeDetails)
		{
			ExplainedNumber explainedNumber = new ExplainedNumber(0f, goldChange.IncludeDescriptions, null);
			IFaction mapFaction = clan.MapFaction;
			float num = 1f;
			if (clan.Kingdom != null)
			{
				num = DefaultClanFinanceModel.CalculateShareFactor(clan);
			}
			foreach (StanceLink stanceLink in FactionHelper.GetStances(mapFaction))
			{
				IFaction faction = (stanceLink.Faction1 == mapFaction) ? stanceLink.Faction2 : stanceLink.Faction1;
				int dailyTributeToPay = stanceLink.GetDailyTributeToPay(mapFaction);
				if (!mapFaction.IsAtWarWith(faction) && dailyTributeToPay < 0)
				{
					int num2 = (int)((float)dailyTributeToPay * num);
					if (applyWithdrawals)
					{
						faction.TributeWallet += num2;
						if (stanceLink.Faction1 == mapFaction)
						{
							stanceLink.TotalTributePaidFrom2To1 += -num2;
						}
						if (stanceLink.Faction2 == mapFaction)
						{
							stanceLink.TotalTributePaidFrom1To2 += -num2;
						}
						CampaignEventDispatcher.Instance.OnClanEarnedGoldFromTribute(clan, faction);
						if (clan == Clan.PlayerClan)
						{
							CampaignEventDispatcher.Instance.OnPlayerEarnedGoldFromAsset(DefaultClanFinanceModel.AssetIncomeType.TributesEarned, -num2);
						}
					}
					explainedNumber.Add((float)(-(float)num2), Game.Current.GameTextManager.FindText(DefaultClanFinanceModel._tributeIncomeStr, null), faction.InformalName);
				}
			}
			if (!includeDetails)
			{
				goldChange.Add(explainedNumber.ResultNumber, DefaultClanFinanceModel._tributeIncomes, null);
				return;
			}
			goldChange.AddFromExplainedNumber(explainedNumber, DefaultClanFinanceModel._tributeIncomes);
		}

		// Token: 0x06001794 RID: 6036 RVA: 0x0006E48C File Offset: 0x0006C68C
		private void AddIncomeFromTradeAgreements(Clan clan, ref ExplainedNumber goldChange, bool applyWithdrawals, bool includeDetails)
		{
			foreach (Kingdom kingdom in Kingdom.All)
			{
				TradeAgreementsCampaignBehavior.TradeAgreement tradeAgreement;
				if (kingdom != clan.Kingdom && !kingdom.IsEliminated && this.TradeAgreementsBehavior.HasTradeAgreement(kingdom, clan.Kingdom, out tradeAgreement))
				{
					this.AddIncomeFromTradeAgreements(clan, ref tradeAgreement, ref goldChange, applyWithdrawals, includeDetails);
				}
			}
		}

		// Token: 0x06001795 RID: 6037 RVA: 0x0006E50C File Offset: 0x0006C70C
		private void AddIncomeFromTradeAgreements(Clan clan, ref TradeAgreementsCampaignBehavior.TradeAgreement tradeAgreement, ref ExplainedNumber goldChange, bool applyWithdrawals, bool includeDetails)
		{
			bool flag = clan.Kingdom == tradeAgreement.Kingdom1;
			int num = flag ? tradeAgreement.Kingdom1GoldGained : tradeAgreement.Kingdom2GoldGained;
			if (num > 0)
			{
				ExplainedNumber explainedNumber = new ExplainedNumber(0f, goldChange.IncludeDescriptions, null);
				float num2 = 1f / (float)clan.Kingdom.Clans.Count((Clan x) => !x.IsUnderMercenaryService);
				int num3 = (int)((float)num * num2);
				if (num3 > 0)
				{
					TextObject textObject = Game.Current.GameTextManager.FindText("str_finance_trade_agreement_income", null).SetTextVariable("KINGDOM", flag ? tradeAgreement.Kingdom2.Name : tradeAgreement.Kingdom1.Name);
					explainedNumber.Add((float)num3, textObject, null);
					if (!includeDetails)
					{
						goldChange.Add(explainedNumber.ResultNumber, textObject, null);
					}
					else
					{
						goldChange.AddFromExplainedNumber(explainedNumber, textObject);
					}
					if (applyWithdrawals)
					{
						this.TradeAgreementsBehavior.OnTradeGoldDistributedInKingdom(tradeAgreement.Kingdom1, tradeAgreement.Kingdom2, clan, num3);
					}
				}
			}
		}

		// Token: 0x06001796 RID: 6038 RVA: 0x0006E620 File Offset: 0x0006C820
		private void AddIncomeFromCallToWarAgrements(Clan clan, ref ExplainedNumber goldChange, bool applyWithdrawals)
		{
			if (clan.Kingdom != null && clan.Kingdom.CallToWarWallet > 0)
			{
				float num = DefaultClanFinanceModel.CalculateShareFactor(clan);
				int num2 = (int)((float)clan.Kingdom.CallToWarWallet * num);
				if (applyWithdrawals)
				{
					clan.Kingdom.CallToWarWallet -= num2;
					if (clan == Clan.PlayerClan)
					{
						CampaignEventDispatcher.Instance.OnPlayerEarnedGoldFromAsset(DefaultClanFinanceModel.AssetIncomeType.TributesEarned, num2);
					}
				}
				goldChange.Add((float)num2, DefaultClanFinanceModel._callToWarIncomes, null);
			}
		}

		// Token: 0x06001797 RID: 6039 RVA: 0x0006E694 File Offset: 0x0006C894
		private void AddIncomeFromParties(Clan clan, ref ExplainedNumber goldChange, bool applyWithdrawals, bool includeDetails)
		{
			ExplainedNumber explainedNumber = new ExplainedNumber(0f, goldChange.IncludeDescriptions, null);
			foreach (Hero hero in clan.AliveLords)
			{
				foreach (CaravanPartyComponent caravanPartyComponent in hero.OwnedCaravans)
				{
					if (caravanPartyComponent.MobileParty.IsActive && caravanPartyComponent.MobileParty.LeaderHero != clan.Leader && (caravanPartyComponent.MobileParty.IsLordParty || caravanPartyComponent.MobileParty.IsGarrison || caravanPartyComponent.MobileParty.IsCaravan))
					{
						int num = this.AddIncomeFromParty(caravanPartyComponent.MobileParty, clan, ref goldChange, applyWithdrawals);
						explainedNumber.Add((float)num, Game.Current.GameTextManager.FindText(caravanPartyComponent.MobileParty.CaravanPartyComponent.CanHaveNavalNavigationCapability ? DefaultClanFinanceModel._convoyIncomeStr : DefaultClanFinanceModel._caravanIncomeStr, null), (caravanPartyComponent.Leader != null) ? caravanPartyComponent.Leader.Name : caravanPartyComponent.Name);
					}
				}
			}
			foreach (Hero hero2 in clan.Companions)
			{
				foreach (CaravanPartyComponent caravanPartyComponent2 in hero2.OwnedCaravans)
				{
					if (caravanPartyComponent2.MobileParty.IsActive && caravanPartyComponent2.MobileParty.LeaderHero != clan.Leader && (caravanPartyComponent2.MobileParty.IsLordParty || caravanPartyComponent2.MobileParty.IsGarrison || caravanPartyComponent2.MobileParty.IsCaravan))
					{
						int num2 = this.AddIncomeFromParty(caravanPartyComponent2.MobileParty, clan, ref goldChange, applyWithdrawals);
						explainedNumber.Add((float)num2, Game.Current.GameTextManager.FindText(caravanPartyComponent2.MobileParty.CaravanPartyComponent.CanHaveNavalNavigationCapability ? DefaultClanFinanceModel._convoyIncomeStr : DefaultClanFinanceModel._caravanIncomeStr, null), (caravanPartyComponent2.Leader != null) ? caravanPartyComponent2.Leader.Name : caravanPartyComponent2.Name);
					}
				}
			}
			foreach (WarPartyComponent warPartyComponent in clan.WarPartyComponents)
			{
				if (warPartyComponent.MobileParty.IsActive && warPartyComponent.MobileParty.LeaderHero != clan.Leader && (warPartyComponent.MobileParty.IsLordParty || warPartyComponent.MobileParty.IsGarrison || warPartyComponent.MobileParty.IsCaravan))
				{
					int num3 = this.AddIncomeFromParty(warPartyComponent.MobileParty, clan, ref goldChange, applyWithdrawals);
					explainedNumber.Add((float)num3, Game.Current.GameTextManager.FindText(DefaultClanFinanceModel._partyIncomeStr, null), warPartyComponent.MobileParty.Name);
				}
			}
			if (!includeDetails)
			{
				goldChange.Add(explainedNumber.ResultNumber, DefaultClanFinanceModel._caravanAndPartyIncome, null);
				return;
			}
			goldChange.AddFromExplainedNumber(explainedNumber, DefaultClanFinanceModel._caravanAndPartyIncome);
		}

		// Token: 0x06001798 RID: 6040 RVA: 0x0006EA54 File Offset: 0x0006CC54
		private int AddIncomeFromParty(MobileParty party, Clan clan, ref ExplainedNumber goldChange, bool applyWithdrawals)
		{
			int num = 0;
			if (party.IsActive && party.LeaderHero != clan.Leader && (party.IsLordParty || party.IsGarrison || party.IsCaravan))
			{
				int partyTradeGold = party.PartyTradeGold;
				if (partyTradeGold > 10000)
				{
					num = (partyTradeGold - 10000) / 10;
					if (applyWithdrawals)
					{
						party.PartyTradeGold -= num;
						if (party.LeaderHero != null && num > 0)
						{
							SkillLevelingManager.OnTradeProfitMade(party.LeaderHero, num);
						}
						Hero owner = party.Party.Owner;
						bool flag;
						if (owner == null)
						{
							flag = (null != null);
						}
						else
						{
							Clan clan2 = owner.Clan;
							flag = (((clan2 != null) ? clan2.Leader : null) != null);
						}
						if (flag && party.IsCaravan && party.Party.Owner.Clan.Leader.GetPerkValue(DefaultPerks.Trade.GreatInvestor) && num > 0)
						{
							party.Party.Owner.Clan.AddRenown(DefaultPerks.Trade.GreatInvestor.PrimaryBonus, true);
						}
						if (clan == Clan.PlayerClan && party.IsCaravan)
						{
							CampaignEventDispatcher.Instance.OnPlayerEarnedGoldFromAsset(DefaultClanFinanceModel.AssetIncomeType.Caravan, num);
						}
					}
				}
			}
			return num;
		}

		// Token: 0x06001799 RID: 6041 RVA: 0x0006EB74 File Offset: 0x0006CD74
		private void AddExpensesFromPartiesAndGarrisons(Clan clan, ref ExplainedNumber goldChange, bool applyWithdrawals, bool includeDetails)
		{
			ExplainedNumber explainedNumber = new ExplainedNumber(0f, goldChange.IncludeDescriptions, null);
			int num = this.AddExpenseFromLeaderParty(clan, goldChange, applyWithdrawals);
			explainedNumber.Add((float)num, DefaultClanFinanceModel._mainPartywageText, null);
			foreach (Hero hero in clan.AliveLords)
			{
				foreach (CaravanPartyComponent caravanPartyComponent in hero.OwnedCaravans)
				{
					if (caravanPartyComponent.MobileParty.IsActive && caravanPartyComponent.MobileParty.LeaderHero != clan.Leader)
					{
						int num2 = this.AddPartyExpense(caravanPartyComponent.MobileParty, clan, goldChange, applyWithdrawals);
						if (explainedNumber.IncludeDescriptions)
						{
							explainedNumber.Add((float)num2, Game.Current.GameTextManager.FindText(DefaultClanFinanceModel._partyExpensesStr, null), caravanPartyComponent.Name);
						}
						else
						{
							explainedNumber.Add((float)num2, null, null);
						}
					}
				}
			}
			foreach (Hero hero2 in clan.Companions)
			{
				foreach (CaravanPartyComponent caravanPartyComponent2 in hero2.OwnedCaravans)
				{
					int num3 = this.AddPartyExpense(caravanPartyComponent2.MobileParty, clan, goldChange, applyWithdrawals);
					if (explainedNumber.IncludeDescriptions)
					{
						explainedNumber.Add((float)num3, Game.Current.GameTextManager.FindText(DefaultClanFinanceModel._partyExpensesStr, null), caravanPartyComponent2.Name);
					}
					else
					{
						explainedNumber.Add((float)num3, null, null);
					}
				}
			}
			foreach (WarPartyComponent warPartyComponent in clan.WarPartyComponents)
			{
				if (warPartyComponent.MobileParty.IsActive && warPartyComponent.MobileParty.LeaderHero != clan.Leader)
				{
					int num4 = this.AddPartyExpense(warPartyComponent.MobileParty, clan, goldChange, applyWithdrawals);
					if (explainedNumber.IncludeDescriptions)
					{
						explainedNumber.Add((float)num4, Game.Current.GameTextManager.FindText(DefaultClanFinanceModel._partyExpensesStr, null), warPartyComponent.Name);
					}
					else
					{
						explainedNumber.Add((float)num4, null, null);
					}
				}
			}
			foreach (Town town in clan.Fiefs)
			{
				if (town.GarrisonParty != null && town.GarrisonParty.IsActive)
				{
					int num5 = this.AddPartyExpense(town.GarrisonParty, clan, goldChange, applyWithdrawals);
					if (explainedNumber.IncludeDescriptions)
					{
						TextObject textObject = new TextObject("{=fsTBcLvA}{SETTLEMENT} Garrison", null);
						textObject.SetTextVariable("SETTLEMENT", town.Name);
						explainedNumber.Add((float)num5, Game.Current.GameTextManager.FindText(DefaultClanFinanceModel._partyExpensesStr, null), textObject);
					}
					else
					{
						explainedNumber.Add((float)num5, null, null);
					}
				}
			}
			if (!includeDetails)
			{
				goldChange.Add(explainedNumber.ResultNumber, DefaultClanFinanceModel._garrisonAndPartyExpenses, null);
				return;
			}
			goldChange.AddFromExplainedNumber(explainedNumber, DefaultClanFinanceModel._garrisonAndPartyExpenses);
		}

		// Token: 0x0600179A RID: 6042 RVA: 0x0006EF20 File Offset: 0x0006D120
		private void AddExpensesForAutoRecruitment(Clan clan, ref ExplainedNumber goldChange, bool applyWithdrawals = false)
		{
			int num = clan.AutoRecruitmentExpenses / 5;
			if (applyWithdrawals)
			{
				clan.AutoRecruitmentExpenses -= num;
			}
			goldChange.Add((float)(-(float)num), DefaultClanFinanceModel._autoRecruitmentText, null);
		}

		// Token: 0x0600179B RID: 6043 RVA: 0x0006EF58 File Offset: 0x0006D158
		private int AddExpenseFromLeaderParty(Clan clan, ExplainedNumber goldChange, bool applyWithdrawals)
		{
			Hero leader = clan.Leader;
			MobileParty mobileParty = (leader != null) ? leader.PartyBelongedTo : null;
			if (mobileParty != null)
			{
				int num = clan.Gold + (int)goldChange.ResultNumber;
				if (num < 2000 && applyWithdrawals && clan != Clan.PlayerClan)
				{
					num = 0;
				}
				return -this.CalculatePartyWage(mobileParty, num, applyWithdrawals);
			}
			return 0;
		}

		// Token: 0x0600179C RID: 6044 RVA: 0x0006EFB0 File Offset: 0x0006D1B0
		private int AddPartyExpense(MobileParty party, Clan clan, ExplainedNumber goldChange, bool applyWithdrawals)
		{
			int num = clan.Gold + (int)goldChange.ResultNumber;
			int num2 = num;
			if (num < (party.IsGarrison ? 8000 : 4000) && applyWithdrawals && clan != Clan.PlayerClan)
			{
				num2 = ((party.LeaderHero != null && party.PartyTradeGold < 500) ? MathF.Min(num, 250) : 0);
			}
			int num3 = this.CalculatePartyWage(party, num2, applyWithdrawals);
			int num4 = party.PartyTradeGold;
			if (applyWithdrawals)
			{
				if (party.IsLordParty && party.LeaderHero == null)
				{
					party.ActualClan.Leader.Gold -= num3;
				}
				else
				{
					party.PartyTradeGold -= num3;
				}
			}
			num4 -= num3;
			if (num4 < this.PartyGoldLowerThreshold)
			{
				int num5 = this.PartyGoldLowerThreshold - num4;
				if (party.IsLordParty && party.LeaderHero == null)
				{
					num5 = num3;
				}
				if (applyWithdrawals)
				{
					num5 = MathF.Min(num5, num2);
					party.PartyTradeGold += num5;
				}
				return -num5;
			}
			return 0;
		}

		// Token: 0x0600179D RID: 6045 RVA: 0x0006F0B1 File Offset: 0x0006D2B1
		public override int CalculateOwnerIncomeFromCaravan(MobileParty caravan)
		{
			return (int)((float)MathF.Max(0, caravan.PartyTradeGold - Campaign.Current.Models.CaravanModel.GetInitialTradeGold(caravan.Owner, caravan.CaravanPartyComponent.CanHaveNavalNavigationCapability, false)) / this.RevenueSmoothenFraction());
		}

		// Token: 0x0600179E RID: 6046 RVA: 0x0006F0EF File Offset: 0x0006D2EF
		public override int CalculateOwnerIncomeFromWorkshop(Workshop workshop)
		{
			return (int)((float)MathF.Max(0, workshop.ProfitMade) / this.RevenueSmoothenFraction());
		}

		// Token: 0x0600179F RID: 6047 RVA: 0x0006F108 File Offset: 0x0006D308
		private void CalculateHeroIncomeFromAssets(Hero hero, ref ExplainedNumber goldChange, bool applyWithdrawals)
		{
			int num = 0;
			foreach (CaravanPartyComponent caravanPartyComponent in hero.OwnedCaravans)
			{
				if (caravanPartyComponent.MobileParty.PartyTradeGold > Campaign.Current.Models.CaravanModel.GetInitialTradeGold(caravanPartyComponent.Owner, caravanPartyComponent.CanHaveNavalNavigationCapability, false))
				{
					int num2 = Campaign.Current.Models.ClanFinanceModel.CalculateOwnerIncomeFromCaravan(caravanPartyComponent.MobileParty);
					if (applyWithdrawals)
					{
						caravanPartyComponent.MobileParty.PartyTradeGold -= num2;
						SkillLevelingManager.OnTradeProfitMade(hero, num2);
					}
					if (num2 > 0)
					{
						num += num2;
					}
				}
			}
			goldChange.Add((float)num, goldChange.IncludeDescriptions ? Game.Current.GameTextManager.FindText(DefaultClanFinanceModel._caravanIncomeStr, null) : null, null);
			this.CalculateHeroIncomeFromWorkshops(hero, ref goldChange, applyWithdrawals);
			if (hero.CurrentSettlement != null)
			{
				foreach (Alley alley in hero.CurrentSettlement.Alleys)
				{
					if (alley.Owner == hero)
					{
						goldChange.Add(30f, alley.Name, null);
					}
				}
			}
		}

		// Token: 0x060017A0 RID: 6048 RVA: 0x0006F260 File Offset: 0x0006D460
		private void CalculateHeroIncomeFromWorkshops(Hero hero, ref ExplainedNumber goldChange, bool applyWithdrawals)
		{
			int num = 0;
			int num2 = 0;
			foreach (Workshop workshop in hero.OwnedWorkshops)
			{
				int num3 = Campaign.Current.Models.ClanFinanceModel.CalculateOwnerIncomeFromWorkshop(workshop);
				num += num3;
				if (applyWithdrawals && num3 > 0)
				{
					workshop.ChangeGold(-num3);
					if (hero == Hero.MainHero)
					{
						CampaignEventDispatcher.Instance.OnPlayerEarnedGoldFromAsset(DefaultClanFinanceModel.AssetIncomeType.Workshop, num3);
					}
				}
				if (num3 > 0)
				{
					num2++;
				}
			}
			goldChange.Add((float)num, DefaultClanFinanceModel._shopIncomeText, null);
			bool flag;
			if (hero.Clan != null)
			{
				Hero leader = hero.Clan.Leader;
				flag = (leader != null && leader.GetPerkValue(DefaultPerks.Trade.ArtisanCommunity));
			}
			else
			{
				flag = false;
			}
			if (flag && applyWithdrawals && num2 > 0)
			{
				float value = (float)num2 * DefaultPerks.Trade.ArtisanCommunity.PrimaryBonus;
				hero.Clan.AddRenown(value, true);
			}
		}

		// Token: 0x060017A1 RID: 6049 RVA: 0x0006F358 File Offset: 0x0006D558
		public override float RevenueSmoothenFraction()
		{
			return 5f;
		}

		// Token: 0x060017A2 RID: 6050 RVA: 0x0006F360 File Offset: 0x0006D560
		private int CalculatePartyWage(MobileParty mobileParty, int budget, bool applyWithdrawals)
		{
			int totalWage = mobileParty.TotalWage;
			int num = totalWage;
			if (applyWithdrawals)
			{
				num = MathF.Min(totalWage, budget);
				DefaultClanFinanceModel.ApplyMoraleEffect(mobileParty, totalWage, num);
			}
			return num;
		}

		// Token: 0x060017A3 RID: 6051 RVA: 0x0006F38C File Offset: 0x0006D58C
		public override int CalculateNotableDailyGoldChange(Hero hero, bool applyWithdrawals)
		{
			ExplainedNumber explainedNumber = new ExplainedNumber(0f, false, null);
			this.CalculateHeroIncomeFromAssets(hero, ref explainedNumber, applyWithdrawals);
			return (int)explainedNumber.ResultNumber;
		}

		// Token: 0x060017A4 RID: 6052 RVA: 0x0006F3BC File Offset: 0x0006D5BC
		private static void ApplyMoraleEffect(MobileParty mobileParty, int wage, int paymentAmount)
		{
			if (paymentAmount < wage && wage > 0)
			{
				float num = 1f - (float)paymentAmount / (float)wage;
				float num2 = (float)Campaign.Current.Models.PartyMoraleModel.GetDailyNoWageMoralePenalty(mobileParty) * num;
				if (mobileParty.HasUnpaidWages < num)
				{
					num2 += (float)Campaign.Current.Models.PartyMoraleModel.GetDailyNoWageMoralePenalty(mobileParty) * (num - mobileParty.HasUnpaidWages);
				}
				mobileParty.RecentEventsMorale += num2;
				mobileParty.HasUnpaidWages = num;
				MBTextManager.SetTextVariable("reg1", MathF.Round(MathF.Abs(num2), 1), 2);
				if (mobileParty == MobileParty.MainParty)
				{
					MBInformationManager.AddQuickInformation(GameTexts.FindText("str_party_loses_moral_due_to_insufficent_funds", null), 0, null, null, "");
					return;
				}
			}
			else
			{
				mobileParty.HasUnpaidWages = 0f;
			}
		}

		// Token: 0x040007D3 RID: 2003
		private static readonly string _townTaxStr = "str_finance_town_tax";

		// Token: 0x040007D4 RID: 2004
		private static readonly string _partyIncomeStr = "str_finance_party_income";

		// Token: 0x040007D5 RID: 2005
		private static readonly string _partyExpensesStr = "str_finance_party_expenses";

		// Token: 0x040007D6 RID: 2006
		private static readonly string _tariffTaxStr = "str_finance_tariff_tax";

		// Token: 0x040007D7 RID: 2007
		private static readonly TextObject _projectsIncomeText = Game.Current.GameTextManager.FindText("str_finance_projects_income", null);

		// Token: 0x040007D8 RID: 2008
		private static readonly string _caravanIncomeStr = "str_finance_caravan_income";

		// Token: 0x040007D9 RID: 2009
		private static readonly string _convoyIncomeStr = "str_finance_convoy_income";

		// Token: 0x040007DA RID: 2010
		private static readonly TextObject _shopExpenseText = Game.Current.GameTextManager.FindText("str_finance_shop_expense", null);

		// Token: 0x040007DB RID: 2011
		private static readonly TextObject _mercenaryText = Game.Current.GameTextManager.FindText("str_finance_mercenary", null);

		// Token: 0x040007DC RID: 2012
		private static readonly TextObject _mercenaryExpensesText = Game.Current.GameTextManager.FindText("str_finance_mercenary_expenses", null);

		// Token: 0x040007DD RID: 2013
		private static readonly string _tributeIncomeStr = "str_finance_tribute_income";

		// Token: 0x040007DE RID: 2014
		private static readonly TextObject _tributeExpensesText = Game.Current.GameTextManager.FindText("str_finance_tribute_expenses", null);

		// Token: 0x040007DF RID: 2015
		private static readonly TextObject _tributeIncomes = Game.Current.GameTextManager.FindText("str_finance_tribute_incomes", null);

		// Token: 0x040007E0 RID: 2016
		private static readonly TextObject _callToWarExpenses = Game.Current.GameTextManager.FindText("str_finance_call_to_war_expenses", null);

		// Token: 0x040007E1 RID: 2017
		private static readonly TextObject _callToWarIncomes = Game.Current.GameTextManager.FindText("str_finance_call_to_war_incomes", null);

		// Token: 0x040007E2 RID: 2018
		private static readonly TextObject _settlementIncome = Game.Current.GameTextManager.FindText("str_finance_settlement_income", null);

		// Token: 0x040007E3 RID: 2019
		private static readonly TextObject _mainPartywageText = Game.Current.GameTextManager.FindText("str_finance_main_party_wage", null);

		// Token: 0x040007E4 RID: 2020
		private static readonly TextObject _caravanAndPartyIncome = Game.Current.GameTextManager.FindText("str_finance_caravan_and_party_income", null);

		// Token: 0x040007E5 RID: 2021
		private static readonly TextObject _garrisonAndPartyExpenses = Game.Current.GameTextManager.FindText("str_finance_garrison_and_party_expenses", null);

		// Token: 0x040007E6 RID: 2022
		private static readonly TextObject _debtText = Game.Current.GameTextManager.FindText("str_finance_debt", null);

		// Token: 0x040007E7 RID: 2023
		private static readonly TextObject _kingdomSupportText = Game.Current.GameTextManager.FindText("str_finance_kingdom_support", null);

		// Token: 0x040007E8 RID: 2024
		private static readonly TextObject _kingdomBudgetText = Game.Current.GameTextManager.FindText("str_finance_kingdom_budget", null);

		// Token: 0x040007E9 RID: 2025
		private static readonly TextObject _autoRecruitmentText = Game.Current.GameTextManager.FindText("str_finance_auto_recruitment", null);

		// Token: 0x040007EA RID: 2026
		private static readonly TextObject _alleyText = Game.Current.GameTextManager.FindText("str_finance_alley", null);

		// Token: 0x040007EB RID: 2027
		private static readonly TextObject _shopIncomeText = Game.Current.GameTextManager.FindText("str_finance_shop_income", null);

		// Token: 0x040007EC RID: 2028
		private ITradeAgreementsCampaignBehavior _tradeAgreementsCampaignBehavior;

		// Token: 0x040007ED RID: 2029
		private const int PartyGoldIncomeThreshold = 10000;

		// Token: 0x040007EE RID: 2030
		private const int payGarrisonWagesTreshold = 8000;

		// Token: 0x040007EF RID: 2031
		private const int payClanPartiesTreshold = 4000;

		// Token: 0x040007F0 RID: 2032
		private const int payLeaderPartyWageTreshold = 2000;

		// Token: 0x020005AC RID: 1452
		private enum TransactionType
		{
			// Token: 0x040018AD RID: 6317
			Income = 1,
			// Token: 0x040018AE RID: 6318
			Both = 0,
			// Token: 0x040018AF RID: 6319
			Expense = -1
		}

		// Token: 0x020005AD RID: 1453
		public enum AssetIncomeType
		{
			// Token: 0x040018B1 RID: 6321
			Workshop,
			// Token: 0x040018B2 RID: 6322
			Caravan,
			// Token: 0x040018B3 RID: 6323
			Taxes,
			// Token: 0x040018B4 RID: 6324
			TributesEarned
		}
	}
}
