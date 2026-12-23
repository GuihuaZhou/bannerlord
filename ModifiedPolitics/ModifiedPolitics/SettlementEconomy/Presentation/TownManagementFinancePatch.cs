// Read-only town-management presentation. The active clan finance model owns
// tariff policy; native refresh owns the lists, and no revenue is withdrawn here.
using System;
using HarmonyLib;
using ModifiedPolitics.SettlementEconomy.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu.TownManagement;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ModifiedPolitics.SettlementEconomy.Presentation
{
    [HarmonyPatch(typeof(TownManagementVM), "RefreshTownManagementStats")]
    internal static class TownManagementFinancePatch
    {
        /// <summary>
        /// Appends a forecast after native tax rebuilding, using the VM's bound
        /// settlement even in inspection mode. Casts match native finance settlement.
        /// </summary>
        [HarmonyPostfix]
        private static void Postfix(TownManagementVM __instance, Settlement ____settlement)
        {
            Settlement settlement = ____settlement;
            // Castles also have Town objects: exclude them before any finance call.
            if (settlement?.IsTown != true || __instance == null) return;
            try
            {
                var town = settlement.Town;
                var owner = settlement.OwnerClan;
                var items = __instance.MiddleFirstTextList;
                var finance = Campaign.Current?.Models?.ClanFinanceModel;
                if (town == null || owner == null || finance == null || items == null || items.Count < 1)
                {
                    ReportFailure(settlement, "MissingTariffPresentationContext", "town, owner, finance or tax row unavailable");
                    return;
                }

                ExplainedNumber forecast = finance.CalculateTownIncomeFromTariffs(owner, town, false);
                float income = forecast.ResultNumber;
                if (float.IsNaN(income) || float.IsInfinity(income) || income < 0f || (double)income > int.MaxValue)
                {
                    ReportFailure(settlement, "InvalidTariffForecast", income.ToString());
                    return;
                }

                // Reuse native punctuation without changing the global LEFT
                // variable used by the original tax row and its later refreshes.
                TextObject format = GameTexts.FindText("str_LEFT_colon");
                if (TextObject.IsNullOrEmpty(format))
                {
                    ReportFailure(settlement, "MissingTariffTitleFormat", "str_LEFT_colon unavailable");
                    return;
                }
                TextObject title = format.CopyTextObject();
                if (title == null) return;
                title.SetTextVariable("LEFT", new TextObject("{=MP_TownManagementTariffs}Settlement Tariffs"));
                // The installed native constructor turns null into an empty
                // BasicTooltipViewModel; its begin-hover handler returns immediately.
                var tariffItem = new TownManagementDescriptionItemVM(title, (int)income, 0,
                    TownManagementDescriptionItemVM.DescriptionType.Gold, null);
                items.Insert(1, tariffItem);
            }
            catch (Exception exception)
            {
                // Preserve the native rows after a presentation-only failure;
                // never retry the finance query or refresh recursively.
                ReportFailure(settlement, "TariffPresentationFailed", exception.GetType().Name + " " + exception.Message);
            }
        }

        /// <summary>Uses campaign-scoped diagnostics to bound repeated UI failures without global entity caches.</summary>
        private static void ReportFailure(Settlement settlement, string reason, string detail)
        {
            var campaign = Campaign.Current;
            if (campaign == null || settlement == null) return;
            var diagnostics = campaign.GetCampaignBehavior<FiscalModelCompatibilityBehavior>();
            if (diagnostics != null) diagnostics.ReportPresentationFailure(settlement, reason, detail);
        }
    }
}
