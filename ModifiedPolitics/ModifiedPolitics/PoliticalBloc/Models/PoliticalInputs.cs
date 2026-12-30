// Per-realm political factors. Only the coordinator reads native objects; no model owns persistent state.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Config;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.SettlementAllocation.Models;

namespace ModifiedPolitics.PoliticalBloc.Models
{
    internal static class PoliticalInputs
    {
        /// <summary>Absent denominators supply no relative advantage.</summary>
        internal static double Ratio(double amount, double total) => total > 0 ? amount / total : 0;

        /// <summary>Measure ordinal distance from the neutral culture profile.</summary>
        internal static int Level(BlocConfiguration rules, ClanObservation clan, string key) =>
            (int)rules.Culture(clan.Culture, key) - (int)CulturalLevel.Neutral;

        /// <summary>Current holdings only, without the extra award used during a settlement election.</summary>
        internal static void Prepare(RealmObservation realm)
        {
            var clans = realm.Clans.Values;
            double adults = clans.Sum(c => (double)c.Adults);
            double holdings = clans.Sum(c => (double)c.Holdings);
            double value = Ratio(clans.Sum(c => c.Economy), adults);
            realm.AverageAdults = Ratio(adults, clans.Count);
            foreach (var c in clans)
            {
                c.RelativePower = c.Power * clans.Count / 100;
                double ratio = Ratio(c.Adults * holdings, c.Holdings * adults);
                var saturation = SettlementInterestModel.CalculateSaturation(ratio, value, c.Adults, c.Economy);
                c.CountDemand = saturation.Count;
                c.ValueDemand = saturation.Value;
                c.FiefDemand = c.Holdings == 0 ? 1 : .5 + saturation.Adjustment / 40;
            }
        }

        /// <summary>Ambition belongs to the clan and follows its current leader.</summary>
        internal static double Ambition(ClanObservation c, BlocScoring s) => AmbitionInputs(c, s).Score;

        /// <summary>Keep trait and age adjustments visible even if the result hits its cap.</summary>
        internal static (double Calculation, double Valor, double Age, double Score) AmbitionInputs(ClanObservation c, BlocScoring s)
        {
            double calculation = s.Calculating * c.Calculating;
            double valor = s.Valor * c.Valor;
            double age = s.Age.At(c.Age);
            double score = s.BaseAmbition + calculation + valor + age + SkillAmbition(c);
            return (calculation, valor, age, Math.Max(0, Math.Min(100, score)));
        }

        /// <summary>Skill effects on ambition are reserved independently of leadership quality.</summary>
        private static double SkillAmbition(ClanObservation c) => 0;

        /// <summary>Combine native political traits and culture once, without a second ideology bonus.</summary>
        internal static double Authority(ClanObservation c, BlocConfiguration rules) => AuthorityInputs(c, rules).Score;

        /// <summary>Use the same political and cultural components for decisions and diagnostic output.</summary>
        internal static (double Authority, double Oligarchy, double Equality, double Culture, double Score)
            AuthorityInputs(ClanObservation c, BlocConfiguration rules)
        {
            var s = rules.Scores;
            double authority = s.Authoritarian * c.Authoritarian, oligarchy = s.Oligarchic * c.Oligarchic;
            double equality = s.Egalitarian * c.Egalitarian, culture = s.Centralization * Level(rules, c, "Centralization");
            return (authority, oligarchy, equality, culture,
                Math.Max(-100, Math.Min(100, authority + oligarchy + equality + culture)));
        }

        /// <summary>Convert the authority gap to one agreement score.</summary>
        internal static double Alignment(ClanObservation a, ClanObservation b, BlocConfiguration rules) =>
            rules.Scores.Ideology.At(Math.Abs(Authority(a, rules) - Authority(b, rules)));

        /// <summary>Directional preference belongs to the evaluator. Unknown identities do not match each other.</summary>
        internal static double Culture(ClanObservation a, ClanObservation b, BlocConfiguration rules, bool admission = false)
        {
            if (string.IsNullOrEmpty(a.Culture) || string.IsNullOrEmpty(b.Culture)) return 0;
            var s = rules.Scores;
            bool same = a.Culture == b.Culture;
            var curve = admission ? (same ? s.AdmitSame : s.AdmitForeign) : (same ? s.JoinSame : s.JoinForeign);
            return curve.At(Level(rules, a, "CulturalExclusivity"));
        }

        /// <summary>Only parent links through a verified common ancestor contribute.</summary>
        internal static double Kinship(ClanObservation a, ClanObservation b, BlocContext c)
        {
            int? distance = c.Realm.LineageDistance?.Invoke(a.Id, b.Id);
            if (!distance.HasValue || distance.Value < 1) return 0;
            var s = c.Rules.Scores;
            double strength = s.Distance.At(distance.Value) * (1 + s.KinshipStep * Level(c.Rules, a, "Kinship") / 100);
            return Math.Min(100, Math.Max(0, strength + Marriage(a, b)));
        }

        /// <summary>Marriage has no political effect in this phase.</summary>
        private static double Marriage(ClanObservation a, ClanObservation b) => 0;
    }

    internal static class BlocExpansionModel
    {
        /// <summary>The independent pool includes every clan without a bloc.</summary>
        internal static double IndependentFraction(double power, double independentPower) =>
            PoliticalInputs.Ratio(power, independentPower);

        /// <summary>Return the soft threshold used by this leader, including ambition.</summary>
        internal static double Threshold(BlocContext c) => c.Rules.SoftThreshold +
            c.Rules.Scores.ThresholdShift * (PoliticalInputs.Ambition(c.Leader, c.Rules.Scores) - 50);

        /// <summary>Rescale both sides of the reference curve. There is no hard power veto.</summary>
        internal static double Evaluate(BlocContext c)
        {
            var s = c.Rules.Scores;
            double threshold = Threshold(c);
            double p = c.ProjectedFraction;
            return s.ExpansionFactor.At(p < threshold ? p * .6 / threshold : .6 + (p - threshold) * .4 / (1 - threshold));
        }
    }

    internal static class BlocLeadershipThreatModel
    {
        /// <summary>Only the applicant's ambition and relative standing affect the leader's resistance.</summary>
        internal static double Evaluate(BlocContext c) =>
            PoliticalInputs.Ratio(c.Applicant.Power, c.Applicant.Power + c.Leader.Power) *
            PoliticalInputs.Ambition(c.Applicant, c.Rules.Scores);
    }

    internal static class BlocResourceCompetitionModel
    {
        /// <summary>No resource competition before the dedicated land and office model.</summary>
        internal static double CalculateAdmissionAdjustment(BlocContext context) => 0d;
    }

    internal static class BlocExpulsionDecisionModel
    {
        /// <summary>Reserved for an explicit expulsion decision, outside the voluntary exit path.</summary>
        internal static bool ShouldExpel(BlocContext context) => false;
    }

    internal static class BlocSuccessionModel
    {
        /// <summary>Ordinary organizations dissolve when the leading clan disappears.</summary>
        internal static string Successor(string formerLeader, IReadOnlyList<string> remaining) => null;
    }
}
