// One realm-week of file diagnostics. Observe completed decisions without owning rosters or consuming ledger events.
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
    internal sealed class BlocWeekDiagnostics
    {
        internal delegate string Localize(string key, params string[] fields);
        private readonly Localize T;
        private readonly Func<string, string> _name, _country;
        private readonly Action<string> _write, _writeRealm;
        private readonly Action<Exception> _error;
        private bool _disabled;
        private int _initial, _eligible, _seek, _independent, _joined, _exits;

        private sealed class Founding
        {
            internal int Considered, Invited, Willing, Confirmations;
            internal string Failure;
            internal string First;
        }

        private readonly Dictionary<(string Applicant, string Leader), string> _invitations =
            new Dictionary<(string, string), string>();
        private readonly Dictionary<string, Founding> _attempts = new Dictionary<string, Founding>();

        /// <summary>Inject text and output functions so the same messages can be verified outside a campaign.</summary>
        internal BlocWeekDiagnostics(Localize localize, Func<string, string> name, Func<string, string> country,
            string kingdom, Action<string> write, Action<Exception> error)
        {
            T = localize;
            _name = name;
            _country = country;
            _write = body => write(T("ClanDetail", "K", kingdom, "TEXT", body));
            _writeRealm = body => write(T("Week", "K", kingdom, "TEXT", body));
            _error = error;
        }

        /// <summary>One failed sink stops this report, never the weekly simulation or later ledger flush.</summary>
        private void Observe(Action action)
        {
            if (_disabled) return;
            try { action(); }
            catch (Exception ex)
            {
                _disabled = true;
                _error(ex);
            }
        }

        private static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        private string List(IEnumerable<string> items) => string.Join(T("Separator"), items);

        private readonly Dictionary<string, string> _power = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _wars = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _temper = new Dictionary<string, string>();
        private readonly Dictionary<(string Clan, string Country), string> _attitudes =
            new Dictionary<(string, string), string>();

        private string Points(double value) => value == 0 ? T("Flat") :
            T(value > 0 ? "Plus" : "Minus", "N", Math.Abs(value).ToString("0.####", CultureInfo.InvariantCulture));

        /// <summary>Convert the shared power model's raw points into contributions to the final kingdom percentage.</summary>
        internal void RecordPower(string id, (double Economy, double Influence, double Adults, double Wealth) parts,
            double total) => Observe(() =>
        {
            string Percent(double n) => N(100 * PoliticalInputs.Ratio(n, total));
            _power[id] = T("PowerDetail", "A", _name(id), "E", Percent(parts.Economy),
                "I", Percent(parts.Influence), "N", Percent(parts.Adults), "G", Percent(parts.Wealth));
        });

        /// <summary>Capture actual signed inputs. Treaties are shared by the realm and personality by the clan.</summary>
        internal void RecordDiplomacy(string id, string target, DiplomaticContext facts, double exposure,
            (double Safety, double Opportunity, double Balance, double Treaty, double Tribute,
                double Culture, double Valor, double Mercy, double Score) parts) => Observe(() =>
        {
            string country = _country(target);
            if (string.IsNullOrEmpty(country)) return;
            if (!_wars.ContainsKey(target))
            {
                string pact = facts.Allied || facts.Trading ?
                    T(facts.Allied ? "Allied" : "Trading", "N", Points(parts.Treaty)) : "";
                string pay = facts.Tribute == 0 ? "" : T(facts.Tribute > 0 ? "Paying" : "Receiving",
                    "D", N(Math.Abs(facts.Tribute)), "N", Points(parts.Tribute));
                _wars[target] = T("ForeignRules", "K", country, "H", N(facts.DomesticStrength),
                    "F", N(facts.ForeignStrength), "V", N(100 * PoliticalInputs.Ratio(facts.ForeignValue,
                        facts.DomesticValue + facts.ForeignValue)), "PACT", pact, "PAY", pay);
            }
            if (!_temper.ContainsKey(id))
                _temper[id] = T("Disposition", "A", _name(id), "C", Points(parts.Culture),
                    "V", Points(parts.Valor), "M", Points(parts.Mercy));
            _attitudes[(id, target)] = T("ForeignDetail", "K", country, "S", N(parts.Score),
                "E", N(100 * exposure), "B", Points(parts.Safety), "O", Points(parts.Opportunity), "M", Points(parts.Balance));
        });

        /// <summary>Explain the choice using the scored components without re-running the intent model.</summary>
        private string Motivation(string name, IReadOnlyDictionary<string, double> f)
        {
            if (!f.TryGetValue("SeekBase", out double baseline)) return "";
            string text = T("SeekParts", "A", name, "B", N(baseline), "W", Points(f["Weakness"]),
                "S", Points(f["SatisfactionPoints"]), "L", Points(f["LandPoints"]), "U", Points(f["SeekAutonomy"]));
            if (f.TryGetValue("FoundAmbition", out double ambition))
                text += T("CreateParts", "B", Points(ambition), "P", Points(f["FoundPosition"]), "U", Points(f["FoundAutonomy"]));
            return text;
        }

        /// <summary>Review excludes the applicant. A short-circuit veto never reads additional relations.</summary>
        private void MemberWeights(BlocContext c, BlocRelation relation)
        {
            if (!relation.Overall.HasValue || !relation.Leader.HasValue || relation.Leader < c.Realm.Enemy) return;
            var others = c.Target.Members.Where(id => id != c.Target.Leader && id != c.Applicant.Id)
                .Select(id => c.Realm.Clans[id]).ToArray();
            if (others.Length == 0) return;
            double total = others.Sum(m => m.Power);
            double leader = BlocMemberWeightModel.LeaderWeight(c, total);
            string Item(string id, double weight, double r) =>
                T("WeightLine", "N", _name(id), "W", N(100 * weight), "R", N(r));
            var rows = new List<string> { Item(c.Target.Leader, leader, relation.Leader.Value) };
            foreach (var m in others)
            {
                int? r = c.Realm.Relation(c.Applicant.Id, m.Id);
                if (!r.HasValue) return;
                double share = BlocMemberWeightModel.MemberShare(m.Power, total, others.Length, c.Rules.Scores.MemberPower);
                rows.Add(Item(m.Id, (1 - leader) * share, r.Value));
            }
            _write(T("WeightDetail", "A", _name(c.Applicant.Id), "L", _name(c.Target.Leader), "LIST", List(rows)));
        }

        /// <summary>Explain soft expansion limits separately from the admission threshold and threat penalty.</summary>
        private string Admission(BlocContext c, double share, double points)
        {
            var s = c.Rules.Scores;
            return T("SoftLimit", "T", N(100 * c.Rules.SoftThreshold),
                "A", N(PoliticalInputs.Ambition(c.Leader, s)), "R", N(100 * BlocExpansionModel.Threshold(c)),
                "B", N(s.IndependentShare * Math.Sqrt(share)), "F", N(points)) +
                T("AdmitDetail", "N", N(c.Applicant.Adults), "M", N(c.Realm.AverageAdults),
                    "P", N(100 * PoliticalInputs.Ratio(c.Applicant.Power, c.Applicant.Power + c.Leader.Power)),
                    "A", N(PoliticalInputs.Ambition(c.Applicant, s)), "H", N(BlocLeadershipThreatModel.Evaluate(c)),
                    "C", N(s.Threat));
        }

        private string Protection(BlocContext c)
        {
            var p = BlocPreferenceModel.Protection(c);
            return T("ProtectDetail", "B", N(p.Bloc), "L", N(p.Leader), "U", N(c.Leader.Leadership),
                "C", N(c.Leader.Charm), "T", N(c.Leader.Tactics), "S", N(c.Leader.Steward),
                "V", N(p.Ability), "F", N(c.Rules.Scores.FullSkill));
        }

        /// <summary>Distinguish a suspended royal transition from a week with no applicants.</summary>
        internal void Skipped() => Observe(() => _writeRealm(T("SkipRoyal")));

        /// <summary>Print each clan's common inputs only once, not for every pair considered.</summary>
        internal void Start(RealmObservation realm, PoliticalBlocService store) => Observe(() =>
        {
            _initial = store.In(realm.Kingdom).Length;
            var rules = store.Rules;
            foreach (string war in _wars.Values) _writeRealm(war);
            foreach (var c in realm.Clans.Values)
            {
                string name = _name(c.Id);
                if (!c.Available)
                {
                    _write(T("SkipData", "A", name));
                    continue;
                }
                double standing = rules.Scores.Position.At(c.RelativePower);
                var ambition = PoliticalInputs.AmbitionInputs(c, rules.Scores);
                var authority = PoliticalInputs.AuthorityInputs(c, rules);
                _write(T(c.Holdings == 0 ? "NoFiefs" : "Profile", "A", name, "F", N(c.Holdings), "V", N(c.Economy), "N", N(c.Adults),
                    "G", N(c.Gold), "I", N(c.Influence), "P", N(c.Power), "R", N(c.RelativePower),
                    "S", N(standing), "B", N(ambition.Score), "D", N(standing - ambition.Score),
                    "T", N(authority.Score), "H", N(100 * c.FiefDemand)));
                if (_power.TryGetValue(c.Id, out string power))
                    _write(power + (c.Holdings == 0 ? T("DemandFull") :
                        T("DemandParts", "C", N(2.5 * c.CountDemand), "V", N(2.5 * c.ValueDemand))));
                _write(T("Temper", "A", name, "B", N(rules.Scores.BaseAmbition), "C", N(c.Calculating),
                    "X", Points(ambition.Calculation), "V", N(c.Valor), "Y", Points(ambition.Valor),
                    "AGE", N(c.Age), "Z", Points(ambition.Age), "S", N(ambition.Score)));
                _write(T("Beliefs", "A", name, "R", N(authority.Score), "A1", N(c.Authoritarian),
                    "P1", Points(authority.Authority), "A2", N(c.Oligarchic), "P2", Points(authority.Oligarchy),
                    "A3", N(c.Egalitarian), "P3", Points(authority.Equality), "P4", Points(authority.Culture)));
                if (_temper.TryGetValue(c.Id, out string temper)) _write(temper);
                var foreign = new List<string>();
                foreach (var pair in c.Attitudes)
                {
                    if (_attitudes.TryGetValue((c.Id, pair.Key), out string detail))
                    {
                        foreign.Add(detail);
                        continue;
                    }
                    string country = _country(pair.Key);
                    if (!string.IsNullOrEmpty(country)) foreign.Add(T("Foreign", "K", country, "N", N(pair.Value)));
                }
                if (foreign.Count > 0)
                {
                    // Bound individual lines in large campaigns. Each target is listed once per clan.
                    for (int i = 0; i < foreign.Count; i += 3)
                    {
                        var batch = foreign.Skip(i).Take(3);
                        _write(T("Attitudes", "A", name, "LIST", _temper.ContainsKey(c.Id)
                            ? string.Concat(batch).TrimEnd('.', '\u3002') : List(batch)));
                    }
                }
                if (store.Cooling(c.Id)) _write(T("SkipCooling", "A", name));
            }
        });

        private string Relations(BlocRelation relation, int cutoff)
        {
            if (!relation.Leader.HasValue) return "";
            if (relation.Leader < cutoff) return T("LeaderVeto", "L", N(relation.Leader.Value), "T", N(cutoff));
            if (!relation.Overall.HasValue) return "";
            return T("Relation", "L", N(relation.Leader.Value), "B", N(relation.Overall.Value), "T", N(cutoff));
        }

        /// <summary>A veto may have short-circuited the member calculation. Never invent a missing relation.</summary>
        internal void Review(BlocContext c, BlocRelation relation) => Observe(() =>
        {
            var veto = relation.Veto;
            string key = veto == null ? "Stay" : veto.State == Assessment.Ineligible ? "Leave" : "UnknownRelation";
            if (veto?.State == Assessment.Ineligible) _exits++;
            _write(T(key, "A", _name(c.Applicant.Id), "L", _name(c.Target.Leader),
                "REL", Relations(relation, c.Realm.Enemy), "WHY", veto == null ? "" : T(veto.Reason)));
            MemberWeights(c, relation);
        });

        /// <summary>Creation eligibility and a preference for independence are separate questions.</summary>
        internal void Choice(ClanObservation clan, BlocDecisionResult result, BlocConfiguration rules, bool room) =>
            Observe(() =>
            {
                if (!result.IsWilling || !result.Intent.HasValue) return;
                if (result.Intent == Intention.FoundBloc) _attempts.Add(clan.Id, new Founding());
                else if (result.Intent == Intention.SeekMembership) _seek++;
                else _independent++;
                var factors = result.Factors;
                string name = _name(clan.Id);
                bool eligible = PoliticalBlocEligibilityModel.Founder(clan, rules, room);
                if (eligible) _eligible++;
                else
                {
                    string reason = "";
                    if (!room) reason += T("NoRoom", "N", N(rules.Limit));
                    if (clan.Tier < rules.Tier) reason += T("LowTier", "N", N(clan.Tier), "T", N(rules.Tier));
                    if (clan.Influence <= rules.Influence)
                        reason += T("LowInfluence", "N", N(clan.Influence), "T", N(rules.Influence));
                    _write(T("CannotCreate", "A", name, "WHY", reason));
                }
                if (factors == null) return;
                string found = factors.TryGetValue("FoundBloc", out double score) ? T("FoundScore", "N", N(score)) : "";
                _write(T("Choice", "A", name, "WHY", T(result.Intent.Value.ToString()),
                    "I", N(factors["Independent"]), "J", N(factors["SeekMembership"]), "F", found));
                string motivation = Motivation(name, factors);
                if (motivation.Length > 0) _write(motivation);
            });

        /// <summary>Use the actual ordered choices before any applicant can consume a seat.</summary>
        internal void Ranked(string id, List<BlocTarget> choices) => Observe(() =>
        {
            if (choices.Count == 0) _write(T("NoTarget", "A", _name(id)));
            else if (choices.Count == 1) _write(T("OneTarget", "A", _name(id), "L", _name(choices[0].Leader)));
            else _write(T("Ranked", "A", _name(id), "LIST", List(choices.Select(t => _name(t.Leader)))));
        });

        /// <summary>Distinguish an invitation, willingness to respond and an actual confirmation attempt.</summary>
        internal void Decision(string stage, BlocContext c, BlocRelation relation, BlocDecisionResult result) =>
            Observe(() =>
            {
                if (_attempts.TryGetValue(c.Target.Leader, out var attempt))
                {
                    if (stage == "Invite")
                    {
                        attempt.Considered++;
                        if (result.IsWilling) attempt.Invited++;
                    }
                    if (stage == "Join" && c.Target.Invitation && result.IsWilling) attempt.Willing++;
                    if (stage == "Confirm") attempt.Confirmations++;
                }
                string actor = _name(c.Applicant.Id), leader = _name(c.Target.Leader);
                if (result.State == Assessment.NotEvaluated)
                {
                    _write(T("PairPending", "A", actor, "L", leader, "STAGE", T(stage), "WHY", T(result.Reason)));
                    return;
                }
                string action = stage == "Join" && c.Target.Invitation ? "JoinInvitation" : stage;
                string message = T(action + (result.IsWilling ? "Yes" : "No"), "A", actor, "L", leader);
                string relations = Relations(relation, c.Realm.Enemy);
                if (stage == "Join") MemberWeights(c, relation);
                if (relation.Veto != null)
                {
                    _write(message + (result.Reason == "HostileLeader" ? relations :
                        T("VetoReason", "WHY", T(result.Reason), "REL", relations)));
                    return;
                }
                if (c.Target.Invitation && relation.Leader.HasValue)
                    relations = T("Direct", "N", N(relation.Leader.Value), "T", N(c.Realm.Enemy));
                string details = Score(stage, result) + relations + Evidence(c, result, stage);
                var pair = (c.Applicant.Id, c.Target.Leader);
                if (stage == "Invite" && result.IsWilling) _invitations[pair] = details;
                if (stage == "Confirm" && result.IsWilling && _invitations.TryGetValue(pair, out var prior) &&
                    details == prior && details.Length > 0) details = T("SameReview");
                _write(message + details);
            });

        /// <summary>Separate points from thresholds, ratios and multipliers. Show small margins without rounding to zero.</summary>
        private string Score(string stage, BlocDecisionResult result)
        {
            var factors = result.Factors;
            if (factors == null || !factors.TryGetValue("Threshold", out double minimum)) return "";
            double score = result.Score.Value;
            bool close = Math.Abs(minimum - score) < .01 && score != minimum;
            string Format(double value) => close ? value.ToString("0.#################", CultureInfo.InvariantCulture) : N(value);
            string gap = score < minimum ? minimum - score < .0001 ? T("TinyGap") :
                T("Short", "N", Format(minimum - score)) : "";
            var summary = T(stage == "Join" ? "JoinScore" : "AdmitScore", "S", Format(score), "T", N(minimum), "DIFF", gap);
            var parts = new List<string>();
            foreach (var pair in factors.OrderByDescending(f => Math.Abs(f.Value)))
            {
                if (pair.Key == "Threshold" || pair.Key == "IndependentShare" || pair.Key == "Expansion" ||
                    Math.Abs(pair.Value) < .005) continue;
                parts.Add(T(pair.Value > 0 ? "Gain" : "Loss", "NAME", T(pair.Key), "N", N(Math.Abs(pair.Value))));
            }
            return summary + (parts.Count == 0 ? "" : T("Breakdown", "LIST", List(parts)));
        }

        /// <summary>Only display lineage evidence that affected this score. Distances come from the weekly cache.</summary>
        private string Evidence(BlocContext c, BlocDecisionResult result, string stage)
        {
            var factors = result.Factors;
            if (factors == null) return "";
            string text = "";
            if (factors.TryGetValue("IndependentShare", out double share) && factors.TryGetValue("Expansion", out double scale))
                text = T("Pool", "A", _name(c.Applicant.Id), "I", N(100 * share),
                    "P", N(100 * c.ProjectedFraction), "E", N(scale)) + Admission(c, share, factors["Power"]);
            if (stage == "Join" && factors.ContainsKey("Protection")) text += Protection(c);
            if (factors.TryGetValue("Enemies", out double enemies) && enemies > 0)
            {
                foreach (string member in c.Target.Members)
                {
                    if (stage != "Join" && member != c.Target.Leader) continue;
                    var shared = PoliticalInputs.EnemyClans(c.Applicant, c.Realm.Clans[member], c).ToArray();
                    if (shared.Length == 0) continue;
                    text += T("SharedFoes", "A", _name(c.Applicant.Id), "B", _name(member),
                        "LIST", List(shared.Select(v => _name(v.Id))), "P", N(shared.Sum(v => v.Power)));
                }
            }
            if (factors.TryGetValue("Kinship", out double kin) && kin != 0)
            {
                foreach (string member in c.Target.Members)
                {
                    if (stage != "Join" && member != c.Target.Leader) continue;
                    int? distance = c.Realm.LineageDistance?.Invoke(c.Applicant.Id, member);
                    if (distance > 0) text += T(distance == 1 ? "FirstKin" : "Lineage", "A", _name(c.Applicant.Id), "B", _name(member), "D", N(distance.Value));
                }
            }
            return text;
        }

        /// <summary>Only confirmed writes count as new blocs or entries.</summary>
        internal void Admitted(string applicant, string leader, bool founded) => Observe(() =>
        {
            if (founded) _attempts[leader].First = applicant;
            else _joined++;
        });

        /// <summary>Report invalidated offers and exhausted options, including failures after a positive score.</summary>
        internal void Failed(string applicant, string leader, string reason) => Observe(() =>
        {
            if (leader != null && reason != "Retry" && _attempts.TryGetValue(leader, out var attempt))
                attempt.Failure = reason;
            _write(T(reason, "A", _name(applicant), "L", leader == null ? "" : _name(leader)));
        });

        /// <summary>Count responses per invitation and successful writes separately. Never drain the event queue here.</summary>
        internal void Finish(RealmObservation realm, PoliticalBlocService store) => Observe(() =>
        {
            foreach (var pair in _attempts)
            {
                var f = pair.Value;
                string why = f.First != null ? T("FormedWith", "A", _name(f.First)) :
                    T(f.Considered == 0 ? "NoPartners" : f.Invited == 0 ? "NoneInvited" : f.Willing == 0 ? "NoneAnswered" :
                        f.Failure == "LostSeat" ? "SlotsTaken" : f.Failure != null ? "Invalidated" :
                        f.Confirmations == 0 ? "OtherChoice" : "NoConfirmation");
                _write(T("FoundReport", "L", _name(pair.Key), "N", N(f.Considered), "I", N(f.Invited),
                    "R", N(f.Willing), "WHY", why));
            }
            var groups = store.In(realm.Kingdom);
            int formed = _attempts.Values.Count(x => x.First != null);
            int royal = groups.Where(g => g.LeaderClanId == realm.Ruler).Sum(g => store.Members(g).Length);
            int other = groups.Where(g => g.LeaderClanId != realm.Ruler).Sum(g => store.Members(g).Length);
            var free = realm.Clans.Keys.Where(id => store.Find(id) == null).ToArray();
            _writeRealm(T("WeeklyIntent", "N", N(_independent + _seek + _attempts.Count), "E", N(_eligible),
                "I", N(_independent), "S", N(_seek), "F", N(_attempts.Count)));
            _writeRealm(T("WeeklyResults", "I", N(_attempts.Values.Sum(f => f.Invited)), "R", N(_attempts.Values.Sum(f => f.Willing)),
                "F", N(formed), "J", N(_joined), "W", N(_exits), "D", N(_initial + formed - groups.Length)));
            _writeRealm(T("WeeklyRoster", "N", N(groups.Length), "M", N(store.Rules.Limit), "C", N(realm.Clans.Count),
                "R", N(royal), "O", N(other), "I", N(free.Length), "D", N(free.Count(store.Cooling))));
        });
    }
}
