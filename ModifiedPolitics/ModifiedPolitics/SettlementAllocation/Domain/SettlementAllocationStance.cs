// The native queued decision identifies a single allocation across both councils.
// Recapture and reload produce new runtime identities. No save types or ballot plans.
using System.Collections.Generic;
using ModifiedPolitics.PoliticalStances.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Domain
{
    internal sealed class SettlementAllocationStance : PoliticalStance<Clan>
    {
        /// <summary>Refresh preserves the owner's stance identity across meeting stages.</summary>
        internal SettlementAllocationStance(SettlementClaimantDecision decision, CampaignTime now,
            IEnumerable<StanceOption<Clan>> options, SettlementAllocationStance previous = null)
            : base(now, options, previous) => Decision = decision;

        public override PoliticalStanceType Type => PoliticalStanceType.SettlementAllocation;
        internal SettlementClaimantDecision Decision { get; }
    }
}
