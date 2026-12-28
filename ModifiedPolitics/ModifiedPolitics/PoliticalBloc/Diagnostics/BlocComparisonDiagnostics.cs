// Per-week read-only reports. Pair evidence comes from actual decisions, never from a second scoring pass.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Config;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Models;
using ModifiedPolitics.PoliticalBloc.Services;

namespace ModifiedPolitics.PoliticalBloc.Diagnostics
{
    internal sealed partial class BlocWeekDiagnostics
    {
        private readonly HashSet<string> _rosters = new HashSet<string>();
        private readonly HashSet<(string, string)> _comparisons = new HashSet<(string, string)>();
        private readonly HashSet<(string, string, bool)> _pairScores = new HashSet<(string, string, bool)>();

        private static string Magnitude(double n) => Math.Abs(n).ToString(
            Math.Abs(n) < .0001 ? "0.#################" : "0.####", CultureInfo.InvariantCulture);

        /// <summary>Keep long rosters readable without omitting applicants, targets or negative evidence.</summary>
        private void Batches(List<string> items, int size, Action<string> write)
        {
            for (int i = 0; i < items.Count; i += size) write(List(items.Skip(i).Take(size)));
        }

        private void Positions(ClanObservation c, string name)
        {
            var positions = new List<string>();
            var inputs = new List<string>();
            foreach (var pair in c.Attitudes)
            {
                string country = _country(pair.Key);
                if (string.IsNullOrEmpty(country)) continue;
                var result = pair.Value;
                positions.Add(T("Foreign", "K", country, "STANCE", T(result.Stance.ToString()),
                    "N", N(result.Intensity), "S", N(result.RawScore)));
                if (_attitudes.TryGetValue((c.Id, pair.Key), out string detail)) inputs.Add(detail);
            }
            Batches(positions, 8, list => _write(T("Attitudes", "A", name, "LIST", list)));
            for (int i = 0; i < inputs.Count; i += 3)
                _write(T("DiplomaticInputs", "A", name, "LIST", string.Concat(inputs.Skip(i).Take(3))));
        }

        /// <summary>Summarize each unordered pair once. Unavailable observations are kept out of neutral counts.</summary>
        private void Network(RealmObservation realm, BlocConfiguration rules)
        {
            int friends = 0, enemies = 0, ordinary = 0, missing = 0;
            var ids = realm.Clans.Keys.ToArray();
            var links = ids.ToDictionary(id => id, id => new List<string>());
            for (int i = 0; i < ids.Length; i++)
            for (int j = i + 1; j < ids.Length; j++)
            {
                string a = ids[i], b = ids[j];
                var relation = realm.Relation(a, b);
                if (!relation.HasValue) { missing++; continue; }
                var tie = ClanSocialRelationModel.Classify(relation.Value, realm.Enemy, rules.Scores.FriendAbove);
                if (tie == SocialTie.Ordinary) { ordinary++; continue; }
                if (tie == SocialTie.Friend) friends++; else enemies++;
                string Link(string id) => T(tie.ToString(), "A", _name(id), "R", N(relation.Value));
                links[a].Add(Link(b));
                links[b].Add(Link(a));
            }
            _writeRealm(T("Network", "F", N(friends), "E", N(enemies), "O", N(ordinary), "M", N(missing),
                "L", N(realm.Enemy), "H", N(rules.Scores.FriendAbove)));
            foreach (var pair in links)
                Batches(pair.Value, 8, list => _write(T("Contacts", "A", _name(pair.Key), "LIST", list)));
        }

