// Campaign-scoped owner of tendencies and lineage history; native entities and resources are never mutated here.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.ClanDevelopment.Domain;
using ModifiedPolitics.ClanDevelopment.Models;
using ModifiedPolitics.ClanDevelopment.Services;
using ModifiedPolitics.ClanDevelopment.Diagnostics;
using TaleWorlds.CampaignSystem;
namespace ModifiedPolitics.ClanDevelopment.Behaviors
{
    public sealed class ClanDevelopmentBehavior : CampaignBehaviorBase
    {
        private Dictionary<string, int> _splitTendencies = new Dictionary<string, int>(StringComparer.Ordinal);
        private Dictionary<string, ClanLineageData> _clanLineages = new Dictionary<string, ClanLineageData>(StringComparer.Ordinal);
        private int _lastProcessedWeek = -1;
        private readonly HashSet<string> _systemProblems = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _inputProblems = new Dictionary<string, string>(StringComparer.Ordinal);
        public static ClanDevelopmentBehavior Current => Campaign.Current?.GetCampaignBehavior<ClanDevelopmentBehavior>();
        /// <summary>Creates a read facade over this campaign's sole ledger; no static world-state cache is used.</summary>
        public ClanLineageService Lineages => new ClanLineageService(_clanLineages, IsCurrentClanId);
        private bool IsCurrentClanId(string id) => Campaign.Current != null && Clan.All.Any(clan => clan != null && clan.StringId == id);

        /// <summary>Only the native global weekly event settles tendencies; session events validate without backfill.</summary>
        public override void RegisterEvents()
        {
            _observations.Register();
            CampaignEvents.WeeklyTickEvent.AddNonSerializedListener(this, OnWeeklyTick);
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.OnGameLoadFinishedEvent.AddNonSerializedListener(this, ClearRuntime);
        }
        private readonly Dictionary<string, string> _waiting = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly SplitTrace.PartyObservation _observations = new SplitTrace.PartyObservation();
        private void ClearRuntime() { _observations.Clear(); _waiting.Clear(); _systemProblems.Clear(); _inputProblems.Clear(); }

        /// <summary>Three independent v1 keys; loading restores ordinal dictionaries without accessing native world objects.</summary>
        public override void SyncData(IDataStore store)
        {
            store.SyncData("ModifiedPolitics.ClanDevelopment.SplitTendencies.v1", ref _splitTendencies);
            store.SyncData("ModifiedPolitics.ClanDevelopment.Lineages.v1", ref _clanLineages);
            store.SyncData("ModifiedPolitics.ClanDevelopment.LastProcessedWeek.v1", ref _lastProcessedWeek);
            _splitTendencies = _splitTendencies == null ? new Dictionary<string, int>(StringComparer.Ordinal) : new Dictionary<string, int>(_splitTendencies, StringComparer.Ordinal);
            _clanLineages = _clanLineages == null ? new Dictionary<string, ClanLineageData>(StringComparer.Ordinal) : new Dictionary<string, ClanLineageData>(_clanLineages, StringComparer.Ordinal);
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            ClearRuntime();
            int repaired = 0;
            foreach (var id in _splitTendencies.Keys.ToArray())
            {
                int before = _splitTendencies[id];
                if (before < 0 || before > 100)
                {
                    _splitTendencies[id] = Math.Max(0, Math.Min(100, before));
                    repaired++;
                }
                if (_splitTendencies[id] == 0 && !string.IsNullOrWhiteSpace(id)) _splitTendencies.Remove(id);
            }
            if (repaired > 0) ReportSystem("LoadedTendenciesClamped: records=" + repaired + ", permittedRange=0..100");
            int invalid = Lineages.InvalidRecordIds().Length;
            SplitTrace.Session(_lastProcessedWeek, _splitTendencies.Count, _clanLineages.Count, invalid);
            if (_clanLineages.Count > 0)
            {
                var current = Clan.All.Where(c => !c.IsEliminated).ToLookup(c => c.StringId);
                foreach (var id in _clanLineages.Keys)
                {
                    if (!Lineages.TryGetParentClanId(id, out var parent)) continue;
                    var a = current[parent].FirstOrDefault();
                    var b = current[id].FirstOrDefault();
                    if (a == null || b == null) continue;
                    try { Patches.ClanRelationPrecision.Observe(a, b, this); }
                    catch (Exception ex) { ReportSystem("RelationProbeFailed: " + ex.GetType().Name); }
                }
            }
            if (invalid > 0) ReportSystem("InvalidSavedLineage: records=" + invalid + ", historyPreserved=true");
        }

        /// <summary>Deduplicates system failures for this campaign lifecycle without retaining native objects.</summary>
        internal void ReportSystem(string reason)
        { if (_systemProblems.Add(reason)) ClanDevelopmentDiagnostics.SystemProblem(reason); }

