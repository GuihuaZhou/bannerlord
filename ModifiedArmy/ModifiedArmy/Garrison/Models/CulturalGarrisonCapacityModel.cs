using ModifiedArmy.common;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Buildings;

namespace ModifiedArmy.Garrison.Models
{
    /// <summary>
    /// Resolves culture-specific garrison capacity from the settlement culture.
    /// </summary>
    public static class CulturalGarrisonCapacityModel
    {
        public static int GetBaseSize(Settlement settlement) =>
            GetConfig(settlement).BaseSize;

        public static int GetTownBonus(Settlement settlement) =>
            settlement?.IsTown == true
                ? GetConfig(settlement).TownBonus
                : 0;

        public static bool TryGetBuildingCapacity(
            Settlement settlement,
            BuildingType type,
            int level,
            out int capacity)
        {
            capacity = 0;
            if (settlement?.IsFortification != true || type == null)
                return false;

            GarrisonCapacityConfig config = GetConfig(settlement);
            GarrisonBuildingCapacityConfig buildingConfig = null;
            if (settlement.IsTown &&
                type == DefaultBuildingTypes.SettlementFortifications)
                buildingConfig = config.TownFortifications;
            else if (settlement.IsTown &&
                type == DefaultBuildingTypes.SettlementBarracks)
                buildingConfig = config.TownBarracks;
            else if (settlement.IsCastle &&
                type == DefaultBuildingTypes.CastleFortifications)
                buildingConfig = config.CastleFortifications;
            else if (settlement.IsCastle &&
                type == DefaultBuildingTypes.CastleBarracks)
                buildingConfig = config.CastleBarracks;

            if (buildingConfig == null)
                return false;

            capacity = buildingConfig.GetCapacity(level);
            return true;
        }

        private static GarrisonCapacityConfig GetConfig(
            Settlement settlement) => MilitaryConfigManager.Instance
                .RequireActiveConfig()
                .GetDoctrine(settlement)
                .Garrison;
    }
}
