// Bloc policy is read-only. Creation requirements never apply to continuing leaders.
using System;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.PoliticalBloc.Models
{
    internal static class PoliticalBlocRules
    {
        internal const int MaxBlocCount = 4, Tier = 3, Influence = 300;
        internal const int LeaderFloor = -60, MemberFloor = -80, Enemy = -40;
        internal const int DifferencePenalty = 15, LeaderCompatibility = 50, MemberCompatibility = 20;
        internal const double JoinUtilityThreshold = 4.0, FounderLeaderUtilityThreshold = .25;
        internal const double CooperationHalfSaturation = .10, MembershipCoordinationCost = .50;
        internal const double LeaderGroupWeight = .20, UtilityEpsilon = 1e-9;
        internal const double Majority = .5;
        internal const int MinimumMembershipWeeks = 4, UnprofitableWeeksBeforeExit = 2, RejoinCooldownWeeks = 4;
        internal const double MinimumPairPower = 10, MinimumPressure = .25;
        internal const double Risk = 1.5, Trusted = 40;
        internal const double High = 1, Medium = .6, Low = .3, VeryLow = .1;
    }

    internal static class PoliticalBlocEligibilityModel
    {
        /// <summary>Includes the player in the denominator only. AI actions separately exclude the player.</summary>
        internal static bool Valid(Clan c, Kingdom k) => k != null && !k.IsEliminated && c != null &&
            c.Kingdom == k && !c.IsEliminated && c.Leader != null && !c.Leader.IsDead &&
            !c.IsClanTypeMercenary && !c.IsUnderMercenaryService;

        /// <summary>Only objective invalidity ends membership. A pending native successor is not a clan change.</summary>
        internal static string RemovalReason(bool kingdomGone, int size, bool eliminated, bool sameKingdom,
            bool mercenary, bool underContract, bool player)
        {
            if (kingdomGone) return "KingdomEliminated";
            if (size < 2) return "NoPartner";
            if (eliminated) return "ClanEliminated";
            if (!sameKingdom) return "DifferentKingdom";
            if (mercenary || underContract) return "Mercenary";
            return player ? "PlayerClan" : null;
        }

        /// <summary>Counts distinct owned towns and castles, excluding villages.</summary>
        internal static int Holdings(Clan c) => c.Settlements.Where(s => s != null && IsHolding(s.OwnerClan == c,
            s.IsTown, s.IsCastle)).Distinct().Count();

        /// <summary>A village or another clan's settlement cannot qualify a prospective founder.</summary>
        internal static bool IsHolding(bool owned, bool town, bool castle) => owned && (town || castle);

        /// <summary>Only prospective founders must qualify.</summary>
        internal static bool Founder(int tier, double influence, int holdings) =>
            tier >= PoliticalBlocRules.Tier && influence >= PoliticalBlocRules.Influence &&
            !double.IsInfinity(influence) && holdings > 0;
    }

    internal static class BlocPoliticalPowerModel
    {
        /// <summary>Reject incomplete shares before ranking or admission.</summary>
        internal static double Require(double share) => double.IsNaN(share) || double.IsInfinity(share) ||
            share < 0 ? throw new InvalidOperationException("PoliticalPowerSnapshotUnavailable") : share;
    }
}
