// Vote diagnostics capture the state immediately before the voter commits; native clans own all resources.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.ClanCooperation.Models;
using ModifiedPolitics.SettlementAllocation.Models;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.SettlementAllocation.Domain
{
    internal sealed class CooperationThreat
    {
        internal CooperationThreat(double observer, double candidate, int relation, double ideology)
        {
            Observer = observer;
            Candidate = candidate;
            Relation = relation;
            Ideology = ideology;
            Base = ClanCooperationModel.BaseThreat(observer, candidate);
            RelationFactor = ClanCooperationModel.SettlementCooperationRelationFactor(relation);
            Value = Base * RelationFactor * Ideology;
        }

        internal double Observer { get; }
        internal double Candidate { get; }
        internal int Relation { get; }
        internal double Ideology { get; }
        internal double Base { get; }
        internal double RelationFactor { get; }
        internal double Value { get; }
    }

    internal sealed class CooperationVoter
    {
        internal CooperationVoter(double influence, int generosity, int calculating, int authoritarian,
            int oligarchic, int egalitarian, Func<Clan, CooperationThreat> threat, Func<int, int> quote,
            Func<Clan, SettlementFiefSaturation> saturation, bool landless)
        {
            if (double.IsNaN(influence) || double.IsInfinity(influence))
                throw new ArgumentOutOfRangeException(nameof(influence));
            Influence = Math.Max(0, influence);
            Landless = landless;
            Generosity = Math.Max(-2, Math.Min(2, generosity));
            Calculating = Math.Max(-2, Math.Min(2, calculating));
            Authoritarian = authoritarian;
            Oligarchic = oligarchic;
            Egalitarian = egalitarian;
            Threat = threat;
            Quote = quote;
            Saturation = saturation;
        }

        internal bool Landless { get; }
        internal double Influence { get; }
        internal int Generosity { get; }
        internal int Calculating { get; }
        internal int Authoritarian { get; }
        internal int Oligarchic { get; }
        internal int Egalitarian { get; }
        internal double Personality => 1 + 0.1 * Generosity - 0.1 * Calculating;
        internal Func<Clan, CooperationThreat> Threat { get; }
        internal Func<int, int> Quote { get; }
        internal Func<Clan, SettlementFiefSaturation> Saturation { get; }
    }

    // One frozen decision observation per voter per round, never a persistent ballot ledger.
    internal sealed class SettlementCooperation
    {
        internal SettlementCooperation(int round, int order, ClanVote oldVote, ClanVote vote, ClanVote best,
            double oldUtility, double bestUtility, double benefit, SettlementVoteProjection? projection, double subjective,
            double limit, string reason, double influence, double maxThreat, string quotes,
            double politicalBenefit, SettlementFiefSaturation saturation, SettlementVoteProjection? self,
            Clan[] revoked, int rejected)
        {
            Round = round; Order = order; OldVote = oldVote; Vote = vote; Best = best;
            OldUtility = oldUtility; BestUtility = bestUtility; Benefit = benefit;
            Projection = projection; Subjective = subjective; Limit = limit; Reason = reason;
            Influence = influence; MaxThreat = maxThreat; Quotes = quotes;
            PoliticalBenefit = politicalBenefit; Saturation = saturation; Self = self;
            Revoked = Array.AsReadOnly(revoked); Rejected = rejected;
        }
        internal int Round { get; }
        internal int Order { get; }
        internal ClanVote OldVote { get; }
        internal ClanVote Vote { get; }
        internal ClanVote Best { get; }
        internal double OldUtility { get; }
        internal double BestUtility { get; }
        internal double Benefit { get; }
        internal SettlementVoteProjection? Projection { get; }
        internal double Subjective { get; }
        internal double Limit { get; }
        internal string Reason { get; }
        internal double Influence { get; }
        internal double MaxThreat { get; }
        internal string Quotes { get; }
        internal double PoliticalBenefit { get; }
        internal SettlementFiefSaturation Saturation { get; }
        internal SettlementVoteProjection? Self { get; }
        internal IReadOnlyList<Clan> Revoked { get; }
        internal int Rejected { get; }
    }

    internal sealed class SettlementCooperationRound
    {
        internal SettlementCooperationRound(int number, Clan[] order, int[] before, int[] after, int changes)
        {
            Number = number; Order = Array.AsReadOnly(order.ToArray());
            Before = Array.AsReadOnly(before.ToArray()); After = Array.AsReadOnly(after.ToArray()); Changes = changes;
        }
        internal int Number { get; }
        internal IReadOnlyList<Clan> Order { get; }
        internal IReadOnlyList<int> Before { get; }
        internal IReadOnlyList<int> After { get; }
        internal int Changes { get; }
    }

    internal sealed class SettlementCooperationResult
    {
        internal SettlementCooperationResult(IEnumerable<ClanVote> votes, IEnumerable<SettlementCooperation> decisions,
            IEnumerable<SettlementCooperationRound> rounds, string reason, Clan[] initialCandidates, Clan[] remainingCandidates)
        {
            Votes = Array.AsReadOnly(votes.ToArray()); Decisions = Array.AsReadOnly(decisions.ToArray());
            Rounds = Array.AsReadOnly(rounds.ToArray()); Reason = reason;
            InitialCandidates = Array.AsReadOnly(initialCandidates);
            RemainingCandidates = Array.AsReadOnly(remainingCandidates);
        }
        internal IReadOnlyList<Clan> InitialCandidates { get; }
        internal IReadOnlyList<Clan> RemainingCandidates { get; }
        internal IReadOnlyList<ClanVote> Votes { get; }
        internal IReadOnlyList<SettlementCooperation> Decisions { get; }
        internal IReadOnlyList<SettlementCooperationRound> Rounds { get; }
        internal string Reason { get; }
    }
}
