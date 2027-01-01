// Internal fief voting writes no influence. This service settles final pair relations and council obligations.
// Native hero balances are authoritative. Campaign callbacks may throw after a native transfer has succeeded.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Models;
using ModifiedPolitics.SettlementAllocation.Persistence;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace ModifiedPolitics.SettlementAllocation.Services
{
    internal static class CouncilSettlementService
    {
        /// <summary>Formal entry only, never preview. Preflight both endpoints before recording any effects.</summary>
        internal static void Confirm(CouncilArchive archive, SettlementElectionResult result, Action publish = null)
        {
            var d = result.Decision;
            if (result.Councils.Length == 0 || publish == null && archive.Contains(d)) return;
            var pairs = new List<SettlementRelationChange>();
            foreach (var m in result.Councils)
            {
                bool adjudicated = m.StepRounds && m.Chair == Clan.PlayerClan && m.Nominee != null && !m.Withdrawn;
                int highest = m.Applicants.Select(c => m.Votes.Where(v => v.Target == c).Sum(v => v.VoteWeight)).DefaultIfEmpty().Max();
                bool overridden = m.Votes.Where(v => v.Target == m.Nominee).Sum(v => v.VoteWeight) < highest;
                for (int i = 0; i < m.Votes.Length; i++)
                    for (int j = i + 1; j < m.Votes.Length; j++)
                    {
                        var a = m.Votes[i];
                        var b = m.Votes[j];
                        int raw = SettlementRelationModel.OrdinaryPairDelta(a, b);
                        var other = a.Voter == m.Chair ? b : b.Voter == m.Chair ? a : null;
                        int ruling = adjudicated && other != null
                            ? SettlementRelationModel.RoyalDelta(other, m.Nominee, d.Settlement.IsTown, overridden, m.Applicants)
                            : 0;
                        if (raw == 0 && ruling == 0) continue;
                        var change = new SettlementRelationChange(a.Voter.Leader, b.Voter.Leader, raw, ruling, 0,
                            SettlementRelationModel.ClampDelta((long)raw + ruling));
                        SettlementRelationshipReader.Read(change.First, change.Second, change.FirstClan, change.SecondClan, d);
                        pairs.Add(change);
                    }
                foreach (var group in m.Agreements.GroupBy(x => x.From))
                    if (group.Sum(x => (long)x.Amount) > group.Key.Gold || group.Any(a =>
                        !m.Votes.Any(v => v.Voter == a.To && v.Target == a.From && v.VoteWeight > 0)))
                        throw new InvalidOperationException("InvalidCouncilPayment");
            }
            if (publish == null) archive.Record(result);
            else publish();
            var pending = result.Councils.SelectMany(m => m.Agreements)
                .Select(a => (Offer: a, Entry: archive.Obligate(a, d))).ToArray();
            var payments = new List<CouncilPaymentTrace>();
            var relations = new List<(SettlementRelationChange Pair, int Before, int After)>();
            foreach (var item in pending)
                Pay(item.Entry, item.Offer.From, item.Offer.To, payments);
            foreach (var change in pairs)
            {
                try
                {
                    int before = SettlementRelationshipReader.Read(change.First, change.Second, change.FirstClan, change.SecondClan, d);
                    int target = SettlementRelationModel.ClampTarget(before, change.Delta);
                    if (before != target) ChangeRelationAction.SetRelationBetweenHeroes(change.First, change.Second, target, false);
                    relations.Add((change, before, CharacterRelationManager.GetHeroRelation(change.First, change.Second)));
                }
                catch (Exception ex) { CouncilDiagnostics.RelationFailed(d, change, ex); }
            }
            CouncilDiagnostics.Meetings(result);
            CouncilDiagnostics.Relations(d, relations);
            CouncilDiagnostics.Payments(payments);
        }

        /// <summary>Three weekly instalments. Cumulative amounts avoid rounding losses and preserve actual arrears.</summary>
        internal static int Due(int total, int paid, int elapsed, bool periodic)
        {
            int steps = periodic ? Math.Min(3, Math.Max(0, elapsed / 7)) : 3;
            return Math.Max(0, (int)((long)total * steps / 3) - paid);
        }

        /// <summary>Retry only amounts actually owed. An extinguished clan never routes gold to a null endpoint.</summary>
        internal static void ProcessDue(CouncilArchive archive)
        {
            var rows = archive.Payments.ToArray();
            if (rows.Length == 0) return;
            var clans = Clan.All.ToLookup(c => c.StringId);
            var payments = new List<CouncilPaymentTrace>();
            foreach (var row in rows)
            {
                var payer = clans[(string)row.Attribute("payer")].FirstOrDefault();
                var payee = clans[(string)row.Attribute("payee")].FirstOrDefault();
                if (payer == null || payee == null || payer.IsEliminated || payee.IsEliminated)
                {
                    CouncilDiagnostics.Expired(payer, payee, (int)row.Attribute("total") - (int)row.Attribute("paid"), (string)row.Attribute("site"));
                    row.Remove();
                    continue;
                }
                Pay(row, payer, payee, payments);
            }
            CouncilDiagnostics.Payments(payments);
        }

        /// <summary>Limit transfers to real balances. A continuing shortfall generates one warning per overdue episode.</summary>
        private static void Pay(XElement entry, Clan payer, Clan payee,
            List<CouncilPaymentTrace> payments)
        {
            int total = (int)entry.Attribute("total");
            int paid = (int)entry.Attribute("paid");
            int elapsed = CouncilArchive.Day - (int)entry.Attribute("start");
            bool periodic = (bool)entry.Attribute("periodic");
            int due = Due(total, paid, elapsed, periodic);
            if (due == 0 || payer.Leader?.IsDead != false || payee.Leader?.IsDead != false) return;
            void Report(int actual, Exception error) => payments.Add(new CouncilPaymentTrace
            {
                Payer = payer, Payee = payee, Due = due, Paid = actual, Remaining = total - paid - actual,
                Site = (string)entry.Attribute("site"), Period = periodic ? Math.Min(3, elapsed / 7) : 0,
                Late = elapsed > 0, Error = error
            });
            var from = payer.Leader;
            var to = payee.Leader;
            int before = from.Gold, received = to.Gold;
            int amount = Math.Min(due, Math.Min(before, int.MaxValue - received));
            if (amount <= 0)
            {
                if (entry.Attribute("short") == null) Report(0, null);
                entry.SetAttributeValue("short", true);
                return;
            }
            // GiveGoldAction debits and credits before firing OnHeroOrPartyTradedGold. Keep callbacks from replaying this due.
            entry.SetAttributeValue("paid", paid + amount);
            bool alreadyShort = entry.Attribute("short") != null;
            Exception failure = null;
            try { GiveGoldAction.ApplyBetweenCharacters(from, to, amount, true); }
            catch (Exception ex)
            {
                failure = ex;
                if (from.Gold == before && to.Gold == received)
                {
                    amount = 0;
                    entry.SetAttributeValue("paid", paid);
                }
            }
            entry.SetAttributeValue("short", amount < due ? (object)true : null);
            if (paid + amount == total) entry.Remove();
            if (failure != null || !alreadyShort || amount == due)
                Report(amount, failure);
        }
    }
}
