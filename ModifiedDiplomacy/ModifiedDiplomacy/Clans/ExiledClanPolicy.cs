// The clan owns eligibility. Temporary leader and battle states only delay joining.
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace ModifiedDiplomacy.Clans
{
    public static class ExiledClanPolicy
    {
        /// <summary>Identifies independent landless nobles protected from exile expiry.</summary>
        public static bool IsExiledClan(Clan clan) =>
            clan != null && clan != Clan.PlayerClan && !clan.IsEliminated &&
            !clan.IsRebelClan && !clan.IsBanditFaction && !clan.IsMinorFaction &&
            !clan.IsClanTypeMercenary && !clan.IsUnderMercenaryService &&
            clan.Kingdom == null && clan.Settlements.Count == 0;

        internal static bool IsAdultLeader(Clan clan) =>
            clan?.Leader != null && clan.Leader.IsAlive && !clan.Leader.IsChild &&
            clan.Leader.Clan == clan;

        internal static bool HasActiveEvent(Clan clan) =>
            clan.WarPartyComponents.Any(component =>
                component?.MobileParty?.MapEvent != null ||
                component?.MobileParty?.SiegeEvent != null);

        internal static bool CanAttemptRealignment(Clan clan) =>
            IsExiledClan(clan) && IsAdultLeader(clan) && !HasActiveEvent(clan) &&
            (clan.ShouldStayInKingdomUntil == CampaignTime.Zero ||
             clan.ShouldStayInKingdomUntil.IsPast);
    }
}
