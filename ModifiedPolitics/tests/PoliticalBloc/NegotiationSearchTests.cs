// Offline equivalence and pressure tests for exact negotiation search. The reference preserves the previous
// scan-per-node algorithm so correctness and performance comparisons do not depend on game initialization.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using ModifiedPolitics.SettlementAllocation.Models;
using ModifiedPolitics.SettlementAllocation.Persistence;

internal static partial class Program
{
    private static NegotiationCandidate[] SearchCandidates(XElement[] rows) => rows.Select(e => new NegotiationCandidate(e,
        e.Elements("support").Select(s => new NegotiationVoteRequirement((string)s.Attribute("meeting"),
            (string)s.Attribute("voter"), (string)s.Attribute("candidate"))).ToArray(),
        e.Elements("resource").Select(r => new NegotiationResourceRequirement((string)r.Attribute("key"),
            (long)r.Attribute("amount"))).ToArray())).ToArray();

    private static XElement SearchRow(int id, int amount, bool periodic, params (string Meeting, string Target, int Minimum)[] support)
        => new XElement("agreement", new XAttribute("id", id), new XAttribute("amount", amount), new XAttribute("periodic", periodic),
            support.Select(s => new XElement("support", new XAttribute("meeting", s.Meeting), new XAttribute("voter", "recipient"),
                new XAttribute("candidate", s.Target), new XAttribute("minimum", s.Minimum))));

    // Independent reference: original include-first traversal, full constraint scans and batch XML scoring.
    private static NegotiationCandidate[] ReferenceSearch(NegotiationCandidate[] candidates, Func<object, long> available,
        Func<XElement[], double> value, long limit, NegotiationSearchMetrics metrics, NegotiationVoteRequirement[] fixedVotes = null)
    {
        var capacity = candidates.SelectMany(c => c.Resources).Select(r => r.Resource).Distinct().ToDictionary(k => k, available);
        var selected = new List<NegotiationCandidate>(); var best = Array.Empty<NegotiationCandidate>();
        double Score()
        {
            metrics.Evaluations++;
            var votes = new Dictionary<(object, object), object>();
            foreach (var vote in (fixedVotes ?? Array.Empty<NegotiationVoteRequirement>()).Concat(selected.SelectMany(c => c.Votes)))
            {
                var key = (vote.Meeting, vote.Voter);
                if (votes.TryGetValue(key, out var old) && !Equals(old, vote.Candidate)) return -1e100;
                votes[key] = vote.Candidate;
            }
            return value(selected.Select(c => (XElement)c.Identity).ToArray());
        }
        double bestValue = Score();
        bool Feasible()
        {
            var votes = new Dictionary<(object, object), object>(); var resources = new Dictionary<object, long>();
            foreach (var candidate in selected)
            {
                foreach (var vote in candidate.Votes)
                {
                    metrics.ConstraintSteps++;
                    var key = (vote.Meeting, vote.Voter);
                    if (votes.TryGetValue(key, out var old) && !Equals(old, vote.Candidate)) { metrics.VotePrunes++; return false; }
                    votes[key] = vote.Candidate;
                }
                foreach (var resource in candidate.Resources)
                {
                    metrics.ConstraintSteps++;
                    resources.TryGetValue(resource.Resource, out long used);
                    if (resource.Amount > long.MaxValue - used || used + resource.Amount > capacity[resource.Resource])
                    { metrics.ResourcePrunes++; return false; }
                    resources[resource.Resource] = used + resource.Amount;
                }
            }
            return true;
        }
        void Visit(int index)
        {
            if (metrics.Nodes == limit) { metrics.Exhausted = true; throw new InvalidOperationException("NegotiationSearchLimitExceeded"); }
            metrics.Nodes++;
            if (index == candidates.Length)
            {
                double score = Score();
                if (score > bestValue) { bestValue = score; best = selected.ToArray(); metrics.BestUpdates++; }
                return;
            }
            selected.Add(candidates[index]);
            if (Feasible()) Visit(index + 1);
            selected.RemoveAt(selected.Count - 1);
            Visit(index + 1);
        }
        Visit(0); return best;
    }

