// XML-backed settlement economy and tax-AI balance configuration. This file
// validates inputs during campaign startup so runtime models can assume finite,
// normalized weights and hysteresis parameters.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.ObjectSystem;

namespace ModifiedPolitics.SettlementEconomy.Config
{
    /// <summary>Immutable XML fiscal weights, independently summed by ownership dimension.</summary>
    public sealed class CultureFiscalConfig
    {
        public float Settlement { get; }
        public float Clan { get; }
        public float Kingdom { get; }
        internal CultureFiscalConfig(float settlement, float clan, float kingdom)
        { Settlement = settlement; Clan = clan; Kingdom = kingdom; }
    }

    public sealed class CulturePopulationCapacityConfig
    {
        public string CultureId { get; set; }
        public float VillageCapacity { get; set; }
        public float TownCapacity { get; set; }
        public float CastleCapacity { get; set; }
    }

    public sealed class SettlementEconomyConfig : MBObjectBase
    {
        private static readonly string[] RequiredCultureIds = { "empire", "aserai", "vlandia", "sturgia", "khuzait", "battania", "nord" };
        private readonly Dictionary<string, CulturePopulationCapacityConfig> _cultureCapacities = new Dictionary<string, CulturePopulationCapacityConfig>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, CultureFiscalConfig> _landTax = new Dictionary<string, CultureFiscalConfig>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, CultureFiscalConfig> _tariff = new Dictionary<string, CultureFiscalConfig>(StringComparer.OrdinalIgnoreCase);
        public float ShowMercyHearthLossRatio { get; private set; }
        public float PillageHearthLossRatio { get; private set; }
        public float DevastateHearthLossRatio { get; private set; }
        public float PortCapacityFactor { get; private set; } = 1.20f;

        /// <summary>Returns optional fiscal weights; absent cultures contribute zero.</summary>
        public CultureFiscalConfig GetFiscal(string cultureId, bool tariff) =>
            (tariff ? _tariff : _landTax).TryGetValue(NormalizeCultureId(cultureId) ?? "", out var value) ? value : null;

        public int ProsperityConsumptionDivisor { get; private set; }
        public float VillageGrowthRate { get; private set; }
        public float TownGrowthRate { get; private set; }
        public float CastleGrowthRate { get; private set; }
        public float NaturalGrowthSeed { get; private set; }
        public float LowPopulationMultiplier { get; private set; }
        public float LowPopulationThreshold { get; private set; }
        public float FoodPerChange { get; private set; }
        public float FoodMinimum { get; private set; }
        public float FoodMaximum { get; private set; }
        public float ProsperityTriggerSpan { get; private set; }
        public float ProsperityMaximum { get; private set; }
        public float WallLevel1Factor { get; private set; }
        public float WallLevel2Factor { get; private set; }
        public float WallLevel3Factor { get; private set; }
        public float InitialToCapacity { get; private set; }
        public float TownProsperityPerHearth { get; private set; }
        public float CastleProsperityPerHearth { get; private set; }
        public float ExcessProsperityDecayDays { get; private set; }
        public int TaxProtectionSafeDays { get; private set; }
        public float TaxSwitchThreshold { get; private set; }
        public float TaxLoyaltySlowRecovery { get; private set; }
        public float TaxLoyaltySevereRecovery { get; private set; }
        public float TaxProsperityMinBenefit { get; private set; }
        public float TaxProsperityHealthyGrowth { get; private set; }
        public float TaxProsperityDecline { get; private set; }
        public float TaxProsperitySevereDecline { get; private set; }
        public float TaxProsperityCapacityGapRatio { get; private set; }
        public float TaxProsperityStalledGrowth { get; private set; }
        public IReadOnlyDictionary<string, CulturePopulationCapacityConfig> CultureCapacities => _cultureCapacities;

