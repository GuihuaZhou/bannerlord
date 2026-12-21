// Kingdom weekly workflow shared by Campaign and offline fixtures. Only PoliticalBlocService writes records.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Diagnostics;
using ModifiedPolitics.PoliticalBloc.Models;
using ModifiedPolitics.PoliticalBloc.Services;
using TaleWorlds.CampaignSystem;
using static ModifiedPolitics.PoliticalBloc.Models.BlocJoinWillingnessModel;

namespace ModifiedPolitics.PoliticalBloc.Coordinators
{
    internal sealed class BlocWeekReport
    {
        public BlocScenario Start, End;
        public int Round, Calls, Selected, Failed, Created, Joined, Exited, Dissolved, Released, Verified, Unavailable;
        public int InitialFree, Founders, Conflicts, CounterCreated;
        public readonly HashSet<string> Unique = new HashSet<string>(StringComparer.Ordinal);
        public readonly SortedDictionary<string,int> Reasons = new SortedDictionary<string,int>(StringComparer.Ordinal);
        public readonly List<string> Departures = new List<string>();
        public readonly List<string> Foundings = new List<string>();
        public readonly List<string> Entrants = new List<string>();
        public readonly List<string> Reviewed = new List<string>();
        public readonly List<double> ExitAges = new List<double>();

        /// <summary>Counts evaluations, not successful writes.</summary>
        internal void Count(string reason)
        {
            Reasons.TryGetValue(reason, out int n);
            Reasons[reason] = n + 1;
            if (reason.Contains("Unavailable")) Unavailable++;
        }
    }

    internal sealed class BlocWeeklyEngine
    {
        private readonly PoliticalBlocService _store;
        private readonly Func<BlocInputs> _capture;
        private readonly Func<PoliticalBlocRecord,string,double> _age;
        private readonly PoliticalBlocDiagnostics _log;
        private readonly BlocWeekReport _report = new BlocWeekReport();
        private BlocInputs _x;
        private BlocScenario _current;

        /// <summary>Each instance represents exactly one kingdom and week, without global campaign state.</summary>
        public BlocWeeklyEngine(PoliticalBlocService store, Func<BlocInputs> capture,
            Func<PoliticalBlocRecord,string,double> age, PoliticalBlocDiagnostics log)
        {
            _store = store;
            _capture = capture;
            _age = age;
            _log = log;
        }

        private IEnumerable<PoliticalBlocRecord> Active => _store.Active.Where(b => b.KingdomId == _x.Kingdom)
            .OrderBy(b => b.BlocId, StringComparer.Ordinal);
        private bool Eligible(string id) => id != _x.Player && _x.Clans.TryGetValue(id, out var c) && !c.Opaque;
        private bool Free(string id) => Eligible(id) && _store.Independent(id) && _store.Remaining(id) == 0;

        /// <summary>Read the authoritative partition after every mutation. No stale dominant unit survives a refresh.</summary>
        private void Refresh()
        {
            foreach (var c in _x.Clans.Values) c.Cooldown = _store.Remaining(c.Id);
            _current = BlocScenarioModel.Evaluate(_x, Active.Select(b =>
                new BlocRoster(b.BlocId, b.LeaderClanId, _store.Members(b))).ToArray());
            if (_current.Error != null) _report.Count(_current.Error);
        }

        private ReviewPreview Preview(PoliticalBlocRecord b, string id)
        {
            bool loss = BlocRetentionModel.Loss(_current.Values[id].G, id == b.LeaderClanId, _current.Groups[b.BlocId].L);
            return _store.PreviewReview(b, id, _age(b,id), loss);
        }

        /// <summary>Never retry a preview mismatch. Only confirmed exits may change the recorded partition.</summary>
        private bool Apply(PoliticalBlocRecord b, ReviewPreview p)
        {
            if (!p.CanReview) return true;
            bool left = _store.Review(b, p.Id, p.Age, p.Loss, out int streak);
            if (_store.Rejection != null || left != p.ShouldExit || streak != p.Next)
            {
                _report.Count("ReviewMismatch");
                _log?.Mismatch(_x, b.LeaderClanId, p, left, streak, _store.Rejection);
                Refresh();
                return false;
            }
            _report.Reviewed.Add(p.Id);
            bool dissolved = left && !_store.Active.Contains(b);
            int released = dissolved ? _current.Groups[b.BlocId].Roster.Members.Length - 1 : 0;
            if (left)
            {
                _report.Departures.Add(p.Id);
                _report.ExitAges.Add(p.Age);
                _report.Exited++;
                if (dissolved) _report.Dissolved++;
                _report.Released += released;
            }
            _log?.Retention(_x, _current.Groups[b.BlocId], _current.Values[p.Id], p,
                left, dissolved, released);
            if (left) Refresh();
            return true;
        }

