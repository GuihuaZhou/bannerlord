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
        private readonly Dictionary<string,double> _offices = new Dictionary<string,double>();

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
        private IEnumerable<string> Free => _clans.Keys.Where(id => Eligible(id) && _store.Independent(id));
        private IEnumerable<PoliticalBlocRecord> Targets => _store.Active.Where(b =>
            b.KingdomId == _kingdom.StringId && _store.Members(b).All(Eligible));

        private int Relation(string a, string b)
        {
            var key = Tuple.Create(a,b);
            if (!_relations.TryGetValue(key, out int value))
                _relations[key] = value = FactionManager.GetRelationBetweenClans(_clans[a], _clans[b]);
            return value;
        }

        /// <summary>Compare both parties against the same third organization, once per enemy.</summary>
        private double Counter(string id, string[] target, double power)
        {
            double best = 0;
            foreach (var b in Targets.Where(b => b.LeaderClanId != target[0]))
            {
                var enemy = _store.Members(b);
                double Hostility(string[] side) => CounterBlocAlignmentModel.Hostility(Relation(side[0], enemy[0]),
                    side.SelectMany(a => enemy.Select(e => Relation(a,e))).ToArray());
                double applicant = Hostility(new[] { id });
                if (applicant > 0)
                    best = Math.Max(best, CounterBlocAlignmentModel.Alignment(applicant, Hostility(target), power, enemy.Sum(Share)));
            }
            return best;
        }

        /// <summary>Check only ordinary vacancies. Missing configuration is distinct from zero vacancies.</summary>
        private double Office(string id, string leader)
        {
            if (_kingdom.RulingClan != _clans[leader]) return 0;
            if (_offices.TryGetValue(id, out double cached)) return cached;
            var behavior = Campaign.Current.GetCampaignBehavior<HeroOfficeBehavior>();
            if (behavior == null || behavior != HeroOfficeBehavior.Current ||
                !OfficeConfigManager.Instance.TryGet(_kingdom, out var config) || config == null) return double.NaN;
            double best = 0;
            foreach (OfficeType type in Enum.GetValues(typeof(OfficeType)))
            {
                if (type == OfficeType.Marshal) continue;
                int limit = OfficeRules.GetOfficeLimit(_kingdom, type);
                if (limit <= 0) continue;
                int occupied = behavior.GetAssignments(_kingdom, type).Count();
                if (occupied >= limit) continue;
                var heroes = _kingdom.Clans.SelectMany(c => c.AliveLords).Distinct().Where(h => h != null &&
                    behavior.GetAssignment(h) == null && OfficeRules.IsEligible(h, _kingdom, type)).ToArray();
                best = Math.Max(best, BlocBenefitModel.Office(true, limit, occupied,
                    heroes.Count(h => h.Clan == _clans[id]), heroes.Length, Relation(id, leader)));
            }
            return _offices[id] = best;
        }

        /// <summary>Run both decisions afresh on the supplied roster, including at the service boundary.</summary>
        private bool Recheck(string id, string[] roster, out BlocDecisionResult decision)
        {
            // Membership writes must see current relations and vacancies even if earlier candidates were cached.
            _relations.Clear();
            _offices.Remove(id);
            decision = Decide(id, roster);
            return decision.Accepted;
        }

        /// <summary>Eligibility precedes native relations. No decision is retained as authorization to mutate.</summary>
        private BlocDecisionResult Decide(string id, string[] roster)
        {
            if (!_store.Independent(id)) return new BlocDecisionResult().Finish("AlreadyMember");
            if (!_clans.ContainsKey(id) || roster.Any(x => !_clans.ContainsKey(x)))
                return new BlocDecisionResult().Finish("DifferentKingdom");
            if (!Eligible(id) || !roster.All(Eligible)) return new BlocDecisionResult().Finish("ApplicantNotEligible");

            Tuple<int,bool> Traits(string other)
            {
                var a = _clans[id].Leader;
                var b = _clans[other].Leader;
                if (a?.CharacterObject == null || b?.CharacterObject == null) return null;
                return Tuple.Create(HeroHelper.NPCPersonalityClashWithNPC(a,b), HeroHelper.NPCPoliticalDifferencesWithNPC(a,b));
            }
            var result = BlocJoinWillingnessModel.Evaluate(id, roster, x => Relation(id,x), Traits, Share,
                () => Holdings(_clans[id]), () => Office(id, roster[0]), power => Counter(id, roster, power));
            if (result.BenefitReason != null)
            {
                result.DemandBands = string.Join("/", new[] { id }.Concat(roster).Select(x => BlocBenefitModel.Demand(Holdings(_clans[x]))));
                BlocAdmissionWillingnessModel.Evaluate(result);
            }
            _log.Decision(_kingdom, _clans[id], _clans[roster[0]], roster.Length, result,
                result.Conflict == null ? null : _clans[result.Conflict]);
            return result;
        }

        /// <summary>Found with a consenting partner, then compare remaining targets in a single benefit category.</summary>
        internal void Run(ref int sequence, int week)
        {
            string kingdom = _kingdom.StringId;
            var results = new List<string>();
            // Count the initial pair evaluation only. The mandatory pre-write recheck is not another invitation.
            BlocDecisionResult Assess(string id, string[] roster)
            {
                var result = Decide(id, roster);
                results.Add(result.Reason);
                return result;
            }
            var founders = Free.Where(CanFound).OrderByDescending(Share)
                .ThenByDescending(x => _clans[x].Influence).ThenByDescending(x => _clans[x].Tier)
                .ThenBy(x => x, StringComparer.Ordinal).ToArray();
            foreach (var leader in founders)
            {
                if (!_store.Independent(leader)) continue;
                if (!_store.HasRoom(kingdom)) { _log.Skip(_kingdom, _clans[leader], "BlocLimitReached"); break; }
                var candidates = Free.Where(x => x != leader).Select(x => new { Id = x, D = Assess(x, new[] { leader }) })
                    .Where(x => x.D.Accepted).OrderByDescending(x => x.D.Relation).ThenByDescending(x => x.D.Counter)
                    .ThenByDescending(x => x.D.Applicant).ThenBy(x => x.Id, StringComparer.Ordinal);
                foreach (var candidate in candidates)
                {
                    var id = candidate.Id;
                    BlocDecisionResult verified = null;
                    if (!_store.TryCreateBloc(kingdom, leader, id, CampaignTime.Now, ref sequence, Eligible, CanFound,
                        roster => Recheck(id, roster, out verified))) continue;
                    _log.Change(_kingdom, _clans[id], _clans[leader], "BlocCreated", decision: verified);
                    break;
                }
                if (_store.Independent(leader)) _log.Skip(_kingdom, _clans[leader], "FoundingMemberNotFound");
            }

            foreach (var id in Free.OrderBy(x => x, StringComparer.Ordinal).ToArray())
            {
                var choices = Targets.Select(b => new { Bloc = b, D = Assess(id, _store.Members(b)) })
                    .Where(x => x.D.Accepted).ToArray();
                if (choices.Length == 0) continue;
                bool fief = Holdings(_clans[id]) == 0 && choices.Any(x => x.D.Fief >= PoliticalBlocRules.Benefit);
                bool office = choices.Any(x => x.D.Office >= PoliticalBlocRules.Benefit);
                bool counter = choices.Any(x => x.D.Counter >= PoliticalBlocRules.Benefit);
                double Priority(BlocDecisionResult d) => fief ? d.Fief : office ? d.Office : counter ? d.Counter : d.Fief;
                foreach (var choice in choices.OrderByDescending(x => Priority(x.D)).ThenByDescending(x => x.D.Relation)
                    .ThenByDescending(x => x.D.Power).ThenBy(x => x.Bloc.BlocId, StringComparer.Ordinal))
                {
                    BlocDecisionResult verified = null;
                    if (!_store.TryJoinBloc(choice.Bloc, kingdom, id, CampaignTime.Now, Eligible,
                        roster => Recheck(id, roster, out verified))) continue;
                    _log.Change(_kingdom, _clans[id], _clans[choice.Bloc.LeaderClanId], "ClanJoinedBloc", decision: verified);
                    break;
                }
            }
            var groups = Targets.OrderBy(b => b.BlocId, StringComparer.Ordinal)
                .Select(b => string.Join(" / ", _store.Members(b).Select(x => _clans[x].Name.ToString()))).ToArray();
            _log.Summary(_kingdom, week, founders.Length, Free.Count(), groups, results);
        }
    }
}
