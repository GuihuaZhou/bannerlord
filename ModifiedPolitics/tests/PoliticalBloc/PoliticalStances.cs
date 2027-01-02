// Exercise the production stance store and negotiation journal without a running campaign.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using ModifiedPolitics.PoliticalStances.Domain;
using ModifiedPolitics.PoliticalStances.Services;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Models;
using ModifiedPolitics.SettlementAllocation.Persistence;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

internal static partial class Program
{
    private static void PoliticalStances()
    {
        T Native<T>() where T : class => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
        var a = Native<Clan>();
        var b = Native<Clan>();
        var c = Native<Clan>();
        var first = Native<SettlementClaimantDecision>();
        var next = Native<SettlementClaimantDecision>();
        var cache = new PoliticalStanceCache();
        int calls = 0;
        PoliticalAttitude? Read(Clan owner, Clan target) =>
            cache.Attitude<SettlementAllocationStance, Clan>(owner, s => s.Decision == first, target);
        SettlementAllocationStance Ensure(Clan owner, SettlementClaimantDecision issue, bool refresh = false)
            => cache.Ensure<SettlementAllocationStance>(owner, s => s.Decision == issue, old =>
            {
                calls++;
                return new SettlementAllocationStance(issue, default, new[]
                {
                    new StanceOption<Clan>(a, refresh ? -3 : 3, -2, 1),
                    new StanceOption<Clan>(b, -2, -2, 1),
                    new StanceOption<Clan>(c, 1, -2, 1)
                }, old);
            }, refresh);

        Check(Read(a, b) == null && calls == 0, "Public read created a stance");
        var original = Ensure(a, first);
        Check(Ensure(a, first) == original && calls == 1, "Repeated lookup evaluated twice");
        Check(Read(a, a) == PoliticalAttitude.Support && Read(a, b) == PoliticalAttitude.Neutral &&
            Read(a, c) == PoliticalAttitude.Neutral && Read(b, a) == null, "Public attitude boundaries");
        Check(Ensure(b, first).Id != original.Id, "Owners share identity");
        Check(Ensure(a, first, true).Id == original.Id && Read(a, a) == PoliticalAttitude.Oppose &&
            original.Options[0].Attitude == PoliticalAttitude.Support, "Immutable refresh");
        var recaptured = Ensure(a, next);
        Check(recaptured.Id != original.Id && cache.All<SettlementAllocationStance>().Length == 3, "New occurrence");
        cache.Remove<SettlementAllocationStance>((_, s) => s.Decision == first);
        Check(Read(a, a) == null && Read(b, a) == null && Ensure(a, next) == recaptured, "Occurrence cleanup");
        cache.Clear();
        Check(cache.All<SettlementAllocationStance>().Length == 0, "Load boundary");
        try
        {
            new SettlementAllocationStance(first, default, original.Options.Concat(original.Options));
            throw new Exception("Duplicate target admitted");
        }
        catch (ArgumentException) { }

        var unassisted = SettlementStanceModel.Self(a, 500, 100, 0, null);
        var assisted = SettlementStanceModel.Self(a, 500, 100, 3, null);
        Check(unassisted.Score == 10 && assisted.Score == 13 &&
            SettlementStanceModel.Self(a, 500, 100, 3, null).Score == assisted.Score,
            "Promised standing must use original facts exactly once");
        Check(SettlementStanceModel.Self(a, 0, 100, 0, null).Attitude == PoliticalAttitude.Neutral, "Unwilling claim");
        var threat = new CooperationThreat(1, 1, 0, 1);
        var saturation = new SettlementFiefSaturation(-2, 1);
        Check(SettlementStanceModel.Rival(b, 5, threat, saturation, 0, 100, null).Score == 4 &&
            SettlementStanceModel.Rival(b, 5, threat, saturation, 20, 100, null).Attitude == PoliticalAttitude.Neutral &&
            SettlementStanceModel.Rival(b, 5, threat, saturation, 20, 0, null).Attitude == PoliticalAttitude.Oppose,
            "Binding support cost and depleted influence");

        var journal = new NegotiationJournal();
        var changes = new List<string[]>();
        string[] affected = null;
        journal.SupportChanged += (issues, parties) => { changes.Add(issues); affected = parties; };
        string Propose(string candidate, int price, params string[] sites) => journal.Propose(new NegotiationAgreement
        {
            Realm = "realm", Payer = candidate, Payee = "c", FromHero = "h" + candidate, ToHero = "hc",
            Amount = price, Phase = NegotiationPhase.Faction, Resources = Array.Empty<NegotiationResourceClause>(),
            Support = sites.Select(site => new NegotiationSupportClause(site + ":Faction:chair",
                "c", candidate, 50, 20, 2)).ToArray()
        }, _ => 10000);
        bool Accept(string id) => journal.Resolve(id, _ => 10000, rows => NegotiationPackageModel.Value(rows, 10000));
        IEnumerable<XElement> Clauses() => journal.Entries.SelectMany(e => e.Elements("support"));
        var firstOffer = Propose("a", 150, "1", "2");
        Check(changes.Count == 0 && SettlementStanceModel.Commitments(Clauses(), "a").Received == 0, "Proposal leaked");
        Check(Accept(firstOffer) && changes.Single().OrderBy(x => x).SequenceEqual(new[] { "1", "2" }), "Acceptance notification");
        var shared = Propose("a", 110, "1");
        Check(Accept(shared) && SettlementStanceModel.Commitments(Clauses(), "a").Received == 4 &&
            SettlementStanceModel.Commitments(Clauses(), "c").Costs["a"] == 40, "Shared ballots counted twice");
        Check(!Accept(Propose("b", 100, "1")) && changes.Count == 2, "Rejected proposal changed attitudes");
        var replacement = Propose("b", 900, "1", "3");
        Check(Accept(replacement) && changes.Count == 3 && changes.Last().OrderBy(x => x).SequenceEqual(new[] { "1", "2", "3" }),
            "Replacement must publish union once");
        Check(affected.OrderBy(x => x).SequenceEqual(new[] { "a", "b", "c" }), "Displaced party omitted");
        journal.Complete("1:Faction:chair", (_, _) => true);
        Check(changes.Last().Single() == "1" && SettlementStanceModel.Commitments(Clauses(), "b").Received == 2,
            "Completed support still effective");
        journal.Cancel(replacement, "Invalidated");
        Check(changes.Last().Single() == "3" && SettlementStanceModel.Commitments(Clauses(), "b").Received == 0,
            "Cancelled support still effective");
        Console.WriteLine("PASS political stance cache, public attitudes, occurrence cleanup and agreement changes");
    }
}
