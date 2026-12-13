// Read-only population values; no persisted or cached Campaign object references.
namespace ModifiedPolitics.ClanDevelopment.Domain
{
    public sealed class ClanPopulationSnapshot
    {
        internal ClanPopulationSnapshot(string id, int adults, int minors, int fiefs)
        { ClanId = id; AdultCount = adults; MinorCount = minors; FiefCount = fiefs; }
        public string ClanId { get; }
        public int AdultCount { get; }
        public int MinorCount { get; }
        public int FiefCount { get; }
        public int TotalCount => AdultCount + MinorCount;
    }
}
