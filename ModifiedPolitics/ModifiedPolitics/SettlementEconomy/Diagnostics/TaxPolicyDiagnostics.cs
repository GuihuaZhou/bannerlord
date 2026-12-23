// Reads the weekly decision snapshot only. Tax policy and protection remain owned by the behavior.
using ModifiedArmy.Recruitment.Diagnostics;
using ModifiedPolitics.SettlementEconomy.Behaviors;
using ModifiedPolitics.SettlementEconomy.Models;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace ModifiedPolitics.SettlementEconomy.Diagnostics
{
    internal static class TaxPolicyDiagnostics
    {
        private static TextObject Label(string value)
        {
            switch (value)
            {
                case "VeryLow": return new TextObject("{=MP_TaxLogVeryLow}Very Low");
                case "Low": return new TextObject("{=MP_TaxLogLow}Low");
                case "Normal": return new TextObject("{=MP_TaxLogNormal}Normal");
                case "High": return new TextObject("{=MP_TaxLogHigh}High");
                case "VeryHigh": return new TextObject("{=MP_TaxLogVeryHigh}Very High");
                case "Critical": return new TextObject("{=MP_TaxLogCritical}Critical");
                case "Tight": return new TextObject("{=MP_TaxLogTight}Tight");
                case "None": return new TextObject("{=MP_TaxLogNone}None");
                case "Moderate": return new TextObject("{=MP_TaxLogModerate}Moderate");
                case "Severe": return new TextObject("{=MP_TaxLogSevere}Severe");
                case "LoyaltyRebellionDanger": return new TextObject("{=MP_TaxLogLoyaltyRebellionDanger}Loyalty Rebellion Danger");
                case "InvalidLoyaltyThresholds": return new TextObject("{=MP_TaxLogInvalidLoyaltyThresholds}Invalid Loyalty Thresholds");
                case "LoyaltySevereSlowRecovery": return new TextObject("{=MP_TaxLogLoyaltySevereSlowRecovery}Loyalty Severe Slow Recovery");
                case "LoyaltyModerateSlowRecovery": return new TextObject("{=MP_TaxLogLoyaltyModerateSlowRecovery}Loyalty Moderate Slow Recovery");
                case "LoyaltyNoRecoveryNeed": return new TextObject("{=MP_TaxLogLoyaltyNoRecoveryNeed}Loyalty No Recovery Need");
                case "ProsperitySupportUnavailable": return new TextObject("{=MP_TaxLogProsperitySupportUnavailable}Prosperity Support Unavailable");
                case "ProsperityNoMarginalTaxBenefit": return new TextObject("{=MP_TaxLogProsperityNoMarginalTaxBenefit}Prosperity No Marginal Tax Benefit");
                case "ProsperityHealthyGrowth": return new TextObject("{=MP_TaxLogProsperityHealthyGrowth}Prosperity Healthy Growth");
                case "ProsperitySevereDecline": return new TextObject("{=MP_TaxLogProsperitySevereDecline}Prosperity Severe Decline");
                case "ProsperityDecline": return new TextObject("{=MP_TaxLogProsperityDecline}Prosperity Decline");
                case "ProsperityStalledBelowCapacity": return new TextObject("{=MP_TaxLogProsperityStalledBelowCapacity}Prosperity Stalled Below Capacity");
                case "ProsperityNoRecoveryNeed": return new TextObject("{=MP_TaxLogProsperityNoRecoveryNeed}Prosperity No Recovery Need");
                case "Protected": return new TextObject("{=MP_TaxLogProtected}Protected");
                case "Unprotected": return new TextObject("{=MP_TaxLogUnprotected}Unprotected");
                default: return new TextObject("{=MP_TaxLogUnknown}unrecognized value {VALUE}").SetTextVariable("VALUE", value);
            }
        }

        private static TextObject Context(string source, Settlement place, SettlementTaxLevel current, SettlementTaxLevel target)
        {
            var owner = place.OwnerClan;
            return new TextObject(source).SetTextVariable("KINGDOM", owner.Kingdom.Name)
                .SetTextVariable("CLAN", owner.Name).SetTextVariable("PLACE", place.Name)
                .SetTextVariable("CURRENT", Label(current.ToString())).SetTextVariable("TARGET", Label(target.ToString()));
        }

        /// <summary>Identify which prerequisite prevented the weekly evaluation.</summary>
        internal static void Unavailable(Settlement place, bool fiscal)
        {
            if (!RecruitmentLogFilter.ShouldLog(place.OwnerClan)) return;
            var text = new TextObject(fiscal
                ? "{=MP_TaxNoFiscal}[Taxes] {PLACE} retained its tax rate because the finances of {CLAN} are unavailable."
                : "{=MP_TaxNoModel}[Taxes] {CLAN} kept the tax rate at {PLACE} because the loyalty or prosperity forecast model is unavailable.");
            ModLogger.FileDebug(text.SetTextVariable("PLACE", place.Name).SetTextVariable("CLAN", place.OwnerClan.Name).ToString());
        }

        /// <summary>Explain a blocked change without re-evaluating the settlement.</summary>
        internal static void Retained(Settlement place, SettlementTaxLevel current, SettlementTaxLevel target, bool protection)
        {
            if (!RecruitmentLogFilter.ShouldLog(place.OwnerClan)) return;
            var source = protection
                ? "{=MP_TaxLogProtection}[Taxes] {KINGDOM} clan {CLAN} kept {PLACE} at {CURRENT} instead of {TARGET} because an increase is blocked by rebellion protection."
                : "{=MP_TaxLogThreshold}[Taxes] {KINGDOM} clan {CLAN} kept {PLACE} at {CURRENT} instead of {TARGET} because the change threshold was not met.";
            ModLogger.FileDebug(Context(source, place, current, target).ToString());
        }

        /// <summary>Report the applied step separately from the target and the three forecast scenarios.</summary>
        internal static void Changed(Settlement place, SettlementTaxLevel current, SettlementTaxLevel next,
            SettlementTaxLevel target, TaxPolicyDecisionSnapshot data, bool protection)
        {
            var owner = place.OwnerClan;
            if (!RecruitmentLogFilter.ShouldLog(owner)) return;
            var summary = Context("{=MP_TaxLogChange}[Taxes] {KINGDOM} clan {CLAN} changed {PLACE} from {CURRENT} to {NEXT} toward {TARGET}. Finances are {FISCAL}. {LOYALTY}. {GROWTH}.", place, current, target)
                .SetTextVariable("NEXT", Label(next.ToString())).SetTextVariable("FISCAL", Label(data.FiscalState.ToString()))
                .SetTextVariable("LOYALTY", Label(data.LoyaltyReason)).SetTextVariable("GROWTH", Label(data.ProsperityReason));
            ModLogger.FileInfo(summary.ToString());
            var detail = new TextObject("{=MP_TaxLogForecast}[Taxes] {CLAN} holds {GOLD} denars. {PLACE} has loyalty {LOYALTY} changing by {DRIFT} daily at normal tax. Prosperity is {VALUE} with capacity {CAP}. Daily changes at normal, low and very low rates are {NORMAL}, {LOW} and {MIN}. Recovery need is {NEED}. {PROTECTION}.")
                .SetTextVariable("CLAN", owner.Name).SetTextVariable("GOLD", owner.Leader.Gold)
                .SetTextVariable("PLACE", place.Name).SetTextVariable("LOYALTY", data.CurrentLoyalty.ToString("F2"))
                .SetTextVariable("DRIFT", data.NormalLoyaltyDailyChange.ToString("F2"))
                .SetTextVariable("VALUE", data.CurrentProsperity.ToString("F2"))
                .SetTextVariable("CAP", data.SupportedProsperity.ToString("F2"))
                .SetTextVariable("NORMAL", data.NormalProsperityDailyChange.ToString("F2"))
                .SetTextVariable("LOW", data.LowProsperityDailyChange.ToString("F2"))
                .SetTextVariable("MIN", data.VeryLowProsperityDailyChange.ToString("F2"))
                .SetTextVariable("NEED", Label(data.CivilNeed.ToString()))
                .SetTextVariable("PROTECTION", Label(protection ? "Protected" : "Unprotected"));
            ModLogger.FileDebug(detail.ToString());
        }
    }
}
