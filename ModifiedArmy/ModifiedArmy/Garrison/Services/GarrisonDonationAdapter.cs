// Native garrison donations leave roster ownership with the game. Only the
// donating field party can retain a service batch after the native move.
using Helpers;
using ModifiedArmy.ForceManagement.Services;
using ModifiedArmy.Garrison.Behaviors;
using ModifiedArmy.Garrison.Models;
using ModifiedArmy.Models;
using ModifiedArmy.Models.Fief;
using ModifiedArmy.Recruitment.Diagnostics;
using ModifiedArmy.Tool;
using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ModifiedArmy.Garrison.Services
{
    public sealed class GarrisonDonationTransferState
    {
        internal MobileParty Source { get; set; }
    }

    public static class GarrisonDonationAdapter
    {
        public static bool ShouldRunNativeEntry(
            MobileParty party, Settlement settlement)
        {
            if (Campaign.Current?.GameStarted != true) return false;
            if (ManagedPartyPolicy.IsModManagedAiParty(party)) return false;
            if (party != null && party.IsLordParty && !party.IsDisbanding &&
                party.LeaderHero != null &&
                settlement?.IsFortification == true &&
                DiplomacyHelper.IsSameFactionAndNotEliminated(
                    party.MapFaction, settlement.MapFaction))
            {
                bool owns = party.Owner?.Clan == settlement.OwnerClan;
                bool captures = Campaign.Current.GetCampaignBehavior<
                    GarrisonCaptureSupplyBehavior>()?
                    .CanDonateTroopsAfterCapture(party, settlement) == true;
                if (!owns && !captures) return false;
            }
            return true;
        }

        public static bool PrepareDonation(MobileParty party,
            ref int requested, out GarrisonDonationTransferState state)
        {
            if (ManagedPartyPolicy.IsModManagedAiParty(party))
            {
                state = null;
                requested = 0;
                return false;
            }
            MobileParty garrison = party?.CurrentSettlement?.Town?.GarrisonParty;
            state = new GarrisonDonationTransferState { Source = party };
            Settlement settlement = party?.CurrentSettlement;
            if (garrison == null || settlement == null) return true;
            FiefPartyManager fiefManager = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>();
            Dictionary<CharacterObject, int> serving = fiefManager?
                .GetServingTroopCounts(party);
            if (serving?.Count > 0 && !fiefManager.CanTransferFiefService(
                party, serving, out string transferReason))
            {
                ModLogger.Warn(string.Format(
                    "Garrison donation blocked for unsafe fief service identity: party={0}, reason={1}.",
                    party.StringId, transferReason));
                requested = 0;
                state = null;
                return false;
            }
            if (party.ActualClan != settlement.OwnerClan)
            {
                requested = Math.Min(
                    GarrisonTransferPolicyModel.GetAllowedDonationCount(
                        party, requested),
                    GarrisonRecruitmentCapacity.GetTransferFreeSlots(garrison));
                return true;
            }
            ForceManagementFacade.Current.TroopTransfers
                .TransferFieldToGarrison(party, settlement, requested);
            requested = 0;
            state = null;
            return false;
        }

        /// <summary>
        /// Native donations can mix ordinary and serving soldiers of one type.
        /// Reconcile what remains with the donor instead of assigning the entire
        /// native roster delta to a new service batch on the garrison.
        /// </summary>
        public static void ReconcileDonation(GarrisonDonationTransferState state)
        {
            if (state?.Source == null) return;
            Campaign.Current?.GetCampaignBehavior<FiefPartyManager>()?
                .ReconcilePartyFiefTroops(state.Source);
        }

        public static bool ExecuteWithdrawal(MobileParty party,
            Settlement settlement, int requested, out int before)
        {
            before = settlement?.Town?.GarrisonParty?.Party
                .NumberOfRegularMembers ?? 0;
            if (ManagedPartyPolicy.IsModManagedAiParty(party)) return false;
            GarrisonTransferPolicyModel.TransferApprovedTroopsFromGarrison(
                party, settlement, requested);
            return false;
        }

        public static void LogWithdrawal(MobileParty party,
            Settlement settlement, int before)
        {
            if (party == null || party.IsMainParty ||
                settlement?.Town?.GarrisonParty == null ||
                Clan.PlayerClan?.Kingdom == null ||
                party.MapFaction != Clan.PlayerClan.Kingdom) return;
            int remaining = settlement.Town.GarrisonParty.Party
                .NumberOfRegularMembers;
            int withdrawn = Math.Max(0, before - remaining);
            if (withdrawn <= 0) return;
            TextObject message = GameTexts.FindText(
                "str_modifiedarmy_garrison_withdrawal");
            message.SetTextVariable("PARTY_NAME",
                PartyLogFormatter.GetDisplayName(party));
            message.SetTextVariable("SETTLEMENT_NAME", settlement.Name);
            message.SetTextVariable("COUNT", withdrawn);
            ModLogger.Notice(message.ToString());
        }
    }
}
