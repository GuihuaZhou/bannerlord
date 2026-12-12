// Fief relation reads validate the exact native hero identities. The resolution service remains the sole writer.
using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal static class SettlementRelationshipReader
    {
        /// <summary>Shares execution's identity and bounds contract with AI previews; clan political relation is not this value.</summary>
        internal static int Read(Hero first, Hero second, Clan firstClan, Clan secondClan, SettlementClaimantDecision decision)
        {
            if (first == null || second == null || ReferenceEquals(first, second) || firstClan == null || secondClan == null ||
                first.IsDead || second.IsDead || first.Clan != firstClan || second.Clan != secondClan ||
                firstClan.Leader != first || secondClan.Leader != second ||
                firstClan.Kingdom != decision.Kingdom || secondClan.Kingdom != decision.Kingdom)
                throw new InvalidOperationException("InvalidRelationPair: " + first?.Name + " / " + second?.Name);
            Campaign.Current.Models.DiplomacyModel.GetHeroesForEffectiveRelation(first, second, out var effectiveFirst, out var effectiveSecond);
            if (!((ReferenceEquals(first, effectiveFirst) && ReferenceEquals(second, effectiveSecond)) ||
                (ReferenceEquals(first, effectiveSecond) && ReferenceEquals(second, effectiveFirst))))
                throw new InvalidOperationException("RelationIdentityChanged: " + first.Name + " / " + second.Name);
            int before = CharacterRelationManager.GetHeroRelation(effectiveFirst, effectiveSecond);
            if (before < -100 || before > 100)
                throw new InvalidOperationException("InvalidRelationBaseline: " + first.Name + " / " + second.Name);
            return before;
        }
    }
}
