// Disables fixed-target demobilization while retaining the native-facing policy contract.
using ModifiedArmy.ForceManagement.Contracts;
using TaleWorlds.CampaignSystem.Party;

namespace ModifiedArmy.ForceManagement.Models
{
    public sealed class PeaceDemobilizationModel : IPeaceDemobilizationModel
    {
        /// <summary>Rejects automatic fixed-target demobilization for all visits and routes.</summary>
        public PeaceDemobilizationDecision Evaluate(MobileParty party, PeaceDemobilizationContext context) =>
            new PeaceDemobilizationDecision { ReasonCode = "AutomaticDemobilizationDisabled" };
    }
}