// One independent diplomatic assessment per foreign kingdom, without modifying native war decisions.
using System;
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

    internal static class ClanDiplomaticAttitudeModel
    {
        /// <summary>Positive tribute means the home kingdom pays. Alliances replace trade modifiers.</summary>
        internal static double Evaluate(ClanObservation c, DiplomaticContext d, double exposed, BlocConfiguration rules)
            => Assess(c, d, exposed, rules).Score;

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

        /// <summary>Only shared foreign targets contribute. The less committed party bounds each signal.</summary>
        internal static double Agreement(ClanObservation a, ClanObservation b)
        {
            double sum = 0, weights = 0;
            foreach (var pair in a.Attitudes)
            {
                if (!b.Attitudes.TryGetValue(pair.Key, out double other)) continue;
                double w = Math.Min(Math.Abs(pair.Value), Math.Abs(other));
                sum += Math.Sign(pair.Value * other) * w * w;
                weights += w;
            }
            return Ratio(sum, weights);
        }
    }
}
