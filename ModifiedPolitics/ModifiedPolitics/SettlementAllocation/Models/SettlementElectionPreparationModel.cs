// Formal-entry gate delegates calculation once into the coordinator-owned campaign cache; it never writes game resources.
using System;
using System.Collections.Generic;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.SettlementAllocation.Models
{
    internal static class SettlementElectionPreparationModel
    {
        /// <summary>Allows UI acceptance or an unattended formal deadline, preserving forced ruler UI and failed-attempt protection.</summary>
        internal static SettlementElectionResult PrepareOnce(bool interactive, bool deadlineReached, bool requiresRuler,
            bool claimPending, bool failed, IDictionary<SettlementClaimantDecision, SettlementElectionResult> cache,
            SettlementClaimantDecision decision, Func<SettlementElectionResult> calculate)
        {
            if (claimPending || failed) return null;
            if (cache.TryGetValue(decision, out var existing)) return existing;
            if (!interactive && (!deadlineReached || requiresRuler)) return null;
            var result = calculate() ?? throw new InvalidOperationException("MissingPreparedElection");
            cache.Add(decision, result);
            return result;
        }
    }
}
