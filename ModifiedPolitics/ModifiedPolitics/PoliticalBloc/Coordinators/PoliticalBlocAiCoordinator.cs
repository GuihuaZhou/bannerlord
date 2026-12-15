// One kingdom per weekly pass. Native reads are transient. Only the service commits membership.
using System;
using System.Collections.Generic;
using System.Linq;
using Helpers;
using ModifiedPolitics.ClanCooperation.Models;
using ModifiedPolitics.HeroOffices.Behaviors;
using ModifiedPolitics.HeroOffices.Config;
using ModifiedPolitics.HeroOffices.Domain;
using ModifiedPolitics.HeroOffices.Models;
using ModifiedPolitics.PoliticalBloc.Diagnostics;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Models;
using ModifiedPolitics.PoliticalBloc.Services;
using ModifiedPolitics.SettlementAllocation.Models;
using TaleWorlds.CampaignSystem;
using static ModifiedPolitics.PoliticalBloc.Models.PoliticalBlocEligibilityModel;

namespace ModifiedPolitics.PoliticalBloc.Coordinators
{
    internal sealed class PoliticalBlocAiCoordinator
    {
        private readonly Kingdom _kingdom;
        private readonly PoliticalBlocService _store;
        private readonly PoliticalBlocDiagnostics _log;
        private readonly Dictionary<string, Clan> _clans;
        private readonly ClanPoliticalPowerSnapshot _power;
        private readonly Dictionary<Tuple<string,string>, int> _relations = new Dictionary<Tuple<string,string>, int>();
        private List<Vacancy> _vacancies;
        private string[] _dominant;
        private double _first, _second;
        private readonly Dictionary<string, string> _results = new Dictionary<string, string>();

        private sealed class Vacancy
        {
            internal int Limit, Occupied;
            internal Hero[] Candidates;
        }

        /// <summary>Capture all eligible clans once before consuming the weekly marker.</summary>
        internal PoliticalBlocAiCoordinator(Kingdom k, PoliticalBlocService store, PoliticalBlocDiagnostics log)
        {
            _kingdom = k;
            _store = store;
            _log = log;
            _clans = k.Clans.Where(c => Valid(c, k)).ToDictionary(c => c.StringId);
            _power = ClanPoliticalPowerSnapshot.CaptureCurrent(_clans.Values,
                new SettlementClaimValueModel().CalculateSettlementEconomicValue);
        }

        private bool Eligible(string id) => _clans.TryGetValue(id, out var c) && c != Clan.PlayerClan && Valid(c, _kingdom);
        private bool CanFound(string id) => Founder(_clans[id].Tier, _clans[id].Influence, Holdings(_clans[id]));
        private double Share(string id) => BlocPoliticalPowerModel.Require(_power.Share(_clans[id]));
        private IEnumerable<string> Free => _clans.Keys.Where(id => Eligible(id) && _store.Independent(id) && _store.Remaining(id) == 0);
        private IEnumerable<PoliticalBlocRecord> Targets => _store.Active.Where(b =>
            b.KingdomId == _kingdom.StringId && _store.Members(b).All(Eligible));

        private int Relation(string a, string b)
        {
            var key = Tuple.Create(a,b);
            if (!_relations.TryGetValue(key, out int value))
                _relations[key] = value = FactionManager.GetRelationBetweenClans(_clans[a], _clans[b]);
            return value;
        }

        /// <summary>Refresh organization strength after each successful mutation using the original kingdom denominator.</summary>
        private void Refresh()
        {
            var ranked = Targets.Select(b => new { b.BlocId, Members = _store.Members(b) })
                .Select(b => new { b.BlocId, b.Members, Power = b.Members.Sum(Share) })
                .OrderByDescending(b => b.Power).ThenBy(b => b.BlocId, StringComparer.Ordinal).ToArray();
            _dominant = ranked.FirstOrDefault()?.Members;
            _first = ranked.FirstOrDefault()?.Power ?? 0;
            _second = ranked.Skip(1).FirstOrDefault()?.Power ?? 0;
        }

