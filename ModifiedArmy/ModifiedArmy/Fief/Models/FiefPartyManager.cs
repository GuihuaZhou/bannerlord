// Fief campaign owner: existing village ledgers and save entry points remain
// authoritative. Public fiscal queries never create, repair, or reconcile troops.
using ModifiedArmy.common;
using ModifiedArmy.Population.Contracts;
using ModifiedArmy.Tool;
using ModifiedArmy.Utils;
using ModifiedArmy.Recruitment.Pools.Models;
using ModifiedArmy.Recruitment.Models;
using ModifiedArmy.Recruitment.Diagnostics;
using ModifiedArmy.ForceManagement.Contracts;
using ModifiedArmy.ForceManagement.Transport;
using ModifiedArmy.PartyManagement.Bindings;
using ModifiedArmy.Recruitment.Preferences.Models;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;
using TaleWorlds.SaveSystem;

namespace ModifiedArmy.Models.Fief
{
    
    /// <summary>
    /// Saveable type definer for Fief Squad system.
    /// Ensures proper serialization of settlement and roster lists.
    /// </summary>
    public class FiefSaveDefiner : SaveableTypeDefiner
    {
        public FiefSaveDefiner() : base(20251116) { }

        protected override void DefineClassTypes() 
        {
            base.AddClassDefinition(typeof(FiefTroopDetachment), 1);
            base.AddClassDefinition(typeof(FiefPartyData), 2);
            base.AddClassDefinition(typeof(FiefWageExemption), 3);
            base.AddClassDefinition(typeof(FiefWageExemptionManager), 4);
            base.AddClassDefinition(
                typeof(SettlementManpowerProductionData),
                5);
            base.AddClassDefinition(typeof(FiefServiceBatch), 6);
            base.AddClassDefinition(typeof(FiefReturnBatch), 7);
            base.AddClassDefinition(typeof(ReinforcementMission), 8);
            base.AddClassDefinition(typeof(ReinforcementPartyComponent), 9);
            base.AddClassDefinition(typeof(PartySettlementBindingRecord), 10);
            base.AddClassDefinition(typeof(SettlementProfessionalPreferenceRecord), 11);
            base.AddClassDefinition(typeof(VillageFiefData), 12);
            base.AddClassDefinition(typeof(SettlementFiefPreferenceRecord), 13);
        }

        protected override void DefineContainerDefinitions()
        {
            base.ConstructContainerDefinition(typeof(Dictionary<CharacterObject, int>));
            base.ConstructContainerDefinition(typeof(List<FiefTroopDetachment>));
            base.ConstructContainerDefinition(typeof(List<FiefServiceBatch>));
            base.ConstructContainerDefinition(typeof(List<FiefReturnBatch>));
            base.ConstructContainerDefinition(typeof(Dictionary<Settlement, FiefPartyData>));
            base.ConstructContainerDefinition(typeof(Dictionary<Settlement, VillageFiefData>));
            base.ConstructContainerDefinition(typeof(Dictionary<Settlement, int>));
            base.ConstructContainerDefinition(typeof(Dictionary<Settlement, Settlement>));
            base.ConstructContainerDefinition(
                typeof(Dictionary<Settlement, SettlementManpowerProductionData>));

            base.ConstructContainerDefinition(typeof(List<FiefWageExemption>));
            base.ConstructContainerDefinition(typeof(Dictionary<String, List<FiefWageExemption>>));
            base.ConstructContainerDefinition(typeof(List<ReinforcementMission>));
            base.ConstructContainerDefinition(
                typeof(Dictionary<string, PartySettlementBindingRecord>));
            base.ConstructContainerDefinition(
                typeof(Dictionary<string, SettlementProfessionalPreferenceRecord>));
            base.ConstructContainerDefinition(
                typeof(Dictionary<string, SettlementFiefPreferenceRecord>));
            base.ConstructContainerDefinition(typeof(Dictionary<string, int>));
            base.ConstructContainerDefinition(typeof(Dictionary<string, bool>));
        }
    }

    /// <summary>
    /// Campaign behavior that manages fief squads across all player-owned settlements.
    /// Handles initialization, daily updates, saving/loading, and public APIs for recruitment/disbanding.
    /// </summary>
    public class FiefPartyManager : CampaignBehaviorBase
    {
        [SaveableField(1)]
        private Dictionary<Settlement, FiefPartyData> _fiefDataMap = new Dictionary<Settlement, FiefPartyData>();

        private readonly Dictionary<MobileParty, List<ServingDetachmentRef>>
            _servingDetachmentIndex = new Dictionary<MobileParty, List<ServingDetachmentRef>>();
        private readonly HashSet<MobileParty> _blockedServiceParties =
            new HashSet<MobileParty>();
        private readonly HashSet<Settlement> _runtimeReadinessFailuresLogged =
            new HashSet<Settlement>();

        public bool IsSessionReady { get; private set; }

        private FiefServiceLedger ServiceLedger =>
            new FiefServiceLedger(
                _servingDetachmentIndex, _blockedServiceParties);

        public override void RegisterEvents()
        {
            CampaignEvents.WeeklyTickEvent.AddNonSerializedListener(this, OnWeeklyTick);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.AfterSiegeCompletedEvent.AddNonSerializedListener(this, new Action<Settlement, MobileParty, bool, MapEvent.BattleTypes>(this.OnAfterSiegeCompleted));
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, new Action<Settlement, bool, Hero, Hero, Hero, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail>(this.OnSettlementOwnerChanged));
            CampaignEvents.OnPartyRemovedEvent.AddNonSerializedListener(this, OnPartyRemoved);
            CampaignEvents.MobilePartyCreated.AddNonSerializedListener(
                this, OnMobilePartyCreated);
            CampaignEvents.MapEventEnded.AddNonSerializedListener(
                this, OnMapEventEnded);
        }

        public override void SyncData(IDataStore dataStore)
        {
            dataStore.SyncData<Dictionary<Settlement, FiefPartyData>>("_fiefDataMap", ref this._fiefDataMap);

            if (_fiefDataMap == null)
            {
                _fiefDataMap = new Dictionary<Settlement, FiefPartyData>();
            }
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            DiagnosticState.Reset();
            SettlementCycleDiagnostics.Reset();
            IsSessionReady = false;
            _runtimeReadinessFailuresLogged.Clear();
            FiefPartyTemplateManager.Instance.InitAllEnableTroops();
            InitializeFiefData();
            ClearRetiredPlacementRecoveryFlags();
            RemoveInvalidPersistentFeudalTroops();
            if (CampaignState.IsNewGame)
                InitializeNewGameFiefTroops();
            RebuildServingDetachmentIndex();
            DetachForeignFiefServiceAfterCapture();
            PrepareLegacyMobilizationRecovery();
            foreach (MobileParty party in _servingDetachmentIndex.Keys.ToList())
                ReconcilePartyFiefTroops(party);
            ReconcileMobilization();
            if (SettlementPopulationServiceRegistry.Current == null)
            {
                ModLogger.FileError(
                    "Population integration unavailable at session launch; " +
                    "population-backed recruitment and mobilization are " +
                    "disabled. reason=PopulationServiceUnavailable.");
            }
            IsSessionReady = true;
            foreach (FiefPartyData data in _fiefDataMap.Values.Where(item =>
                item?.IsRuntimeReady == true &&
                PlayerFiefDiagnostics.ShouldTracePlayerOwnedFief(
                    item.GetSettlement())))
            {
                int readyTroops = 0;
                foreach (VillageFiefData village in data.OrderedVillages()
                    .Where(item => item.ReturnBatches?.Count > 0))
                    readyTroops += data.ProcessVillageCooling(village, false,
                        "SessionLaunch");
                data.ShowReadyNotification(readyTroops);
            }
            /* Readiness is represented by the initialization summary, not a duplicate count. */
        }

        private void ClearRetiredPlacementRecoveryFlags()
        {
            foreach (FiefPartyData fief in _fiefDataMap.Values)
            foreach (VillageFiefData village in fief?.Villages?.Values ??
                Enumerable.Empty<VillageFiefData>())
            {
                if (!village.RecoveryRequired ||
                    village.RecoveryReason != "PlacementRollbackUnverified" &&
                    village.RecoveryReason != "CoolingRollbackUnverified")
                    continue;

                string previousReason = village.RecoveryReason;
                string previousOperation = village.RecoveryOperationId;
                int coolingTroops = village.ReturnBatches?.Sum(batch =>
                    batch?.GetTotalCount() ?? 0) ?? 0;
                string waits = string.Join(",", village.ReturnBatches?
                    .Where(batch => batch != null)
                    .Select(batch => batch.WaitWeeks.ToString()) ??
                    Enumerable.Empty<string>());
                bool trace = PlayerFiefDiagnostics.ShouldTracePlayerOwnedFief(
                    fief.GetSettlement(), village.VillageSettlement);
                village.CompleteRecovery(false);
                if (trace)
                    ModLogger.FileWarn(string.Format(
                        "[PlayerFiefRecoveryMigration] fief={0} fiefId={1} " +
                        "village={2} villageId={3} previousReason={4} " +
                        "previousOperation={5} coolingBatches={6} " +
                        "coolingTroops={7} waitWeeks={8} result=RetiredFlagCleared; " +
                        "historical troop balance was not reconstructed.",
                        fief.GetSettlement()?.Name,
                        fief.GetSettlement()?.StringId,
                        village.VillageSettlement?.Name,
                        village.VillageSettlement?.StringId, previousReason,
                        previousOperation ?? "missing",
                        village.ReturnBatches?.Count ?? 0, coolingTroops,
                        string.IsNullOrEmpty(waits) ? "none" : waits));
            }
        }

