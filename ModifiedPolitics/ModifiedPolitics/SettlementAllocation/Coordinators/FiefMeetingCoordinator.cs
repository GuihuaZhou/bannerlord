// Fief meeting orchestration. The campaign schedule owns dates/results; council service owns payment writes.
// Native kingdom elections cannot prepare before every faction has completed or missed its meeting.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using ModifiedPolitics.PoliticalBloc.Behaviors;
using ModifiedPolitics.SettlementAllocation.Behaviors;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Models;
using ModifiedPolitics.SettlementAllocation.Persistence;
using ModifiedPolitics.SettlementAllocation.Presentation;
using ModifiedPolitics.SettlementAllocation.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ModifiedPolitics.SettlementAllocation.Coordinators
{
    internal sealed class FiefMeetingCoordinator
    {
        private readonly SettlementAllocationBehavior _behavior;
        private readonly SettlementAllocationService _service;
        private readonly SettlementAllocationModel _model = new SettlementAllocationModel();
        private readonly Dictionary<SettlementClaimantDecision, FiefCouncilModel> _roundModels =
            new Dictionary<SettlementClaimantDecision, FiefCouncilModel>();
        private readonly Dictionary<SettlementClaimantDecision, CouncilRoundSession> _sessions =
            new Dictionary<SettlementClaimantDecision, CouncilRoundSession>();
        private readonly HashSet<SettlementClaimantDecision> _active = new HashSet<SettlementClaimantDecision>();
        internal event Action Changed;
        private FiefSchedule Journal => _behavior.Schedule;

        internal FiefMeetingCoordinator(SettlementAllocationBehavior behavior, SettlementAllocationService service)
        {
            _behavior = behavior;
            _service = service;
        }

        /// <summary>Always revalidate membership against the owning campaign, never against displayed names.</summary>
        internal Clan[][] Rosters(SettlementClaimantDecision d) =>
            Campaign.Current.GetCampaignBehavior<PoliticalBlocBehavior>()?
                .MeetingRosters(d.Kingdom, _model.GetEligibleVoters(d).ToArray()).ToArray() ?? Array.Empty<Clan[]>();

        /// <summary>The participation answer starts a new three-day meeting window with saved random dates.</summary>
        internal void Begin(SettlementClaimantDecision d)
        {
            if (!_service.TrySetTriggerTime(d, CampaignTime.DaysFromNow(3))) return;
            Journal.Begin(d, FiefSchedule.Now, () => MBRandom.RandomInt(1, 4));
            CouncilDiagnostics.Stage(d, "CouncilsScheduled");
            AdvanceKingdom(d, Journal.Find(d));
        }

        /// <summary>Allow the player's current faction to convene, never a different faction or a completed issue.</summary>
        internal bool CanConvene(SettlementClaimantDecision d)
        {
            var e = Journal.Find(d);
            var player = Clan.PlayerClan;
            if (e == null || player?.Kingdom != d.Kingdom || (string)e.Attribute("phase") != "councils" ||
                _active.Contains(d) || FiefSchedule.Now > FiefSchedule.Number(e, "deadline")) return false;
            var m = Journal.ForMember(d, player);
            return m != null && !FiefSchedule.Terminal(m) &&
                Rosters(d).Any(r => r.Contains(player) && r[0].StringId == (string)m.Attribute("chair") &&
                    (r[0] == player || FiefSchedule.Now >= FiefSchedule.Number(m, "due")));
        }

        /// <summary>A player chair may answer the pending claim before opening their own scheduled meeting.</summary>
        internal bool CanAnswerAndConvene(SettlementClaimantDecision d)
        {
            var player = Clan.PlayerClan;
            var election = Journal.Find(d);
            if (player?.Kingdom != d.Kingdom || (string)election?.Attribute("phase") != "response" ||
                _active.Contains(d) || !_behavior.Coordinator.IsClaimNoticeValid(d.Settlement)) return false;
            var meeting = Journal.ForMember(d, player);
            return meeting != null && !FiefSchedule.Terminal(meeting) &&
                (string)meeting.Attribute("chair") == player.StringId &&
                Rosters(d).Any(r => r[0] == player && r.Contains(player));
        }

        /// <summary>Support negotiations are valid only before the member's own faction meeting has committed.</summary>
        internal bool CanNegotiate(SettlementClaimantDecision d)
        {
            if (_sessions.TryGetValue(d, out var session)) return session.CanInteract && session.Failure == null;
            if (!Journal.Has(d)) return _behavior.Coordinator.CanOpenElection(d);
            var e = Journal.Find(d);
            var player = Clan.PlayerClan;
            if (player?.Kingdom != d.Kingdom || (string)e.Attribute("phase") != "councils" ||
                _active.Contains(d) || FiefSchedule.Now >= FiefSchedule.Number(e, "deadline")) return false;
            var m = Journal.ForMember(d, player);
            return m != null && !FiefSchedule.Terminal(m) &&
                Rosters(d).Any(r => r.Contains(player) && r[0].StringId == (string)m.Attribute("chair"));
        }
        /// <summary>Daily polling only. Player-led factions expire unheld; AI leaders invite player members once.</summary>
        internal void Tick()
        {
            if (!_behavior.Coordinator.IsEnabled) return;
            foreach (var kingdom in Kingdom.All.ToArray())
            foreach (var d in kingdom.UnresolvedDecisions.OfType<SettlementClaimantDecision>().ToArray())
            {
                var e = Journal.Find(d);
                if (e == null || (string)e.Attribute("phase") != "councils" ||
                    _behavior.Coordinator.GetCancellationReason(d) != null) continue;
                foreach (var m in e.Elements("meeting").Where(x => !FiefSchedule.Terminal(x)).ToArray())
                {
                    if (_active.Contains(d)) break;
                    var roster = Rosters(d).FirstOrDefault(r => r[0].StringId == (string)m.Attribute("chair"));
                    if (roster == null)
                    {
                        m.SetAttributeValue("state", "expired");
                        CompleteExpired(d, m);
                        continue;
                    }
                    bool overdue = FiefSchedule.Now >= FiefSchedule.Number(e, "deadline");
                    if (roster[0] == Clan.PlayerClan)
                    {
                        if (overdue) { m.SetAttributeValue("state", "expired"); CompleteExpired(d, m); }
                        continue;
                    }
                    if (!FiefSchedule.Due(e, m, FiefSchedule.Now)) continue;
                    if (roster.Contains(Clan.PlayerClan))
                    {
                        if (InformationManager.IsAnyInquiryActive()) continue;
                        Invite(d, m, roster);
                    }
                    else Run(d, m, roster, false);
                }
                AdvanceKingdom(d, e);
            }
        }

        /// <summary>An expired faction records unsatisfied conditions without cancelling other meetings in a package.</summary>
        private void CompleteExpired(SettlementClaimantDecision d, XElement meeting)
        {
            string key = _behavior.Negotiations.Journal.Issue(d.Kingdom.StringId, d.Settlement.StringId) +
                ":Faction:" + (string)meeting.Attribute("chair");
            _behavior.Negotiations.Journal.Complete(key, (v, c) => false, "MeetingExpired");
            _behavior.Negotiations.Process();
        }

        private void Invite(SettlementClaimantDecision d, XElement m, Clan[] roster)
        {
            _active.Add(d);
            Campaign.Current.TimeControlMode = CampaignTimeControlMode.Stop;
            var question = new TextObject("{=MP_MeetingInvite}{CHAIR} is convening a meeting about {SITE}. Attend?")
                .SetTextVariable("CHAIR", roster[0].Name).SetTextVariable("SITE", d.Settlement.Name);
            InformationManager.ShowInquiry(new InquiryData(
                new TextObject("{=MP_MeetingTitle}Faction meeting").ToString(), question.ToString(), true, true,
                GameTexts.FindText("str_yes").ToString(), GameTexts.FindText("str_no").ToString(),
                () => { _active.Remove(d); FactionCouncilScreen.Show(d); },
                () => { _active.Remove(d); Run(d, m, roster, false); }), true);
        }

        /// <summary>Explicit UI action convenes only the player's faction and leaves the kingdom queue unopened.</summary>
        internal void Convene(SettlementClaimantDecision d)
        {
            if (!CanConvene(d) || InformationManager.IsAnyInquiryActive()) return;
            FactionCouncilScreen.Show(d);
        }

        /// <summary>Create or reuse the UI-owned round session. Starting produces initial declarations only.
        /// Existing inquiry-based UI remains on its old entry until the round-based view is installed.</summary>
        internal CouncilRoundSession OpenRoundSession(SettlementClaimantDecision d)
        {
            if (_sessions.TryGetValue(d, out var current)) return current;
            if (!CanConvene(d) || InformationManager.IsAnyInquiryActive()) return null;
            var roster = Rosters(d).Single(r => r.Contains(Clan.PlayerClan));
            var meeting = Journal.ForMember(d, Clan.PlayerClan);
            PlayerClaimState? claim = _behavior.TryGetClaimState(d.Settlement, out var state) ? state : (PlayerClaimState?)null;
            FiefCouncil completed = null;
            _behavior.Stances.Ensure(d);
            var source = _model.Convene(d, claim, roster, true, value => completed = value, true, model => _roundModels[d] = model);
            var session = new CouncilRoundSession(source,
                () => Commit(d, meeting, roster, completed),
                () => { _sessions.Remove(d); _roundModels.Remove(d); _active.Remove(d); });
            session.IsValid = () => d.Kingdom == Clan.PlayerClan?.Kingdom &&
                d.Kingdom.UnresolvedDecisions.Contains(d) && _behavior.Coordinator.GetCancellationReason(d) == null &&
                !FiefSchedule.Terminal(meeting) &&
                Rosters(d).Any(r => r[0] == roster[0] && new HashSet<Clan>(r).SetEquals(roster));
            _sessions.Add(d, session);
            _active.Add(d);
            Campaign.Current.TimeControlMode = CampaignTimeControlMode.Stop;
            try { session.Start(); }
            catch (Exception ex)
            {
                SettlementAllocationDiagnostics.ElectionFailed(d, ex);
                session.Dispose();
                return null;
            }
            return session;
        }

        /// <summary>Finish only a live, unchanged roster. Publishing the result precedes native effects
        /// and kingdom advancement, so callback reentry cannot settle the same meeting twice.</summary>
        private void Commit(SettlementClaimantDecision d, XElement meeting, Clan[] roster, FiefCouncil completed)
        {
            if (completed == null || !d.Kingdom.UnresolvedDecisions.Contains(d) ||
                _behavior.Coordinator.GetCancellationReason(d) != null || FiefSchedule.Terminal(meeting))
                throw new InvalidOperationException("CouncilNoLongerValid");
            var live = Rosters(d).FirstOrDefault(r => r[0] == roster[0]);
            if (live == null || !new HashSet<Clan>(live).SetEquals(roster))
                throw new InvalidOperationException("CouncilRosterChanged");
            var voters = _model.GetEligibleVoters(d).ToArray();
            var eligible = _model.GetEligibleClans(d).ToArray();
            var snapshot = new SettlementElectionResult(d, eligible, voters, completed.Applicants,
                completed.Votes, false, Array.Empty<SettlementClaimEvaluation>(), _model.CapturePower(d, voters),
                Array.Empty<SettlementCooperation>()).WithCouncils(new[] { completed });
            CouncilSettlementService.Confirm(_behavior.Councils, snapshot, () => Journal.Complete(d, meeting, snapshot));
            CouncilDiagnostics.Stage(d, "CouncilCompleted", roster[0]);
            AdvanceKingdom(d, Journal.Find(d));
            Changed?.Invoke();
        }

        /// <summary>Read the active round for stances and card rebuilding; no temporary ballot is copied to the save journal.</summary>
        internal CouncilPrompt LiveState(SettlementClaimantDecision d) =>
            _behavior.Coordinator.HasKingdomSession(d) ? _behavior.Coordinator.KingdomState(d) :
            _roundModels.TryGetValue(d, out var engine) ? engine.PublicState() : null;

        internal bool HasRoundSession(SettlementClaimantDecision d) => _sessions.ContainsKey(d);
        /// <summary>Update selected provisional contracts after an explicit submission without playing another turn.</summary>
        internal void RefreshAgreementVotes(SettlementClaimantDecision d)
        {
            if (_roundModels.TryGetValue(d, out var model)) model.RefreshAgreements();
        }

        /// <summary>Only a valid paused session can quote or change a voluntary player ballot.</summary>
        internal ClanVote[] QuotePlayerSupport(SettlementClaimantDecision d, Clan candidate) =>
            _behavior.Coordinator.HasKingdomSession(d) ? _behavior.Coordinator.QuoteKingdomSupport(d, candidate) :
            _sessions.TryGetValue(d, out var session) && session.CanInteract && session.Failure == null &&
            _roundModels.TryGetValue(d, out var engine) ? engine.QuoteManualSupport(candidate) : Array.Empty<ClanVote>();

        /// <summary>Revalidate the live session and quote before replacing the temporary player abstention.</summary>
        internal bool ApplyPlayerSupport(SettlementClaimantDecision d, Clan candidate, int weight, int cost) =>
            _behavior.Coordinator.HasKingdomSession(d) ? _behavior.Coordinator.ApplyKingdomSupport(d, candidate, weight, cost) :
            _sessions.TryGetValue(d, out var session) && session.CanInteract && session.Failure == null &&
            _roundModels.TryGetValue(d, out var engine) && engine.ApplyManualSupport(candidate, weight, cost);

        /// <summary>Read withdrawal eligibility only while the original live session is paused.</summary>
        internal bool CanRevokePlayerSupport(SettlementClaimantDecision d) =>
            _behavior.Coordinator.HasKingdomSession(d) ? _behavior.Coordinator.CanRevokeKingdomSupport(d) :
            _sessions.TryGetValue(d, out var session) && session.CanInteract && session.Failure == null &&
            _roundModels.TryGetValue(d, out var engine) && engine.CanRevokeManualSupport();

        /// <summary>Recheck the session before withdrawing the player's unpledged temporary ballot.</summary>
        internal bool RevokePlayerSupport(SettlementClaimantDecision d) =>
            _behavior.Coordinator.HasKingdomSession(d) ? _behavior.Coordinator.RevokeKingdomSupport(d) :
            _sessions.TryGetValue(d, out var session) && session.CanInteract && session.Failure == null &&
            _roundModels.TryGetValue(d, out var engine) && engine.RevokeManualSupport();

        /// <summary>Apply the player's voluntary candidacy withdrawal only in a live paused session.</summary>
        internal bool WithdrawPlayerCandidacy(SettlementClaimantDecision d) =>
            _behavior.Coordinator.HasKingdomSession(d) ? _behavior.Coordinator.WithdrawKingdomCandidacy(d) :
            _sessions.TryGetValue(d, out var session) && session.CanInteract && session.Failure == null &&
            _roundModels.TryGetValue(d, out var engine) && engine.WithdrawManualCandidacy();

        /// <summary>Use current round scores rather than reopening or simulating a different council.</summary>
        internal (int Amount, ClanVote Vote) QuoteRound(SettlementClaimantDecision d, Clan voter) =>
            CanNegotiate(d) && _roundModels.TryGetValue(d, out var engine) ? engine.QuoteLive(voter) : (-1, null);

        /// <summary>Capture submitted offer pricing at the current round boundary.</summary>
        internal (int Amount, ClanVote Vote) QuoteRoundDetailed(SettlementClaimantDecision d, Clan voter, int? submittedGift, Action<string> trace)
        {
            if (CanNegotiate(d) && _roundModels.TryGetValue(d, out var engine)) return engine.QuoteLiveDetailed(voter, submittedGift, trace);
            trace?.Invoke(CouncilDiagnostics.OfferReason("RoundUnavailable"));
            return (-1, null);
        }

        /// <summary>Only the validated business service applies prepaid support; refreshes are read-only.</summary>
        internal void ApplyRound(SettlementClaimantDecision d, ClanVote vote, int gift)
        {
            if (_roundModels.TryGetValue(d, out var engine)) engine.ApplyLive(vote, gift);
        }
        /// <summary>Cancel transient UI iterators when native decisions end; completed journal data is owned separately.</summary>
        internal void Forget(SettlementClaimantDecision d)
        {
            if (_sessions.TryGetValue(d, out var session)) session.Dispose();
        }

        /// <summary>Campaign load cannot retain an iterator pointing at pre-load clan objects.</summary>
        internal void Reset()
        {
            foreach (var session in _sessions.Values.ToArray()) session.Dispose();
            _active.Clear();
        }
        private void Run(SettlementClaimantDecision d, XElement m, Clan[] roster, bool interactive)
        {
            if (!_active.Add(d) || FiefSchedule.Terminal(m)) return;
            PlayerClaimState? claim = _behavior.TryGetClaimState(d.Settlement, out var state) ? state : (PlayerClaimState?)null;
            FiefCouncil completed = null;
            _behavior.Stances.Ensure(d);
            var iterator = _model.Convene(d, claim, roster, interactive, value => completed = value).GetEnumerator();
            void Advance()
            {
                bool awaiting = false;
                try
                {
                    if (!d.Kingdom.UnresolvedDecisions.Contains(d) || _behavior.Coordinator.GetCancellationReason(d) != null)
                        return;
                    if (iterator.MoveNext())
                    {
                        if (!interactive) throw new InvalidOperationException("UnexpectedCouncilPrompt");
                        awaiting = true;
                        CouncilInquiry.Ask(d, iterator.Current, Advance);
                        return;
                    }
                    if (completed == null) return;
                    Commit(d, m, roster, completed);
                }
                catch (Exception ex) { SettlementAllocationDiagnostics.ElectionFailed(d, ex); }
                finally
                {
                    // An unanswered prompt keeps the iterator and active guard alive.
                    if (!awaiting)
                    {
                        iterator.Dispose();
                        _active.Remove(d);
                    }
                }
                AdvanceKingdom(d, Journal.Find(d));
            }
            Advance();
        }

        private void AdvanceKingdom(SettlementClaimantDecision d, XElement e)
        {
            if (e == null || (string)e.Attribute("phase") != "councils" ||
                !FiefSchedule.AllFinished(e)) return;
            if (!_service.TrySetTriggerTime(d, _model.GetElectionTime())) return;
            e.SetAttributeValue("phase", "kingdom");
            CouncilDiagnostics.Stage(d, "KingdomScheduled");
            _service.EnsureKingdomVoteNotice(d);
        }
    }
}
