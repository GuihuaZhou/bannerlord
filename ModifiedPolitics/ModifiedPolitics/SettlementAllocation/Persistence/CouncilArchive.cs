// Campaign-owned council journal. Native decisions own the queue and native heroes own all actual balances.
// Only additive string data is synced; native clan references are rebound after load, never in SyncData.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using ModifiedPolitics.ClanCooperation.Models;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Persistence
{
    internal sealed class CouncilArchive
    {
        private XElement _root = new XElement("councils");
        private XElement _pledges = new XElement("pledges");
        internal IEnumerable<XElement> Payments => _root.Elements("debt");
        internal static int Day => (int)Campaign.Current.Models.CampaignTimeModel.CampaignStartTime.ElapsedDaysUntilNow;

        /// <summary>Legacy saves have neither a meeting nor a debt. Never replace malformed data with an empty journal.</summary>
        internal void Sync(IDataStore store)
        {
            string data = store.IsLoading ? null : _root.ToString(SaveOptions.DisableFormatting);
            store.SyncData("_modifiedPoliticsFiefCouncilsV1", ref data);
            // Old saves have no prepaid votes. The existing ballot and debt formats remain unchanged.
            string prepaid = store.IsLoading ? null : _pledges.ToString(SaveOptions.DisableFormatting);
            store.SyncData("_modifiedPoliticsPrepaidFiefVotesV1", ref prepaid);
            if (store.IsLoading) _pledges = string.IsNullOrEmpty(prepaid) ? new XElement("pledges") : XElement.Parse(prepaid);
            if (store.IsLoading) _root = string.IsNullOrEmpty(data) ? new XElement("councils") : XElement.Parse(data);
        }

        private IEnumerable<XElement> Prepaid(SettlementClaimantDecision d) => _pledges.Elements("pledge")
            .Where(p => (string)p.Attribute("realm") == d.Kingdom?.StringId &&
                        (string)p.Attribute("site") == d.Settlement?.StringId);

        /// <summary>Read the agreed vote, never a payment instruction. The native queue admits one decision per site.</summary>
        internal ClanVote Pledge(SettlementClaimantDecision decision, Clan voter, Clan beneficiary)
        {
            var row = Prepaid(decision).SingleOrDefault(p => (string)p.Attribute("by") == voter.StringId &&
                (string)p.Attribute("for") == beneficiary.StringId);
            return row == null ? null : new ClanVote(voter, beneficiary, (int)row.Attribute("cost"), (int)row.Attribute("weight"));
        }

        /// <summary>Construct the complete replacement before publishing it. No payment or callback occurs here.</summary>
        internal void Sign(IReadOnlyDictionary<SettlementClaimantDecision, ClanVote> votes)
        {
            var next = new XElement(_pledges);
            foreach (var pair in votes)
            {
                var d = pair.Key;
                var vote = pair.Value;
                if (Contains(d) || Pledge(d, vote.Voter, vote.Target) != null)
                    throw new InvalidOperationException("DuplicatePrepaidVote");
                var row = Vote(vote);
                row.Name = "pledge";
                row.SetAttributeValue("realm", d.Kingdom.StringId);
                row.SetAttributeValue("site", d.Settlement.StringId);
                next.Add(row);
            }
            _pledges = next;
        }

        /// <summary>Discard a superseded promise without touching an already settled gift.</summary>
        internal void ClearPledges(SettlementClaimantDecision decision) => Prepaid(decision).Remove();

        private XElement Find(SettlementClaimantDecision d) => _root.Elements("session").SingleOrDefault(e =>
            (string)e.Attribute("realm") == d.Kingdom?.StringId && (string)e.Attribute("site") == d.Settlement?.StringId);

        internal bool Contains(SettlementClaimantDecision d) => Find(d) != null;

        /// <summary>Reopening a formally voted meeting must not roll again or create a second liability.</summary>
        internal string Read(SettlementClaimantDecision d) => Find(d)?.ToString(SaveOptions.DisableFormatting);

        /// <summary>Read one published internal ballot after load without replaying the election or its payments.</summary>
        internal ClanVote PublishedVote(SettlementClaimantDecision decision, Clan voter, Clan member)
        {
            var bloc = Find(decision)?.Elements("bloc").FirstOrDefault(b =>
                b.Elements("vote").Any(v => (string)v.Attribute("by") == member.StringId));
            var row = bloc?.Elements("vote").FirstOrDefault(v => (string)v.Attribute("by") == voter.StringId);
            if (row == null) return null;
            var target = decision.Kingdom.Clans.FirstOrDefault(c => c.StringId == (string)row.Attribute("for"));
            return target == null ? new ClanVote(voter, null, 0, 0)
                : new ClanVote(voter, target, (int)row.Attribute("cost"), (int)row.Attribute("weight"));
        }

        /// <summary>Only the temporary election is removed. Debts survive both conclusion and cancellation.</summary>
        internal void End(SettlementClaimantDecision d)
        {
            Find(d)?.Remove();
            ClearPledges(d);
        }

        private static XElement ClanId(Clan c) => new XElement("candidate", c.StringId);
        private static XElement Vote(ClanVote v) => new XElement("vote", new XAttribute("by", v.Voter.StringId),
            new XAttribute("for", v.Target?.StringId ?? ""), new XAttribute("cost", v.Influence),
            new XAttribute("weight", v.VoteWeight), v.CooperationScore.HasValue ? new XAttribute("value", v.CooperationScore.Value) : null);

        /// <summary>Keep the original application scores for the ruler and diagnostics, even after a nominee exits.</summary>
        private static XElement Claim(SettlementClaimEvaluation row) => new XElement("claim",
            new XAttribute("clan", row.Clan.StringId), new XAttribute("score", row.Willingness),
            new XAttribute("weight", row.Weight), new XAttribute("cost", row.Cost),
            new XAttribute("reason", (int)row.Reason), row.QuoteAttempts.Select(a => new XElement("quote",
                new XAttribute("weight", a.Weight), new XAttribute("cost", a.Cost), new XAttribute("result", (int)a.Result))));

        /// <summary>Record a formal decision exactly once, before dispatching native callbacks. No gold is held in escrow.</summary>
        internal void Record(SettlementElectionResult election)
        {
            var d = election.Decision;
            if (Find(d) != null) throw new InvalidOperationException("DuplicateCouncil");
            _root.Add(Snapshot(election, d.Kingdom.StringId, d.Settlement.StringId));
            ClearPledges(d);
        }

        /// <summary>Save immutable election inputs separately from the mutable payment schedules.</summary>
        internal static XElement Snapshot(SettlementElectionResult election, string realm, string site) =>
            new XElement("session", new XAttribute("realm", realm),
                new XAttribute("site", site), election.ClaimantClans.Select(ClanId), election.AiClaimEvaluations.Select(Claim),
                election.DisplayVotes.Select(Vote), election.Councils.Select(m => new XElement("bloc",
                    new XAttribute("chair", m.Chair.StringId), new XAttribute("winner", m.Nominee?.StringId ?? ""),
                    new XAttribute("exit", m.Withdrawn), new XAttribute("tie", m.Tied), new XAttribute("round", m.Rounds),
                    new XAttribute("stable", m.Stable), m.Applicants.Select(ClanId), m.Votes.Select(Vote),
                    m.Agreements.Select(a => new XElement("agreement", new XAttribute("payer", a.From.StringId),
                        new XAttribute("payee", a.To.StringId), new XAttribute("total", a.Amount),
                        new XAttribute("periodic", a.Periodic))))));

        /// <summary>One schedule per accepted deal. Store the principal and actual payments, not a shadow balance.</summary>
        internal XElement Obligate(CouncilOffer deal, SettlementClaimantDecision decision)
        {
            var entry = new XElement("debt", new XAttribute("payer", deal.From.StringId),
                new XAttribute("payee", deal.To.StringId), new XAttribute("site", decision.Settlement.StringId),
                new XAttribute("total", deal.Amount), new XAttribute("paid", 0),
                new XAttribute("start", Day), new XAttribute("periodic", deal.Periodic));
            _root.Add(entry);
            return entry;
        }

        /// <summary>Drop ballots for departed clans or withdrawn candidates. Rebind current objects without rerolling.</summary>
        internal static SettlementElectionResult Restore(string data, SettlementClaimantDecision decision, Clan[] eligible,
            Clan[] voters, ClanPoliticalPowerSnapshot power, bool interactive, Clan player, Clan ruler)
        {
            var root = XElement.Parse(data);
            var byId = voters.ToDictionary(c => c.StringId);
            Clan Resolve(string id) => byId.TryGetValue(id, out var found) ? found : null;
            Clan[] Applicants(XElement e) => e.Elements("candidate").Select(x => Resolve(x.Value))
                .Where(c => c != null && eligible.Contains(c)).ToArray();
            ClanVote[] Votes(XElement e, Clan[] candidates)
            {
                var votes = new List<ClanVote>();
                foreach (var v in e.Elements("vote"))
                {
                    var voter = Resolve((string)v.Attribute("by"));
                    if (voter == null) continue;
                    var target = Resolve((string)v.Attribute("for"));
                    votes.Add(target == null || !candidates.Contains(target) ? new ClanVote(voter, null, 0, 0) :
                        new ClanVote(voter, target, (int)v.Attribute("cost"), (int)v.Attribute("weight"), (float?)v.Attribute("value")));
                }
                return votes.ToArray();
            }
            var claims = root.Elements("claim").Select(e => new SettlementClaimEvaluation(
                Resolve((string)e.Attribute("clan")), (double)e.Attribute("score"), (int)e.Attribute("weight"),
                (int)e.Attribute("cost"), (SettlementClaimReason)(int)e.Attribute("reason"),
                e.Elements("quote").Select(q => new SettlementClaimQuoteAttempt((int)q.Attribute("weight"),
                    (int)q.Attribute("cost"), (ClaimQuoteResult)(int)q.Attribute("result"))).ToList()))
                .Where(c => c.Clan != null).ToArray();
            var meetings = root.Elements("bloc").Select(e => new FiefCouncil
            {
                Chair = Resolve((string)e.Attribute("chair")), Nominee = Resolve((string)e.Attribute("winner")),
                Withdrawn = (bool)e.Attribute("exit"), Tied = (bool)e.Attribute("tie"), Rounds = (int)e.Attribute("round"),
                Stable = (bool)e.Attribute("stable"), Applicants = Applicants(e), Votes = Votes(e, Applicants(e)),
                Agreements = e.Elements("agreement").Select(a => new
                    { From = Resolve((string)a.Attribute("payer")), To = Resolve((string)a.Attribute("payee")), Row = a })
                    .Where(a => a.From != null && a.To != null)
                    .Select(a => new CouncilOffer(a.From, a.To, (int)a.Row.Attribute("total"), (bool)a.Row.Attribute("periodic")))
                    .ToArray()
            }).ToArray();
            var remaining = Applicants(root);
            var all = Votes(root, remaining);
            bool manual = interactive && player != ruler && remaining.Length > 0 && voters.Contains(player);
            var prepared = all.SingleOrDefault(v => v.Voter == player);
            return new SettlementElectionResult(decision, eligible, voters, remaining,
                all.Where(v => !manual || v.Voter != player).ToArray(), manual, claims, power,
                Array.Empty<SettlementCooperation>(), ruler, prepared, null).WithCouncils(meetings);
        }
    }
}
