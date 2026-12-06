// Clan party policy uses the native tier and perk model and the clan's owned fiefs.
using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;

namespace ModifiedArmy.Models
{
    public class NewClanTierModel : DefaultClanTierModel
    {
        /// <summary>Caps ordinary AI clans by owned towns and castles after native bonuses.</summary>
        public override int GetPartyLimitForTier(Clan clan, int clanTierToCheck)
        {
            int originalLimit = base.GetPartyLimitForTier(clan, clanTierToCheck);
            if (clan.IsMinorFaction || clan == Clan.PlayerClan || clan.IsRebelClan)
                return originalLimit;

            return Math.Min(originalLimit, clan.Fiefs.Count);
        }
    }
}