        private void RemoveInvalidPersistentFeudalTroops()
        {
            int repairedVillages = 0;
            int servingRemoved = 0;
            int coolingRemoved = 0;
            foreach (FiefPartyData fief in _fiefDataMap.Values
                .Where(data => data?.IsRuntimeReady == true))
            {
                FiefPartyTemplate template = fief.GetFiefPartyTemplate();
                CulturalMilitaryDoctrine doctrine = MilitaryConfigManager
                    .Instance.RequireActiveConfig().GetDoctrine(
                        fief.GetSettlement());
                foreach (VillageFiefData village in fief.OrderedVillages())
                {
                    bool IsValid(CharacterObject troop) => troop != null &&
                        template?.IsEnableTroop(troop) == true &&
                        doctrine.TryGetFeudalSupplyCost(troop, out _);
                    List<(FiefServiceBatch Batch, CharacterObject Troop,
                        int Count)> invalidServing = village.ServiceBatches
                        .Where(batch => batch != null)
                        .SelectMany(batch => batch.Troops.Where(pair =>
                            pair.Key != null && pair.Value > 0 &&
                            !IsValid(pair.Key)).Select(pair =>
                                (batch, pair.Key, pair.Value))).ToList();
                    List<(FiefReturnBatch Batch, CharacterObject Troop,
                        int Count)> invalidCooling = village.ReturnBatches
                        .Where(batch => batch != null)
                        .SelectMany(batch => batch.Troops.Where(pair =>
                            pair.Key != null && pair.Value > 0 &&
                            !IsValid(pair.Key)).Select(pair =>
                                (batch, pair.Key, pair.Value))).ToList();
                    bool legacyInvalidRecovery = village.RecoveryRequired &&
                        (village.RecoveryReason == "InvalidFeudalTroopCost" ||
                         village.RecoveryReason ==
                            "InvalidFeudalTroopRepairBlocked" ||
                         village.RecoveryReason ==
                            "InvalidFeudalTroopRepairFailed");
                    if (invalidServing.Count == 0 &&
                        invalidCooling.Count == 0)
                    {
                        if (legacyInvalidRecovery)
                            village.CompleteRecovery();
                        continue;
                    }

                    int servingCount = invalidServing.Sum(item => item.Count);
                    foreach (var group in invalidServing.GroupBy(
                        item => item.Batch))
                    {
                        Dictionary<CharacterObject, int> after = group.Key
                            .Troops.ToDictionary(pair => pair.Key,
                                pair => pair.Value);
                        foreach (var item in group)
                        {
                            if (ModLogger.DetailedDiagnosticsEnabled) ModLogger.FileDebug(string.Format(
                                "Invalid feudal troop removed: source=Serving villageId={0} troopId={1} tier={2} count={3} batchId={4} servingPartyId={5} reasonCode=InvalidFeudalTroop.",
                                village.VillageSettlement?.StringId ??
                                "unknown", item.Troop.StringId,
                                item.Troop.Tier, item.Count,
                                item.Batch.BatchId ?? "none",
                                item.Batch.ServingParty?.StringId ?? "none"));
                            after.Remove(item.Troop);
                        }
                        group.Key.ReplaceTroops(after);
                        if (group.Key.IsEmpty())
                        {
                            village.ServiceBatches.Remove(group.Key);
                            UnregisterServingDetachment(group.Key.SourceFief,
                                village.VillageSettlement, group.Key);
                        }
                    }
                    foreach (var group in invalidCooling.GroupBy(
                        item => item.Batch))
                    {
                        Dictionary<CharacterObject, int> after = group.Key
                            .Troops.ToDictionary(pair => pair.Key,
                                pair => pair.Value);
                        foreach (var item in group)
                        {
                            ModLogger.Warn(string.Format(
                                "Invalid feudal troop removed: source=Cooling villageId={0} troopId={1} tier={2} count={3} waitWeeks={4} reasonCode=InvalidFeudalTroop.",
                                village.VillageSettlement?.StringId ??
                                "unknown", item.Troop.StringId,
                                item.Troop.Tier, item.Count,
                                item.Batch.WaitWeeks));
                            after.Remove(item.Troop);
                        }
                        group.Key.ReplaceTroops(after);
                        if (group.Key.GetTotalCount() <= 0)
                            village.ReturnBatches.Remove(group.Key);
                    }
                    int released = village.RemoveInvalidMobilization(
                        servingCount, true);
                    if (released != servingCount)
                        ModLogger.Warn(string.Format(
                            "Invalid feudal troop mobilization mismatch: villageId={0} requestedRelease={1} actualRelease={2} reasonCode=InvalidFeudalTroopMobilizationShortfall.",
                            village.VillageSettlement?.StringId ?? "unknown",
                            servingCount, released));
                    if (legacyInvalidRecovery)
                        village.CompleteRecovery();
                    repairedVillages++;
                    servingRemoved += servingCount;
                    coolingRemoved += invalidCooling.Sum(item => item.Count);
                }
            }
            if (repairedVillages > 0)
                ModLogger.FileWarn(string.Format(
                    "Invalid feudal troop cleanup completed: villages={0}, servingRemoved={1}, coolingRemoved={2}.",
                    repairedVillages, servingRemoved, coolingRemoved));
        }

        private void InitializeNewGameFiefTroops()
        {
            int produced = 0;
            int initialized = 0;
            foreach (FiefPartyData data in _fiefDataMap.Values
                .Where(data => data?.GetSettlement()?.IsFortification == true)
                .OrderBy(data => data.GetSettlement().StringId))
            {
                if (!data.IsRuntimeReady) continue;
                int added = data.InitializeFiefTroopsByTemplateWeights();
                if (added <= 0) continue;
                produced += added;
                initialized++;
            }
            TextObject message = GameTexts.FindText(
                "str_modifiedarmy_fief_new_game_initialized");
            message.SetTextVariable("FIEF_COUNT", initialized);
            message.SetTextVariable("TROOP_COUNT", produced);
            ModLogger.Info(message.ToString());
        }

        /// <summary>
        /// Initializes fief data for all player-owned villages, castles, and towns.
        /// Also restores saved squad compositions from loaded data.
        /// </summary>
        public void InitializeFiefData()
        {
            int expected = 0;
            int initialized = 0;
            int failed = 0;
            foreach (var settlement in Settlement.All)
            {
                //if (settlement.OwnerClan != Clan.PlayerClan) continue;
                if (!settlement.IsCastle && !settlement.IsTown) continue;
                expected++;
                FiefPartyData data;
                if (_fiefDataMap.TryGetValue(settlement, out data) && data != null)
                {
                    // Reuse the deserialized authoritative data container.
                }
                else
                {
                    data = new FiefPartyData(settlement);
                    _fiefDataMap[settlement] = data;
                }
                bool ready;
                try
                {
                    ready = data.InitialFeifPartyData();
                }
                catch (Exception exception)
                {
                    string reason = "InitializationException:" +
                        exception.GetType().Name;
                    data.MarkRuntimeInitializationFailed(reason);
                    failed++;
                    ModLogger.Error(string.Format(
                        "Fief runtime initialization failed: fief={0}, culture={1}, expectedTemplate={2}, reason={3}, exception={4}.",
                        settlement.StringId,
                        settlement.Culture?.StringId ?? "unknown",
                        data.ExpectedTemplateId,
                        reason,
                        exception));
                    continue;
                }
                if (ready)
                {
                    initialized++;
                    continue;
                }
                failed++;
                ModLogger.Error(string.Format(
                    "Fief runtime initialization failed: fief={0}, culture={1}, expectedTemplate={2}, reason={3}.",
                    settlement.StringId,
                    settlement.Culture?.StringId ?? "unknown",
                    data.ExpectedTemplateId,
                    data.RuntimeInitializationFailureReason ?? "unknown"));
            }
            TextObject msgComplete = GameTexts.FindText("str_modifiedarmy_fief_init_complete");
            msgComplete.SetTextVariable("COUNT", initialized);
            /* Initialization count is combined with the success/failure summary below. */
            var summary = new TextObject("{=MA_LogFiefInitialized}[Fief initialization] Registered templates={TEMPLATES}, expected={EXPECTED}, initialized={INITIALIZED}, failed={FAILED}.");
            summary.SetTextVariable("TEMPLATES", FiefPartyTemplateManager.Instance.RegisteredTemplateCount);
            summary.SetTextVariable("EXPECTED", expected);
            summary.SetTextVariable("INITIALIZED", initialized);
            summary.SetTextVariable("FAILED", failed);
            ModLogger.Info(summary.ToString());
        }

        private void OnWeeklyTick()
        {
            int updatedCount = 0;
            foreach (var pair in _fiefDataMap)
            {
                var data = pair.Value;
                if (data == null)
                {
                    continue;
                }

                data.WeeklyUpdate();
                try { SettlementCycleDiagnostics.Weekly(pair.Key, data); }
                catch (Exception exception) { ModLogger.FileError("Settlement weekly diagnostics failed: " + pair.Key.Name + " " + exception); }
                updatedCount++;
            }
            TextObject weekly = GameTexts.FindText(
                "str_modifiedarmy_fief_weekly_update");
            weekly.SetTextVariable("COUNT", updatedCount);
            /* Routine global weekly count duplicates per-fief summaries. */
        }

        private void OnDailyTick()
        {
            foreach (var data in _fiefDataMap.Values)
            {
                data?.DailyUpdate();
            }
            // Existing batches always reconcile first, even for parties which
            // cannot enroll. Bound AI lords can start with an empty ledger.
            foreach (MobileParty party in _servingDetachmentIndex.Keys
                .Union(MobileParty.AllLordParties).ToList())
            {
                bool tracked = _servingDetachmentIndex.ContainsKey(party);
                if (tracked) AdvanceServiceDays(party);
                var sources = GetDailyEnrollmentSources(party);
                if (!tracked && sources.Count == 0) continue;
                FiefReconciliationResult result = ReconcilePartyFiefTroops(
                    party, includeUnassigned: sources.Count > 0);
                if (result.PlacementSnapshotValid && !result.BlockedByRecovery &&
                    result.UnassignedTroops.Count > 0)
                    FiefTroopPlacementService.RegisterDailySurplus(
                        this, party, sources, result);
            }
            ReconcileMobilization();
        }

