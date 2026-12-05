// Executes the prevalidated fief plan through native campaign actions and completion events.
using System;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using ModifiedPolitics.SettlementAllocation.Domain;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Library;

namespace ModifiedPolitics.SettlementAllocation.Services
{
    internal sealed class SettlementResolutionService
    {
        /// <summary>Executes in native order. A failed stage is logged and must never replay prior writes.</summary>
        internal bool Execute(SettlementResolutionResult plan, bool isPlayerInvolved, Action beginWrites)
        {
            var decision = plan.Election.Decision;
            string stage = "OnShowDecision";
            try
            {
                if (!decision.OnShowDecision())
                {
                    SettlementAllocationDiagnostics.ResolutionRejected(decision, "OnShowDecisionRejected");
                    return false;
                }

                beginWrites();
                stage = "Transfer";
                decision.ApplyChosenOutcome(plan.Chosen);
                float support = plan.Election.GetSupportRate(plan.Recipient);
                decision.SupportStatusOfFinalDecision = plan.Election.TotalVotes == 0
                    ? KingdomDecision.SupportStatus.Equal
                    : support > 55f ? KingdomDecision.SupportStatus.Majority
                    : support < 45f ? KingdomDecision.SupportStatus.Minority : KingdomDecision.SupportStatus.Equal;

                stage = "Influence";
                foreach (var cost in plan.Costs)
                {
                    if (cost.Value <= 0)
                        continue;

                    // Ownership and previous influence callbacks can change the live balance.
                    if (cost.Key.Kingdom != decision.Kingdom || cost.Key.IsEliminated ||
                        cost.Key.Leader?.IsDead != false || !(cost.Key.Influence >= cost.Value))
                        throw new InvalidOperationException("PayerChangedDuringSettlement: " + cost.Key.Name);

                    ChangeClanInfluenceAction.Apply(cost.Key, -cost.Value);
                }

                stage = "SecondaryEffects";
                decision.ApplySecondaryEffects(new MBList<DecisionOutcome>(plan.Outcomes), plan.Chosen);

                stage = "Relations";
                foreach (var change in plan.Relations)
                    ChangeRelationAction.ApplyRelationChangeBetweenHeroes(change.Voter, change.Candidate, change.Delta, true);

                stage = "RemoveDecision";
                decision.Kingdom.RemoveDecision(decision);
                stage = "KingdomConclusion";
                decision.Kingdom.OnKingdomDecisionConcluded();
                stage = "CampaignConclusion";
                CampaignEventDispatcher.Instance.OnKingdomDecisionConcluded(decision, plan.Chosen, isPlayerInvolved);
                return true;
            }
            catch (Exception exception)
            {
                SettlementAllocationDiagnostics.ResolutionFailed(decision, stage, exception);
                return false;
            }
        }
    }
}