        /// <summary>Validates complete startup configuration before registering it; optional fiscal data defaults to zero.</summary>
        public override void Deserialize(MBObjectManager objectManager, XmlNode node)
        {
            base.Deserialize(objectManager, node);
            ReadSiegeAftermath(node.SelectSingleNode("SiegeAftermath"));
            XmlNode port = node.SelectSingleNode("Population/PortCapacityFactor");
            PortCapacityFactor = port == null ? 1.20f : Number(port, "value");
            if (PortCapacityFactor < 1f) throw Error(port, "value must be at least 1");
            _landTax.Clear();
            _tariff.Clear();
            var fiscalIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (XmlNode culture in node.SelectNodes("CulturalFiscalEfficiency/Culture"))
            {
                string id = NormalizeCultureId(RequiredText(culture, "id"));
                if (Array.IndexOf(RequiredCultureIds, id.ToLowerInvariant()) < 0) throw Error(culture, "unknown fiscal culture " + id);
                if (!fiscalIds.Add(id)) throw Error(culture, "duplicate fiscal culture " + id);
                ReadFiscal(culture, "LandTax", id, _landTax);
                ReadFiscal(culture, "Tariff", id, _tariff);
            }
            ProsperityConsumptionDivisor = PositiveInt(Required(node, "Food/ProsperityConsumptionDivisor"), "value");
            XmlNode growth = Required(node, "Population/NaturalGrowth");
            NaturalGrowthSeed = NonNegative(growth, "seed");
            LowPopulationMultiplier = Number(growth, "lowPopulationMultiplier");
            LowPopulationThreshold = Number(growth, "lowPopulationThreshold");
            if (LowPopulationMultiplier < 1f) throw Error(growth, "lowPopulationMultiplier must be at least 1");
            if (LowPopulationThreshold <= 0f || LowPopulationThreshold > 1f) throw Error(growth, "lowPopulationThreshold must be in (0,1]");

            XmlNode rates = Required(node, "Population/PopulationRates");
            VillageGrowthRate = NonNegative(rates, "village");
            TownGrowthRate = NonNegative(rates, "town");
            CastleGrowthRate = NonNegative(rates, "castle");
            XmlNode factors = Required(node, "Population/DailyFactors");
            FoodPerChange = NonNegative(factors, "foodPerChange");
            FoodMinimum = Number(factors, "foodMin");
            FoodMaximum = Number(factors, "foodMax");
            ProsperityTriggerSpan = Positive(factors, "prosperityTriggerSpan");
            ProsperityMaximum = NonNegative(factors, "prosperityMax");
            if (FoodMinimum > FoodMaximum) throw Error(factors, "foodMin cannot exceed foodMax");

            XmlNode walls = Required(node, "Population/WallCapacityFactors");
            WallLevel1Factor = Positive(walls, "level1");
            WallLevel2Factor = Positive(walls, "level2");
            WallLevel3Factor = Positive(walls, "level3");
            InitialToCapacity = Positive(walls, "initialToCapacity");
            if (WallLevel1Factor > WallLevel2Factor || WallLevel2Factor > WallLevel3Factor) throw Error(walls, "wall factors must be monotonic");
            if (InitialToCapacity > 1f) throw Error(walls, "initialToCapacity cannot exceed 1");

            _cultureCapacities.Clear();
            foreach (XmlNode culture in Required(node, "Population/Cultures").SelectNodes("Culture"))
            {
                string id = NormalizeCultureId(RequiredText(culture, "id"));
                if (_cultureCapacities.ContainsKey(id)) throw Error(culture, "duplicate culture id " + id);
                _cultureCapacities.Add(id, new CulturePopulationCapacityConfig
                {
                    CultureId = id,
                    VillageCapacity = Positive(culture, "villageCapacity"),
                    TownCapacity = Positive(culture, "townCapacity"),
                    CastleCapacity = Positive(culture, "castleCapacity")
                });
            }
            foreach (string id in RequiredCultureIds) if (!_cultureCapacities.ContainsKey(id)) throw Error(node, "missing culture capacity " + id);
            if (_cultureCapacities.Count != RequiredCultureIds.Length) throw Error(node, "unexpected culture capacity entry");

            XmlNode support = Required(node, "Population/ProsperitySupport");
            TownProsperityPerHearth = Positive(support, "townPerHearth");
            CastleProsperityPerHearth = Positive(support, "castlePerHearth");
            ExcessProsperityDecayDays = Positive(support, "excessDecayDays");
            XmlNode tax = Required(node, "TaxPolicy/Ai");
            TaxProtectionSafeDays = PositiveInt(tax, "safeDays");
            TaxSwitchThreshold = NonNegative(tax, "switchThreshold");
            TaxLoyaltySlowRecovery = NonNegative(tax, "loyaltySlowRecovery");
            TaxLoyaltySevereRecovery = NonNegative(tax, "loyaltySevereRecovery");
            TaxProsperityMinBenefit = NonNegative(tax, "prosperityMinTaxBenefit");
            TaxProsperityHealthyGrowth = NonNegative(tax, "prosperityHealthyGrowth");
            TaxProsperityDecline = Number(tax, "prosperityDecline");
            TaxProsperitySevereDecline = Number(tax, "prosperitySevereDecline");
            TaxProsperityCapacityGapRatio = NonNegative(tax, "prosperityCapacityGapRatio");
            TaxProsperityStalledGrowth = NonNegative(tax, "prosperityStalledGrowth");
            if (TaxLoyaltySevereRecovery < TaxLoyaltySlowRecovery)
                throw Error(tax, "loyaltySevereRecovery cannot be below loyaltySlowRecovery");
            if (TaxProsperitySevereDecline > TaxProsperityDecline)
                throw Error(tax, "prosperitySevereDecline cannot exceed prosperityDecline");
            if (TaxProsperityCapacityGapRatio > 1f)
                throw Error(tax, "prosperityCapacityGapRatio cannot exceed 1");
            SettlementEconomyConfigManager.Instance.Register(this);
        }

