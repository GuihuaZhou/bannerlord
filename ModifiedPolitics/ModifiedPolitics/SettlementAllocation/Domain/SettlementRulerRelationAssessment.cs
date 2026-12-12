// Immutable political opportunity-cost evidence, never an influence charge or persisted relationship ledger.
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.SettlementAllocation.Domain
{
    internal sealed class SettlementRulerRelationDetail
    {
        internal SettlementRulerRelationDetail(Clan clan, int before, double weight, int ordinary, int royal, int grant,
            int baselineDelta, int candidateDelta)
        {
            Clan = clan; Before = before; Weight = weight; Ordinary = ordinary; Royal = royal; Grant = grant;
            BaselineDelta = baselineDelta; CandidateDelta = candidateDelta;
        }
        internal Clan Clan { get; }
        internal int Before { get; }
        internal double Weight { get; }
        internal int Ordinary { get; }
        internal int Royal { get; }
        internal int Grant { get; }
        internal int BaselineDelta { get; }
        internal int CandidateDelta { get; }
        internal double WeightedLoss => Weight * (BaselineDelta - CandidateDelta);
    }

    internal sealed class SettlementRulerRelationAssessment
    {
        internal SettlementRulerRelationAssessment(IEnumerable<SettlementRulerRelationDetail> details, double cost)
        { Details = Array.AsReadOnly(details.ToArray()); Cost = cost; }
        internal IReadOnlyList<SettlementRulerRelationDetail> Details { get; }
        internal double Cost { get; }
    }
}
