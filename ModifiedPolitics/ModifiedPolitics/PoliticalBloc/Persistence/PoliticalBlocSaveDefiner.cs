// Append-only bloc schema. Keep local IDs and list types stable for existing campaigns.
using System.Collections.Generic;
using ModifiedPolitics.PoliticalBloc.Domain;
using TaleWorlds.SaveSystem;

namespace ModifiedPolitics.PoliticalBloc.Persistence
{
    public sealed class PoliticalBlocSaveDefiner : SaveableTypeDefiner
    {
        public PoliticalBlocSaveDefiner() : base(2026121301) { }

        protected override void DefineClassTypes()
        {
            AddClassDefinition(typeof(PoliticalBlocRecord), 1);
            AddClassDefinition(typeof(PoliticalBlocMembershipRecord), 2);
            AddClassDefinition(typeof(PoliticalBlocCooldownRecord), 3);
            AddClassDefinition(typeof(RoyalTransitionRecord), 4);
        }

        protected override void DefineContainerDefinitions()
        {
            ConstructContainerDefinition(typeof(List<PoliticalBlocRecord>));
            ConstructContainerDefinition(typeof(List<PoliticalBlocMembershipRecord>));
            ConstructContainerDefinition(typeof(List<PoliticalBlocCooldownRecord>));
            ConstructContainerDefinition(typeof(List<RoyalTransitionRecord>));
        }
    }
}
