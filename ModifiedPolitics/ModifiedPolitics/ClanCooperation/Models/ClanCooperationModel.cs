// Clan cooperation reads native relations without maintaining a second relationship ledger.
using System;
using ModifiedPolitics.ClanCooperation.Domain;
using TaleWorlds.CampaignSystem;

namespace ModifiedPolitics.ClanCooperation.Models
{
    public sealed class ClanCooperationModel
    {
        /// <summary>Evaluates cooperation from the initiator's perspective using native relations.</summary>
        public float CalculateCooperationScore(Clan initiator, Clan target, ClanCooperationType cooperationType)
        {
            if (cooperationType != ClanCooperationType.SettlementAllocation)
                throw new ArgumentOutOfRangeException(nameof(cooperationType));

            return Math.Max(-100, Math.Min(100, FactionManager.GetRelationBetweenClans(initiator, target)));
        }
    }
}
