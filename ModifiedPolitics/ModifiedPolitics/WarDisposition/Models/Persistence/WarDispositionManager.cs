// War disposition owns campaign-scoped clan values and kingdom war dates; diplomacy callbacks never alter clan values.
using TaleWorlds.CampaignSystem.Actions;
using System;
using System.Collections.Generic;
using ModifiedPolitics.Models.WarDisposition.Calculation;
using ModifiedPolitics.Models.WarDisposition.Events;
using ModifiedPolitics.Models.WarDisposition.Rules;
using TaleWorlds.CampaignSystem;
using TaleWorlds.SaveSystem;

namespace ModifiedPolitics.Models.WarDisposition
{
    /// <summary>Campaign owner of clan disposition and continuous kingdom war dates.</summary>
    public sealed class WarDispositionManager : CampaignBehaviorBase
    {
        internal readonly Decisions.WarDispositionDecisionDiagnostics DecisionDiagnostics =
            new Decisions.WarDispositionDecisionDiagnostics();

        private const string SaveKey =
            "_modifiedPoliticsWarDispositionData";
        private const string WarTrackingStartTimeSaveKey =
            "_modifiedPoliticsWarDispositionTrackingStartTime";

        [SaveableField(1)]
        private Dictionary<Clan, WarDispositionData> _clanData =
            new Dictionary<Clan, WarDispositionData>();

        private Dictionary<Kingdom, CampaignTime> _kingdomWarStateStartTimes = new Dictionary<Kingdom, CampaignTime>();
        private bool _warStateInitialized;
        private readonly HashSet<Kingdom> _missingDateWarnings = new HashSet<Kingdom>();

        private CampaignTime _warTrackingStartTime = CampaignTime.Zero;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(
                this,
                OnSessionLaunched);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(
                this,
                OnDailyTick);
            CampaignEvents.WarDeclared.AddNonSerializedListener(this, OnWarDeclared);
            CampaignEvents.MakePeace.AddNonSerializedListener(this, OnMakePeace);
            CampaignEvents.KingdomDestroyedEvent.AddNonSerializedListener(this, OnKingdomDestroyed);
        }

        public override void SyncData(IDataStore dataStore)
        {
            dataStore.SyncData(SaveKey, ref _clanData);
            dataStore.SyncData("_modifiedPoliticsKingdomWarStateStartTimes", ref _kingdomWarStateStartTimes);
            if (_kingdomWarStateStartTimes == null) _kingdomWarStateStartTimes = new Dictionary<Kingdom, CampaignTime>();
            dataStore.SyncData(
                WarTrackingStartTimeSaveKey,
                ref _warTrackingStartTime);

            if (_clanData == null)
            {
                _clanData = new Dictionary<Clan, WarDispositionData>();
            }

        }

        /// <summary>Creates a single authoritative record only for eligible clans.</summary>
        public WarDispositionData GetOrCreateData(Clan clan)
        {
            if (!WarDispositionClanEligibility.IsEligible(clan))
            {
                return null;
            }

            if (_clanData == null)
            {
                _clanData = new Dictionary<Clan, WarDispositionData>();
            }

            if (!_clanData.TryGetValue(clan, out WarDispositionData data)
                || data == null)
            {
                data = new WarDispositionData(GetInitialWealth(clan));
                _clanData[clan] = data;
            }

            return data;
        }

        /// <summary>Reads existing eligible-clan data without initialization.</summary>
        public bool TryGetData(
            Clan clan,
            out WarDispositionData data)
        {
            data = null;

            return WarDispositionClanEligibility.IsEligible(clan)
                && _clanData != null
                && _clanData.TryGetValue(clan, out data)
                && data != null;
        }

        /// <summary>Compatibility query for longest individual war, including the historical tracking fallback.</summary>
        public float GetLongestActiveWarDurationDays(Clan clan)
        {
            EnsureWarTrackingStartTime();

            float fallbackDays = _warTrackingStartTime == CampaignTime.Zero
                ? 0f
                : Math.Max(0f, _warTrackingStartTime.ElapsedDaysUntilNow);

            return WarDispositionDailyReturnCalculator
                .GetLongestActiveWarDurationDays(clan, fallbackDays);
        }

        /// <summary>Preserves the original clan wartime eligibility rule.</summary>
        public bool IsInFormalWar(Clan clan)
        {
            return WarDispositionDailyReturnCalculator.HasActiveFormalWar(clan);
        }

        /// <summary>
        /// Returns completed peace days. Old saves begin tracking when peace is first observed.
        /// </summary>
        public int GetPeaceDurationDays(Clan clan)
        {
            WarDispositionData data = GetOrCreateData(clan);
            if (data == null || IsInFormalWar(clan))
                return 0;

            EnsurePeaceStartTime(data);
            return data.PeaceStartTime == CampaignTime.Zero
                ? 0
                : Math.Max(0, (int)Math.Floor(data.PeaceStartTime.ElapsedDaysUntilNow));
        }

