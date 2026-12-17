// Evaluate immutable political alternatives without native calls. No voting, appointment or resource mutation.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Domain;
using static ModifiedPolitics.PoliticalBloc.Models.PoliticalBlocRules;

namespace ModifiedPolitics.PoliticalBloc.Models
{
    internal static class BlocScenarioModel
    {
        /// <summary>Independents, including the player and cooling clans, compete on raw share.</summary>
        public static BlocScenario Evaluate(BlocInputs input, BlocRoster[] groups)
        {
            var s = new BlocScenario { Error = input?.Validate() };
            if (input == null) s.Error = "PoliticalPartitionUnavailable:inputs";
            if (s.Error != null) return s;
            var used = new HashSet<string>(StringComparer.Ordinal);
            var units = new List<PoliticalUnit>();
            foreach (var c in input.Clans.Values)
                s.Values.Add(c.Id, new ClanUtility { FiefBase = 100 * c.Share * c.Demand });
            foreach (var roster in groups)
            {
                if (string.IsNullOrEmpty(roster.Key) || s.Groups.ContainsKey(roster.Key) ||
                    roster.Members.Length < 2 || roster.Members[0] != roster.Leader ||
                    roster.Members.Any(id => id == input.Player || !input.Clans.ContainsKey(id) || !used.Add(id)))
                    return new BlocScenario { Error = "PoliticalPartitionUnavailable:roster" };
                var g = new BlocUtility { Roster = roster };
                s.Groups.Add(roster.Key, g);
                Cooperate(input, s, g);
                units.Add(new PoliticalUnit { Key = roster.Key, Head = roster.Leader, IsBloc = true, Share = g.S });
            }
            foreach (var id in input.Clans.Keys.Where(x => !used.Contains(x)))
            {
                Office(input, id, s.Values[id], 0);
                units.Add(new PoliticalUnit { Key = id, Head = id, Share = input.Clans[id].Share });
            }
            var ranked = units.OrderByDescending(u => u.Share).ThenBy(u => u.Key, StringComparer.Ordinal).ToArray();
            s.First = ranked.FirstOrDefault();
            s.Second = ranked.Skip(1).FirstOrDefault();
            double runner = s.Second?.Share ?? 0;
            if (s.First?.IsBloc == true && s.First.Share > runner + UtilityEpsilon)
            {
                s.Dominant = s.First.Key;
                s.Pressure = Math.Sqrt(s.First.Share * (s.First.Share - runner));
            }
            foreach (var g in s.Groups.Values)
            {
                if (s.Dominant != null && g.Roster.Key != s.Dominant)
                    Counter(input, s, g, s.Groups[s.Dominant]);
                var members = g.Roster.Members;
                g.L = s.Values[g.Roster.Leader].G + LeaderGroupWeight * members.Skip(1).Sum(id => s.Values[id].G);
                g.Min = members.Min(id => s.Values[id].G);
                g.Mean = members.Average(id => s.Values[id].G);
            }
            return s;
        }

        /// <summary>Accumulate each unordered pair once and credit each partner only for actual cooperation.</summary>
        private static void Cooperate(BlocInputs x, BlocScenario s, BlocUtility g)
        {
            var ids = g.Roster.Members;
            g.S = Math.Min(1, ids.Sum(id => x.Clans[id].Share));
            double numerator = 0;
            for (int i = 0; i < ids.Length; i++)
            for (int j = i + 1; j < ids.Length; j++)
            {
                string a = ids[i], b = ids[j];
                double sa = x.Clans[a].Share, sb = x.Clans[b].Share, c = x.Cooperation(a,b);
                numerator += 2 * sa * sb * c;
                s.Values[a].Q += sb * c;
                s.Values[b].Q += sa * c;
            }
            g.H = g.S <= UtilityEpsilon ? 0 : Math.Min(1, numerator / (g.S * g.S));
            g.B = BlocBenefitModel.Bonus(g.S, g.H);
            foreach (string id in ids)
            {
                double own = x.Clans[id].Share;
                var v = s.Values[id];
                v.Q = own <= UtilityEpsilon || g.S - own <= UtilityEpsilon ? 0 : Math.Min(1, v.Q / (g.S - own));
            }
            double max = ids.Max(id => s.Values[id].Q);
            foreach (string id in ids)
            {
                var v = s.Values[id];
                v.R = max > UtilityEpsilon ? v.Q / max : 0;
                v.W = x.Clans[id].Demand * v.R;
                g.Wtotal += v.W;
            }
            foreach (string id in ids)
            {
                var v = s.Values[id];
                v.Cost = MembershipCoordinationCost;
                v.FiefBonus = g.B * v.W / Math.Max(1, g.Wtotal);
                Office(x, id, v, g.Roster.Leader == x.Ruler ? g.B : 0);
            }
        }

        /// <summary>Maximize completed type totals. Nonroyal coalitions retain every independent opportunity.</summary>
        private static void Office(BlocInputs x, string id, ClanUtility v, double bonus)
        {
            int relation = id == x.Ruler ? 100 : x.Pairs[(id,x.Ruler)].Relation;
            foreach (var o in x.Offices)
            {
                if (o.Type == "Marshal" || !o.Counts.TryGetValue(id, out int n)) continue;
                double factor = BlocBenefitModel.OfficeFactor(o.Limit, o.Occupied, n, o.Total, relation);
                double basis = 100 * x.Clans[id].Share * factor;
                v.OfficeBase = Math.Max(v.OfficeBase, basis);
                v.OfficeTotal = Math.Max(v.OfficeTotal, basis + bonus * factor * v.R);
            }
        }

        /// <summary>Only opponents cooperating against the same dominant organization share the single pool.</summary>
        private static void Counter(BlocInputs x, BlocScenario s, BlocUtility g, BlocUtility enemy)
        {
            g.Ratio = g.S / enemy.S;
            g.Viability = BlocBenefitModel.Viability(g.Ratio);
            double weight = 0;
            int participants = 0;
            foreach (string id in g.Roster.Members)
            {
                var v = s.Values[id];
                v.Hostility = BlocBenefitModel.Hostility(enemy.Roster.Members.Select(e => x.Pairs[(id,e)].Relation).ToArray());
                if (v.Q <= 0 || v.Hostility <= 0 || x.Clans[id].Share <= 0) continue;
                v.CounterWeight = x.Clans[id].Share * v.Hostility;
                weight += v.CounterWeight;
                participants++;
            }
            if (participants < 2 || weight <= 0) return;
            g.Opposition = weight / g.S;
            g.CounterPool = 100 * g.Opposition * s.Pressure * g.Viability;
            foreach (string id in g.Roster.Members)
                s.Values[id].Counter = g.CounterPool * s.Values[id].CounterWeight / weight;
        }

        /// <summary>Project a departure without consuming a sequence or changing any records.</summary>
        public static BlocScenario AfterExit(BlocInputs x, BlocScenario before, string key, string id)
        {
            var old = before.Groups[key].Roster;
            var remaining = before.Rosters.Where(r => r.Key != key).ToList();
            if (id != old.Leader && old.Members.Length > 2)
                remaining.Add(new BlocRoster(key, old.Leader, old.Members.Where(m => m != id).ToArray()));
            return Evaluate(x, remaining.ToArray());
        }
    }
}
