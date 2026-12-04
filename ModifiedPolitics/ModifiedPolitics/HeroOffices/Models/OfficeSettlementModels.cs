// Integrates offices and per-fief tax policy into the already registered tax
// and loyalty models. No parallel model or manual daily resource write exists.
using ModifiedPolitics.HeroOffices.Services;
using ModifiedPolitics.SettlementEconomy.Models;
using ModifiedPolitics.SettlementEconomy.Diagnostics;
using ModifiedPolitics.SettlementEconomy.Behaviors;
using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace ModifiedPolitics.HeroOffices.Models
{
    /// <summary>
    /// Adds tax-office effects without patching the native tax model.
    /// </summary>
    public sealed class OfficeSettlementTaxModel : DefaultSettlementTaxModel
    {
        private readonly FiscalDiagnostics _fiscalDiagnostics = new FiscalDiagnostics();
        private static readonly TextObject TaxOfficeText =
            new TextObject("{=MP_TaxOfficerEffect}Tax officer");
        private static readonly TextObject TaxPolicyText =
            new TextObject("{=MP_SettlementTaxPolicy}Settlement tax policy");

        /// <summary>
        /// Applies additive office/policy factors and independent culture to native tax
        /// result, then subtracts only village shortfalls as an exact amount so percentage
        /// factors cannot amplify that relief.
        /// </summary>
        public override ExplainedNumber CalculateTownTax(
            Town town,
            bool includeDescriptions = false)
        {
            Settlement settlement = town?.Settlement;
            if (town == null || settlement == null || settlement.Town != town || town.Buildings == null)
            {
                _fiscalDiagnostics.InvalidInput(settlement?.OwnerClan, settlement,
                    "InvalidTownTaxContext", "town, settlement or buildings unavailable");
                return new ExplainedNumber(0f, includeDescriptions);
            }
            ExplainedNumber result = base.CalculateTownTax(
                town,
                includeDescriptions);
            if (!FiscalExplainedNumber.IsValid(result))
            {
                _fiscalDiagnostics.InvalidInput(settlement.OwnerClan, settlement,
                    "InvalidNativeTownTax", "income=" + result.ResultNumber);
                return new ExplainedNumber(0f, includeDescriptions);
            }
            float factor = OfficeEffectService.GetTaxFactor(town);
            if (!FiscalMath.IsFinite(factor) || factor < 0f)
            {
                _fiscalDiagnostics.InvalidInput(settlement.OwnerClan, settlement,
                    "InvalidTaxOfficeFactor", "factor=" + factor);
                factor = 0f;
            }
            if (factor > 0f)
            {
                result.AddFactor(factor, TaxOfficeText);
            }

            SettlementTaxEffects tax = SettlementTaxPolicyRegistry.Current?
                .GetEffects(town?.Settlement) ??
                SettlementTaxPolicyBehavior.Effects(SettlementTaxLevel.Normal);
            if (!FiscalMath.IsFinite(tax.Multiplier) || tax.Multiplier < 0f)
            {
                _fiscalDiagnostics.InvalidInput(settlement.OwnerClan, settlement,
                    "InvalidTaxPolicyMultiplier", "multiplier=" + tax.Multiplier);
                return result;
            }
            // Tax policy joins native and office factors additively; culture
            // then multiplies that complete general result independently.
            result.AddFactor(tax.Multiplier - 1f, TaxPolicyText);
            if (!FiscalExplainedNumber.IsValid(result))
            {
                _fiscalDiagnostics.InvalidInput(settlement.OwnerClan, settlement,
                    "InvalidGeneralTownTax", "income=" + result.ResultNumber);
                return new ExplainedNumber(0f, includeDescriptions);
            }
            FiscalExplainedNumber.ApplyCulture(ref result,
                CulturalFiscalModel.GetLandTaxBonus(town?.Settlement).Total);
            var finance = Campaign.Current?.Models?.ClanFinanceModel as SettlementEconomyClanFinanceModel;
            if (finance != null && Campaign.Current.Models.SettlementTaxModel == this)
            {
                long shortfall = FeudalTaxReliefModel.CalculateFortShortfall(town, finance);
                float gross = result.ResultNumber;
                FiscalExplainedNumber.DeductRelief(ref result,
                    shortfall);
                _fiscalDiagnostics.TaxAssessment(settlement.OwnerClan, settlement, gross, shortfall, result.ResultNumber);
            }
            else
                _fiscalDiagnostics.ModelConflict();
            result.LimitMin(0f);

            return result;
        }
    }

    /// <summary>
    /// Adds security-office effects without patching the native loyalty model.
    /// </summary>
    public sealed class OfficeSettlementLoyaltyModel :
        DefaultSettlementLoyaltyModel
    {
        private static readonly TextObject SecurityOfficeText =
            new TextObject("{=MP_SecurityOfficerEffect}Security officer");
        private static readonly TextObject TaxPolicyText =
            new TextObject("{=MP_SettlementTaxPolicy}Settlement tax policy");
        private static readonly TextObject GovernorCultureNeutralText =
            new TextObject("{=MP_GovernorCultureNeutral}Inclusive administration");

        public override float SettlementOwnerDifferentCultureLoyaltyEffect => 0f;

        /// <summary>
        /// Preserves native loyalty contributors, neutralizes the loaded native
        /// cross-culture penalties, and adds office and tax-policy daily lines.
        /// </summary>
        public override ExplainedNumber CalculateLoyaltyChange(
            Town town,
            bool includeDescriptions = false)
        {
            SettlementTaxLevel level = SettlementTaxPolicyRegistry.Current?
                .GetLevel(town?.Settlement) ?? SettlementTaxLevel.Normal;
            return CalculateLoyaltyChangeForTaxLevel(town, level, includeDescriptions);
        }

        /// <summary>
        /// Evaluates the complete loyalty path for a candidate tax level
        /// without changing the persisted policy or any campaign resource.
        /// </summary>
        public ExplainedNumber CalculateLoyaltyChangeForTaxLevel(
            Town town,
            SettlementTaxLevel candidate,
            bool includeDescriptions = false)
        {
            ExplainedNumber result = base.CalculateLoyaltyChange(
                town,
                includeDescriptions);
            // The loaded game API does not expose the governor culture property
            // as overridable. Neutralize the native -1 line in the same model.
            if (town?.Governor != null && town.Governor.Culture != town.Culture)
                result.Add(1f, GovernorCultureNeutralText, null);
            float value = OfficeEffectService.GetDailyLoyalty(town);
            if (value > 0f)
            {
                result.Add(value, SecurityOfficeText, null);
            }
            float tax = SettlementTaxPolicyBehavior.Effects(candidate).Loyalty;
            if (Math.Abs(tax) > 0.0001f)
                result.Add(tax, TaxPolicyText, null);

            return result;
        }
    }
}
