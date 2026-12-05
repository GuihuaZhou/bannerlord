// Settlement allocation workflow. The kingdom owns pending decisions and the behavior owns claims.
using System.Linq;
using System.Collections.Generic;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using TaleWorlds.CampaignSystem.Settlements;
using ModifiedPolitics.SettlementAllocation.Behaviors;
using ModifiedPolitics.SettlementAllocation.Models;
using ModifiedPolitics.SettlementAllocation.Patches;
using ModifiedPolitics.SettlementAllocation.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Coordinators
{
    internal sealed class SettlementAllocationCoordinator
    {
        // Controlled development builds only, until formal elections can finish.
#if SETTLEMENT_ALLOCATION_PHASE_ONE_TEST
        private static readonly bool EnablePhaseOneTakeover = true;
#else
        private static readonly bool EnablePhaseOneTakeover = false;
#endif
        private readonly HashSet<Settlement> _adding = new HashSet<Settlement>();
        private readonly SettlementAllocationBehavior _behavior;
        private readonly SettlementAllocationModel _model = new SettlementAllocationModel();
        private readonly SettlementAllocationService _service = new SettlementAllocationService();

        internal SettlementAllocationCoordinator(SettlementAllocationBehavior behavior)
        {
            _behavior = behavior;
        }

        internal static SettlementAllocationCoordinator Current =>
            Campaign.Current?.GetCampaignBehavior<SettlementAllocationBehavior>()?.Coordinator;

        internal bool IsEnabled => EnablePhaseOneTakeover && SettlementAllocationPatches.IsReady;

        /// <summary>Recognizes the exact native allocation decision in a controlled campaign.</summary>
        internal bool Handles(KingdomDecision decision)
        {
            return IsEnabled && decision?.GetType() == typeof(SettlementClaimantDecision);
        }

        /// <summary>Prevents duplicate proposals before the native charge and during proposal callbacks.</summary>
        internal bool TryBeginAddition(Kingdom kingdom, SettlementClaimantDecision decision)
        {
            if (kingdom.UnresolvedDecisions.OfType<SettlementClaimantDecision>()
                .Any(existing => existing.Settlement == decision.Settlement))
                return false;

            return _adding.Add(decision.Settlement);
        }

        /// <summary>Releases admission after native publication and queue insertion have returned.</summary>
        internal void EndAddition(Kingdom kingdom, SettlementClaimantDecision decision)
        {
            _adding.Remove(decision.Settlement);
            if (kingdom.UnresolvedDecisions.Contains(decision))
                SettlementAllocationDiagnostics.Queued(decision);
        }

        /// <summary>Returns a stable objective reason without invoking native election scoring.</summary>
        internal string GetCancellationReason(SettlementClaimantDecision decision)
        {
            return _model.GetCancellationReason(decision);
        }

        /// <summary>Cancels invalid decisions from a snapshot because native callbacks can change the list.</summary>
        internal void CancelInvalidDecisions(Kingdom kingdom)
        {
            if (!IsEnabled)
                return;

            foreach (var decision in kingdom.UnresolvedDecisions.OfType<SettlementClaimantDecision>().ToArray())
            {
                if (!Handles(decision) || !kingdom.UnresolvedDecisions.Contains(decision))
                    continue;

                var reason = GetCancellationReason(decision);
                if (reason == null)
                    continue;

                _service.Cancel(decision, () => _behavior.ClearClaimStateIfNoDecision(decision));
                SettlementAllocationDiagnostics.Cancelled(decision, reason);
            }
        }
    }
}
