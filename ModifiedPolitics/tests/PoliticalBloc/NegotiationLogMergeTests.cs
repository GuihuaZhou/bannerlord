// Verify merged evaluation records against immutable text sinks and actual read-only quote calculations.
// No campaign state, real log file, save or native resource is changed by this executable.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Models;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

internal static partial class Program
{
    private static void NegotiationLogMergeTests()
    {
        var records = new List<(LogLevel Level, string Text)>(); int flushes = 0;
        bool allowed = true, detailed = true;
        NegotiationLogContext Scope(bool player = false) => new NegotiationLogContext(
            id => "Evaluation " + id + ": Kingdom / Fief / Bidder -> Recipient, 4749 denars.", player,
            () => allowed, () => detailed, (level, text) => records.Add((level, text)), () => flushes++);
        Clan Named(string name)
        {
            var clan = (Clan)RuntimeHelpers.GetUninitializedObject(typeof(Clan));
            typeof(Clan).GetField("<Name>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(clan, new TextObject(name));
            return clan;
        }
        int Occurrences(string text, string value) => (text.Length - text.Replace(value, "").Length) / value.Length;

        using (var log = Scope())
        {
            log.Detail("One payment after all conditions; no transfer on submission.");
            log.Reject("FactionAbstentionConstraint", CouncilDiagnostics.FactionRefusal(Named("Nominee A"), false));
        }
        Check(records.Count == 1 && records[0].Level == LogLevel.Debug && flushes == 1, "The former four-line faction refusal must emit exactly one Debug record");
        Check(Occurrences(records[0].Text, "Kingdom / Fief") == 1 && records[0].Text.Contains("Nominee A") &&
            records[0].Text.Contains("FactionAbstentionConstraint") && records[0].Text.Contains("No ballot changed") &&
            records[0].Text.Contains("One payment") && !records[0].Text.Contains("Opening round zero"),
            "One header must retain payment conditions, actual recommendation, exact refusal, code and unchanged resources");

        records.Clear();
        var completed = Scope();
        completed.Detail("Site One: base=12.29577 relation=1.048479 ideology=2.66885 political=15.834889.");
        completed.Detail("count=4.851064 value=-4.065509 money=0 influenceCost=0 net=16.620444 limit=5.170288 votes=0 code=LowInterest.");
        completed.Complete("refused, minimum unavailable, actual=4236");
        Check(records.Count == 0, "Intermediate details must not repeatedly print the same header");
        completed.Dispose(); completed.Dispose();
        Check(records.Count == 1 && records[0].Text.Contains("relation=1.048479") && records[0].Text.Contains("net=16.620444") &&
            records[0].Text.Contains("minimum unavailable"), "Exact factors and final outcome survive one idempotent emission");

        records.Clear();
        using (var player = Scope(true))
        {
            player.Summary("player submission; balance=5000");
            player.Detail("unique factor detail");
            player.Complete("player result; refused");
        }
        Check(records.Count(r => r.Level == LogLevel.Info) == 2 && records.Count(r => r.Level == LogLevel.Debug) == 1 &&
            records.Where(r => r.Level == LogLevel.Info).All(r => !r.Text.Contains("unique factor")), "Info stays concise; one correlated Debug holds player calculation detail");
        records.Clear(); detailed = false;
        using (var player = Scope(true)) { player.Summary("submission"); player.Detail("suppressed score"); player.Complete("result"); }
        Check(records.Count == 2 && records.All(r => r.Level == LogLevel.Info), "Existing detail switch suppresses calculations without losing command summaries");
        records.Clear();
        using (var warning = Scope()) { warning.Issue("NativeTransferException"); warning.Complete("refused"); }
        Check(records.Count == 1 && records[0].Level == LogLevel.Warn && records[0].Text.Contains("NativeTransferException"),
            "Implementation failures keep Warn even when Debug details are disabled");
        records.Clear(); allowed = false;
        using (var hidden = Scope(true)) { hidden.Summary("submission"); hidden.Issue("NativeTransferException"); hidden.Complete("result"); }
        Check(records.Count == 0, "Consolidated records respect the same kingdom filter at every severity");
        allowed = detailed = true;
        try
        {
            using (var interrupted = Scope()) { interrupted.Detail("captured before failure"); throw new InvalidOperationException("BusinessFailure"); }
        }
        catch (InvalidOperationException ex) when (ex.Message == "BusinessFailure") { }
        Check(records.Count == 1 && records[0].Text.Contains("captured before failure") && records[0].Text.Contains("No final answer"),
            "Managed failures retain captured evidence and an incomplete marker without replacing the exception");
        records.Clear();
        using (var multiple = Scope())
        {
            multiple.Detail("Site One"); multiple.Detail("same numeric factors");
            multiple.Detail("Site Two"); multiple.Detail("same numeric factors"); multiple.Complete("bundle refused");
        }
        Check(records.Count == 1 && Occurrences(records[0].Text, "same numeric factors") == 2 && records[0].Text.Contains("Site Two"),
            "Identical numbers from distinct fiefs cannot be removed by generic text deduplication");
        records.Clear();
        using (var cause = Scope(true))
        {
            cause.Issue("CombinationNotImproved");
            Check(cause.LastIssue == "CombinationNotImproved", "Final summaries must retain the actual package refusal, not relabel it as low payment");
            cause.Complete(CouncilDiagnostics.OfferReason(cause.LastIssue), true);
        }
        Check(Occurrences(records.Single(r => r.Level == LogLevel.Debug).Text, "CombinationNotImproved") == 1,
            "An exact cause already present in the outcome is not printed twice");
        records.Clear();
        using (var large = Scope())
        {
            for (int i = 0; i < 400; i++) large.Detail("unique segment " + i + ": " + new string('x', 250));
            large.Complete("complete large evaluation");
        }
        Check(records.Count == 1 && Occurrences(records[0].Text, "unique segment ") == 400 && records[0].Text.Length > 100000,
            "Large evaluation records cannot be sampled, split or truncated during consolidation");
        using (var brokenSink = new NegotiationLogContext(id => "context", false, () => true, () => true,
            (level, text) => throw new InvalidOperationException("WriteFailure"), () => throw new InvalidOperationException("FlushFailure")))
        { brokenSink.Detail("evidence"); brokenSink.Complete("result"); }

        var a = Named("Candidate A"); var b = Named("Alternative B"); var d = Named("Alternative D"); var voter = Named("Recipient");
        int threats = 0, prices = 0, saturation = 0;
        CooperationVoter Input() => new CooperationVoter(1000, 1, 0, 0, 0, 0,
            clan => { threats++; return new CooperationThreat(1, clan == a ? 2 : 3, -40, 1.2); },
            weight => { prices++; return new[] { 0, 20, 60, 100, 150 }[weight]; },
            clan => { saturation++; return new SettlementFiefSaturation(3, -1); }, false);
        var candidates = new[] { a, b, d }; var ballots = new[] { new ClanVote(voter, null, 0, 0) };
        var input = Input();
        var noTrace = FiefSupportPriceModel.QuoteState(a, voter, candidates, ballots, input, 0, 5000, 5000);
        Check(threats == 3 && prices == 4 && saturation == 3, "Expected original captured input count");
        threats = prices = saturation = 0;
        var fragments = new List<string>();
        var traced = FiefSupportPriceModel.QuoteState(a, voter, candidates, ballots, input, 0, 5000, 5000, fragments.Add);
        Check(noTrace.Amount == traced.Amount && noTrace.Vote?.VoteWeight == traced.Vote?.VoteWeight && noTrace.Vote?.Influence == traced.Vote?.Influence &&
            threats == 3 && prices == 4 && saturation == 3, "Consolidation must not alter calculation or reread game factors");
        var combined = fragments.Where(t => t.Contains("search ceiling") && t.Contains("submitted amount")).ToArray();
        Check(combined.Length == 1 && combined[0].Contains("5000") && combined[0].Contains("base threat"), "Equal ceiling and actual quote share one full factor sample with both roles");
        Check(fragments.Count(t => t.Contains("For Alternative B,")) == 1 && fragments.Count(t => t.Contains("For Alternative D,")) == 1,
            "Each unpaid alternative has one complete factor block; distinct candidates with identical scores remain distinct");
        Check(fragments.Any(t => t.Contains("strictly exceed")) && fragments.Any(t => t.Contains("one through four votes")) &&
            fragments.Any(t => t.Contains("combined fief adjustment") && t.Contains("base benefit before payment")) &&
            fragments.All(t => !t.Contains("{V")), "Merged quote retains aggregate and individual factors, baseline, strict threshold, vote-price tiers and resolved placeholders");
        records.Clear();
        using (var log = Scope()) { foreach (var part in fragments) log.Detail(part); log.Complete("result"); }
        Check(records.Count == 1 && fragments.All(part => records[0].Text.Contains(part)), "Every complete factor block reaches the single final evaluation record");
        int sectionCount = fragments.Count;
        fragments.Clear();
        var zero = FiefSupportPriceModel.QuoteState(a, voter, candidates, ballots, input, 0, 0, 0, fragments.Add);
        Check(zero.Amount == 0 && fragments.Count(t => t.Contains("search ceiling") && t.Contains("minimum acceptable amount") && t.Contains("submitted amount")) == 1,
            "Equal minimum, ceiling and submission retain all three roles in a single sample");
        fragments.Clear();
        FiefSupportPriceModel.QuoteState(a, voter, candidates, ballots, input, 0, 5000, 1, fragments.Add);
        Check(fragments.Count(t => t.StartsWith("At ")) == 3, "Different minimum, ceiling and submitted amounts must not be merged");
        Console.WriteLine($"PASS merged refusal 4->1, player severity/correlation, warning/scope/exception handling, distinct-fief and large-record preservation, one factor block per alternative, equal/distinct amount roles, {sectionCount} captured quote sections -> one record, unchanged quotes and input reads");
    }
}
