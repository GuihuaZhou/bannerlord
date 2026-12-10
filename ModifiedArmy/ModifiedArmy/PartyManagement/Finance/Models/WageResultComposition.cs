// Wage result composition owns no state. Native ExplainedNumber values are
// flattened before absolute exemption and war adjustments; native factors stay native.
using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace ModifiedArmy.PartyManagement.Finance.Models
{
    internal static class WageResultComposition
    {
        /// <summary>Retains native explanation lines without reapplying their factors to later adjustments.</summary>
        internal static ExplainedNumber Flatten(ExplainedNumber native)
        {
            var result = new ExplainedNumber(0f, native.IncludeDescriptions);
            result.AddFromExplainedNumber(native, null);
            result.LimitMin(0f);
            return result;
        }

        /// <summary>Applies an absolute exemption to the already modified native value.</summary>
        internal static ExplainedNumber Exempt(ExplainedNumber full,
            float chargeable, TextObject description)
        {
            var result = Flatten(full);
            result.Add(Math.Max(0f, chargeable) - Math.Max(0f, full.ResultNumber), description);
            return result;
        }

        /// <summary>Applies the configured multiplier after all native and exemption adjustments.</summary>
        internal static ExplainedNumber Multiply(ExplainedNumber wage,
            float multiplier, TextObject description)
        {
            var result = Flatten(wage);
            float normal = result.ResultNumber;
            if (normal > 0f) result.Add(normal * (multiplier - 1f), description);
            return result;
        }

        /// <summary>Uses the truncation in MobileParty.TotalWage, rather than UI rounding.</summary>
        internal static int ToPayableWage(float value) => Math.Max(0, (int)value);
    }
}
