// Kingdom voting policy derived from completed faction ballots. The schedule remains authoritative;
// this campaign-local calculation neither persists a second ballot ledger nor changes native resources.
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal sealed class KingdomFactionMandateModel
    {
        private readonly Dictionary<Clan, Clan> _nominees = new Dictionary<Clan, Clan>();
        private readonly HashSet<Clan> _committed = new HashSet<Clan>();

        /// <summary>Only an actual, non-withdrawn recommendation constrains members. Supporters retain their
        /// promises; opponents/abstainers may support that nominee later, but cannot support an outside nominee.</summary>
        internal KingdomFactionMandateModel(IEnumerable<FiefCouncil> councils)
        {
            foreach (var council in councils.Where(HasDecision))
                foreach (var vote in council.Votes)
                {
                    _nominees.Add(vote.Voter, council.Nominee);
                    if (vote.Voter == council.Nominee || vote.Target == council.Nominee && vote.VoteWeight > 0)
                        _committed.Add(vote.Voter);
                }
        }

        internal Clan Nominee(Clan voter) => _nominees.TryGetValue(voter, out var nominee) ? nominee : null;
        internal bool Committed(Clan voter) => _committed.Contains(voter);

        internal static bool HasDecision(FiefCouncil council) => council.Nominee != null && !council.Withdrawn;

        /// <summary>Valid recommendations carry only their supporters. Without a decision, keep each member's
        /// independently computed opening vote rather than projecting the faction ballot into unanimous abstention.</summary>
        internal static ClanVote[] OpeningVotes(FiefCouncil council, ClanVote[] independentSeeds)
        {
            if (HasDecision(council)) return council.KingdomVotes().ToArray();
            var voters = new HashSet<Clan>(council.Votes.Select(v => v.Voter));
            return independentSeeds.Where(v => voters.Contains(v.Voter)).ToArray();
        }

        /// <summary>An offer may be made to anyone; this is the recipient's acceptance rule, not a bidder filter.</summary>
        internal bool Accepts(Clan voter, Clan candidate) => !Committed(voter) &&
            (Nominee(voter) == null || Nominee(voter) == candidate);
    }
}