        /// <summary>Delay all survivor writes until the lowest-utility ordinary exits have settled.</summary>
        private void ReviewMembers()
        {
            foreach (var b in Active.ToArray())
            {
                int bound = _store.Members(b).Length;
                for (int i = 0; i < bound && _store.Active.Contains(b); i++)
                {
                    if (_current.Error != null) return;
                    var ordinary = _store.Members(b).Skip(1).Select(id => Preview(b,id)).ToArray();
                    var exit = ordinary.Where(p => p.ShouldExit).OrderBy(p => Order(_current.Values[p.Id].G))
                        .ThenBy(p => p.Id, StringComparer.Ordinal).FirstOrDefault();
                    if (exit != null)
                    {
                        if (!Apply(b, exit)) break;
                        continue;
                    }
                    var leader = Preview(b,b.LeaderClanId);
                    if (leader.ShouldExit) Apply(b,leader);
                    else foreach (var p in ordinary.Concat(new[] { leader }))
                        if (!Apply(b,p)) break;
                    break;
                }
            }
        }

        /// <summary>All directed offers compete together. Temporary keys are never published or allocated from the save sequence.</summary>
        private IEnumerable<BlocDecisionResult> Candidates()
        {
            var free = _x.Clans.Keys.Where(Free).ToArray();
            bool room = _store.HasRoom(_x.Kingdom);
            foreach (var a in free)
            {
                if (room)
                foreach (var l in free.Where(l => l != a))
                {
                    string path = _x.Clans[l].Founder ? "Founding" : "CounterFounding";
                    yield return Evaluate(_x, _current, path, a, l, "proposed:" + l + "/" + a);
                }
                foreach (var b in _current.Rosters)
                    yield return Evaluate(_x, _current, "Join", a, b.Leader, b.Key);
            }
        }

        /// <summary>Run the complete decision inside the service callback. Fresh input failure leaves sequence and records intact.</summary>
        private bool Commit(BlocDecisionResult offer, ref int sequence, CampaignTime now)
        {
            string applicant = offer.Applicant, leader = offer.Leader;
            var offerInputs = _x;
            BlocDecisionResult fresh = null;
            bool Approve(string[] members)
            {
                var old = _x;
                _x = _capture();
                Refresh();
                if (_current.Error != null || old.Kingdom != _x.Kingdom || !Free(applicant) || !Eligible(leader)) return false;
                if (offer.Founding && (!Free(leader) || !_store.HasRoom(_x.Kingdom))) return false;
                if (!offer.Founding && (!_current.Groups.TryGetValue(offer.Key, out var group) ||
                    !members.SequenceEqual(group.Roster.Members))) return false;
                fresh = Evaluate(_x, _current, offer.Path, applicant, leader, offer.Key);
                fresh.ApplicantRank = offer.ApplicantRank;
                fresh.LeaderRank = offer.LeaderRank;
                _report.Calls++;
                return fresh.Accepted;
            }
            bool success = offer.Founding
                ? _store.TryCreateBloc(_x.Kingdom, leader, applicant, now, ref sequence, Eligible,
                    id => _x.Clans[id].Founder == (offer.Path == "Founding"), Approve)
                : _store.TryJoinBloc(Active.SingleOrDefault(b => b.BlocId == offer.Key), _x.Kingdom, applicant, now, Eligible, Approve);
            if (!success)
            {
                _report.Failed++;
                _report.Count(fresh?.Reason ?? _store.Rejection ?? "RecheckRejected");
                if (fresh != null && !fresh.Accepted) _log?.Decision(_x, fresh, _report.Round, true, true);
                else _log?.Rejected(offerInputs, offer, _x.Error ?? _store.Rejection ?? "RecheckRejected");
                return false;
            }
            _report.Verified++;
            _report.Entrants.Add(applicant);
            if (offer.Founding)
            {
                _report.Created++;
                if (offer.Path == "CounterFounding") _report.CounterCreated++;
                _report.Foundings.Add(leader + "/" + applicant);
                _report.Entrants.Add(leader);
            }
            else _report.Joined++;
            _log?.Decision(_x, fresh, _report.Round, true, true);
            Refresh();
            _log?.Committed(_x, fresh, _current);
            return true;
        }

        /// <summary>Bound successes by free clans. A failed key is exhausted until a real partition change.</summary>
        public BlocWeekReport Run(ref int sequence, CampaignTime now, double time)
        {
            _x = _capture();
            Refresh();
            _report.Start = _current;
            _report.Conflicts = _x.Clans.Values.Count(c => c.Opaque);
            _report.Founders = _x.Clans.Values.Count(c => c.Founder && Free(c.Id));
            if (_current.Error == null) ReviewMembers();
            int n = _x.Clans.Count;
            _report.InitialFree = _x.Clans.Keys.Count(Free);
            var failed = new HashSet<string>(StringComparer.Ordinal);
            int attempts = (_report.InitialFree + 1) * (1 + n * (n + PoliticalBlocRules.MaxBlocCount));
            while (_current.Error == null && _report.Verified < _report.InitialFree && attempts-- > 0)
            {
                _report.Round++;
                var choices = Candidates().Where(d => !failed.Contains(d.Identity)).ToArray();
                var best = Select(_x, choices);
                foreach (var d in choices)
                {
                    _report.Unique.Add(d.Identity);
                    _report.Calls++;
                    if (!d.Accepted) _report.Count(d.Reason + (d.Detail == null ? "" : "/" + d.Detail));
                    _log?.Decision(_x, d, _report.Round, d == best, false);
                }
                if (best == null) break;
                _report.Selected++;
                if (Commit(best, ref sequence, now)) failed.Clear();
                else failed.Add(best.Identity);
            }
            _report.End = _current;
            _log?.Incomplete(_x, _report);
            return _report;
        }
    }
}
