// Army creation adapter preserves native Prefix semantics; diagnostics only observe allowed attempts.
using ModifiedArmy.Tool;
using System.Linq;
using HarmonyLib;
using ModifiedArmy.Army.Diagnostics;
using ModifiedArmy.Army.Services;
using ModifiedArmy.Recruitment.Diagnostics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors.AiBehaviors;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TaleWorlds.Library;
using CampaignArmy = TaleWorlds.CampaignSystem.Army;

namespace ModifiedArmy.Army.Patches
{
    /// <summary>
    /// Enforces marshal army authority and applies the marshal's influence discounts.
    /// </summary>
    [HarmonyPatch]
    internal static class MarshalArmyPatches
    {
        [HarmonyPrefix]
        [HarmonyPatch(typeof(Kingdom), "CreateArmy")]
        private static bool RequireMarshalForArmy(
            Kingdom __instance,
            Hero armyLeader,
            Settlement targetSettlement,
            CampaignArmy.ArmyTypes selectedArmyType)
        {
            // This final entry guard must precede ruler/no-marshal early
            // allowances. Leading and attached parties both already own Army.
            if (armyLeader?.PartyBelongedTo?.Army != null) return false;
            bool relevant = RecruitmentLogFilter.ShouldLogKingdom(__instance)
                            && (armyLeader == __instance?.Leader || IsAppointedMarshal(armyLeader, __instance));
            if (__instance == null || armyLeader == null || armyLeader == __instance.Leader)
            {
                if (relevant)
                    TraceCreateArmy(__instance, armyLeader, targetSettlement, selectedArmyType, true);
                return true;
            }

            bool hasMarshal = HasAnyMarshal(__instance);
            if (!hasMarshal)
            {
                if (relevant)
                    TraceCreateArmy(__instance, armyLeader, targetSettlement, selectedArmyType, true);
                return true;
            }

            bool allowed = IsArmyAuthority(armyLeader, __instance);
            if (!allowed && armyLeader == Hero.MainHero)
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    new TextObject("{=MP_MarshalRequired}Only the ruler or the kingdom marshal may create an army.").ToString()));
            }

            if (relevant || RecruitmentLogFilter.ShouldLogKingdom(__instance))
                TraceCreateArmy(__instance, armyLeader, targetSettlement, selectedArmyType, allowed);

            return allowed;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(AiMilitaryBehavior), nameof(AiMilitaryBehavior.FindBestTargetAndItsValueForFaction))]
        private static bool RestrictVanillaArmyGathering(PartyThinkParams p)
        {
            if (p == null || !p.WillGatherAnArmy)
                return true;

            MobileParty party = p.MobilePartyOf;
            Kingdom kingdom = party?.MapFaction as Kingdom;
            if (!HasAnyMarshal(kingdom))
                return true;

            Hero leader = party?.LeaderHero;
            return IsArmyAuthority(leader, kingdom);
        }

        private static bool HasAnyMarshal(Kingdom kingdom)
        {
            return ArmyAuthorityProviderRegistry.HasAppointedMarshal(kingdom);
        }

        private static bool IsAppointedMarshal(Hero hero, Kingdom kingdom)
        {
            return ArmyAuthorityProviderRegistry.IsAppointedMarshal(
                hero, kingdom);
        }

        private static bool IsArmyAuthority(Hero hero, Kingdom kingdom)
        {
            return hero != null && kingdom != null
                   && ArmyAuthorityProviderRegistry.IsArmyAuthority(
                       hero, kingdom);
        }

        private static void TraceCreateArmy(
            Kingdom kingdom,
            Hero armyLeader,
            Settlement targetSettlement,
            CampaignArmy.ArmyTypes selectedArmyType,
            bool allowed)
        {
            if (!allowed || !ModLogger.IsEnabled(LogLevel.Debug)) return;
            var message = new TextObject("{=MA_LogArmyAttempt}[Army decision] {LEADER} is attempting to create an army at {SITE}; type={TYPE}.");
            message.SetTextVariable("LEADER", armyLeader?.Name ?? TextObject.GetEmpty());
            message.SetTextVariable("SITE", targetSettlement?.Name ?? TextObject.GetEmpty());
            message.SetTextVariable("TYPE", selectedArmyType.ToString());
            ModLogger.Debug(message.ToString());
        }
    }
}
