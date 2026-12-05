// Settlement allocation claim choices. The campaign behavior owns their persistence.
namespace ModifiedPolitics.SettlementAllocation.Domain
{
    public enum PlayerClaimState
    {
        Pending = 0,
        Claim = 1,
        NotClaim = 2
    }
}
