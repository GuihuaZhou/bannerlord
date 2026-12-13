// Fertility scope only; no political-module dependencies or native state writes.
using TaleWorlds.CampaignSystem;
namespace ModifiedFamily.Pregnancy.Models
{
    internal static class PregnancyEligibilityModel
    {
        /// <summary>Preserves the migrated ordinary-AI-noble scope, including independent and temporarily hired nobles.</summary>
        internal static bool IsEligible(Clan clan) => TaleWorlds.CampaignSystem.Campaign.Current != null && clan != null &&
            !string.IsNullOrWhiteSpace(clan.StringId) && clan != Clan.PlayerClan && clan.IsNoble && !clan.IsEliminated &&
            !clan.IsBanditFaction && !clan.IsRebelClan && !clan.IsMinorFaction && !clan.IsClanTypeMercenary;
    }
}
