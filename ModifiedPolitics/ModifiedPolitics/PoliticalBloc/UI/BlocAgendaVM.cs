// Political bloc presentation. Native decisions own the queue and the allocation coordinator owns all ballots.
using System;
using System.Linq;
using ModifiedPolitics.SettlementAllocation.Behaviors;
using ModifiedPolitics.SettlementAllocation.Coordinators;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Presentation;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ModifiedPolitics.PoliticalBloc.UI
{
    public sealed class BlocAgendaVM : ViewModel
    {
        [DataSourceProperty] public MBBindingList<BlocIssueVM> Issues { get; } = new MBBindingList<BlocIssueVM>();
        [DataSourceProperty] public BlocIssueVM Current { get; private set; }
        [DataSourceProperty] public bool Empty => Current == null;
        [DataSourceProperty] public bool HasIssue => !Empty;
        [DataSourceProperty] public string EmptyText => new TextObject("{=MP_BlocEmpty}No pending faction decisions.").ToString();

        /// <summary>Only fief allocations currently convene real bloc councils.</summary>
        internal BlocAgendaVM(BlocRowVM row, KingdomDecisionsVM host)
        {
            var coordinator = SettlementAllocationCoordinator.Current;
            var kingdom = Clan.PlayerClan?.Kingdom;
            if (!row.HasChair || kingdom == null || coordinator == null) return;
            foreach (var decision in kingdom.UnresolvedDecisions.OfType<SettlementClaimantDecision>())
                if (coordinator.Handles(decision) && coordinator.GetCancellationReason(decision) == null)
                    Issues.Add(new BlocIssueVM(row, host, decision, Select));
            if (Issues.Count > 0) Select(Issues[0]);
        }

        private void Select(BlocIssueVM issue)
        {
            Current?.Highlight(false);
            Current = issue;
            issue.Highlight(true);
            OnPropertyChangedWithValue(issue, nameof(Current));
        }
    }

    public sealed class BlocIssueVM : ViewModel
    {
        private readonly Action<BlocIssueVM> _select;
        private readonly SettlementClaimantDecision _decision;
        private readonly KingdomDecisionsVM _host;
        private readonly bool _member;
        private readonly bool _hasResult;
        [DataSourceProperty] public string EntryText => new TextObject(_hasResult
            ? "{=MP_BlocViewResult}View result" : "{=MP_BlocEnterCouncil}Enter deliberation").ToString();
        [DataSourceProperty] public bool CanEnter => _hasResult || CanJoin;
        [DataSourceProperty] public bool Chosen { get; private set; }
        [DataSourceProperty] public string Title { get; }
        [DataSourceProperty] public string Outcome { get; }
        [DataSourceProperty] public string JoinText => new TextObject("{=MP_BlocJoin}Participate in decision").ToString();
        [DataSourceProperty] public string Positions => new TextObject("{=MP_BlocBallots}Member positions").ToString();
        [DataSourceProperty] public bool HasVotes => Votes.Count > 0;
        [DataSourceProperty] public MBBindingList<BlocPositionVM> Votes { get; } = new MBBindingList<BlocPositionVM>();
        [DataSourceProperty] public bool CanJoin => _member && _host != null &&
            (SettlementAllocationCoordinator.Current?.Meetings.CanConvene(_decision) == true ||
             SettlementAllocationCoordinator.Current?.Meetings.CanAnswerAndConvene(_decision) == true ||
             SettlementAllocationCoordinator.Current?.CanOpenElection(_decision) == true);

        /// <summary>Use published member votes only. Reading a saved session must never run the council simulation.</summary>
        internal BlocIssueVM(BlocRowVM row, KingdomDecisionsVM host, SettlementClaimantDecision decision, Action<BlocIssueVM> select)
        {
            _select = select;
            _decision = decision;
            _host = host;
            _member = row.IncludesPlayer;
            Title = new TextObject("{=MP_BlocSiteIssue}Ownership of {SITE}").SetTextVariable("SITE", decision.Settlement.Name).ToString();
            var behavior = Campaign.Current.GetCampaignBehavior<SettlementAllocationBehavior>();
            var coordinator = SettlementAllocationCoordinator.Current;
            var meeting = coordinator.TryGetElection(decision, out var election)
                ? election.Councils.FirstOrDefault(c => c.Chair?.StringId == row.Key) : null;
            if (meeting == null && behavior.Schedule.Has(decision))
            {
                var model = new ModifiedPolitics.SettlementAllocation.Models.SettlementAllocationModel();
                var voters = model.GetEligibleVoters(decision).ToArray();
                meeting = behavior.Schedule.Meeting(decision, row.Key, model.GetEligibleClans(decision).ToArray(),
                    voters, model.CapturePower(decision, voters));
            }
            if (meeting == null)
            {
                if (!_member) Outcome = new TextObject("{=MP_BlocOther}Only faction members can participate.").ToString();
                else if (behavior.Councils.Contains(decision)) Outcome = new TextObject("{=MP_BlocSaved}Council recorded. Reopen the election to review it if eligible.").ToString();
                else if (behavior.TryGetClaimState(decision.Settlement, out var state) && state == PlayerClaimState.Pending)
                    Outcome = new TextObject("{=MP_BlocClaimFirst}Choose whether to compete before entering the meeting.").ToString();
                else if (behavior.Schedule.Has(decision))
                {
                    var phase = behavior.Schedule.Find(decision);
                    var own = phase.Elements("meeting").FirstOrDefault(m => (string)m.Attribute("chair") == row.Key);
                    Outcome = new TextObject((string)own?.Attribute("state") == "expired"
                        ? "{=MP_BlocCouncilMissed}No faction meeting was held. Members vote independently in the kingdom election."
                        : (string)phase.Attribute("phase") == "response"
                            ? "{=MP_BlocCouncilResponse}Waiting for the player's participation response."
                            : "{=MP_BlocCouncilScheduled}The faction meeting is scheduled.").ToString();
                }
                else Outcome = new TextObject("{=MP_BlocCouncilWaiting}The council has yet to meet. Who should represent the faction?").ToString();
                return;
            }
            _hasResult = true;
            Outcome = meeting.Withdrawn ? new TextObject("{=MP_BlocWithdrawn}The nominee withdrew.").ToString() : meeting.Nominee == null
                ? new TextObject("{=MP_BlocNoneChosen}No faction nominee.").ToString() : new TextObject("{=MP_BlocWinner}Faction nominee  ·  {CLAN}").SetTextVariable("CLAN", meeting.Nominee.Name).ToString();
            foreach (var vote in meeting.Votes)
                Votes.Add(new BlocPositionVM(vote.Target == null
                    ? new TextObject("{=MP_BlocAbstains}{VOTER} abstained").SetTextVariable("VOTER", vote.Voter.Name).ToString()
                    : new TextObject("{=MP_BlocCouncilSupport}{VOTER} supports {TARGET} ({N} votes)").SetTextVariable("VOTER", vote.Voter.Name)
                        .SetTextVariable("TARGET", vote.Target.Name).SetTextVariable("N", vote.VoteWeight).ToString()));
        }

        /// <summary>Each list row has one action. Completed ballots are read-only; pending ones use the existing meeting entry.</summary>
        public void ExecuteEntry()
        {
            if (!CanEnter || InformationManager.IsAnyInquiryActive()) return;
            if (!_hasResult)
            {
                ExecuteJoin();
                return;
            }
            InformationManager.ShowInquiry(new InquiryData(Title,
                string.Join(Environment.NewLine, new[] { Outcome }.Concat(Votes.Select(v => v.Position))),
                true, false, new TextObject("{=MP_ElectionClose}Close").ToString(), "", null, null));
        }
        /// <summary>Change the selection without opening the kingdom election.</summary>
        public void ExecuteInspect() => _select(this);

        /// <summary>Keep the highlighted row in sync with its details.</summary>
        internal void Highlight(bool value)
        {
            Chosen = value;
            OnPropertyChanged(nameof(Chosen));
        }

        /// <summary>Recheck authorization and enter through the existing patched kingdom decision handler once.</summary>
        public void ExecuteJoin()
        {
            if (!CanJoin || _host.IsCurrentDecisionActive) return;
            if (SettlementAllocationCoordinator.Current?.Meetings.CanAnswerAndConvene(_decision) == true)
            {
                SettlementAllocationCoordinator.Current.OpenClaimInquiryForCouncil(_decision);
                return;
            }
            if (SettlementAllocationCoordinator.Current?.Meetings.CanConvene(_decision) == true)
            {
                SettlementAllocationCoordinator.Current.Meetings.Convene(_decision);
                return;
            }
            var view = SettlementElectionVMMixin.Find(_host);
            if (view != null && !view.IsOpen && !view.IsAsking) _host.RefreshWith(_decision);
        }
    }

    public sealed class BlocPositionVM : ViewModel
    {
        [DataSourceProperty] public string Position { get; }
        /// <summary>Display one published vote without retaining the ballot.</summary>
        internal BlocPositionVM(string position) => Position = position;
    }
}
