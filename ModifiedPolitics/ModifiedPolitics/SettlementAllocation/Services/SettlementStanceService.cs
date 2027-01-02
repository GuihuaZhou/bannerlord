// Derived political stances belong to one SettlementAllocationBehavior. Native queue
// membership owns occurrence lifetime. The negotiation journal alone owns obligations.
using System;
using System.Linq;
using System.Xml.Linq;
using ModifiedPolitics.PoliticalStances.Domain;
using ModifiedPolitics.PoliticalStances.Services;
using ModifiedPolitics.SettlementAllocation.Behaviors;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Models;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedPolitics.SettlementAllocation.Services
{
    internal sealed class SettlementStanceService
    {
        private readonly SettlementAllocationBehavior _behavior;
        private readonly PoliticalStanceCache _cache = new PoliticalStanceCache();
        private readonly SettlementAllocationModel _model = new SettlementAllocationModel();

        /// <summary>Subscribe once per journal, including across in-place save imports.</summary>
        internal SettlementStanceService(SettlementAllocationBehavior behavior)
        {
            _behavior = behavior;
            behavior.Negotiations.Journal.SupportChanged += RefreshIssues;
        }

        /// <summary>Public information never triggers evaluation or discloses a private score.</summary>
        internal PoliticalAttitude? Attitude(SettlementClaimantDecision decision, Clan owner, Clan target) =>
            _cache.Attitude<SettlementAllocationStance, Clan>(owner, s => s.Decision == decision, target);

        /// <summary>Forget derived data before loading any saved journal or schedule.</summary>
        internal void Reset() => _cache.Clear();

        /// <summary>Remove only this occurrence, even if the same site is already contested again.</summary>
        internal void End(SettlementClaimantDecision decision) =>
            _cache.Remove<SettlementAllocationStance>((_, s) => s.Decision == decision);

        /// <summary>Release all references to the fallen kingdom.</summary>
        internal void DestroyRealm(Kingdom kingdom) =>
            _cache.Remove<SettlementAllocationStance>((_, s) => s.Decision.Kingdom == kingdom);

        /// <summary>Owner changes within a realm need not signal loss.</summary>
        internal void CheckLoss(Settlement site) =>
            _cache.Remove<SettlementAllocationStance>((_, s) => s.Decision.Settlement == site && site.MapFaction != s.Decision.Kingdom);

        /// <summary>Native destruction fires before deactivation. Exclude the departing clan explicitly
        /// from observers, options, power and obligations, even when the native roster still includes it.</summary>
        internal void Depart(Clan clan, Kingdom realm)
        {
            foreach (var d in _cache.All<SettlementAllocationStance>().Select(s => s.Decision)
                .Where(d => d.Kingdom == realm).Distinct())
            {
                if (d.ProposerClan == clan) End(d);
                else Evaluate(d, true, clan, null);
            }
        }

        private XElement Issue(SettlementClaimantDecision d) =>
            _behavior.Negotiations.Journal.ActiveIssues.FirstOrDefault(i =>
                (string)i.Attribute("realm") == d.Kingdom.StringId && (string)i.Attribute("site") == d.Settlement.StringId);

        /// <summary>Refresh both superseded and incoming issues only after the final selection is published.</summary>
        private void RefreshIssues(string[] changed, string[] parties)
        {
            foreach (var d in _cache.All<SettlementAllocationStance>().Select(s => s.Decision).Distinct())
                if (changed.Contains((string)Issue(d)?.Attribute("id"))) Evaluate(d, true, null, parties);
        }

        /// <summary>Fill missing observers at formal entry. A roster change invalidates every comparison
        /// against the old candidate set. Never mutate ballots or block the native workflow on evaluation failure.</summary>
        internal void Ensure(SettlementClaimantDecision d, bool refresh = false) =>
            Evaluate(d, refresh, null, null);

        /// <summary>Only bilateral participants see a changed promise. Rebuild other observers
        /// only when their objective option set has changed or they have no formal assessment.</summary>
        private void Evaluate(SettlementClaimantDecision d, bool refresh, Clan departing, string[] parties)
        {
            try
            {
                if (!_behavior.Coordinator.Handles(d) || !d.Kingdom.UnresolvedDecisions.Contains(d) ||
                    _model.GetCancellationReason(d) != null)
                {
                    End(d);
                    return;
                }
                var voters = _model.GetEligibleVoters(d).Where(c => c != departing).Distinct().ToArray();
                var candidates = _model.GetEligibleClans(d).Where(c => c != departing).Distinct().ToArray();
                _cache.Remove<SettlementAllocationStance>((owner, s) => s.Decision == d && !voters.Contains(owner));
                bool Matches(SettlementAllocationStance stance) => stance.Decision == d;
                var pending = voters.Where(c =>
                {
                    var old = _cache.Find<SettlementAllocationStance>(c, Matches);
                    return old == null || (refresh && (parties == null || parties.Contains(c.StringId))) ||
                        !old.Options.Select(o => o.Target).SequenceEqual(candidates);
                }).ToArray();
                if (pending.Length == 0) return;

                var issue = Issue(d);
                string prefix = (string)issue?.Attribute("id") + ":";
                var support = issue == null ? Array.Empty<XElement>() : _behavior.Negotiations.Journal.Entries
                    .SelectMany(e => e.Elements("support"))
                    .Where(s => ((string)s.Attribute("meeting")).StartsWith(prefix, StringComparison.Ordinal) &&
                        voters.Any(c => c.StringId == (string)s.Attribute("voter")) &&
                        candidates.Any(c => c.StringId == (string)s.Attribute("candidate")) &&
                        _behavior.Negotiations.Valid(s.Parent)).ToArray();
                var evaluate = SettlementStanceModel.Capture(d, candidates, _model.CapturePower(d, voters), support);
                var now = CampaignTime.Now;
                bool logging = SettlementAllocationDiagnostics.LogStances(d);
                // Batch disk writes only. Publish a separate Debug record after each successful cache update.
                using var batch = logging && pending.Length > 1 ? ModLogger.BeginFileBatch() : null;
                foreach (var owner in pending)
                {
                    var trace = logging ? SettlementAllocationDiagnostics.BeginStance(d, owner) : null;
                    _cache.Ensure<SettlementAllocationStance>(owner, Matches,
                        old => new SettlementAllocationStance(d, now, evaluate(owner, trace), old), true);
                    trace?.Write();
                }
            }
            catch (Exception error)
            {
                End(d);
                SettlementAllocationDiagnostics.StanceFailed(d, error);
            }
        }
    }
}
