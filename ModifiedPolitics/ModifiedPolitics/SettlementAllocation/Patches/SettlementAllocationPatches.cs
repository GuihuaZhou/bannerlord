// Settlement allocation adapters. The native kingdom retains ownership of queue writes and proposal events.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using ModifiedPolitics.SettlementAllocation.Presentation;
using ModifiedPolitics.SettlementAllocation.Coordinators;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions;
using TaleWorlds.Library;
using SandBox.GauntletUI;
using TaleWorlds.Engine.GauntletUI;

namespace ModifiedPolitics.SettlementAllocation.Patches
{
    internal static class SettlementAllocationPatches
    {
        private const int RequiredTranspilerCount = 4;
        private static readonly HashSet<MethodBase> MatchedTargets = new HashSet<MethodBase>();

        internal static bool IsReady => MatchedTargets.Count == RequiredTranspilerCount && SettlementClaimNotificationRegistrationPatch.IsInstalled;

        /// <summary>Tracks each native target independently, including when Harmony rebuilds a patch.</summary>
        private static bool RecordMatch(MethodBase target, bool matched)
        {
            if (matched)
                MatchedTargets.Add(target);
            else
            {
                MatchedTargets.Remove(target);
                var step = target?.Name switch
                {
                    nameof(Kingdom.AddDecision) => "{=MP_FiefLogAdd}queuing a decision",
                    nameof(KingdomDecisionProposalBehavior.UpdateKingdomDecisions) => "{=MP_FiefLogUpdate}scheduling decisions",
                    nameof(KingdomDecisionsVM.OnFrameTick) => "{=MP_FiefLogTick}refreshing the panel",
                    nameof(KingdomDecisionsVM.HandleNextDecision) => "{=MP_FiefLogNext}opening the next decision",
                    _ => "{=MP_FiefLogUnknown}Reason unavailable"
                };
                ModLogger.FileError(new TaleWorlds.Localization.TextObject("{=MP_FiefLogPatchFailed}[Settlement Allocation] Could not match the native step for {STEP}.")
                    .SetTextVariable("STEP", new TaleWorlds.Localization.TextObject(step)).ToString());
            }

            return matched;
        }

        [HarmonyPatch(typeof(Kingdom), nameof(Kingdom.AddDecision))]
        private static class AddDecisionPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Kingdom __instance, KingdomDecision kingdomDecision,
                out SettlementAllocationCoordinator __state) =>
                BeforeAdd(__instance, kingdomDecision, out __state);

            [HarmonyFinalizer]
            private static void Finalizer(Kingdom __instance, KingdomDecision kingdomDecision,
                SettlementAllocationCoordinator __state, Exception __exception) =>
                AfterAdd(__instance, kingdomDecision, __state, __exception);

