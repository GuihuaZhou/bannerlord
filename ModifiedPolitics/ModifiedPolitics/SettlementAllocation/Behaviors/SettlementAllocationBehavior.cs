// Settlement allocation campaign lifecycle and authoritative player claim save state.
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.SettlementAllocation.Coordinators;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedPolitics.SettlementAllocation.Behaviors
{
    internal sealed class SettlementAllocationBehavior : CampaignBehaviorBase
    {
        private Dictionary<Settlement, PlayerClaimState> _playerClaimStates =
            new Dictionary<Settlement, PlayerClaimState>();

        public SettlementAllocationBehavior()
        {
            Coordinator = new SettlementAllocationCoordinator(this);
        }

        internal SettlementAllocationCoordinator Coordinator { get; }

        public override void RegisterEvents()
        {
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
            CampaignEvents.KingdomDecisionCancelled.AddNonSerializedListener(this, OnDecisionCancelled);
            CampaignEvents.KingdomDecisionConcluded.AddNonSerializedListener(this, OnDecisionConcluded);
        }

        /// <summary>Persists only player choices. Older saves start with an empty dictionary.</summary>
        public override void SyncData(IDataStore dataStore)
        {
            dataStore.SyncData("_modifiedPoliticsSettlementClaimStates", ref _playerClaimStates);
            _playerClaimStates ??= new Dictionary<Settlement, PlayerClaimState>();
        }

        /// <summary>Reads an existing choice without creating a pending record.</summary>
        internal bool TryGetClaimState(Settlement settlement, out PlayerClaimState state)
        {
            return _playerClaimStates.TryGetValue(settlement, out state);
        }

        /// <summary>Stores a choice against the settlement used by native decisions.</summary>
        internal void SetClaimState(Settlement settlement, PlayerClaimState state)
        {
            _playerClaimStates[settlement] = state;
        }

        /// <summary>Deletes choices after cancellation or when no matching decision remains.</summary>
        internal void ClearClaimState(Settlement settlement)
        {
            _playerClaimStates.Remove(settlement);
        }

        /// <summary>Retains the shared settlement key while a matching native decision still exists.</summary>
        internal void ClearClaimStateIfNoDecision(SettlementClaimantDecision decision)
        {
            if (Clan.PlayerClan?.Kingdom?.UnresolvedDecisions.OfType<SettlementClaimantDecision>()
                .Any(other => other.Settlement == decision.Settlement) != true)
                ClearClaimState(decision.Settlement);
        }

        private void OnDecisionCancelled(KingdomDecision decision, bool isPlayerInvolved)
        {
            if (Coordinator.Handles(decision))
                ClearClaimStateIfNoDecision((SettlementClaimantDecision)decision);
        }

        private void OnDecisionConcluded(KingdomDecision decision, DecisionOutcome outcome, bool isPlayerInvolved)
        {
            if (Coordinator.Handles(decision))
                ClearClaimStateIfNoDecision((SettlementClaimantDecision)decision);
        }

        private void OnDailyTick()
        {
            if (!Coordinator.IsEnabled)
                return;

            foreach (var kingdom in Kingdom.All)
                Coordinator.CancelInvalidDecisions(kingdom);

            var playerKingdom = Clan.PlayerClan?.Kingdom;
            foreach (var settlement in _playerClaimStates.Keys.ToArray())
            {
                if (playerKingdom?.UnresolvedDecisions.OfType<SettlementClaimantDecision>()
                    .Any(decision => decision.Settlement == settlement) != true)
                    ClearClaimState(settlement);
            }
        }
    }
}
