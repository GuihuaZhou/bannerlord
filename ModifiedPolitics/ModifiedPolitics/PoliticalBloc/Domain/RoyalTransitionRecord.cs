// Only pending transitions persist. A settled royal bloc is identified by the live ruling clan.
using TaleWorlds.SaveSystem;

namespace ModifiedPolitics.PoliticalBloc.Domain
{
    public sealed class RoyalTransitionRecord
    {
        [SaveableField(1)] public string KingdomId;
        [SaveableField(2)] public string OriginalBlocId;
    }
}
