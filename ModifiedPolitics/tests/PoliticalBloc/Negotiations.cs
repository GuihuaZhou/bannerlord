// Offline contract and payment integration tests against production journal/services. No native campaign required.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Models;
using ModifiedPolitics.SettlementAllocation.Persistence;
using ModifiedPolitics.SettlementAllocation.Services;

internal static partial class Program
{
    private static void Negotiations()
    {
        var balances = new Dictionary<string, int> { ["ha"] = 10000, ["hb"] = 10000, ["hc"] = 10000 };
        long Capacity(string key) => key.StartsWith("gold:") ? balances[key.Substring(5)] : 1;
        NegotiationAgreement Package(string payer, string[] meetings, int amount, string candidate = null, bool periodic = false) => new NegotiationAgreement
        {
            Realm = "realm", Payer = candidate ?? payer, Payee = "c", FromHero = "h" + payer, ToHero = "hc",
            Context = "Named fief", Phase = NegotiationPhase.Faction, Amount = amount, Periodic = periodic,
            Support = meetings.Select(m => new NegotiationSupportClause(m, "c", candidate ?? payer, 50, 20, 1)).ToArray(),
            Resources = Array.Empty<NegotiationResourceClause>()
        };
        var journal = new NegotiationJournal();
        double Value(XElement[] rows) => NegotiationPackageModel.Value(rows, balances["hc"]);
        bool ResolvePackage(string id, bool? choice = null) => journal.Resolve(id, Capacity, Value, choice,
            pool => new NegotiationPackageAccumulator(pool, balances["hc"], journal.Find(id)), new NegotiationSearchMetrics());
        string Add(NegotiationAgreement a, bool? manual = null)
        {
            string id = journal.Propose(a, Capacity);
            Check(ResolvePackage(id, manual), "Expected package acceptance");
            return id;
        }
        string first = Add(Package("a", new[] { "1:Faction:chair", "2:Faction:chair" }, 100));
        journal.Complete("1:Faction:chair", (v, c) => true);
        Check(NegotiationJournal.Remaining(journal.Find(first)) == 100, "First meeting must not split reward");
        string saved = journal.Export();
        journal = new NegotiationJournal(); journal.Import(saved);
        Check(journal.Reserved("gold:ha") == 100, "Cross-meeting resource reservation survives load");
        var payments = new NegotiationPaymentService();
        int transfers = 0;
        Action<string, string, int> transfer = (from, to, amount) =>
        { transfers++; balances[from] -= amount; balances[to] += amount; };
        void Process(int day = 0) => payments.Process(journal, day, e => true, id => balances[id], transfer, (e, ex) => { });
        Process(); Check(transfers == 0, "Must wait for every meeting");
        journal.Complete("2:Faction:chair", (v, c) => true); Process();
        Check(transfers == 1 && balances["ha"] == 9900 && balances["hc"] == 10100, "Whole package pays once");
        journal.Complete("2:Faction:chair", (v, c) => false); Process();
        saved = journal.Export(); journal.Import(saved); Process();
        Check(transfers == 1 && NegotiationJournal.State(journal.Find(first)) == AgreementState.Fulfilled, "Duplicate events and reload never replay payment");

        journal = new NegotiationJournal();
        string a = Add(Package("a", new[] { "shared" }, 100));
        string b = Add(Package("a", new[] { "shared" }, 100));
        Check(NegotiationJournal.State(journal.Find(a)) == AgreementState.Accepted && journal.Reserved("gold:ha") == 200,
            "Same support action may satisfy two compatible agreements");
        string rival = journal.Propose(Package("b", new[] { "shared" }, 110), Capacity);
        Check(!ResolvePackage(rival), "Compatible combination beats a stronger individual rival");
        string stronger = Add(Package("b", new[] { "shared" }, 500));
        Check(NegotiationJournal.State(journal.Find(a)) == AgreementState.Superseded &&
            NegotiationJournal.State(journal.Find(b)) == AgreementState.Superseded, "Whole conflicting packages are replaced together");
        Check(journal.Reserved("gold:ha") == 0 && journal.Reserved("gold:hb") == 500, "Replacement releases entire old reservations");
        journal.Complete("shared", (v, c) => c == "b"); Process();
        Check(NegotiationJournal.State(journal.Find(stronger)) == AgreementState.Fulfilled, "Chosen rival fulfills");
        try { journal.Propose(Package("a", new[] { "shared" }, 100), Capacity); throw new Exception("Terminal meeting admitted"); }
        catch (InvalidOperationException ex) { Check(ex.Message == "NegotiationMeetingTerminal", "Terminal meeting rejection reason"); }

        journal = new NegotiationJournal();
        string tie = Add(Package("a", new[] { "tie" }, 100));
        string tied = journal.Propose(Package("b", new[] { "tie" }, 100), Capacity);
        Check(!ResolvePackage(tied) && NegotiationJournal.State(journal.Find(tie)) == AgreementState.Accepted, "Ties retain incumbent deterministically");
        string manual = journal.Propose(Package("b", new[] { "tie" }, 100), Capacity);
        Check(ResolvePackage(manual, true), "Player may explicitly choose an equal or worse feasible package");
        string decline = journal.Propose(Package("a", new[] { "other" }, 100), Capacity);
        Check(!ResolvePackage(decline, false) && NegotiationJournal.State(journal.Find(decline)) == AgreementState.Rejected,
            "Player rejection never runs automatic acceptance");

        journal = new NegotiationJournal();
        var exclusive = Package("a", new[] { "e1" }, 100);
        exclusive.Resources = new[] { new NegotiationResourceClause("person:one", 1), new NegotiationResourceClause("person:one", 1) };
        try { journal.Propose(exclusive, Capacity); throw new Exception("Internal exclusive conflict admitted"); }
        catch (InvalidOperationException ex) { Check(ex.Message == "NegotiationResourceConflict", "Internal resource conflict reason"); }
        exclusive.Resources = new[] { new NegotiationResourceClause("person:one", 1) };
        string held = journal.Propose(exclusive, Capacity);
        Check(journal.Reserved("person:one") == 1, "Effective pending proposal reserves resources");
        var other = Package("b", new[] { "e2" }, 100);
        other.Resources = new[] { new NegotiationResourceClause("person:one", 1) };
        try { journal.Propose(other, Capacity); throw new Exception("Cross-party exclusive conflict admitted"); }
        catch (InvalidOperationException ex) { Check(ex.Message == "NegotiationResourceConflict", "Cross-party resource conflict reason"); }
        journal.Cancel(held, "Withdrawn");
        Check(journal.Reserved("person:one") == 0, "Withdrawal releases pending reservations");
        string pendingLoad = journal.Propose(Package("a", new[] { "pending" }, 100), Capacity);
        journal.Import(journal.Export()); Process();
        Check(NegotiationJournal.State(journal.Find(pendingLoad)) == AgreementState.Proposed && journal.Reserved("gold:ha") == 100,
            "Pending proposals survive load without automatic acceptance or payment");
        journal.Cancel(pendingLoad, "PlayerDeclined");
        string released = Add(other);
        journal.Complete("e2", (v, c) => false); Process();
        Check(NegotiationJournal.State(journal.Find(released)) == AgreementState.ConditionsUnmet && journal.Reserved("gold:hb") == 0,
            "Unmet conditions terminate whole reward and release resources");

        journal = new NegotiationJournal();
        string shortfall = Add(Package("a", new[] { "poor" }, 100));
        balances["ha"] = 99; journal.Complete("poor", (v, c) => true);
        int beforeTransfers = transfers; Process(); balances["ha"] = 10000; Process();
        Check(NegotiationJournal.State(journal.Find(shortfall)) == AgreementState.Defaulted && transfers == beforeTransfers,
            "Insufficient funds default without partial payment or later retry");

        journal = new NegotiationJournal();
        string instalments = Add(Package("a", new[] { "periodic" }, 300, periodic: true));
        journal.Complete("periodic", (v, c) => true); Process();
        Check(NegotiationJournal.Remaining(journal.Find(instalments)) == 300, "Periodic reward starts after complete conditions");
        Process(7); Check(NegotiationJournal.Remaining(journal.Find(instalments)) == 200, "First weekly instalment");
        journal.Import(journal.Export()); Process(7);
        Check(NegotiationJournal.Remaining(journal.Find(instalments)) == 200, "Weekly receipt survives reload");
        balances["ha"] = 99; Process(14); balances["ha"] = 10000; Process(21);
        Check(NegotiationJournal.State(journal.Find(instalments)) == AgreementState.Defaulted && (int)journal.Find(instalments).Attribute("paid") == 100,
            "Later instalment shortfall terminates remaining reward without arrears");

        journal = new NegotiationJournal();
        string reentry = Add(Package("a", new[] { "reentry" }, 100));
        journal.Complete("reentry", (v, c) => true);
        transfer = (from, to, amount) =>
        {
            transfers++; balances[from] -= amount; balances[to] += amount;
            saved = journal.Export(); Process();
            throw new InvalidOperationException("PostTransferSubscriber");
        };
        beforeTransfers = transfers; Process();
        Check(transfers == beforeTransfers + 1 && NegotiationJournal.State(journal.Find(reentry)) == AgreementState.Fulfilled,
            "Post-transfer exception and synchronous reentry never repeat payment");
        journal.Import(saved); Process();
        Check(transfers == beforeTransfers + 1 && NegotiationJournal.State(journal.Find(reentry)) == AgreementState.Fulfilled,
            "Save inside native trade callback restores the published receipt");
        journal = new NegotiationJournal();
        string failed = Add(Package("a", new[] { "exception" }, 100));
        journal.Complete("exception", (v, c) => true);
        transfer = (from, to, amount) => throw new InvalidOperationException("BeforeNativeWrites");
        Process(); Process();
        Check(NegotiationJournal.State(journal.Find(failed)) == AgreementState.TransferFailed && (int)journal.Find(failed).Attribute("paid") == 0,
            "Failed native transfer has a terminal unperformed receipt");
        journal = new NegotiationJournal();
        string ambiguous = Add(Package("a", new[] { "ambiguous" }, 100));
        journal.Complete("ambiguous", (v, c) => true);
        transfer = (from, to, amount) => { balances[from] -= amount; throw new InvalidOperationException("BetweenNativeWrites"); };
        int originalGold = balances["ha"];
        Process(); Process();
        Check(NegotiationJournal.State(journal.Find(ambiguous)) == AgreementState.TransferFailed &&
            (int)journal.Find(ambiguous).Attribute("paid") == 0 && (int)journal.Find(ambiguous).Attribute("uncertainAttempt") == 100 &&
            balances["ha"] == originalGold - 100, "Ambiguous native effects retain evidence without false confirmed payment, retry or compensation");

        journal = new NegotiationJournal();
        string issue = journal.Issue("realm", "fief");
        string cross = Add(Package("a", new[] { issue + ":Faction:chair", "other:Faction:chair" }, 100));
        journal.EndIssue("realm", "fief"); Process();
        Check(NegotiationJournal.State(journal.Find(cross)) == AgreementState.Accepted, "Cancellation still waits for the other related meeting");
        journal.Complete("other:Faction:chair", (v, c) => true); Process();
        Check(NegotiationJournal.State(journal.Find(cross)) == AgreementState.ConditionsUnmet, "Cancellation cannot pay a partial package");
        Check(journal.Issue("realm", "fief") != issue, "Repeated fief decision has a new durable identity");

        journal = new NegotiationJournal();
        for (int i = 0; i < 16; i++)
        {
            var p = Package("a", new[] { "bounded" + i }, 50);
            string id = journal.Propose(p, Capacity);
            Check(journal.Resolve(id, Capacity, rows => rows.Length), "Bounded pool acceptance");
        }
        string limit = journal.Propose(Package("a", new[] { "overflow" }, 50), Capacity);
        Check(!ResolvePackage(limit) &&
            (string)journal.Find(limit).Attribute("reason") == "NegotiationSearchLimitExceeded" &&
            journal.Entries.Count(e => NegotiationJournal.State(e) == AgreementState.Accepted) == 16,
            "Search exhaustion rejects new submission and preserves authoritative incumbents");
        Console.WriteLine("PASS negotiation integration: whole packages, cross-meeting reload, compatible combinations, ties, both-side resources, player choice, cancellation, defaults, instalments, callbacks, replay and search bounds");
    }
}
