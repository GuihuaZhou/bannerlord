// Campaign owner of the bloc ledger. SyncData never reads the world or reconstructs political history.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Coordinators;
using ModifiedPolitics.PoliticalBloc.Diagnostics;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Services;
using ModifiedPolitics.PoliticalBloc.Models;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.PoliticalBloc.Behaviors
{
    public sealed class PoliticalBlocBehavior : CampaignBehaviorBase
    {
        private List<PoliticalBlocRecord> _blocs = new List<PoliticalBlocRecord>();
        private List<PoliticalBlocMembershipRecord> _memberships = new List<PoliticalBlocMembershipRecord>();
        private List<PoliticalBlocCooldownRecord> _cooldowns = new List<PoliticalBlocCooldownRecord>();
        private int _nextBlocSequence = 1;
        private int _lastProcessedWeek = -1;
        private bool _running;
        private readonly PoliticalBlocDiagnostics _log = new PoliticalBlocDiagnostics();

        /// <summary>Register one weekly pass and a validation-only load boundary.</summary>
        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.WeeklyTickEvent.AddNonSerializedListener(this, OnWeeklyTick);
        }

        /// <summary>Missing v1 keys mean an empty ledger. Never infer memberships from elections.</summary>
        public override void SyncData(IDataStore store)
        {
            if (store.IsLoading)
            {
                _blocs = new List<PoliticalBlocRecord>();
                _memberships = new List<PoliticalBlocMembershipRecord>();
                _cooldowns = new List<PoliticalBlocCooldownRecord>();
                _nextBlocSequence = 1;
                _lastProcessedWeek = -1;
            }
            store.SyncData("ModifiedPolitics.PoliticalBloc.Blocs.v1", ref _blocs);
            store.SyncData("ModifiedPolitics.PoliticalBloc.Memberships.v1", ref _memberships);
            store.SyncData("ModifiedPolitics.PoliticalBloc.NextBlocSequence.v1", ref _nextBlocSequence);
            if (!store.SyncData("ModifiedPolitics.PoliticalBloc.LastProcessedWeek.v1", ref _lastProcessedWeek) && store.IsLoading)
                _lastProcessedWeek = -1;
            store.SyncData("ModifiedPolitics.PoliticalBloc.Cooldowns.v1", ref _cooldowns);
            _cooldowns ??= new List<PoliticalBlocCooldownRecord>();
            _blocs ??= new List<PoliticalBlocRecord>();
            _memberships ??= new List<PoliticalBlocMembershipRecord>();
            _nextBlocSequence = Math.Max(1, _nextBlocSequence);
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            _log.Reset();
            try { Validate(); }
            catch (Exception ex) { _log.Failure(null, ex); }
        }

        /// <summary>Rebuild from both lists. Clean objective invalidity only, preserving unresolved and conflicting rows.</summary>
        private PoliticalBlocService Validate()
        {
            var store = new PoliticalBlocService(_blocs, _memberships, _cooldowns);
            var kingdoms = Kingdom.All.ToLookup(k => k.StringId);
            var clans = Clan.All.ToLookup(c => c.StringId);
            foreach (var b in store.Active.ToArray())
            {
                var k = kingdoms[b.KingdomId].FirstOrDefault();
                try
                {
                    var ids = store.Members(b);
                    if (kingdoms[b.KingdomId].Count() != 1 || ids.Any(id => clans[id].Count() != 1))
                    {
                        store.Isolate(b);
                        continue;
                    }
                    var leader = clans[b.LeaderClanId].Single();
                    foreach (var id in ids)
                    {
                        var c = clans[id].Single();
                        string reason = PoliticalBlocEligibilityModel.RemovalReason(k.IsEliminated, ids.Length,
                            c.IsEliminated, c.Kingdom == k, c.IsClanTypeMercenary, c.IsUnderMercenaryService, c == Clan.PlayerClan);
                        if (reason == null) continue;
                        if (store.TryRemoveMember(b, id))
                        {
                            bool dissolved = !store.Active.Contains(b);
                            _log.Change(k, c, leader, dissolved ? "BlocDissolved" : "ClanMembershipRemoved", reason);
                            if (dissolved) break;
                        }
                    }
                    // A native successor may not yet have been assigned. Preserve membership until resolved.
                    if (store.Active.Contains(b) && store.Members(b).Any(id => clans[id].Single().Leader?.IsAlive != true))
                        store.Isolate(b);
                }
                catch (Exception ex) { store.Isolate(b); _log.Failure(k, ex); }
            }
            _log.Conflicts(store.Conflicts);
            return store;
        }

        /// <summary>Skip repeats and missed weeks, including after a save reload.</summary>
        internal static bool Due(int last, int week) => week >= 0 && week > last;

        /// <summary>Guard reentry while preparing snapshots. Consume the week before the first AI write.</summary>
        private void OnWeeklyTick()
        {
            if (_running) return;
            _running = true;
            try
            {
                double days = Campaign.Current.Models.CampaignTimeModel.CampaignStartTime.ElapsedDaysUntilNow;
                int week = checked((int)Math.Floor(days / CampaignTime.DaysInWeek));
                if (!Due(_lastProcessedWeek, week)) return;
                var store = Validate();
                var jobs = new Dictionary<Kingdom, PoliticalBlocAiCoordinator>();
                foreach (var k in Kingdom.All.Where(x => !x.IsEliminated).OrderBy(x => x.StringId, StringComparer.Ordinal))
                {
                    try { jobs.Add(k, new PoliticalBlocAiCoordinator(k, store, _log)); }
                    catch (Exception ex) { _log.Failure(k, ex, true); }
                }
                _lastProcessedWeek = week;
                store.BeginWeek(week);
                foreach (var job in jobs)
                {
                    try { job.Value.Run(ref _nextBlocSequence, week); }
                    catch (Exception ex) { _log.Failure(job.Key, ex); }
                }
            }
            catch (Exception ex) { _log.Failure(null, ex); }
            finally { _running = false; }
        }
    }
}
