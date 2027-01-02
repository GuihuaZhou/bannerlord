// Negotiation contracts contain identities and terms only. The campaign journal owns their lifecycle;
// native heroes and ballots remain authoritative. No saved native object references are introduced.
using System;
using System.Linq;

namespace ModifiedPolitics.SettlementAllocation.Domain
{
    internal enum NegotiationPhase { Faction, Kingdom }
    internal enum AgreementState { Proposed, Accepted, Rejected, Superseded, Cancelled, ConditionsUnmet, Paying, Fulfilled, Defaulted, TransferFailed }

    /// <summary>One indivisible support condition, including the quoted opportunity cost and vote strength.</summary>
    internal sealed class NegotiationSupportClause
    {
        internal string Meeting, Voter, Candidate, Context;
        internal int Minimum, Influence, Weight;
        internal NegotiationSupportClause(string meeting, string voter, string candidate, int minimum, int influence, int weight)
        {
            if (string.IsNullOrEmpty(meeting) || string.IsNullOrEmpty(voter) || string.IsNullOrEmpty(candidate) ||
                minimum < 0 || influence <= 0 || weight < 1 || weight > 4) throw new ArgumentException("InvalidSupportClause");
            Meeting = meeting; Voter = voter; Candidate = candidate;
            Minimum = minimum; Influence = influence; Weight = weight;
        }
    }

    /// <summary>Commitments are derived from contracts, including future exclusive person terms on either side.
    /// The runtime service currently admits money and support only; it must validate future term executors first.</summary>
    internal sealed class NegotiationResourceClause
    {
        internal string Resource;
        internal long Amount;
        internal NegotiationResourceClause(string resource, long amount)
        {
            if (string.IsNullOrEmpty(resource) || amount <= 0) throw new ArgumentException("InvalidResourceClause");
            Resource = resource; Amount = amount;
        }
    }

    /// <summary>A whole package has one reward, one phase, and any number of related meeting conditions.</summary>
    internal sealed class NegotiationAgreement
    {
        internal string Id, Realm, Payer, Payee, FromHero, ToHero, Context;
        internal int Amount;
        internal bool Periodic;
        internal NegotiationPhase Phase;
        internal NegotiationSupportClause[] Support;
        internal NegotiationResourceClause[] Resources;

        /// <summary>Validate shape before publication; duplicate meeting conditions cannot hide conflicting targets.</summary>
        internal void Validate()
        {
            if (string.IsNullOrEmpty(Realm) || string.IsNullOrEmpty(Payer) || string.IsNullOrEmpty(Payee) || Payer == Payee ||
                string.IsNullOrEmpty(FromHero) || string.IsNullOrEmpty(ToHero) || FromHero == ToHero || Amount < 0 ||
                Support == null || Support.Length == 0 || Resources == null ||
                Support.Any(s => s == null || s.Voter != Payee || s.Candidate != Payer) ||
                Support.Select(s => s.Meeting).Distinct().Count() != Support.Length ||
                Resources.Any(r => r == null || r.Resource == "gold:" + FromHero))
                throw new ArgumentException("InvalidNegotiationAgreement");
        }
    }
}