        /// <summary>Applies one event and records its actual clamped change in the existing category ledger.</summary>
        public WarDispositionCalculationResult ApplyEvent(
            Clan targetClan,
            WarDispositionEventType eventType,
            bool isOwnClanEvent,
            float? baseValueOverride = null)
        {
            WarDispositionData data = GetOrCreateData(targetClan);

            if (data == null)
            {
                return null;
            }

            WarDispositionCalculationResult result =
                WarDispositionCalculator.Calculate(
                    targetClan,
                    eventType,
                    isOwnClanEvent,
                    baseValueOverride);

            float previousValue = data.Value;
            data.Value = WarDispositionCalculator.ClampDisposition(
                previousValue + result.CalculatedDelta);

            // Category ledgers record only the actual change after boundary clamping.
            result.AppliedDelta = data.Value - previousValue;
            AddCategoryInfluence(data, result);

            return result;
        }

        private static void AddCategoryInfluence(
            WarDispositionData data,
            WarDispositionCalculationResult result)
        {
            switch (result.Category)
            {
                case WarDispositionInfluenceCategory.Battle:
                    data.TodayBattleInfluence += result.AppliedDelta;
                    break;

                case WarDispositionInfluenceCategory.Territory:
                    data.TodayTerritoryInfluence += result.AppliedDelta;
                    break;

                case WarDispositionInfluenceCategory.WarGain:
                    data.TodayWarGainInfluence += result.AppliedDelta;
                    break;

                case WarDispositionInfluenceCategory.Economy:
                    data.WeeklyWealthInfluence += result.AppliedDelta;
                    break;
            }
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            EnsureWarTrackingStartTime();
            InitializeKingdomWarStates();

            foreach (Clan clan in Clan.All)
            {
                WarDispositionData data = GetOrCreateData(clan);
                if (data == null)
                    continue;

                if (IsInFormalWar(clan))
                    data.PeaceStartTime = CampaignTime.Zero;
                else
                    EnsurePeaceStartTime(data);
            }
        }

        /// <summary>Applies one trend per eligible clan; the per-day kingdom cache is read-only and ephemeral.</summary>
        private void OnDailyTick()
        {
            var snapshots = new Dictionary<Kingdom, Tuple<float, int>>();

            foreach (Clan clan in Clan.All)
            {
                if (!WarDispositionClanEligibility.IsEligible(clan))
                {
                    continue;
                }

                WarDispositionData data = GetOrCreateData(clan);

                if (data == null)
                {
                    continue;
                }

                ResetDailyInfluences(data);

                float previousValue = data.Value;
                bool atWar = IsInFormalWar(clan);
                float baseline = WarDispositionCalculator.CalculateBaseline(clan);
                float warDuration = 0f;
                int enemies = 0;
                int peaceDays = 0;
                float recoveryRate = 0f;
                float requestedChange;

                if (atWar)
                {
                    data.PeaceStartTime = CampaignTime.Zero;
                    Kingdom kingdom = clan.Kingdom;
                    if (kingdom != null)
                    {
                        if (!snapshots.TryGetValue(kingdom, out var snapshot))
                        {
                            snapshot = Tuple.Create(GetWarStateDurationDays(kingdom),
                                WarDispositionDailyReturnCalculator.GetActiveFormalEnemyCount(kingdom));
                            snapshots.Add(kingdom, snapshot);
                        }
                        warDuration = snapshot.Item1;
                        enemies = snapshot.Item2;
                    }
                    requestedChange = WarDispositionDailyReturnCalculator
                        .GetWarDailyChange(previousValue, warDuration, enemies);
                }
                else
                {
                    EnsurePeaceStartTime(data);
                    peaceDays = GetPeaceDurationDays(clan);
                    recoveryRate = WarDispositionDailyReturnCalculator
                        .GetPeaceRecoveryRate(peaceDays);
                    requestedChange = WarDispositionDailyReturnCalculator
                        .GetPeaceDailyChange(previousValue, baseline, peaceDays);
                }

                data.Value = WarDispositionCalculator.ClampDisposition(
                    previousValue + requestedChange);

                if (!atWar && Math.Abs(baseline - data.Value) <= 1f)
                    data.Value = baseline;

                float actualChange = data.Value - previousValue;
                WarWearinessDiagnostics.Daily(clan, atWar, warDuration, enemies, peaceDays,
                    baseline, recoveryRate, previousValue, actualChange, data.Value);
            }
        }

        /// <summary>Reconciles old saves once after native diplomacy has loaded; never changes disposition.</summary>
        private void InitializeKingdomWarStates()
        {
            foreach (Kingdom saved in new List<Kingdom>(_kingdomWarStateStartTimes.Keys))
                if (!Kingdom.All.Contains(saved) || saved.IsEliminated) _kingdomWarStateStartTimes.Remove(saved);
            foreach (Kingdom kingdom in Kingdom.All)
            {
                int count = WarDispositionDailyReturnCalculator.GetActiveFormalEnemyCount(kingdom);
                if (count == 0) { _kingdomWarStateStartTimes.Remove(kingdom); continue; }
                if (!_kingdomWarStateStartTimes.TryGetValue(kingdom, out var start) || !ValidStart(start))
                {
                    float fallback = Math.Max(0f, _warTrackingStartTime.ElapsedDaysUntilNow);
                    float days = WarDispositionDailyReturnCalculator.GetLongestActiveWarDurationDays((IFaction)kingdom, fallback);
                    _kingdomWarStateStartTimes[kingdom] = CampaignTime.Now - CampaignTime.Days(days);
                    WarWearinessDiagnostics.State(kingdom, "{=MP_Weariness_Migrated}War-state start reconstructed from the longest valid war or tracking fallback.");
                }
            }
            _warStateInitialized = true;
            WarWearinessDiagnostics.State(Clan.PlayerClan?.Kingdom, "{=MP_Weariness_Ready}Campaign war-state initialization completed.");
        }

