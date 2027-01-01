// Fief council records belong to one election. Only formal ballots and outstanding payments survive a save.
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using ModifiedPolitics.SettlementAllocation.Models;

namespace ModifiedPolitics.SettlementAllocation.Domain
{
    internal sealed class CouncilOffer
    {
        internal readonly Clan From, To;
        internal readonly int Amount;
        internal readonly bool Periodic;
        internal CouncilOffer(Clan from, Clan to, int amount, bool periodic)
        {
            if (amount <= 0 || from == to || from == null || to == null)
                throw new ArgumentException("InvalidCouncilOffer");
            From = from;
            To = to;
            Amount = amount;
            Periodic = periodic;
        }
    }

    internal enum CouncilQuestion { Ballot, Bid, Accept, Tie, Withdraw, Result, RoundBoundary, RulingResult }

    // Each prompt is a closed list. UI cannot supply a forged price, candidate or weight.
    internal sealed class CouncilPrompt
    {
        internal CouncilQuestion Question;
        internal int Round, Available;
        internal Clan Subject;
        internal ClanVote[] PublicVotes;
        internal CouncilOffer[] Published;
        internal Clan[] Candidates;
        internal object[] Options;
        internal int Index;
        internal object Answer => Options[Index];
    }

    internal sealed class FiefCouncil
    {
        // A prepaid promise belongs to this ballot only. It is never a CouncilOffer or a debt.
        internal readonly HashSet<Clan> Prepaid = new HashSet<Clan>();
        internal bool FixedPlayerOpening;
        internal bool StepRounds;
        internal Clan Chair;
        internal Clan[] Applicants;
        internal ClanVote[] Votes;
        internal CouncilOffer[] Agreements = Array.Empty<CouncilOffer>();
        internal Clan Nominee;
        internal bool Withdrawn, Tied, Stable;
        internal int Rounds;
        internal CouncilTrace Trace;

        /// <summary>Each voter keeps the exact final commitment or abstains. There is no extra bloc ballot.</summary>
        internal IEnumerable<ClanVote> KingdomVotes()
        {
            foreach (var vote in Votes)
                yield return !Withdrawn && Nominee != null && vote.Target == Nominee
                    ? vote : new ClanVote(vote.Voter, null, 0, 0);
        }
    }

    // Transient diagnostics are allocated only for eligible Debug meetings and never included in a save.
    internal sealed class CouncilTrace
    {
        internal bool Calculations;
        internal ClanVote[] Initial;
        internal Dictionary<Clan, int> Budgets, Wealth;
        internal Dictionary<Clan, double> Willingness;
        internal readonly List<CouncilRoundTrace> Rounds = new List<CouncilRoundTrace>();
    }

    // One attempted payment, kept only until the current confirmation or daily batch is logged.
    internal sealed class CouncilPaymentTrace
    {
        internal Clan Payer, Payee;
        internal string Site;
        internal int Due, Paid, Remaining, Period;
        internal bool Late;
        internal Exception Error;
    }

    internal sealed class CouncilRoundTrace
    {
        internal int Round, Bids, Accepted;
        internal int Released;
        internal readonly List<CouncilActionTrace> Actions = new List<CouncilActionTrace>();
    }

    internal enum CouncilBidSkip { None, Budget, Backed, Probability, Existing, Manual }

    // Capture each change before the next response can replace the same voter's ballot.
    internal sealed class CouncilActionTrace
    {
        internal ClanVote Before, After;
        internal CouncilOffer Offer, Replaced;
        internal Clan Bidder;
        internal CouncilBidSkip Skip;
        internal int Proposed;
        internal Clan[] Supporters;
        internal CouncilOffer[] CancelledOffers;
        internal List<(Clan Candidate, SettlementSupport Support)> Alternatives;
        internal CouncilBidTrace Bid;
        internal SettlementVoteProjection? Elimination;
        internal int Revoked;
        internal bool Withdrew;
        internal double? SelfNet;
    }

    internal enum SupportFailure { None, NoInfluence, LowInterest, Unaffordable, InvalidQuote }

    internal sealed class CouncilBidTrace
    {
        internal int Available, Votes, Competing, Reserved;
        internal int Chance, Roll, BaseAmount, RecipientGold;
        internal bool Raised, Capped;
        internal double Support;
        internal int? Relation;
        internal SupportFailure Failure;
        internal double Stock, Limit, Benefit;
        internal int Weight, Price;
        internal bool Related, Unattended, NoImprovement;
        internal double? Before, Value, Standing;
        internal double Bonus;
        internal bool Accepted, Player;
    }
}
