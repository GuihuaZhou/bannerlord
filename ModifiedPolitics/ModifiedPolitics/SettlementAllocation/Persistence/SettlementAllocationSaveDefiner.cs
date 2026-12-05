// Settlement allocation save registration. Native decisions remain in the kingdom save list.
using System.Collections.Generic;
using ModifiedPolitics.SettlementAllocation.Notifications;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.SaveSystem;

namespace ModifiedPolitics.SettlementAllocation.Persistence
{
    public sealed class SettlementAllocationSaveDefiner : SaveableTypeDefiner
    {
        public SettlementAllocationSaveDefiner() : base(2026120501) { }

        protected override void DefineClassTypes()
        {
            AddClassDefinition(typeof(SettlementClaimMapNotification), 2);
            AddClassDefinition(typeof(SettlementElectionMapNotification), 3);
        }

        protected override void DefineEnumTypes()
        {
            AddEnumDefinition(typeof(PlayerClaimState), 1);
        }

        protected override void DefineContainerDefinitions()
        {
            ConstructContainerDefinition(typeof(Dictionary<Settlement, PlayerClaimState>));
        }
    }
}
