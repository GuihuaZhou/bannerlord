// Scores eligible destinations using native territory and ruler relations.
using System;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace ModifiedDiplomacy.Clans
{
    internal static class ExiledClanTargetModel
    {
        internal static string Rejection(Clan clan, Kingdom kingdom)
        {
            if (kingdom == null || kingdom.IsEliminated)
                return "EliminatedKingdom";
            if (!kingdom.Settlements.Any(settlement => settlement.IsTown || settlement.IsCastle))
                return "LandlessKingdom";
            Clan ruler = kingdom.RulingClan;
            if (ruler == null || ruler.IsEliminated || ruler.Kingdom != kingdom ||
                !ExiledClanPolicy.IsAdultLeader(ruler) || ruler.Leader != kingdom.Leader)
                return "InvalidRuler";
            if (clan.MapFaction == kingdom)
                return "SameFaction";
            if (Campaign.Current.Models.DiplomacyModel.IsAtConstantWar(clan, kingdom))
                return "PermanentWar";
            return clan.IsAtWarWith(kingdom) ? "AtWar" : null;
        }

        internal static (double Total, string Breakdown) Score(Clan clan, Kingdom kingdom, int worldCount)
        {
            int towns = kingdom.Settlements.Count(s => s.IsTown && s.Culture == clan.Culture);
            int castles = kingdom.Settlements.Count(s => s.IsCastle && s.Culture == clan.Culture);
            double townScore = Math.Min(towns * 12000, 36000);
            double castleScore = Math.Min(castles * 4000, 16000);
            double shareScore = worldCount > 0 ? 30000 * Math.Min(1d, (towns + castles) / (double)worldCount) : 0;
            double cultureScore = kingdom.Culture == clan.Culture ? 10000 : 0;
            double relationScore = 300 * FactionManager.GetRelationBetweenClans(kingdom.RulingClan, clan);
            double exileScore = Math.Min(30000, 1000 * Math.Max(0, (CampaignTime.Now - clan.LastFactionChangeTime).ToDays));
            return (-40000 + townScore + castleScore + shareScore + cultureScore + relationScore + exileScore,
                $"towns={towns} castles={castles} townScore={townScore} castleScore={castleScore} shareScore={shareScore} cultureScore={cultureScore} relationScore={relationScore} exileScore={exileScore}");
        }
    }
}
