// One pass over immutable weekly preferences. The ledger remains live for every relationship and slot check.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Diagnostics;
using ModifiedPolitics.PoliticalBloc.Models;
using ModifiedPolitics.PoliticalBloc.Services;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.PoliticalBloc.Coordinators
{
    internal sealed class BlocWeeklyEngine
    {
        private readonly RealmObservation _realm;
        private readonly PoliticalBlocService _store;
        private readonly BlocPolicies _models;
        private readonly Action<string[]> _shuffle;
        private readonly Action<string, string, string, BlocDecisionResult> _trace;
        private readonly BlocWeekDiagnostics _week;
        private string Kingdom => _realm.Kingdom;
        private readonly Dictionary<string, Intention> _intent = new Dictionary<string, Intention>();
        private readonly Dictionary<string, List<BlocTarget>> _offers = new Dictionary<string, List<BlocTarget>>();

        internal BlocWeeklyEngine(RealmObservation realm, PoliticalBlocService store, BlocPolicies models,
            Action<string[]> shuffle, Action<string,string,string,BlocDecisionResult> trace = null,
            BlocWeekDiagnostics diagnostics = null)
        {
            _realm = realm;
            _store = store;
            _models = models;
            _shuffle = shuffle;
            _trace = trace;
            _week = diagnostics;
        }

        private bool Free(string id) => _store.Free(id) && _realm.Available(id) && !_realm.Clans[id].Player;
        private bool Valid(string id) => _realm.Available(id) && (_realm.StillMember?.Invoke(id) ?? true);
        private bool Founder(string id) => Free(id) && _intent.TryGetValue(id, out var action) &&
            action == Intention.FoundBloc && PoliticalBlocEligibilityModel.Founder(_realm.Clans[id], _store.Rules, _store.HasRoom(Kingdom));
        private double IndependentPower() => _realm.Clans.Values.Where(c => _store.Find(c.Id) == null).Sum(c => c.Power);

        private BlocContext Context(string id, BlocTarget target)
        {
            var clan = _realm.Clans[id];
            var fraction = _store.Find(id) == null ? BlocExpansionModel.IndependentFraction(clan.Power, IndependentPower()) : 0;
            return new BlocContext(_realm, clan, target, _store.Rules, fraction);
        }

        /// <summary>Applicants check the entire bloc. Invitations and live confirmations only check its leader.</summary>
        private BlocDecisionResult Evaluate(string stage, BlocContext context)
        {
            context.TracePairs = _week?.Detailed == true;
            var (evaluated, result) = _models.Assess(context, applicant: stage == "Join");
            _week?.Decision(stage, evaluated, evaluated.Relation, result);
            _trace?.Invoke(stage, context.Applicant.Id, context.Target.Leader, result);
            return result;
        }

        /// <summary>Each original non-leader gets at most one turn, using the surviving roster.</summary>
        private void ReviewMembers()
        {
            var ids = _store.In(Kingdom).SelectMany(b => _store.Members(b).Where(id => id != b.LeaderClanId))
                .Where(id => _realm.Available(id) && !_realm.Clans[id].Player).OrderBy(s => s, StringComparer.Ordinal).ToArray();
            _shuffle(ids);
            foreach (var id in ids)
            {
                var b = _store.Find(id);
                if (b == null || b.LeaderClanId == id) continue;
                var ctx = Context(id, new BlocTarget(b.LeaderClanId, _store.Members(b), false));
                var relation = _models.Relations.Evaluate(ctx);
                _week?.Review(ctx, relation);
                var gate = relation.Veto;
                if (gate != null) _trace?.Invoke("Review", id, b.LeaderClanId, gate);
                if (gate?.State == Assessment.Ineligible)
                    _store.Withdraw(id, _realm.Ruler, gate.Reason);
            }
        }

        /// <summary>Freeze exactly one action per free AI clan before building any target lists.</summary>
        private void CollectIntent()
        {
            double total = IndependentPower();
            foreach (string id in _realm.Clans.Keys.Where(Free).OrderBy(x => x, StringComparer.Ordinal))
            {
                var c = _realm.Clans[id];
                bool room = _store.HasRoom(Kingdom);
                var result = _models.Intent.Evaluate(c, _store.Rules, room,
                    BlocExpansionModel.IndependentFraction(c.Power, total));
                _week?.Choice(c, result, _store.Rules, room);
                _trace?.Invoke("Intent", id, null, result);
                if (!result.IsWilling || !result.Intent.HasValue) continue;
                _intent.Add(id, result.Intent.Value);
                if (result.Intent == Intention.SeekMembership) _offers.Add(id, new List<BlocTarget>());
            }
        }

        /// <summary>No one holds a seat during invitation or scoring. No new target is introduced after ranking.</summary>
        private void Rank()
        {
            foreach (var creator in _intent.Where(p => p.Value == Intention.FoundBloc).Select(p => p.Key))
            {
                var target = new BlocTarget(creator, new[] { creator }, true);
                foreach (string id in _offers.Keys)
                {
                    var c = Context(id, target);
                    var invitation = Evaluate("Invite", c);
                    if (invitation.IsWilling) _offers[id].Add(target);
                }
            }

            var current = _store.In(Kingdom).Select(b => new BlocTarget(b.LeaderClanId, _store.Members(b), false)).ToArray();
            // Existing AI leaders may recruit non-applicants. Seekers retain passive access
            // to every bloc, including those led by the player. Rank each pair only once.
            foreach (var id in _intent.Keys)
            {
                bool seeking = _intent[id] == Intention.SeekMembership;
                var choices = seeking ? _offers[id] : new List<BlocTarget>();
                foreach (var target in current)
                {
                    if (!Valid(target.Leader)) continue;
                    bool invited = !_realm.Clans[target.Leader].Player &&
                        Evaluate("Invite", Context(id, target)).IsWilling;
                    if (seeking || invited) choices.Add(target);
                }
                if (!seeking && choices.Count > 0) _offers.Add(id, choices);
            }

            foreach (var id in _offers.Keys.ToArray())
            {
                var ranked = new List<(BlocTarget Target, double Score)>();
                foreach (var t in _offers[id])
                {
                    var c = Context(id, t);
                    var result = Evaluate("Join", c);
                    if (result.IsWilling) ranked.Add((t, result.Score.Value));
                }
                _offers[id] = ranked.OrderByDescending(r => r.Score).ThenBy(r => r.Target.Leader, StringComparer.Ordinal)
                    .Select(r => r.Target).ToList();
                _week?.Ranked(id, _offers[id]);
            }
        }

        /// <summary>Resolve a frozen offer by leader. Late responses join the real organization, even at the seat cap.</summary>
        private bool Commit(string id, BlocTarget t, CampaignTime now, bool playerConsent = false)
        {
            var b = _store.Find(t.Leader);
            if (b == null && (!t.Invitation || !Founder(t.Leader)))
            {
                _week?.Failed(id, t.Leader, !t.Invitation ? "LostTarget" :
                    _store.HasRoom(Kingdom) ? "LostFounder" : "LostSeat");
                _trace?.Invoke("Confirm", id, t.Leader, BlocDecisionResult.Block("CannotFound"));
                return false;
            }
            if (b != null && (b.LeaderClanId != t.Leader || b.KingdomId != Kingdom))
            {
                _week?.Failed(id, t.Leader, "LostTarget");
                return false;
            }
            var target = b == null ? t : new BlocTarget(b.LeaderClanId, _store.Members(b), false);
            bool Current() => _store.Free(id) && Valid(id) && _realm.Clans[id].Player == playerConsent && target.Members.All(Valid) &&
                (b == null ? Founder(t.Leader) : _store.Find(t.Leader) == b && _store.Members(b).SequenceEqual(target.Members));
            if (!Current())
            {
                _week?.Failed(id, t.Leader, "LostMember");
                return false;
            }
            var context = Context(id, target);
            var accept = Evaluate("Confirm", context);
            if (!accept.IsWilling) return false;
            bool admitted = _store.TryAdmit(Kingdom, t.Leader, id, b, now, Current);
            if (admitted) _week?.Admitted(id, t.Leader, b == null);
            else _week?.Failed(id, t.Leader, "FailedWrite");
            return admitted;
        }

        /// <summary>Resolve founding races before showing offers. Bind replies to the same bloc instance.</summary>
        private void Present(string id, List<BlocTarget> offers,
            Action<string, BlocTarget[], Func<string, CampaignTime, bool>> show)
        {
            var choices = new Dictionary<string, BlocTarget>();
            foreach (var t in offers)
            {
                var bloc = _store.Find(t.Leader);
                if (bloc == null && t.Invitation && Founder(t.Leader)) choices.Add(t.Leader, t);
                else if (bloc?.LeaderClanId == t.Leader && bloc.KingdomId == Kingdom)
                    choices.Add(t.Leader, new BlocTarget(t.Leader, _store.Members(bloc), false));
            }
            if (choices.Count == 0) return;
            var originals = choices.Keys.ToDictionary(l => l, l => _store.Find(l));
            bool answered = false;
            show(id, choices.Values.ToArray(), (leader, time) =>
            {
                if (answered || leader == null || !choices.TryGetValue(leader, out var choice)) return false;
                answered = true;
                return _store.Find(leader) == originals[leader] && Commit(id, choice, time, playerConsent: true);
            });
        }

        /// <summary>Freeze all invitations and rankings before settling any clan.</summary>
        internal void Run(CampaignTime now,
            Action<string, BlocTarget[], Func<string, CampaignTime, bool>> show = null)
        {
            if (_store.Pending(Kingdom)) return;
            _week?.Start(_realm, _store);
            ReviewMembers();
            CollectIntent();
            Rank();
            var player = show == null ? null : _realm.Clans.Values.FirstOrDefault(c =>
                c.Player && _store.Free(c.Id) && Valid(c.Id));
            var invitations = new List<BlocTarget>();
            if (player != null)
            {
                var candidates = _store.In(Kingdom).Select(b =>
                    new BlocTarget(b.LeaderClanId, _store.Members(b), false))
                    .Concat(_intent.Keys.Where(Founder).Select(l => new BlocTarget(l, new[] { l }, true)));
                foreach (var t in candidates)
                    if (Valid(t.Leader) && !_realm.Clans[t.Leader].Player &&
                        Evaluate("Invite", Context(player.Id, t)).IsWilling) invitations.Add(t);
            }
            var applicants = _offers.Keys.Where(id => _intent[id] == Intention.SeekMembership || _offers[id].Count > 0)
                .OrderBy(id => id, StringComparer.Ordinal).ToArray();
            _shuffle(applicants);
            foreach (var id in applicants)
            {
                if (!Free(id)) continue; // An earlier response may have established this founder's bloc.
                var choices = _offers[id];
                for (int i = 0; i < choices.Count; i++)
                {
                    if (Commit(id, choices[i], now)) break;
                    if (i + 1 < choices.Count)
                    {
                        _week?.Failed(id, choices[i + 1].Leader, "Retry");
                        _trace?.Invoke("Fallback", id, choices[i + 1].Leader, BlocDecisionResult.Block("PreviousFailed"));
                    }
                    else _week?.Failed(id, null, "NoMatch");
                }
            }
            _week?.Finish(_realm, _store);
            if (invitations.Count > 0) Present(player.Id, invitations, show);
        }
    }
}
