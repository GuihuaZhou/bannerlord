// Faction view failures. The screen/session owns recovery; this helper only records bounded diagnostics.
// Filter by the player kingdom and name the affected settlement before technical stack information.
using System;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Diagnostics;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem.Election;
using ModifiedPolitics.SettlementAllocation.Domain;

namespace ModifiedPolitics.SettlementAllocation.Diagnostics
{
    internal static class FactionCouncilDiagnostics
    {
        /// <summary>Record a completed temporary ballot withdrawal without changing game state.</summary>
        internal static void SupportRevoked(SettlementClaimantDecision decision, ClanVote prior)
        {
            if (decision?.Kingdom == null || prior?.Target == null || !PoliticalBlocDiagnostics.Visible(decision.Kingdom)) return;
            ModLogger.FileInfo($"[Faction UI] {decision.Settlement.Name} in {decision.Kingdom.Name}: " +
                $"{prior.Voter.Name} withdrew support for {prior.Target.Name}; votes={prior.VoteWeight} committedInfluence={prior.Influence}.");
        }
        /// <summary>Record the failed UI stage and root exception without replaying any meeting or payment.</summary>
        internal static void Failure(SettlementClaimantDecision decision, string stage, Exception exception)
        {
            if (decision?.Kingdom == null || !PoliticalBlocDiagnostics.Visible(decision.Kingdom)) return;
            var root = exception.GetBaseException();
            var frames = string.Join(" | ", (root.StackTrace ?? "").Split(new[] { '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries).Take(6).Select(s => s.Trim()));
            ModLogger.FileError($"[Faction UI] {decision.Settlement.Name} in {decision.Kingdom.Name} " +
                $"stage={stage} exception={root.GetType().Name} message={root.Message} stack={frames}");
        }
    }
}
