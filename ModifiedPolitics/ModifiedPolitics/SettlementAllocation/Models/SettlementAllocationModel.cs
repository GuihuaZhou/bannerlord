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

        private readonly SettlementClaimValueModel _claimValue = new SettlementClaimValueModel();
        private readonly SettlementClaimApplicationModel _applications = new SettlementClaimApplicationModel();

        /// <summary>Includes the ruling clan and any excluded former owner who can still vote.</summary>
        internal IEnumerable<Clan> GetEligibleVoters(SettlementClaimantDecision decision) =>
            decision.Kingdom.Clans.Where(clan => clan.Kingdom == decision.Kingdom &&
                !clan.IsUnderMercenaryService && !clan.IsEliminated && clan.Leader?.IsDead == false);

        /// <summary>Evaluates each eligible AI clan once before assigning cooperation votes.</summary>
        internal SettlementElectionResult CalculateElection(SettlementClaimantDecision decision, PlayerClaimState? playerClaim, bool interactive)
        {
            var eligible = GetEligibleClans(decision).Distinct().ToArray();
            var voters = GetEligibleVoters(decision).Distinct().ToArray();
            var player = Clan.PlayerClan;
            float economicValue = _claimValue.CalculateSettlementEconomicValue(decision.Settlement);
            var evaluations = eligible.Where(clan => clan != player).ToDictionary(clan => clan,
                clan => _applications.Evaluate(decision, clan,
                    _claimValue.CalculateSettlementValueForClan(decision.Settlement, clan, economicValue)));
            var claimants = eligible.Where(clan => clan == player
                ? playerClaim == PlayerClaimState.Claim
                : evaluations[clan].ShouldApply).ToArray();
            var claimantSet = new HashSet<Clan>(claimants);
            var votes = voters.Where(clan => clan != player).Select(clan => claimantSet.Contains(clan)
                ? evaluations[clan].ToSelfVote()
                : DetermineSupport(decision, clan, claimants)).ToArray();
            return new SettlementElectionResult(decision, eligible, voters, claimants, votes,
                interactive && player != decision.Kingdom.RulingClan && claimants.Length != 0 && voters.Contains(player),
                eligible.Where(evaluations.ContainsKey).Select(clan => evaluations[clan]).ToArray());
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
            int desired = budget >= FullInfluence ? 3 : budget >= StrongInfluence ? 2 : budget >= LightInfluence ? 1 : 0;
            for (int weight = desired; weight > 0; weight--)
            {
                int cost = decision.GetInfluenceCostOfSupport(voter, SettlementResolutionModel.Weight(weight));
                if (voter.Influence >= cost)
                    return new ClanVote(voter, target, cost, weight, score);
            }

            return new ClanVote(voter, null, 0, 0, score);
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
            return GetEligibleVoters(decision).Where(clan => clan != decision.ClanToExclude);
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
    }
}
