// Clan military finance lifecycle adapter. The coordinated service owns
// runtime evaluation; this behavior owns only minimal save-compatible day
// markers and proven campaign event subscriptions.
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
        private int _schemaVersion;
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

        public override void SyncData(IDataStore dataStore)
        {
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
            _growthDays ??= new Dictionary<string, int>();
            _smoothedIncome ??= new Dictionary<string, float>();
            _smoothedExpenses ??= new Dictionary<string, float>();
            _fiscalSampleDays ??= new Dictionary<string, int>();
        }

        private void OnLoaded() => Initialize(
            MilitaryEvaluationReason.Loaded);
        private void OnNewGame(CampaignGameStarter starter) => Initialize(
            MilitaryEvaluationReason.NewGame);

        private void Initialize(MilitaryEvaluationReason reason)
        {
            HashSet<string> liveClanIds = new HashSet<string>(Clan.All
                .Where(item => item != null && !item.IsEliminated)
                .Select(item => item.StringId));
            HashSet<string> livePartyIds = new HashSet<string>(MobileParty.All
                .Where(item => item != null && item.IsActive)
                .Select(item => item.StringId));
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
            bool migrateLimits = _schemaVersion < 2;
            _schemaVersion = System.Math.Max(2, _schemaVersion);
            ClanFinancialEvaluationService.AttachGrowthLedger(_growthDays);
            ClanFinancialEvaluationService.AttachFiscalLedger(_smoothedIncome,
                _smoothedExpenses, _fiscalSampleDays, migrateLimits);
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
