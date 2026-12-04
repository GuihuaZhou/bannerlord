// Settlement fiscal execution: native village/town tax pools remain authoritative.
// Base(false) preserves perks and policies; true withdraws raw revenue once before
// emitting the final net-income event. Native total finance and gold writes remain inherited.
using System;
using ModifiedPolitics.HeroOffices.Models;
using ModifiedPolitics.SettlementEconomy.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedPolitics.SettlementEconomy.Models
{
    public sealed class SettlementEconomyClanFinanceModel : DefaultClanFinanceModel
    {
        private readonly FiscalDiagnostics _diagnostics = new FiscalDiagnostics();

        /// <summary>Previews native gross income without entering the net override or touching the tax pool.</summary>
        internal int CalculateVillageGrossIncome(Clan clan, Village village)
        {
            if (!HasVillageContext(clan, village)) return 0;
            if (!TryRawWithdrawal(clan, village.Settlement, village.TradeTaxAccumulated, out _)) return 0;
            int native = base.CalculateVillageIncome(clan, village, false);
            if (native < 0)
                _diagnostics.InvalidInput(clan, village.Settlement, "NegativeNativeVillageIncome", "income=" + native);
            float bonus = CulturalFiscalModel.GetLandTaxBonus(village.Settlement).Total;
            if (!FiscalMath.IsFinite(bonus) || bonus < 0f)
            {
                _diagnostics.InvalidInput(clan, village.Settlement, "InvalidCulturalBonus", "bonus=" + bonus);
                return 0;
            }
            return FiscalMath.CulturalIncome(Math.Max(0, native), bonus);
        }

        /// <summary>Settles this village alone. Pool mutation precedes the one potentially throwing asset callback, as in native.</summary>
        public override int CalculateVillageIncome(Clan clan, Village village, bool applyWithdrawals = false)
        {
            if (!HasVillageContext(clan, village)) return 0;
            if (!FeudalTaxReliefModel.IsLegalVillage(clan, village, village?.Bound))
            {
                ReportVillageMismatch(clan, village, village?.Bound);
                return base.CalculateVillageIncome(clan, village, applyWithdrawals);
            }
            int before = village.TradeTaxAccumulated;
            if (!TryRawWithdrawal(clan, village.Settlement, before, out int raw)) return 0;
            if (village.VillageState == Village.VillageStates.Looted || village.VillageState == Village.VillageStates.BeingRaided)
                raw = 0;
            _diagnostics.NegativePool(clan, village.Settlement, village.TradeTaxAccumulated, raw);
            int gross = CalculateVillageGrossIncome(clan, village);
            var campaign = Campaign.Current;
            var models = campaign?.Models;
            bool paired = models != null && models.ClanFinanceModel == this &&
                models.SettlementTaxModel is OfficeSettlementTaxModel;
            if (!paired) _diagnostics.ModelConflict();
            VillageRelief relief = paired ? FeudalTaxReliefModel.CalculateVillage(village, gross) : new VillageRelief(gross, 0);
            int net = relief.Net;
            if (applyWithdrawals)
            {
                if (campaign == null) return 0;
                Clan player = Clan.PlayerClan;
                bool isPlayer = player != null && clan == player;
                var dispatcher = isPlayer ? CampaignEventDispatcher.Instance : null;
                if (isPlayer && dispatcher == null)
                {
                    _diagnostics.InvalidInput(clan, village.Settlement, "MissingAssetDispatcher", "asset=Village");
                    return 0;
                }
                village.TradeTaxAccumulated -= raw;
                _diagnostics.Withdrawal(clan, village.Settlement, "Village", before, village.TradeTaxAccumulated, gross, relief.Requested, net);
                if (isPlayer)
                {
                    try { dispatcher.OnPlayerEarnedGoldFromAsset(AssetIncomeType.Taxes, net); }
                    catch (Exception exception)
                    {
                        _diagnostics.AssetEventFailed(clan, village.Settlement, "Village", net, exception);
                        throw;
                    }
                }
            }
            return net;
        }

        /// <summary>Preserves native tariff perks/projects and raw smoothing; only the returned income receives culture.</summary>
        public override ExplainedNumber CalculateTownIncomeFromTariffs(Clan clan, Town town, bool applyWithdrawals = false)
        {
            Settlement settlement = town?.Settlement;
            if (clan == null || town == null || settlement == null || settlement.Town != town || town.Buildings == null)
            {
                _diagnostics.InvalidInput(clan, settlement, "InvalidTariffContext", "town, owner or buildings unavailable");
                return new ExplainedNumber(0f);
            }
            int before = town.TradeTaxAccumulated;
            if (!TryRawWithdrawal(clan, settlement, before, out int raw)) return new ExplainedNumber(0f);
            _diagnostics.NegativePool(clan, town.Settlement, town.TradeTaxAccumulated, raw);
            ExplainedNumber result = base.CalculateTownIncomeFromTariffs(clan, town, false);
            if (!FiscalExplainedNumber.IsValid(result))
            {
                _diagnostics.InvalidInput(clan, settlement, "InvalidNativeTariff", "income=" + result.ResultNumber);
                return new ExplainedNumber(0f);
            }
            float bonus = CulturalFiscalModel.GetTariffBonus(town.Settlement).Total;
            if (!FiscalMath.IsFinite(bonus) || bonus < 0f)
            {
                _diagnostics.InvalidInput(clan, settlement, "InvalidCulturalBonus", "bonus=" + bonus);
                return new ExplainedNumber(0f);
            }
            FiscalExplainedNumber.ApplyCulture(ref result, bonus, true);
            if (applyWithdrawals)
            {
                var campaign = Campaign.Current;
                if (campaign == null) return new ExplainedNumber(0f);
                Clan player = Clan.PlayerClan;
                bool isPlayer = player != null && player == clan;
                var dispatcher = isPlayer ? CampaignEventDispatcher.Instance : null;
                if (isPlayer && dispatcher == null)
                {
                    _diagnostics.InvalidInput(clan, settlement, "MissingAssetDispatcher", "asset=Tariff");
                    return new ExplainedNumber(0f);
                }
                town.TradeTaxAccumulated -= raw;
                int net = FiscalMath.Income(result.ResultNumber);
                _diagnostics.Withdrawal(clan, settlement, "Tariff", before, town.TradeTaxAccumulated, net, 0, net);
                if (isPlayer)
                {
                    try { dispatcher.OnPlayerEarnedGoldFromAsset(AssetIncomeType.Taxes, net); }
                    catch (Exception exception)
                    {
                        _diagnostics.AssetEventFailed(clan, settlement, "Tariff", net, exception);
                        throw;
                    }
                }
            }
            return result;
        }

        /// <summary>Retains native state checks and float-to-int smoothing, including negative raw-pool behavior.</summary>
        private bool TryRawWithdrawal(Clan clan, Settlement settlement, int pool, out int raw)
        {
            raw = 0;
            float smoothing = RevenueSmoothenFraction();
            if (!FiscalMath.IsFinite(smoothing) || smoothing <= 0f)
            {
                _diagnostics.InvalidInput(clan, settlement, "InvalidRevenueSmoothing", "smoothing=" + smoothing);
                return false;
            }
            float value = (float)pool / smoothing;
            if (!FiscalMath.IsFinite(value) || (double)value < int.MinValue || (double)value > int.MaxValue)
            {
                _diagnostics.InvalidInput(clan, settlement, "InvalidRawWithdrawal", "value=" + value);
                return false;
            }
            raw = (int)value;
            long remaining = (long)pool - raw;
            if (remaining < int.MinValue || remaining > int.MaxValue)
            {
                _diagnostics.InvalidInput(clan, settlement, "TaxPoolOverflow", "pool=" + pool + "; raw=" + raw);
                return false;
            }
            return true;
        }

        /// <summary>Validates the native graph before calling base, whose village path dereferences Bound.Town.</summary>
        private bool HasVillageContext(Clan clan, Village village)
        {
            Settlement settlement = village?.Settlement;
            Settlement bound = village?.Bound;
            var kingdom = clan?.Kingdom;
            if (clan != null && village != null && settlement != null && settlement.Village == village && bound?.Town != null &&
                (kingdom == null || kingdom.ActivePolicies != null)) return true;
            _diagnostics.InvalidInput(clan, settlement, "InvalidVillageContext", "owner, settlement, bound town or policies unavailable");
            return false;
        }

        /// <summary>Delegates bounded binding diagnostics without performing fiscal or troop mutations.</summary>
        internal void ReportVillageMismatch(Clan clan, Village village, Settlement expected) =>
            _diagnostics.VillageMismatch(clan, village, expected);
    }
}
