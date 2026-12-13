// Pure global fertility policy; native behavior retains contact, pregnancy and delivery ownership.
using System;
using ModifiedFamily.Pregnancy.Domain;
namespace ModifiedFamily.Pregnancy.Models
{
    internal static class AiPregnancyChanceModel
    {
        /// <summary>Current-couple biological children and one native Virile bonus determine chance, independently of clan population.</summary>
        internal static float Calculate(double age, int children, bool hasVirile, double perkBonus)
        {
            if (double.IsNaN(age) || double.IsInfinity(age) || age < 18 || age > 45 || children < 0 ||
                double.IsNaN(perkBonus) || double.IsInfinity(perkBonus) || perkBonus < 0) return 0;
            double chance = PregnancyRules.PregnancyBase * (1.2 - 0.04 * (age - 18)) /
                Math.Pow(children + 1d, PregnancyRules.ChildExponent) * (hasVirile ? 1 + perkBonus : 1);
            return (float)Math.Min(1, Math.Max(0, chance));
        }
    }
}
