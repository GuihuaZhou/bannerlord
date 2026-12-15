// Campaign-owned bloc records. Stable string identities only, including an explicit leader membership.
using TaleWorlds.CampaignSystem;
using TaleWorlds.SaveSystem;

namespace ModifiedPolitics.PoliticalBloc.Domain
{
    public sealed class PoliticalBlocRecord
    {
        [SaveableField(1)] public string BlocId;
        [SaveableField(2)] public string KingdomId;
        [SaveableField(3)] public string LeaderClanId;
        [SaveableField(4)] public CampaignTime CreatedAt;
    }

    public sealed class PoliticalBlocMembershipRecord
    {
        [SaveableField(1)] public string BlocId;
        [SaveableField(2)] public string ClanId;
        [SaveableField(3)] public CampaignTime JoinedAt;
        [SaveableField(4)] public int UnprofitableWeeks;
        [SaveableField(5)] public int LastReviewedWeek;
    }

    public sealed class PoliticalBlocCooldownRecord
    {
        [SaveableField(1)] public string ClanId;
        [SaveableField(2)] public int UntilWeek;
    }
}
