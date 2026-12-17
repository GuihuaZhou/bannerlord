// Transient inputs and projections for one kingdom. Only the service owns persistent membership.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Models;

namespace ModifiedPolitics.PoliticalBloc.Domain
{
    internal sealed class BlocClan
    {
        public string Id, Name;
        public double SharePct, Influence;
        public int Holdings, Tier, Cooldown;
        public bool Founder, Opaque;
        public double Share => SharePct / 100d;
        public double Demand => BlocBenefitModel.Demand(Holdings);
    }

    internal sealed class BlocPair
    {
        public int Relation, Raw;
        public bool Different;
        public int Fit => BlocJoinWillingnessModel.Score(Raw, Different);
        public double Direction => BlocBenefitModel.Support(Relation) * Fit / 100d;
    }

    internal sealed class BlocOffice
    {
        public string Type;
        public int Limit, Occupied;
        public readonly SortedDictionary<string,int> Counts = new SortedDictionary<string,int>(StringComparer.Ordinal);
        public int Total => Counts.Values.Sum();
    }

    internal sealed class BlocInputs
    {
        public string Kingdom, Name, Ruler, Player, Error;
        public int Week;
        public readonly SortedDictionary<string,BlocClan> Clans = new SortedDictionary<string,BlocClan>(StringComparer.Ordinal);
        public readonly Dictionary<(string,string),BlocPair> Pairs = new Dictionary<(string,string),BlocPair>();
        public readonly List<BlocOffice> Offices = new List<BlocOffice>();

        /// <summary>Store directed observations separately, including negative native clash scores.</summary>
        public void Observe(string a, string b, int relation, int raw, bool different) =>
            Pairs[(a,b)] = new BlocPair { Relation = relation, Raw = raw, Different = different };

        /// <summary>Both directions are required for cooperation.</summary>
        public double Cooperation(string a, string b) => a == b ? 0 : Math.Min(Pairs[(a,b)].Direction, Pairs[(b,a)].Direction);

        /// <summary>Reject incomplete snapshots before doing any hypothetical or real business operation.</summary>
        public string Validate()
        {
            if (!string.IsNullOrEmpty(Error)) return Error;
            if (Clans.Count > 0 && (Ruler == null || !Clans.ContainsKey(Ruler))) return "OfficeUnavailable:ruler";
            foreach (var c in Clans.Values)
            {
                if (c.Opaque) return "PoliticalPartitionUnavailable:" + c.Id;
                if (!(c.Share >= 0 && c.Share <= 1 + PoliticalBlocRules.UtilityEpsilon) || c.Holdings < 0 ||
                    double.IsNaN(c.Influence) || double.IsInfinity(c.Influence))
                    return "PoliticalPowerSnapshotUnavailable:clan/" + c.Id;
                foreach (var id in Clans.Keys)
                    if (id != c.Id && (!Pairs.TryGetValue((c.Id,id), out var pair) || pair == null))
                        return "PairDataUnavailable:" + c.Id + "/" + id;
            }
            if (Clans.Values.Sum(c => c.Share) > 1 + PoliticalBlocRules.UtilityEpsilon)
                return "PoliticalPowerSnapshotUnavailable:total";
            foreach (var o in Offices)
                if (o == null || string.IsNullOrEmpty(o.Type) || o.Occupied < 0 ||
                    o.Counts.Values.Any(n => n < 0) || o.Counts.Values.Sum(n => (long)n) > int.MaxValue)
                    return "OfficeUnavailable:counts";
            return null;
        }
    }

    internal sealed class BlocRoster
    {
        public string Key, Leader;
        public string[] Members;

        /// <summary>Keep the actual leader first, followed by a canonical order for numerical reproducibility.</summary>
        public BlocRoster(string key, string leader, string[] members)
        {
            Key = key;
            Leader = leader;
            Members = members.OrderByDescending(x => x == leader).ThenBy(x => x, StringComparer.Ordinal).ToArray();
        }
    }

    internal sealed class ClanUtility
    {
        public double Q, R, W, FiefBase, FiefBonus, OfficeBase, OfficeTotal, Hostility, CounterWeight, Counter, Cost;
        public double OfficeBonus => OfficeTotal - OfficeBase;
        public double G => FiefBonus + OfficeBonus + Counter - Cost;
    }

    internal sealed class BlocUtility
    {
        public BlocRoster Roster;
        public double S, H, B, Wtotal, Opposition, Ratio, Viability, CounterPool, L, Min, Mean;
        public double P => 100 * S + B;
    }

    internal sealed class PoliticalUnit
    {
        public string Key, Head;
        public bool IsBloc;
        public double Share;
    }

    internal sealed class BlocScenario
    {
        public string Error;
        public PoliticalUnit First, Second;
        public string Dominant;
        public double Pressure;
        public readonly SortedDictionary<string,ClanUtility> Values = new SortedDictionary<string,ClanUtility>(StringComparer.Ordinal);
        public readonly SortedDictionary<string,BlocUtility> Groups = new SortedDictionary<string,BlocUtility>(StringComparer.Ordinal);
        public IEnumerable<BlocRoster> Rosters => Groups.Values.Select(g => g.Roster);
    }
}
