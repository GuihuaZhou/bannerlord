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
        private BlocDecisionResult Evaluate(string stage, BlocContext context, Func<BlocContext, BlocDecisionResult> decision)
        {
            var relation = _models.Relations.Evaluate(context, leaderOnly: stage != "Join");
            context = context.WithRelation(relation);
            context.TracePairs = _week?.Detailed == true;
            var result = relation.Veto ?? decision(context);
            _week?.Decision(stage, context, relation, result);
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
                    var invitation = Evaluate("Invite", c, _models.Admission.Evaluate);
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
                    var result = Evaluate("Join", c, _models.Join.Evaluate);
                    if (result.IsWilling) ranked.Add((t, result.Score.Value));
                }
                _offers[id] = ranked.OrderByDescending(r => r.Score).ThenBy(r => r.Target.Leader, StringComparer.Ordinal)
                    .Select(r => r.Target).ToList();
                _week?.Ranked(id, _offers[id]);
            }
        }

        /// <summary>Resolve a frozen offer by leader. Late responses join the real organization, even at the seat cap.</summary>
        private bool Commit(string id, BlocTarget t, CampaignTime now)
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
            bool Current() => Free(id) && Valid(id) && target.Members.All(Valid) &&
                (b == null ? Founder(t.Leader) : _store.Find(t.Leader) == b && _store.Members(b).SequenceEqual(target.Members));
            if (!Current())
            {
                _week?.Failed(id, t.Leader, "LostMember");
                return false;
            }
            var context = Context(id, target);
            var accept = Evaluate("Confirm", context, _models.Admission.Evaluate);
            if (!accept.IsWilling) return false;
            bool admitted = _store.TryAdmit(Kingdom, t.Leader, id, b, now, Current);
            if (admitted) _week?.Admitted(id, t.Leader, b == null);
            else _week?.Failed(id, t.Leader, "FailedWrite");
            return admitted;
        }

        /// <summary>Consume two independent shuffles. No retry of personal intent or global matching.</summary>
        internal void Run(CampaignTime now)
        {
            if (_store.Pending(Kingdom)) return;
            _week?.Start(_realm, _store);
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
                    {
                        _week?.Failed(id, choices[i + 1].Leader, "Retry");
                        _trace?.Invoke("Fallback", id, choices[i + 1].Leader, BlocDecisionResult.Block("PreviousFailed"));
                    }
                    else _week?.Failed(id, null, "NoMatch");
                }
            }
            _week?.Finish(_realm, _store);
        }
    }
}
