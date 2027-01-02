// Read-only allocation preferences. Power, eligibility and effective promises come
// from one formal evaluation. No candidate selection, payment, vote or influence writes.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using ModifiedPolitics.ClanCooperation.Models;
using ModifiedPolitics.PoliticalStances.Domain;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using ModifiedPolitics.SettlementAllocation.Persistence;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal static class SettlementStanceModel
    {
        // Until calibrated, use the sign of net benefit without a dead band.
        private const double OpposeBelow = 0, SupportAbove = 0;

        /// <summary>Read only accepted, outstanding promises. Several contracts can share one ballot.
        /// Do not expose another clan's promises or estimate any uncommitted votes.</summary>
        internal static (int Received, Dictionary<string, int> Costs) Commitments(
            IEnumerable<XElement> support, string owner)
        {
            var costs = new Dictionary<string, int>();
            int received = 0;
            foreach (var ballot in support.Where(s => s.Attribute("met") == null &&
                NegotiationJournal.State(s.Parent) == Domain.AgreementState.Accepted)
                .GroupBy(s => (Meeting: (string)s.Attribute("meeting"), Voter: (string)s.Attribute("voter"),
                    Candidate: (string)s.Attribute("candidate"))))
            {
                if (ballot.Key.Candidate == owner) received += ballot.Max(s => (int)s.Attribute("weight"));
                if (ballot.Key.Voter != owner) continue;
                costs.TryGetValue(ballot.Key.Candidate, out int prior);
                costs[ballot.Key.Candidate] = prior + ballot.Max(s => (int)s.Attribute("cost"));
            }
            return (received, costs);
        }

        /// <summary>Use existing self-interest and rival threat/saturation scales. Measure the standing
        /// gain against zero promised support at the same reference total. Only a binding ballot
        /// costs influence here. Feasibility and actual vote tiers remain with the meeting.</summary>
        internal static Func<Clan, StanceTrace, IEnumerable<StanceOption<Clan>>> Capture(SettlementClaimantDecision decision,
            Clan[] candidates, ClanPoliticalPowerSnapshot power, XElement[] support)
        {
            var inputs = SettlementCooperationModel.Capture(decision, candidates, power);
            return (owner, trace) =>
            {
                var voter = inputs(owner);
                var pledge = Commitments(support, owner.StringId);
                var threats = candidates.Where(c => c != owner).ToDictionary(c => c, c => voter.Threat(c));
                double maximum = threats.Values.Select(t => t.Value).DefaultIfEmpty().Max();
                trace?.Factors(voter.Influence, maximum, OpposeBelow, SupportAbove);
                return candidates.Select(target =>
                {
                    if (target == owner)
                    {
                        double willingness = SettlementInterestModel.CalculateClaimWillingness(owner, decision, power);
                        return Self(owner, willingness, voter.Influence, pledge.Received, trace);
                    }
                    pledge.Costs.TryGetValue(target.StringId, out int price);
                    return Rival(target, maximum, threats[target], voter.Saturation(target), price, voter.Influence, trace);
                });
            };
        }

        /// <summary>Measure promised standing relative to no commitment at the same reference total.</summary>
        internal static StanceOption<Clan> Self(Clan owner, double willingness, double influence, int votes, StanceTrace trace)
        {
            var self = SettlementInterestModel.EvaluateSelf(willingness, influence, votes, votes);
            double basis = self.Score - self.Standing;
            double gain = self.Standing - SettlementInterestModel.EvaluateSelf(willingness, influence, 0, votes).Standing;
            var option = new StanceOption<Clan>(owner, basis + gain, OpposeBelow, SupportAbove);
            trace?.Self(willingness, votes, basis, gain, option);
            return option;
        }

        /// <summary>One influence unit is the minimum denominator for a finite estimate after depletion.
        /// The agreement service still checks actual affordability before casting a ballot.</summary>
        internal static StanceOption<Clan> Rival(Clan target, double maximum, Domain.CooperationThreat threat,
            SettlementFiefSaturation saturation, int price, double influence, StanceTrace trace)
        {
            double cost = SettlementInterestModel.InfluenceCost(price, Math.Max(1, influence));
            double benefit = maximum - threat.Value;
            double score = benefit + saturation.Adjustment - cost;
            var option = new StanceOption<Clan>(target, score, OpposeBelow, SupportAbove);
            trace?.Rival(threat, benefit, saturation, price, cost, option);
            return option;
        }
    }
}
