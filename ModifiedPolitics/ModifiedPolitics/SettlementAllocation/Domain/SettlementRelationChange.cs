// Runtime relationship plan; Bannerlord owns the persistent relationship values.
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.SettlementAllocation.Domain
{
    internal sealed class SettlementRelationChange
    {
        internal SettlementRelationChange(Hero first, Hero second, long ordinary, long royal, long grant, int delta)
        {
            First = first;
            Second = second;
            FirstClan = first.Clan;
            SecondClan = second.Clan;
            Ordinary = ordinary;
            Royal = royal;
            Grant = grant;
            Delta = delta;
        }

        internal Hero First { get; }
        internal Hero Second { get; }
        internal Clan FirstClan { get; }
        internal Clan SecondClan { get; }
        internal long Ordinary { get; }
        internal long Royal { get; }
        internal long Grant { get; }
        internal long RawDelta => Ordinary + Royal + Grant;
        internal int Delta { get; }
    }
}