            [HarmonyTranspiler]
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
                MethodBase original) => RouteAddition(instructions, original);
        }

        [HarmonyPatch(typeof(KingdomDecisionProposalBehavior), nameof(KingdomDecisionProposalBehavior.UpdateKingdomDecisions))]
        private static class SchedulingPatch
        {
            [HarmonyPrefix]
            private static void Prefix(Kingdom kingdom) => BeforeSchedule(kingdom);

            [HarmonyTranspiler]
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
                MethodBase original) => ReplaceQueueGetter(instructions, original, 1);
        }

        [HarmonyPatch(typeof(KingdomDecision), nameof(KingdomDecision.ShouldBeCancelled))]
        private static class CancellationPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(KingdomDecision __instance, ref bool __result) =>
                BeforeCancellationCheck(__instance, ref __result);
        }

        [HarmonyPatch(typeof(KingdomDecisionsVM), nameof(KingdomDecisionsVM.OnFrameTick))]
        private static class FrameTickPatch
        {
            [HarmonyTranspiler]
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
            {
                var code = instructions.ToList();
                var getter = AccessTools.Method(typeof(KingdomDecision), nameof(KingdomDecision.GetFollowUpDecision));
                var calls = code.Where(instruction => instruction.Calls(getter)).ToArray();
                if (calls.Length != 1)
                {
                    RecordMatch(original, false);
                    return code;
                }

                var filtered = ReplaceQueueGetter(code, original, 1, true).ToList();
                if (MatchedTargets.Contains(original))
                {
                    InsertViewArgument(filtered, calls[0]);
                    calls[0].opcode = OpCodes.Call;
                    calls[0].operand = AccessTools.Method(typeof(SettlementAllocationPatches), nameof(GetNativeFollowUp));
                }

                return filtered;
            }
        }

        [HarmonyPatch(typeof(KingdomDecisionsVM), nameof(KingdomDecisionsVM.HandleNextDecision))]
        private static class NextDecisionPatch
        {
            [HarmonyTranspiler]
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
                MethodBase original) => ReplaceQueueGetter(instructions, original, 1, true);
        }

        [HarmonyPatch(typeof(KingdomDecisionsVM), nameof(KingdomDecisionsVM.HandleDecision))]
        private static class HandleDecisionPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(KingdomDecisionsVM __instance, KingdomDecision curDecision) =>
                BeforeHandle(__instance, curDecision, true);
        }

        [HarmonyPatch(typeof(KingdomDecisionsVM), nameof(KingdomDecisionsVM.RefreshWith))]
        private static class RefreshDecisionPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(KingdomDecisionsVM __instance, KingdomDecision decision) => BeforeHandle(__instance, decision, false);
        }

        [HarmonyPatch(typeof(KingdomDecisionsVM), nameof(KingdomDecisionsVM.OnFrameTick))]
        private static class ElectionModalTickPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(KingdomDecisionsVM __instance)
            {
                var view = SettlementElectionVMMixin.Find(__instance);
                view?.CheckLive();
                return view?.IsOpen != true && view?.IsAsking != true;
            }

            [HarmonyPostfix]
            private static void Postfix(KingdomDecisionsVM __instance) =>
                SettlementElectionVMMixin.RefreshVisibility(__instance);
        }

        private static KingdomDecision GetNativeFollowUp(KingdomDecision previous, KingdomDecisionsVM vm)
        {
            var followUp = previous.GetFollowUpDecision();
            return CanPrompt(followUp, vm) ? followUp : null;
        }

        [HarmonyPatch(typeof(KingdomDecision), "get_NeedsPlayerResolution")]
        private static class RequiredResolutionPatch
        {
            [HarmonyPostfix]
            private static void Postfix(KingdomDecision __instance, ref bool __result)
            {
                if (Handles(__instance))
                    __result = SettlementAllocationCoordinator.Current.RequiresRulerDecision((SettlementClaimantDecision)__instance);
            }
        }

        [ThreadStatic]
        private static SettlementClaimantDecision _concludingDecision;

        /// <summary>Allows native result notifications only while dispatching this decision's conclusion.</summary>
        internal static void DispatchConclusion(SettlementClaimantDecision decision, DecisionOutcome outcome, bool isPlayerInvolved)
        {
            var previous = _concludingDecision;
            _concludingDecision = decision;
            try
            {
                CampaignEventDispatcher.Instance.OnKingdomDecisionConcluded(decision, outcome, isPlayerInvolved);
            }
            finally
            {
                _concludingDecision = previous;
            }
        }

        internal static bool IsDispatchingConclusion(KingdomDecision decision) =>
            decision != null && ReferenceEquals(_concludingDecision, decision);

        [HarmonyPatch(typeof(KingdomDecision), "get_NotifyPlayer")]
        private static class NativeNotificationPatch
        {
            [HarmonyPostfix]
            private static void Postfix(KingdomDecision __instance, ref bool __result)
            {
                if (Handles(__instance) && !IsDispatchingConclusion(__instance))
                    __result = false;
            }
        }

        [HarmonyPatch(typeof(GauntletKingdomScreen), "CloseKingdomScreen")]
        private static class KingdomClosePatch
        {
            [HarmonyPrefix]
            private static bool Prefix(GauntletKingdomScreen __instance) =>
                __instance.DataSource?.Decision == null ||
                SettlementElectionVMMixin.Find(__instance.DataSource.Decision)?.IsOpen != true &&
                SettlementElectionVMMixin.Find(__instance.DataSource.Decision)?.IsAsking != true;
        }

        [HarmonyPatch(typeof(GauntletKingdomScreen), "OnFrameTick")]
        private static class KingdomConfirmPatch
        {
            [HarmonyPostfix]
            private static void Postfix(GauntletKingdomScreen __instance, GauntletLayer ____gauntletLayer)
            {
                var decisions = __instance.DataSource?.Decision;
                if (decisions == null || decisions.CurrentDecision != null)
                    return;
                var election = SettlementElectionVMMixin.Find(decisions);
                if (election?.IsOpen != true)
                    return;
                election.BindDoneInputKey(__instance.DataSource.DoneInputKey);
                if (election.CanEndDecision && ____gauntletLayer.Input.IsHotKeyReleased("Confirm"))
                    election.ExecuteFinalSelection();
            }
        }

        private static bool CanPrompt(KingdomDecision decision, KingdomDecisionsVM vm)
        {
            if (!Handles(decision))
                return true;

            var allocation = (SettlementClaimantDecision)decision;
            return SettlementAllocationCoordinator.Current.CanOpenElection(allocation) &&
                SettlementElectionVMMixin.Find(vm)?.IsDeferred(allocation) != true;
        }

        private static bool Handles(KingdomDecision decision) =>
            SettlementAllocationCoordinator.Current?.Handles(decision) == true;

        /// <summary>Suppresses repeated submission of an already queued decision before native fees apply.</summary>
        private static bool BeforeAdd(Kingdom __instance, KingdomDecision kingdomDecision,
            out SettlementAllocationCoordinator __state)
        {
            __state = null;
            var coordinator = SettlementAllocationCoordinator.Current;
            if (coordinator?.Handles(kingdomDecision) != true)
                return true;

            if (!coordinator.TryBeginAddition(__instance, (SettlementClaimantDecision)kingdomDecision))
                return false;

            __state = coordinator;
            return true;
        }

        /// <summary>Releases the admission guard even if a native proposal subscriber throws.</summary>
        private static void AfterAdd(Kingdom __instance, KingdomDecision kingdomDecision,
            SettlementAllocationCoordinator __state, Exception exception)
        {
            __state?.EndAddition(__instance, (SettlementClaimantDecision)kingdomDecision, exception == null);
        }

        /// <summary>Routes managed decisions to the native queue after native fees and publication.</summary>
        private static IEnumerable<CodeInstruction> RouteAddition(IEnumerable<CodeInstruction> instructions, MethodBase target)
        {
            var code = instructions.ToList();
            var getter = AccessTools.PropertyGetter(typeof(Clan), nameof(Clan.Kingdom));
            var playerGetter = AccessTools.PropertyGetter(typeof(Clan), nameof(Clan.PlayerClan));
            var decisionGetter = AccessTools.PropertyGetter(typeof(KingdomDecision), nameof(KingdomDecision.Kingdom));
            var matches = Enumerable.Range(2, Math.Max(0, code.Count - 2))
                .Where(i => code[i].Calls(getter) && code[i - 1].Calls(playerGetter) && code[i - 2].Calls(decisionGetter))
                .ToArray();
            if (!RecordMatch(target, matches.Length == 1))
                return code;

            int index = matches[0];
            var original = code[index];
            var argument = new CodeInstruction(OpCodes.Ldarg_1);
            argument.labels.AddRange(original.labels);
            argument.blocks.AddRange(original.blocks);
            original.labels.Clear();
            original.blocks.Clear();
            original.opcode = OpCodes.Call;
            original.operand = AccessTools.Method(typeof(SettlementAllocationPatches), nameof(GetComparisonKingdom));
            code.Insert(index, argument);
            return code;
        }

        private static Kingdom GetComparisonKingdom(Clan playerClan, KingdomDecision decision) =>
            Handles(decision) ? decision.Kingdom : playerClan.Kingdom;

        /// <summary>Filters only the local enumeration while preserving the native list return type.</summary>
        private static IEnumerable<CodeInstruction> ReplaceQueueGetter(IEnumerable<CodeInstruction> instructions, MethodBase target, int expectedCount, bool ui = false)
        {
            var code = instructions.ToList();
            var getter = AccessTools.PropertyGetter(typeof(Kingdom), nameof(Kingdom.UnresolvedDecisions));
            var matches = code.Where(instruction => instruction.Calls(getter)).ToArray();
            if (!RecordMatch(target, matches.Length == expectedCount))
                return code;

            foreach (var match in matches)
            {
                if (ui)
                    InsertViewArgument(code, match);
                match.opcode = OpCodes.Call;
                match.operand = AccessTools.Method(typeof(SettlementAllocationPatches), ui ? nameof(GetUiQueue) : nameof(GetNativeQueue));
            }

            return code;
        }

        private static void InsertViewArgument(List<CodeInstruction> code, CodeInstruction call)
        {
            var load = new CodeInstruction(OpCodes.Ldarg_0);
            load.labels.AddRange(call.labels);
            load.blocks.AddRange(call.blocks);
            call.labels.Clear();
            call.blocks.Clear();
            code.Insert(code.IndexOf(call), load);
        }

        private static MBReadOnlyList<KingdomDecision> GetUiQueue(Kingdom kingdom, KingdomDecisionsVM vm)
        {
            if (SettlementAllocationCoordinator.Current?.IsEnabled != true)
                return kingdom.UnresolvedDecisions;

            return new MBList<KingdomDecision>(kingdom.UnresolvedDecisions.Where(decision => CanPrompt(decision, vm))
                .OrderByDescending(decision => Handles(decision) && decision.NeedsPlayerResolution));
        }

        private static MBReadOnlyList<KingdomDecision> GetNativeQueue(Kingdom kingdom)
        {
            var decisions = kingdom.UnresolvedDecisions;
            var coordinator = SettlementAllocationCoordinator.Current;
            return coordinator?.IsEnabled == true
                ? new MBList<KingdomDecision>(decisions.Where(decision => !coordinator.Handles(decision)))
                : decisions;
        }

        private static void BeforeSchedule(Kingdom kingdom)
        {
            SettlementAllocationCoordinator.Current?.CancelInvalidDecisions(kingdom);
        }

        private static bool BeforeCancellationCheck(KingdomDecision __instance, ref bool __result)
        {
            if (!Handles(__instance))
                return true;

            __result = SettlementAllocationCoordinator.Current
                .GetCancellationReason((SettlementClaimantDecision)__instance) != null;
            return false;
        }

        private static bool BeforeHandle(KingdomDecisionsVM __instance, KingdomDecision curDecision, bool confirmEntry)
        {
            if (SettlementElectionVMMixin.Find(__instance)?.IsOpen == true)
                return false;

            if (!Handles(curDecision))
                return true;

            var decision = (SettlementClaimantDecision)curDecision;
            if (!__instance.IsCurrentDecisionActive && SettlementAllocationCoordinator.Current.CanOpenElection(decision))
            {
                var view = SettlementElectionVMMixin.Find(__instance);
                if (view == null)
                {
                    var error = new TaleWorlds.Localization.TextObject("{=MP_ElectionBindingFailed}[Settlement Allocation] The election interface is unavailable. The decision remains pending.");
                    ModLogger.FileError(error.ToString());
                    SettlementElectionVM.ShowMessage(error);
                }
                else if (confirmEntry)
                    view.AskToOpen(decision);
                else if (!view.IsAsking)
                    view.Open(decision);

                SettlementElectionVMMixin.RefreshVisibility(__instance);
            }
            return false;
        }

    }
}