        /// <summary>Returns current culture/wall capacity, with the port factor applied once to towns only; never writes population.</summary>
        public float GetCapacity(Settlement settlement)
        {
            if (settlement == null) return 0f;
            CulturePopulationCapacityConfig culture = GetCulture(settlement);
            if (settlement.Village != null) return culture.VillageCapacity;
            var town = settlement.Town;
            if (town == null || town.Buildings == null) return 0f;
            float wall3 = settlement.IsCastle ? culture.CastleCapacity : culture.TownCapacity;
            float portFactor = settlement.IsTown && settlement.HasPort ? PortCapacityFactor : 1f;
            int wallLevel = town.GetWallLevel();
            if (wallLevel < 0 || wallLevel > 3)
                throw new InvalidOperationException("Native wall level must be in [0,3].");
            float capacity = wall3 * GetWallFactor(wallLevel) * portFactor;
            if (float.IsNaN(capacity) || float.IsInfinity(capacity) || capacity <= 0f)
                throw new InvalidOperationException("Settlement capacity must be finite and positive.");
            return capacity;
        }

        public float GetInitialHearth(Settlement settlement) => (float)Math.Round(GetCapacity(settlement) * InitialToCapacity, MidpointRounding.AwayFromZero);
        public float GetGrowthRate(Settlement settlement) => settlement?.Village != null ? VillageGrowthRate : settlement?.IsCastle == true ? CastleGrowthRate : TownGrowthRate;

        private CulturePopulationCapacityConfig GetCulture(Settlement settlement)
        {
            string id = NormalizeCultureId(settlement?.Culture?.StringId);
            if (string.IsNullOrWhiteSpace(id) || !_cultureCapacities.TryGetValue(id, out var value))
                throw new InvalidOperationException("Missing population capacity for settlement culture '" + (id ?? "<null>") + "'.");
            return value;
        }

        private float GetWallFactor(int rawLevel)
        {
            int level = Math.Max(1, Math.Min(3, rawLevel));
            return level == 1 ? WallLevel1Factor : level == 2 ? WallLevel2Factor : WallLevel3Factor;
        }

        private static string NormalizeCultureId(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            const string prefix = "Culture.";
            return id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? id.Substring(prefix.Length) : id;
        }

        /// <summary>Validates optional dimensions before publishing the complete configuration.</summary>
        private static void ReadFiscal(XmlNode culture, string kind, string id, Dictionary<string, CultureFiscalConfig> target)
        {
            XmlNode value = culture.SelectSingleNode(kind);
            if (value == null) return;
            float Read(string attribute) => value.Attributes?[attribute] == null ? 0f : NonNegative(value, attribute);
            target.Add(id, new CultureFiscalConfig(Read("settlement"), Read("clan"), Read("kingdom")));
        }

        private static XmlNode Required(XmlNode node, string path) => node.SelectSingleNode(path) ?? throw Error(node, "missing node " + path);
        private static string RequiredText(XmlNode node, string attribute)
        {
            string value = node.Attributes?[attribute]?.Value;
            if (string.IsNullOrWhiteSpace(value)) throw Error(node, attribute + " is required");
            return value;
        }
        private static int PositiveInt(XmlNode node, string attribute)
        {
            string raw = node.Attributes?[attribute]?.Value;
            if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) || value <= 0) throw Error(node, attribute + " must be a positive integer");
            return value;
        }
        /// <summary>Legacy files may omit any ratio. Explicit invalid values reject the configuration.</summary>
        private void ReadSiegeAftermath(XmlNode node)
        {
            float Ratio(string key, float fallback)
            {
                if (node?.Attributes?[key] == null) return fallback;
                float value = Number(node, key);
                if (value < 0f || value > 1f) throw Error(node, key + " must be in [0,1]");
                return value;
            }

            ShowMercyHearthLossRatio = Ratio(nameof(ShowMercyHearthLossRatio), 0.10f);
            PillageHearthLossRatio = Ratio(nameof(PillageHearthLossRatio), 0.30f);
            DevastateHearthLossRatio = Ratio(nameof(DevastateHearthLossRatio), 0.60f);
        }

        private static float Number(XmlNode node, string attribute)
        {
            string raw = node.Attributes?[attribute]?.Value;
            if (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) || float.IsNaN(value) || float.IsInfinity(value)) throw Error(node, attribute + " must be a finite number");
            return value;
        }
        private static float Positive(XmlNode node, string attribute) { float value = Number(node, attribute); if (value <= 0f) throw Error(node, attribute + " must be greater than 0"); return value; }
        private static float NonNegative(XmlNode node, string attribute) { float value = Number(node, attribute); if (value < 0f) throw Error(node, attribute + " cannot be negative"); return value; }
        private static InvalidOperationException Error(XmlNode node, string reason) => new InvalidOperationException("SettlementEconomyConfig/" + node.Name + ": " + reason);
    }

    public sealed class SettlementEconomyConfigManager
    {
        public static readonly SettlementEconomyConfigManager Instance = new SettlementEconomyConfigManager();
        public SettlementEconomyConfig Active { get; private set; }
        public int ActiveProsperityConsumptionDivisor => Active?.ProsperityConsumptionDivisor ?? 34;
        public void Register(SettlementEconomyConfig config) { Active = config; }
        public void Clear() { Active = null; }
        public SettlementEconomyConfig RequireActive() => Active ?? throw new InvalidOperationException("Settlement economy configuration is not loaded.");
    }
}