    private sealed class VerifiedPackageValue : INegotiationCombinationValue
    {
        private readonly XElement[] _rows;
        private readonly int _wealth;
        private readonly List<int> _selected = new List<int>();
        internal readonly NegotiationPackageAccumulator Cursor;
        internal VerifiedPackageValue(XElement[] rows, int wealth)
        { _rows = rows; _wealth = wealth; Cursor = new NegotiationPackageAccumulator(rows, wealth, rows.LastOrDefault()); }
        public void Add(int index) { _selected.Add(index); Cursor.Add(index); }
        public void Remove(int index) { Cursor.Remove(index); _selected.RemoveAt(_selected.Count - 1); }
        public double Evaluate()
        {
            double expected = NegotiationPackageModel.Evaluate(_selected.Select(i => _rows[i]).ToArray(), _wealth, out var batch);
            double actual = Cursor.Evaluate();
            Check(actual == expected, "Incremental package score must equal batch score exactly");
            // Compare every factor before rounding as well, including mixed instalment rewards and shared maxima.
            var captured = Cursor.LastAssessment;
            Check(captured.Total == batch.Total && captured.Minimum == batch.Minimum && captured.Reward == batch.Reward &&
                captured.Opportunity == batch.Opportunity && captured.Net == batch.Net && captured.Value == batch.Value &&
                captured.Feasible == batch.Feasible, "Every captured factor must equal its batch counterpart exactly");
            return actual;
        }
    }

    private static void NegotiationSearchTests()
    {
        var random = new Random(73149);
        for (int sample = 0; sample < 400; sample++)
        {
            int n = random.Next(0, 11), wealth = random.Next(0, 10000);
            var rows = Enumerable.Range(0, n).Select(i =>
            {
                var row = SearchRow(i, random.Next(0, 1001), random.Next(2) == 0,
                    Enumerable.Range(0, random.Next(1, 5)).Select(_ => ("m" + random.Next(5), "t" + random.Next(3), random.Next(0, 100))).ToArray());
                foreach (int r in Enumerable.Range(0, random.Next(0, 4))) row.Add(new XElement("resource",
                    new XAttribute("key", "r" + random.Next(3)), new XAttribute("amount", random.Next(1, 100))));
                return row;
            }).ToArray();
            var candidates = SearchCandidates(rows);
            var limits = Enumerable.Range(0, 3).ToDictionary(i => (object)("r" + i), _ => (long)random.Next(20, 300));
            var fixedVotes = sample % 3 == 0 ? new[] { new NegotiationVoteRequirement("m0", "recipient", "t0") } : null;
            var expected = ReferenceSearch(candidates, k => limits[k], r => NegotiationPackageModel.Value(r, wealth), long.MaxValue,
                new NegotiationSearchMetrics(), fixedVotes);
            var cursor = new VerifiedPackageValue(rows, wealth); var metrics = new NegotiationSearchMetrics();
            var actual = NegotiationCombinationModel.SelectIncremental(candidates, k => limits[k], cursor, long.MaxValue, metrics, fixedVotes);
            Check(expected.Select(c => c.Identity).SequenceEqual(actual.Select(c => c.Identity)), "Exact combination/tie/order parity with original search");
            Check(cursor.Cursor.Count == 0 && cursor.Cursor.Evaluate() == 0, "Local cursor restored after complete search");
        }
        var compatible = Enumerable.Range(0, 8).Select(i => SearchRow(i, 100 + i, i % 2 == 0,
            ("shared", "same", i * 3), ("shared", "same", i * 3 + 1))).ToArray();
        var input = SearchCandidates(compatible); var value = new VerifiedPackageValue(compatible, 5000);
        var m = new NegotiationSearchMetrics();
        var winner = NegotiationCombinationModel.SelectIncremental(input, _ => long.MaxValue, value, long.MaxValue, m);
        Check(winner.Length == compatible.Length, "Multiple compatible agreements coexist with shared costs counted once");
        Check(m.Nodes == 511 && m.Evaluations == 257, "Exact complete binary tree counters including initial empty assessment");
        var exhausted = new NegotiationSearchMetrics();
        try
        {
            NegotiationCombinationModel.SelectIncremental(input, _ => long.MaxValue, value, 10, exhausted);
            throw new Exception("Expected node-limit failure");
        }
        catch (InvalidOperationException ex) when (ex.Message == "NegotiationSearchLimitExceeded") { }
        Check(exhausted.Exhausted && exhausted.Nodes == 10 && value.Cursor.Count == 0 && value.Cursor.Evaluate() == 0,
            "Exhaustion exposes metrics, discards partial winner and restores local cursor");
        var overflow = new[]
        {
            new NegotiationCandidate("overflow", Array.Empty<NegotiationVoteRequirement>(), new[] {
                new NegotiationResourceRequirement("gold", long.MaxValue), new NegotiationResourceRequirement("gold", 1) }),
            new NegotiationCandidate("valid", Array.Empty<NegotiationVoteRequirement>(), new[] { new NegotiationResourceRequirement("gold", 1) })
        };
        Check(NegotiationCombinationModel.Select(overflow, _ => long.MaxValue, r => r.Length).Single().Identity.Equals("valid"),
            "Partial resource additions are removed after overflow");
        var invalidFixed = new[] { new NegotiationVoteRequirement("m", "v", "a"), new NegotiationVoteRequirement("m", "v", "b") };
        Check(NegotiationCombinationModel.SelectIncremental(input, _ => long.MaxValue, value, long.MaxValue,
            new NegotiationSearchMetrics(), invalidFixed).Length == 0, "Contradictory fixed commitments cannot create a winner");
        JournalIncrementalParity();
        Console.WriteLine("PASS 400 seeded exhaustive oracle comparisons, exact package scores, shared costs, ties, duplicate clauses, fixed votes, resource overflow, search counters, exhaustion and journal parity");
    }

