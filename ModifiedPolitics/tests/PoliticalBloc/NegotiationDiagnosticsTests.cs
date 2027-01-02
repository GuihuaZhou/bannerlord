// Offline diagnostic completeness and invocation-local reuse tests. No user log, game save or native resources are written.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using ModifiedPolitics.ClanCooperation.Models;
using ModifiedPolitics.SettlementAllocation.Models;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;

internal static partial class Program
{
    private static void NegotiationDiagnosticsTests()
    {
        string[] records = Enumerable.Range(0, 4000).Select(i => $"[2027-01-02 14:00:00.000] [Debug] [Fief negotiation] evaluation={i / 25} factor={i} base=51.75 relation=-3.125 ideology=8.625 political=17.4 gold=4.9 influence=1.25 net=21.05 reason=LowInterest; 中文完整因素记录").ToArray();
        var actual = new StringBuilder(); var chunks = new List<string>();
        var batch = new FileLogBatch(text => { chunks.Add(text); actual.Append(text); });
        foreach (string record in records) batch.Append(record, false);
        batch.Flush();
        long ordinaryFlushes = batch.Flushes;
        string expected = string.Join(Environment.NewLine, records) + Environment.NewLine;
        Check(actual.ToString() == expected, "All original text, Unicode, numeric factors, identities and ordering must be retained byte-for-byte");
        Check(batch.Records == records.Length && batch.Flushes == chunks.Count && chunks.Count < 25,
            "Bounded chunks must reduce physical writer calls without dropping distinct detail records");
        Check(batch.PeakCharacters < 65536 + records.Max(r => r.Length) + Environment.NewLine.Length,
            "Pending diagnostic memory is bounded except for a single indivisible record");
        long flushes = batch.Flushes;
        batch.Append("[Info] command result", false);
        batch.Append("[Warn] implementation conflict", true);
        Check(batch.Flushes == flushes + 1 && actual.ToString().EndsWith("[Warn] implementation conflict" + Environment.NewLine),
            "Warnings flush immediately after all preceding records");
        var large = new string('x', 100000); batch.Append(large, false); batch.Flush();
        Check(actual.ToString().EndsWith(large + Environment.NewLine), "Oversized individual records must not be truncated");

        bool fail = true; var recovered = new StringBuilder();
        var throwing = new FileLogBatch(text => { if (fail) throw new InvalidOperationException("TestSinkFailure"); recovered.Append(text); }, 1);
        try { throwing.Append("record retained on failed sink", false); } catch (InvalidOperationException) { }
        fail = false; throwing.Flush();
        Check(recovered.ToString() == "record retained on failed sink" + Environment.NewLine, "The pure buffer clears only after a successful sink call");

        // Inject an in-memory writer in this isolated process. Never call the production path creator or the user's log.
        var writerField = typeof(ModLogger).GetField("_fileWriter", BindingFlags.Static | BindingFlags.NonPublic);
        var oldWriter = writerField.GetValue(null);
        using (var memory = new MemoryStream())
        using (var writer = new StreamWriter(memory, new UTF8Encoding(false), 1024, true) { AutoFlush = true })
        {
            writerField.SetValue(null, writer);
            try
            {
                using (var outer = ModLogger.BeginFileBatch())
                {
                    outer.Buffer.Append("outer-before", false);
                    Check(memory.Length == 0, "Scoped ordinary records are buffered");
                    using (var inner = ModLogger.BeginFileBatch()) inner.Buffer.Append("inner", false);
                    outer.Buffer.Append("outer-after", false);
                    outer.Buffer.Append("urgent-warning", true);
                    Check(Encoding.UTF8.GetString(memory.ToArray()).EndsWith("urgent-warning" + Environment.NewLine), "Urgent scoped record is visible before return");
                    outer.Buffer.Append("offer-end", false); ModLogger.FlushFileBatch();
                    Check(Encoding.UTF8.GetString(memory.ToArray()).EndsWith("offer-end" + Environment.NewLine), "Completed-offer evidence is published before the next offer");
                    outer.Buffer.Append("boundary-final", false);
                }
                Check(Encoding.UTF8.GetString(memory.ToArray()) == string.Join(Environment.NewLine,
                    "outer-before", "inner", "outer-after", "urgent-warning", "offer-end", "boundary-final", ""), "Nested batches preserve order and flush at every action boundary");
                try
                {
                    using (var failure = ModLogger.BeginFileBatch())
                    { failure.Buffer.Append("before-exception", false); throw new InvalidOperationException("BusinessException"); }
                }
                catch (InvalidOperationException ex) when (ex.Message == "BusinessException") { }
                Check(Encoding.UTF8.GetString(memory.ToArray()).EndsWith("before-exception" + Environment.NewLine), "Failure path still flushes accepted diagnostic evidence");
                var active = typeof(ModLogger).GetField("_activeBatch", BindingFlags.Static | BindingFlags.NonPublic);
                Check(active.GetValue(null) == null, "Thread-local diagnostic scope cannot survive the interaction");
            }
            finally { writerField.SetValue(null, oldWriter); }
        }

        var a = (Clan)RuntimeHelpers.GetUninitializedObject(typeof(Clan));
        var b = (Clan)RuntimeHelpers.GetUninitializedObject(typeof(Clan));
        var c = (Clan)RuntimeHelpers.GetUninitializedObject(typeof(Clan));
        int captures = 0, factories = 0, voterReads = 0, willingnessReads = 0;
        ClanPoliticalPowerSnapshot Capture(Clan[] roster)
        {
            captures++;
            return new ClanPoliticalPowerSnapshot(roster.ToDictionary(v => v, v => new ClanPoliticalPower(10, 100, 3, 1)), 5);
        }
        var inputs = new KingdomOfferInputs(Capture);
        var power = inputs.Power(new[] { a, b });
        Check(ReferenceEquals(power, inputs.Power(new[] { b, a })) && captures == 1, "Repeated/reordered same voter set captured once");
        var other = inputs.Power(new[] { a, b, c });
        Check(!ReferenceEquals(power, other) && captures == 2, "Different original bid/quote voter sets must stay separate");
        double Willing() { willingnessReads++; return 12.5; }
        Check(inputs.Willingness(power, a, Willing) == 12.5 && inputs.Willingness(power, a, Willing) == 12.5 && willingnessReads == 1,
            "Distance-based willingness is calculated once per native power/actor pair");
        inputs.Willingness(other, a, Willing);
        Check(willingnessReads == 2, "Willingness cannot cross differing native snapshots");
        Func<Clan, CooperationVoter> Create()
        {
            factories++;
            return voter => { voterReads++; return new CooperationVoter(100, 0, 0, 0, 0, 0,
                _ => default, weight => weight * 20, _ => default, false); };
        }
        var first = inputs.Input(new[] { a, b }, power, a, Create);
        Check(ReferenceEquals(first, inputs.Input(new[] { a, b }, power, a, Create)) && factories == 1 && voterReads == 1,
            "Unchanged candidates/native inputs reuse their capture");
        inputs.Input(new[] { a }, power, a, Create);
        Check(factories == 2 && voterReads == 2, "Candidate withdrawal refreshes candidate-dependent factors");
        inputs.Input(new[] { a }, other, a, Create);
        Check(factories == 3, "Roster snapshot changes invalidate candidate inputs");
        var nextRound = new KingdomOfferInputs(Capture);
        nextRound.Power(new[] { a, b });
        Check(captures == 3, "Next interaction captures fresh state, with no campaign/global cache");
        CooperationVoter QuotingInput() => new CooperationVoter(1000, 1, 0, 0, 0, 0,
            clan => new CooperationThreat(1, clan == a ? 2 : 3, -40, 1.2),
            weight => new[] { 0, 20, 60, 100, 150 }[weight], _ => new SettlementFiefSaturation(3, -1), false);
        bool hadFeasibleQuote = false;
        foreach (var candidates in new[] { new[] { a, b }, new[] { a } })
        foreach (int cap in new[] { 0, 1, 5000, 10000 })
        {
            var cachedInput = inputs.Input(candidates, power, c, () => _ => QuotingInput());
            var ballots = new[] { new ClanVote(c, null, 0, 0) };
            var cached = FiefSupportPriceModel.QuoteState(a, c, candidates, ballots, cachedInput, 0, cap);
            var fresh = FiefSupportPriceModel.QuoteState(a, c, candidates, ballots, QuotingInput(), 0, cap);
            Check(cached.Amount == fresh.Amount && cached.Vote?.VoteWeight == fresh.Vote?.VoteWeight && cached.Vote?.Influence == fresh.Vote?.Influence,
                "Cached captures must preserve live quote results over changing candidates and budget caps");
            hadFeasibleQuote |= cached.Amount >= 0;
        }
        Check(hadFeasibleQuote, "Quote parity must include accepted-price cases, not just refusals");
        Console.WriteLine($"PASS lossless 4000-record diagnostic batch: {ordinaryFlushes} writer calls versus 4000; nested/failure boundaries, immediate warnings, stable input reuse, roster separation, candidate invalidation and next-round freshness");
    }
}