        /// <summary>Compare both sides to the same incumbent, including when reviewing its own leader.</summary>
        private void Counter(string id, string[] roster, string leader, BlocDecisionResult d)
        {
            if (_dominant == null) return;
            d.Dominant = _clans[_dominant[0]].Name.ToString();
            d.Pressure = CounterBlocAlignmentModel.DominancePressure(_first, _second);
            if (leader == _dominant[0] || d.Pressure <= 0) return;
            double Hostility(string[] side, string head) => CounterBlocAlignmentModel.Hostility(Relation(head, _dominant[0]),
                side.SelectMany(x => _dominant.Select(y => Relation(x,y))).ToArray());
            d.Opposition = Math.Min(Hostility(new[] { id }, id), Hostility(roster, roster[0]));
            d.Viability = CounterBlocAlignmentModel.CoalitionViability(d.Power + d.Applicant, _first);
            d.Counter = CounterBlocAlignmentModel.Alignment(leader == _dominant[0], d.Opposition, d.Pressure, d.Viability);
        }

        /// <summary>Capture each enabled ordinary vacancy once. Missing configuration invalidates both scenarios.</summary>
        private List<Vacancy> Vacancies()
        {
            var behavior = Campaign.Current.GetCampaignBehavior<HeroOfficeBehavior>();
            if (behavior == null || behavior != HeroOfficeBehavior.Current ||
                !OfficeConfigManager.Instance.TryGet(_kingdom, out var config) || config == null) return null;
            var result = new List<Vacancy>();
            foreach (OfficeType type in Enum.GetValues(typeof(OfficeType)))
            {
                if (type == OfficeType.Marshal) continue;
                int limit = OfficeRules.GetOfficeLimit(_kingdom, type);
                if (limit <= 0) continue;
                int occupied = behavior.GetAssignments(_kingdom, type).Count();
                if (occupied >= limit) continue;
                var heroes = _kingdom.Clans.SelectMany(c => c.AliveLords).Distinct().Where(h => h != null &&
                    behavior.GetAssignment(h) == null && OfficeRules.IsEligible(h, _kingdom, type)).ToArray();
                result.Add(new Vacancy { Limit = limit, Occupied = occupied, Candidates = heroes });
            }
            return result;
        }

        /// <summary>Use identical candidates for independent and joined opportunities. Only rulers offer direct patronage.</summary>
        private bool Opportunities(string id, string[] roster, string leader, BlocDecisionResult d)
        {
            Counter(id, roster, leader, d);
            _vacancies ??= Vacancies();
            var ruler = _kingdom.RulingClan;
            if (_vacancies == null || ruler == null) return false;
            bool royal = ruler == _clans[leader];
            int relation = ruler == _clans[id] ? 100 : _clans.ContainsKey(ruler.StringId)
                ? Relation(id, ruler.StringId) : FactionManager.GetRelationBetweenClans(_clans[id], ruler);
            foreach (var v in _vacancies)
            {
                int n = v.Candidates.Count(h => h.Clan == _clans[id]);
                if (n == 0) continue;
                double Score(bool allowed, double power) => BlocBenefitModel.Office(allowed, v.Limit, v.Occupied,
                    n, v.Candidates.Length, relation, power);
                d.IndependentOffice = Math.Max(d.IndependentOffice, Score(true, d.Applicant));
                d.Office = Math.Max(d.Office, Score(royal, d.Power + d.Applicant));
                if (!royal) continue;
                int rivals = v.Candidates.Count(h => h.Clan != null && roster.Contains(h.Clan.StringId));
                d.OfficeOverlap = Math.Max(d.OfficeOverlap, BlocBenefitModel.Overlap(rivals, n, v.Limit, v.Occupied));
            }
            return true;
        }

