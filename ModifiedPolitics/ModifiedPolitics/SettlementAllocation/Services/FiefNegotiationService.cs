// Player fief negotiations. Native heroes own gold and the campaign council archive owns prepaid votes.
// Only a fully priced package may publish promises and dispatch a single native transfer.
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
using TaleWorlds.CampaignSystem.Actions;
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
            if (kingdom == null || behavior == null || target == null || target == player || target.Kingdom != kingdom ||
                !blocs.CanDisplayRosters(kingdom) || player.Leader != payer || recipient == null || recipient == payer ||
                target.Leader != recipient || recipient.IsDead || gift < 0 || gift > payer.Gold ||
                recipient.Gold > int.MaxValue - gift || decisions == null || decisions.Length == 0 ||
                decisions.Any(d => d?.Settlement == null) ||
                decisions.Select(d => d.Settlement).Distinct().Count() != decisions.Length)
                return FiefDealResult.Changed;

            var coordinator = behavior.Coordinator;
            var archive = behavior.Councils;
            var votes = new Dictionary<SettlementClaimantDecision, ClanVote>();
            var prices = new int[decisions.Length];
            var model = new SettlementAllocationModel();
            for (int i = 0; i < decisions.Length; i++)
            {
                var d = decisions[i];
                if (d.Kingdom != kingdom || !coordinator.Meetings.CanNegotiate(d) || coordinator.TryGetElection(d, out _) ||
                    !behavior.TryGetClaimState(d.Settlement, out var state) || state != PlayerClaimState.Claim ||
                    archive.Contains(d) || archive.Pledge(d, target, player) != null)
                    return FiefDealResult.Changed;
                var roster = blocs.MeetingRosters(kingdom, model.GetEligibleVoters(d).ToArray())
                    .SingleOrDefault(r => r.Contains(player) && r.Contains(target));
                if (roster == null) return FiefDealResult.Changed;
                var quote = coordinator.Meetings.HasRoundSession(d) ? coordinator.Meetings.QuoteRound(d, target)
                    : FiefSupportPriceModel.Quote(d, target, roster, c => archive.Pledge(d, c, player));
                prices[i] = quote.Amount;
                votes.Add(d, quote.Vote);
            }
            var outcome = Resolve(prices, gift, amount => Commit(behavior, votes, target, payer, recipient, amount), out long minimum);
            try { CouncilDiagnostics.Package(target, decisions, prices, minimum, gift, outcome); }
            catch (Exception ex) { PoliticalBlocDiagnostics.Error(kingdom, ex); }
            return outcome;
        }

        /// <summary>Only the entire package can commit. The calculated minimum is a threshold, never a discount.</summary>
        internal static FiefDealResult Resolve(int[] prices, int gift, Func<int, FiefDealResult> commit, out long minimum)
        {
            var result = Assess(prices, gift, out minimum);
            return result == FiefDealResult.Accepted ? commit(gift) : result;
        }

        /// <summary>Publish before OnHeroOrPartyTradedGold can re-enter or save. This is not a council debt.</summary>
        private static FiefDealResult Commit(SettlementAllocationBehavior behavior,
            IReadOnlyDictionary<SettlementClaimantDecision, ClanVote> votes, Clan target, Hero payer, Hero recipient, int gift)
        {
            var kingdom = target.Kingdom;
            int before = payer.Gold, received = recipient.Gold;
            behavior.Councils.Sign(votes);
            bool charged = false;
            foreach (var pair in votes)
                if (behavior.Coordinator.Meetings.HasRoundSession(pair.Key))
                {
                    behavior.Coordinator.Meetings.ApplyRound(pair.Key, pair.Value, charged ? 0 : gift);
                    charged = true;
                }
            if (gift == 0) return FiefDealResult.Accepted;
            try { GiveGoldAction.ApplyBetweenCharacters(payer, recipient, gift, true); }
            catch (Exception ex)
            {
                PoliticalBlocDiagnostics.Error(kingdom, ex);
                // A downstream subscriber may have thrown after both balances changed. Never retry.
                if (payer.Gold != before - gift || recipient.Gold != received + gift)
                    return FiefDealResult.TransferError;
            }
            try { CouncilDiagnostics.Paid(target, payer, recipient, before, received, gift); }
            catch (Exception ex) { PoliticalBlocDiagnostics.Error(kingdom, ex); }
            return FiefDealResult.Accepted;
        }
    }
}
