// A calculated AI vote. Influence is a commitment and has not been deducted.
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.SettlementAllocation.Domain
{
    internal sealed class ClanVote
    {
        internal ClanVote(Clan voter, Clan target, int influence, int voteWeight, float? cooperationScore = null, float? claimBudget = null)
        {
            Voter = voter;
            Target = target;
            Influence = influence;
            VoteWeight = voteWeight;
            CooperationScore = cooperationScore;
            ClaimBudget = claimBudget;
        }

        internal Clan Voter { get; }
        internal Clan Target { get; }
        internal int Influence { get; }
        internal int VoteWeight { get; }
        internal float? CooperationScore { get; }
        internal float? ClaimBudget { get; }
    }
}
