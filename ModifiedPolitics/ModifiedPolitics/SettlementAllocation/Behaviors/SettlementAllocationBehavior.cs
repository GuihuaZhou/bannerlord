// Settlement allocation campaign lifecycle and authoritative player claim save state.
using System;
using System.Collections.Generic;
using ModifiedPolitics.SettlementAllocation.Notifications;
using ModifiedPolitics.SettlementAllocation.Persistence;
using ModifiedPolitics.SettlementAllocation.Services;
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
            Negotiations = new FiefAgreementService(this);
            Coordinator = new SettlementAllocationCoordinator(this);
            Stances = new SettlementStanceService(this);
        }

        internal SettlementAllocationCoordinator Coordinator { get; }
        internal FiefSchedule Schedule { get; } = new FiefSchedule();
        internal CouncilArchive Councils { get; } = new CouncilArchive();
        internal FiefAgreementService Negotiations { get; }
        internal SettlementStanceService Stances { get; }

        internal event Action<SettlementClaimMapNotification> ClaimNoticeEnded;


        /// <summary>Notifies live map items before the service clears any remaining native notice.</summary>
        internal void NotifyClaimNoticeEnded(SettlementClaimMapNotification notice) => ClaimNoticeEnded?.Invoke(notice);

        public override void RegisterEvents()
        {
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, Coordinator.Tick);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, ProcessCouncilPayments);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, Coordinator.DailyMeetings);
            CampaignEvents.OnGameLoadFinishedEvent.AddNonSerializedListener(this, OnLoaded);
            CampaignEvents.KingdomDecisionCancelled.AddNonSerializedListener(this, OnDecisionCancelled);
            CampaignEvents.KingdomDecisionConcluded.AddNonSerializedListener(this, OnDecisionConcluded);
            CampaignEvents.OnClanChangedKingdomEvent.AddNonSerializedListener(this, (clan, oldRealm, newRealm, detail, show) =>
            {
                if (oldRealm != null && oldRealm != newRealm) Stances.Depart(clan, oldRealm);
            });
            CampaignEvents.OnClanDestroyedEvent.AddNonSerializedListener(this, clan => Stances.Depart(clan, clan.Kingdom));
            CampaignEvents.KingdomDestroyedEvent.AddNonSerializedListener(this, Stances.DestroyRealm);
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this,
                (site, open, owner, previous, capturer, detail) => Stances.CheckLoss(site));
        }

        private void ProcessCouncilPayments() => Negotiations.Process();

        /// <summary>Rebind saved identities only after native objects and schedule data are available.</summary>
        private void OnLoaded()
        {
            Coordinator.Tick();
            Negotiations.Process();
            foreach (var kingdom in Kingdom.All)
                foreach (var decision in kingdom.UnresolvedDecisions.OfType<SettlementClaimantDecision>())
                    if (Coordinator.Handles(decision)) Stances.Ensure(decision, true);
        }

        /// <summary>Preserve the original claim key. Legacy saves have no formal council commitments.</summary>
        public override void SyncData(IDataStore dataStore)
        {
            if (dataStore.IsLoading) { Stances.Reset(); Coordinator.ResetSessions(); Negotiations.ResetKingdom(); }
            dataStore.SyncData("_modifiedPoliticsSettlementClaimStates", ref _playerClaimStates);
            _playerClaimStates ??= new Dictionary<Settlement, PlayerClaimState>();
            Councils.Sync(dataStore);
            Schedule.Sync(dataStore);
            string agreements = dataStore.IsLoading ? null : Negotiations.Journal.Export();
            dataStore.SyncData("_modifiedPoliticsNegotiationAgreementsV1", ref agreements);
            if (dataStore.IsLoading) Negotiations.Journal.Import(agreements);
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
            Coordinator.EndNotice(settlement);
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
            if (decision is SettlementClaimantDecision ended) EndAllocation(ended, "DecisionCancelled");
            if (Coordinator.Handles(decision))
            {
                var allocation = (SettlementClaimantDecision)decision;
                Coordinator.ForgetElection(allocation);
                ClearClaimStateIfNoDecision(allocation);
            }
        }

        private void OnDecisionConcluded(KingdomDecision decision, DecisionOutcome outcome, bool isPlayerInvolved)
        {
            if (decision is SettlementClaimantDecision ended) EndAllocation(ended, "DecisionConcluded");
            if (Coordinator.Handles(decision))
            {
                var allocation = (SettlementClaimantDecision)decision;
                Coordinator.ForgetElection(allocation);
                ClearClaimStateIfNoDecision(allocation);
            }
        }

        /// <summary>Release the occurrence before journal or payment callbacks can trigger another refresh.</summary>
        private void EndAllocation(SettlementClaimantDecision decision, string reason)
        {
            Stances.End(decision);
            Negotiations.EndIssue(decision, reason);
            Coordinator.Meetings.Forget(decision);
            Councils.End(decision);
            Schedule.End(decision);
        }

        /// <summary>Clears saved claims that no longer belong to the player kingdom queue.</summary>
        internal void PruneOrphanedClaims()
        {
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
