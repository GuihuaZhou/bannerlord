// Garrison diagnostics observe the domain's existing state owners. Logging changes
// preserve native decisions, resource mutation order, and serialized contracts.
using ModifiedArmy.Garrison.Models;
using ModifiedArmy.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ModifiedArmy.Garrison.Behaviors
{
    /// <summary>
    /// Routes surrounding-lands and castle Farmlands production into the real
    /// military granary before Bannerlord applies the daily food change.
    /// </summary>
    public class GarrisonLocalProductionSupplyBehavior
        : CampaignBehaviorBase
    {
        public override void RegisterEvents()
        {
            CampaignEvents.DailyTickSettlementEvent
                .AddNonSerializedListener(this, OnDailySettlementTick);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        private static void OnDailySettlementTick(Settlement settlement)
        {
            Town town = settlement?.Town;

            if (settlement?.IsFortification != true
                || town?.GarrisonParty == null)
            {
                return;
            }

            NewSettlementFoodModel.SetLocalProductionAllocation(town, 0);

            int allocation = GarrisonLocalProductionSupplyModel
                .CalculateDailyAllocation(town);

            if (allocation <= 0)
            {
                return;
            }

            int foodBefore = town.GarrisonParty.ItemRoster.TotalFood;
            town.GarrisonParty.ItemRoster.AddToCounts(
                DefaultItems.Grain,
                allocation);

            // Campaign registers its own settlement daily-tick listener after
            // campaign behaviors. NewSettlementFoodModel therefore observes
            // this allocation when applying the civilian food change.
            NewSettlementFoodModel.SetLocalProductionAllocation(
                town,
                allocation);

            ModifiedArmy.Recruitment.Diagnostics.SettlementCycleDiagnostics.Food(
                settlement, foodBefore, town.GarrisonParty.ItemRoster.TotalFood, true);
            if (settlement.OwnerClan == Clan.PlayerClan)
            {
                TextObject message = GameTexts.FindText(
                    "str_modifiedarmy_garrison_local_production");
                message.SetTextVariable("SETTLEMENT_NAME", settlement.Name);
                message.SetTextVariable("TRANSFERRED", allocation);
                message.SetTextVariable(
                    "CURRENT_FOOD",
                    town.GarrisonParty.ItemRoster.TotalFood);
                ModLogger.Debug(message.ToString());
            }
        }
    }
}
