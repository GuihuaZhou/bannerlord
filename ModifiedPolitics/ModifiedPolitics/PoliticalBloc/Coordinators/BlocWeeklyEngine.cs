// One pass over immutable weekly preferences. The ledger remains live for every relationship and slot check.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Domain;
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
        private string Kingdom => _realm.Kingdom;
        private readonly Dictionary<string, Intention> _intent = new Dictionary<string, Intention>();
        private readonly Dictionary<string, List<BlocTarget>> _offers = new Dictionary<string, List<BlocTarget>>();

        internal BlocWeeklyEngine(RealmObservation realm, PoliticalBlocService store, BlocPolicies models,
            Action<string[]> shuffle, Action<string,string,string,BlocDecisionResult> trace = null)
        {
            _realm = realm;
            _store = store;
            _models = models;
            _shuffle = shuffle;
            _trace = trace;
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

        /// <summary>Pass both relationship values to the scoring model after the two vetoes.</summary>
        private BlocDecisionResult Evaluate(BlocContext context, Func<BlocContext, BlocDecisionResult> decision)
        {
            var relation = _models.Relations.Evaluate(context);
            return relation.Veto ?? decision(context.WithRelation(relation));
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
                var gate = _models.Relations.Check(ctx);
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
                var result = _models.Intent.Evaluate(c, _store.Rules, _store.HasRoom(Kingdom),
                    BlocExpansionModel.IndependentFraction(c.Power, total));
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
                    var invitation = Evaluate(c, _models.Admission.Evaluate);
                    _trace?.Invoke("Invite", id, creator, invitation);
                    if (invitation.IsWilling) _offers[id].Add(target);
                }
            }

            var current = _store.In(Kingdom).Select(b => new BlocTarget(b.LeaderClanId, _store.Members(b), false)).ToArray();
            foreach (var id in _offers.Keys.ToArray())
            {
                var ranked = new List<(BlocTarget Target, double Score)>();
                foreach (var t in _offers[id].Concat(current))
                {
                    var c = Context(id, t);
                    var result = Evaluate(c, _models.Join.Evaluate);
                    _trace?.Invoke("Join", id, t.Leader, result);
                    if (result.IsWilling) ranked.Add((t, result.Score.Value));
                }
                _offers[id] = ranked.OrderByDescending(r => r.Score).ThenBy(r => r.Target.Leader, StringComparer.Ordinal)
                    .Select(r => r.Target).ToList();
            }
        }

        /// <summary>Resolve a frozen offer by leader. Late responses join the real organization, even at the seat cap.</summary>
        private bool Commit(string id, BlocTarget t, CampaignTime now)
        {
            var b = _store.Find(t.Leader);
            if (b == null && (!t.Invitation || !Founder(t.Leader)))
            {
                _trace?.Invoke("Confirm", id, t.Leader, BlocDecisionResult.Block("CannotFound"));
                return false;
            }
            if (b != null && (b.LeaderClanId != t.Leader || b.KingdomId != Kingdom)) return false;
            var target = b == null ? t : new BlocTarget(b.LeaderClanId, _store.Members(b), false);
            bool Current() => Free(id) && Valid(id) && target.Members.All(Valid) &&
                (b == null ? Founder(t.Leader) : _store.Find(t.Leader) == b && _store.Members(b).SequenceEqual(target.Members));
            if (!Current()) return false;
            var context = Context(id, target);
            var accept = Evaluate(context, _models.Admission.Evaluate);
            _trace?.Invoke("Confirm", id, t.Leader, accept);
            return accept.IsWilling && _store.TryAdmit(Kingdom, t.Leader, id, b, now, Current);
        }

        /// <summary>Consume two independent shuffles. No retry of personal intent or global matching.</summary>
        internal void Run(CampaignTime now)
        {
            if (_store.Pending(Kingdom)) return;
            ReviewMembers();
            CollectIntent();
            Rank();
            var applicants = _offers.Keys.OrderBy(id => id, StringComparer.Ordinal).ToArray();
            _shuffle(applicants);
            foreach (var id in applicants)
            {
                var choices = _offers[id];
                for (int i = 0; i < choices.Count; i++)
                {
                    if (Commit(id, choices[i], now)) break;
                    if (i + 1 < choices.Count)
                        _trace?.Invoke("Fallback", id, choices[i + 1].Leader, BlocDecisionResult.Block("PreviousFailed"));
                }
            }
        }
    }
}