        /// <summary>
        /// Player enrollment follows existing sources only. AI enrollment
        /// requires a legal binding, irrespective of any past service.
        /// Recheck before committing because reconciliation can empty a batch.
        /// </summary>
        internal IReadOnlyList<Settlement> GetDailyEnrollmentSources(MobileParty party)
        {
            if (!IsSessionReady || party?.IsActive != true || party.IsGarrison || party.IsDisbanding ||
                party.MapEvent != null || IsServicePartyBlocked(party))
                return Array.Empty<Settlement>();
            if (party.IsMainParty)
                return GetServingDetachments(party)
                    .Where(item => item.SourceFief != null &&
                        item.Detachment?.IsEmpty() == false)
                    .Select(item => item.SourceFief).Distinct()
                    .OrderBy(source => source.StringId, StringComparer.Ordinal)
                    .ToList();
            if (!RecruitmentTroopEligibilityPolicy.IsRegularAiLordParty(party))
                return Array.Empty<Settlement>();
            return Campaign.Current?.GetCampaignBehavior<PartySettlementBindingBehavior>()?
                .GetBoundSettlements(party) ?? Array.Empty<Settlement>();
        }

        private void PrepareLegacyMobilizationRecovery()
        {
            foreach (FiefPartyData fief in _fiefDataMap.Values)
            foreach (VillageFiefData village in fief?.Villages?.Values ??
                Enumerable.Empty<VillageFiefData>())
            {
                if (!village.RecoveryRequired ||
                    village.RecoveryReason != "InvariantMismatch") continue;
                if (village.TryGetRawServingCount(out int serving,
                        out string reason) &&
                    village.MobilizedHearth == serving)
                {
                    village.CompleteRecovery();
                    ModLogger.FileInfo(string.Format(
                        "Legacy mobilization recovery reopened: village={0}, " +
                        "villageId={1}, mobilized={2}, rawServing={3}, " +
                        "reason=LegacyInvariantMatchedRawLedger.",
                        village.VillageSettlement?.Name,
                        village.VillageSettlement?.StringId,
                        village.MobilizedHearth, serving));
                }
                else if (reason != null)
                    ModLogger.FileError(string.Format(
                        "Legacy mobilization recovery remains frozen: " +
                        "village={0}, villageId={1}, mobilized={2}, reason={3}.",
                        village.VillageSettlement?.Name,
                        village.VillageSettlement?.StringId,
                        village.MobilizedHearth, reason));
            }
        }

        private void ReconcileMobilization()
        {
            foreach (FiefPartyData fief in _fiefDataMap.Values)
            foreach (VillageFiefData village in fief?.Villages?.Values ??
                Enumerable.Empty<VillageFiefData>())
            {
                if (!village.TryGetRawServingCount(out int serving,
                        out string reason))
                {
                    village.RequireRecovery(reason ??
                        "InvalidServiceBatchStructure");
                    continue;
                }
                bool legacyCountRecovery = village.RecoveryRequired &&
                    (village.RecoveryReason == "InvariantMismatch" ||
                     village.RecoveryReason == "MobilizationMismatch");
                if (village.RecoveryRequired && !legacyCountRecovery)
                    continue;
                if (village.MobilizedHearth > serving)
                {
                    int before = village.MobilizedHearth;
                    int excess = before - serving;
                    int released = village.RemoveInvalidMobilization(
                        excess, false);
                    if (released != excess)
                    {
                        village.RequireRecovery(
                            "MobilizationMarkerReleaseFailed");
                        continue;
                    }
                    ModLogger.FileInfo(string.Format(
                        "Excess mobilization marker reconciled: village={0}, " +
                        "villageId={1}, before={2}, rawServing={3}, " +
                        "released={4}, after={5}, hearthRestored=false.",
                        village.VillageSettlement?.Name,
                        village.VillageSettlement?.StringId, before,
                        serving, released, village.MobilizedHearth));
                }
                else if (village.MobilizedHearth < serving)
                {
                    village.RequireRecovery(
                        "UnverifiedMobilizationDeficit");
                    ModLogger.FileError(string.Format(
                        "Fief mobilization deficit requires intervention: " +
                        "village={0}, villageId={1}, mobilized={2}, " +
                        "rawServing={3}, deficit={4}; soldiers retained.",
                        village.VillageSettlement?.Name,
                        village.VillageSettlement?.StringId,
                        village.MobilizedHearth, serving,
                        serving - village.MobilizedHearth));
                }
                else if (village.RecoveryRequired &&
                    (village.RecoveryReason == "InvariantMismatch" ||
                     village.RecoveryReason == "MobilizationMismatch"))
                {
                    village.CompleteRecovery();
                }
            }
        }

        internal bool ValidateVillageFiefState(Settlement settlement,
            out string reason)
        {
            reason = null;
            VillageFiefData village = GetVillageFiefData(settlement);
            Settlement sourceFief = settlement?.Village?.Bound;
            if (village == null || sourceFief == null ||
                village.VillageSettlement != settlement ||
                GetFiefData(sourceFief)?.IsCurrentVillage(settlement) != true)
            {
                reason = "InvalidVillageBinding";
                return false;
            }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (FiefPartyData fief in _fiefDataMap.Values)
            foreach (VillageFiefData owner in fief?.Villages?.Values ??
                Enumerable.Empty<VillageFiefData>())
            foreach (FiefServiceBatch batch in owner?.ServiceBatches ??
                Enumerable.Empty<FiefServiceBatch>())
            {
                if (batch == null || string.IsNullOrEmpty(batch.BatchId) ||
                    !ids.Add(batch.BatchId))
                {
                    reason = "DuplicateOrMissingBatchId";
                    return false;
                }
                if (owner == village && (batch.SourceFief != sourceFief ||
                    batch.SourceVillage != settlement || batch.IsEmpty()))
                {
                    reason = "InvalidBatchSource";
                    return false;
                }
            }
            foreach (FiefServiceBatch batch in village.ServiceBatches)
            {
                batch.ResolveServingParty();
                if (batch.ServingParty == null ||
                    batch.GetTotalCount() <= 0)
                {
                    reason = "MissingServingParty";
                    return false;
                }
                foreach (ServingDetachmentRef shared in
                    GetServingDetachments(batch.ServingParty))
                {
                    VillageFiefData sharedVillage = GetVillageFiefData(
                        shared.SourceVillage);
                    if (sharedVillage != village &&
                        sharedVillage?.RecoveryRequired == true)
                    {
                        reason = "SharedPartyRecoveryRequired";
                        return false;
                    }
                }
            }
            if (!village.TryGetRawServingCount(out int rawServing,
                    out reason) || village.MobilizedHearth != rawServing)
            {
                reason ??= "MobilizationMismatch";
                return false;
            }
            return true;
        }

        internal bool TryCompleteVillageRecovery(Settlement settlement,
            string expectedOperationId, out string reason)
        {
            VillageFiefData village = GetVillageFiefData(settlement);
            if (village == null || !village.RecoveryRequired)
            {
                reason = "RecoveryNotRequired";
                return false;
            }
            if (!string.IsNullOrEmpty(village.RecoveryOperationId) &&
                !string.Equals(village.RecoveryOperationId,
                    expectedOperationId, StringComparison.Ordinal))
            {
                reason = "RecoveryEvidenceMismatch";
                return false;
            }
            RebuildServingDetachmentIndex();
            if (!ValidateVillageFiefState(settlement, out reason))
                return false;
            village.CompleteRecovery();
            RebuildServingDetachmentIndex();
            ModLogger.Info(string.Format(
                "Fief village recovery completed: village={0}, operation={1}.",
                settlement.StringId, expectedOperationId ?? "none"));
            return true;
        }

        public int GetMobilizedHearth(Village village)
        {
            return GetVillageFiefData(village?.Settlement)?.MobilizedHearth ?? 0;
        }

        public IReadOnlyList<MobileParty> GetServingPartiesForFief(
            Settlement sourceFief)
        {
            if (sourceFief?.IsFortification != true) return
                Array.Empty<MobileParty>();
            return _servingDetachmentIndex
                .Where(pair => pair.Key?.IsLordParty == true &&
                    pair.Value.Any(item =>
                    item.SourceFief == sourceFief))
                .Select(pair => pair.Key)
                .Distinct()
                .OrderBy(party => party.StringId, StringComparer.Ordinal)
                .ToList();
        }

        public int GetOccupiedSupplyHearth(Settlement settlement)
        {
            FiefPartyData fief = GetFiefData(settlement?.IsVillage == true
                ? settlement.Village?.Bound : settlement);
            if (fief == null) return 0;
            return settlement.IsVillage
                ? fief.GetVillageData(settlement)?.GetOccupiedSupplyHearth(
                    fief.GetFiefPartyTemplate(),
                    MilitaryConfigManager.Instance.RequireActiveConfig()
                        .GetDoctrine(settlement.Village.Bound)) ?? 0
                : fief.GetTotalOccupiedSupplyHearth();
        }

        public int GetFreeSupplyHearth(Settlement settlement)
        {
            FiefPartyData fief = GetFiefData(settlement?.IsVillage == true
                ? settlement.Village?.Bound : settlement);
            if (fief == null) return 0;
            return settlement.IsVillage
                ? fief.GetVillageData(settlement)?.GetFreeSupplyHearth(
                    fief.GetFiefPartyTemplate(),
                    MilitaryConfigManager.Instance.RequireActiveConfig()
                        .GetDoctrine(settlement.Village.Bound)) ?? 0
                : fief.GetTotalFreeSupplyHearth();
        }

        public int GetEffectiveSupplyHearth(Settlement settlement)
        {
            FiefPartyData fief = GetFiefData(settlement?.IsVillage == true
                ? settlement.Village?.Bound : settlement);
            if (fief == null) return 0;
            return settlement.IsVillage
                ? fief.GetVillageData(settlement)?
                    .GetEffectiveSupplyHearth() ?? 0
                : fief.GetTotalEffectiveSupplyHearth();
        }

        public int GetSupplyDeficitHearth(Settlement settlement)
        {
            FiefPartyData fief = GetFiefData(settlement?.IsVillage == true
                ? settlement.Village?.Bound : settlement);
            if (fief == null) return 0;
            return settlement.IsVillage
                ? fief.GetVillageData(settlement)?.GetSupplyDeficitHearth(
                    fief.GetFiefPartyTemplate(),
                    MilitaryConfigManager.Instance.RequireActiveConfig()
                        .GetDoctrine(settlement.Village.Bound)) ?? 0
                : fief.GetTotalSupplyDeficitHearth();
        }

