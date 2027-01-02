// One meeting per active bloc and fief. The iterator pauses only for the player's own choices.
// No native writes or kingdom turns occur here. An agreement remains provisional until the final ballot.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.ClanDevelopment.Behaviors;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using TaleWorlds.CampaignSystem;
using static ModifiedPolitics.SettlementAllocation.Models.CouncilNegotiationModel;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal sealed class FiefCouncilModel
    {
        private readonly FiefCouncil _meeting;
        private long _liveSpent;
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
        private bool _changed;
        private CouncilRoundTrace _roundTrace;
        // Bound by the campaign service; isolated policy fixtures can still run without a campaign.
        internal Func<Clan, ClanVote> NegotiatedVote;
        internal Func<Clan, long> CommittedGold;
        internal Func<CouncilOffer, ClanVote, int, bool, NegotiationLogContext, bool> SubmitAgreement;
        internal Func<CouncilOffer, NegotiationLogContext> OfferLog;
        internal Func<CouncilOffer, ClanVote, string> ProposePlayerAgreement;
        internal Func<string, ClanVote, bool> AnswerPlayerAgreement;
        internal Func<IEnumerable<CouncilPrompt>> ResumePlayerAgreements;
        internal bool HasManualPlayer => _manual != null;
        internal Action ValidateAgreements;
        internal Action<Clan> RevokeAgreement;

        /// <summary>Apply current selected contracts without pinning their votes against competing proposals.</summary>
        internal void RefreshAgreements()
        {
            ValidateAgreements?.Invoke();
            if (NegotiatedVote == null) return;
            foreach (var voter in _meeting.Votes.Select(v => v.Voter).ToArray())
            {
                var vote = NegotiatedVote(voter);
                if (vote != null && vote.Target != null && _meeting.Applicants.Contains(vote.Target))
                {
                    var old = _meeting.Votes.Single(v => v.Voter == voter);
                    if (old.Target != vote.Target || old.VoteWeight != vote.VoteWeight)
                        ApplyChoice(voter, vote, null, null);
                }
            }
        }

        /// <summary>The same live support-action quote serves AI offers and player packages.</summary>
        internal (int Amount, ClanVote Vote) QuoteFor(Clan from, Clan voter, Action<string> trace = null, int? gift = null)
        {
            using var timing = CouncilActionDiagnostics.Measure(CouncilWork.Quote);
            if (!_inputs.TryGetValue(voter, out var input)) return (-1, null);
            return FiefSupportPriceModel.QuoteState(from, voter, _meeting.Applicants, _meeting.Votes, input,
                _willingness.TryGetValue(voter, out double own) ? own : 0,
                Math.Max(0, Remaining(from)), gift, trace);
        }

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
                Published = _meeting.Agreements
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

        /// <summary>Quote an abstaining player's voluntary support without writing campaign resources.</summary>
        internal ClanVote[] QuoteManualSupport(Clan candidate)
        {
            var old = _meeting.Votes.SingleOrDefault(v => v.Voter == _manual);
            if (_manual == null || _personal == null || candidate == null || candidate == _manual ||
                !_meeting.Applicants.Contains(candidate) || _meeting.Applicants.Contains(_manual) ||
                _meeting.Prepaid.Contains(_manual) || old == null || old.Target != null || old.VoteWeight != 0 ||
                _meeting.Agreements.Any(a => a.To == _manual)) return Array.Empty<ClanVote>();
            return Enumerable.Range(1, SettlementVoteCostModel.MaxWeight).Select(weight =>
                new ClanVote(_manual, candidate, _personal.Quote(weight), weight))
                .Where(v => v.Influence > 0 && v.Influence <= _manual.Influence).ToArray();
        }

        /// <summary>Requote at confirmation; only replace the player's existing abstention, without paying influence.</summary>
        internal bool ApplyManualSupport(Clan candidate, int weight, int quotedCost)
        {
            var vote = QuoteManualSupport(candidate).SingleOrDefault(v => v.VoteWeight == weight && v.Influence == quotedCost);
            if (vote == null) return false;
            ApplyChoice(_manual, vote, null, null);
            return true;
        }

        /// <summary>Only an unpledged non-candidate's positive temporary ballot may be withdrawn.</summary>
        internal bool CanRevokeManualSupport()
        {
            if (_manual == null || _meeting.Applicants.Contains(_manual) || _meeting.Prepaid.Contains(_manual) ||
                _meeting.Agreements.Any(a => a.To == _manual || a.From == _manual)) return false;
            var vote = _meeting.Votes.SingleOrDefault(v => v.Voter == _manual);
            return vote != null && vote.Target != null && vote.Target != _manual && vote.VoteWeight > 0;
        }

        /// <summary>Withdraw only the player's temporary ballot; no influence, gold, agreement or other ballot is mutated.</summary>
        internal bool RevokeManualSupport()
        {
            if (!CanRevokeManualSupport()) return false;
            RevokeAgreement?.Invoke(_manual);
            _meeting.Votes = _meeting.Votes.Select(v => v.Voter == _manual ? Abstain(_manual) : v).ToArray();
            _changed = true;
            return true;
        }

        /// <summary>Voluntary player withdrawal uses the existing candidacy exit rules.</summary>
        internal bool WithdrawManualCandidacy()
        {
            if (_manual == null || !_meeting.Applicants.Contains(_manual) ||
                _meeting.Prepaid.Contains(_manual)) return false;
            ApplyChoice(_manual, Abstain(_manual), null, null);
            ValidateAgreements?.Invoke();
            return true;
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
                if (m.Prepaid.Contains(voter))
                {
                    initial.Add(seed);
                    continue;
                }
                bool applying = m.Applicants.Contains(voter);
                var ballot = applying && seed.Target == voter && seed.VoteWeight > 0 ? seed : Abstain(voter);
                if (applying && voter == _manual && !m.FixedPlayerOpening)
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
            if (ResumePlayerAgreements != null)
                foreach (var prompt in ResumePlayerAgreements()) yield return prompt;
            RefreshAgreements();
            if (m.Trace != null)
            {
                m.Trace.Initial = m.Votes;
                m.Trace.Budgets = _budgets;
                m.Trace.Willingness = _willingness;
                if (m.Trace.Calculations) m.Trace.Wealth = _wealth;
            }
            if (m.StepRounds) yield return Boundary();
            if (m.Applicants.Length > 1)
            {
                for (int round = 1; round <= MaxRounds; round++)
                {
                    m.Rounds = round;
                    _changed = false;
                    if (m.Trace != null)
                        _roundTrace = new CouncilRoundTrace { Round = round };
                    foreach (var prompt in PlayRound()) yield return prompt;
                    if (_roundTrace != null)
                        m.Trace.Rounds.Add(_roundTrace);
                    if (m.Applicants.Length <= 1) break;
                    // A quiet round cannot bypass a stricter upcoming cut.
                    if (round >= 2 && round < MaxRounds && !_changed &&
                        !m.Applicants.Any(c => Elimination(c, MaxRounds).HasValue))
                    {
                        m.Stable = true;
                        break;
                    }
                    if (m.StepRounds && round < MaxRounds) yield return Boundary();
                }
            }
            var leaders = Leaders(m.Applicants, m.Votes);
            if (leaders.Length == 0) yield break;
            // In the interactive round screen the player chair must choose the
            // nominee from all remaining applicants, regardless of vote rank.
            if (m.StepRounds && m.Chair == _manual)
            {
                m.Tied = leaders.Length > 1;
                var decision = Ask(CouncilQuestion.Tie, m.Applicants.Cast<object>().ToArray());
                decision.Round = m.Rounds + 1;
                yield return decision;
                m.Nominee = (Clan)decision.Answer;
                yield break;
            }
            if (leaders.Length == 1 && m.Applicants.Length == 1)
            {
                m.Nominee = leaders[0];
                yield break;
            }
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


        /// <summary>Capture public live ballots for the independent faction view without running another actor.</summary>
        internal CouncilPrompt PublicState() => Boundary();

        /// <summary>Quote against the current round, including the recipient's incumbent agreement and alternatives.</summary>
        internal (int Amount, ClanVote Vote) QuoteLive(Clan voter)
            => QuoteLiveDetailed(voter, null, null);

        /// <summary>Capture boundary pricing inputs without changing the ballot.</summary>
        internal (int Amount, ClanVote Vote) QuoteLiveDetailed(Clan voter, int? submittedGift, Action<string> trace)
        {
            using var timing = CouncilActionDiagnostics.Measure(CouncilWork.Quote);
            if (SubmitAgreement != null)
            {
                if (!_inputs.TryGetValue(voter, out var sharedInput)) return (-1, null);
                int budget = Math.Max(0, Remaining(_player));
                int searchCap = Math.Max(budget, submittedGift ?? Math.Max(0, _player.Gold - (int)(CommittedGold?.Invoke(_player) ?? 0)));
                trace?.Invoke(CouncilDiagnostics.T("{=MP_QuoteBudget}The automatic bidding budget remaining is {V0} denars. This voluntary player offer is assessed over a range of {V1} denars; the submitted amount is {V2}. Existing promises are still checked before signing.", budget, searchCap, submittedGift?.ToString() ?? CouncilDiagnostics.T("{=MP_QuoteBundle}one whole package, not allocated per fief")));
                return FiefSupportPriceModel.QuoteState(_player, voter, _meeting.Applicants, _meeting.Votes, sharedInput,
                    _willingness.TryGetValue(voter, out double own) ? own : 0, searchCap, submittedGift, trace);

            }
            var m = _meeting;
            if (voter == _player || !m.Applicants.Contains(_player) || m.Prepaid.Contains(voter) ||
                !_inputs.TryGetValue(voter, out var input)) { trace?.Invoke(CouncilDiagnostics.OfferReason("IneligiblePlayerOrRecipientOrPrepaid")); return (-1, null); }
            var old = m.Votes.SingleOrDefault(v => v.Voter == voter);
            if (old == null || old.Target == _player) { trace?.Invoke(CouncilDiagnostics.OfferReason(old == null ? "MissingBallot" : "AlreadySupportsPlayer")); return (-1, null); }
            double max = m.Applicants.Max(c => input.Threat(c).Value);
            var quotes = new int[5];
            for (int i = 1; i < quotes.Length; i++) quotes[i] = input.Quote(i);
            SettlementSupport Support(Clan c, double bonus, ClanVote pledge = null) =>
                SettlementInterestModel.EvaluateSupport(input, max, input.Threat(c).Value, input.Saturation(c),
                    bonus, weight => quotes[weight], pledge);
            var held = m.Agreements.SingleOrDefault(a => a.To == voter);
            bool applying = m.Applicants.Contains(voter);
            int Total(Clan c) => m.Votes.Where(v => v.Target == c).Sum(v => v.VoteWeight);
            double baseline = applying
                ? SettlementInterestModel.EvaluateSelf(_willingness[voter], input.Influence, Total(voter),
                    m.Applicants.Max(Total)).Score - SettlementInterestModel.InfluenceCost(old.Influence, input.Influence)
                : old.Target == null ? 0 : Support(old.Target,
                    held == null ? 0 : Bonus(held.Amount, _wealth[voter], held.Periodic), old).Utility;
            var alternatives = trace == null ? null : new List<string>();
            if (alternatives != null)
                try { alternatives.Add(CouncilDiagnostics.OfferIncumbent(CouncilDiagnostics.OfferChoice(old, applying), baseline, quotes, input.Personality)); }
                catch { /* Scoring diagnostics are optional. */ }
            foreach (var c in m.Applicants.Where(c => c != voter && c != _player))
            {
                var other = Support(c, 0);
                if (alternatives != null)
                    try { alternatives.Add(CouncilDiagnostics.OfferAlternative(c, other)); }
                    catch { /* Scoring diagnostics are optional. */ }
                if (other.Weight > 0) baseline = Math.Max(baseline, other.Utility);
            }
            int cap = Math.Max(0, Remaining(_player));
            int amount = FiefSupportPriceModel.Minimum(cap, _wealth[voter], baseline, b => Support(_player, b));
            if (trace != null)
            {
                try
                {
                    trace(string.Join(" ", alternatives));
                    trace(CouncilDiagnostics.OfferInputs(max, input.Threat(_player).Value, input.Saturation(_player),
                        _willingness[_player], _wealth[_player], _budgets[_player], cap));
                    var atCap = Support(_player, Bonus(cap, _wealth[voter], false));
                    trace(CouncilDiagnostics.OfferCalculation(true, m.Rounds, cap, _wealth[voter], input.Influence,
                        baseline, Bonus(cap, _wealth[voter], false), atCap, amount));
                    if (amount >= 0)
                    {
                        double minBonus = Bonus(amount, _wealth[voter], false);
                        trace(CouncilDiagnostics.OfferMinimumScore(amount, minBonus, Support(_player, minBonus)));
                    }
                    if (submittedGift.HasValue)
                    {
                        double bonus = Bonus(submittedGift.Value, _wealth[voter], false);
                        var offered = Support(_player, bonus);
                        trace(CouncilDiagnostics.OfferSubmittedScore(submittedGift.Value, baseline, bonus, offered));
                    }
                }
                catch { /* Diagnostic evaluation cannot change the offer result. */ }
            }
            if (amount < 0) return (-1, null);
            var result = Support(_player, Bonus(amount, _wealth[voter], false));
            return (amount, new ClanVote(voter, _player, result.Price, result.Weight, (float)result.Utility));
        }

        /// <summary>Apply a prepaid deal before the native transfer event. It replaces pending, unpaid council offers;
        /// subsequent AI turns cannot overwrite it or create another payment obligation.</summary>
        internal void ApplyLive(ClanVote vote, int gift = 0)
        {
            _liveSpent += gift;
            ApplyChoice(vote.Voter, vote, null, null);
            _meeting.Prepaid.Add(vote.Voter);
        }
        /// <summary>A round boundary snapshots public state and performs no mutations or random draws.</summary>
        private CouncilPrompt Boundary() => new CouncilPrompt
        {
            Question = CouncilQuestion.RoundBoundary, Round = _meeting.Rounds,
            Candidates = _meeting.Applicants.ToArray(), PublicVotes = _meeting.Votes.ToArray(),
            Published = _meeting.Agreements.ToArray(), Options = Array.Empty<object>()
        };
        /// <summary>Use the existing lineage service for this pair only, never the recipient and a rival.</summary>
        internal static bool Related(Clan from, Clan to)
        {
            var lineage = ClanDevelopmentBehavior.Current?.Lineages;
            return lineage != null && lineage.TryGetCommonAncestorId(from.StringId, to.StringId, out _);
        }

        /// <summary>Check the live standings on the applicant's own turn. Later rounds use stricter kingdom gaps.</summary>
        private SettlementVoteProjection? Elimination(Clan voter, int round)
        {
            // The automatic withdrawal policy makes decisions for AI only. A player
            // retains their candidacy until they explicitly choose otherwise.
            if (voter == _player || round == 1 || _landless.Contains(voter) || !_meeting.Applicants.Contains(voter)) return null;
            int Total(Clan c) => _meeting.Votes.Where(v => v.Target == c).Sum(v => v.VoteWeight);
            var table = new SettlementCooperationModel.Standings(round - 1, _meeting.Applicants.Select(Total));
            var position = table.Project(Total(voter));
            return position.Allowed ? (SettlementVoteProjection?)null : position;
        }

        /// <summary>One active turn per member. Each invitation is answered before any further bid.</summary>
        private IEnumerable<CouncilPrompt> PlayRound()
        {
            var m = _meeting;
            var order = m.Votes.Select(v => v.Voter).ToArray();
            SettlementCooperationModel.Shuffle(order, _draw);
            foreach (var actor in order)
            {
                RefreshAgreements();
                if (m.Applicants.Length <= 1) yield break;
                if (m.Prepaid.Contains(actor)) continue;
                var exit = Elimination(actor, m.Rounds);
                if (exit.HasValue)
                {
                    ApplyChoice(actor, Abstain(actor), null, exit);
                    if (m.Applicants.Length == 1) yield break;
                }
                // In the round-based screen, the player controls their ballot between rounds.
                // Do not ask for a second stance during the AI turn.
                if (actor == _player && (actor != _manual || m.StepRounds)) continue;
                if (NegotiatedVote?.Invoke(actor) == null)
                    foreach (var prompt in Decide(actor, null, null)) yield return prompt;
                if (m.Applicants.Length <= 1) yield break;
                if (m.Applicants.Contains(actor) && !(m.StepRounds && actor == _manual))
                    foreach (var prompt in Propose(actor)) yield return prompt;
            }
        }

        /// <summary>Only live agreements reserve funds. Recompute available gold after every reply.</summary>
        private IEnumerable<CouncilPrompt> Propose(Clan from)
        {
            var m = _meeting;
            int budget = _budgets[from];
            // The round-based screen handles player support directly; AI offers must not
            // interrupt the round or create a provisional payment to the player.
            var targets = m.Votes.Select(v => v.Voter).Where(c => c != from && !m.Prepaid.Contains(c) &&
                (c != _player || SubmitAgreement == null && !m.StepRounds)).ToArray();
            SettlementCooperationModel.Shuffle(targets, _draw);
            foreach (var to in targets)
            {
                if (m.Applicants.Length <= 1) yield break;
                int free = Remaining(from);
                var old = m.Agreements.SingleOrDefault(a => a.From == from && a.To == to);
                int reserved = old?.Amount ?? 0;
                int available = free + reserved;
                var current = m.Votes.Single(v => v.Voter == to);
                int competing = m.Agreements.Where(b => b.From != from && b.To == to)
                    .Select(b => b.Amount).DefaultIfEmpty().Max();
                CouncilOffer offer = null;
                CouncilBidTrace detail = null;
                int proposed = 0;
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
                    proposed = quote.Amount;
                    if (quote.Amount > reserved)
                        offer = new CouncilOffer(from, to, quote.Amount, _draw(4) == 0);
                    if (m.Trace?.Calculations == true)
                        detail = new CouncilBidTrace
                        {
                            Votes = current.VoteWeight, Competing = competing, Relation = relation, Related = related,
                            Chance = quote.Chance, Roll = quote.Roll, BaseAmount = quote.BaseAmount,
                            Raised = quote.Raised, Capped = quote.Capped
                        };
                }
                if (offer == null && _roundTrace != null)
                {
                    detail ??= new CouncilBidTrace();
                    detail.Available = free;
                    detail.Reserved = reserved;
                    _roundTrace.Actions.Add(new CouncilActionTrace
                    {
                        Before = current, After = current, Bidder = from, Bid = detail, Proposed = proposed,
                        Skip = available <= reserved ? CouncilBidSkip.Budget : from == _manual ? CouncilBidSkip.Manual
                            : current.Target == from && competing == 0 ? CouncilBidSkip.Backed
                            : proposed == 0 ? CouncilBidSkip.Probability : CouncilBidSkip.Existing
                    });
                }
                if (offer != null)
                {
                    if (_roundTrace != null)
                    {
                        _roundTrace.Bids++;
                        detail ??= new CouncilBidTrace();
                        detail.Reserved = reserved;
                        detail.Player = to == _player;
                        detail.Unattended = detail.Player && _manual == null;
                    }
                    foreach (var prompt in Decide(to, offer, detail)) yield return prompt;
                }
            }
        }

        /// <summary>Only the recipient can see its own utility. Neither price nor old votes specify the new strength.</summary>
        private (CouncilOffer Deal, ClanVote Vote) Consider(ClanVote old, CouncilOffer invitation, CouncilActionTrace action)
        {
            var m = _meeting;
            var voter = old.Voter;
            var input = _inputs[voter];
            if (!_threats.TryGetValue(voter, out var threats))
            {
                // Applicants only leave. Reuse the private inputs but recompute the live maximum at every decision.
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
            if (applying && action != null) action.SelfNet = self.Score - selfCost;
            double baseline = applying ? self.Score - selfCost
                : old.Target == null ? 0 : Support(old.Target, held == null ? 0 : Money(held), old).Utility;
            double best = Math.Max(0, baseline);
            (CouncilOffer Deal, ClanVote Vote) choice = default;
            if (applying && old.VoteWeight > 0 && baseline <= 0) choice = (null, Abstain(voter));

            // Each bidder competes once. Only applicants and abstainers seek new unpaid partners.
            foreach (var candidate in m.Applicants)
            {
                if (candidate == voter) continue;
                var offer = invitation?.From == candidate ? invitation : null;
                if (offer == null && !applying && old.Target != null) continue;
                double bonus = offer == null ? 0 : Money(offer);
                var result = Support(candidate, bonus);
                if (action != null && offer == null)
                    (action.Alternatives ??= new List<(Clan, SettlementSupport)>()).Add((candidate, result));
                if (offer != null && _roundTrace != null)
                {
                    var trace = action.Bid;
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

        /// <summary>Resolve one active choice or one offer. A rejected offer cannot be accepted later.</summary>
        private IEnumerable<CouncilPrompt> Decide(Clan voter, CouncilOffer offer, CouncilBidTrace detail)
        {
            var m = _meeting;
            // Player stances are explicit card actions, never an AI-turn acceptance prompt.
            if (voter == _player && (m.StepRounds || SubmitAgreement != null && offer != null)) yield break;
            var old = m.Votes.Single(v => v.Voter == voter);
            if (offer != null && SubmitAgreement != null && voter != _player)
            {
                using var log = OfferLog?.Invoke(offer);
                var quote = QuoteFor(offer.From, voter, log?.DetailsEnabled == true ? log.Detail : (Action<string>)null, offer.Amount);
                bool accepted = SubmitAgreement(offer, quote.Vote, quote.Amount, false, log);
                log?.Complete(CouncilDiagnostics.T("{=MP_NegotiationDecision}The whole offer was {V0}. Quoted minimum: {V1}; offered amount: {V2}. Existing commitments and resources were checked separately; no payment is made at this point.",
                    CouncilDiagnostics.T(accepted ? "{=MP_NegotiationAccepted}accepted" : "{=MP_NegotiationDeclined}declined"), CouncilDiagnostics.OfferMinimumText(quote.Amount), offer.Amount));
                if (detail != null) detail.Accepted = accepted;
                RefreshAgreements();
                yield break;
            }
            bool applying = m.Applicants.Contains(voter);
            if (offer == null && !applying && old.Target != null) yield break;
            (CouncilOffer Deal, ClanVote Vote) choice = default;
            var trace = _roundTrace == null ? null : new CouncilActionTrace { Before = old, Offer = offer, Bid = detail };
            bool? resolvedAccepted = null;
            if (voter == _manual)
            {
                var options = new List<object> { null };
                if (offer != null)
                {
                    foreach (var vote in ManualVotes(offer.From)) options.Add((offer, vote));
                    if (detail != null && options.Count == 1)
                    {
                        detail.Stock = _personal.Influence;
                        var unavailable = SettlementVoteCostModel.PayableTier(SettlementVoteCostModel.MaxWeight,
                            detail.Stock, weight => _personalQuotes[weight]);
                        detail.Failure = unavailable.Failure;
                        detail.Price = unavailable.LastPrice;
                    }
                }
                if (applying) options.Add(Abstain(voter));
                if (applying || old.Target == null)
                    foreach (var candidate in m.Applicants.Where(c => c != voter && c != offer?.From))
                        options.AddRange(ManualVotes(candidate));
                if (options.Count > 1)
                {
                    var proposedVote = options.OfType<ValueTuple<CouncilOffer, ClanVote>>().Select(x => x.Item2).FirstOrDefault();
                    string pending = offer != null && proposedVote != null ? ProposePlayerAgreement?.Invoke(offer, proposedVote) : null;
                    var prompt = Ask(CouncilQuestion.Accept, options.ToArray(), offer?.From);
                    if (offer != null) prompt.Published = m.Agreements.Concat(new[] { offer }).ToArray();
                    try
                    {
                        yield return prompt;
                        if (prompt.Answer is ClanVote free) choice = (null, free);
                        else if (prompt.Answer != null) choice = ((CouncilOffer, ClanVote))prompt.Answer;
                        if (pending != null)
                        {
                            bool accepted = AnswerPlayerAgreement(pending, choice.Deal != null ? choice.Vote : null);
                            resolvedAccepted = accepted;
                            pending = null;
                            if (accepted) { ApplyChoice(voter, choice.Vote, null, null, trace); RefreshAgreements(); }
                            choice = choice.Deal == null ? choice : default;
                        }
                    }
                    finally { if (pending != null) AnswerPlayerAgreement(pending, null); }
                }
            }
            else if (voter != _player) choice = Consider(old, offer, trace);

            if (choice.Vote != null)
            {
                if (SubmitAgreement != null && choice.Deal != null)
                {
                    if (SubmitAgreement(choice.Deal, choice.Vote, 0, true, null))
                        ApplyChoice(voter, choice.Vote, null, null, trace);
                    RefreshAgreements();
                }
                else ApplyChoice(voter, choice.Vote, choice.Deal, null, trace);
            }
            if (trace != null && offer != null)
            {
                detail.Accepted = resolvedAccepted ?? choice.Deal != null;
                detail.Available = Remaining(offer.From);
                if (detail.Accepted) _roundTrace.Accepted++;
            }
            if (trace != null && choice.Vote == null && resolvedAccepted != true)
            {
                trace.After = old;
                _roundTrace.Actions.Add(trace);
            }
        }

        private int Remaining(Clan payer) =>
            (int)Math.Max(0, _budgets[payer] - (CommittedGold?.Invoke(payer) ?? (payer == _player ? _liveSpent : 0)) -
                _meeting.Agreements.Where(a => a.From == payer).Sum(a => (long)a.Amount));

        /// <summary>Publish the new ballot immediately. Retire outgoing claims and their promises
        /// together. Displaced supporters abstain until their next turn or invitation. No gold changes hands.</summary>
        private void ApplyChoice(Clan voter, ClanVote vote, CouncilOffer deal, SettlementVoteProjection? exit,
            CouncilActionTrace trace = null)
        {
            var m = _meeting;
            bool leaving = m.Applicants.Contains(voter);
            var before = m.Votes.Single(v => v.Voter == voter);
            var prior = m.Agreements.SingleOrDefault(a => a.To == voter);
            int count = m.Agreements.Length;
            int revoked = m.Votes.Count(v => v.Voter != voter && v.Target == voter);
            if (_roundTrace != null && leaving)
            {
                trace ??= new CouncilActionTrace { Before = before };
                trace.Supporters = m.Votes.Where(v => v.Voter != voter && v.Target == voter).Select(v => v.Voter).ToArray();
                trace.CancelledOffers = m.Agreements.Where(a => a.From == voter).ToArray();
            }
            if (leaving) m.Applicants = m.Applicants.Where(c => c != voter).ToArray();
            var kept = m.Agreements.Where(a => a.From != voter && a.To != voter);
            m.Agreements = (deal == null ? kept : kept.Append(deal)).ToArray();
            m.Votes = m.Votes.Select(v => v.Voter == voter ? vote :
                v.Target == voter ? Abstain(v.Voter) : v).ToArray();
            _changed = true;
            if (_roundTrace == null) return;
            _roundTrace.Released += count + (deal == null ? 0 : 1) - m.Agreements.Length;
            trace ??= new CouncilActionTrace { Before = before };
            trace.After = vote;
            trace.Revoked = revoked;
            trace.Withdrew = leaving;
            trace.Elimination = exit;
            trace.Replaced = prior;
            _roundTrace.Actions.Add(trace);
        }
    }
}
