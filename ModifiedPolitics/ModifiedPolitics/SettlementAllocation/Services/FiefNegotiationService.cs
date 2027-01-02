// Player package submission. The campaign journal owns complete agreements; native heroes own gold.
// UI and AI share quotes, combination evaluation and phase settlement. Submission never transfers gold.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Behaviors;
using ModifiedPolitics.PoliticalBloc.Diagnostics;
using ModifiedPolitics.SettlementAllocation.Behaviors;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Services
{
    internal enum FiefDealResult { Changed, Impossible, Insufficient, Accepted, TransferError }

    internal static class FiefNegotiationService
    {
        /// <summary>Reject any impossible item before comparing the package total. Excess is a voluntary gift.</summary>
        internal static FiefDealResult Assess(int[] prices, int gift, out long minimum)
        {
            minimum = 0;
            if (prices.Length == 0 || gift < 0) return FiefDealResult.Changed;
            foreach (int price in prices)
            {
                if (price < 0) return FiefDealResult.Impossible;
                minimum += price;
            }
            return minimum <= gift ? FiefDealResult.Accepted : FiefDealResult.Insufficient;
        }

        /// <summary>Validate the current campaign and every individual claim. No election preparation, RNG,
        /// promise or payment occurs while any proposal could still fail.</summary>
        internal static FiefDealResult Submit(PoliticalBlocBehavior blocs, Clan target, Hero recipient,
            SettlementClaimantDecision[] decisions, int gift)
        {
            var player = Clan.PlayerClan;
            var kingdom = player?.Kingdom;
            var payer = Hero.MainHero;
            var behavior = Campaign.Current.GetCampaignBehavior<SettlementAllocationBehavior>();
            var first = decisions?.FirstOrDefault(d => d != null);
            bool kingdomPhase = first != null && behavior?.Coordinator.HasKingdomSession(first) == true;
            using var performance = CouncilActionDiagnostics.Begin(first, kingdomPhase,
                first == null ? 0 : behavior?.Coordinator.Meetings.LiveState(first)?.Round ?? 0, true);
            using var log = new NegotiationLogContext(player, target,
                string.Join(", ", decisions?.Select(d => d?.Settlement?.Name?.ToString() ?? "") ?? Array.Empty<string>()),
                CouncilDiagnostics.T(kingdomPhase ? "{=MP_ElectionVoting}Council vote" : "{=MP_MeetingTitle}Faction meeting"),
                first == null ? 0 : behavior?.Coordinator.Meetings.LiveState(first)?.Round ?? 0, gift, true);
            log.Summary(CouncilDiagnostics.T("{=MP_OfferSubmitted}The player offered {V0} denars to {V1} for support over {V2}. The player has {V3} denars; the recipient has {V4} denars.",
                gift, recipient?.Name, string.Join(", ", decisions?.Select(d => d?.Settlement?.Name?.ToString() ?? CouncilDiagnostics.T("{=MP_PlayerFiefUnknown}unknown")) ?? Array.Empty<string>()), payer?.Gold, recipient?.Gold));
            string invalid = null;
            if (kingdom == null || behavior == null) invalid = "CampaignUnavailable";
            else if (target == null || target == player || target.Kingdom != kingdom) invalid = "InvalidTarget";
            else if (!blocs.CanDisplayRosters(kingdom)) invalid = "RosterUnavailable";
            else if (player.Leader != payer || recipient == null || recipient == payer || target.Leader != recipient || recipient.IsDead) invalid = "InvalidRecipient";
            else if (gift < 0 || gift > payer.Gold) invalid = "InvalidGift";
            else if (recipient.Gold > int.MaxValue - gift) invalid = "RecipientGoldOverflow";
            else if (decisions == null || decisions.Length == 0 || decisions.Any(d => d?.Settlement == null) ||
                decisions.Select(d => d.Settlement).Distinct().Count() != decisions.Length) invalid = "InvalidProposal";
            if (invalid != null)
            {
                log.Complete(CouncilDiagnostics.T("{=MP_OfferRejected}The offer of {V0} denars could not be submitted: {V1}.", gift, CouncilDiagnostics.OfferReason(invalid)), true);
                return FiefDealResult.Changed;
            }

            var coordinator = behavior.Coordinator;
            var archive = behavior.Councils;
            NegotiationPhase? phase = null;
            var votes = new Dictionary<SettlementClaimantDecision, ClanVote>();
            var prices = new int[decisions.Length];
            var model = new SettlementAllocationModel();
            if (decisions.Length > 1)
                log.Detail(CouncilDiagnostics.T("{=MP_OfferBundleScoring}This offer covers several fiefs. The game finds a minimum price for each fief and compares their sum with the total offer; it does not assign the offer to individual fiefs or calculate a score from the whole payment for each one."));
            for (int i = 0; i < decisions.Length; i++)
            {
                var d = decisions[i];
                string reason = null;
                if (d.Kingdom != kingdom) reason = "WrongKingdom";
                else if (!coordinator.Meetings.CanNegotiate(d) && !coordinator.HasKingdomSession(d)) reason = "MeetingUnavailable";
                else if (!coordinator.HasKingdomSession(d) && coordinator.TryGetElection(d, out _)) reason = "ElectionAlreadyPrepared";
                else if (!behavior.TryGetClaimState(d.Settlement, out var state) || state != PlayerClaimState.Claim) reason = "PlayerHasNoActiveClaim";
                else if (!coordinator.HasKingdomSession(d) && archive.Contains(d)) reason = "CouncilAlreadyArchived";
                if (reason != null)
                {
                    log.Complete(CouncilDiagnostics.T("{=MP_OfferFiefRejected}The offer for {V0} could not be submitted: {V1}.", d.Settlement.Name, CouncilDiagnostics.OfferReason(reason)), true);
                    return FiefDealResult.Changed;
                }
                var currentPhase = coordinator.HasKingdomSession(d) ? NegotiationPhase.Kingdom : NegotiationPhase.Faction;
                if (phase.HasValue && phase.Value != currentPhase)
                {
                    log.Reject("StateChanged", CouncilDiagnostics.T("{=MP_NegotiationMixedPhases}Offer refused: the selected fiefs belong to different negotiation phases."));
                    return FiefDealResult.Changed;
                }
                phase = currentPhase;
                var roster = currentPhase == NegotiationPhase.Kingdom ? model.GetEligibleVoters(d).ToArray() : blocs.MeetingRosters(kingdom, model.GetEligibleVoters(d).ToArray())
                    .SingleOrDefault(r => r.Contains(player) && r.Contains(target));
                if (roster == null)
                {
                    log.Complete(CouncilDiagnostics.T("{=MP_OfferFiefRejected}The offer for {V0} could not be submitted: {V1}.", d.Settlement.Name, CouncilDiagnostics.OfferReason("NoSharedFactionRoster")), true);
                    return FiefDealResult.Changed;
                }
                if (log.DetailsEnabled)
                    log.Detail(CouncilDiagnostics.T("{=MP_NegotiationFiefSection}Support calculation for {V0}:", d.Settlement.Name));
                Action<string> trace = log.DetailsEnabled ? log.Detail : (Action<string>)null;
                int? singleGift = decisions.Length == 1 ? gift : (int?)null;
                var quote = currentPhase == NegotiationPhase.Kingdom ? coordinator.QuoteKingdomOffer(d, player, target, singleGift, trace) : coordinator.Meetings.HasRoundSession(d) ? coordinator.Meetings.QuoteRoundDetailed(d, target, singleGift, trace)
                    : FiefSupportPriceModel.QuoteDetailed(d, target, roster, c => null, singleGift, trace);
                prices[i] = quote.Amount;
                votes.Add(d, quote.Vote);
            }
            var outcome = Resolve(prices, gift, amount => behavior.Negotiations.Submit(player, target, phase.Value, votes, prices, amount, false, null, log) ? FiefDealResult.Accepted : FiefDealResult.Insufficient, out long minimum);
            string outcomeReason = log.LastIssue ?? (outcome == FiefDealResult.Impossible ? "NoFeasibleQuoteWithinBudgetOrIneligible" : outcome == FiefDealResult.Insufficient ? "GiftBelowMinimum" : outcome == FiefDealResult.TransferError ? "GoldTransferError" : outcome == FiefDealResult.Accepted ? "Accepted" : "StateChanged");
            string total = outcome == FiefDealResult.Impossible ? CouncilDiagnostics.T("{=MP_OfferTotalUnavailable}The total minimum is unavailable.") :
                CouncilDiagnostics.T("{=MP_OfferTotal}The total minimum is {V0} denars.", minimum);
            log.Complete(CouncilDiagnostics.T("{=MP_OfferResult}The offer was {V0} denars. Result: {V1}. {V2}", gift, CouncilDiagnostics.OfferReason(outcomeReason), total), outcome != FiefDealResult.Accepted);
            return outcome;
        }

        /// <summary>Only the entire package can commit. The calculated minimum is a threshold, never a discount.</summary>
        internal static FiefDealResult Resolve(int[] prices, int gift, Func<int, FiefDealResult> commit, out long minimum)
        {
            var result = Assess(prices, gift, out minimum);
            return result == FiefDealResult.Accepted ? commit(gift) : result;
        }

    }
}
