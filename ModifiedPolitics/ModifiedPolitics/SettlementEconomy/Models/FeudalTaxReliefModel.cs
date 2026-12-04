// Fiscal relief reads ModifiedArmy's authoritative village ledger. Queries
// never reconcile soldiers, withdraw revenue, or call final town tax recursively.
using ModifiedArmy.Models.Fief;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedPolitics.SettlementEconomy.Models
{
    internal static class FeudalTaxReliefModel
    {
        /// <summary>Requires the exact current binding and owner before relief can cross from village to fortification.</summary>
        internal static bool IsLegalVillage(Clan clan, Village village, Settlement fortification) =>
            clan != null && fortification?.IsFortification == true &&
            village?.Bound == fortification && village.Settlement?.OwnerClan == clan &&
            fortification.OwnerClan == clan;

        /// <summary>Floors the standard-wage request once for this village; no other village can cover its shortfall.</summary>
        internal static VillageRelief CalculateVillage(Village village, int gross)
        {
            var campaign = Campaign.Current;
            var settlement = village?.Settlement;
            if (campaign == null || settlement == null) return new VillageRelief(gross, 0);
            var manager = campaign.GetCampaignBehavior<FiefPartyManager>();
            if (manager == null) return new VillageRelief(gross, 0);
            double requested = manager.GetVillageFeudalTaxReliefAmount(settlement);
            if (double.IsNaN(requested) || double.IsInfinity(requested) || requested < 0d)
                return new VillageRelief(gross, 0);
            return new VillageRelief(gross, FiscalMath.ReliefAmount(requested));
        }

        /// <summary>Uses only gross native previews before any village withdrawal in the native settlement loop.</summary>
        internal static long CalculateFortShortfall(Town town, SettlementEconomyClanFinanceModel finance)
        {
            long total = 0;
            Clan owner = town?.Settlement?.OwnerClan;
            if (owner == null || finance == null) return 0;
            var villages = town.Villages;
            if (villages == null) return 0;
            foreach (Village village in villages)
            {
                if (!IsLegalVillage(owner, village, town.Settlement))
                {
                    finance.ReportVillageMismatch(owner, village, town.Settlement);
                    continue;
                }
                total = FiscalMath.AddShortfall(total, CalculateVillage(village,
                    finance.CalculateVillageGrossIncome(owner, village)).Shortfall);
            }
            return total;
        }
    }
}
