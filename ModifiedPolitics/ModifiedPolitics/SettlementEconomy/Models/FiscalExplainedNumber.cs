// Fiscal explanation adapter preserves native factors and limits. Exact relief
// is normalized once; unstable float subtraction is rebuilt in final currency units.
using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace ModifiedPolitics.SettlementEconomy.Models
{
    internal static class FiscalExplainedNumber
    {
        // Largest float below Int32.MaxValue: native consumers cast ResultNumber to int.
        private const float MaximumIncome = 2147483520f;

        /// <summary>Checks native explained-number data before consuming its result or factors.</summary>
        internal static bool IsValid(ExplainedNumber value) => FiscalMath.IsFinite(value.BaseNumber) &&
            FiscalMath.IsFinite(value.SumOfFactors) && FiscalMath.IsFinite(value.ResultNumber) &&
            FiscalMath.IsFinite(value.LimitMinValue) && FiscalMath.IsFinite(value.LimitMaxValue) &&
            value.LimitMaxValue >= 0f && value.LimitMinValue <= value.LimitMaxValue;

        /// <summary>Applies independent culture efficiency while presenting a concise label and the actual monetary gain.</summary>
        internal static void ApplyCulture(ref ExplainedNumber result, float bonus, bool tariff = false)
        {
            float upperLimit = result.LimitMaxValue;
            if (!IsValid(result) || !FiscalMath.IsFinite(bonus) || bonus < 0f)
                throw new ArgumentOutOfRangeException(nameof(result), "Fiscal inputs must be finite with nonnegative capacity and cultural bonus.");
            var text = new TextObject(tariff
                ? "{=MP_CulturalTariffFactor}Cultural bonus"
                : "{=MP_CulturalLandFactor}Cultural bonus");
            float multiplier = 1f + result.SumOfFactors;
            double factor = (double)bonus * multiplier;
            double target = Math.Max(0d, result.ResultNumber) * (1d + bonus);
            float expected = (float)Math.Min(Math.Min(upperLimit, MaximumIncome), target);
            var original = result;
            var snapshot = new ExplainedNumber(0f, original.IncludeDescriptions);
            if (original.IncludeDescriptions)
                snapshot.AddFromExplainedNumber(original, new TextObject("{=MP_FiscalGross}Gross income"));
            if (multiplier > 0f && !double.IsInfinity(factor) && factor <= float.MaxValue && target <= MaximumIncome)
                result.AddFactor((float)factor, text);
            if (FiscalMath.Income(result.ResultNumber) != FiscalMath.Income(expected) ||
                Math.Abs(result.ResultNumber - expected) > Math.Max(0.001f, Math.Abs(expected) * 0.000001f))
            {
                // Native AddFactor ignores tiny factors. Preserve the intended
                // multiplier even when cancellation/saturation makes that unsafe.
                // The constructor retains tiny deltas that native Add would
                // discard; AddFromExplainedNumber also bypasses that threshold.
                result = new ExplainedNumber(expected - original.ResultNumber,
                    original.IncludeDescriptions, text);
                result.AddFromExplainedNumber(original.IncludeDescriptions ? snapshot : original,
                    new TextObject("{=MP_FiscalGross}Gross income"));
            }
            result.LimitMin(0f);
            result.LimitMax(Math.Min(upperLimit, MaximumIncome));
            if (original.IncludeDescriptions)
            {
                // Native factor explanations show an equivalent factor rather
                // than an independent multiplier. Resolve the general lines to
                // currency first, then show the actual cultural gain separately.
                float final = result.ResultNumber;
                result = new ExplainedNumber(final - original.ResultNumber, true, text);
                result.AddFromExplainedNumber(snapshot, new TextObject("{=MP_FiscalGross}Gross income"));
                result.LimitMin(0f);
                result.LimitMax(Math.Min(upperLimit, MaximumIncome));
            }
        }

        /// <summary>Deducts at most the positive gross tax, preserving native integer truncation even near float cancellation.</summary>
        internal static void DeductRelief(ref ExplainedNumber result, long requested)
        {
            if (!FiscalMath.IsFinite(result.ResultNumber) || !FiscalMath.IsFinite(result.SumOfFactors))
                throw new ArgumentOutOfRangeException(nameof(result), "Native tax must be finite before relief.");
            float gross = Math.Max(0f, result.ResultNumber);
            float deducted = (float)Math.Min(gross, Math.Max(0L, requested));
            if (deducted <= 0f) return;
            float expected = Math.Max(0f, gross - deducted);
            var text = new TextObject("{=MP_FeudalTaxRelief}Feudal troop tax relief");
            var original = result;
            // ExplainedNumber copies share the mutable explainer. Snapshot its
            // resolved lines before attempting normalized subtraction.
            var explanationSnapshot = new ExplainedNumber(0f, original.IncludeDescriptions);
            if (original.IncludeDescriptions)
                explanationSnapshot.AddFromExplainedNumber(original,
                    new TextObject("{=MP_FiscalGross}Gross income"));
            float multiplier = 1f + result.SumOfFactors;
            if (multiplier > 0f && !float.IsInfinity(multiplier))
                result.Add(-deducted / multiplier, text);
            if (FiscalMath.Income(result.ResultNumber) != FiscalMath.Income(expected) ||
                Math.Abs(result.ResultNumber - expected) > 0.001f)
            {
                result = new ExplainedNumber(-deducted, original.IncludeDescriptions,
                    new TextObject("{=MP_FeudalTaxRelief}Feudal troop tax relief"));
                result.AddFromExplainedNumber(original.IncludeDescriptions ? explanationSnapshot : original,
                    new TextObject("{=MP_FiscalGross}Gross income"));
                result.LimitMax(original.LimitMaxValue);
            }
            result.LimitMin(0f);
        }
    }
}
