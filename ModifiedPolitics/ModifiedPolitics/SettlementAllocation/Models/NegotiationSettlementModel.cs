// Negotiated fief commitments are evaluated across meetings in their owning phase. The campaign owns agreements;
// this model computes a decision only and never modifies votes, balances, or saved records.
using System;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal enum NegotiationSettlementDecision { Waiting, ConditionsUnmet, Ready, Defaulted }

    /// <summary>One support condition and the terminal state of its related faction or kingdom meeting.
    /// A cancelled meeting is terminal and its support condition is not satisfied.</summary>
    internal readonly struct NegotiationSupportResult
    {
        internal readonly bool MeetingTerminal, SupportSatisfied;
        internal NegotiationSupportResult(bool meetingTerminal, bool supportSatisfied)
        {
            MeetingTerminal = meetingTerminal;
            SupportSatisfied = supportSatisfied;
        }
    }

    internal static class NegotiationSettlementModel
    {
        /// <summary>Wait for every related meeting in the agreement's phase, then evaluate it as a whole.
        /// Insufficient funds is default only after all support conditions are satisfied. Availability is
        /// the actual current balance supplied by the caller, not a duplicated or frozen money ledger.</summary>
        internal static NegotiationSettlementDecision Evaluate(NegotiationSupportResult[] support,
            long amountDue, long payerBalance)
        {
            if (support == null || support.Length == 0) throw new ArgumentException("MissingNegotiationConditions");
            if (amountDue < 0 || payerBalance < 0) throw new ArgumentOutOfRangeException();
            foreach (var item in support)
                if (!item.MeetingTerminal) return NegotiationSettlementDecision.Waiting;
            foreach (var item in support)
                if (!item.SupportSatisfied) return NegotiationSettlementDecision.ConditionsUnmet;
            return payerBalance < amountDue ? NegotiationSettlementDecision.Defaulted : NegotiationSettlementDecision.Ready;
        }
    }
}
