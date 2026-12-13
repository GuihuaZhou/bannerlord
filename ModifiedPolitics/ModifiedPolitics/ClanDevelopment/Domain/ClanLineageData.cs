// Permanent split metadata; parent links alone own lineage history, without native object references.
using TaleWorlds.CampaignSystem;
using TaleWorlds.SaveSystem;
namespace ModifiedPolitics.ClanDevelopment.Domain
{
    public sealed class ClanLineageData
    {
        [SaveableField(1)] public string ParentClanId;
        [SaveableField(2)] public string BranchRootHeroId;
        [SaveableField(3)] public string FoundingLeaderHeroId;
        [SaveableField(4)] public CampaignTime FoundedTime;

        /// <summary>Copies the persistence DTO so callers cannot mutate authoritative records.</summary>
        internal ClanLineageData Copy() => new ClanLineageData { ParentClanId = ParentClanId,
            BranchRootHeroId = BranchRootHeroId, FoundingLeaderHeroId = FoundingLeaderHeroId, FoundedTime = FoundedTime };
    }
}
