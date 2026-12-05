// Settlement allocation policy. Native decisions and clans own the input state.
using System;
using System.Collections.Generic;
using ModifiedPolitics.ClanCooperation.Domain;
using ModifiedPolitics.ClanCooperation.Models;
using ModifiedPolitics.SettlementAllocation.Domain;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal sealed class SettlementAllocationModel
    {
        private const int LightInfluence = 20;
        private const int StrongInfluence = 60;
        private const int FullInfluence = 100;
        private readonly ClanCooperationModel _cooperation = new ClanCooperationModel();

        /// <summary>Includes the ruling clan and any excluded former owner who can still vote.</summary>
        internal IEnumerable<Clan> GetEligibleVoters(SettlementClaimantDecision decision) =>
            decision.Kingdom.Clans.Where(clan => clan.Kingdom == decision.Kingdom &&
                !clan.IsUnderMercenaryService && !clan.IsEliminated && clan.Leader?.IsDead == false);

        /// <summary>Computes the upper bound without reserving or spending native influence.</summary>
        internal float CalculateClaimBudget(Clan clan, Settlement settlement) =>
            Math.Max(0f, clan.Influence) * 0.1f;

        /// <summary>Draws once per eligible AI clan and records exactly one vote per eligible AI voter.</summary>
        internal SettlementElectionResult CalculateElection(SettlementClaimantDecision decision, PlayerClaimState? playerClaim, bool interactive)
        {
            var eligible = GetEligibleClans(decision).Distinct().ToArray();
            var voters = GetEligibleVoters(decision).Distinct().ToArray();
            var player = Clan.PlayerClan;
            var claimants = eligible.Where(clan => clan == player
                ? playerClaim == PlayerClaimState.Claim
                : WantsSettlement(clan, decision.Settlement)).ToArray();
            var claimantSet = new HashSet<Clan>(claimants);
            var votes = voters.Where(clan => clan != player).Select(clan => claimantSet.Contains(clan)
                ? MatchTier(decision, clan, clan, CalculateClaimBudget(clan, decision.Settlement))
                : DetermineSupport(decision, clan, claimants)).ToArray();
            return new SettlementElectionResult(decision, eligible, voters, claimants, votes, interactive && claimants.Length != 0 && voters.Contains(player));
        }

        /// <summary>Chooses the strongest positive relation with ordinal clan IDs breaking ties.</summary>
        internal ClanVote DetermineSupport(SettlementClaimantDecision decision, Clan voter, IReadOnlyList<Clan> claimants)
        {
            Clan target = null;
            float best = 0f;
            foreach (var claimant in claimants)
            {
                float score = _cooperation.CalculateCooperationScore(voter, claimant, ClanCooperationType.SettlementAllocation);
                if (score > best || (score == best && target != null &&
                    string.CompareOrdinal(claimant.StringId, target.StringId) < 0))
                {
                    target = claimant;
                    best = score;
                }
            }

            if (target == null)
                return new ClanVote(voter, null, 0, 0, best);

            return MatchTier(decision, voter, target, best >= 70f ? FullInfluence : best >= 40f ? StrongInfluence : LightInfluence, best);
        }

        /// <summary>Matches willingness and available influence to the highest payable tier.</summary>
        private static ClanVote MatchTier(SettlementClaimantDecision decision, Clan voter, Clan target, float budget, float? score = null)
        {
            float? claimBudget = score.HasValue ? (float?)null : budget;
            int desired = budget >= FullInfluence ? 3 : budget >= StrongInfluence ? 2 : budget >= LightInfluence ? 1 : 0;
            for (int weight = desired; weight > 0; weight--)
            {
                int cost = decision.GetInfluenceCostOfSupport(voter, SettlementResolutionModel.Weight(weight));
                if (voter.Influence >= cost)
                    return new ClanVote(voter, target, cost, weight, score, claimBudget);
            }

            return new ClanVote(voter, score.HasValue ? null : target, 0, 0, score, claimBudget);
        }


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
