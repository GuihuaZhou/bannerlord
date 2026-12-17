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

        /// <summary>All eligible clans, including the player, share the same denominator for the whole week.</summary>
        internal PoliticalBlocAiCoordinator(Kingdom k, PoliticalBlocService store, PoliticalBlocDiagnostics log)
        {
            _kingdom = k;
            _store = store;
            _log = log;
            _clans = k.Clans.Where(c => Valid(c, k)).ToDictionary(c => c.StringId);
            _power = ClanPoliticalPowerSnapshot.CaptureCurrent(_clans.Values.OrderBy(c => c.StringId, StringComparer.Ordinal),
                new SettlementClaimValueModel().CalculateSettlementEconomicValue);
        }

        /// <summary>Capture scalar observations, never native objects. Do not mix a changed kingdom with an old denominator.</summary>
        private BlocInputs Capture(int week)
        {
            var x = new BlocInputs { Week = week, Kingdom = _kingdom.StringId, Name = _kingdom.Name.ToString(),
                Player = Clan.PlayerClan?.StringId, Ruler = _kingdom.RulingClan?.StringId };
            if (!new HashSet<Clan>(_kingdom.Clans.Where(c => Valid(c, _kingdom))).SetEquals(_clans.Values))
            {
                x.Error = "PoliticalPowerSnapshotUnavailable:rosterChanged";
                return x;
            }
            var active = new HashSet<string>(_store.Active.Where(b => b.KingdomId == x.Kingdom).SelectMany(_store.Members));
            foreach (var c in _clans.Values)
            {
                int n = Holdings(c);
                string id = c.StringId;
                x.Clans.Add(id, new BlocClan { Id = id, Name = c.Name.ToString(), Holdings = n, Tier = c.Tier,
                    Influence = c.Influence, SharePct = _power.Share(c), Cooldown = _store.Remaining(id),
                    Founder = c != Clan.PlayerClan && Founder(c.Tier, c.Influence, n),
                    Opaque = !_store.Independent(id) && !active.Contains(id) });
            }
            foreach (var a in _clans.Values)
            foreach (var b in _clans.Values)
            {
                if (a == b) continue;
                try
                {
                    if (a.Leader?.CharacterObject == null || b.Leader?.CharacterObject == null)
                    {
                        x.Error = "TraitUnavailable:" + a.Name + "/" + b.Name;
                        return x;
                    }
                    x.Observe(a.StringId, b.StringId, FactionManager.GetRelationBetweenClans(a,b),
                        HeroHelper.NPCPersonalityClashWithNPC(a.Leader,b.Leader),
                        HeroHelper.NPCPoliticalDifferencesWithNPC(a.Leader,b.Leader));
                }
                catch (Exception ex)
                {
                    x.Error = $"PairDataUnavailable:{a.Name}/{b.Name}/{ex.GetType().Name}";
                    return x;
                }
            }
            try { CaptureOffices(x); }
            catch (Exception ex) { x.Error = "OfficeUnavailable:" + ex.GetType().Name; }
            return x;
        }

        /// <summary>Count unique eligible unassigned heroes kingdom-wide, including candidates outside the target roster.</summary>
        private void CaptureOffices(BlocInputs x)
        {
            var behavior = Campaign.Current.GetCampaignBehavior<HeroOfficeBehavior>();
            if (behavior == null || behavior != HeroOfficeBehavior.Current ||
                !OfficeConfigManager.Instance.TryGet(_kingdom, out var config) || config == null)
            {
                x.Error = "OfficeUnavailable:configuration";
                return;
            }
            foreach (OfficeType type in Enum.GetValues(typeof(OfficeType)))
            {
                if (type == OfficeType.Marshal) continue;
                var o = new BlocOffice { Type = type.ToString(), Limit = OfficeRules.GetOfficeLimit(_kingdom, type),
                    Occupied = behavior.GetAssignments(_kingdom, type).Count() };
                x.Offices.Add(o);
                if (o.Limit <= 0) continue;
                foreach (var group in _kingdom.Clans.SelectMany(c => c.AliveLords).Distinct().Where(h => h != null &&
                    behavior.GetAssignment(h) == null && OfficeRules.IsEligible(h, _kingdom, type)).GroupBy(h => h.Clan.StringId))
                    o.Counts.Add(group.Key, group.Count());
            }
        }

        /// <summary>Only elapsed campaign time measures membership. The engine requests fresh observations inside approval.</summary>
        internal void Run(ref int sequence, int week)
        {
            var now = CampaignTime.Now;
            double elapsed = Campaign.Current.Models.CampaignTimeModel.CampaignStartTime.ElapsedDaysUntilNow;
            var engine = new BlocWeeklyEngine(_store, () => Capture(week),
                (b,id) => _store.Joined(b,id).ElapsedDaysUntilNow / (double)CampaignTime.DaysInWeek, _log);
            engine.Run(ref sequence, now, elapsed / CampaignTime.DaysInWeek);
        }
    }
}