        private static bool ValidStart(CampaignTime start)
        {
            float days = start.ElapsedDaysUntilNow;
            return start != CampaignTime.Zero && !float.IsNaN(days) && !float.IsInfinity(days)
                && days >= 0 && days <= Campaign.Current.Models.CampaignTimeModel.CampaignStartTime.ElapsedDaysUntilNow + 1f;
        }

        /// <summary>Read-only daily/UI lookup. Missing state is reported once and never repaired by polling.</summary>
        public float GetWarStateDurationDays(Kingdom kingdom)
        {
            if (kingdom != null && _kingdomWarStateStartTimes.TryGetValue(kingdom, out var start) && ValidStart(start))
                return Math.Max(0f, start.ElapsedDaysUntilNow);
            if (kingdom != null && _missingDateWarnings.Add(kingdom))
                WarWearinessDiagnostics.State(kingdom, "{=MP_Weariness_Missing}War-state start is unavailable; duration is temporarily zero.", true);
            return 0f;
        }

        /// <summary>Records formal kingdom entry after native stances and enemy caches have changed.</summary>
        private void OnWarDeclared(IFaction first, IFaction second, DeclareWarAction.DeclareWarDetail detail)
        { if (first is Kingdom firstKingdom && second is Kingdom secondKingdom) { UpdateWarState(firstKingdom); UpdateWarState(secondKingdom); } }

        /// <summary>Clears dates only after the last formal war has ended.</summary>
        private void OnMakePeace(IFaction first, IFaction second, MakePeaceAction.MakePeaceDetail detail)
        { if (first is Kingdom firstKingdom && second is Kingdom secondKingdom) { UpdateWarState(firstKingdom); UpdateWarState(secondKingdom); } }

        /// <summary>Native destruction has removed stances already; reconcile survivors without resetting ongoing wars.</summary>
        private void OnKingdomDestroyed(Kingdom kingdom)
        {
            if (!_warStateInitialized) return;
            _kingdomWarStateStartTimes.Remove(kingdom);
            foreach (Kingdom survivor in Kingdom.All) UpdateWarState(survivor);
        }

        /// <summary>Diplomatic callbacks run after native stance/cache updates and touch only kingdom dates.</summary>
        private void UpdateWarState(Kingdom kingdom)
        {
            if (!_warStateInitialized || kingdom == null) return;
            int count = WarDispositionDailyReturnCalculator.GetActiveFormalEnemyCount(kingdom);
            bool changed = ApplyWarStateTransition(_kingdomWarStateStartTimes, kingdom, count, CampaignTime.Now);
            if (!changed) return;
            if (count == 0)
            {
                WarWearinessDiagnostics.State(kingdom, "{=MP_Weariness_Ended}All formal wars ended; war-state start cleared.");
            }
            else
            {
                _missingDateWarnings.Remove(kingdom);
                WarWearinessDiagnostics.State(kingdom, "{=MP_Weariness_Started}Entered formal war; war-state start recorded.");
            }
        }
        /// <summary>Single date mutation policy shared by diplomatic callbacks; repeated events are idempotent.</summary>
        internal static bool ApplyWarStateTransition(Dictionary<Kingdom, CampaignTime> dates, Kingdom kingdom,
            int enemies, CampaignTime now)
        {
            if (enemies == 0) return dates.Remove(kingdom);
            if (dates.ContainsKey(kingdom)) return false;
            dates.Add(kingdom, now);
            return true;
        }
        private static void ResetDailyInfluences(WarDispositionData data)
        {
            data.TodayBattleInfluence = 0f;
            data.TodayTerritoryInfluence = 0f;
            data.TodayWarGainInfluence = 0f;
        }

        private void EnsureWarTrackingStartTime()
        {
            if (_warTrackingStartTime == CampaignTime.Zero
                && Campaign.Current != null)
            {
                _warTrackingStartTime = CampaignTime.Now;
            }
        }

        private static void EnsurePeaceStartTime(WarDispositionData data)
        {
            if (data != null
                && data.PeaceStartTime == CampaignTime.Zero
                && Campaign.Current != null)
                data.PeaceStartTime = CampaignTime.Now;
        }

        private static int GetInitialWealth(Clan clan)
        {
            long wealth = clan?.Gold ?? 0;

            if (wealth > int.MaxValue)
            {
                return int.MaxValue;
            }

            if (wealth < 0)
            {
                return 0;
            }

            return (int)wealth;
        }
    }
}
