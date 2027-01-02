// Executes the prevalidated fief plan through native campaign actions and completion events.
using System;
using TaleWorlds.CampaignSystem;
using ModifiedPolitics.SettlementAllocation.Models;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Patches;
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

                stage = "RelationPreflight";
                foreach (var change in plan.Relations)
                    ReadRelationship(change, decision);

                stage = "PaymentPreflight";
                string payment = SettlementResolutionModel.CheckPayment(plan.Election, plan.Ruler, plan.Selected,
                    plan.Ruler == Clan.PlayerClan);
                if (payment != null)
                {
                    SettlementAllocationDiagnostics.ResolutionRejected(decision, payment);
                    return false;
                }

                // The frozen Costs plan is authoritative. Native callbacks after this boundary may throw;
                // never compensate, revise a fee, or replay a partially applied settlement.
                beginWrites();
                stage = "Transfer";
                ChangeOwnerOfSettlementAction.ApplyByKingDecision(plan.Recipient.Leader, decision.Settlement);
                float support = plan.Election.GetSupportRate(plan.Recipient);
                decision.SupportStatusOfFinalDecision = plan.Election.TotalVotes == 0
                    ? KingdomDecision.SupportStatus.Equal
                    : support > 55f ? KingdomDecision.SupportStatus.Majority
                    : support < 45f ? KingdomDecision.SupportStatus.Minority : KingdomDecision.SupportStatus.Equal;

                stage = "Influence";
                foreach (var cost in plan.Costs)
                {
                    if (cost.Value > 0 && (cost.Key.Kingdom != decision.Kingdom || cost.Key.IsEliminated ||
                        cost.Key.Leader?.IsDead != false))
                        throw new InvalidOperationException("PayerChangedDuringSettlement: " + cost.Key.Name);

                    float before = cost.Key.Influence;
                    if (cost.Key == plan.Ruler && Math.Abs(before - plan.Selected.Stock) > 0.01)
                        SettlementAllocationDiagnostics.BalanceChangedAfterPreflight(plan, before);
                    if (cost.Value > 0)
                        ChangeClanInfluenceAction.Apply(cost.Key, -cost.Value);
                    SettlementAllocationDiagnostics.Influence(plan, cost.Key, cost.Value, before,
                        cost.Value > 0 ? cost.Key.Influence : before);
                }

                stage = "Relations";
                foreach (var change in plan.Relations)
                {
                    int before = ReadRelationship(change, decision);
                    int target = SettlementRelationModel.ClampTarget(before, change.Delta);
                    int? observed = before;
                    if (target != before)
                    {
                        ChangeRelationAction.SetRelationBetweenHeroes(change.First, change.Second, target, true);
                        try
                        {
                            observed = CharacterRelationManager.GetHeroRelation(change.First, change.Second);
                        }
                        catch (Exception)
                        {
                            observed = null;
                        }
                    }
                    SettlementAllocationDiagnostics.RelationApplied(decision, change, before, target, observed);
                }

                stage = "NegotiationConclusion";
                Campaign.Current.GetCampaignBehavior<Behaviors.SettlementAllocationBehavior>()?.Negotiations
                    .CompleteKingdom(decision, plan.Election.DisplayVotes);
                stage = "RemoveDecision";
                decision.Kingdom.RemoveDecision(decision);
                stage = "RemoveVoteNotice";
                try { new SettlementAllocationService().RemoveKingdomVoteNotices(decision); }
                catch (Exception exception) { SettlementAllocationDiagnostics.VoteNoticeRemovalFailed(decision, exception); }
                stage = "KingdomConclusion";
                decision.Kingdom.OnKingdomDecisionConcluded();
                stage = "CampaignConclusion";
                SettlementAllocationPatches.DispatchConclusion(decision, plan.Chosen, isPlayerInvolved);
                return true;
            }
            catch (Exception exception)
            {
                SettlementAllocationDiagnostics.ResolutionFailed(decision, stage, exception);
                return false;
            }
        }

        /// <summary>Checks the captured leaders and reads the exact native pair the absolute setter will address.</summary>
        private static int ReadRelationship(SettlementRelationChange change, SettlementClaimantDecision decision)
        {
            return SettlementRelationshipReader.Read(change.First, change.Second, change.FirstClan, change.SecondClan, decision);
        }
    }
}
