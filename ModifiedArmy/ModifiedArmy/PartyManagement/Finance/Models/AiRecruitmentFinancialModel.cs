using ModifiedArmy.common;
using ModifiedArmy.Models;
using ModifiedArmy.Recruitment.Models;
using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace ModifiedArmy.PartyManagement.Finance.Models
{
    /// <summary>
    /// Prevents AI recruitment from creating a party whose full post-exemption
    /// wage cannot be sustained for the configured reserve period.
    /// </summary>
    public static class AiRecruitmentFinancialModel
    {
        /// <summary>
        /// Returns the additional daily wage that can be safely committed
        /// after considering the party limit and its allocated clan funds.
        /// </summary>
        public static float GetAvailableAdditionalDailyWage(
            MobileParty party)
        {
            if (party?.LeaderHero?.Clan == null)
            {
                return 0f;
            }

            float usableLimit = Math.Max(0f,
                party.PaymentLimit * RecruitmentBudget.WageLimitUsageRatio);
            return Math.Max(0f, usableLimit - Math.Max(0f, party.TotalWage));
        }

        /// <summary>
        /// Converts the available daily wage into a maximum quantity of the
        /// requested troop type.
        /// </summary>
        public static int GetAffordableTroopCount(
            MobileParty party,
            CharacterObject troop,
            int requestedCount)
        {
            if (requestedCount <= 0 || troop == null)
            {
                return 0;
            }

            var state = RecruitmentSimulationState.Create(party);
            float fallback = EstimateUnitDailyWage(troop,
                NewPartyWageModel.IsFormalWarLordParty(party));
            int low = 0, high = requestedCount;
            while (low < high)
            {
                int count = low + (high - low + 1) / 2;
                if (state.MeasureAddedWage(troop, count, fallback)
                    <= GetAvailableAdditionalDailyWage(party)) low = count;
                else high = count - 1;
            }
            return low;
        }

        /// <summary>
        /// Estimates one troop's effective daily wage, including the formal
        /// war multiplier applied to active war parties.
        /// </summary>
        public static float EstimateUnitDailyWage(
            MobileParty party,
            CharacterObject troop)
        {
            if (party == null || troop == null) return 0f;
            if (party.ActualClan == Clan.PlayerClan || party.CurrentSettlement?.OwnerClan == Clan.PlayerClan && party.IsGarrison)
                return EstimateUnitDailyWage(troop, NewPartyWageModel.IsFormalWarLordParty(party));
            return RecruitmentSimulationState.Create(party).MeasureAddedWage(
                troop, 1, EstimateUnitDailyWage(troop, NewPartyWageModel.IsFormalWarLordParty(party)));
        }

        /// <summary>Estimates unit wage for a live or planned lord party.</summary>
        public static float EstimateUnitDailyWage(
            CharacterObject troop,
            bool formalWarLordParty) =>
            Campaign.Current.Models.PartyWageModel.GetCharacterWage(troop) *
            (formalWarLordParty ? NewPartyWageModel.WarWageMultiplier : 1f);

        /// <summary>
        /// Returns the wage a party must sustain after temporary fief troop
        /// exemptions expire. Recruitment planning uses the same value.
        /// </summary>
        public static float GetLongTermDailyWage(MobileParty party)
        {
            if (Campaign.Current.Models.PartyWageModel
                is NewPartyWageModel wageModel)
            {
                return wageModel.GetTotalWageWithoutFiefExemption(
                    party,
                    party.MemberRoster,
                    false).ResultNumber;
            }

            return party.TotalWage;
        }
    }
}
