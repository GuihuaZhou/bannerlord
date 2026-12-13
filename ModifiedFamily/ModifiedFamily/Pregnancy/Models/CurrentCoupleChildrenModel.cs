// Read-only parent counting; native Hero owns relationships and all save state.
using System;
using TaleWorlds.CampaignSystem;
namespace ModifiedFamily.Pregnancy.Models
{
    internal static class CurrentCoupleChildrenModel
    {
        /// <summary>Count biological parents, including dead or transferred children, without changing relationships.</summary>
        internal static int Count(Hero mother, Hero currentSpouse)
        {
            if (mother == null || currentSpouse == null || mother.Children == null)
                throw new ArgumentException("Missing current-couple relationship input.");
            int count = 0;
            foreach (var child in mother.Children)
                if (child != null && child.Mother == mother && child.Father == currentSpouse) count++;
            return count;
        }
    }
}
