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

        /// <summary>Support negotiations are valid only before the member's own faction meeting has committed.</summary>
        internal bool CanNegotiate(SettlementClaimantDecision d)
        {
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
                        continue;
                    }
                    bool overdue = FiefSchedule.Now >= FiefSchedule.Number(e, "deadline");
                    if (roster[0] == Clan.PlayerClan)
                    {
                        if (overdue) m.SetAttributeValue("state", "expired");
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

        private void Invite(SettlementClaimantDecision d, XElement m, Clan[] roster)
        {
            _active.Add(d);
            Campaign.Current.TimeControlMode = CampaignTimeControlMode.Stop;
            var question = new TextObject("{=MP_MeetingInvite}{CHAIR} is convening a meeting about {SITE}. Attend?")
                .SetTextVariable("CHAIR", roster[0].Name).SetTextVariable("SITE", d.Settlement.Name);
            InformationManager.ShowInquiry(new InquiryData(
                new TextObject("{=MP_MeetingTitle}Faction meeting").ToString(), question.ToString(), true, true,
                GameTexts.FindText("str_yes").ToString(), GameTexts.FindText("str_no").ToString(),
                () => { _active.Remove(d); Run(d, m, roster, true); },
                () => { _active.Remove(d); Run(d, m, roster, false); }), true);
        }

        /// <summary>Explicit UI action convenes only the player's faction and leaves the kingdom queue unopened.</summary>
        internal void Convene(SettlementClaimantDecision d)
        {
            if (!CanConvene(d) || InformationManager.IsAnyInquiryActive()) return;
            var roster = Rosters(d).Single(r => r.Contains(Clan.PlayerClan));
            Run(d, Journal.ForMember(d, Clan.PlayerClan), roster, true);
        }

        private void Run(SettlementClaimantDecision d, XElement m, Clan[] roster, bool interactive)
        {
            if (!_active.Add(d) || FiefSchedule.Terminal(m)) return;
            PlayerClaimState? claim = _behavior.TryGetClaimState(d.Settlement, out var state) ? state : (PlayerClaimState?)null;
            FiefCouncil completed = null;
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
                    var live = Rosters(d).FirstOrDefault(r => r[0] == roster[0]);
                    if (live == null || !new HashSet<Clan>(live).SetEquals(roster))
                        throw new InvalidOperationException("CouncilRosterChanged");
                    var voters = _model.GetEligibleVoters(d).ToArray();
                    var eligible = _model.GetEligibleClans(d).ToArray();
                    var snapshot = new SettlementElectionResult(d, eligible, voters, completed.Applicants,
                        completed.Votes, false, Array.Empty<SettlementClaimEvaluation>(), _model.CapturePower(d, voters),
                        Array.Empty<SettlementCooperation>()).WithCouncils(new[] { completed });
                    CouncilSettlementService.Confirm(_behavior.Councils, snapshot, () => Journal.Complete(d, m, snapshot));
                    CouncilDiagnostics.Stage(d, "CouncilCompleted", roster[0]);
                    Changed?.Invoke();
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
        }
    }
}
