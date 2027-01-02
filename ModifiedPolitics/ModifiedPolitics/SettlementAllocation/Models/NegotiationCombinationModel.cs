// Negotiation selection is a transient calculation. Campaign agreements own commitments and native game objects own resources.
// The caller supplies the complete combination value and applies any selected changes separately.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    /// <summary>A requirement for one voter to support one candidate in one meeting.</summary>
    internal readonly struct NegotiationVoteRequirement
    {
        internal readonly object Meeting, Voter, Candidate;
        internal NegotiationVoteRequirement(object meeting, object voter, object candidate)
        {
            Meeting = meeting ?? throw new ArgumentNullException(nameof(meeting));
            Voter = voter ?? throw new ArgumentNullException(nameof(voter));
            Candidate = candidate ?? throw new ArgumentNullException(nameof(candidate));
        }
    }

    /// <summary>A temporary resource requirement; amounts are compared against caller-owned availability.</summary>
    internal readonly struct NegotiationResourceRequirement
    {
        internal readonly object Resource;
        internal readonly long Amount;
        internal NegotiationResourceRequirement(object resource, long amount)
        {
            Resource = resource ?? throw new ArgumentNullException(nameof(resource));
            if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
            Amount = amount;
        }
    }

    /// <summary>One indivisible candidate agreement and its complete requirements.</summary>
    internal sealed class NegotiationCandidate
    {
        internal NegotiationCandidate(object identity, NegotiationVoteRequirement[] votes, NegotiationResourceRequirement[] resources)
        {
            Identity = identity ?? throw new ArgumentNullException(nameof(identity));
            Votes = votes ?? throw new ArgumentNullException(nameof(votes));
            Resources = resources ?? throw new ArgumentNullException(nameof(resources));
        }

        internal object Identity { get; }
        internal NegotiationVoteRequirement[] Votes { get; }
        internal NegotiationResourceRequirement[] Resources { get; }
    }

    /// <summary>Invocation-local counters; no campaign state or per-node log entries are retained.</summary>
    internal sealed class NegotiationSearchMetrics
    {
        internal int Candidates, Clauses;
        internal long NodeLimit, Nodes, Evaluations, VotePrunes, ResourcePrunes, ConstraintSteps, BestUpdates;
        internal double Milliseconds;
        internal bool Exhausted;
    }

    /// <summary>A transient LIFO calculation cursor. Add/Remove never mutate agreements or native resources.</summary>
    internal interface INegotiationCombinationValue
    {
        void Add(int index);
        void Remove(int index);
        double Evaluate();
    }

    internal static class NegotiationCombinationModel
    {
        /// <summary>Choose the highest-valued feasible whole combination, including retaining no candidate.
        /// Votes for the same candidate may satisfy multiple agreements; conflicting targets cannot coexist.
        /// Values are supplied for complete combinations so shared benefits need not be counted twice.
        /// Resource availability is captured once; the caller owns and revalidates real resources before applying.
        /// The input order resolves exact ties, with the empty combination preferred when no improvement exists.</summary>
        internal static NegotiationCandidate[] Select(NegotiationCandidate[] candidates,
            Func<object, long> available, Func<NegotiationCandidate[], double> value)
            => SelectBounded(candidates, available, value, long.MaxValue);

        /// <summary>Apply a caller-provided search limit. Exhaustion fails explicitly without selecting a partial result.</summary>
        internal static NegotiationCandidate[] SelectBounded(NegotiationCandidate[] candidates,
            Func<object, long> available, Func<NegotiationCandidate[], double> value, long maxNodes)
        {
            if (candidates == null || value == null) throw new ArgumentNullException();
            return SelectIncremental(candidates, available, new DelegateValue(candidates, value), maxNodes, new NegotiationSearchMetrics());
        }

        /// <summary>Exact include-first enumeration with incremental constraint counts. Fixed votes are immutable
        /// external commitments. Preserve traversal, strict score ties and explicit failure without publishing a partial winner.</summary>
        internal static NegotiationCandidate[] SelectIncremental(NegotiationCandidate[] candidates,
            Func<object, long> available, INegotiationCombinationValue value, long maxNodes,
            NegotiationSearchMetrics metrics, NegotiationVoteRequirement[] fixedVotes = null)
        {
            if (candidates == null || available == null || value == null || metrics == null) throw new ArgumentNullException();
            if (maxNodes <= 0) throw new ArgumentOutOfRangeException(nameof(maxNodes));
            if (candidates.Any(c => c == null) || candidates.Select(c => c.Identity).Distinct().Count() != candidates.Length)
                throw new ArgumentException("InvalidNegotiationCandidates");
            var timer = Stopwatch.StartNew();
            metrics.Candidates = candidates.Length;
            metrics.NodeLimit = maxNodes;
            metrics.Clauses = candidates.Sum(c => c.Votes.Length + c.Resources.Length);
            metrics.Nodes = metrics.Evaluations = metrics.VotePrunes = metrics.ResourcePrunes = metrics.ConstraintSteps = metrics.BestUpdates = 0;
            metrics.Exhausted = false;
            var availability = new Dictionary<object, long>();
            var resources = new Dictionary<object, long>();
            var votes = new Dictionary<(object, object), (object Target, int Count)>();
            bool fixedValid = true;
            foreach (var vote in fixedVotes ?? Array.Empty<NegotiationVoteRequirement>())
            {
                var key = (vote.Meeting, vote.Voter);
                if (votes.TryGetValue(key, out var old) && !Equals(old.Target, vote.Candidate)) fixedValid = false;
                votes[key] = (vote.Candidate, old.Count + 1);
            }
            foreach (var candidate in candidates)
                foreach (var requirement in candidate.Resources)
                {
                    if (requirement.Resource == null || requirement.Amount <= 0)
                        throw new ArgumentException("InvalidNegotiationResource");
                    if (!availability.ContainsKey(requirement.Resource))
                    {
                        availability.Add(requirement.Resource, available(requirement.Resource));
                        resources.Add(requirement.Resource, 0);
                    }
                }
            var best = Array.Empty<NegotiationCandidate>();
            double Score()
            {
                metrics.Evaluations++;
                double score = fixedValid ? value.Evaluate() : -1e100;
                if (double.IsNaN(score) || double.IsInfinity(score)) throw new ArgumentException("InvalidNegotiationValue");
                return score;
            }
            double bestValue = Score();
            if (double.IsNaN(bestValue) || double.IsInfinity(bestValue)) throw new ArgumentException("InvalidNegotiationValue");
            var selected = new List<NegotiationCandidate>();
            void RemoveConstraints(NegotiationCandidate candidate, int voteCount, int resourceCount)
            {
                for (int i = resourceCount - 1; i >= 0; i--)
                {
                    var r = candidate.Resources[i];
                    resources[r.Resource] -= r.Amount;
                }
                for (int i = voteCount - 1; i >= 0; i--)
                {
                    var v = candidate.Votes[i]; var key = (v.Meeting, v.Voter); var old = votes[key];
                    votes[key] = (old.Target, old.Count - 1);
                }
            }

            bool AddConstraints(NegotiationCandidate candidate)
            {
                if (!fixedValid) { metrics.VotePrunes++; return false; }
                int v = 0, r = 0;
                for (; v < candidate.Votes.Length; v++)
                {
                    metrics.ConstraintSteps++;
                    var vote = candidate.Votes[v]; var key = (vote.Meeting, vote.Voter);
                    votes.TryGetValue(key, out var old);
                    if (old.Count > 0 && !Equals(old.Target, vote.Candidate))
                    { metrics.VotePrunes++; RemoveConstraints(candidate, v, 0); return false; }
                    votes[key] = (vote.Candidate, old.Count + 1);
                }
                for (; r < candidate.Resources.Length; r++)
                {
                    metrics.ConstraintSteps++;
                    var requirement = candidate.Resources[r]; long used = resources[requirement.Resource];
                    if (requirement.Amount > long.MaxValue - used || used + requirement.Amount > availability[requirement.Resource])
                    { metrics.ResourcePrunes++; RemoveConstraints(candidate, v, r); return false; }
                    resources[requirement.Resource] = used + requirement.Amount;
                }
                return true;
            }

            void Visit(int index)
            {
                if (metrics.Nodes == maxNodes)
                { metrics.Exhausted = true; throw new InvalidOperationException("NegotiationSearchLimitExceeded"); }
                metrics.Nodes++;
                if (index == candidates.Length)
                {
                    double score = Score();
                    if (score > bestValue) { bestValue = score; best = selected.ToArray(); metrics.BestUpdates++; }
                    return;
                }
                var candidate = candidates[index];
                if (AddConstraints(candidate))
                {
                    selected.Add(candidate);
                    value.Add(index);
                    try { Visit(index + 1); }
                    finally
                    {
                        value.Remove(index);
                        selected.RemoveAt(selected.Count - 1);
                        RemoveConstraints(candidate, candidate.Votes.Length, candidate.Resources.Length);
                    }
                }
                Visit(index + 1);
            }
            try { Visit(0); return best; }
            finally { metrics.Milliseconds = timer.Elapsed.TotalMilliseconds; }
        }

        private sealed class DelegateValue : INegotiationCombinationValue
        {
            private readonly NegotiationCandidate[] _candidates;
            private readonly Func<NegotiationCandidate[], double> _value;
            private readonly List<NegotiationCandidate> _selected = new List<NegotiationCandidate>();
            internal DelegateValue(NegotiationCandidate[] candidates, Func<NegotiationCandidate[], double> value)
            { _candidates = candidates; _value = value; }
            public void Add(int index) => _selected.Add(_candidates[index]);
            public void Remove(int index) => _selected.RemoveAt(_selected.Count - 1);
            public double Evaluate() => _value(_selected.ToArray());
        }
    }
}
