// Fiscal policy reads current settlement, owner-clan and kingdom cultures.
// XML configuration is authoritative; ownership changes need no saved cache.
using ModifiedPolitics.SettlementEconomy.Config;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedPolitics.SettlementEconomy.Models
{
    internal readonly struct CulturalFiscalBonus
    {
        public float Settlement { get; }
        public float Clan { get; }
        public float Kingdom { get; }
        public float Total => (float)System.Math.Min(float.MaxValue,
            (double)Settlement + Clan + Kingdom);
        internal CulturalFiscalBonus(float settlement, float clan, float kingdom)
        { Settlement = settlement; Clan = clan; Kingdom = kingdom; }
    }

    internal static class CulturalFiscalModel
    {
        /// <summary>Land-tax culture also applies to the village's own culture, never its bound town's culture.</summary>
        internal static CulturalFiscalBonus GetLandTaxBonus(Settlement settlement) => GetBonus(settlement, false);
        /// <summary>Tariff culture applies only to the native town tariff stream.</summary>
        internal static CulturalFiscalBonus GetTariffBonus(Settlement settlement) => GetBonus(settlement, true);

        /// <summary>Each missing owner dimension contributes zero; ownership and allegiance are evaluated on every read.</summary>
        private static CulturalFiscalBonus GetBonus(Settlement settlement, bool tariff)
        {
            var config = SettlementEconomyConfigManager.Instance.Active;
            if (config == null || settlement == null) return new CulturalFiscalBonus(0f, 0f, 0f);
            var village = settlement.Village;
            // Native village OwnerClan dereferences Bound; validate it first.
            var clan = village != null && village.Bound == null ? null : settlement.OwnerClan;
            var kingdom = clan?.Kingdom;
            return new CulturalFiscalBonus(
                config?.GetFiscal(settlement?.Culture?.StringId, tariff)?.Settlement ?? 0f,
                config?.GetFiscal(clan?.Culture?.StringId, tariff)?.Clan ?? 0f,
                config.GetFiscal(kingdom?.Culture?.StringId, tariff)?.Kingdom ?? 0f);
        }
    }
}
