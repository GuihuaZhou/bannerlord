// Campaign-owned v2 ledger. Lifecycle events are synchronous except unsettled royal transitions.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Config;
using ModifiedPolitics.SettlementAllocation.Services;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using ModifiedPolitics.PoliticalBloc.Coordinators;
using ModifiedPolitics.PoliticalBloc.Diagnostics;
using ModifiedPolitics.PoliticalBloc.Models;
using ModifiedPolitics.PoliticalBloc.Persistence;
using ModifiedPolitics.PoliticalBloc.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.PoliticalBloc.Behaviors
{
    public sealed class PoliticalBlocBehavior : CampaignBehaviorBase
    {
        private BlocLedger _data = new BlocLedger();
        private PoliticalBlocService _store;
        private RoyalBlocTransitionService _royal;
        private readonly PoliticalBlocDiagnostics _log = new PoliticalBlocDiagnostics();
        private readonly HashSet<Kingdom> _deferred = new HashSet<Kingdom>();
        private bool _running;
        private bool _playerCommand;

        /// <summary>Read current founding gates without changing the roster.</summary>
        internal string CreationBlock() => _store == null || _running || _playerCommand ? "Unavailable" :
            new PlayerBlocService(_store).CreationBlock();

        /// <summary>Snapshot the target's current preferences for the negotiation screen.</summary>
        internal PlayerInvitation Preview(Clan target)
        {
            if (_store == null || _running || _playerCommand) return new PlayerInvitation();
            try { return new PlayerBlocService(_store).Preview(target); }
            catch (Exception ex)
            {
                PoliticalBlocDiagnostics.Error(Clan.PlayerClan?.Kingdom, ex);
                return new PlayerInvitation();
            }
        }

        /// <summary>Route explicit actions through the campaign's guarded diagnostics boundary.</summary>
        internal bool CreatePlayerBloc()
        {
            if (CreationBlock() != null) return false;
            bool created = false;
            Handle(Clan.PlayerClan.Kingdom, () => created = new PlayerBlocService(_store).Create());
            return created;
        }

        /// <summary>Do not allow nested UI submissions during native gold event delivery.</summary>
        internal InviteResult Invite(Clan target, Hero recipient, string blocId, int gift)
        {
            var result = InviteResult.Changed;
            if (_store == null || _running || _playerCommand) return result;
            _playerCommand = true;
            try
            {
                var payer = Hero.MainHero;
                int before = payer.Gold, receivedBefore = recipient?.Gold ?? 0;
                Handle(Clan.PlayerClan?.Kingdom, () =>
                    result = new PlayerBlocService(_store).Submit(target, recipient, blocId, gift));
                PoliticalBlocDiagnostics.Invitation(target, payer, recipient, gift, before, receivedBefore, result);
                return result;
            }
            finally { _playerCommand = false; }
        }

        /// <summary>Share the player command guard with admission so native payment callbacks cannot submit twice.</summary>
        internal FiefDealResult NegotiateFiefs(Clan target, Hero recipient, SettlementClaimantDecision[] decisions, int gift)
        {
            if (_running || _playerCommand || _store == null)
            {
                CouncilDiagnostics.PlayerOffer(target, CouncilDiagnostics.T("{=MP_OfferGuard}The offer of {V0} denars could not be submitted: {V1}. Campaign processing {V2}, player command {V3}, faction store ready {V4}.", gift,
                    CouncilDiagnostics.OfferReason("CommandUnavailable"), CouncilDiagnostics.OfferYesNo(_running),
                    CouncilDiagnostics.OfferYesNo(_playerCommand), CouncilDiagnostics.OfferYesNo(_store != null)), true);
                return FiefDealResult.Changed;
            }
            _playerCommand = true;
            try { return FiefNegotiationService.Submit(this, target, recipient, decisions, gift); }
            catch (Exception ex)
            {
                CouncilDiagnostics.PlayerOffer(target, CouncilDiagnostics.T("{=MP_OfferException}The offer of {V0} denars could not be completed: {V1}. Exception type {V2}.", gift,
                    CouncilDiagnostics.OfferReason("Exception"), ex.GetType().Name), true);
                PoliticalBlocDiagnostics.Error(Clan.PlayerClan?.Kingdom, ex);
                return FiefDealResult.Changed;
            }
            finally { _playerCommand = false; }
        }

        /// <summary>Do not present uninitialized or transitioning kingdoms as entirely independent.</summary>
        internal bool CanDisplayRosters(Kingdom kingdom) =>
            kingdom != null && _store != null && !_store.Pending(kingdom.StringId);

        /// <summary>Return eligible members grouped by live chair for one meeting. No second membership ledger.</summary>
        internal IEnumerable<Clan[]> MeetingRosters(Kingdom kingdom, Clan[] voters)
        {
            if (_store == null || _store.Pending(kingdom.StringId)) yield break;
            var byId = voters.ToDictionary(c => c.StringId, StringComparer.Ordinal);
            foreach (var bloc in _store.In(kingdom.StringId))
            {
                if (bloc.LeaderClanId == null || !byId.ContainsKey(bloc.LeaderClanId)) continue;
                // Members returns the chair first, then stable clan IDs.
                yield return _store.Members(bloc).Where(byId.ContainsKey).Select(id => byId[id]).ToArray();
            }
        }

        /// <summary>Use the campaign event bus only. New campaigns and restored worlds share initialization.</summary>
        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.WeeklyTickEvent.AddNonSerializedListener(this, OnWeeklyTick);
            CampaignEvents.TickEvent.AddNonSerializedListener(this, FlushTransitions);
            CampaignEvents.KingdomCreatedEvent.AddNonSerializedListener(this, k => Handle(k, () => _royal.Resolve(k)));
            CampaignEvents.KingdomDestroyedEvent.AddNonSerializedListener(this, DestroyKingdom);
            CampaignEvents.OnClanDestroyedEvent.AddNonSerializedListener(this, DestroyClan);
            CampaignEvents.OnClanChangedKingdomEvent.AddNonSerializedListener(this, ChangedKingdom);
            CampaignEvents.OnMercenaryServiceStartedEvent.AddNonSerializedListener(this,
                (c, _) => RemoveFromKingdom(c, c.Kingdom, "Mercenary"));
            CampaignEvents.OnMercenaryServiceEndedEvent.AddNonSerializedListener(this, (c, _) => RefreshLeader(c));
            CampaignEvents.OnClanLeaderChangedEvent.AddNonSerializedListener(this,
                (previous, next) => RefreshLeader(next?.Clan ?? previous?.Clan));
            CampaignEvents.RulingClanChanged.AddNonSerializedListener(this, RulerChanged);
            CampaignEvents.KingdomDecisionConcluded.AddNonSerializedListener(this, (decision, _, involved) => EndElection(decision));
            CampaignEvents.KingdomDecisionCancelled.AddNonSerializedListener(this, (decision, _) => EndElection(decision));
        }

        /// <summary>Never call campaign APIs while native objects are still being deserialized.</summary>
        public override void SyncData(IDataStore store)
        {
            if (store.IsLoading)
            {
                _data = new BlocLedger();
                _store = null;
                _royal = null;
                _deferred.Clear();
                _log.Reset();
                _running = false;
            }
            try { _data.Sync(store); }
            catch (Exception ex)
            {
                PoliticalBlocDiagnostics.Error(null, ex);
                throw;
            }
        }

        /// <summary>Run the optional test reset once per loaded campaign, before final rulers reclaim their seats.</summary>
        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            if (_store != null) return;
            try
            {
                _log.Reset();
                _deferred.Clear();
                _store = PoliticalBlocService.StartSession(_data, BlocConfiguration.Current,
                    ModifiedPolitics.Utils.Settings.Instance?.DissolveAllBlocsOnStartup == true,
                    () => Clan.PlayerClan?.StringId);
                _royal = new RoyalBlocTransitionService(_store);
                Reconcile();
            }
            catch (Exception ex)
            {
                PoliticalBlocDiagnostics.Error(null, ex);
                throw;
            }
        }

        /// <summary>Use actual native membership on load and as a fallback, never as the primary lifecycle trigger.</summary>
        private void Reconcile()
        {
            var kingdoms = Kingdom.All.Where(k => !k.IsEliminated).ToDictionary(k => k.StringId);
            var clans = Clan.All.ToLookup(c => c.StringId);
            foreach (var id in _store.All.Select(b => b.KingdomId).Concat(_store.Transitions).Distinct().ToArray())
                if (!kingdoms.ContainsKey(id)) _store.Destroy(id);
            foreach (var b in _store.All)
            {
                var k = kingdoms[b.KingdomId];
                foreach (var id in _store.Members(b))
                {
                    var c = clans[id].SingleOrDefault();
                    if (!PoliticalBlocEligibilityModel.Valid(c, k))
                        _store.Remove(id, k.StringId, k.RulingClan?.StringId, "Cleanup");
                }
                bool royal = _store.Original(k.StringId) == b || b.LeaderClanId == k.RulingClan?.StringId;
                if (_store.TooSmall(b, royal)) _store.Dissolve(b, "Alone");
            }
            foreach (var k in kingdoms.Values)
                Handle(k, () => _royal.Resolve(k));
            _log.Flush(_store);
        }

        /// <summary>Native handlers must not propagate faults into the game action that raised an event.</summary>
        private void Handle(Kingdom k, Action apply)
        {
            if (_store == null) return;
            try { apply(); }
            catch (Exception ex) { PoliticalBlocDiagnostics.Error(k, ex); }
            finally { _log.Flush(_store); }
        }

        private void DestroyKingdom(Kingdom k) => Handle(k, () =>
        {
            _deferred.Remove(k);
            _store.Destroy(k.StringId);
            _log.Forget(k.StringId);
        });

        private void DestroyClan(Clan c)
        {
            if (_store == null || c == null) return;
            _store.ClearCooldown(c.StringId);
            RemoveFromKingdom(c, c.Kingdom, "Extinct");
        }

        private void RemoveFromKingdom(Clan c, Kingdom k, string reason)
        {
            if (_store == null || c == null) return;
            var bloc = _store.Find(c.StringId);
            if (bloc == null || k != null && k.StringId != bloc.KingdomId) return;
            k ??= Kingdom.All.FirstOrDefault(x => x.StringId == bloc.KingdomId);
            Handle(k, () =>
            {
                _store.Remove(c.StringId, bloc.KingdomId, k?.RulingClan?.StringId, reason);
                if (k != null && _store.Pending(k.StringId)) _deferred.Add(k);
            });
        }

        private void ChangedKingdom(Clan c, Kingdom oldKingdom, Kingdom newKingdom,
            ChangeKingdomAction.ChangeKingdomActionDetail detail, bool notify)
        {
            if (oldKingdom != null && oldKingdom != newKingdom) RemoveFromKingdom(c, oldKingdom, "Left");
            if (c?.IsUnderMercenaryService == true) RemoveFromKingdom(c, newKingdom, "Mercenary");
            if (newKingdom != null && newKingdom.RulingClan == c) RefreshLeader(c);
        }

        /// <summary>Hero attributes are transient weekly observations, so changing the leader never evicts a clan.</summary>
        private void RefreshLeader(Clan clan)
        {
            if (_store != null && clan?.Kingdom != null && clan.Kingdom.RulingClan == clan)
                _deferred.Add(clan.Kingdom);
        }

        private void RulerChanged(Kingdom k, Clan previous) => Handle(k, () =>
        {
            _royal.Changed(k, previous);
            _deferred.Add(k);
        });

        private void EndElection(KingdomDecision decision)
        {
            if (!(decision is KingSelectionKingdomDecision) || _store == null) return;
            var k = decision.Kingdom;
            Handle(k, () =>
            {
                _royal.Resolve(k, true);
                _deferred.Remove(k);
            });
        }

        /// <summary>Wait one campaign callback for creation and abdication actions to finish native writes.</summary>
        private void FlushTransitions(float dt)
        {
            if (_store == null || _deferred.Count == 0) return;
            var due = _deferred.ToArray();
            _deferred.Clear();
            foreach (var k in due) Handle(k, () => _royal.Resolve(k));
        }

        /// <summary>No catch-up or duplicate action after a same-week load. Keep unrelated realms independent.</summary>
        private void OnWeeklyTick()
        {
            if (_running || _store == null) return;
            _running = true;
            try
            {
                double days = Campaign.Current.Models.CampaignTimeModel.CampaignStartTime.ElapsedDaysUntilNow;
                if (!_data.TryBegin(checked((int)Math.Floor(days / CampaignTime.DaysInWeek)))) return;
                _store.Expire();
                Reconcile();
                foreach (var k in Kingdom.All.Where(k => !k.IsEliminated).ToArray())
                {
                    var week = _log.BeginWeek(k);
                    var ruler = k.RulingClan;
                    if (_store.Pending(k.StringId) || !PoliticalBlocEligibilityModel.Valid(ruler, k) ||
                        ruler.Leader?.IsAlive != true || _store.Find(ruler.StringId)?.LeaderClanId != ruler.StringId ||
                        k.UnresolvedDecisions.OfType<KingSelectionKingdomDecision>().Any())
                    {
                        week?.Skipped();
                        continue;
                    }
                    Handle(k, () =>
                    {
                        var observation = PoliticalBlocAiCoordinator.Capture(k, _store, week);
                        var engine = new BlocWeeklyEngine(observation, _store, BlocPolicies.Campaign(),
                            PoliticalBlocAiCoordinator.Shuffle, diagnostics: week);
                        int offerWeek = _data.LastWeek;
                        engine.Run(CampaignTime.Now, (player, offers, accept) =>
                            UI.BlocInvitationInquiry.Show(k, offers, leader =>
                            {
                                bool joined = false;
                                Handle(k, () =>
                                {
                                    if (_data.LastWeek == offerWeek && Clan.PlayerClan?.Kingdom == k &&
                                        Clan.PlayerClan.StringId == player && k.RulingClan == ruler && !k.IsEliminated)
                                        joined = accept(leader, CampaignTime.Now);
                                });
                                return joined;
                            }));
                        _log.Summary(k, _store, observation);
                    });
                }
            }
            catch (Exception ex) { PoliticalBlocDiagnostics.Error(null, ex); }
            finally { _running = false; }
        }
    }
}
