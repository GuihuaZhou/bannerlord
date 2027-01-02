// Campaign-owned authoritative negotiation journal. Additive XML preserves existing save identities and keys.
// Reservations are derived from live contracts; payment receipts are published before native callbacks.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Models;

namespace ModifiedPolitics.SettlementAllocation.Persistence
{
    internal sealed class NegotiationJournal
    {
        private XElement _root = new XElement("negotiations", new XAttribute("next", 0));
        internal IEnumerable<XElement> Entries => _root.Elements("agreement");
        internal IEnumerable<XElement> ActiveIssues => _root.Elements("issue").Where(e => (bool)e.Attribute("active"));
        internal event Action<string[], string[]> SupportChanged;

        /// <summary>Notify once after a formal transition, including displaced agreements.
        /// Pass affected issues and parties together without exposing mutable records.</summary>
        private void NotifySupport(IEnumerable<XElement> clauses)
        {
            if (SupportChanged == null) return;
            var issues = new HashSet<string>();
            var parties = new HashSet<string>();
            foreach (var clause in clauses)
            {
                issues.Add(((string)clause.Attribute("meeting")).Split(':')[0]);
                parties.Add((string)clause.Attribute("voter"));
                parties.Add((string)clause.Attribute("candidate"));
            }
            if (issues.Count != 0) SupportChanged(issues.ToArray(), parties.ToArray());
        }
        internal string Export() => _root.ToString(SaveOptions.DisableFormatting);
        /// <summary>Parse into a replacement before publishing. Malformed data is never silently erased.</summary>
        internal void Import(string data) => _root = string.IsNullOrEmpty(data)
            ? new XElement("negotiations", new XAttribute("next", 0)) : XElement.Parse(data);
        private string Next()
        {
            long next = checked((long)_root.Attribute("next") + 1);
            _root.SetAttributeValue("next", next);
            return next.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Each admission has a fresh saved identity, even when the same fief is conquered again.</summary>
        internal string Issue(string realm, string site)
        {
            var issue = _root.Elements("issue").SingleOrDefault(e => (string)e.Attribute("realm") == realm &&
                (string)e.Attribute("site") == site && (bool)e.Attribute("active"));
            if (issue != null) return (string)issue.Attribute("id");
            issue = new XElement("issue", new XAttribute("id", Next()), new XAttribute("realm", realm),
                new XAttribute("site", site), new XAttribute("active", true));
            _root.Add(issue);
            return (string)issue.Attribute("id");
        }

        internal static AgreementState State(XElement e) => (AgreementState)Enum.Parse(typeof(AgreementState), (string)e.Attribute("state"));
        internal static bool Live(XElement e) => State(e) == AgreementState.Proposed || State(e) == AgreementState.Accepted || State(e) == AgreementState.Paying;
        internal static bool Mutable(XElement e) => State(e) == AgreementState.Accepted && e.Elements("support").All(s => s.Attribute("met") == null);
        internal static int Remaining(XElement e) => (int)e.Attribute("amount") - (int)e.Attribute("paid");
        internal XElement Find(string id) => Entries.Single(e => (string)e.Attribute("id") == id);

        /// <summary>Pending submissions reserve full resources. Drafts never enter this journal.</summary>
        internal string Propose(NegotiationAgreement a, Func<string, long> available)
        {
            a.Validate();
            var row = new XElement("agreement", new XAttribute("id", Next()), new XAttribute("realm", a.Realm),
                new XAttribute("payer", a.Payer), new XAttribute("payee", a.Payee),
                new XAttribute("fromHero", a.FromHero), new XAttribute("toHero", a.ToHero),
                new XAttribute("context", a.Context ?? ""), new XAttribute("phase", a.Phase),
                new XAttribute("amount", a.Amount), new XAttribute("paid", 0), new XAttribute("periodic", a.Periodic),
                new XAttribute("state", AgreementState.Proposed),
                a.Support.Select(s => new XElement("support", new XAttribute("meeting", s.Meeting),
                    new XAttribute("label", s.Context ?? a.Context ?? ""),
                    new XAttribute("voter", s.Voter), new XAttribute("candidate", s.Candidate),
                    new XAttribute("minimum", s.Minimum), new XAttribute("cost", s.Influence), new XAttribute("weight", s.Weight))),
                a.Resources.Select(r => new XElement("resource", new XAttribute("key", r.Resource), new XAttribute("amount", r.Amount))));
            if (a.Amount > 0) row.Add(new XElement("resource", new XAttribute("key", "gold:" + a.FromHero), new XAttribute("amount", a.Amount)));
            // Replacing agreements may release resources only after selection. Until then a submission may not overpromise.
            if (!ResourcesFit(Entries.Where(Live).Append(row), available)) throw new InvalidOperationException("NegotiationResourceConflict");
            foreach (var s in row.Elements("support"))
                if (_root.Elements("result").Any(r => (string)r.Attribute("meeting") == (string)s.Attribute("meeting")))
                    throw new InvalidOperationException("NegotiationMeetingTerminal");
            _root.Add(row);
            return a.Id = (string)row.Attribute("id");
        }

        internal long Reserved(string resource) => Entries.Where(Live).Sum(e => ResourceAmount(e, resource));
        private static long ResourceAmount(XElement e, string resource) => resource == "gold:" + (string)e.Attribute("fromHero")
            ? Remaining(e) : e.Elements("resource").Where(r => (string)r.Attribute("key") == resource).Sum(r => (long)r.Attribute("amount"));
        private static bool ResourcesFit(IEnumerable<XElement> entries, Func<string, long> available) => entries
            .SelectMany(e => e.Elements("resource").Select(r => new { Key = (string)r.Attribute("key"), Amount = ResourceAmount(e, (string)r.Attribute("key")) }).Distinct())
            .GroupBy(r => r.Key).All(g => g.Sum(r => r.Amount) <= available(g.Key));

        /// <summary>Evaluate complete compatible combinations. Locked and pending contracts outside this comparison reserve resources.
        /// Ties within epsilon retain older accepted contracts; exhaustion rejects only the new proposal explicitly.</summary>
        internal bool Resolve(string id, Func<string, long> available, Func<XElement[], double> value, bool? playerChoice = null,
            Func<XElement[], INegotiationCombinationValue> incrementalFactory = null, NegotiationSearchMetrics metrics = null,
            long maxNodes = 131071)
        {
            var incoming = Find(id);
            if (State(incoming) != AgreementState.Proposed) return State(incoming) == AgreementState.Accepted;
            var pool = Entries.Where(e => e == incoming || Mutable(e) &&
                (string)e.Attribute("payee") == (string)incoming.Attribute("payee") &&
                (string)e.Attribute("realm") == (string)incoming.Attribute("realm") &&
                (string)e.Attribute("phase") == (string)incoming.Attribute("phase")).ToArray();
            var outside = Entries.Where(e => Live(e) && !pool.Contains(e)).ToArray();
            var candidates = pool.Select(Candidate).ToArray();
            NegotiationCandidate[] selected;
            if (playerChoice == false) { End(id, AgreementState.Rejected, "PlayerDeclined"); return false; }
            var cursor = new JournalSelectionValue(pool, incoming, playerChoice, value, incrementalFactory?.Invoke(pool));
            var fixedVotes = outside.Where(e => State(e) != AgreementState.Proposed).SelectMany(e => e.Elements("support"))
                .Select(s => new NegotiationVoteRequirement((string)s.Attribute("meeting"), (string)s.Attribute("voter"),
                    (string)s.Attribute("candidate"))).ToArray();
            try
            {
                selected = NegotiationCombinationModel.SelectIncremental(candidates,
                    key => Math.Max(0, available((string)key) - outside.Sum(e => ResourceAmount(e, (string)key))),
                    cursor, maxNodes, metrics ?? new NegotiationSearchMetrics(), fixedVotes);
            }
            catch (InvalidOperationException ex) when (ex.Message == "NegotiationSearchLimitExceeded")
            {
                End(id, AgreementState.Rejected, ex.Message);
                return false;
            }
            var chosen = new HashSet<XElement>(selected.Select(c => (XElement)c.Identity));
            if (!chosen.Contains(incoming)) { End(id, AgreementState.Rejected, "CombinationNotImproved"); return false; }
            foreach (var e in pool)
                if (chosen.Contains(e)) e.SetAttributeValue("state", AgreementState.Accepted);
                else SetTerminal(e, AgreementState.Superseded, "BetterCombination");
            NotifySupport(pool.Where(e => e == incoming || !chosen.Contains(e)).SelectMany(e => e.Elements("support")));
            return true;
        }

        private static NegotiationCandidate Candidate(XElement e) => new NegotiationCandidate(e,
            e.Elements("support").Select(s => new NegotiationVoteRequirement((string)s.Attribute("meeting"),
                (string)s.Attribute("voter"), (string)s.Attribute("candidate"))).ToArray(),
            e.Elements("resource").Select(r => (string)r.Attribute("key")).Distinct()
                .Where(k => ResourceAmount(e, k) > 0).Select(k => new NegotiationResourceRequirement(k, ResourceAmount(e, k))).ToArray());
        /// <summary>Adapt explicit player choice and legacy policy callbacks to the same incremental traversal.
        /// Only the fallback callback materializes a leaf array; the live package cursor needs no per-leaf XML scans.</summary>
        private sealed class JournalSelectionValue : INegotiationCombinationValue
        {
            private readonly XElement[] _pool;
            private readonly int _incoming;
            private readonly bool? _player;
            private readonly Func<XElement[], double> _value;
            private readonly INegotiationCombinationValue _incremental;
            private readonly List<XElement> _selected = new List<XElement>();
            private bool _includesIncoming;
            internal JournalSelectionValue(XElement[] pool, XElement incoming, bool? player,
                Func<XElement[], double> value, INegotiationCombinationValue incremental)
            { _pool = pool; _incoming = Array.IndexOf(pool, incoming); _player = player; _value = value; _incremental = incremental; }
            public void Add(int index)
            {
                _selected.Add(_pool[index]); if (index == _incoming) _includesIncoming = true;
                _incremental?.Add(index);
            }
            public void Remove(int index)
            {
                _incremental?.Remove(index);
                _selected.RemoveAt(_selected.Count - 1); if (index == _incoming) _includesIncoming = false;
            }
            public double Evaluate() => _player == true ? (_includesIncoming ? _selected.Count : -1e100)
                : _incremental?.Evaluate() ?? _value(_selected.ToArray());
        }

        /// <summary>Release outstanding support without reversing recorded meetings or payments.
        /// Ending a proposal has no effect on formal assessments.</summary>
        internal void End(string id, AgreementState state, string reason)
        {
            var row = Find(id);
            if (!Live(row)) return;
            bool accepted = State(row) == AgreementState.Accepted;
            SetTerminal(row, state, reason);
            if (accepted) NotifySupport(row.Elements("support").Where(s => s.Attribute("met") == null));
        }

        private static void SetTerminal(XElement row, AgreementState state, string reason)
        {
            row.SetAttributeValue("state", state);
            row.SetAttributeValue("reason", reason);
        }

        /// <summary>First terminal result wins. Store each condition's outcome in its whole agreement before cleanup.</summary>
        internal void Complete(string meeting, Func<string, string, bool> satisfied, string reason = null)
        {
            if (_root.Elements("result").Any(e => (string)e.Attribute("meeting") == meeting)) return;
            _root.Add(new XElement("result", new XAttribute("meeting", meeting), new XAttribute("reason", reason ?? "MeetingCompleted")));
            var changed = new List<XElement>();
            foreach (var e in Entries.Where(Live).ToArray())
            foreach (var s in e.Elements("support").Where(s => (string)s.Attribute("meeting") == meeting))
            {
                if (State(e) == AgreementState.Proposed) { End((string)e.Attribute("id"), AgreementState.Cancelled, "MeetingEndedBeforeResponse"); break; }
                bool met = satisfied((string)s.Attribute("voter"), (string)s.Attribute("candidate"));
                s.SetAttributeValue("met", met);
                changed.Add(s);
                s.SetAttributeValue("outcomeReason", met ? "SupportSatisfied" : reason ?? "SupportNotGiven");
            }
            NotifySupport(changed);
        }

        /// <summary>Withdraw or expire one effective proposal/agreement without discarding a completed result.</summary>
        internal void Cancel(string id, string reason) => End(id, AgreementState.Cancelled, reason);

        /// <summary>End every unfinished condition on cancellation; completed results remain immutable.</summary>
        internal void EndIssue(string realm, string site, string reason = "DecisionCancelled")
        {
            foreach (var issue in _root.Elements("issue").Where(e => (string)e.Attribute("realm") == realm &&
                (string)e.Attribute("site") == site && (bool)e.Attribute("active")).ToArray())
            {
                string prefix = (string)issue.Attribute("id") + ":";
                foreach (string meeting in Entries.Where(Live).SelectMany(e => e.Elements("support"))
                    .Select(s => (string)s.Attribute("meeting")).Where(m => m.StartsWith(prefix, StringComparison.Ordinal)).Distinct().ToArray())
                    Complete(meeting, (v, c) => false, reason);
                issue.SetAttributeValue("active", false);
            }
        }
    }
}
