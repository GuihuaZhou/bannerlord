using Helpers;
using ModifiedArmy.common;
using ModifiedArmy.Garrison.Supply;
using ModifiedArmy.Garrison.Models;
using ModifiedArmy.ForceManagement.Transport;
using ModifiedArmy.Models.Fief;
using System;
using System.Collections.Generic;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Buildings;
using TaleWorlds.CampaignSystem.Roster;
using ModifiedArmy.PartyManagement.Models;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ModifiedArmy.Models
{
    public class NewPartySizeLimitModel : DefaultPartySizeLimitModel
    {
        public override TroopRoster FindAppropriateInitialRosterForMobileParty(
            MobileParty party, PartyTemplateObject partyTemplate)
        {
            if (PartyCreationScope.Matches(party?.LeaderHero))
                return TroopRoster.CreateDummyTroopRoster();
            return base.FindAppropriateInitialRosterForMobileParty(
                party, partyTemplate);
        }
        /// <summary>
        /// Supply escorts are intentionally created with fifty soldiers. Give
        /// the custom party a matching legal size limit so the native speed
        /// model does not treat sixty percent of the escort as over capacity.
        /// All other party types continue to use the native calculation.
        /// </summary>
        public override ExplainedNumber GetPartyMemberSizeLimit(
            PartyBase party,
            bool isCurrentlyAtSea,
            bool includeDescriptions = false)
        {
            if (party?.MobileParty?.PartyComponent
                is SupplyPartyComponent)
            {
                return new ExplainedNumber(
                    SupplyPartyBehavior.EscortSize,
                    includeDescriptions,
                    new TextObject(
                        "{=ModifiedArmy_SupplyPartyEscortLimit}" +
                        "Supply escort"));
            }

            if (party?.MobileParty?.PartyComponent
                is ReinforcementPartyComponent)
            {
                return new ExplainedNumber(
                    ReinforcementDispatchModel.MaximumPartySize,
                    includeDescriptions,
                    new TextObject(
                        "{=ModifiedArmy_ReinforcementPartyLimit}" +
                        "Reinforcement party"));
            }

            return base.GetPartyMemberSizeLimit(
                party,
                isCurrentlyAtSea,
                includeDescriptions);
        }

        private void AddGarrisonOwnerPerkEffects(Settlement currentSettlement, ref ExplainedNumber result)
        {
            if (currentSettlement != null && currentSettlement.IsFortification)
            {
                PerkHelper.AddPerkBonusForTown(
                    DefaultPerks.OneHanded.CorpsACorps,
                    currentSettlement.Town,
                    false,
                    ref result);
                PerkHelper.AddPerkBonusForTown(
                    DefaultPerks.Leadership.VeteransRespect,
                    currentSettlement.Town,
                    true,
                    ref result);
            }
        }

        private void AddSettlementProjectBonuses(Settlement settlement, ref ExplainedNumber result)
        {
            if (settlement != null && settlement.IsFortification)
            {
                foreach (Building building in settlement.Town.Buildings)
                {
                    if (CulturalGarrisonCapacityModel.TryGetBuildingCapacity(
                        settlement, building.BuildingType,
                        building.CurrentLevel, out int capacity))
                    {
                        if (capacity > 0)
                            result.Add(capacity,
                                building.BuildingType.Name, null);
                    }
                    else
                    {
                        building.AddEffectOfBuilding(
                            BuildingEffectEnum.GarrisonCapacity,
                            ref result);
                    }
                }
            }
        }

        /// <summary>
        /// 限制驻军人数
        /// </summary>
        /// <param name="settlement"></param>
        /// <param name="includeDescriptions"></param>
        /// <returns></returns>
        public override ExplainedNumber CalculateGarrisonPartySizeLimit(Settlement settlement, bool includeDescriptions = false)
		{
			ExplainedNumber result = new ExplainedNumber(CulturalGarrisonCapacityModel.GetBaseSize(settlement), includeDescriptions, this._baseSizeText);
			SkillHelper.AddSkillBonusForCharacter(DefaultSkillEffects.LeadershipGarrisonSizeBonus, settlement.OwnerClan.Leader.CharacterObject, ref result);
			if (settlement.IsTown)
			{
				result.Add(CulturalGarrisonCapacityModel.GetTownBonus(settlement), this._townBonusText, null);
			}
			this.AddGarrisonOwnerPerkEffects(settlement, ref result);
			this.AddSettlementProjectBonuses(settlement, ref result);
			return result;
		}



        private readonly TextObject _baseSizeText = GameTexts.FindText("str_base_size", null);
        private readonly TextObject _townBonusText = GameTexts.FindText("str_town_bonus", null);

    }
}
