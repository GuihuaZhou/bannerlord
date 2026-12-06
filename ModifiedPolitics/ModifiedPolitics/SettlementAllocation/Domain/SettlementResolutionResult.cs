// Runtime settlement plan. Native campaign objects remain authoritative until execution.
using System;
using System.Linq;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Domain
{
    internal sealed class SettlementResolutionResult
    {
        internal SettlementResolutionResult(SettlementElectionResult election, Clan ruler, Clan recommended,
            Clan recipient, int overrideCost, IReadOnlyList<DecisionOutcome> outcomes, DecisionOutcome chosen,
            SettlementRulingEvaluation[] evaluations, SettlementRulingEvaluation selected, long investment, string kind, IReadOnlyDictionary<Clan, int> costs,
            IReadOnlyDictionary<Clan, (int Amount, int? BaseCost, string Reason)> ordinaryCharges, IReadOnlyList<SettlementRelationChange> relations)
        {
            Election = election;
            Ruler = ruler;
            Recommended = recommended;
            Recipient = recipient;
            OverrideCost = overrideCost;
            Outcomes = outcomes;
            Chosen = chosen;
            Evaluations = Array.AsReadOnly(evaluations.ToArray());
            Selected = selected;
            Investment = investment;
            Kind = kind;
            Costs = costs;
            OrdinaryCharges = ordinaryCharges;
            Relations = relations;
        }

        internal SettlementElectionResult Election { get; }
        internal Clan Ruler { get; }
        internal Clan Recommended { get; }
        internal Clan Recipient { get; }
        internal int OverrideCost { get; }
        internal IReadOnlyList<DecisionOutcome> Outcomes { get; }
        internal DecisionOutcome Chosen { get; }
        internal IReadOnlyList<SettlementRulingEvaluation> Evaluations { get; }
        internal SettlementRulingEvaluation Selected { get; }
        internal long Investment { get; }
        internal string Kind { get; }
        internal IReadOnlyDictionary<Clan, int> Costs { get; }
        internal IReadOnlyDictionary<Clan, (int Amount, int? BaseCost, string Reason)> OrdinaryCharges { get; }
        internal IReadOnlyList<SettlementRelationChange> Relations { get; }
    }
}
