// Runtime settlement plan. Native campaign objects remain authoritative until execution.
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Domain
{
    internal sealed class SettlementResolutionResult
    {
        internal SettlementResolutionResult(SettlementElectionResult election, Clan ruler, Clan recommended,
            Clan recipient, int overrideCost, IReadOnlyList<DecisionOutcome> outcomes, DecisionOutcome chosen,
            IReadOnlyDictionary<Clan, float> scores, IReadOnlyDictionary<Clan, int> costs, IReadOnlyList<(Hero Voter, Hero Candidate, int Delta)> relations)
        {
            Election = election;
            Ruler = ruler;
            Recommended = recommended;
            Recipient = recipient;
            OverrideCost = overrideCost;
            Outcomes = outcomes;
            Chosen = chosen;
            Scores = scores;
            Costs = costs;
            Relations = relations;
        }

        internal SettlementElectionResult Election { get; }
        internal Clan Ruler { get; }
        internal Clan Recommended { get; }
        internal Clan Recipient { get; }
        internal int OverrideCost { get; }
        internal IReadOnlyList<DecisionOutcome> Outcomes { get; }
        internal DecisionOutcome Chosen { get; }
        internal IReadOnlyDictionary<Clan, float> Scores { get; }
        internal IReadOnlyDictionary<Clan, int> Costs { get; }
        internal IReadOnlyList<(Hero Voter, Hero Candidate, int Delta)> Relations { get; }
    }
}
