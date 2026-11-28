using System;
using System.Reflection;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using ModifiedArmy.Garrison.Models;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Buildings;
using TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu.TownManagement;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ModifiedArmy.Garrison.Presentation
{
    /// <summary>
    /// Replaces only the garrison-capacity line in fortification and barracks
    /// project descriptions. All other native building effects remain intact.
    /// </summary>
    [ViewModelMixin("RefreshValues", true)]
    public sealed class CulturalGarrisonBuildingVMMixin
        : BaseViewModelMixin<SettlementBuildingProjectVM>
    {
        private const BindingFlags PrivateInstance =
            BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo SettlementField =
            typeof(SettlementProjectVM).GetField(
                "_settlement", PrivateInstance);

        private readonly SettlementBuildingProjectVM _vm;

        public CulturalGarrisonBuildingVMMixin(
            SettlementBuildingProjectVM vm) : base(vm)
        {
            _vm = vm;
        }

        public override void OnRefresh()
        {
            Settlement settlement = SettlementField?.GetValue(_vm)
                as Settlement;
            Building building = _vm.Building;
            if (settlement == null || building?.BuildingType == null ||
                !CulturalGarrisonCapacityModel.TryGetBuildingCapacity(
                    settlement, building.BuildingType,
                    Math.Max(0, building.CurrentLevel), out _))
            {
                return;
            }

            _vm.CurrentPositiveEffectText = ReplaceCapacityLine(
                _vm.CurrentPositiveEffectText,
                settlement,
                building.BuildingType,
                building.CurrentLevel);
            _vm.NextPositiveEffectText = ReplaceCapacityLine(
                _vm.NextPositiveEffectText,
                settlement,
                building.BuildingType,
                building.CurrentLevel + 1);
        }

        private static string ReplaceCapacityLine(
            string source,
            Settlement settlement,
            BuildingType type,
            int level)
        {
            if (string.IsNullOrEmpty(source) || level < 1 || level > 3 ||
                !CulturalGarrisonCapacityModel.TryGetBuildingCapacity(
                    settlement, type, level, out int configuredCapacity))
            {
                return source;
            }

            float nativeCapacity = type.GetBaseBuildingEffectAmount(
                BuildingEffectEnum.GarrisonCapacity, level);
            TextObject nativeLine = CreateCapacityLine(nativeCapacity);
            TextObject configuredLine = CreateCapacityLine(
                configuredCapacity);
            return source.Replace(
                nativeLine.ToString(), configuredLine.ToString());
        }

        private static TextObject CreateCapacityLine(float capacity)
        {
            TextObject line = GameTexts.FindText(
                "str_building_effect_explanation",
                nameof(BuildingEffectEnum.GarrisonCapacity));
            line.SetTextVariable("BONUS_AMOUNT", capacity, 2);
            line.SetTextVariable("BONUS_AMOUNT_PERCENT", capacity * 100f, 2);
            return line;
        }
    }
}
