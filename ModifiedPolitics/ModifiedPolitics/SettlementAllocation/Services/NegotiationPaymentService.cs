// Negotiated rewards are executed once by the campaign service. The journal owns receipts;
// balance readers and the transfer delegate address native heroes, never a second money ledger.
using System;
using System.Linq;
using System.Xml.Linq;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Models;
using ModifiedPolitics.SettlementAllocation.Persistence;

namespace ModifiedPolitics.SettlementAllocation.Services
{
    internal sealed class NegotiationPaymentService
    {
        private bool _processing;

        /// <summary>Wait for every meeting, then settle the whole reward or its three weekly instalments.
        /// Each due amount must be fully affordable; shortfalls terminate without partial payment or arrears.
        /// Publish the receipt before the native post-transfer event can reenter or save. Native exceptions
        /// are reconciled against both balances; ambiguous changes are terminal and never retried.</summary>
        internal void Process(NegotiationJournal journal, int day, Func<XElement, bool> valid,
            Func<string, int> balance, Action<string, string, int> transfer, Action<XElement, Exception> report)
        {
            if (_processing) return;
            _processing = true;
            try
            {
                foreach (var e in journal.Entries.Where(NegotiationJournal.Live).ToArray())
                {
                    var state = NegotiationJournal.State(e);
                    if (!valid(e)) { journal.End((string)e.Attribute("id"), AgreementState.Cancelled, "ParticipantIneligible"); report(e, null); continue; }
                    if (state == AgreementState.Proposed) continue;
                    var support = e.Elements("support").Select(s => new NegotiationSupportResult(s.Attribute("met") != null,
                        (bool?)s.Attribute("met") == true)).ToArray();
                    var outcome = NegotiationSettlementModel.Evaluate(support, 0, 0);
                    if (outcome == NegotiationSettlementDecision.Waiting) continue;
                    if (outcome == NegotiationSettlementDecision.ConditionsUnmet)
                    { journal.End((string)e.Attribute("id"), AgreementState.ConditionsUnmet,
                        "WholePackageConditionsUnmet:" + string.Join(",", e.Elements("support").Where(s => (bool?)s.Attribute("met") == false)
                            .Select(s => (string)s.Attribute("outcomeReason")).Distinct())); report(e, null); continue; }
                    if (e.Attribute("start") == null) e.SetAttributeValue("start", day);
                    int total = (int)e.Attribute("amount"), paid = (int)e.Attribute("paid");
                    bool periodic = (bool)e.Attribute("periodic");
                    int due = CouncilSettlementService.Due(total, paid, day - (int)e.Attribute("start"), periodic);
                    if (paid == total) { journal.End((string)e.Attribute("id"), AgreementState.Fulfilled, "RewardFulfilled"); report(e, null); continue; }
                    if (due == 0) continue;
                    string from = (string)e.Attribute("fromHero"), to = (string)e.Attribute("toHero");
                    int before = balance(from), received = balance(to);
                    if (NegotiationSettlementModel.Evaluate(support, due, Math.Max(0, before)) == NegotiationSettlementDecision.Defaulted ||
                        received > int.MaxValue - due)
                    { journal.End((string)e.Attribute("id"), AgreementState.Defaulted, "RewardUnavailable"); report(e, null); continue; }
                    e.SetAttributeValue("state", AgreementState.Paying);
                    e.SetAttributeValue("paid", paid + due);
                    e.SetAttributeValue("debitBefore", before);
                    e.SetAttributeValue("creditBefore", received);
                    e.SetAttributeValue("attempt", due);
                    Exception failure = null;
                    try { transfer(from, to, due); }
                    catch (Exception ex) { failure = ex; }
                    int after = balance(from), credited = balance(to);
                    e.SetAttributeValue("debitAfter", after);
                    e.SetAttributeValue("creditAfter", credited);
                    if (failure != null && (after != before - due || credited != received + due))
                    {
                        // A definitely unexecuted transfer has no paid receipt. Ambiguous effects remain recorded,
                        // with their observed balances for intervention; neither case retries or compensates.
                        e.SetAttributeValue("paid", paid);
                        if (after != before || credited != received) e.SetAttributeValue("uncertainAttempt", due);
                        journal.End((string)e.Attribute("id"), AgreementState.TransferFailed, "NativeTransferException");
                    }
                    else if (paid + due == total) journal.End((string)e.Attribute("id"), AgreementState.Fulfilled, "RewardFulfilled");
                    report(e, failure);
                }
            }
            finally { _processing = false; }
        }
    }
}
