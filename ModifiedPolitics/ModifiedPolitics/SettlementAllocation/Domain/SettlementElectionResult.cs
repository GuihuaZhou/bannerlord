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
            Clan[] eligibleVoters, Clan[] claimants, ClanVote[] votes, bool requiresPlayerVote, SettlementClaimEvaluation[] evaluations, ClanPoliticalPowerSnapshot power, SettlementCooperation[] cooperation, Clan preparedRuler = null)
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

        /// <summary>Retains a pending player seed separately; confirmed ballots remain the only settlement input.</summary>
        internal SettlementElectionResult(SettlementClaimantDecision decision, Clan[] eligibleClans,
            Clan[] eligibleVoters, Clan[] claimants, ClanVote[] votes, bool requiresPlayerVote, SettlementClaimEvaluation[] evaluations,
            ClanPoliticalPowerSnapshot power, SettlementCooperation[] cooperation, Clan preparedRuler,
            ClanVote preparedPlayerVote, SettlementCooperationResult simulation)
            : this(decision, eligibleClans, eligibleVoters, claimants, votes, requiresPlayerVote, evaluations, power, cooperation, preparedRuler)
        {
            PreparedPlayerVote = preparedPlayerVote;
            Simulation = simulation;
            TotalVotes = votes.Sum(vote => vote.VoteWeight) + (requiresPlayerVote ? preparedPlayerVote?.VoteWeight ?? 0 : 0);
            int highest = claimants.Select(GetVoteCount).DefaultIfEmpty().Max();
            HighestVoteClans = Array.AsReadOnly(claimants.Where(clan => highest > 0 && GetVoteCount(clan) == highest).ToArray());
        }

        // Formal meetings are election snapshots, never live references to the membership ledger.
        internal FiefCouncil[] Councils { get; private set; } = Array.Empty<FiefCouncil>();
        internal bool HasCouncilVote(Clan voter) => Councils.Any(m => m.Votes.Any(v => v.Voter == voter));

        /// <summary>Attach the meeting snapshots before publishing the election to the coordinator cache.</summary>
        internal SettlementElectionResult WithCouncils(FiefCouncil[] meetings)
        {
            Councils = meetings;
            return this;
        }

        internal ClanVote PreparedPlayerVote { get; }
        internal SettlementCooperationResult Simulation { get; }
        internal IEnumerable<ClanVote> DisplayVotes => RequiresPlayerVote && PreparedPlayerVote != null
            ? Votes.Concat(new[] { PreparedPlayerVote }) : Votes;

        internal ClanPoliticalPowerSnapshot Power { get; }
        internal IReadOnlyList<SettlementCooperation> Cooperation { get; }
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
        internal SettlementElectionResult WithPlayerVote(ClanVote vote)
        {
            if (!RequiresPlayerVote || !EligibleVoters.Contains(vote.Voter) || Votes.Any(old => old.Voter == vote.Voter) ||
                (PreparedPlayerVote != null && PreparedPlayerVote.Voter != vote.Voter) || !MatchesPreparedVote(vote.Target, vote.VoteWeight, vote.Influence))
                throw new InvalidOperationException("InvalidPlayerVoteSubmission");
            return new SettlementElectionResult(Decision, EligibleClans.ToArray(), EligibleVoters.ToArray(),
                ClaimantClans.ToArray(), Votes.Concat(new[] { vote }).ToArray(), false, AiClaimEvaluations.ToArray(), Power,
                Cooperation.ToArray(), PreparedRuler, PreparedPlayerVote, Simulation).WithCouncils(Councils);
        }

        /// <summary>Locks the applicant's exact quote and intent while leaving non-applicant manual voting unchanged.</summary>
        internal bool MatchesPreparedVote(Clan target, int weight, int price) => PreparedPlayerVote == null ||
            (PreparedPlayerVote.Target == target && PreparedPlayerVote.VoteWeight == weight && PreparedPlayerVote.Influence == price);

        /// <summary>Derives the tally directly from the immutable vote records.</summary>
        internal int GetVoteCount(Clan clan) => DisplayVotes.Where(vote => vote.Target == clan).Sum(vote => vote.VoteWeight);

        /// <summary>Returns the share as a percentage, including zero when nobody cast a weighted vote.</summary>
        internal float GetSupportRate(Clan clan) => TotalVotes == 0 ? 0f : 100f * GetVoteCount(clan) / TotalVotes;
    }
}
