// Political power snapshot reads native holdings, influence, liquid wealth and adult nobles during preparation.
using System;
using ModifiedPolitics.PoliticalBloc.Config;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedPolitics.ClanCooperation.Models
{
    internal sealed class ClanPoliticalPower
    {
        /// <summary>Retain the existing fixture and fief input contract.</summary>
        internal ClanPoliticalPower(double economy, double influence, int adults, int holdings)
        {
            Economy = economy;
            Influence = influence;
            Adults = adults;
            Holdings = holdings;
        }

        /// <summary>Carry raw wealth and the evaluated office contribution independently of settlement value.</summary>
        internal static ClanPoliticalPower FromInputs(double economy, double influence, int adults, int holdings,
            int gold, double office) => new ClanPoliticalPower(economy, influence, adults, holdings)
            {
                Wealth = Math.Max(0, gold),
                Office = office
            };

        internal double Economy { get; }
        internal double Influence { get; }
        internal int Adults { get; }
        internal int Holdings { get; }
        internal int Wealth { get; private set; }
        internal double Office { get; private set; }

        /// <summary>Keep liquid gold separate from land value and from every settlement projection.</summary>
        internal static ClanPoliticalPower Capture(Clan clan, double economy, double influence, int adults, int holdings) =>
            FromInputs(economy, influence, adults, holdings, clan.Gold, CalculateOfficePoliticalPower(clan));

        /// <summary>Diminishing returns apply before computing the kingdom share.</summary>
        internal double CalculateWealthPoliticalPower() => Math.Sqrt(Wealth);

        /// <summary>Office contributions are intentionally neutral until their independent model is approved.</summary>
        internal static double CalculateOfficePoliticalPower(Clan clan) => 0d;
    }

    internal sealed class ClanPoliticalPowerSnapshot
    {
        private readonly PowerWeights _weights = BlocConfiguration.Power;
        private readonly Dictionary<Clan, ClanPoliticalPower> _rows;
        private readonly double _totalEconomy;
        private readonly double _totalInfluence;
        private readonly double _totalAdults, _totalWealth;

        internal ClanPoliticalPowerSnapshot(Dictionary<Clan, ClanPoliticalPower> rows, double targetEconomy)
        {
            _rows = new Dictionary<Clan, ClanPoliticalPower>(rows);
            TargetEconomy = targetEconomy;
            _totalEconomy = _rows.Values.Sum(row => row.Economy);
            _totalInfluence = _rows.Values.Sum(row => row.Influence);
            _totalWealth = _rows.Values.Sum(row => row.CalculateWealthPoliticalPower());
            _totalAdults = _rows.Values.Sum(row => (double)row.Adults);
            TotalHoldings = _rows.Values.Sum(row => (double)row.Holdings);
        }


        internal double TargetEconomy { get; }
        private double TotalHoldings { get; }

        /// <summary>Uses only existing holdings. The pending grant is excluded from the application baseline.</summary>
        internal double CurrentFiefsPerAdult => _totalAdults > 0 ? TotalHoldings / _totalAdults : 0;
        internal ClanPoliticalPower GetInputs(Clan clan) => _rows[clan];

        /// <summary>Reads all current holdings without an election target or projected award.</summary>
        internal static ClanPoliticalPowerSnapshot CaptureCurrent(IEnumerable<Clan> clans,
            Func<Settlement, float> evaluateEconomy) =>
            CaptureCore(clans, null, 0, site => RequireFinite(evaluateEconomy(site)));

        /// <summary>Captures existing ownership with the decision target excluded from every clan.</summary>
        internal static ClanPoliticalPowerSnapshot Capture(IEnumerable<Clan> clans, Settlement target,
            double targetEconomy, Func<Settlement, float> evaluateEconomy) =>
            CaptureCore(clans, target, targetEconomy, site => evaluateEconomy(site));

        private static ClanPoliticalPowerSnapshot CaptureCore(IEnumerable<Clan> clans, Settlement target,
            double targetEconomy, Func<Settlement, double> evaluateEconomy)
        {
            int adultAge = Campaign.Current.Models.AgeModel.HeroComesOfAge;
            var rows = clans.ToDictionary(clan => clan, clan =>
            {
                var holdings = clan.Settlements.Where(site => site != target && site.OwnerClan == clan && (site.IsTown || site.IsCastle))
                    .GroupBy(site => site.StringId, StringComparer.Ordinal).Select(group => group.Single()).ToArray();
                return ClanPoliticalPower.Capture(clan, holdings.Sum(site => (double)evaluateEconomy(site)),
                    Math.Max(0, RequireFinite(clan.Influence)),
                    clan.AliveLords.Distinct().Count(hero => hero.Clan == clan && !hero.IsDead && RequireFinite(hero.Age) >= adultAge),
                    holdings.Length);
            });
            return new ClanPoliticalPowerSnapshot(rows, targetEconomy);
        }

        /// <summary>Returns the candidate's adult nobles per holding after this award.</summary>
        internal double ProjectedAdultsPerFief(Clan clan)
        {
            var row = _rows[clan];
            if (row.Holdings < 0) throw new InvalidOperationException("Political power requires non-negative holdings.");
            return RequireFinite(row.Adults / (double)(row.Holdings + 1));
        }

        /// <summary>Returns the kingdom-wide adult-per-fief baseline after the same single award.</summary>
        internal double KingdomProjectedAdultsPerFief()
        {
            double denominator = TotalHoldings + 1;
            double value = _totalAdults / denominator;
            if (denominator <= 0 || value <= 0 || double.IsNaN(value) || double.IsInfinity(value))
                throw new InvalidOperationException("Political power requires a positive projected adult-per-fief baseline.");
            return value;
        }

        internal static double RelativeCapacity(double candidate, double kingdom)
        {
            if (candidate < 0 || kingdom <= 0 || double.IsNaN(candidate) || double.IsInfinity(candidate) ||
                double.IsNaN(kingdom) || double.IsInfinity(kingdom)) throw new ArgumentException("Invalid projected capacity.");
            return candidate / kingdom;
        }

        /// <summary>Includes the pending grant exactly once in the kingdom-wide value baseline.</summary>
        internal double ProjectedEconomyPerAdult => _totalAdults > 0 ? (_totalEconomy + TargetEconomy) / _totalAdults : 0;

        /// <summary>Uses the same projected denominator for every clan in a hypothetical award.</summary>
        internal double Share(Clan clan, Clan recipient = null)
        {
            var parts = Contributions(clan, recipient);
            return parts.Economy + parts.Influence + parts.Adults + parts.Wealth;
        }

        /// <summary>Expose the exact weighted shares before the active dimensions are normalized.</summary>
        internal (double Economy, double Influence, double Adults, double Wealth) Contributions(Clan clan, Clan recipient = null)
        {
            var row = _rows[clan];
            double added = recipient == null ? 0 : TargetEconomy;
            return (WeightedShare(row.Economy + (clan == recipient ? added : 0), _totalEconomy + added, _weights.Economy),
                WeightedShare(row.Influence, _totalInfluence, _weights.Influence),
                WeightedShare(row.Adults, _totalAdults, _weights.Adults),
                WeightedShare(row.CalculateWealthPoliticalPower(), _totalWealth, _weights.Wealth));
        }

        /// <summary>Counts only active dimensions toward the kingdom-wide mean.</summary>
        internal double Mean(bool projected) => _rows.Count == 0 ? 0 :
            ((_totalEconomy + (projected ? TargetEconomy : 0) > 0 ? _weights.Economy : 0)
                + (_totalInfluence > 0 ? _weights.Influence : 0) + (_totalAdults > 0 ? _weights.Adults : 0)
                + (_totalWealth > 0 ? _weights.Wealth : 0)) / (double)_rows.Count;

        /// <summary>Returns a continuous index relative to the mean in the same scenario.</summary>
        internal double Relative(Clan clan, Clan recipient = null)
        {
            double mean = Mean(recipient != null);
            return mean > 0 ? Share(clan, recipient) / mean : 0;
        }

        private static double WeightedShare(double amount, double total, double weight) =>
            total > 0 ? weight * amount / total : 0;

        private static double RequireFinite(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new InvalidOperationException("Political power requires finite native inputs.");
            return value;
        }

        private static double RequireFinite(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new InvalidOperationException("Political power requires finite calculated inputs.");
            return value;
        }
    }
}
