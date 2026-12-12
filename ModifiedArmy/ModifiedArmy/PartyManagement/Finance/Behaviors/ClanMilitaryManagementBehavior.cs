// Clan military finance lifecycle adapter. The coordinated service owns
// runtime evaluation; this behavior owns save-compatible fiscal histories and
// day markers. Independent wage keys preserve procurement and schema-v2 migration.
using ModifiedArmy.PartyManagement.Finance.Contracts;
using ModifiedArmy.PartyManagement.Finance.Services;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedArmy.PartyManagement.Finance.Behaviors
{
    public sealed class ClanMilitaryManagementBehavior : CampaignBehaviorBase
    {
        private Dictionary<string, float> _smoothedGold = new Dictionary<string, float>();
        private Dictionary<string, float> _smoothedMilitarySurplus = new Dictionary<string, float>();
        private Dictionary<string, int> _wageFiscalSampleDays = new Dictionary<string, int>();
        private int _schemaVersion;
        private Dictionary<string, int> _optimizationDays = new Dictionary<string, int>();
        private Dictionary<string, int> _globalPressure = new Dictionary<string, int>();
        private Dictionary<string, int> _localPressure = new Dictionary<string, int>();
        private Dictionary<string, int> _growthDays =
            new Dictionary<string, int>();
        private Dictionary<string, float> _smoothedIncome =
            new Dictionary<string, float>();
        private Dictionary<string, float> _smoothedExpenses =
            new Dictionary<string, float>();
        private Dictionary<string, int> _fiscalSampleDays =
            new Dictionary<string, int>();

        public override void RegisterEvents()
        {
            CampaignEvents.OnGameLoadFinishedEvent.AddNonSerializedListener(
                this, OnLoaded);
            CampaignEvents.OnNewGameCreatedPartialFollowUpEndEvent
                .AddNonSerializedListener(this, OnNewGame);
            CampaignEvents.OnSettlementOwnerChangedEvent
                .AddNonSerializedListener(this, OnSettlementOwnerChanged);
            CampaignEvents.WarDeclared.AddNonSerializedListener(
                this, OnWarDeclared);
            CampaignEvents.MakePeace.AddNonSerializedListener(this, OnMakePeace);
            CampaignEvents.MobilePartyDestroyed.AddNonSerializedListener(
                this, OnPartyDestroyed);
            CampaignEvents.OnPartyDisbandedEvent.AddNonSerializedListener(
                this, OnPartyDisbanded);
            CampaignEvents.MapEventEnded.AddNonSerializedListener(
                this, OnMapEventEnded);
        }

        /// <summary>Persists primitive histories under independent keys. Missing wage keys
        /// are initialized from live observations after load without changing schema-v2 limits.</summary>
        public override void SyncData(IDataStore dataStore)
        {
            dataStore.SyncData("modifiedarmy_military_last_optimization_day_v1", ref _optimizationDays);
            dataStore.SyncData("modifiedarmy_military_global_pressure_v1", ref _globalPressure);
            dataStore.SyncData("modifiedarmy_military_local_pressure_v1", ref _localPressure);
            _optimizationDays ??= new Dictionary<string, int>();
            _globalPressure ??= new Dictionary<string, int>();
            _localPressure ??= new Dictionary<string, int>();
            dataStore.SyncData("modifiedarmy_military_wage_schema_version",
                ref _schemaVersion);
            dataStore.SyncData("modifiedarmy_military_wage_growth_days_v1",
                ref _growthDays);
            dataStore.SyncData("modifiedarmy_fiscal_smoothed_income_v1",
                ref _smoothedIncome);
            dataStore.SyncData("modifiedarmy_fiscal_smoothed_expenses_v1",
                ref _smoothedExpenses);
            dataStore.SyncData("modifiedarmy_fiscal_sample_day_v1",
                ref _fiscalSampleDays);
            dataStore.SyncData("modifiedarmy_fiscal_smoothed_gold_v1", ref _smoothedGold);
            dataStore.SyncData("modifiedarmy_fiscal_smoothed_military_surplus_v1", ref _smoothedMilitarySurplus);
            dataStore.SyncData("modifiedarmy_fiscal_wage_sample_day_v1", ref _wageFiscalSampleDays);
            _smoothedGold ??= new Dictionary<string, float>();
            _smoothedMilitarySurplus ??= new Dictionary<string, float>();
            _wageFiscalSampleDays ??= new Dictionary<string, int>();
            _growthDays ??= new Dictionary<string, int>();
            _smoothedIncome ??= new Dictionary<string, float>();
            _smoothedExpenses ??= new Dictionary<string, float>();
            _fiscalSampleDays ??= new Dictionary<string, int>();
        }

        private void OnLoaded() => Initialize(
            MilitaryEvaluationReason.Loaded);
        private void OnNewGame(CampaignGameStarter starter) => Initialize(
            MilitaryEvaluationReason.NewGame);

        /// <summary>Reattaches live-clan histories after campaign reset; load/new-game evaluation never advances EMA.</summary>
        private void Initialize(MilitaryEvaluationReason reason)
        {
            // Establish the campaign-scoped facade before attaching persisted dictionaries;
            // its first construction resets finance runtime state for the previous campaign.
            _ = ModifiedArmy.ForceManagement.Services.ForceManagementFacade.Current;
            HashSet<string> liveClanIds = new HashSet<string>(Clan.All
                .Where(item => item != null && !item.IsEliminated)
                .Select(item => item.StringId));
            HashSet<string> livePartyIds = new HashSet<string>(MobileParty.All
                .Where(item => item != null && item.IsActive)
                .Select(item => item.StringId));
            livePartyIds.UnionWith(livePartyIds.Select(x => "field:" + x).ToList());
            livePartyIds.UnionWith(Settlement.All.Where(x => x.IsFortification).Select(x => "garrison:" + x.StringId));
            foreach (string key in _optimizationDays.Keys.Where(x => !liveClanIds.Contains(x)).ToList()) _optimizationDays.Remove(key);
            foreach (string key in _globalPressure.Keys.Where(x => !liveClanIds.Contains(x)).ToList()) _globalPressure.Remove(key);
            var localKeys = new HashSet<string>(MobileParty.All.Where(x => x?.IsActive == true && x.IsLordParty && x.ActualClan != null)
                .Select(x => x.ActualClan.StringId + ":field:" + x.StringId));
            localKeys.UnionWith(Settlement.All.Where(x => x.IsFortification && x.OwnerClan != null)
                .Select(x => x.OwnerClan.StringId + ":garrison:" + x.StringId));
            foreach (string key in _localPressure.Keys.Where(x => !localKeys.Contains(x)).ToList()) _localPressure.Remove(key);
            foreach (string key in _growthDays.Keys
                .Where(key => !livePartyIds.Contains(key)).ToList())
                _growthDays.Remove(key);
            foreach (string key in _smoothedIncome.Keys
                .Where(key => !liveClanIds.Contains(key)).ToList())
                _smoothedIncome.Remove(key);
            foreach (string key in _smoothedExpenses.Keys
                .Where(key => !liveClanIds.Contains(key)).ToList())
                _smoothedExpenses.Remove(key);
            foreach (string key in _fiscalSampleDays.Keys
                .Where(key => !liveClanIds.Contains(key)).ToList())
                _fiscalSampleDays.Remove(key);
            foreach (string key in _smoothedGold.Keys.Where(key => !liveClanIds.Contains(key)).ToList()) _smoothedGold.Remove(key);
            foreach (string key in _smoothedMilitarySurplus.Keys.Where(key => !liveClanIds.Contains(key)).ToList()) _smoothedMilitarySurplus.Remove(key);
            foreach (string key in _wageFiscalSampleDays.Keys.Where(key => !liveClanIds.Contains(key)).ToList()) _wageFiscalSampleDays.Remove(key);
            bool migrateLimits = _schemaVersion < 2;
            _schemaVersion = System.Math.Max(2, _schemaVersion);
            ClanFinancialEvaluationService.AttachGrowthLedger(_growthDays);
            ClanFinancialEvaluationService.AttachManagementState(_optimizationDays, _globalPressure, _localPressure);
            ClanFinancialEvaluationService.AttachFiscalLedger(_smoothedIncome,
                _smoothedExpenses, _fiscalSampleDays, migrateLimits,
                _smoothedGold, _smoothedMilitarySurplus, _wageFiscalSampleDays);
            foreach (Clan clan in Clan.All)
                ClanFinancialEvaluationService.RefreshFiscalAndMilitary(clan,
                    reason, false, false);
            ClanFinancialEvaluationService.CompleteLimitMigration();
        }

        private static void OnSettlementOwnerChanged(Settlement settlement,
            bool openToClaim, Hero newOwner, Hero oldOwner, Hero capturer,
            ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            Clan oldClan = oldOwner?.Clan;
            Clan newClan = settlement?.OwnerClan ?? newOwner?.Clan;
            ClanFinancialEvaluationService.EvaluateClan(oldClan,
                MilitaryEvaluationReason.OwnerChanged, true, false);
            if (newClan != oldClan)
                ClanFinancialEvaluationService.EvaluateClan(newClan,
                    MilitaryEvaluationReason.OwnerChanged, true, false);
        }

        private static void OnWarDeclared(IFaction first, IFaction second,
            DeclareWarAction.DeclareWarDetail detail) =>
            EvaluateFactions(first, second);
        private static void OnMakePeace(IFaction first, IFaction second,
            MakePeaceAction.MakePeaceDetail detail) =>
            EvaluateFactions(first, second);

        private static void EvaluateFactions(IFaction first, IFaction second)
        {
            foreach (Clan clan in Clan.All.Where(item =>
                item?.MapFaction == first || item?.MapFaction == second))
                ClanFinancialEvaluationService.EvaluateClan(clan,
                    MilitaryEvaluationReason.WarChanged, true, false);
        }

        private static void OnPartyDestroyed(MobileParty party,
            PartyBase destroyer) => EvaluatePartyClan(party,
                MilitaryEvaluationReason.PartyRemoved);
        private static void OnPartyDisbanded(MobileParty party,
            Settlement settlement) => EvaluatePartyClan(party,
                MilitaryEvaluationReason.PartyRemoved);
        private static void EvaluatePartyClan(MobileParty party,
            MilitaryEvaluationReason reason) =>
            ClanFinancialEvaluationService.EvaluateClan(party?.ActualClan,
                reason, false, false);

        private static void OnMapEventEnded(MapEvent mapEvent)
        {
            if (mapEvent == null) return;
            foreach (Clan clan in mapEvent.AttackerSide.Parties
                .Concat(mapEvent.DefenderSide.Parties)
                .Where(item => item?.Party?.IsMobile == true)
                .Select(item => item.Party.MobileParty?.ActualClan)
                .Where(item => item != null).Distinct())
                ClanFinancialEvaluationService.EvaluateClan(clan,
                    MilitaryEvaluationReason.RosterChanged, false, false);
        }
    }
}
