// Settlement allocation policy. Native decisions and clans own the input state.
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal sealed class SettlementAllocationModel
    {
        /// <summary>Checks objective cancellation conditions without scoring or drawing candidates.</summary>
        internal string GetCancellationReason(SettlementClaimantDecision decision)
        {
            if (decision.Kingdom.IsEliminated)
                return "KingdomEliminated";
            if (decision.ProposerClan.Kingdom != decision.Kingdom)
                return "ProposerLeftKingdom";
            if (!decision.IsAllowed())
                return "DecisionDisallowed";
            return decision.Settlement.MapFaction != decision.Kingdom ? "SettlementChangedKingdom" : null;
        }

        /// <summary>Uses the native initial eligibility rules before any shortlist scoring.</summary>
        internal IEnumerable<Clan> GetEligibleClans(SettlementClaimantDecision decision)
        {
            return decision.DetermineInitialCandidates()
                .OfType<SettlementClaimantDecision.ClanAsDecisionOutcome>()
                .Select(outcome => outcome.Clan);
        }

        /// <summary>Draw once per eligible AI clan when preparing a formal election.</summary>
        internal bool WantsSettlement(Clan clan, Settlement settlement)
        {
            return clan != Clan.PlayerClan && MBRandom.RandomFloat < 0.5f;
        }
    }
}
