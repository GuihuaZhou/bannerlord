// Political power snapshot reads native holdings, influence, and adult nobles during preparation.
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedPolitics.ClanCooperation.Models
{
    internal sealed class ClanPoliticalPower
    {
        internal ClanPoliticalPower(double economy, double influence, int adults)
        {
            Economy = economy;
            Influence = influence;
            Adults = adults;
        }

        internal double Economy { get; }
        internal double Influence { get; }
        internal int Adults { get; }
    }

    internal sealed class ClanPoliticalPowerSnapshot
    {
        private const double EconomyWeight = 60;
        private const double InfluenceWeight = 30;
        private const double AdultWeight = 10;
        private readonly Dictionary<Clan, ClanPoliticalPower> _rows;
        private readonly double _totalEconomy;
        private readonly double _totalInfluence;
        private readonly double _totalAdults;

        internal ClanPoliticalPowerSnapshot(Dictionary<Clan, ClanPoliticalPower> rows, double targetEconomy)
        {
            _rows = new Dictionary<Clan, ClanPoliticalPower>(rows);
            TargetEconomy = targetEconomy;
            _totalEconomy = _rows.Values.Sum(row => row.Economy);
            _totalInfluence = _rows.Values.Sum(row => row.Influence);
            _totalAdults = _rows.Values.Sum(row => (double)row.Adults);
        }


        internal double TargetEconomy { get; }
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
            var rows = clans.ToDictionary(clan => clan, clan => new ClanPoliticalPower(
                clan.Settlements.Where(site => site != target && site.OwnerClan == clan && (site.IsTown || site.IsCastle))
                    .Distinct().Sum(site => (double)evaluateEconomy(site)),
                Math.Max(0, RequireFinite(clan.Influence)),
                clan.AliveLords.Distinct().Count(hero => hero.Clan == clan && !hero.IsDead && RequireFinite(hero.Age) >= adultAge)));
            return new ClanPoliticalPowerSnapshot(rows, targetEconomy);
        }

        /// <summary>Uses the same projected denominator for every clan in a hypothetical award.</summary>
        internal double Share(Clan clan, Clan recipient = null)
        {
            var row = _rows[clan];
            double added = recipient == null ? 0 : TargetEconomy;
            return WeightedShare(row.Economy + (clan == recipient ? added : 0), _totalEconomy + added, EconomyWeight)
                + WeightedShare(row.Influence, _totalInfluence, InfluenceWeight)
                + WeightedShare(row.Adults, _totalAdults, AdultWeight);
        }

        /// <summary>Counts only active dimensions toward the kingdom-wide mean.</summary>
        internal double Mean(bool projected) => _rows.Count == 0 ? 0 :
            ((_totalEconomy + (projected ? TargetEconomy : 0) > 0 ? EconomyWeight : 0)
                + (_totalInfluence > 0 ? InfluenceWeight : 0) + (_totalAdults > 0 ? AdultWeight : 0)) / (double)_rows.Count;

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
    }
}
