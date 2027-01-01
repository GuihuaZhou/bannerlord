// Settlement allocation policy. Native decisions and clans own the input state.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.ClanCooperation.Models;
using ModifiedPolitics.PoliticalBloc.Behaviors;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal sealed class SettlementAllocationModel
    {
        private readonly SettlementClaimValueModel _claimValue = new SettlementClaimValueModel();

        /// <summary>Share the same settlement valuation and voter power snapshot with read-only offer pricing.</summary>
        internal ClanPoliticalPowerSnapshot CapturePower(SettlementClaimantDecision decision, Clan[] voters)
        {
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
            return voters.Length == 0 ? null : ClanPoliticalPowerSnapshot.Capture(voters, decision.Settlement,
                economicValue, EvaluateEconomy);
        }

        /// <summary>Includes the ruling clan and any excluded former owner who can still vote.</summary>
        internal IEnumerable<Clan> GetEligibleVoters(SettlementClaimantDecision decision) =>
            decision.Kingdom.Clans.Where(clan => clan.Kingdom == decision.Kingdom &&
                !clan.IsUnderMercenaryService && !clan.IsEliminated && clan.Leader?.IsDead == false);

        /// <summary>Unattended deadlines never issue an offer, spend or accept on behalf of the player.</summary>
        internal SettlementElectionResult CalculateElection(SettlementClaimantDecision decision, PlayerClaimState? playerClaim,
            bool interactive, string saved)
        {
            SettlementElectionResult result = null;
            foreach (var prompt in Prepare(decision, playerClaim, interactive, saved, value => result = value))
                throw new InvalidOperationException("MissingCouncilInput");
            return result;
        }

        /// <summary>Capture the sovereign and ordinary applicants once. Interactive prompts resume the same calculation.</summary>
        internal IEnumerable<CouncilPrompt> Prepare(SettlementClaimantDecision decision, PlayerClaimState? playerClaim,
            bool interactive, string saved, Action<SettlementElectionResult> complete)
            => PrepareCore(decision, playerClaim, interactive, saved, complete, null, null);

        /// <summary>Prepare one interactive kingdom vote without committing intermediate ballots.</summary>
        internal IEnumerable<CouncilPrompt> PrepareKingdom(SettlementClaimantDecision decision, PlayerClaimState? playerClaim,
            Action<SettlementElectionResult> complete, KingdomCooperationControl control, Action<Clan> ruling)
            => PrepareCore(decision, playerClaim, true, null, complete, control, ruling);

        private IEnumerable<CouncilPrompt> PrepareCore(SettlementClaimantDecision decision, PlayerClaimState? playerClaim,
            bool interactive, string saved, Action<SettlementElectionResult> complete, KingdomCooperationControl control, Action<Clan> ruling)
        {
            var eligible = GetEligibleClans(decision).Distinct().ToArray();
            var voters = GetEligibleVoters(decision).Distinct().ToArray();
            var player = Clan.PlayerClan;
            var power = CapturePower(decision, voters);
            if (saved != null)
            {
                complete(Persistence.CouncilArchive.Restore(saved, decision, eligible, voters, power, interactive,
                    player, decision.Kingdom.RulingClan));
                yield break;
            }
            var evaluations = eligible.Where(clan => clan != player).ToDictionary(clan => clan,
                clan => SettlementInterestModel.EvaluateClaim(decision, clan, power));
            var claimants = eligible.Where(clan => clan == player
                ? playerClaim == PlayerClaimState.Claim
                : evaluations[clan].ShouldApply).ToArray();
            var claimantSet = new HashSet<Clan>(claimants);
            var ruler = decision.Kingdom.RulingClan;
            var votes = voters.Where(clan => clan != player).Select(clan =>
                claimantSet.Contains(clan) && evaluations[clan].Weight > 0 ? evaluations[clan].ToSelfVote() : new ClanVote(clan, null, 0, 0)).ToList();
            var rosters = Campaign.Current.GetCampaignBehavior<PoliticalBlocBehavior>()?.MeetingRosters(decision.Kingdom, voters)
                .ToArray() ?? Array.Empty<Clan[]>();
            ClanVote fixedPlayer = control == null && interactive && claimantSet.Contains(player) && voters.Contains(player) &&
                !rosters.Any(r => r.Contains(player))
                ? SettlementVoteCostModel.HighestPayablePlayerVote(player, player.Influence,
                    weight => SettlementVoteCostModel.QuoteForCommitment(decision, player, weight)) : null;
            if (fixedPlayer != null) votes.Add(fixedPlayer);
            // An unattended applicant remains eligible without committing a paid player vote.
            else if (claimantSet.Contains(player)) votes.Add(new ClanVote(player, null, 0, 0));
            var meetings = new List<FiefCouncil>();
            var members = new HashSet<Clan>();
            var nominees = new HashSet<Clan>();
            var restricted = new Dictionary<Clan, Clan>();
            foreach (var roster in rosters)
            {
                if (roster.Length == 0 || roster.Any(c => !members.Add(c)))
                    throw new InvalidOperationException("InvalidCouncilRoster");
                FiefCouncil council;
                ClanVote[] legacyOutcome = null;
                var lifecycle = Campaign.Current.GetCampaignBehavior<Behaviors.SettlementAllocationBehavior>()?.Schedule;
                if (lifecycle?.Has(decision) == true)
                {
                    council = lifecycle.Meeting(decision, roster[0].StringId, eligible, voters, power);
                    if (council == null)
                    {
                        // An unheld player-led meeting creates no faction restrictions in the kingdom vote.
                        foreach (var c in roster) members.Remove(c);
                        continue;
                    }
                }
                else
                {
                    council = new FiefCouncil
                    {
                        Chair = roster[0],
                        Trace = CouncilDiagnostics.Begin(decision.Kingdom),
                        Applicants = roster.Where(claimantSet.Contains).ToArray(),
                        Votes = roster.Select(c => votes.SingleOrDefault(v => v.Voter == c) ?? new ClanVote(c, null, 0, 0)).ToArray()
                    };
                    if (council.Applicants.Contains(player))
                        ApplyPrepaidVotes(decision, council, player);
                    var willingness = council.Applicants.ToDictionary(c => c, c => c == player
                        ? SettlementInterestModel.CalculateClaimWillingness(c, decision, power)
                        : evaluations[c].Willingness);
                    var model = new FiefCouncilModel(council, player, interactive, willingness,
                        SettlementCooperationModel.Capture(decision, council.Applicants, power), n => MBRandom.RandomInt(n),
                        c => c.Gold, FactionManager.GetRelationBetweenClans, FiefCouncilModel.Related);
                    foreach (var prompt in model.Convene()) yield return prompt;
                    var legacyCarried = council.KingdomVotes().ToArray();
                    if (council.Nominee == player && player != null && interactive)
                    {
                        var withdraw = new CouncilPrompt { Question = CouncilQuestion.Withdraw, PublicVotes = council.Votes,
                            Published = council.Agreements, Candidates = council.Applicants, Options = new object[] { false, true } };
                        yield return withdraw;
                        council.Withdrawn = (bool)withdraw.Answer;
                        if (council.Withdrawn) legacyCarried = council.KingdomVotes().ToArray();
                    }
                    else if (interactive && roster.Contains(player))
                    {
                        // Players choose explicitly. A carried pledge is fixed and internal ballots stay intact.
                        int index = Array.FindIndex(legacyCarried, v => v.Voter == player);
                        var options = new List<object> { legacyCarried[index] };
                        if (legacyCarried[index].VoteWeight == 0 && council.Nominee != null)
                            options.AddRange(model.ManualVotes(council.Nominee));
                        var result = new CouncilPrompt { Question = CouncilQuestion.Result, Subject = council.Nominee,
                            PublicVotes = council.Votes, Published = council.Agreements, Candidates = council.Applicants,
                            Options = options.ToArray() };
                        yield return result;
                        legacyCarried[index] = (ClanVote)result.Answer;
                    }

                    legacyOutcome = legacyCarried;
                }
                var carried = legacyOutcome ?? council.KingdomVotes().ToArray();
                if (council.Nominee != null && !council.Withdrawn)
                {
                    nominees.Add(council.Nominee);
                    foreach (var v in carried)
                        if (v.VoteWeight == 0 && v.Voter != council.Nominee && v.Voter != player)
                            restricted.Add(v.Voter, council.Nominee);
                }
                meetings.Add(council);
                votes.RemoveAll(v => roster.Contains(v.Voter));
                votes.AddRange(carried);
            }
            var loose = new FiefCouncil
            {
                Applicants = claimants,
                Votes = votes.Where(v => !members.Contains(v.Voter)).ToArray()
            };
            if (claimants.Contains(player))
            {
                ApplyPrepaidVotes(decision, loose, player);
                votes.RemoveAll(v => loose.Prepaid.Contains(v.Voter));
                votes.AddRange(loose.Votes.Where(v => loose.Prepaid.Contains(v.Voter)));
                claimants = claimants.Where(c => !loose.Prepaid.Contains(c)).ToArray();
            }
            // A completed meeting's nominee is authoritative even if the later kingdom scoring would not nominate it again.
            claimants = claimants.Where(c => !members.Contains(c) || nominees.Contains(c))
                .Concat(nominees.Where(eligible.Contains)).Distinct().ToArray();
            var liveClaimants = new HashSet<Clan>(claimants);
            for (int index = 0; index < votes.Count; index++)
                if (votes[index].VoteWeight > 0 && !liveClaimants.Contains(votes[index].Target))
                    votes[index] = new ClanVote(votes[index].Voter, null, 0, 0);
            var remaining = voters.Where(clan => clan != player && !loose.Prepaid.Contains(clan) && (!members.Contains(clan) && clan != ruler ||
                    nominees.Contains(clan) || restricted.ContainsKey(clan)))
                .OrderBy(clan => clan.StringId, StringComparer.Ordinal).ToArray();
            SettlementCooperationResult cooperation = null;
            if (control == null)
                cooperation = SettlementCooperationModel.Run(decision, remaining, claimants, power, votes.ToArray(),
                    count => MBRandom.RandomInt(count), nominees, restricted);
            else
            {
                if (!votes.Any(v => v.Voter == player)) votes.Add(new ClanVote(player, null, 0, 0));
                int playerIndex = votes.FindIndex(v => v.Voter == player);
                var carried = votes[playerIndex];
                if (carried.VoteWeight > 0)
                {
                    var payable = SettlementVoteCostModel.PayableTier(carried.VoteWeight, Math.Max(0, player.Influence),
                        weight => SettlementVoteCostModel.QuoteForCommitment(decision, player, weight));
                    votes[playerIndex] = new ClanVote(player, payable.Weight > 0 ? carried.Target : null, payable.Cost, payable.Weight);
                }
                foreach (var frame in SettlementCooperationModel.RunKingdomInteractiveRounds(remaining, claimants, votes.ToArray(),
                    SettlementCooperationModel.Capture(decision, claimants, power), count => MBRandom.RandomInt(count),
                    nominees, restricted, result => cooperation = result, player, control))
                {
                    if (frame.Reason == "RoundBoundary" &&
                        (frame.Rounds.Count >= SettlementCooperationModel.MaxRounds || frame.RemainingCandidates.Count <= 1)) continue;
                    yield return new CouncilPrompt { Question = CouncilQuestion.RoundBoundary, Round = frame.Rounds.Count,
                        PublicVotes = frame.Votes.ToArray(), Candidates = frame.RemainingCandidates.ToArray(),
                        Published = Array.Empty<CouncilOffer>(), Options = Array.Empty<object>() };
                }
            }
            var remainingClaimants = cooperation.RemainingCandidates.ToArray();
            foreach (var m in meetings)
                if (m.Nominee != null && !remainingClaimants.Contains(m.Nominee)) m.Withdrawn = true;
            bool manual = control == null && Campaign.Current.GetCampaignBehavior<Behaviors.SettlementAllocationBehavior>()?.Schedule.Has(decision) != true && interactive && player != ruler && remainingClaimants.Length != 0 && voters.Contains(player);
            if (control != null) fixedPlayer = null;
            else if (members.Contains(player))
                fixedPlayer = cooperation.Votes.Single(v => v.Voter == player);
            var election = new SettlementElectionResult(decision, eligible, voters, remainingClaimants,
                cooperation.Votes.Where(v => v.Voter != player || ruler == player || !manual).ToArray(),
                manual, eligible.Where(evaluations.ContainsKey).Select(clan => evaluations[clan]).ToArray(), power,
                cooperation.Decisions.ToArray(), ruler, fixedPlayer, cooperation).WithCouncils(meetings.ToArray());
            if (control != null && ruler == player)
            {
                var legal = SettlementResolutionModel.GetLegalRecipients(election, ruler).ToArray();
                var selectable = new SettlementResolutionModel().Preview(election, ruler)
                    .Where(row => row.Blocked == null).Select(row => row.Candidate).ToArray();
                var prompt = new CouncilPrompt { Question = CouncilQuestion.Tie, Round = cooperation.Rounds.Count,
                    PublicVotes = cooperation.Votes.ToArray(), Candidates = legal,
                    Published = Array.Empty<CouncilOffer>(), Options = selectable.Cast<object>().ToArray() };
                yield return prompt;
                ruling((Clan)prompt.Answer);
            }
            else if (control != null)
            {
                // Preview the same AI ruler calculation used by final settlement; no campaign resources are changed here.
                var plan = new SettlementResolutionModel().Calculate(election, ruler, null, out string failure);
                if (plan == null) throw new InvalidOperationException("KingdomRulingUnavailable: " + failure);
                var legal = SettlementResolutionModel.GetLegalRecipients(election, ruler).ToArray();
                yield return new CouncilPrompt { Question = CouncilQuestion.RulingResult, Round = cooperation.Rounds.Count,
                    Subject = plan.Recipient, PublicVotes = cooperation.Votes.ToArray(), Candidates = legal,
                    Published = Array.Empty<CouncilOffer>(), Options = new object[] { plan.Recipient } };
            }
            complete(election);
        }

        /// <summary>Run exactly one faction meeting. The caller publishes and settles its completed result once.</summary>
        internal IEnumerable<CouncilPrompt> Convene(SettlementClaimantDecision decision, PlayerClaimState? playerClaim,
            Clan[] roster, bool interactive, Action<FiefCouncil> finish, bool stepRounds = false, Action<FiefCouncilModel> bind = null)
        {
            var player = Clan.PlayerClan;
            var eligible = GetEligibleClans(decision).ToArray();
            var voters = GetEligibleVoters(decision).ToArray();
            var power = CapturePower(decision, voters);
            var evaluations = eligible.Where(c => c != player).ToDictionary(c => c,
                c => SettlementInterestModel.EvaluateClaim(decision, c, power));
            var claimantSet = new HashSet<Clan>(eligible.Where(c => c == player
                ? playerClaim == PlayerClaimState.Claim : evaluations[c].ShouldApply));
            var votes = voters.Where(c => c != player).Select(c => claimantSet.Contains(c) && evaluations[c].Weight > 0
                ? evaluations[c].ToSelfVote() : new ClanVote(c, null, 0, 0)).ToList();
            if (claimantSet.Contains(player))
                votes.Add(SettlementVoteCostModel.HighestPayablePlayerVote(player, player.Influence,
                    weight => SettlementVoteCostModel.QuoteForCommitment(decision, player, weight)));
            var council = new FiefCouncil
            {
                Chair = roster[0],
                Trace = CouncilDiagnostics.Begin(decision.Kingdom),
                Applicants = roster.Where(claimantSet.Contains).ToArray(),
                Votes = roster.Select(c => votes.SingleOrDefault(v => v.Voter == c) ?? new ClanVote(c, null, 0, 0)).ToArray()
            };
            if (council.Applicants.Contains(player))
                ApplyPrepaidVotes(decision, council, player);
            council.FixedPlayerOpening = true;
            council.StepRounds = stepRounds;
            var willingness = council.Applicants.ToDictionary(c => c, c => c == player
                ? SettlementInterestModel.CalculateClaimWillingness(c, decision, power)
                : evaluations[c].Willingness);
            var model = new FiefCouncilModel(council, player, interactive, willingness,
                SettlementCooperationModel.Capture(decision, council.Applicants, power), n => MBRandom.RandomInt(n),
                c => c.Gold, FactionManager.GetRelationBetweenClans, FiefCouncilModel.Related);
            bind?.Invoke(model);
            foreach (var prompt in model.Convene()) yield return prompt;
            var carried = council.KingdomVotes().ToArray();
            if (!stepRounds && council.Nominee == player && player != null && interactive)
            {
                var withdraw = new CouncilPrompt { Question = CouncilQuestion.Withdraw, Round = council.Rounds, PublicVotes = council.Votes,
                    Published = council.Agreements, Candidates = council.Applicants, Options = new object[] { false, true } };
                yield return withdraw;
                council.Withdrawn = (bool)withdraw.Answer;
                if (council.Withdrawn) carried = council.KingdomVotes().ToArray();
            }
            else if (!stepRounds && interactive && roster.Contains(player))
            {
                // Players choose explicitly. A carried pledge is fixed and internal ballots stay intact.
                int index = Array.FindIndex(carried, v => v.Voter == player);
                var options = new List<object> { carried[index] };
                if (carried[index].VoteWeight == 0 && council.Nominee != null)
                    options.AddRange(model.ManualVotes(council.Nominee));
                var result = new CouncilPrompt { Question = CouncilQuestion.Result, Round = council.Rounds, Subject = council.Nominee,
                    PublicVotes = council.Votes, Published = council.Agreements, Candidates = council.Applicants,
                    Options = options.ToArray() };
                yield return result;
                carried[index] = (ClanVote)result.Answer;
            }

            // The round-based meeting must retain the original vote for faction
            // relationship settlement; KingdomVotes projects the nomination later.
            if (!stepRounds && interactive && roster.Contains(player) && carried.Any(v => v.Voter == player))
            {
                var final = carried.Single(v => v.Voter == player);
                council.Votes = council.Votes.Select(v => v.Voter == player ? final : v).ToArray();
            }
            finish(council);
        }

        /// <summary>Apply agreements only to current co-members. Reprice influence at entry, falling back to
        /// the highest affordable tier up to the signed weight. A gift never authorizes an overdraft.</summary>
        private static void ApplyPrepaidVotes(SettlementClaimantDecision decision, FiefCouncil council, Clan player)
        {
            var archive = Campaign.Current.GetCampaignBehavior<Behaviors.SettlementAllocationBehavior>()?.Councils;
            if (archive == null) return;
            for (int i = 0; i < council.Votes.Length; i++)
            {
                var voter = council.Votes[i].Voter;
                var signed = archive.Pledge(decision, voter, player);
                if (signed == null) continue;
                var price = SettlementVoteCostModel.PayableTier(signed.VoteWeight, Math.Max(0, voter.Influence),
                    weight => SettlementVoteCostModel.QuoteForCommitment(decision, voter, weight));
                council.Prepaid.Add(voter);
                council.Votes[i] = new ClanVote(voter, price.Weight > 0 ? player : null, price.Cost, price.Weight);
            }
            if (council.Prepaid.Count != 0)
                council.Applicants = council.Applicants.Where(c => !council.Prepaid.Contains(c)).ToArray();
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
