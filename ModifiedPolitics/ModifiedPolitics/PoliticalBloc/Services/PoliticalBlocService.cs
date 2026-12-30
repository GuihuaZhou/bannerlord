// The only writer of campaign rosters. No native callbacks or logging in a membership transaction.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Config;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Persistence;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.PoliticalBloc.Services
{
    internal enum Change { Founded, Joined, Withdrew, Removed, Dissolved, Crown }
    internal sealed class BlocChange
    {
        internal Change Kind;
        internal string Realm, Clan, Leader, Reason;
        internal int Weeks;
    }

    internal sealed class PoliticalBlocService
    {
        private readonly BlocLedger _data;
        private readonly Dictionary<string, PoliticalBlocRecord> _byClan = new Dictionary<string, PoliticalBlocRecord>();
        private readonly List<BlocChange> _changes = new List<BlocChange>();
        internal readonly BlocConfiguration Rules;
        private readonly Func<string> _playerId;

        /// <summary>Rebuild one index from authoritative rows. Do not silently choose between conflicting memberships.</summary>
        internal PoliticalBlocService(BlocLedger data, BlocConfiguration rules, Func<string> playerId = null)
        {
            _playerId = playerId;
            _data = data;
            Rules = rules;
            var ids = data.Blocs.ToDictionary(b => b.BlocId, StringComparer.Ordinal);
            var pending = data.Pending.ToDictionary(p => p.KingdomId);
            foreach (var p in pending.Values)
                if (p.OriginalBlocId != null && (!ids.TryGetValue(p.OriginalBlocId, out var original)
                    || original.KingdomId != p.KingdomId)) throw new InvalidDataException("Invalid royal transition");
            foreach (var m in data.Members)
            {
                if (string.IsNullOrWhiteSpace(m.ClanId) || !ids.TryGetValue(m.BlocId, out var b))
                    throw new InvalidDataException("Invalid membership");
                _byClan.Add(m.ClanId, b);
            }
            var cooling = new HashSet<string>();
            foreach (var row in data.Cooldowns)
                if (string.IsNullOrWhiteSpace(row.ClanId) || row.UntilWeek < 0 || !cooling.Add(row.ClanId) ||
                    row.UntilWeek > data.LastWeek && Find(row.ClanId) != null)
                    throw new InvalidDataException("Invalid political bloc cooldown");
            foreach (var b in data.Blocs)
                if (string.IsNullOrWhiteSpace(b.KingdomId) || string.IsNullOrWhiteSpace(b.BlocId) ||
                    (b.LeaderClanId == null ? Original(b.KingdomId) != b : Find(b.LeaderClanId) != b))
                    throw new InvalidDataException("Invalid leader membership");
        }

        /// <summary>Validate loaded rows before a test reset. Normal dissolution removes memberships and
        /// invalidates former royal anchors without adding cooldowns or resetting the weekly clock.</summary>
        internal static PoliticalBlocService StartSession(BlocLedger data, BlocConfiguration rules, bool resetOnLaunch,
            Func<string> playerId = null)
        {
            var service = new PoliticalBlocService(data, rules, playerId);
            if (resetOnLaunch)
                foreach (var bloc in service.All)
                    service.Dissolve(bloc, "ValidationReset");
            return service;
        }

        internal PoliticalBlocRecord[] All => _data.Blocs.ToArray();
        internal PoliticalBlocRecord[] In(string k) => _data.Blocs.Where(b => b.KingdomId == k).ToArray();
        internal string[] Transitions => _data.Pending.Select(p => p.KingdomId).ToArray();
        internal bool Pending(string k) => _data.Pending.Any(p => p.KingdomId == k);
        /// <summary>Return only the organization anchored to a pending royal succession.</summary>
        internal PoliticalBlocRecord Original(string k)
        {
            string id = _data.Pending.FirstOrDefault(p => p.KingdomId == k)?.OriginalBlocId;
            return _data.Blocs.FirstOrDefault(b => b.BlocId == id);
        }
        internal PoliticalBlocRecord Find(string id) => id != null && _byClan.TryGetValue(id, out var b) ? b : null;
        internal string[] Members(PoliticalBlocRecord b) => _data.Members.Where(m => m.BlocId == b.BlocId)
            .Select(m => m.ClanId).OrderByDescending(c => c == b.LeaderClanId).ThenBy(c => c, StringComparer.Ordinal).ToArray();
        internal bool HasRoom(string k) => In(k).Length < Rules.Limit;
        internal bool Cooling(string id) => _data.Cooldowns.Any(c => c.ClanId == id && c.UntilWeek > _data.LastWeek);
        internal bool Free(string id) => !string.IsNullOrWhiteSpace(id) && Find(id) == null && !Cooling(id);
        /// <summary>Reopen eligibility in the first week outside the cooling period.</summary>
        internal void Expire() => _data.Cooldowns.RemoveAll(c => c.UntilWeek <= _data.LastWeek);
        /// <summary>Extinction or mandatory royal succession ends this clan's restriction.</summary>
        internal void ClearCooldown(string id) => _data.Cooldowns.RemoveAll(c => c.ClanId == id);

        /// <summary>Drain committed changes after the write sequence, even when diagnostics are disabled.</summary>
        internal BlocChange[] Drain()
        {
            var events = _changes.ToArray();
            _changes.Clear();
            return events;
        }

        private void Note(PoliticalBlocRecord b, Change kind, string id, string reason = null, int weeks = 0) =>
            _changes.Add(new BlocChange { Realm = b.KingdomId, Clan = id, Leader = b.LeaderClanId, Kind = kind,
                Reason = reason, Weeks = weeks });

        private void Attach(PoliticalBlocRecord b, string id, CampaignTime now)
        {
            _data.Members.Add(new PoliticalBlocMembershipRecord { BlocId = b.BlocId, ClanId = id, JoinedAt = now });
            _byClan.Add(id, b);
        }

        private void Detach(PoliticalBlocRecord b, string id)
        {
            _data.Members.RemoveAll(m => m.BlocId == b.BlocId && m.ClanId == id);
            _byClan.Remove(id);
        }

        private PoliticalBlocRecord Create(string k, string leader, CampaignTime now)
        {
            string key;
            do
            {
                key = "bloc2_" + _data.Sequence.ToString(CultureInfo.InvariantCulture);
                _data.Sequence = checked(_data.Sequence + 1);
            } while (_data.Blocs.Any(x => x.BlocId == key));
            var b = new PoliticalBlocRecord { KingdomId = k, LeaderClanId = leader, BlocId = key, CreatedAt = now };
            _data.Blocs.Add(b);
            Attach(b, leader, now);
            return b;
        }

        /// <summary>Royal seats (including a pending succession) and player-led factions may stand alone.
        /// Former royal seats are evaluated as ordinary factions once succession is resolved.</summary>
        internal bool TooSmall(PoliticalBlocRecord bloc, bool royal = false) =>
            !royal && (bloc.LeaderClanId == null ||
                (bloc.LeaderClanId != _playerId?.Invoke() && Members(bloc).Length < 2));

        /// <summary>Only an explicit player action may create a non-royal singleton.</summary>
        internal bool TryCreatePlayerBloc(string kingdom, string leader, CampaignTime now)
        {
            if (leader != _playerId?.Invoke() || !Free(leader) || Pending(kingdom) || !HasRoom(kingdom)) return false;
            Note(Create(kingdom, leader, now), Change.Founded, leader);
            return true;
        }

        /// <summary>For AI founders only the first confirmed pair consumes a seat.</summary>
        internal bool TryAdmit(string k, string leader, string clan, PoliticalBlocRecord target, CampaignTime now,
            Func<bool> stillEligible)
        {
            if (leader == clan || Pending(k) || !Free(clan) || !stillEligible()) return false;
            if (target == null)
            {
                if (!HasRoom(k) || !Free(leader)) return false;
                target = Create(k, leader, now);
                Attach(target, clan, now);
                Note(target, Change.Founded, clan);
            }
            else
            {
                if (Find(leader) != target || target.KingdomId != k || target.LeaderClanId != leader) return false;
                Attach(target, clan, now);
                Note(target, Change.Joined, clan);
            }
            return true;
        }

        /// <summary>Remove a whole organization without assigning involuntary cooldowns.</summary>
        internal void Dissolve(PoliticalBlocRecord b, string reason)
        {
            if (!_data.Blocs.Remove(b)) return;
            foreach (var id in Members(b)) Detach(b, id);
            foreach (var p in _data.Pending.Where(p => p.OriginalBlocId == b.BlocId)) p.OriginalBlocId = null;
            Note(b, Change.Dissolved, b.LeaderClanId, reason);
        }

        /// <summary>Only the initiator receives a cooldown. The royal seat may have no ordinary members.</summary>
        internal void Withdraw(string clan, string ruler, string reason)
        {
            var b = Find(clan);
            if (b == null || b.LeaderClanId == clan) return;
            int until = checked(_data.LastWeek + Rules.Cooldown);
            Note(b, Change.Withdrew, clan, reason, Rules.Cooldown);
            Detach(b, clan);
            if (Rules.Cooldown > 0)
                _data.Cooldowns.Add(new PoliticalBlocCooldownRecord { ClanId = clan, UntilWeek = until });
            if (TooSmall(b, royal: b.LeaderClanId == ruler)) Dissolve(b, "Alone");
        }

        /// <summary>Preserve the old royal organization through temporary appointments and save/load.</summary>
        internal void BeginTransition(string k, string oldRuler)
        {
            if (Pending(k)) return;
            var b = Find(oldRuler);
            _data.Pending.Add(new RoyalTransitionRecord { KingdomId = k,
                OriginalBlocId = b != null && b.KingdomId == k && b.LeaderClanId == oldRuler ? b.BlocId : null });
        }

        /// <summary>An event can precede the native elimination flag. Never infer membership from current faction alone.</summary>
        internal void Remove(string id, string k, string ruler, string reason)
        {
            var b = Find(id);
            if (b == null || b.KingdomId != k) return;
            bool royal = Pending(k) ? Original(k) == b : b.LeaderClanId == ruler;
            if (b.LeaderClanId == id && !royal) { Dissolve(b, reason); return; }
            Note(b, Change.Removed, id, reason);
            if (b.LeaderClanId == id)
            {
                BeginTransition(k, id);
                b.LeaderClanId = null;
            }
            Detach(b, id);
            if (TooSmall(b, royal)) Dissolve(b, "Alone");
        }

        /// <summary>Transfer the crown without reading a temporary ruler as the former owner or taking a fifth slot.</summary>
        internal void Settle(string k, string ruler, CampaignTime now)
        {
            var old = Original(k);
            var current = Find(ruler);
            if (string.IsNullOrWhiteSpace(ruler) || current != null && current.KingdomId != k) return;
            if (current != null && current.LeaderClanId == ruler)
            {
                if (old != current)
                {
                    if (old != null && TooSmall(old)) Dissolve(old, "Succession");
                    if (Pending(k)) Note(current, Change.Crown, ruler);
                }
            }
            else
            {
                if (old == null && !HasRoom(k) && (current == null || Members(current).Length > 2 ||
                    current.LeaderClanId == _playerId?.Invoke()))
                    throw new InvalidOperationException("No royal seat available");
                if (current != null && current != old)
                {
                    Detach(current, ruler);
                    if (TooSmall(current)) Dissolve(current, "Alone");
                }
                if (old == null) old = Create(k, ruler, now);
                else
                {
                    if (current != old) Attach(old, ruler, now);
                    old.LeaderClanId = ruler;
                }
                Note(old, Change.Crown, ruler);
            }
            ClearCooldown(ruler);
            _data.Pending.RemoveAll(p => p.KingdomId == k);
        }

        /// <summary>Loss of a realm is terminal, including during a pending election.</summary>
        internal void Destroy(string k)
        {
            foreach (var b in In(k)) Dissolve(b, "RealmGone");
            _data.Pending.RemoveAll(p => p.KingdomId == k);
        }
    }
}
