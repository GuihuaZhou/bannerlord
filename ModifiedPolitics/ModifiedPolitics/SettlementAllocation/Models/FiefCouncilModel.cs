// One meeting per active bloc and fief. The iterator pauses only for the player's own choices.
// No native writes or kingdom turns occur here. An agreement remains provisional until the final ballot.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.ClanDevelopment.Behaviors;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;
using static ModifiedPolitics.SettlementAllocation.Models.CouncilNegotiationModel;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal sealed class FiefCouncilModel
    {
        private readonly FiefCouncil _meeting;
        private readonly Clan _player, _manual;
        private readonly Func<int, int> _draw;
        private readonly Dictionary<Clan, double> _willingness;
        private readonly Dictionary<Clan, int> _budgets;
        private readonly Dictionary<Clan, CooperationVoter> _inputs = new Dictionary<Clan, CooperationVoter>();
        private readonly Dictionary<Clan, Dictionary<Clan, double>> _threats = new Dictionary<Clan, Dictionary<Clan, double>>();
        private readonly Dictionary<Clan, int> _wealth;
        private readonly HashSet<Clan> _landless = new HashSet<Clan>();
        private readonly Func<Clan, Clan, int> _relation;
        private readonly Func<Clan, Clan, bool> _related;
        private readonly CooperationVoter _personal;
        private readonly int[] _personalQuotes = new int[SettlementVoteCostModel.MaxWeight + 1];
        private readonly List<CouncilOffer> _bids = new List<CouncilOffer>();
        private CouncilRoundTrace _roundTrace;

        /// <summary>Capture voter inputs without pricing any cooperation options at the opening ballot.</summary>
        internal FiefCouncilModel(FiefCouncil meeting, Clan player, bool interactive,
            Dictionary<Clan, double> willingness, Func<Clan, CooperationVoter> capture, Func<int, int> draw,
            Func<Clan, int> wealth, Func<Clan, Clan, int> relation, Func<Clan, Clan, bool> related)
        {
            _meeting = meeting;
            _player = player;
            _manual = interactive ? player : null;
            _draw = draw;
            _willingness = willingness;
            _relation = relation;
            _related = related;
            _wealth = meeting.Votes.ToDictionary(v => v.Voter, v => wealth(v.Voter));
            _budgets = meeting.Applicants.ToDictionary(c => c, c => Budget(willingness[c], _wealth[c]));
            if (meeting.Applicants.Length == 0) return;
            foreach (var vote in meeting.Votes)
            {
                var voter = vote.Voter;
                var input = capture(voter);
                if (input.Landless) _landless.Add(voter);
                if (voter == player)
                {
                    if (interactive)
                    {
                        _personal = input;
                        for (int weight = 1; weight <= SettlementVoteCostModel.MaxWeight; weight++)
                            _personalQuotes[weight] = input.Quote(weight);
                    }
                    continue;
                }
                _inputs.Add(voter, input);
            }
        }

        private static ClanVote Abstain(Clan c) => new ClanVote(c, null, 0, 0);

        private CouncilPrompt Ask(CouncilQuestion question, object[] options, Clan subject = null, int available = 0) =>
            new CouncilPrompt
            {
                Question = question, Options = options, Subject = subject, Available = available,
                Round = _meeting.Rounds, PublicVotes = _meeting.Votes, Candidates = _meeting.Applicants,
                Published = _meeting.Agreements.Concat(_bids).ToArray()
            };

        /// <summary>Only actual affordability restricts a player's explicit choice of strength.</summary>
        internal IEnumerable<ClanVote> ManualVotes(Clan candidate)
        {
            for (int weight = 1; weight <= SettlementVoteCostModel.MaxWeight; weight++)
            {
                int cost = _personalQuotes[weight];
                if (cost > 0 && cost <= _personal.Influence)
                    yield return new ClanVote(_manual, candidate, cost, weight);
            }
        }

        /// <summary>Do not expose other initial choices to the player until everybody has chosen.</summary>
        internal IEnumerable<CouncilPrompt> Convene()
        {
            var m = _meeting;
            if (m.Applicants.Length == 0) yield break;
            var initial = new List<ClanVote>();
            foreach (var seed in m.Votes)
            {
                var voter = seed.Voter;
                bool applying = m.Applicants.Contains(voter);
                var ballot = applying && seed.Target == voter && seed.VoteWeight > 0 ? seed : Abstain(voter);
                if (applying && voter == _manual)
                {
                    var choices = ManualVotes(voter).ToList();
                    choices.Insert(0, Abstain(voter));
                    var prompt = Ask(CouncilQuestion.Ballot, choices.ToArray());
                    prompt.PublicVotes = Array.Empty<ClanVote>();
                    if (choices.Count > 1) yield return prompt;
                    ballot = (ClanVote)prompt.Answer;
                }
                initial.Add(ballot);
            }
            m.Votes = initial.ToArray();
            if (m.Trace != null)
            {
                m.Trace.Initial = m.Votes;
                m.Trace.Budgets = _budgets;
                m.Trace.Willingness = _willingness;
                if (m.Trace.Calculations) m.Trace.Wealth = _wealth;
            }
            if (m.Votes.Length > 1)
            {
                for (int round = 1; round <= MaxRounds; round++)
                {
                    m.Rounds = round;
                    if (m.Trace != null) _roundTrace = new CouncilRoundTrace { Round = round };
                    var oldVotes = m.Votes;
                    var oldCandidates = m.Applicants;
                    _bids.Clear();
                    foreach (var prompt in Propose()) yield return prompt;
                    foreach (var prompt in Decide()) yield return prompt;
                    if (_roundTrace != null)
                    {
                        _roundTrace.Applicants = oldCandidates;
                        _roundTrace.Bids = _bids.Count;
                        _roundTrace.Accepted = m.Agreements.Count(a => _bids.Contains(a));
                        _roundTrace.Withdrawals = oldCandidates.Except(m.Applicants).ToArray();
                        _roundTrace.Changed = m.Votes.Where((v, i) => v.Target != oldVotes[i].Target ||
                            v.VoteWeight != oldVotes[i].VoteWeight).ToArray();
                        m.Trace.Rounds.Add(_roundTrace);
                    }
                    if (m.Applicants.Length == 0) break;
                    if (round >= 2 && Stable(oldCandidates, m.Applicants, oldVotes, m.Votes))
                    {
                        m.Stable = true;
                        break;
                    }
                }
            }
            _bids.Clear();
            var leaders = Leaders(m.Applicants, m.Votes);
            if (leaders.Length == 0) yield break;
            if (m.Votes.All(v => v.VoteWeight == 0))
            {
                // Only actual zero-vote landless applications survive unanimous abstention.
                leaders = leaders.Where(_landless.Contains).ToArray();
                if (leaders.Length == 0) yield break;
            }
            m.Tied = leaders.Length > 1;
            if (m.Tied && m.Chair == _manual)
            {
                var prompt = Ask(CouncilQuestion.Tie, leaders);
                yield return prompt;
                m.Nominee = (Clan)prompt.Answer;
            }
            else
            {
                var preferred = m.Votes.Single(v => v.Voter == m.Chair).Target;
                m.Nominee = leaders.Contains(preferred) ? preferred : leaders.Length == 1 ? leaders[0] : leaders[_draw(leaders.Length)];
            }
        }


        /// <summary>Use the existing lineage service for this pair only, never the recipient and a rival.</summary>
        internal static bool Related(Clan from, Clan to)
        {
            var lineage = ClanDevelopmentBehavior.Current?.Lineages;
            return lineage != null && lineage.TryGetCommonAncestorId(from.StringId, to.StringId, out _);
        }

        /// <summary>Only accepted promises from previous rounds encumber the budget. During a round all new bids do.</summary>
        private IEnumerable<CouncilPrompt> Propose()
        {
            var m = _meeting;
            var order = m.Applicants.ToArray();
            SettlementCooperationModel.Shuffle(order, _draw);
            foreach (var from in order)
            {
                if (from == _player && from != _manual) continue;
                int budget = _budgets[from];
                int free = budget - m.Agreements.Where(a => a.From == from).Sum(a => a.Amount);
                var targets = m.Votes.Select(v => v.Voter).Where(c => c != from).ToArray();
                SettlementCooperationModel.Shuffle(targets, _draw);
                foreach (var to in targets)
                {
                    var old = m.Agreements.SingleOrDefault(a => a.From == from && a.To == to);
                    int reserved = old?.Amount ?? 0;
                    int available = free + reserved;
                    var current = m.Votes.Single(v => v.Voter == to);
                    int competing = _bids.Concat(m.Agreements).Where(b => b.From != from && b.To == to)
                        .Select(b => b.Amount).DefaultIfEmpty().Max();
                    CouncilOffer offer = null;
                    CouncilBidTrace detail = null;
                    if (available > reserved && from == _manual)
                    {
                        var options = new List<object> { null };
                        foreach (int sum in new[] { Math.Max(1, available / 10), available / 4, available / 2, available }
                            .Distinct().Where(x => x > reserved))
                        {
                            options.Add(new CouncilOffer(from, to, sum, false));
                            options.Add(new CouncilOffer(from, to, sum, true));
                        }
                        var prompt = Ask(CouncilQuestion.Bid, options.ToArray(), to, available);
                        yield return prompt;
                        offer = (CouncilOffer)prompt.Answer;
                    }
                    else if (available > reserved && (current.Target != from || competing > 0))
                    {
                        int relation = _relation(from, to);
                        bool related = _related(from, to);
                        var quote = QuoteBid(available, budget, current.VoteWeight, competing,
                            relation, related, m.Rounds, _draw(10000));
                        if (quote.Amount > reserved)
                        {
                            offer = new CouncilOffer(from, to, quote.Amount, _draw(4) == 0);
                            if (m.Trace?.Calculations == true)
                                detail = new CouncilBidTrace
                                {
                                    Votes = current.VoteWeight, Competing = competing, Relation = relation, Related = related,
                                    Chance = quote.Chance, Roll = quote.Roll, BaseAmount = quote.BaseAmount,
                                    Raised = quote.Raised, Capped = quote.Capped
                                };
                        }
                        else if (m.Trace?.Calculations == true)
                        {
                            if (quote.Amount == 0) _roundTrace.Passed++;
                            else _roundTrace.NotRaised++;
                        }
                    }
                    else if (from != _manual && m.Trace?.Calculations == true)
                    {
                        if (available <= reserved) _roundTrace.NoBudget++;
                        else _roundTrace.AlreadyBacked++;
                    }
                    if (offer != null)
                    {
                        free -= offer.Amount - reserved;
                        _bids.Add(offer);
                        // Keep the parties and outcome even when private calculation details are off.
                        if (_roundTrace != null)
                        {
                            detail ??= new CouncilBidTrace();
                            detail.Sequence = _bids.Count;
                            if (m.Trace.Calculations)
                            {
                                detail.Available = free;
                                detail.Reserved = reserved;
                            }
                            detail.Player = to == _player;
                            detail.Unattended = to == _player && _manual == null;
                            _roundTrace.Details.Add(offer, detail);
                        }
                    }
                }
            }
        }

        /// <summary>Only the recipient can see its own utility. Neither price nor old votes specify the new strength.</summary>
        private (CouncilOffer Deal, ClanVote Vote) Consider(ClanVote old, CouncilOffer[] offers)
        {
            var m = _meeting;
            var voter = old.Voter;
            var input = _inputs[voter];
            if (!_threats.TryGetValue(voter, out var threats))
            {
                // Applicants only leave. Reuse the private inputs but recompute the live maximum each round.
                threats = m.Applicants.ToDictionary(c => c, c => input.Threat(c).Value);
                _threats.Add(voter, threats);
            }
            double maximum = m.Applicants.Max(c => threats[c]);
            int Total(Clan c) => m.Votes.Where(v => v.Target == c).Sum(v => v.VoteWeight);
            double Money(CouncilOffer deal) => Bonus(deal.Amount, _wealth[voter], deal.Periodic);
            SettlementSupport Support(Clan candidate, double bonus, ClanVote pledge = null) =>
                SettlementInterestModel.EvaluateSupport(input, maximum, threats[candidate],
                    input.Saturation(candidate), bonus, input.Quote, pledge);

            var held = m.Agreements.SingleOrDefault(x => x.To == voter);
            bool applying = m.Applicants.Contains(voter);
            var self = applying ? SettlementInterestModel.EvaluateSelf(_willingness[voter],
                input.Influence, Total(voter), m.Applicants.Max(Total)) : default;
            // A zero-vote landless claim remains eligible. Only a paid self ballot bears a cost.
            double selfCost = applying ? SettlementInterestModel.InfluenceCost(old.Influence, input.Influence) : 0;
            if (applying && _roundTrace != null && m.Trace.Calculations)
                _roundTrace.SelfScores[voter] = (self.Score, selfCost);
            double baseline = applying ? self.Score - selfCost
                : old.Target == null ? 0 : Support(old.Target, held == null ? 0 : Money(held), old).Utility;
            double best = Math.Max(0, baseline);
            (CouncilOffer Deal, ClanVote Vote) choice = default;
            if (applying && old.VoteWeight > 0 && baseline <= 0) choice = (null, Abstain(voter));

            // Each bidder competes once. Only applicants and abstainers seek new unpaid partners.
            var byBidder = offers.ToDictionary(o => o.From);
            foreach (var candidate in m.Applicants)
            {
                if (candidate == voter) continue;
                byBidder.TryGetValue(candidate, out var offer);
                if (offer == null && !applying && old.Target != null) continue;
                double bonus = offer == null ? 0 : Money(offer);
                var result = Support(candidate, bonus);
                if (offer != null && _roundTrace != null)
                {
                    var trace = _roundTrace.Details[offer];
                    trace.Failure = result.Failure;
                    trace.NoImprovement = result.Utility <= Math.Max(0, baseline);
                    if (m.Trace.Calculations)
                    {
                        trace.Stock = input.Influence;
                        trace.Benefit = result.Benefit;
                        trace.Limit = result.Limit;
                        trace.Price = result.Price;
                        trace.Weight = result.Weight;
                        trace.Before = baseline;
                        if (applying) trace.Standing = self.Standing;
                        trace.Bonus = bonus;
                        trace.RecipientGold = _wealth[voter];
                        if (result.Weight > 0)
                        {
                            trace.Value = result.Utility;
                            trace.Support = result.Benefit - result.Cost;
                        }
                    }
                }
                if (result.Weight == 0 || result.Utility <= best) continue;
                best = result.Utility;
                choice = (offer, new ClanVote(voter, candidate, result.Price, result.Weight, (float)best));
            }
            return choice;
        }

        /// <summary>Simultaneous acceptance. Chains and cycles cannot sell a vote for a withdrawing payer.
        /// Reject those edges together before replacing any incumbent, so no ordering can revive an applicant.</summary>
        private IEnumerable<CouncilPrompt> Decide()
        {
            var m = _meeting;
            var choices = new Dictionary<Clan, (CouncilOffer Deal, ClanVote Vote)>();
            foreach (var old in m.Votes)
            {
                var voter = old.Voter;
                var offers = _bids.Where(b => b.To == voter).ToArray();
                if (voter == _player && _manual == null) continue;
                bool applying = m.Applicants.Contains(voter);
                if (!applying && old.Target != null && offers.Length == 0) continue;
                if (voter == _manual)
                {
                    var options = new List<object> { null };
                    foreach (var deal in offers)
                    {
                        int before = options.Count;
                        foreach (var vote in ManualVotes(deal.From))
                            options.Add((deal, vote));
                        if (_roundTrace != null && options.Count == before)
                        {
                            var detail = _roundTrace.Details[deal];
                            detail.Stock = _personal.Influence;
                            var unavailable = SettlementVoteCostModel.PayableTier(SettlementVoteCostModel.MaxWeight,
                                detail.Stock, weight => _personalQuotes[weight]);
                            detail.Failure = unavailable.Failure;
                            detail.Price = unavailable.LastPrice;
                        }
                    }
                    if (applying) options.Add(Abstain(voter));
                    if (applying || old.Target == null)
                        foreach (var candidate in m.Applicants.Where(c => c != voter && !offers.Any(o => o.From == c)))
                            options.AddRange(ManualVotes(candidate));
                    if (options.Count == 1) continue;
                    var prompt = Ask(CouncilQuestion.Accept, options.ToArray());
                    yield return prompt;
                    if (prompt.Answer is ClanVote free) choices[voter] = (null, free);
                    else if (prompt.Answer != null) choices[voter] = ((CouncilOffer, ClanVote))prompt.Answer;
                }
                else
                {
                    var choice = Consider(old, offers);
                    if (choice.Vote != null) choices[voter] = choice;
                }
            }
            var exiting = new HashSet<Clan>(m.Applicants.Where(choices.ContainsKey));
            foreach (var invalid in choices.Where(pair => exiting.Contains(pair.Value.Vote.Target)).ToArray())
            {
                if (_roundTrace != null && invalid.Value.Deal != null) _roundTrace.Details[invalid.Value.Deal].Conflict = true;
                choices.Remove(invalid.Key);
            }
            var acceptedDeals = choices.Values.Select(c => c.Deal).Where(d => d != null).ToArray();
            if (_roundTrace != null)
                foreach (var deal in acceptedDeals) _roundTrace.Details[deal].Accepted = true;
            exiting.IntersectWith(choices.Keys);
            m.Applicants = m.Applicants.Where(c => !exiting.Contains(c)).ToArray();
            m.Agreements = m.Agreements.Where(a => !exiting.Contains(a.From) && !choices.ContainsKey(a.To))
                .Concat(acceptedDeals).ToArray();
            m.Votes = m.Votes.Select(old => choices.TryGetValue(old.Voter, out var accepted) ? accepted.Vote :
                old.Target != null && exiting.Contains(old.Target) ? Abstain(old.Voter) : old).ToArray();
        }
    }
}
