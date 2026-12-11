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
            RelationFactor = ClanCooperationModel.RelationFactor(relation);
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
            int oligarchic, int egalitarian, Func<Clan, CooperationThreat> threat, Func<int, int> quote)
        {
            if (double.IsNaN(influence) || double.IsInfinity(influence))
                throw new ArgumentOutOfRangeException(nameof(influence));
            Influence = Math.Max(0, influence);
            Generosity = Math.Max(-2, Math.Min(2, generosity));
            Calculating = Math.Max(-2, Math.Min(2, calculating));
            Authoritarian = authoritarian;
            Oligarchic = oligarchic;
            Egalitarian = egalitarian;
            Threat = threat;
            Quote = quote;
        }

        internal double Influence { get; }
        internal int Generosity { get; }
        internal int Calculating { get; }
        internal int Authoritarian { get; }
        internal int Oligarchic { get; }
        internal int Egalitarian { get; }
        internal double Personality => 1 + 0.1 * Generosity - 0.1 * Calculating;
        internal Func<Clan, CooperationThreat> Threat { get; }
        internal Func<int, int> Quote { get; }
    }

    internal sealed class SettlementCooperationVote
    {
        internal SettlementCooperationVote(ClanVote vote, Clan best, Clan mostThreatening, CooperationThreat threat,
            double maxThreat, int selfWeight, int priorCount, int priorWeight, double score,
            CooperationVoter voter, double limit, int nominalWeight, bool invalidQuote, string reason,
            IEnumerable<SettlementClaimQuoteAttempt> attempts)
        {
            Vote = vote;
            Best = best;
            MostThreatening = mostThreatening;
            Threat = threat;
            MaxThreat = maxThreat;
            SelfWeight = selfWeight;
            Competition = threat == null ? (double?)null : ClanCooperationModel.Competition(selfWeight, priorWeight);
            PriorCount = priorCount;
            PriorWeight = priorWeight;
            Score = score;
            Influence = voter.Influence;
            Generosity = voter.Generosity;
            Calculating = voter.Calculating;
            Authoritarian = voter.Authoritarian;
            Oligarchic = voter.Oligarchic;
            Egalitarian = voter.Egalitarian;
            Personality = voter.Personality;
            Limit = limit;
            NominalWeight = nominalWeight;
            InvalidQuote = invalidQuote;
            Reason = reason;
            QuoteAttempts = Array.AsReadOnly(attempts.ToArray());
        }

        internal ClanVote Vote { get; }
        internal Clan Best { get; }
        internal Clan MostThreatening { get; }
        internal CooperationThreat Threat { get; }
        internal double MaxThreat { get; }
        internal int SelfWeight { get; }
        internal double? Competition { get; }
        internal int PriorCount { get; }
        internal int PriorWeight { get; }
        internal double Score { get; }
        internal double Influence { get; }
        internal int Generosity { get; }
        internal int Calculating { get; }
        internal int Authoritarian { get; }
        internal int Oligarchic { get; }
        internal int Egalitarian { get; }
        internal double Personality { get; }
        internal double Limit { get; }
        internal int NominalWeight { get; }
        internal bool InvalidQuote { get; }
        internal string Reason { get; }
        internal IReadOnlyList<SettlementClaimQuoteAttempt> QuoteAttempts { get; }
    }
}
