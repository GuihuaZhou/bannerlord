// Military diagnostics use native diplomatic state without owning campaign state.
using ModifiedArmy.Utils;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace ModifiedArmy.Recruitment.Diagnostics
{
    /// <summary>
    /// Keeps recruitment diagnostics relevant to the player's current
    /// political context instead of reporting every kingdom on the map.
    /// </summary>
    public static class RecruitmentLogFilter
    {
        public static bool ShouldLog(MobileParty party)
        {
            Clan clan = party?.ActualClan
                ?? party?.LeaderHero?.Clan
                ?? party?.CurrentSettlement?.OwnerClan;
            return ShouldLog(clan);
        }

        public static bool ShouldLog(Clan clan) => ShouldLogKingdom(clan?.Kingdom);

        /// <summary>Only settlement enrollment file logs may opt into foreign kingdoms.</summary>
        internal static bool ShouldLogSettlementEnrollment(Clan owner) =>
            owner?.Kingdom != null && (ShouldLogKingdom(owner.Kingdom) ||
                Settings.Instance?.LogAllKingdomFiefEnrollment == true);

        /// <summary>Creation traces exclude wartime enemies and must be safe during teardown.</summary>
        internal static bool ShouldLogCreation(Clan clan) =>
            clan?.Kingdom != null && Campaign.Current != null && clan.Kingdom == Clan.PlayerClan?.Kingdom;

        /// <summary>Restricts routine military diagnostics to the player's current kingdom.</summary>
        public static bool ShouldLogKingdom(Kingdom kingdom)
        {
            Kingdom playerKingdom = Clan.PlayerClan?.Kingdom;
            return playerKingdom != null && kingdom == playerKingdom;
        }
    }
}