        public int GetActualVillageHearth(Settlement settlement)
        {
            if (settlement == null) return 0;
            if (settlement.IsVillage)
                return Math.Max(0, (int)Math.Floor(
                    settlement.Village?.Hearth ?? 0f));
            return settlement.BoundVillages.Where(village =>
                    village?.Settlement != null)
                .Sum(village => Math.Max(0,
                    (int)Math.Floor(village.Hearth)));
        }

        /// <summary>Preserves the legacy aggregate relief query for existing consumers.</summary>
        public float GetFeudalTaxReliefAmount(Settlement fief)
        {
            float wageRatio = MilitaryConfigManager.Instance
                .RequireActiveConfig().HearthEconomy
                .FeudalTaxReliefWageRatio;
            if (fief?.IsFortification != true || wageRatio == 0f)
                return 0f;
            FiefPartyData data = GetFiefData(fief);
            return Math.Max(0f,
                data?.CalculateFeudalTaxReliefAmount(wageRatio) ?? 0f);
        }

        /// <summary>Returns unrounded relief for a legally bound, same-owner village from its current fief only.</summary>
        public double GetVillageFeudalTaxReliefAmount(Settlement villageSettlement)
        {
            Settlement bound = villageSettlement?.Village?.Bound;
            if (villageSettlement?.IsVillage != true || bound?.IsFortification != true ||
                bound.OwnerClan == null || villageSettlement.OwnerClan != bound.OwnerClan)
                return 0d;
            float ratio = MilitaryConfigManager.Instance.GetActiveConfig()?
                .HearthEconomy.FeudalTaxReliefWageRatio ?? 0f;
            if (float.IsNaN(ratio) || float.IsInfinity(ratio) || ratio <= 0f) return 0d;
            FiefPartyData data = GetFiefData(bound);
            if (data == null) return 0d;
            double relief = data.CalculateVillageFeudalTaxReliefAmount(villageSettlement, ratio);
            return double.IsNaN(relief) || double.IsInfinity(relief) || relief < 0d ? 0d : relief;
        }

        public bool TryConvertFiefTroops(Settlement fief,
            Settlement sourceVillage, CharacterObject sourceTroop, int count,
            FiefConversionDirection direction, out int converted,
            out string reason) => FiefTroopConversionService.TryConvert(
                this, fief, sourceVillage, sourceTroop, count, direction,
                out converted, out reason);

        public FiefTroopSnapshot QueryFeudalTroops(Settlement settlement,
            FiefTroopState states = FiefTroopState.All,
            bool excludeRecovery = false)
        {
            Settlement fiefSettlement = settlement?.IsVillage == true
                ? settlement.Village?.Bound : settlement;
            FiefPartyData data = GetFiefData(fiefSettlement);
            return data == null
                ? new FiefTroopSnapshot(states,
                    new Dictionary<CharacterObject, FiefTroopCount>())
                : data.QueryFeudalTroops(
                    settlement?.IsVillage == true ? settlement : null,
                    states, excludeRecovery);
        }

        /// <summary>
        /// Reserves rural production capacity before any troop roster is changed.
        /// The deduction is distributed evenly while preserving the recruitment floor.
        /// </summary>
        internal bool TryMobilizeVillage(Settlement village, int count)
        {
            return GetVillageFiefData(village)?.TryMobilize(count) == true;
        }

        public bool TryConsumeProfessionalHearth(Settlement source,
            CharacterObject troop, int count)
        {
            return TryConsumeProfessionalHearth(
                source, troop, count, out string _);
        }

