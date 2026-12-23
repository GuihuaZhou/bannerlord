// Campaign fiscal integration verifies final model selection and owns bounded
// presentation diagnostics. No persisted fields, settlement writes or model replacement.
using ModifiedPolitics.HeroOffices.Models;
using ModifiedPolitics.SettlementEconomy.Diagnostics;
using ModifiedPolitics.SettlementEconomy.Models;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedPolitics.SettlementEconomy.Behaviors
{
    internal sealed class FiscalModelCompatibilityBehavior : CampaignBehaviorBase
    {
        private readonly FiscalDiagnostics _diagnostics = new FiscalDiagnostics();

        /// <summary>Owns campaign-lifetime deduplication for read-only finance presentation failures; nothing is serialized.</summary>
        internal void ReportPresentationFailure(Settlement settlement, string reason, string detail) =>
            _diagnostics.PresentationFailure(settlement, reason, detail);
        /// <summary>Checks final campaign model selection once after startup/load.</summary>
        public override void RegisterEvents() => CampaignEvents.OnAfterSessionLaunchedEvent
            .AddNonSerializedListener(this, OnSessionReady);

        /// <summary>No fiscal state is serialized; existing village and native tax pools remain authoritative.</summary>
        public override void SyncData(IDataStore dataStore) { }

        /// <summary>Observes the final registration order without overwriting another module's selected models.</summary>
        private void OnSessionReady(CampaignGameStarter starter)
        {
            var models = Campaign.Current?.Models;
            if (models == null || !(models.ClanFinanceModel is SettlementEconomyClanFinanceModel) ||
                !(models.SettlementTaxModel is OfficeSettlementTaxModel))
                _diagnostics.ModelConflict();
            // else
            //     ModLogger.FileInfo("[Fiscal] Paired fiscal models active; village-first relief enabled; " +
            //         "tax=OfficeSettlementTaxModel; finance=SettlementEconomyClanFinanceModel.");
        }
    }
}