    private static void JournalIncrementalParity()
    {
        var random = new Random(117);
        for (int scenario = 0; scenario < 30; scenario++)
        {
            var legacy = new NegotiationJournal(); var incremental = new NegotiationJournal();
            for (int step = 0; step < 9; step++)
            {
                string candidate = "candidate" + random.Next(2);
                var proposal = new ModifiedPolitics.SettlementAllocation.Domain.NegotiationAgreement
                {
                    Realm = "realm", Payer = candidate, Payee = "recipient", FromHero = "payerHero", ToHero = "recipientHero",
                    Phase = ModifiedPolitics.SettlementAllocation.Domain.NegotiationPhase.Faction, Amount = random.Next(100, 1000), Periodic = random.Next(2) == 0,
                    Support = Enumerable.Range(0, random.Next(1, 4)).Select(i => new ModifiedPolitics.SettlementAllocation.Domain.NegotiationSupportClause(
                        "m" + ((step + i) % 4), "recipient", candidate, random.Next(0, 100), 20, 1)).ToArray(),
                    Resources = Array.Empty<ModifiedPolitics.SettlementAllocation.Domain.NegotiationResourceClause>()
                };
                // Validate forbids duplicate meetings, so each bundle uses distinct meeting keys.
                string id = legacy.Propose(proposal, _ => 100000);
                incremental.Import(legacy.Export());
                bool? choice = step % 4 == 0 ? true : (bool?)null;
                bool first = legacy.Resolve(id, _ => 100000, r => NegotiationPackageModel.Value(r, 5000), choice);
                bool second = incremental.Resolve(id, _ => 100000, r => throw new Exception("Production cursor must avoid batch fallback"), choice,
                    pool => new NegotiationPackageAccumulator(pool, 5000, pool.Single(e => (string)e.Attribute("id") == id)), new NegotiationSearchMetrics());
                Check(first == second && legacy.Export() == incremental.Export(), "Full journal state parity, including explicit player choice and supersession");
            }
        }
    }