        internal bool TryConsumeProfessionalHearth(
            Settlement source,
            CharacterObject troop,
            int count,
            out string operationId)
        {
            operationId = null;
            if (source == null || troop == null || count <= 0) return false;
            float hearthCostPerTroop;
            try
            {
                hearthCostPerTroop = MilitaryConfigManager.Instance
                    .RequireActiveConfig().HearthEconomy
                    .GetProfessionalHearthCost(troop);
            }
            catch (Exception exception)
            {
                ModLogger.Error(string.Format(
                    "Professional Hearth cost rejected: source={0}, troop={1}, tier={2}, count={3}, reason={4}.",
                    source.StringId, troop.StringId, troop.Tier, count,
                    exception.Message));
                return false;
            }
            ISettlementPopulationService population = SettlementPopulationServiceRegistry.Current;
            if (population == null)
            {
                ModLogger.Warn(string.Format(
                    "Professional population transaction rejected: " +
                    "settlement={0}, id={1}, troop={2}, count={3}, " +
                    "reason=PopulationServiceUnavailable.",
                    source.Name,
                    source.StringId,
                    troop.Name,
                    count));
                return false;
            }
            operationId = "professional:" + Guid.NewGuid().ToString("N");
            PopulationTransactionResult result = population
                .TryRecruitProfessional(source, troop, count, operationId);
            if (result?.IsCommitted != true)
            {
                if (source.OwnerClan == Clan.PlayerClan)
                    ModLogger.FileWarn(string.Format(
                        "Professional population transaction rejected: " +
                        "settlement={0}, id={1}, troop={2}, count={3}, " +
                        "hearth={4:F2}, hearthConsumed={5:F2}, hearthCostPerTroop={6:F2}, " +
                        "reason={7}.",
                        source.Name,
                        source.StringId,
                        troop.Name,
                        count,
                        result?.HearthBefore ?? 0f,
                        result?.HearthConsumed ?? 0f,
                        hearthCostPerTroop,
                        result?.ReasonCode ?? "Unknown"));
                operationId = null;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Releases an exact amount of mobilized capacity. Returning soldiers restore
        /// hearth; expired, captured, or reconciled records only release the marker.
        /// </summary>
        internal int ReleaseVillageFiefService(Settlement village, int count,
            bool restoreHearth)
        {
            return GetVillageFiefData(village)?
                .TryReleaseMobilization(count, restoreHearth) == true ? count : 0;
        }

        /// <summary>
        /// Counts only mobilization backed by concrete village Hearth markers.
        /// Legacy untracked deficits are deliberately excluded because they
        /// cannot safely restore Hearth during a normal return.
        /// </summary>
        internal int GetTrackedMobilizationCount(Settlement village)
        {
            return GetVillageFiefData(village)?.MobilizedHearth ?? 0;
        }

        /// <summary>
        /// Releases exactly <paramref name="count"/> tracked Hearth markers
        /// and restores the corresponding village Hearth. The per-village
        /// result is a rollback token for the surrounding return transaction.
        /// No state changes are made when the tracked balance is insufficient.
        /// </summary>
        internal bool TryReleaseMobilizationExact(
            Settlement village,
            int count,
            out Dictionary<Settlement, int> releasedByVillage)
        {
            releasedByVillage = new Dictionary<Settlement, int>();
            VillageFiefData data = GetVillageFiefData(village);
            if (data?.TryReleaseMobilization(count, true) != true) return false;
            releasedByVillage[village] = count;
            return true;
        }

        public void RebuildServingDetachmentIndex()
        {
            ServiceLedger.Rebuild(_fiefDataMap);
        }

        /// <summary>
        /// Converts troops still carried by a former owner's party into ordinary
        /// paid party troops. The saved service ledger and mobilization marker
        /// are reduced together; the party roster and consumed village Hearth
        /// are not restored. Also repairs saves made after an earlier capture.
        /// </summary>
        private void DetachForeignFiefServiceAfterCapture(
            Settlement sourceFief = null)
        {
            foreach (FiefPartyData fief in _fiefDataMap.Values.Where(item =>
                item?.GetSettlement()?.IsFortification == true &&
                (sourceFief == null || item.GetSettlement() == sourceFief)))
            {
                Settlement settlement = fief.GetSettlement();
                Clan owner = settlement.OwnerClan;
                if (owner == null) continue;
                int detached = 0;
                foreach (VillageFiefData village in fief.OrderedVillages())
                {
                    if (village?.ServiceBatches == null) continue;
                    List<FiefServiceBatch> foreign = village.ServiceBatches
                        .Where(batch =>
                        {
                            batch?.ResolveServingParty();
                            return batch?.ServingParty?.ActualClan != null &&
                                batch.ServingParty.ActualClan != owner;
                        }).ToList();
                    if (foreign.Count == 0) continue;
                    int count;
                    try
                    {
                        if (foreign.Any(batch => batch.Troops == null ||
                            batch.Troops.Count == 0 || batch.Troops.Any(pair =>
                                pair.Key == null || pair.Value <= 0)))
                            throw new InvalidOperationException("InvalidServiceBatch");
                        count = checked(foreign.Sum(batch =>
                            batch.Troops.Values.Sum()));
                        if (!village.TryGetRawServingCount(out int rawServing,
                                out string reason) ||
                            village.MobilizedHearth != rawServing ||
                            rawServing < count)
                            throw new InvalidOperationException(
                                reason ?? "MobilizationMismatch");
                    }
                    catch (Exception exception)
                    {
                        LogCapturedServiceChange(settlement, village,
                            0, 0, "Skipped:" + exception.GetType().Name +
                                ":" + exception.Message, true);
                        continue;
                    }
                    // Commit the marker first. If it cannot be released, keep
                    // every service batch so wages and supply remain accounted.
                    if (!village.TryReleaseMobilization(count, false))
                    {
                        LogCapturedServiceChange(settlement, village,
                            0, 0, "MarkerReleaseFailed", true);
                        continue;
                    }
                    foreach (FiefServiceBatch batch in foreign)
                    {
                        village.ServiceBatches.Remove(batch);
                        UnregisterServingDetachment(settlement,
                            village.VillageSettlement, batch);
                    }
                    detached += count;
                    LogCapturedServiceChange(settlement, village,
                        count, count, "ConvertedToPaidTroops", false);
                }
                if (detached > 0) fief.RefreshManpowerCounters();
            }
        }

        private static void LogCapturedServiceChange(Settlement fief,
            VillageFiefData village, int troops, int markers,
            string result, bool rejected)
        {
            if (!RecruitmentLogFilter.ShouldLog(fief?.OwnerClan)) return;
            try
            {
                TextObject message = GameTexts.FindText(rejected
                    ? "str_modifiedarmy_captured_service_skipped"
                    : "str_modifiedarmy_captured_service_detached");
                message.SetTextVariable("FIEF_NAME", fief.Name);
                message.SetTextVariable("VILLAGE_NAME",
                    village.VillageSettlement?.Name);
                message.SetTextVariable("TROOPS", troops);
                message.SetTextVariable("MARKERS", markers);
                message.SetTextVariable("RESULT", result);
                if (rejected) ModLogger.FileWarn(message.ToString());
                else ModLogger.FileInfo(message.ToString());
            }
            catch (Exception)
            {
                // Diagnostics must not interrupt later villages after a commit.
            }
        }

        public void RegisterServingDetachment(
            Settlement source,
            Settlement sourceVillage,
            FiefServiceBatch batch)
        {
            ServiceLedger.Register(source, sourceVillage, batch);
        }

        public void UnregisterServingDetachment(
            Settlement source,
            Settlement sourceVillage,
            FiefServiceBatch batch)
        {
            ServiceLedger.Unregister(source, sourceVillage, batch);
        }

        internal bool IsServingDetachmentRegistered(
            Settlement source,
            Settlement sourceVillage,
            FiefServiceBatch batch) =>
            ServiceLedger.Contains(source, sourceVillage, batch);

        internal List<ServingDetachmentRef> GetServingDetachments(MobileParty party)
        {
            return ServiceLedger.Get(party);
        }

        internal bool IsServicePartyBlocked(MobileParty party) =>
            party != null && _blockedServiceParties.Contains(party);

        public void AdvanceServiceDays(MobileParty party)
        {
            var expiring = new List<(Settlement SourceFief, int Troops,
                int RemainingDays)>();
            foreach (ServingDetachmentRef item in GetServingDetachments(party))
            {
                FiefServiceBatch batch = item.Detachment;
                int remainingBefore = batch.FreeWageDays - batch.ServiceDays;
                item.Detachment.AdvanceToCurrentDay();
                int remainingAfter = batch.FreeWageDays - batch.ServiceDays;
                if (remainingBefore > 7 && remainingAfter > 0 &&
                    remainingAfter <= 7 &&
                    PlayerFiefDiagnostics.ShouldTracePlayerOwnedFief(
                        item.SourceFief, item.SourceVillage))
                    expiring.Add((item.SourceFief,
                        batch.GetTotalCount(), remainingAfter));
            }

            foreach (var group in expiring.GroupBy(item => item.SourceFief))
            {
                Settlement sourceFief = group.Key;
                int troopCount = group.Sum(item => item.Troops);
                int remainingDays = group.Min(item => item.RemainingDays);
                TextObject message = new TextObject(
                    "{=ModifiedArmy_FiefServiceEndingSoon}" +
                    "{COUNT} feudal troops from {SETTLEMENT_NAME} serving " +
                    "in {PARTY_NAME} have {DAYS} days remaining.");
                message.SetTextVariable("COUNT", troopCount);
                message.SetTextVariable("SETTLEMENT_NAME", sourceFief.Name);
                message.SetTextVariable("PARTY_NAME",
                    PartyLogFormatter.GetDisplayName(party));
                message.SetTextVariable("DAYS", remainingDays);
                MBInformationManager.AddQuickInformation(message, extraTimeInMs: 10000);
                ModLogger.FileInfo(string.Format(
                    "Player fief service ending soon: fief={0}, fiefId={1}, " +
                    "party={2}, partyId={3}, troops={4}, remainingDays={5}.",
                    sourceFief.Name, sourceFief.StringId,
                    PartyLogFormatter.GetDisplayName(party), party?.StringId,
                    troopCount, remainingDays));
            }
        }

        public FiefReconciliationResult ReconcilePartyFiefTroops(
            MobileParty party, bool includeUnassigned = false)
        {
            return FiefServiceReconciler.Reconcile(
                this, party, includeUnassigned);
        }

        /// <summary>
        /// Attempts a controlled partial return from one identified service
        /// batch to its real source fief. The party is reconciled first, so
        /// upgraded troops and confirmed battle losses are reflected before
        /// the requested limit is evaluated.
        /// </summary>
        /// <param name="servingParty">Party currently carrying the batch.</param>
        /// <param name="sourceFief">Authoritative source recorded for it.</param>
        /// <param name="batchId">Stable ID of the batch to reduce.</param>
        /// <param name="maximumCount">Maximum soldiers allowed to return.</param>
        /// <returns>Actual committed result; rejected calls have no return side effects.</returns>
        public FiefReturnResult TryReturnFiefTroops(
            MobileParty servingParty,
            Settlement sourceFief,
            string batchId,
            int maximumCount)
        {
            return FiefReturnService.TryReturn(
                this, servingParty, servingParty?.CurrentSettlement,
                sourceFief, batchId, maximumCount,
                PartyExchangePurpose.NaturalVisit);
        }

        internal FiefReturnResult TryReturnFiefTroops(
            MobileParty servingParty,
            Settlement interactionSettlement,
            Settlement sourceFief,
            string batchId,
            int maximumCount,
            PartyExchangePurpose purpose = PartyExchangePurpose.NaturalVisit,
            IReadOnlyDictionary<CharacterObject, int> requestedTroops = null)
        {
            return FiefReturnService.TryReturn(
                this, servingParty, interactionSettlement, sourceFief,
                batchId, maximumCount, purpose, requestedTroops);
        }

        /// <summary>
        /// Writes one auditable result for both successful and rejected return
        /// attempts without displaying a diagnostic UI message.
        /// </summary>
        internal static void LogFiefReturn(
            MobileParty party,
            FiefReturnResult result,
            int remainingBatch,
            int cooldownWeeks)
        {
            TextObject message = GameTexts.FindText(
                "str_modifiedarmy_fief_return_diagnostic");
            message.SetTextVariable("PARTY_NAME",
                PartyLogFormatter.GetDisplayName(party));
            message.SetTextVariable("SOURCE_NAME",
                result?.SourceFief?.Name ?? new TextObject(
                    "{=ModifiedArmy_CommonUnknown}Unknown"));
            message.SetTextVariable("BATCH_ID", result?.BatchId ?? "unknown");
            message.SetTextVariable("REQUESTED", result?.RequestedCount ?? 0);
            message.SetTextVariable("RETURNED",
                result?.ActualReturnedCount ?? 0);
            message.SetTextVariable("REMAINING", Math.Max(0, remainingBatch));
            message.SetTextVariable("RESTORED_HEARTH",
                result?.ActualRestoredHearth ?? 0);
            message.SetTextVariable("COOLDOWN_WEEKS",
                Math.Max(0, cooldownWeeks));
            message.SetTextVariable("RESULT",
                GetFiefReturnReasonText(result?.ReasonCode));
            ModLogger.Notice(message.ToString());
        }

        private static TextObject GetFiefReturnReasonText(string reasonCode)
        {
            string id;
            switch (reasonCode)
            {
                case "Completed": id = "ModifiedArmy_FiefReturnCompleted"; break;
                case "PartiallyCompleted": id = "ModifiedArmy_FiefReturnPartial"; break;
                case "InvalidRequest": id = "ModifiedArmy_FiefReturnInvalidRequest"; break;
                case "InvalidReturnLocation": id = "ModifiedArmy_FiefReturnInvalidLocation"; break;
                case "NoEligibleBatch": id = "ModifiedArmy_FiefReturnNoBatch"; break;
                case "RecoveryRequired": id = "ModifiedArmy_FiefReturnRecoveryRequired"; break;
                case "NoTrackedMobilization": id = "ModifiedArmy_FiefReturnNoMobilization"; break;
                case "StateChangedBeforeCommit": id = "ModifiedArmy_FiefReturnStateChanged"; break;
                default:
                    TextObject other = new TextObject(
                        "{=ModifiedArmy_FiefReturnOther}Other result ({REASON_CODE})");
                    other.SetTextVariable("REASON_CODE",
                        reasonCode ?? "unknown");
                    return other;
            }
            return new TextObject("{=" + id + "}" + reasonCode);
        }

        public void ReconcileServingPartiesForClan(Clan clan)
        {
            if (clan == null) return;
            foreach (MobileParty party in _servingDetachmentIndex.Keys
                .Where(p => p != null && p.ActualClan == clan).ToList())
            {
                AdvanceServiceDays(party);
                ReconcilePartyFiefTroops(party);
            }
        }

        public Dictionary<CharacterObject, int> GetExemptTroopCounts(MobileParty party)
        {
            Dictionary<CharacterObject, int> result = new();
            foreach (ServingDetachmentRef item in GetServingDetachments(party))
            {
                FiefServiceBatch batch = item.Detachment;
                if (batch.ServiceDays >= batch.FreeWageDays) continue;
                foreach (var troop in batch.Troops)
                {
                    if (troop.Key == null || troop.Value <= 0) continue;
                    result[troop.Key] = result.TryGetValue(troop.Key, out int old)
                        ? old + troop.Value
                        : troop.Value;
                }
            }
            return result;
        }

        /// <summary>
        /// Returns every currently serving fief troop by character type,
        /// regardless of whether its temporary wage exemption has expired.
        /// </summary>
        public Dictionary<CharacterObject, int> GetServingTroopCounts(
            MobileParty party)
        {
            Dictionary<CharacterObject, int> result = new();
            foreach (ServingDetachmentRef item in GetServingDetachments(party))
            {
                foreach (var troop in item.Detachment.Troops)
                {
                    if (troop.Key == null || troop.Value <= 0)
                    {
                        continue;
                    }
                    result[troop.Key] = result.TryGetValue(
                        troop.Key,
                        out int existing)
                            ? existing + troop.Value
                            : troop.Value;
                }
            }
            return result;
        }

        public bool CanTransferFiefService(
            MobileParty sourceParty,
            IReadOnlyDictionary<CharacterObject, int> transferredTroops,
            out string reason)
        {
            reason = null;
            if (sourceParty == null || transferredTroops == null)
            {
                reason = "InvalidTransferRequest";
                return false;
            }
            List<ServingDetachmentRef> refs = GetServingDetachments(sourceParty);
            foreach (ServingDetachmentRef item in refs)
            {
                VillageFiefData owner = GetVillageFiefData(item.SourceVillage);
                if (owner == null ||
                    item.Detachment == null || item.Detachment.IsEmpty() ||
                    item.Detachment.ServingParty != sourceParty ||
                    item.Detachment.SourceFief != item.SourceFief ||
                    item.Detachment.SourceVillage != item.SourceVillage ||
                    !owner.ServiceBatches.Contains(item.Detachment) ||
                    !owner.TryGetRawServingCount(out int serving, out _) ||
                    owner.MobilizedHearth != serving)
                {
                    reason = "InvalidServiceIdentity";
                    return false;
                }
            }
            Dictionary<CharacterObject, int> available = GetServingTroopCounts(
                sourceParty);
            foreach (var pair in transferredTroops.Where(pair =>
                pair.Key != null && pair.Value > 0))
            {
                if (!available.TryGetValue(pair.Key, out int count) ||
                    count < pair.Value)
                {
                    reason = "InsufficientServiceIdentity";
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Follow confirmed roster moves. Field parties inherit the service
        /// identity. Soldiers entering a garrison become paid residents, so
        /// only the service marker is released, without a village Hearth credit.
        /// </summary>
        public bool TransferFiefService(
            MobileParty sourceParty,
            MobileParty targetParty,
            IReadOnlyDictionary<CharacterObject, int> transferredTroops)
        {
            string reason = targetParty == null ? "InvalidTarget" : null;
            if (reason != null || !CanTransferFiefService(sourceParty,
                transferredTroops, out reason))
            {
                ModLogger.Warn(string.Format(
                    "Fief service transfer rejected: source={0}, target={1}, reason={2}.",
                    sourceParty?.StringId ?? "unknown",
                    targetParty?.StringId ?? "unknown",
                    reason ?? "InvalidTarget"));
                return false;
            }
            bool discharge = targetParty.IsGarrison;
            if (!discharge)
            {
                foreach (Settlement sourceFief in GetServingDetachments(sourceParty)
                    .Select(item => item.SourceFief).Where(item => item != null)
                    .Distinct())
                {
                    FiefSourceAccessDecision access = Campaign.Current?
                        .GetCampaignBehavior<PartySettlementBindingBehavior>()?
                        .EvaluateFiefSourceAccess(sourceFief, targetParty);
                    if (access?.Allowed != true)
                    {
                        ModLogger.FileWarn(string.Format(
                            "Fief service transfer rejected by source binding: " +
                            "sourceFief={0}, sourceFiefId={1}, sourceParty={2}, " +
                            "sourcePartyId={3}, targetParty={4}, targetPartyId={5}, " +
                            "boundPartyId={6}, reason={7}.", sourceFief.Name,
                            sourceFief.StringId, sourceParty.Name,
                            sourceParty.StringId, targetParty.Name,
                            targetParty.StringId, access?.BoundPartyId ?? "none",
                            access?.ReasonCode ?? "SourceBindingUnavailable"));
                        return false;
                    }
                }
            }
            Dictionary<CharacterObject, int> remaining = transferredTroops
                .Where(p => p.Key != null && p.Value > 0)
                .ToDictionary(p => p.Key, p => p.Value);
            List<ServingDetachmentRef> sourceRefs = GetServingDetachments(
                sourceParty).OrderBy(p => p.Detachment.BatchId,
                    StringComparer.Ordinal).ToList();
            try
            {
                foreach (ServingDetachmentRef item in sourceRefs)
                {
                    VillageFiefData owner = GetVillageFiefData(
                        item.SourceVillage);
                    if (owner == null)
                        throw new InvalidOperationException(
                            "ServiceIdentityChanged");
                    Dictionary<CharacterObject, int> moved = new();
                    foreach (CharacterObject troop in item.Detachment.Troops
                        .Keys.ToList())
                    {
                        if (!remaining.TryGetValue(troop, out int wanted) ||
                            wanted <= 0) continue;
                        int count = Math.Min(wanted,
                            item.Detachment.Troops[troop]);
                        if (count <= 0) continue;
                        if (discharge && !owner.TryReleaseMobilization(count, false))
                            throw new InvalidOperationException("GarrisonDischargeMarkerMismatch");
                        item.Detachment.Troops[troop] -= count;
                        if (item.Detachment.Troops[troop] <= 0)
                            item.Detachment.Troops.Remove(troop);
                        remaining[troop] -= count;
                        if (!discharge) moved[troop] = count;
                    }
                    if (!discharge && moved.Count > 0)
                    {
                        FiefServiceBatch split = item.Detachment.SplitTo(
                            targetParty, moved);
                        owner.ServiceBatches.Add(split);
                        RegisterServingDetachment(item.SourceFief,
                            item.SourceVillage, split);
                    }
                    if (item.Detachment.IsEmpty())
                    {
                        owner.ServiceBatches.Remove(item.Detachment);
                        UnregisterServingDetachment(item.SourceFief,
                            item.SourceVillage, item.Detachment);
                    }
                    _fiefDataMap[item.SourceFief]
                        .RefreshManpowerCounters();
                }
                if (remaining.Any(pair => pair.Value > 0))
                    throw new InvalidOperationException(
                        "ServiceTransferCommitMismatch");
                return true;
            }
            catch (Exception exception)
            {
                RebuildServingDetachmentIndex();
                ModLogger.FileError(string.Format(
                    "Fief service transfer stopped after a committed step: " +
                    "source={0}, sourceId={1}, target={2}, targetId={3}, " +
                    "remaining={4}, reason={5}. Existing service records were kept.",
                    sourceParty.Name, sourceParty.StringId, targetParty.Name,
                    targetParty.StringId, remaining.Values.Sum(),
                    exception.GetType().Name));
                return remaining.All(pair => pair.Value <= 0);
            }
        }

        /// <summary>
        /// Finalizes every service identity still attached to a party that is
        /// about to be irreversibly destroyed. These soldiers are recorded as
        /// losses: mobilization markers are released without restoring Hearth.
        /// Normal returns must always use <see cref="TryReturnFiefTroops"/>.
        /// </summary>
        public int SettleRemainingFiefServiceAsLoss(MobileParty party)
        {
            if (party == null) return 0;
            int lostTotal = 0;
            foreach (ServingDetachmentRef item in GetServingDetachments(party)
                .ToList())
            {
                int lost = item.Detachment?.GetTotalCount() ?? 0;
                if (lost > 0)
                {
                    if (ReleaseVillageFiefService(
                        item.SourceVillage, lost, false) != lost)
                    {
                        GetVillageFiefData(item.SourceVillage)?
                            .RequireRecovery();
                        continue;
                    }
                    lostTotal += lost;
                }
                GetVillageFiefData(item.SourceVillage)?.ServiceBatches
                    .Remove(item.Detachment);
                GetFiefData(item.SourceFief)?.RefreshManpowerCounters();
                UnregisterServingDetachment(item.SourceFief,
                    item.SourceVillage, item.Detachment);
            }
            return lostTotal;
        }

        private void OnPartyRemoved(PartyBase partyBase)
        {
            MobileParty party = partyBase?.IsMobile == true
                ? partyBase.MobileParty
                : null;
            if (party == null) return;
            foreach (ServingDetachmentRef item in GetServingDetachments(party))
            {
                int lost = item.Detachment.GetTotalCount();
                if (lost > 0 && ReleaseVillageFiefService(
                    item.SourceVillage, lost, false) != lost)
                {
                    GetVillageFiefData(item.SourceVillage)?.RequireRecovery();
                    continue;
                }
                GetVillageFiefData(item.SourceVillage)?.ServiceBatches
                    .Remove(item.Detachment);
                GetFiefData(item.SourceFief)?.RefreshManpowerCounters();
                UnregisterServingDetachment(item.SourceFief,
                    item.SourceVillage, item.Detachment);
            }

            CleanupRemovedVillageMilitiaParty(party);
        }

        private void CleanupRemovedVillageMilitiaParty(MobileParty party)
        {
            MilitiaPartyComponent component = party?.PartyComponent as
                MilitiaPartyComponent;
            Settlement village = component?.Settlement;
            if (village?.IsVillage != true) return;

            FiefPartyData data = GetFiefData(village.Village?.Bound);
            if (data == null) return;
            int lostReadyTroops = data.GetVillageData(village)?
                .GetReadyFiefTroopCount(data.GetFiefPartyTemplate()) ?? 0;

            // The ready roster belongs to the native militia party and is
            // destroyed with it. Service, return and mobilized-hearth state
            // belong to VillageFiefData and must survive this lifecycle.
            data.RefreshManpowerCounters();
            if (village.OwnerClan == Clan.PlayerClan)
                ModLogger.Debug(string.Format(
                    "Village militia party removed: village={0}, lostReadyFiefTroops={1}; persistent service and return state preserved.",
                    village.StringId, lostReadyTroops));
        }

        private void OnMobilePartyCreated(MobileParty party)
        {
            MilitiaPartyComponent component = party?.PartyComponent as
                MilitiaPartyComponent;
            Settlement village = component?.Settlement;
            if (village?.IsVillage != true) return;

            FiefPartyData data = GetFiefData(village.Village?.Bound);
            if (data?.RepairVillageMilitiaBinding(village) != true) return;

            VillageFiefData villageData = data.GetVillageData(village);
            int readyTroops = data.ProcessVillageCooling(villageData, false,
                "MilitiaPartyCreated");
            data.ShowReadyNotification(readyTroops);

            // Recreated militia parties resume through the ordinary daily
            // production path. New-game bulk initialization is intentionally
            // not invoked here.
            if (village.OwnerClan == Clan.PlayerClan)
                ModLogger.Debug(string.Format(
                    "Village militia party recreated: village={0}; feudal troops will resume through daily replenishment.",
                    village.StringId));
        }

        private void OnMapEventEnded(MapEvent mapEvent)
        {
            if (mapEvent == null ||
                mapEvent.BattleState != BattleState.AttackerVictory &&
                mapEvent.BattleState != BattleState.DefenderVictory)
                return;

            // MapEventEnded is raised after battle casualties have been
            // committed, but before native end-of-event processing removes
            // parties. Snapshot participants because reconciliation can empty
            // batches and party removal may follow in the same finalization.
            List<MobileParty> parties = mapEvent.AttackerSide.Parties
                .Concat(mapEvent.DefenderSide.Parties)
                .Where(item => item?.Party?.IsMobile == true)
                .Select(item => item.Party.MobileParty)
                .Where(item => item != null &&
                    GetServingDetachments(item).Count > 0)
                .Distinct()
                .ToList();

            foreach (MobileParty party in parties)
            {
                List<ServingDetachmentRef> tracked =
                    GetServingDetachments(party).ToList();
                try
                {
                    FiefReconciliationResult result =
                        ReconcilePartyFiefTroops(party);
                    if (result.LostCount > 0 &&
                        RecruitmentLogFilter.ShouldLog(party))
                        ModLogger.Info(string.Format(
                            "Post-battle fief service reconciled: party={0}, matched={1}, lost={2}, reason={3}.",
                            party.StringId, result.MatchedCount,
                            result.LostCount,
                            result.ReasonCode ?? "unknown"));
                    else if (result.BlockedByRecovery &&
                        RecruitmentLogFilter.ShouldLog(party))
                        ModLogger.Warn(string.Format(
                            "Post-battle fief service reconciliation blocked: party={0}, reason={1}.",
                            party.StringId,
                            result.ReasonCode ?? "unknown"));
                }
                catch (Exception exception)
                {
                    foreach (ServingDetachmentRef item in tracked)
                        GetVillageFiefData(item.SourceVillage)?
                            .RequireRecovery(
                                "BattleReconciliationException");
                    ModLogger.Error(string.Format(
                        "Post-battle fief service reconciliation failed: party={0}, reason={1}, exception={2}.",
                        party.StringId, "BattleReconciliationException",
                        exception));
                }
            }
        }

        /// <summary>
        /// Retrieves fief data for a specific settlement.
        /// </summary>
        public FiefPartyData GetFiefData(Settlement settlement)
        {
            return _fiefDataMap.TryGetValue(settlement, out var data) ? data : null;
        }

        public bool TryGetReadyFiefData(Settlement settlement,
            out FiefPartyData data)
        {
            data = null;
            if (!IsSessionReady || settlement == null) return false;
            FiefPartyData candidate = GetFiefData(settlement);
            if (candidate?.IsRuntimeReady != true)
            {
                if (_runtimeReadinessFailuresLogged.Add(settlement))
                {
                    ModLogger.Error(string.Format(
                        "Fief runtime data unavailable: fief={0}, culture={1}, expectedTemplate={2}, reason={3}.",
                        settlement.StringId,
                        settlement.Culture?.StringId ?? "unknown",
                        candidate?.ExpectedTemplateId ?? "unknown",
                        candidate?.RuntimeInitializationFailureReason ??
                            (candidate == null ? "DataMissing" : "NotReady")));
                }
                return false;
            }
            data = candidate;
            return true;
        }

        internal VillageFiefData GetVillageFiefData(Settlement villageSettlement)
        {
            if (villageSettlement?.Village == null) return null;
            Settlement bound = villageSettlement.Village.Bound;
            VillageFiefData current = GetFiefData(bound)?
                .GetVillageData(villageSettlement);
            return current ?? _fiefDataMap.Values
                .Select(data => data?.GetVillageData(villageSettlement))
                .FirstOrDefault(data => data != null);
        }

        internal bool TryResolveOperationScope(Settlement interaction,
            MobileParty party, bool requireCurrentSettlement,
            out FiefOperationScope scope)
        {
            scope = null;
            if (interaction == null || party == null ||
                requireCurrentSettlement && party.CurrentSettlement != interaction)
                return false;
            Settlement sourceFief = interaction.IsVillage
                ? interaction.Village?.Bound
                : interaction.IsFortification ? interaction : null;
            FiefPartyData data = GetFiefData(sourceFief);
            Settlement villageFilter = interaction.IsVillage ? interaction : null;
            FiefSourceAccessDecision access = Campaign.Current?
                .GetCampaignBehavior<PartySettlementBindingBehavior>()?
                .EvaluateFiefSourceAccess(sourceFief, party);
            if (data == null || sourceFief?.OwnerClan != party.ActualClan ||
                interaction.OwnerClan != party.ActualClan ||
                party.MapEvent != null || sourceFief.IsUnderSiege ||
                villageFilter != null && !data.IsCurrentVillage(villageFilter) ||
                access?.Allowed != true)
            {
                if (sourceFief != null &&
                    RecruitmentLogFilter.ShouldLog(party))
                {
                    TextObject message = new TextObject(
                        "{=ModifiedArmy_FiefSourceAccessRejected}[Fief source access] Access was rejected: source={SOURCE_NAME} ({SOURCE_ID}); requesting party={PARTY_NAME} ({PARTY_ID}); bound party={BOUND_PARTY_ID}; reservation owner={RESERVATION_OWNER}; reasonCode={REASON_CODE}; require current settlement={REQUIRE_CURRENT_SETTLEMENT}.");
                    message.SetTextVariable("SOURCE_NAME", sourceFief.Name);
                    message.SetTextVariable("SOURCE_ID", sourceFief.StringId);
                    message.SetTextVariable("PARTY_NAME", party.Name);
                    message.SetTextVariable("PARTY_ID", party.StringId);
                    message.SetTextVariable("BOUND_PARTY_ID", access?.BoundPartyId ?? "none");
                    message.SetTextVariable("RESERVATION_OWNER", access?.ReservationOwner ?? "none");
                    message.SetTextVariable("REASON_CODE", access?.ReasonCode ?? "SourceBindingUnavailable");
                    message.SetTextVariable("REQUIRE_CURRENT_SETTLEMENT",
                        requireCurrentSettlement ? "true" : "false");
                    ModLogger.FileDebug(message.ToString());
                }
                return false;
            }
            scope = new FiefOperationScope
            {
                InteractionSettlement = interaction,
                SourceFief = sourceFief,
                VillageFilter = villageFilter,
                FiefData = data
            };
            return true;
        }

        internal string GetFiefSourceFingerprint(Settlement interaction,
            MobileParty party)
        {
            if (!TryResolveOperationScope(interaction, party, true,
                out FiefOperationScope scope)) return null;
            return string.Join("|", scope.FiefData
                .OrderedVillages(scope.VillageFilter)
                .SelectMany(v => FiefTroopRosterFilter.GetEntries(
                    v.GetReadyRoster(),
                    scope.FiefData.GetFiefPartyTemplate())
                    .Select(e => string.Format("{0}:{1}:{2}:{3}",
                        v.VillageSettlement.StringId,
                        e.Character.StringId, e.Number, e.WoundedNumber)))
                .OrderBy(value => value, StringComparer.Ordinal));
        }

        /// <summary>
        /// Gets all fief data mappings.
        /// </summary>
        public Dictionary<Settlement, FiefPartyData> GetAllFiefData()
        {
            return _fiefDataMap;
        }

        /// <summary>
        /// Returns the combined troop roster of all fief squads in a settlement.
        /// </summary>
        public TroopRoster GetFiefTroopRoster(Settlement settlement)
        {
            if (settlement == null) return TroopRoster.CreateDummyTroopRoster();
            Settlement fief = settlement.IsVillage
                ? settlement.Village?.Bound : settlement;
            if (_fiefDataMap.TryGetValue(fief, out FiefPartyData data) &&
                data != null && (!settlement.IsVillage ||
                data.IsCurrentVillage(settlement)))
            {
                return data.GetFiefTroopRoster(
                    settlement.IsVillage ? settlement : null);
            }
            return TroopRoster.CreateDummyTroopRoster();
        }

        public TroopRoster GetFiefManagementRoster(Settlement interaction,
            Settlement villageFilter, FiefManagementState state,
            MobileParty playerParty, bool selectableOnly = false)
        {
            TroopRoster result = TroopRoster.CreateDummyTroopRoster();
            Settlement fief = interaction?.IsVillage == true
                ? interaction.Village?.Bound : interaction;
            FiefPartyData data = GetFiefData(fief);
            if (data == null || interaction == null ||
                interaction.IsVillage && villageFilter != interaction ||
                villageFilter != null && !data.IsCurrentVillage(villageFilter))
                return result;
            foreach (VillageFiefData village in data.OrderedVillages(
                villageFilter))
            {
                if (state == FiefManagementState.Ready)
                {
                    foreach (TroopRosterElement item in village
                        .GetReadyFiefTroopRoster(data.GetFiefPartyTemplate())
                        .GetTroopRoster())
                    {
                        int count = selectableOnly
                            ? Math.Max(0, item.Number - item.WoundedNumber)
                            : item.Number;
                        if (count > 0)
                            result.AddToCounts(item.Character, count, false,
                                selectableOnly ? 0 : item.WoundedNumber);
                    }
                    continue;
                }
                if (state == FiefManagementState.Serving)
                {
                    foreach (FiefServiceBatch batch in village.ServiceBatches
                        .Where(batch => batch != null && !batch.IsEmpty() &&
                            (!selectableOnly ||
                             batch.ServingParty == playerParty)))
                    foreach (var pair in batch.Troops)
                        if (pair.Key != null && pair.Value > 0)
                            result.AddToCounts(pair.Key, pair.Value);
                    continue;
                }
                if (!selectableOnly)
                    foreach (FiefReturnBatch batch in village.ReturnBatches
                        .Where(batch => batch != null && !batch.IsEmpty()))
                    foreach (var pair in batch.Troops)
                        if (pair.Key != null && pair.Value > 0)
                            result.AddToCounts(pair.Key, pair.Value);
            }
            return result;
        }

        public string GetFiefManagementFingerprint(Settlement interaction,
            Settlement villageFilter, FiefManagementState state,
            MobileParty playerParty)
        {
            TroopRoster roster = GetFiefManagementRoster(interaction,
                villageFilter, state, playerParty, state !=
                    FiefManagementState.Cooling);
            return string.Join("|", roster.GetTroopRoster()
                .Where(item => item.Character != null)
                .OrderBy(item => item.Character.StringId)
                .Select(item => string.Format("{0}:{1}:{2}",
                    item.Character.StringId, item.Number,
                    item.WoundedNumber)));
        }

        public int ReturnSelectedFiefTroops(Settlement interaction,
            Settlement villageFilter, MobileParty party,
            TroopRoster selectedRoster)
        {
            if (!TryResolveOperationScope(interaction, party, true,
                out FiefOperationScope scope) || selectedRoster == null ||
                selectedRoster.TotalManCount <= 0 ||
                villageFilter != null &&
                !scope.FiefData.IsCurrentVillage(villageFilter))
                return 0;
            Dictionary<CharacterObject, int> remaining = selectedRoster
                .GetTroopRoster().Where(item => item.Character != null &&
                    item.Number > 0).ToDictionary(item => item.Character,
                    item => item.Number);
            int returned = 0;
            AdvanceServiceDays(party);
            ReconcilePartyFiefTroops(party);
            foreach (ServingDetachmentRef item in GetServingDetachments(party)
                .Where(item => item.SourceFief == scope.SourceFief &&
                    (villageFilter == null ||
                     item.SourceVillage == villageFilter))
                .OrderBy(item => item.SourceVillage?.StringId)
                .ThenBy(item => item.Detachment?.BatchId).ToList())
            {
                Dictionary<CharacterObject, int> request = item.Detachment
                    .Troops.Where(pair => pair.Key != null && pair.Value > 0 &&
                        remaining.TryGetValue(pair.Key, out int wanted) &&
                        wanted > 0).ToDictionary(pair => pair.Key, pair =>
                        Math.Min(pair.Value, remaining[pair.Key]));
                int requested = request.Values.Sum();
                if (requested <= 0) continue;
                FiefReturnResult result = TryReturnFiefTroops(party,
                    interaction, scope.SourceFief,
                    item.Detachment.BatchId, requested,
                    PartyExchangePurpose.NaturalVisit, request);
                returned += result.ActualReturnedCount;
                foreach (var pair in result.ReturnedTroops)
                    remaining[pair.Key] -= pair.Value;
                if (remaining.Values.All(value => value <= 0)) break;
            }
            FiefTroopPlacementService.TryPlaceAfterReturn(this, party,
                interaction, FiefPlacementPurpose.PlayerReturn);
            return returned;
        }

        /// <summary>
        /// Recruits all available fief squads from a settlement into the target mobile party.
        /// </summary>
        public int RecruitFiefTroopsFromSettlement(
            Settlement settlement,
            MobileParty targetParty,
            int maximumCount = int.MaxValue,
            IReadOnlyDictionary<CharacterObject, int> expectedApprovals = null)
        {
            if (settlement == null || targetParty == null)
            {
                ModLogger.Error("[Fief] Recruitment failed: invalid parameters.");
                return 0;
            }
            if (TryResolveOperationScope(settlement, targetParty, true,
                out FiefOperationScope scope))
            {
                return scope.FiefData.RecruitTroopsToParty(
                    targetParty,
                    maximumCount,
                    expectedApprovals,
                    scope.VillageFilter);
            }
            return 0;
        }

        /// <summary>Commits a creation preview's exact village manifest.</summary>
        internal bool CommitPlannedCreationRecruitment(
            Settlement settlement,
            MobileParty targetParty,
            IReadOnlyList<PlannedVillageWithdrawal> withdrawals,
            string operationId,
            out int committedCount,
            out bool recoveryRequired,
            out string reason)
        {
            committedCount = 0;
            recoveryRequired = false;
            reason = "InvalidFiefScope";
            FiefPartyData data = GetFiefData(settlement);
            if (data == null || settlement?.OwnerClan != targetParty?.ActualClan)
                return false;
            return data.CommitPlannedFiefRecruitment(
                targetParty, withdrawals, operationId,
                out committedCount, out recoveryRequired, out reason);
        }

        /// <summary>
        /// Returns template-weighted fief offers for a pure exchange preview.
        /// </summary>
        public IReadOnlyList<RecruitmentCandidate>
            PreviewFiefRecruitmentCandidates(
                Settlement settlement,
                MobileParty targetParty,
                int maximumCount)
        {
            return TryResolveOperationScope(settlement, targetParty, false,
                out FiefOperationScope scope)
                    ? scope.FiefData.PreviewFiefRecruitmentCandidates(
                        targetParty,
                        maximumCount,
                        scope.VillageFilter)
                    : Array.Empty<RecruitmentCandidate>();
        }

        /// <summary>Returns the exact approved manifest without committing it.</summary>
        public IReadOnlyDictionary<CharacterObject, int>
            PreviewFiefRecruitmentApprovals(
                Settlement settlement,
                MobileParty targetParty,
                int maximumCount)
        {
            return TryResolveOperationScope(settlement, targetParty, false,
                out FiefOperationScope scope)
                    ? scope.FiefData.PreviewFiefRecruitmentApprovals(
                        targetParty,
                        maximumCount,
                        scope.VillageFilter)
                    : new Dictionary<CharacterObject, int>();
        }

        public IReadOnlyDictionary<CharacterObject, int>
            PreviewFiefRecruitmentApprovals(
                Settlement settlement,
                MobileParty targetParty,
                int maximumCount,
                out IReadOnlyList<RecruitmentCandidate> candidates,
                out RecruitmentPlan plan,
                out int approvedBeforeMinimumBatch,
                out int minimumBatch,
                out FiefRecruitmentCandidateDiagnostics diagnostics)
        {
            if (TryResolveOperationScope(settlement, targetParty, false,
                out FiefOperationScope scope))
                return scope.FiefData.PreviewFiefRecruitmentApprovals(
                    targetParty, maximumCount, scope.VillageFilter,
                    out candidates, out plan,
                    out approvedBeforeMinimumBatch, out minimumBatch,
                    out diagnostics);
            candidates = Array.Empty<RecruitmentCandidate>();
            plan = null;
            approvedBeforeMinimumBatch = 0;
            minimumBatch = 0;
            diagnostics = new FiefRecruitmentCandidateDiagnostics();
            return new Dictionary<CharacterObject, int>();
        }

        /// <summary>
        /// Disbands all fief squads in a settlement.
        /// Optionally recovers troops from a mobile party to refill squads.
        /// </summary>
        public void ReturnTroopsToSettlement(Settlement settlement, MobileParty mobileParty = null)
        {
            if (settlement == null)
            {
                ModLogger.Error("[Fief] Disband failed: settlement is null.");
                return;
            }
            if (TryResolveOperationScope(settlement, mobileParty, true,
                out FiefOperationScope scope))
            {
                ReturnTroopsAndPlace(scope, settlement, mobileParty);
            }
        }

        public int ReturnTroopsToSettlementWithResult(
            Settlement settlement,
            MobileParty mobileParty = null)
        {
            if (!TryResolveOperationScope(settlement, mobileParty, true,
                out FiefOperationScope scope))
            {
                return 0;
            }

            return ReturnTroopsAndPlace(scope, settlement, mobileParty);
        }

        private int ReturnTroopsAndPlace(FiefOperationScope scope,
            Settlement settlement, MobileParty party)
        {
            int returned = scope.FiefData.ReturnTroopsToSettlement(
                party, settlement, scope.VillageFilter);
            FiefTroopPlacementService.TryPlaceAfterReturn(this, party,
                settlement, FiefPlacementPurpose.PlayerReturn);
            return returned;
        }

        /// <summary>
        /// 获取指定封邑当前可招募的军队人数（即就绪状态的健康士兵总数）。
        /// </summary>
        /// <param name="settlement">目标封邑</param>
        /// <returns>可招募人数，若封邑无效或非玩家所有则返回 0</returns>
        public int GetAvailableTroopCount(Settlement settlement)
        {
            return QueryFeudalTroops(settlement,
                FiefTroopState.Ready).TotalCount;
        }

        /// <summary>
        /// 获取指定封邑当前已被征召的士兵人数。
        /// </summary>
        /// <param name="settlement">目标封邑</param>
        /// <returns>已被征召人数，若无征召或封邑无效则返回 0</returns>
        public int GetRecruitedTroopCount(Settlement settlement)
        {
            return QueryFeudalTroops(settlement,
                FiefTroopState.Serving).TotalCount;
        }

        /// <summary>
        /// Gets the number of returned soldiers still waiting for cooldown.
        /// </summary>
        /// <param name="settlement">目标封邑</param>
        /// <returns>解散期士兵总数，若无或封邑无效则返回 0</returns>
        public int GetWaitCycleTroopCount(Settlement settlement)
        {
            return QueryFeudalTroops(settlement,
                FiefTroopState.Cooling).TotalCount;
        }

        /// <summary>
        /// 获取指定封邑士兵的实际数量
        /// </summary>
        public int GetFiefTroopCount(Settlement settlement)
        {
            return QueryFeudalTroops(settlement).TotalCount;
        }

        /// <summary>
        /// 监听围城结束事件
        /// </summary>
        private void OnAfterSiegeCompleted(Settlement siegeSettlement, MobileParty attackerParty, bool isWin, MapEvent.BattleTypes battleType)
        {
            if (battleType != MapEvent.BattleTypes.Siege && battleType != MapEvent.BattleTypes.SallyOut)
                return;

            if (!_fiefDataMap.TryGetValue(siegeSettlement, out var fiefData) || fiefData == null)
                return;

            fiefData.OnSiegeCompleted(isWin);
        }

        /// <summary>
        /// 监听定居点所有者家族变化事件
        /// </summary>
        private void OnSettlementOwnerChanged(Settlement settlement, bool openToClaim, Hero newOwner, Hero previousOwner, Hero capturerHero, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            if (settlement == null) return;

            if (!_fiefDataMap.TryGetValue(settlement, out var fiefData) || fiefData == null)
                return;

            DetachForeignFiefServiceAfterCapture(settlement);
            fiefData.OnSettlementOwnerChanged();
        }

        public void ManualRecruitFromFief(Settlement settlement,
            TroopRoster selectedRoster, MobileParty targetParty,
            Settlement villageFilter = null)
        {
            if (settlement == null || selectedRoster == null)
                return;

            if (TryResolveOperationScope(settlement, targetParty, true,
                out FiefOperationScope scope))
            {
                Settlement effectiveFilter = settlement.IsVillage
                    ? settlement : villageFilter;
                if (effectiveFilter != null &&
                    !scope.FiefData.IsCurrentVillage(effectiveFilter))
                    return;
                scope.FiefData.RecruitManualSelection(
                    selectedRoster, targetParty, effectiveFilter);
            }
        }

    }
}
