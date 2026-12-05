// Settlement allocation mutations through native kingdom and campaign event APIs.
using System;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Services
{
    internal sealed class SettlementAllocationService
    {
        /// <summary>Removes the native decision before publishing its cancellation event.</summary>
        internal void Cancel(SettlementClaimantDecision decision, Action clearClaimState)
        {
            var kingdom = decision.Kingdom;
            bool playerInvolved = decision.DetermineChooser()?.Leader?.IsHumanPlayerCharacter == true
                || decision.DetermineSupporters().Any(supporter => supporter.IsPlayer);
            kingdom.RemoveDecision(decision);
            clearClaimState();
            CampaignEventDispatcher.Instance.OnKingdomDecisionCancelled(decision, playerInvolved);
        }
    }
}