    private static void NegotiationSearchStress()
    {
        Console.WriteLine("scenario,n,implementation,limit,nodes,evaluations,constraint_checks,vote_prunes,resource_prunes,median_ms,allocated_bytes,complete,selected");
        // Warm the JIT and policy before timing; pressure loops contain no logging or native game access.
        var warm = Enumerable.Range(0, 8).Select(i => SearchRow(i, 100, false, ("m" + i, "a", 1))).ToArray();
        Run("warmup", warm, _ => long.MaxValue, long.MaxValue, false);
        foreach (int n in new[] { 10, 14, 16, 20 })
        {
            var rows = Enumerable.Range(0, n).Select(i => SearchRow(i, 100 + i, i % 3 == 0,
                Enumerable.Range(0, 4).Select(j => ("m" + i + "-" + j, "a", 10)).ToArray())).ToArray();
            foreach (var row in rows) row.Add(new XElement("resource", new XAttribute("key", "gold"), new XAttribute("amount", 100)));
            Run("compatible", rows, _ => long.MaxValue, long.MaxValue);
            if (n == 20) Run("production_limit", rows, _ => long.MaxValue, 131071);
        }
        Run("shared_support", Enumerable.Range(0, 16).Select(i => SearchRow(i, 100 + i, i % 2 == 0,
            Enumerable.Range(0, 4).Select(j => ("shared" + j, "a", 10 + i)).ToArray())).ToArray(), _ => long.MaxValue, long.MaxValue);
        Run("vote_conflicts", Enumerable.Range(0, 40).Select(i => SearchRow(i, 100, false,
            ("group" + i % 4, "target" + i / 4, 10))).ToArray(), _ => long.MaxValue, long.MaxValue);
        var constrained = Enumerable.Range(0, 32).Select(i => SearchRow(i, 100, false, ("m" + i, "a", 10))).ToArray();
        foreach (var row in constrained) row.Add(new XElement("resource", new XAttribute("key", "gold"), new XAttribute("amount", 100)));
        Run("resource_conflicts", constrained, _ => 250, long.MaxValue);

        void Run(string scenario, XElement[] rows, Func<object, long> capacity, long limit, bool print = true)
        {
            var candidates = SearchCandidates(rows); string[] expected = null; bool? expectedComplete = null;
            foreach (bool incremental in new[] { false, true })
            {
                var samples = new List<(double Ms, long Bytes, NegotiationSearchMetrics Metrics, bool Complete, string[] Ids)>();
                for (int repeat = 0; repeat < 3; repeat++)
                {
                    GC.Collect(); var metrics = new NegotiationSearchMetrics();
                    long before = GC.GetAllocatedBytesForCurrentThread(); var timer = Stopwatch.StartNew();
                    NegotiationCandidate[] result = null; bool complete = true;
                    try
                    {
                        result = incremental ? NegotiationCombinationModel.SelectIncremental(candidates, capacity,
                            new NegotiationPackageAccumulator(rows, 10000), limit, metrics)
                            : ReferenceSearch(candidates, capacity, r => NegotiationPackageModel.Value(r, 10000), limit, metrics);
                    }
                    catch (InvalidOperationException ex) when (ex.Message == "NegotiationSearchLimitExceeded") { complete = false; }
                    timer.Stop();
                    var ids = result?.Select(c => (string)((XElement)c.Identity).Attribute("id")).ToArray();
                    samples.Add((timer.Elapsed.TotalMilliseconds, GC.GetAllocatedBytesForCurrentThread() - before, metrics, complete, ids));
                }
                var median = samples.OrderBy(s => s.Ms).ElementAt(1);
                if (!incremental) { expected = median.Ids; expectedComplete = median.Complete; }
                else Check(expectedComplete == median.Complete && (expected ?? Array.Empty<string>()).SequenceEqual(median.Ids ?? Array.Empty<string>()),
                    "Pressure results must match reference exactly");
                if (print) Console.WriteLine(string.Join(",", scenario, rows.Length, incremental ? "incremental" : "reference", limit,
                    median.Metrics.Nodes, median.Metrics.Evaluations, median.Metrics.ConstraintSteps, median.Metrics.VotePrunes,
                    median.Metrics.ResourcePrunes, median.Ms.ToString("0.###", CultureInfo.InvariantCulture), median.Bytes,
                    median.Complete, median.Ids?.Length ?? 0));
            }
        }
    }
}
