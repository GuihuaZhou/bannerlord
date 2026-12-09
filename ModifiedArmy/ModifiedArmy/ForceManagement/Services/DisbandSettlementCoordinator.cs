using ModifiedArmy.Garrison.Models;
using ModifiedArmy.Models;
using ModifiedArmy.Tool;
using ModifiedArmy.ForceManagement.Behaviors;
using ModifiedArmy.ForceManagement.Contracts;
using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ModifiedArmy.ForceManagement.Services
{
    public static class DisbandSettlementCoordinator
    {
        public static bool HandleFortificationMerge(
            MobileParty party, Settlement settlement)
        {
            if (party?.IsLordParty != true || party.IsMainParty ||
                party.ActualClan == null) return true;

            bool financial = IsFinancialDisband(party);
            HandlePrisoners(party, settlement, financial);
            if (financial) TransferFoodCargo(party, settlement);
            if (party.MemberRoster.TotalManCount <= 0) return false;

            DisbandSettlementResult result = new DisbandSettlementService()
                .SettleDisbandingParty(party, settlement);
            if (party.MapFaction == settlement.MapFaction)
            {
                if (settlement.Town.GarrisonParty == null)
                    settlement.AddGarrisonParty();
                MobileParty garrison = settlement.Town.GarrisonParty;
                if (garrison != null)
                {
                    TransferHeroes(party.MemberRoster, garrison);
                    ApplyInfluence(party, settlement, result.AcceptedTroops);
                    GarrisonRecruitFromPrisonersBehavior
                        .NormalizeGarrisonNow(settlement.Town);
                    LogMergeOverflow(settlement, garrison);
                }
            }
            party.MemberRoster.Clear();
            LogResult(party, settlement, result ??
                new DisbandSettlementResult
                {
                    PartyId = party.StringId,
                    ReasonCode = "NoLegalGarrison"
                });
            return false;
        }

        public static void HandleFinalization(
            MobileParty party, Settlement settlement)
        {
            if (party?.IsLordParty != true || party.IsMainParty ||
                party.ActualClan == null ||
                settlement?.IsFortification == true &&
                !settlement.IsUnderSiege) return;
            DisbandSettlementResult result = new DisbandSettlementService()
                .SettleDisbandingParty(party, settlement);
            TextObject message = GameTexts.FindText(
                "str_modifiedarmy_disband_finalization");
            message.SetTextVariable("PARTY_NAME",
                PartyLogFormatter.GetDisplayName(party));
            message.SetTextVariable("DESTINATION_NAME", settlement?.Name ??
                new TextObject("{=ModifiedArmy_NoValidDestination}" +
                    "no valid destination"));
            message.SetTextVariable("DETAILS", BuildResultDetails(result));
            ModLogger.Notice(message.ToString());
        }

        private static void HandlePrisoners(
            MobileParty party, Settlement settlement, bool financial)
        {
            if (party.PrisonRoster.TotalHeroes > 0)
            {
                TroopRoster donated = null;
                var prisoners = new List<TroopRosterElement>(
                    party.PrisonRoster.GetTroopRoster());
                foreach (TroopRosterElement element in prisoners)
                {
                    Hero prisoner = element.Character?.HeroObject;
                    if (prisoner == null) continue;
                    if (prisoner.MapFaction.IsAtWarWith(settlement.MapFaction))
                    {
                        donated ??= TroopRoster.CreateDummyTroopRoster();
                        TransferPrisonerAction.Apply(element.Character,
                            party.Party, settlement.Party);
                        donated.Add(element);
                    }
                    else EndCaptivityAction.ApplyByEscape(prisoner, null, true);
                }
                if (donated != null)
                    CampaignEventDispatcher.Instance
                        .OnPrisonerDonatedToSettlement(party,
                            donated.ToFlattenedRoster(), settlement);
            }
            if (financial && party.PrisonRoster.TotalManCount > 0)
                TransferRegularPrisoners(party, settlement);
            if (party.PrisonRoster.TotalManCount > 0)
                SellPrisonersAction.ApplyForAllPrisoners(
                    party.Party, settlement.Party);
        }

        private static void TransferRegularPrisoners(
            MobileParty party, Settlement settlement)
        {
            if (party?.PrisonRoster == null || settlement?.Party == null)
                return;
            int capacity = Math.Max(0, settlement.Party.PrisonerSizeLimit -
                settlement.Party.PrisonRoster.TotalManCount);
            foreach (TroopRosterElement element in new List<TroopRosterElement>(
                party.PrisonRoster.GetTroopRoster()))
            {
                if (capacity <= 0) break;
                if (element.Character?.IsHero == true || element.Number <= 0)
                    continue;
                int count = Math.Min(capacity, element.Number);
                int wounded = Math.Min(count, element.WoundedNumber);
                party.PrisonRoster.AddToCounts(element.Character, -count,
                    false, -wounded, 0, true, -1);
                settlement.Party.PrisonRoster.AddToCounts(element.Character,
                    count, false, wounded, 0, true, -1);
                capacity -= count;
            }
        }

        private static void TransferFoodCargo(
            MobileParty party, Settlement settlement)
        {
            if (party?.ItemRoster == null || settlement?.IsFortification != true ||
                settlement.OwnerClan != party.ActualClan) return;
            if (settlement.Town.GarrisonParty == null)
                settlement.AddGarrisonParty();
            MobileParty garrison = settlement.Town.GarrisonParty;
            if (garrison?.ItemRoster == null) return;
            for (int index = party.ItemRoster.Count - 1; index >= 0; index--)
            {
                ItemRosterElement element = party.ItemRoster[index];
                if (element.EquipmentElement.Item?.IsFood != true ||
                    element.Amount <= 0) continue;
                party.ItemRoster.AddToCounts(element.EquipmentElement,
                    -element.Amount);
                garrison.ItemRoster.AddToCounts(element.EquipmentElement,
                    element.Amount);
            }
        }

        private static bool IsFinancialDisband(MobileParty party)
        {
            return Campaign.Current?
                .GetCampaignBehavior<FinancialDisbandBehavior>()?
                .IsApproved(party) == true;
        }

        private static void TransferHeroes(
            TroopRoster source, MobileParty garrison)
        {
            foreach (TroopRosterElement element in source.GetTroopRoster())
                if (element.Character?.IsHero == true)
                    garrison.MemberRoster.Add(element);
        }

        private static void ApplyInfluence(MobileParty party,
            Settlement settlement,
            IReadOnlyDictionary<CharacterObject, int> accepted)
        {
            float influence = 0f;
            foreach (var pair in accepted)
                influence += pair.Value * Campaign.Current.Models
                    .PrisonerDonationModel
                    .CalculateInfluenceGainAfterTroopDonation(
                        party.Party, pair.Key, settlement);
            if (influence > 0f)
                GainKingdomInfluenceAction.ApplyForDonatePrisoners(
                    party, influence);
        }

        private static void LogResult(MobileParty party,
            Settlement settlement, DisbandSettlementResult result)
        {
            TextObject message = GameTexts.FindText(
                "str_modifiedarmy_disband_garrison_merge");
            message.SetTextVariable("PARTY_NAME",
                PartyLogFormatter.GetDisplayName(party));
            message.SetTextVariable("SETTLEMENT_NAME", settlement.Name);
            message.SetTextVariable("DETAILS", BuildResultDetails(result));
            ModLogger.Notice(message.ToString());
        }

        private static string BuildResultDetails(
            DisbandSettlementResult result)
        {
            var details = new List<string>();
            AddResultDetail(details, "str_modifiedarmy_disband_fief_returned",
                result?.FiefReturned ?? 0);
            AddResultDetail(details, "str_modifiedarmy_disband_fief_placed",
                result?.FiefPlaced ?? 0);
            AddResultDetail(details,
                "str_modifiedarmy_disband_fief_transferred",
                result?.FiefTransferredWithService ?? 0);
            AddResultDetail(details,
                "str_modifiedarmy_disband_ordinary_accepted",
                result?.OrdinaryAccepted ?? 0);
            AddResultDetail(details, "str_modifiedarmy_disband_fief_lost",
                result?.FiefForcedLost ?? 0);
            AddResultDetail(details, "str_modifiedarmy_disband_ordinary_lost",
                result?.OrdinaryForcedLost ?? 0);
            if (details.Count == 0)
                details.Add(GameTexts.FindText(
                    "str_modifiedarmy_disband_no_troops").ToString());
            return string.Join(GameTexts.FindText(
                "str_modifiedarmy_log_list_separator").ToString(), details);
        }

        private static void AddResultDetail(List<string> details,
            string textId, int count)
        {
            if (count <= 0) return;
            TextObject detail = GameTexts.FindText(textId);
            detail.SetTextVariable("COUNT", count);
            details.Add(detail.ToString());
        }

        private static void LogMergeOverflow(
            Settlement settlement, MobileParty garrison)
        {
            int reserved = GarrisonRecruitmentCapacity
                .GetActiveSupplyEscortCount(settlement);
            int effective = GarrisonRecruitmentCapacity
                .GetEffectiveMemberCount(garrison, reserved);
            int limit = garrison.Party.PartySizeLimit;
            if (effective <= limit) return;
            TextObject message = GameTexts.FindText(
                "str_modifiedarmy_disband_merge_overflow");
            message.SetTextVariable("SETTLEMENT_ID", settlement.StringId);
            message.SetTextVariable("REGULARS",
                garrison.Party.NumberOfRegularMembers);
            message.SetTextVariable("HEROES",
                garrison.MemberRoster.TotalHeroes);
            message.SetTextVariable("RESERVED", reserved);
            message.SetTextVariable("LIMIT", limit);
            message.SetTextVariable("EXCESS", effective - limit);
            ModLogger.Debug(message.ToString());
        }
    }
}
