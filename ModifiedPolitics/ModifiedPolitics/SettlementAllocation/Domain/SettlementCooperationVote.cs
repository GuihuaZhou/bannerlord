// Vote diagnostics capture the state immediately before the voter commits; native clans own all resources.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.ClanCooperation.Models;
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
            Func<Clan, double> capacityAdjustment, double claimWillingness = 0)
        {
            if (double.IsNaN(influence) || double.IsInfinity(influence))
                throw new ArgumentOutOfRangeException(nameof(influence));
            Influence = Math.Max(0, influence);
            if (double.IsNaN(claimWillingness) || double.IsInfinity(claimWillingness) || claimWillingness < 0) throw new ArgumentOutOfRangeException(nameof(claimWillingness));
            ClaimWillingness = claimWillingness;
            Generosity = Math.Max(-2, Math.Min(2, generosity));
            Calculating = Math.Max(-2, Math.Min(2, calculating));
            Authoritarian = authoritarian;
            Oligarchic = oligarchic;
            Egalitarian = egalitarian;
            Threat = threat;
            Quote = quote;
            CapacityAdjustment = capacityAdjustment;
        }

        internal double ClaimWillingness { get; }
        internal double Influence { get; }
        internal int Generosity { get; }
        internal int Calculating { get; }
        internal int Authoritarian { get; }
        internal int Oligarchic { get; }
        internal int Egalitarian { get; }
        internal double Personality => 1 + 0.1 * Generosity - 0.1 * Calculating;
        internal Func<Clan, CooperationThreat> Threat { get; }
        internal Func<int, int> Quote { get; }
        internal Func<Clan, double> CapacityAdjustment { get; }
    }

    // One frozen decision observation per voter per round, never a persistent ballot ledger.
    internal sealed class SettlementCooperationVote
    {
        internal SettlementCooperationVote(int round, int order, ClanVote oldVote, ClanVote vote, ClanVote best,
            double oldUtility, double bestUtility, double benefit, double competition, double subjective,
            double limit, string reason, double influence, double maxThreat, string quotes,
            double politicalBenefit = 0, double capacityAdjustment = 0)
        {
            Round = round; Order = order; OldVote = oldVote; Vote = vote; Best = best;
            OldUtility = oldUtility; BestUtility = bestUtility; Benefit = benefit;
            Competition = competition; Subjective = subjective; Limit = limit; Reason = reason;
            Influence = influence; MaxThreat = maxThreat; Quotes = quotes;
            PoliticalBenefit = politicalBenefit; CapacityAdjustment = capacityAdjustment;
        }
        internal int Round { get; }
        internal int Order { get; }
        internal ClanVote OldVote { get; }
        internal ClanVote Vote { get; }
        internal ClanVote Best { get; }
        internal double OldUtility { get; }
        internal double BestUtility { get; }
        internal double Benefit { get; }
        internal double Competition { get; }
        internal double Subjective { get; }
        internal double Limit { get; }
        internal string Reason { get; }
        internal double Influence { get; }
        internal double MaxThreat { get; }
        internal string Quotes { get; }
        internal double PoliticalBenefit { get; }
        internal double CapacityAdjustment { get; }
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
        internal SettlementCooperationResult(IEnumerable<ClanVote> votes, IEnumerable<SettlementCooperationVote> decisions,
            IEnumerable<SettlementCooperationRound> rounds, string reason)
        {
            Votes = Array.AsReadOnly(votes.ToArray()); Decisions = Array.AsReadOnly(decisions.ToArray());
            Rounds = Array.AsReadOnly(rounds.ToArray()); Reason = reason;
        }
        internal IReadOnlyList<ClanVote> Votes { get; }
        internal IReadOnlyList<SettlementCooperationVote> Decisions { get; }
        internal IReadOnlyList<SettlementCooperationRound> Rounds { get; }
        internal string Reason { get; }
    }
}
