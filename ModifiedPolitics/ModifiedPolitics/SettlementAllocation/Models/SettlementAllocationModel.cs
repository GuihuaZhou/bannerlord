// Settlement allocation policy. Native decisions and clans own the input state.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.ClanCooperation.Models;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal sealed class SettlementAllocationModel
    {
        private readonly SettlementClaimValueModel _claimValue = new SettlementClaimValueModel();
        private readonly SettlementClaimApplicationModel _applications = new SettlementClaimApplicationModel();

        /// <summary>Includes the ruling clan and any excluded former owner who can still vote.</summary>
        internal IEnumerable<Clan> GetEligibleVoters(SettlementClaimantDecision decision) =>
            decision.Kingdom.Clans.Where(clan => clan.Kingdom == decision.Kingdom &&
                !clan.IsUnderMercenaryService && !clan.IsEliminated && clan.Leader?.IsDead == false);

        /// <summary>Freezes applications and fixed intents at formal entry, then runs one cached multi-round simulation.</summary>
        internal SettlementElectionResult CalculateElection(SettlementClaimantDecision decision, PlayerClaimState? playerClaim, bool interactive)
        {
            var eligible = GetEligibleClans(decision).Distinct().ToArray();
            var voters = GetEligibleVoters(decision).Distinct().ToArray();
            var player = Clan.PlayerClan;
            var values = new Dictionary<Settlement, float>();
            float EvaluateEconomy(Settlement site)
            {
                if (!values.TryGetValue(site, out float value))
                {
                    value = _claimValue.CalculateSettlementEconomicValue(site);
                    values.Add(site, value);
                }
                return value;
            }

            float economicValue = EvaluateEconomy(decision.Settlement);
            var power = voters.Length == 0 ? null : ClanPoliticalPowerSnapshot.Capture(voters, decision.Settlement,
                economicValue, EvaluateEconomy);
            var evaluations = eligible.Where(clan => clan != player).ToDictionary(clan => clan,
                clan => _applications.Evaluate(decision, clan, power));
            var claimants = eligible.Where(clan => clan == player
                ? playerClaim == PlayerClaimState.Claim
                : evaluations[clan].ShouldApply).ToArray();
            var claimantSet = new HashSet<Clan>(claimants);
            var ruler = decision.Kingdom.RulingClan;
            var votes = voters.Where(clan => clan != player).Select(clan =>
                claimantSet.Contains(clan) && evaluations[clan].Weight > 0 ? evaluations[clan].ToSelfVote() : new ClanVote(clan, null, 0, 0)).ToList();
            ClanVote fixedPlayer = interactive && claimantSet.Contains(player) && voters.Contains(player)
                ? SettlementVoteQuoteModel.HighestPayablePlayerVote(player, player.Influence,
                    weight => SettlementVoteQuoteModel.QuoteForCommitment(decision, player, weight)) : null;
            if (fixedPlayer != null) votes.Add(fixedPlayer);
            // An unattended applicant remains eligible without committing a paid player vote.
            else if (claimantSet.Contains(player)) votes.Add(new ClanVote(player, null, 0, 0));
            var remaining = voters.Where(clan => clan != player && clan != ruler)
                .OrderBy(clan => clan.StringId, StringComparer.Ordinal).ToArray();
            var cooperation = SettlementCooperationModel.Run(decision, remaining, claimants, power, votes.ToArray(),
                count => MBRandom.RandomInt(count));
            var remainingClaimants = cooperation.RemainingCandidates.ToArray();
            return new SettlementElectionResult(decision, eligible, voters, remainingClaimants,
                cooperation.Votes.Where(vote => vote.Voter != player || ruler == player).ToArray(),
                interactive && player != decision.Kingdom.RulingClan && remainingClaimants.Length != 0 && voters.Contains(player),
                eligible.Where(evaluations.ContainsKey).Select(clan => evaluations[clan]).ToArray(), power,
                cooperation.Decisions.ToArray(), ruler, fixedPlayer, cooperation);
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
