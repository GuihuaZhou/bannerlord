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

        private const float PlayerClaimTimeoutDays = 3f;
        private const float ElectionMaxDelayDays = 3f;

        /// <summary>Applies the native candidate rules equally to the ruling clan and other player clans.</summary>
        internal bool RequiresPlayerClaimInquiry(SettlementClaimantDecision decision)
        {
            var player = Clan.PlayerClan;
            return player != null && player.Kingdom == decision.Kingdom && GetEligibleClans(decision).Contains(player);
        }

        /// <summary>Calculates the native trigger date for a newly opened claim window.</summary>
        internal CampaignTime GetClaimDeadline() => CampaignTime.DaysFromNow(PlayerClaimTimeoutDays);

        /// <summary>Draws the formal election date when the claim stage ends or is skipped.</summary>
        internal CampaignTime GetElectionTime() =>
            CampaignTime.DaysFromNow(MBRandom.RandomFloatRanged(1f, ElectionMaxDelayDays));

        /// <summary>Draw once per eligible AI clan when preparing a formal election.</summary>
        internal bool WantsSettlement(Clan clan, Settlement settlement)
        {
            return clan != Clan.PlayerClan && MBRandom.RandomFloat < 0.5f;
        }
    }
}
