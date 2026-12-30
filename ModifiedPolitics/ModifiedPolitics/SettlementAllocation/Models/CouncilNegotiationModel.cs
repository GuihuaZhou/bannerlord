// Local policy for fief councils. Bid decisions see only the bidder's own information and public observations.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal static class CouncilNegotiationModel
    {
        internal const int MaxRounds = 4;
        internal const int BaseChance = 75;
        internal const int BudgetShare = 25;

        /// <summary>One ceiling for all concurrent obligations across every round. Instalments reserve their full face value.</summary>
        internal static int Budget(double willingness, int gold) =>
            (int)Math.Min(WealthCap(gold), SettlementInterestModel.ClaimCap(willingness));

        /// <summary>Expose the two existing caps to diagnostics without duplicating policy constants.</summary>
        internal static int WealthCap(int gold) =>
            (int)((long)Math.Max(0, gold) * BudgetShare / 100);

        /// <summary>Small bounded utility, evaluated only by the recipient. A delayed promise is discounted.</summary>
        internal static double Bonus(int amount, int gold, bool periodic) =>
            (periodic ? 4.5 : 5) * amount / (amount + 10000d + 0.1 * Math.Max(0, gold));

        /// <summary>A failed low bid costs a round. The caller supplies only public facts, never someone else's scores.</summary>
        internal static int Bid(int remaining, int total, int votes, int otherBid, int relation,
            bool related, int round, int random) =>
            QuoteBid(remaining, total, votes, otherBid, relation, related, round, random).Amount;

        /// <summary>Return the pricing steps from the same public inputs and single draw that set the offer.</summary>
        internal static (int Amount, int Chance, int Roll, int BaseAmount, bool Raised, bool Capped) QuoteBid(
            int remaining, int total, int votes, int otherBid, int relation, bool related, int round, int random)
        {
            if (remaining <= 0 || total <= 0) return default;
            int chance = Math.Max(10, Math.Min(95, BaseChance - 8 * votes + relation / 4 + (related ? 12 : 0)));
            int roll = random % 100;
            if (roll >= chance) return (0, chance, roll, 0, false, false);
            double fraction = (10 + votes * 3 + random / 100 % 16 + 5 * (round - 1)) / 100d;
            int basis = (int)Math.Max(1, total * fraction);
            // Keep the rival's uncapped price in a wide type, including when it exceeds Int32.MaxValue.
            long target = otherBid > 0 && random % 3 != 0 ? Math.Max(basis, (long)(otherBid * 1.1 + 1)) : basis;
            int amount = (int)Math.Min(remaining, target);
            return (amount, chance, roll, basis, amount > basis, target > remaining);
        }

        /// <summary>Compare by voter, including a loss of application status with no corresponding vote change.</summary>
        internal static bool Stable(Clan[] before, Clan[] after, ClanVote[] first, ClanVote[] second) =>
            new HashSet<Clan>(before).SetEquals(after) && first.Length == second.Length &&
            first.All(a => second.Any(b => a.Voter == b.Voter && a.Target == b.Target && a.VoteWeight == b.VoteWeight));

        /// <summary>Only live applicants can be tied. A zero-vote landless application is distinct from an empty field.</summary>
        internal static Clan[] Leaders(Clan[] applicants, ClanVote[] votes)
        {
            int Total(Clan clan) => votes.Where(v => v.Target == clan).Sum(v => v.VoteWeight);
            int max = applicants.Select(Total).DefaultIfEmpty().Max();
            return applicants.Where(c => Total(c) == max).ToArray();
        }
    }
}
