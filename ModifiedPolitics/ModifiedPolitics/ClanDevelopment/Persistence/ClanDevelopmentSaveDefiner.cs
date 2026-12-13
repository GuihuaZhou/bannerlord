// New lineage schema only; existing module/native save identities remain unchanged.
using System.Collections.Generic;
using ModifiedPolitics.ClanDevelopment.Domain;
using TaleWorlds.SaveSystem;
namespace ModifiedPolitics.ClanDevelopment.Persistence
{
    public sealed class ClanDevelopmentSaveDefiner : SaveableTypeDefiner
    {
        public ClanDevelopmentSaveDefiner() : base(2026121202) { }
        protected override void DefineClassTypes() { AddClassDefinition(typeof(ClanLineageData), 1); }
        protected override void DefineContainerDefinitions()
        {
            ConstructContainerDefinition(typeof(Dictionary<string, ClanLineageData>));
            // Dictionary<string,int> is already registered by required ModifiedArmy FiefSaveDefiner.
        }
    }
}