        internal void ReportInput(Clan clan, Hero hero, string reason)
        {
            try
            {
                if (!ClanDevelopmentDiagnostics.ShouldLog(clan)) return;
                string key = hero == null ? "Clan:" + clan.StringId : "Hero:" + hero.StringId;
                if (_inputProblems.TryGetValue(key, out var old) && old == reason) return;
                _inputProblems[key] = reason; ClanDevelopmentDiagnostics.Problem(clan, hero, reason);
            }
            catch (Exception) { /* Incomplete objects must not escape a diagnostic boundary. */ }
        }
        internal void ClearInput(Clan clan, Hero hero)
        { if (clan != null) _inputProblems.Remove(hero == null ? "Clan:" + clan.StringId : "Hero:" + hero.StringId); }

        /// <summary>Queries never create sparse entries or expose stored values for temporarily ineligible clans.</summary>
        public bool TryGetSplitTendency(Clan clan, out int tendency)
        {
            tendency = 0;
            if (Campaign.Current == null || !ClanPopulationService.IsEligible(clan)) return false;
            _splitTendencies.TryGetValue(clan.StringId, out tendency); return true;
        }
        /// <summary>Read-only native snapshot; failure means unavailable input rather than an empty clan.</summary>
        public bool TryGetPopulationSnapshot(Clan clan, out ClanPopulationSnapshot snapshot) => ClanPopulationService.TryBuild(clan, out snapshot, out _);

        /// <summary>Once inputs are captured, consumes the week before per-clan writes to prevent reentrant or load-time duplication.</summary>
        private void OnWeeklyTick()
        {
            Clan[] clans; int week;
            try
            {
                var campaign = Campaign.Current; var models = campaign?.Models;
                var timeModel = models?.CampaignTimeModel;
                if (timeModel == null || models.AgeModel == null) { ReportSystem("MissingWeeklyModels"); return; }
                double days = timeModel.CampaignStartTime.ElapsedDaysUntilNow;
                int daysInWeek = CampaignTime.DaysInWeek;
                if (double.IsNaN(days) || double.IsInfinity(days) || days < 0 || daysInWeek <= 0 || days / daysInWeek > int.MaxValue)
                { ReportSystem("InvalidCampaignWeek"); return; }
                week = (int)Math.Floor(days / daysInWeek);
                if (week <= _lastProcessedWeek) return;
                clans = Clan.All.ToArray();
            }
            catch (Exception exception) when (exception is NullReferenceException || exception is InvalidOperationException || exception is ArgumentException)
            { ReportSystem("WeeklyInputFailed: " + exception); return; }
            _lastProcessedWeek = week;
            foreach (var clan in clans)
            {
                try
                {
                    if (clan == null) continue;
                    string id = clan.StringId;
                    if (string.IsNullOrWhiteSpace(id)) continue;
                    if (clan.IsEliminated) { _splitTendencies.Remove(id); continue; }
                    if (!ClanPopulationService.IsEligible(clan)) continue;
                    if (!ClanPopulationService.TryBuild(clan, out var snapshot, out var reason))
                    { ReportInput(clan, null, reason); continue; }
                    ClearInput(clan, null);
                    _splitTendencies.TryGetValue(id, out int before);
                    int after = ClanSplitTendencyModel.CalculateNextTendency(before, snapshot.AdultCount, snapshot.FiefCount);
                    if (after == 0) _splitTendencies.Remove(id); else _splitTendencies[id] = after;
                    ClanDevelopmentDiagnostics.Transition(clan, snapshot, before, after);
                    if (after != 100 || snapshot.AdultCount <= 8) { _waiting.Remove(id); continue; }
                    var reserved = new HashSet<string>(_clanLineages.Keys, StringComparer.Ordinal);
                    foreach (var link in _clanLineages.Values)
                        if (link != null) reserved.Add(link.ParentClanId);
                    if (!Lineages.TryGetRootClanId(id, out _)) { ReportInput(clan, null, "InvalidLineage"); continue; }
                    var trace = new SplitTrace(clan, snapshot.AdultCount, snapshot.AdultCount + snapshot.MinorCount);
                    var plan = ClanSplitPlanner.Build(clan, reserved, trace, out var rejection);
                    if (plan == null)
                    {
                        trace.Wait(_waiting, id, rejection);
                        continue;
                    }
                    _waiting.Remove(id);
                    if (ClanSplitExecutor.Execute(plan, this, trace, _observations))
                    {
                        _splitTendencies.Remove(id);
                        _splitTendencies.Remove(plan.Id);
                        trace.Done(plan);
                    }
                }
                catch (Exception exception)
                {
                    // Preserve already committed clans. This clan is not retried until the next native week.
                    ReportInput(clan, null, "WeeklyClanFailed: " + exception);
                }
            }
        }
    }
}
