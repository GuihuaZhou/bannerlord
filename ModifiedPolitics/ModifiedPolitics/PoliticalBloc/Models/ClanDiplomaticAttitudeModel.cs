// One independent diplomatic assessment per foreign kingdom, without modifying native war decisions.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Coordinators;
using TaleWorlds.CampaignSystem;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Config;
using static ModifiedPolitics.PoliticalBloc.Models.PoliticalInputs;

namespace ModifiedPolitics.PoliticalBloc.Models
{
    internal sealed class DiplomaticContext
    {
        internal double DomesticStrength, ForeignStrength, DomesticValue, ForeignValue, Tribute;
        internal bool Allied, Trading;
    }

    public enum DiplomaticStance { Neutral, War, Peace }

    public readonly struct DiplomaticAttitudeResult
    {
        public DiplomaticStance Stance { get; }
        public double Intensity { get; }
        internal double RawScore { get; }
        internal DiplomaticAttitudeResult(DiplomaticStance stance, double intensity, double raw)
        {
            Stance = stance;
            Intensity = intensity;
            RawScore = raw;
        }
    }

    public static class ClanDiplomaticAttitudeModel
    {
        /// <summary>Read one clan's foreign positions. Weekly decisions share their existing observation instead.</summary>
        public static IReadOnlyDictionary<Kingdom, DiplomaticAttitudeResult> EvaluateAll(Clan clan)
        {
            var home = clan?.Kingdom;
            if (!PoliticalBlocEligibilityModel.Valid(clan, home) || clan.Leader?.IsAlive != true)
                throw new ArgumentException("A living noble clan in an active kingdom is required.", nameof(clan));
            var observation = PoliticalBlocAiCoordinator.Observe(home, BlocConfiguration.Current, null).Clans[clan.StringId];
            return Kingdom.All.Where(k => observation.Attitudes.ContainsKey(k.StringId))
                .ToDictionary(k => k, k => observation.Attitudes[k.StringId]);
        }

        /// <summary>Evaluate a surviving foreign kingdom, without treating an invalid target as neutral.</summary>
        public static DiplomaticAttitudeResult Evaluate(Clan clan, Kingdom target) => EvaluateAll(clan)[target];

        /// <summary>The endpoints of the neutral interval are inclusive. Each side spans the full intensity range.</summary>
        internal static DiplomaticAttitudeResult Classify(double raw, BlocScoring s)
        {
            if (raw > s.NeutralMaximum)
                return new DiplomaticAttitudeResult(DiplomaticStance.War,
                    100 * (raw - s.NeutralMaximum) / (100 - s.NeutralMaximum), raw);
            if (raw < s.NeutralMinimum)
                return new DiplomaticAttitudeResult(DiplomaticStance.Peace,
                    100 * (s.NeutralMinimum - raw) / (100 + s.NeutralMinimum), raw);
            return new DiplomaticAttitudeResult(DiplomaticStance.Neutral, 0, raw);
        }

        /// <summary>Positive tribute means the home kingdom pays. Alliances replace trade modifiers.</summary>
        internal static DiplomaticAttitudeResult Evaluate(ClanObservation c, DiplomaticContext d, double exposed, BlocConfiguration rules)
            => Classify(Assess(c, d, exposed, rules).Score, rules.Scores);

        /// <summary>Keep signed contributions and the capped result together without repeating a native lookup.</summary>
        internal static (double Safety, double Opportunity, double Balance, double Treaty, double Tribute,
            double Culture, double Valor, double Mercy, double Score) Assess(
            ClanObservation c, DiplomaticContext d, double exposed, BlocConfiguration rules)
        {
            var s = rules.Scores;
            double home = d.DomesticStrength, foreign = d.ForeignStrength;
            double ratio = home > 0 ? foreign / home : foreign > 0 ? double.PositiveInfinity : 1;
            double safety = -s.Exposure * exposed * s.BorderStrength.At(ratio);
            double opportunity = s.Expansion * c.FiefDemand * Ratio(d.ForeignValue, d.DomesticValue + d.ForeignValue);
            double balance = s.Military * Ratio(home - foreign, home + foreign) * (1 + s.Calculation * c.Calculating);
            double treaty = d.Allied ? s.Alliance : d.Trading ? s.Trade : 0;
            double tribute = d.Tribute > 0 ? s.Pay.At(d.Tribute) : d.Tribute < 0 ? s.Receive.At(-d.Tribute) : 0;
            double culture = s.WarCulture * Level(rules, c, "WarPropensity");
            double valor = s.Bravery * c.Valor;
            double mercy = s.Mercy * c.Mercy;
            double attitude = safety + opportunity + balance + treaty + tribute + culture + valor + mercy;
            return (safety, opportunity, balance, treaty, tribute, culture, valor, mercy,
                Math.Max(-100, Math.Min(100, attitude)));
        }

        /// <summary>Neutral targets never suppress consensus. A disagreement excludes consensus for this pair only.</summary>
        internal static (double Score, double Strength, int Conflicts, int Matches, int Neutral) Compare(
            ClanObservation a, ClanObservation b, BlocScoring s, bool admission)
        {
            double opposed = 0, aligned = 0;
            int conflicts = 0, matches = 0, neutral = 0;
            foreach (var pair in a.Attitudes)
            {
                if (!b.Attitudes.TryGetValue(pair.Key, out var other)) continue;
                var own = pair.Value;
                if (own.Stance == DiplomaticStance.Neutral || other.Stance == DiplomaticStance.Neutral)
                {
                    neutral++;
                    continue;
                }
                // Squaring the geometric mean leaves the product, so only the final root is needed.
                double product = own.Intensity * other.Intensity;
                if (own.Stance != other.Stance) { opposed += product; conflicts++; }
                else { aligned += product; matches++; }
            }
            double strength = Math.Sqrt(conflicts > 0 ? opposed : aligned);
            double cost = (admission ? s.AdmitDiplomacy : s.JoinDiplomacy).At(strength);
            return (conflicts > 0 ? -cost : matches > 0 ? cost * s.ConsensusMultiplier : 0,
                strength, conflicts, matches, neutral);
        }
    }
}
