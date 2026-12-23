// Royal political interest derives from the election power snapshot and native clan relationships.
using System;
using System.Linq;
using ModifiedPolitics.ClanCooperation.Models;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal static class RulerPoliticalInterestModel
    {
        internal static double SignedRelation(int relation) =>
            Math.Sign(relation) * SettlementOverrideCostModel.Smooth((Math.Abs((double)relation) - 20) / 80);

        internal static double LoyaltyTrait(bool authoritarian, bool oligarchic, bool egalitarian) =>
            (authoritarian ? 1 : 0) - (oligarchic ? 0.5 : 0) - (egalitarian ? 0.5 : 0);

        internal static double NobleWeight(double relative) => Math.Max(0, Math.Min(1, (relative - 1) / 1.5));

        internal static double Support(double value, double relative, double loyalty, double affinity, double opposition) =>
            0.5 * value * Math.Max(0, 1 - relative) *
            (0.35 + 0.45 * Math.Max(0, loyalty) + 0.2 * opposition) *
            (1 - 0.8 * affinity) * (1 - 0.8 * Math.Max(0, -loyalty));

        internal static double Concentration(double projected)
        {
            double difference = Math.Max(0, projected - 1);
            return 0.5 * difference / (1 + difference);
        }

        internal static double DirectThreat(double candidate, double ruler) =>
            ruler > 0 ? 0.8 * SettlementOverrideCostModel.Smooth(candidate / ruler - 0.5) : candidate > 0 ? 0.8 : 0;

        internal static double CapacityIndex(double adultsPerFief)
        {
            if (double.IsNaN(adultsPerFief) || double.IsInfinity(adultsPerFief) || adultsPerFief < 0)
                throw new ArgumentOutOfRangeException(nameof(adultsPerFief));
            return Math.Max(-1, Math.Min(1, adultsPerFief / 2 - 1));
        }

        internal static double CapacityAdjustment(double targetEconomy, double capacityIndex)
        {
            if (double.IsNaN(targetEconomy) || double.IsInfinity(targetEconomy) || targetEconomy < 0 ||
                double.IsNaN(capacityIndex) || double.IsInfinity(capacityIndex) || capacityIndex < -1 || capacityIndex > 1)
                throw new ArgumentException("Invalid royal capacity input.");
            return (capacityIndex > 0 ? 0.1 : 0.5) * targetEconomy * capacityIndex;
        }

        /// <summary>Compares ruler and recipient in the same hypothetical award and reads native ties to other nobles.</summary>
        internal static RulerPoliticalInterest Evaluate(SettlementElectionResult election, Clan ruler, Clan candidate,
            bool authoritarian, bool oligarchic, bool egalitarian, Func<Clan, Clan, int> relationship)
        {
            var power = election.Power;
            var inputs = power.GetInputs(candidate);
            double adultsPerFief = power.ProjectedAdultsPerFief(candidate);
            double capacityIndex = CapacityIndex(adultsPerFief);
            double current = power.Relative(candidate);
            double projected = power.Relative(candidate, candidate);
            double projectedRuler = power.Relative(ruler, candidate);
            if (candidate == ruler)
            {
                // A legal AI self-claim already priced land and adults at preparation.
                // Reuse the same score even if influence has changed since the vote.
                var claim = election.AiClaimEvaluations.Single(row => row.Clan == ruler);
                return new RulerPoliticalInterest(current, projected, projectedRuler, 0, 0, 0, 0, 0, 0,
                    claim.Willingness, inputs.Adults, inputs.Holdings, adultsPerFief, capacityIndex, 0);
            }

            double capacityAdjustment = CapacityAdjustment(power.TargetEconomy, capacityIndex);
            int relation = relationship(candidate, ruler);
            var leader = candidate.Leader;
            double loyalty = 0.75 * SignedRelation(relation) + 0.25 * LoyaltyTrait(
                leader.GetTraitLevel(DefaultTraits.Authoritarian) > 0, leader.GetTraitLevel(DefaultTraits.Oligarchic) > 0,
                leader.GetTraitLevel(DefaultTraits.Egalitarian) > 0);
            double affinity = 0;
            double opposition = 0;
            foreach (var noble in election.EligibleVoters)
            {
                if (noble == ruler || noble == candidate)
                    continue;
                double weight = NobleWeight(power.Relative(noble));
                if (weight == 0)
                    continue;
                double tie = weight * SignedRelation(relationship(candidate, noble));
                affinity = Math.Max(affinity, tie);
                opposition = Math.Max(opposition, -tie);
            }

            double support = Support(power.TargetEconomy, current, loyalty, affinity, opposition) *
                (oligarchic ? 0.9 : 1) * (egalitarian ? 1.2 : 1);
            double threat = power.TargetEconomy * (Concentration(projected) +
                DirectThreat(power.Share(candidate, candidate), power.Share(ruler, candidate))) *
                ClanCooperationModel.RelationFactor(relation) *
                (authoritarian ? 1.3 : 1) * (oligarchic ? 0.8 : 1) * (egalitarian ? 1.1 : 1);
            return new RulerPoliticalInterest(current, projected, projectedRuler, relation, loyalty, affinity, opposition,
                support, threat, support - threat + capacityAdjustment, inputs.Adults, inputs.Holdings,
                adultsPerFief, capacityIndex, capacityAdjustment);
        }
    }
}
