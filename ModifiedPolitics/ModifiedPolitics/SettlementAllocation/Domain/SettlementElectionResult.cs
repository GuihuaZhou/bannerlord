// A campaign-local read-only snapshot derived from the native decision and calculated votes.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.ClanCooperation.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Domain
{
    internal sealed class SettlementElectionResult
    {
        internal SettlementElectionResult(SettlementClaimantDecision decision, Clan[] eligibleClans,
            Clan[] eligibleVoters, Clan[] claimants, ClanVote[] votes, bool requiresPlayerVote, SettlementClaimEvaluation[] evaluations, ClanPoliticalPowerSnapshot power, SettlementCooperationVote[] cooperation, Clan preparedRuler = null)
        {
            Decision = decision;
            PreparedRuler = preparedRuler ?? decision?.Kingdom?.RulingClan;
            Power = power;
            Cooperation = Array.AsReadOnly(cooperation.ToArray());
            AiClaimEvaluations = Array.AsReadOnly(evaluations.ToArray());
            EligibleClans = Array.AsReadOnly(eligibleClans.ToArray());
            EligibleVoters = Array.AsReadOnly(eligibleVoters.ToArray());
            ClaimantClans = Array.AsReadOnly(claimants.ToArray());
            NonClaimantClans = Array.AsReadOnly(eligibleClans.Except(claimants).ToArray());
            Votes = Array.AsReadOnly(votes.ToArray());
            RequiresPlayerVote = requiresPlayerVote;
            TotalVotes = votes.Sum(vote => vote.VoteWeight);
            int highest = claimants.Select(GetVoteCount).DefaultIfEmpty().Max();
            HighestVoteClans = Array.AsReadOnly(claimants.Where(clan => highest > 0 && GetVoteCount(clan) == highest).ToArray());
        }

        internal ClanPoliticalPowerSnapshot Power { get; }
        internal IReadOnlyList<SettlementCooperationVote> Cooperation { get; }
        internal Clan PreparedRuler { get; }
        internal SettlementClaimantDecision Decision { get; }
        internal IReadOnlyList<Clan> EligibleClans { get; }
        internal IReadOnlyList<Clan> EligibleVoters { get; }
        internal IReadOnlyList<Clan> ClaimantClans { get; }
        internal IReadOnlyList<Clan> NonClaimantClans { get; }
        internal IReadOnlyList<SettlementClaimEvaluation> AiClaimEvaluations { get; }
        internal IReadOnlyList<ClanVote> Votes { get; }
        internal bool RequiresPlayerVote { get; }
        internal int TotalVotes { get; }
        internal IReadOnlyList<Clan> HighestVoteClans { get; }
        internal Clan RecommendedClan => !RequiresPlayerVote && HighestVoteClans.Count == 1 ? HighestVoteClans[0] : null;

        /// <summary>Adds the confirmed player vote to the existing immutable AI tally.</summary>
        internal SettlementElectionResult WithPlayerVote(ClanVote vote) =>
            new SettlementElectionResult(Decision, EligibleClans.ToArray(), EligibleVoters.ToArray(),
                ClaimantClans.ToArray(), Votes.Concat(new[] { vote }).ToArray(), false, AiClaimEvaluations.ToArray(), Power, Cooperation.ToArray(), PreparedRuler);

        /// <summary>Derives the tally directly from the immutable vote records.</summary>
        internal int GetVoteCount(Clan clan) => Votes.Where(vote => vote.Target == clan).Sum(vote => vote.VoteWeight);

        /// <summary>Returns the share as a percentage, including zero when nobody cast a weighted vote.</summary>
        internal float GetSupportRate(Clan clan) => TotalVotes == 0 ? 0f : 100f * GetVoteCount(clan) / TotalVotes;
    }
}