        /// <summary>Review excludes self from demand and support but keeps the actual leader for office authority.</summary>
        private BlocDecisionResult Decide(string id, string[] roster, string path, string reviewingLeader = null)
        {
            bool retaining = reviewingLeader != null;
            if (!retaining && !_store.Independent(id)) return new BlocDecisionResult().Finish("AlreadyMember");
            if (!Eligible(id) || !roster.All(Eligible)) return new BlocDecisionResult().Finish("ApplicantNotEligible");
            Tuple<int,bool> Traits(string other)
            {
                var a = _clans[id].Leader;
                var b = _clans[other].Leader;
                if (a?.CharacterObject == null || b?.CharacterObject == null) return null;
                return Tuple.Create(HeroHelper.NPCPersonalityClashWithNPC(a,b), HeroHelper.NPCPoliticalDifferencesWithNPC(a,b));
            }
            var d = BlocJoinWillingnessModel.Evaluate(id, roster, x => Relation(id,x), Traits, Share,
                x => Holdings(_clans[x]), result => Opportunities(id, roster, reviewingLeader ?? roster[0], result), retaining);
            d.Path = path;
            if (retaining) return d;
            BlocAdmissionWillingnessModel.Evaluate(d);
            if (path == "CounterFounding" && d.Scored &&
                !CounterBlocAlignmentModel.CanCoFound(d.Power + d.Applicant, d.Pressure, d.Counter))
                d.Finish("CounterFoundingInsufficient");
            _results[path + "/" + id + "/" + roster[0]] = d.Reason;
            _log.Decision(_kingdom, _clans[id], _clans[roster[0]], roster.Length, d,
                d.Conflict == null ? null : _clans[d.Conflict]);
            return d;
        }

        /// <summary>Evaluate before recruiting. The service alone updates consecutive weeks and records voluntary exits.</summary>
        private void ReviewMembers(int week)
        {
            foreach (var b in Targets.OrderBy(x => x.BlocId, StringComparer.Ordinal).ToArray())
            {
                foreach (var id in _store.Members(b))
                {
                    if (!_store.Active.Contains(b)) break;
                    var roster = _store.Members(b).Where(x => x != id).ToArray();
                    var d = Decide(id, roster, "Retention", b.LeaderClanId);
                    var joined = _store.Joined(b, id);
                    double age = joined.ElapsedDaysUntilNow / (double)CampaignTime.DaysInWeek;
                    bool loss = d.Scored && BlocRetentionModel.Unprofitable(d.Fief, d.Office,
                        d.IndependentFief, d.IndependentOffice, d.Counter);
                    int streak = 0;
                    bool left = d.Scored && _store.Review(b, id, age, loss, out streak);
                    if (d.Scored) d.Finish(left ? "VoluntaryExit" : loss ? "RetentionLoss" : "RetentionStable");
                    _log.Retention(_kingdom, _clans[id], _clans[b.LeaderClanId], d, joined.ToDays, streak, left,
                        !_store.Active.Contains(b), week + _store.Remaining(id));
                    if (left) Refresh();
                }
            }
        }

        private sealed class Proposal
        {
            internal string Id, Leader;
            internal PoliticalBlocRecord Bloc;
            internal BlocDecisionResult Decision;
        }

        /// <summary>Deterministic tie breaks deliberately omit raw power.</summary>
        private static IOrderedEnumerable<Proposal> Rank(IEnumerable<Proposal> choices) =>
            choices.Where(x => x.Decision.Accepted).OrderByDescending(x => x.Decision.JoinNet)
                .ThenByDescending(x => x.Decision.Relation).ThenByDescending(x => x.Decision.Compatibility)
                .ThenBy(x => x.Bloc?.BlocId ?? x.Leader, StringComparer.Ordinal).ThenBy(x => x.Id, StringComparer.Ordinal);