        /// <summary>Only print a roster once. No reuse of weights across a change of membership or ruler.</summary>
        private void RosterWeights(RealmObservation realm, PoliticalBlocService store)
        {
            foreach (var group in store.In(realm.Kingdom))
            {
                var ids = store.Members(group);
                string leader = group.LeaderClanId;
                if (leader == null || !ids.All(realm.Clans.ContainsKey) || !_rosters.Add(string.Join("\n", ids))) continue;
                var power = ids.ToDictionary(id => id, id => realm.Clans[id].Power);
                var s = store.Rules.Scores;
                bool royal = leader == realm.Ruler;
                var weights = BlocMemberWeightModel.Normalize(power, leader, royal, null, s);
                var rows = ids.Select(id => T("Voice", "A", _name(id), "W", N(100 * weights[id]))).ToList();
                Batches(rows, 8, list => _write(T("Voices", "L", _name(leader), "P", N(power.Values.Sum()),
                    "E", N(s.PowerExponent), "M", N(royal ? s.RoyalLeaderMultiplier : s.LeaderMultiplier), "LIST", list)));
            }
        }

        private void ReviewWeights(BlocContext c)
        {
            if (c.Weights.Count < 2) return;
            var rows = c.Weights.Select(p => T("WeightLine", "N", _name(p.Key), "W", N(100 * p.Value),
                "R", N(c.Realm.Relation(c.Applicant.Id, p.Key).Value))).ToList();
            Batches(rows, 8, list => _write(T("WeightDetail", "A", _name(c.Applicant.Id),
                "L", _name(c.Target.Leader), "LIST", list)));
        }

        /// <summary>Invitation and confirmation share the leader's pair inputs. Membership changes only affect the pool.</summary>
        private void PairDetails(BlocContext c, string stage, IReadOnlyList<PairEvidence> members)
        {
            var a = c.Applicant;
            foreach (var row in members)
            {
                var m = c.Realm.Clans[row.Member];
                bool join = stage == "Join";
                if (!_pairScores.Add((a.Id, m.Id, join))) continue;
                string first = _name(a.Id), second = _name(m.Id);
                _write(T(join ? "JoinPair" : "AdmitPair", "A", first, "B", second, "W", N(100 * row.Weight),
                    "R", N(c.Realm.Relation(a.Id, m.Id).Value), "PARTS", Breakdown(row.Points)));
                if (!_comparisons.Add((a.Id, m.Id))) continue;
                var d = row.Diplomacy;
                var social = row.Social;
                string summary = T("PairNetwork", "A", first, "B", second, "E", N(social.Enemies),
                    "F", N(social.Friends), "X", N(social.Conflict), "U", N(social.Unknown));
                int? distance = c.Realm.LineageDistance?.Invoke(a.Id, m.Id);
                if (distance > 0) summary += T(distance == 1 ? "FirstKin" : "Lineage", "A", first, "B", second, "D", N(distance.Value));
                if (d.Conflicts + d.Matches + d.Neutral > 0)
                    summary += T("PairDiplomacy", "X", N(d.Conflicts), "F", N(d.Matches), "N", N(d.Neutral),
                        "MODE", T(d.Conflicts > 0 ? "Disagree" : d.Matches > 0 ? "Agree" : "NoPosition"), "S", N(d.Strength));
                _write(summary);
                foreach (var group in row.Ties.GroupBy(t => t.Category))
                {
                    var names = group.Select(t => T("Third", "C", _name(t.Id), "L", N(t.Left),
                        "R", N(t.Right), "P", N(c.Realm.Clans[t.Id].Power))).ToList();
                    Batches(names, 5, list => _write(T("SharedTies", "A", first, "B", second,
                        "TYPE", T(group.Key), "LIST", list)));
                }
                var countries = new List<string>();
                foreach (var pair in a.Attitudes)
                {
                    if (!m.Attitudes.TryGetValue(pair.Key, out var other) || pair.Value.Stance == DiplomaticStance.Neutral ||
                        other.Stance == DiplomaticStance.Neutral || (pair.Value.Stance != other.Stance) != (d.Conflicts > 0)) continue;
                    countries.Add(T("CompareTarget", "K", _country(pair.Key), "S", N(Math.Sqrt(pair.Value.Intensity * other.Intensity))));
                }
                Batches(countries, 6, list => _write(T("Counted", "A", first, "B", second,
                    "MODE", T(d.Conflicts > 0 ? "Disagree" : "Agree"), "LIST", list)));
            }
        }
    }
}
