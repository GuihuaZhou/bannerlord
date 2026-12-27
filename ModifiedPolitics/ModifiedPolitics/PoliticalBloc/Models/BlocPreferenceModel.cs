// Weekly AI scoring. The engine owns ordering and vetoes, the service alone can change membership.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Domain;
using static ModifiedPolitics.PoliticalBloc.Models.PoliticalInputs;

namespace ModifiedPolitics.PoliticalBloc.Models
{
    internal static class BlocPreferenceModel
    {
        /// <summary>Independence wins ties. No prospective targets are visible at this stage.</summary>
        internal static BlocDecisionResult Intent(IntentContext c)
        {
            var a = c.Clan;
            var s = c.Rules.Scores;
            double ambition = Ambition(a, s);
            double standing = s.Position.At(a.RelativePower);
            double satisfaction = standing - ambition;
            int autonomy = Level(c.Rules, a, "NobleAutonomy");
            double weakness = s.Weakness * Math.Max(0, 1 - a.RelativePower);
            double satisfactionPoints = s.Satisfaction * satisfaction;
            double land = s.Land * a.FiefDemand;
            double seekAutonomy = s.Autonomy * autonomy;
            double seek = s.SeekBase + weakness + satisfactionPoints + land + seekAutonomy;
            double foundAmbition = s.FoundAmbition * ambition;
            double foundPosition = s.FoundPosition * standing;
            double foundAutonomy = s.FoundAutonomy * autonomy;
            double found = foundAmbition + foundPosition + foundAutonomy;
            var factors = new Dictionary<string, double>
            {
                ["Standing"] = standing, ["Ambition"] = ambition, ["Satisfaction"] = satisfaction,
                ["SeekBase"] = s.SeekBase, ["Weakness"] = weakness, ["SatisfactionPoints"] = satisfactionPoints,
                ["LandPoints"] = land, ["SeekAutonomy"] = seekAutonomy,
                ["Land"] = a.FiefDemand, ["Independent"] = s.Independence, ["SeekMembership"] = seek
            };
            if (c.CanFound)
            {
                factors.Add("FoundBloc", found);
                factors.Add("FoundAmbition", foundAmbition);
                factors.Add("FoundPosition", foundPosition);
                factors.Add("FoundAutonomy", foundAutonomy);
            }
            var choice = seek > s.Independence ? Intention.SeekMembership : Intention.Independent;
            if (c.CanFound && found > s.Independence && found >= seek) choice = Intention.FoundBloc;
            return new BlocDecisionResult(Assessment.Willing, choice.ToString(), factors[choice.ToString()], choice, factors);
        }

        private static double Resistance(BlocContext c) => c.Rules.Scores.Resistance *
            Math.Min(0, Math.Min(c.Relation.Leader.Value, c.Relation.Overall.Value));

        /// <summary>Only score contributions are summed. Diagnostic inputs are attached afterwards.</summary>
        private static BlocDecisionResult Evaluate(Dictionary<string, double> factors, double threshold)
        {
            double score = factors.Values.Sum();
            var state = score >= threshold ? Assessment.Willing : Assessment.Declined;
            factors.Add("Threshold", threshold);
            return new BlocDecisionResult(state, state.ToString(), score, factors: factors);
        }

        /// <summary>Expose both sources of protection and the leader skill composite before scaling.</summary>
        internal static (double Bloc, double Leader, double Ability) Protection(BlocContext c)
        {
            var a = c.Applicant;
            var leader = c.Leader;
            var s = c.Rules.Scores;
            double power = c.Target.Members.Sum(id => c.Realm.Clans[id].Power);
            return (s.BlocPower * Ratio(power, power + a.Power),
                s.LeaderPower * Ratio(leader.Power, leader.Power + a.Power),
                s.Leadership * leader.Leadership + s.Charm * leader.Charm +
                    s.Tactics * leader.Tactics + s.Steward * leader.Steward);
        }

        /// <summary>Use identical priorities for a prospective founder and an already established bloc.</summary>
        internal static BlocDecisionResult Join(BlocContext c)
        {
            var a = c.Applicant;
            var s = c.Rules.Scores;
            var protection = Protection(c);
            double Weighted(Func<ClanObservation, double> score) =>
                BlocMemberWeightModel.Aggregate(c, member => score(member)).Value;
            return Evaluate(new Dictionary<string, double>
            {
                ["Protection"] = protection.Bloc + protection.Leader,
                ["Leadership"] = s.LeaderAbility * Math.Min(1, protection.Ability / s.FullSkill),
                ["Resistance"] = Resistance(c),
                ["RoyalBonus"] = c.Royal ? s.RoyalBonus : 0,
                ["Kinship"] = s.JoinKinship * Weighted(m => Kinship(a, m, c)),
                ["Ideology"] = Weighted(m => Alignment(a, m, c.Rules)),
                ["Enemies"] = Weighted(m => CommonEnemies(a, m, c)),
                ["Diplomacy"] = s.JoinDiplomacy * Weighted(m => ClanDiplomaticAttitudeModel.Agreement(a, m)),
                ["Culture"] = Weighted(m => Culture(a, m, c.Rules))
            }, s.JoinMinimum);
        }

        /// <summary>The current leader evaluates the live independent pool and projected share on each confirmation.</summary>
        internal static BlocDecisionResult Admit(BlocContext c, string voter)
        {
            if (voter != c.Target.Leader) return BlocDecisionResult.Block("Ineligible");
            var a = c.Applicant;
            var leader = c.Leader;
            var s = c.Rules.Scores;
            double expansion = BlocExpansionModel.Evaluate(c);
            var factors = new Dictionary<string, double>
            {
                ["Kinship"] = s.AdmitKinship * Kinship(leader, a, c),
                ["Power"] = s.IndependentShare * Math.Sqrt(c.IndependentFraction) * expansion,
                ["Adults"] = s.Adults * Ratio(a.Adults, a.Adults + c.Realm.AverageAdults),
                ["Ideology"] = Math.Min(0, s.Conflict * Alignment(a, leader, c.Rules)),
                ["Culture"] = Culture(leader, a, c.Rules),
                ["Enemies"] = s.AdmitEnemies / s.Enemies.Maximum * CommonEnemies(a, leader, c),
                ["Diplomacy"] = s.AdmitDiplomacy * ClanDiplomaticAttitudeModel.Agreement(a, leader),
                ["Resistance"] = Resistance(c),
                ["Threat"] = -s.Threat * BlocLeadershipThreatModel.Evaluate(c),
                ["Competition"] = BlocResourceCompetitionModel.CalculateAdmissionAdjustment(c)
            };
            var result = Evaluate(factors, s.AdmitMinimum);
            factors.Add("IndependentShare", c.IndependentFraction);
            factors.Add("Expansion", expansion);
            return result;
        }
    }
}