        /// <summary>Generate regular, counter-founding and existing bloc choices in that order.</summary>
        private IEnumerable<Proposal> Candidates(string[] free)
        {
            if (_store.HasRoom(_kingdom.StringId))
            {
                foreach (var leader in free.Where(CanFound).OrderByDescending(Share)
                    .ThenByDescending(x => _clans[x].Influence).ThenByDescending(x => _clans[x].Tier)
                    .ThenBy(x => x, StringComparer.Ordinal))
                {
                    var offers = Rank(free.Where(x => x != leader).Select(x => new Proposal {
                        Id = x, Leader = leader, Decision = Decide(x, new[] { leader }, "Founding") })).ToArray();
                    if (offers.Length == 0) _log.Skip(_kingdom, _clans[leader], "FoundingMemberNotFound");
                    foreach (var offer in offers) yield return offer;
                }
                if (_dominant != null && CounterBlocAlignmentModel.DominancePressure(_first, _second)
                    >= PoliticalBlocRules.MinimumPressure)
                {
                    var pairs = from a in free where !CanFound(a) from b in free where a != b
                                select new Proposal { Id = b, Leader = a, Decision = Decide(b, new[] { a }, "CounterFounding") };
                    foreach (var offer in Rank(pairs)) yield return offer;
                }
            }
            var choices = from id in free from b in Targets.OrderBy(x => x.BlocId, StringComparer.Ordinal)
                          select new Proposal { Id = id, Leader = b.LeaderClanId, Bloc = b,
                              Decision = Decide(id, _store.Members(b), "Join") };
            foreach (var offer in Rank(choices)) yield return offer;
        }

        /// <summary>Neither proposal nor cached vacancies authorize writes. Recompute both sides inside service validation.</summary>
        private bool Commit(Proposal proposal, ref int sequence)
        {
            string id = proposal.Id, leader = proposal.Leader, path = proposal.Decision.Path;
            BlocDecisionResult verified = null;
            bool Approve(string[] roster)
            {
                _relations.Clear();
                _vacancies = null;
                verified = Decide(id, roster, path);
                return verified.Accepted;
            }
            bool created = proposal.Bloc == null;
            bool success = created
                ? _store.TryCreateBloc(_kingdom.StringId, leader, id, CampaignTime.Now, ref sequence, Eligible,
                    x => path == "CounterFounding" ? _dominant != null : CanFound(x), Approve)
                : _store.TryJoinBloc(proposal.Bloc, _kingdom.StringId, id, CampaignTime.Now, Eligible, Approve);
            if (success)
                _log.Change(_kingdom, _clans[id], _clans[leader], created ? "BlocCreated" : "ClanJoinedBloc", decision: verified);
            else if (verified == null) _log.Skip(_kingdom, _clans[leader], _store.Rejection);
            return success;
        }

        /// <summary>Each success consumes at least one independent clan. Restart with fresh strength rankings.</summary>
        internal void Run(ref int sequence, int week)
        {
            Refresh();
            ReviewMembers(week);
            foreach (var id in _clans.Keys.Where(Eligible).OrderBy(x => x, StringComparer.Ordinal))
                _log.Cooldown(_kingdom, _clans[id], _store.Remaining(id));
            int founders = Free.Count(CanFound);
            int bound = Free.Count();
            for (int step = 0; step < bound; step++)
            {
                bool changed = false;
                foreach (var offer in Candidates(Free.OrderBy(x => x, StringComparer.Ordinal).ToArray()))
                {
                    if (!Commit(offer, ref sequence)) continue;
                    changed = true;
                    Refresh();
                    break;
                }
                if (!changed) break;
            }
            var groups = Targets.OrderBy(b => b.BlocId, StringComparer.Ordinal)
                .Select(b => string.Join(" / ", _store.Members(b).Select(x => _clans[x].Name.ToString()))).ToArray();
            _log.Summary(_kingdom, week, founders, _clans.Keys.Count(x => Eligible(x) && _store.Independent(x)), groups, _results.Values);
        }
    }
}
