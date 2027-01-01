// Independent faction council settlement presentation copied from the mod kingdom decision panel. Native settlements own all values.
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Items;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;

namespace ModifiedPolitics.SettlementAllocation.Presentation
{
    public sealed class FactionCouncilInfoVM : ViewModel
    {
        private readonly Settlement _settlement;

        internal FactionCouncilInfoVM(Settlement settlement)
        {
            _settlement = settlement;
            Owner = new HeroVM(settlement.OwnerClan?.Leader, false);
            foreach (var village in settlement.BoundVillages)
                BoundVillages.Add(new EncyclopediaSettlementVM(village.Settlement));
            if (!settlement.IsCastle)
                foreach (var hero in settlement.Notables)
                    NotableCharacters.Add(new HeroVM(hero, false));

            WallsHint = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownWallsTooltip(settlement.Town));
            MilitasHint = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownMilitiaTooltip(settlement.Town));
            ProsperityHint = settlement.IsTown
                ? new BasicTooltipViewModel(() => CampaignUIHelper.GetTownProsperityTooltip(settlement.Town))
                : new BasicTooltipViewModel(() => GameTexts.FindText("str_prosperity").ToString());
            LoyaltyHint = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownLoyaltyTooltip(settlement.Town));
            SecurityHint = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownSecurityTooltip(settlement.Town));
            FoodHint = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownFoodTooltip(settlement.Town));
            GarrisonHint = new BasicTooltipViewModel(() => CampaignUIHelper.GetTownGarrisonTooltip(settlement.Town));
        }

        [DataSourceProperty] public string SettlementImageID => _settlement.SettlementComponent?.WaitMeshName ?? "";
        [DataSourceProperty] public string SettlementName => _settlement.Name.ToString();
        [DataSourceProperty] public string DetailsText => GameTexts.FindText("str_people_encyclopedia_details").ToString();
        [DataSourceProperty] public string OwnerText => GameTexts.FindText("str_owner").ToString();
        [DataSourceProperty] public HeroVM Owner { get; }
        [DataSourceProperty] public string WallsText => _settlement.Town.GetWallLevel().ToString();
        [DataSourceProperty] public string MilitasText => ((int)_settlement.Militia).ToString();
        [DataSourceProperty] public string ProsperityText => _settlement.Town == null ? "" : ((int)_settlement.Town.Prosperity).ToString();
        [DataSourceProperty] public string LoyaltyText => _settlement.Town?.Loyalty.ToString("0.#") ?? "-";
        [DataSourceProperty] public string SecurityText => _settlement.Town?.Security.ToString("0.#") ?? "-";
        [DataSourceProperty] public string FoodText => _settlement.Town.FoodStocks.ToString("0.0");
        [DataSourceProperty] public string GarrisonText => (_settlement.Town.GarrisonParty?.Party.NumberOfAllMembers ?? 0).ToString();
        [DataSourceProperty] public bool HasNotables => NotableCharacters.Count > 0;
        [DataSourceProperty] public string NotableCharactersText => GameTexts.FindText("str_notable_characters").ToString();
        [DataSourceProperty] public string BoundSettlementText => GameTexts.FindText("str_villages").ToString();
        [DataSourceProperty] public MBBindingList<HeroVM> NotableCharacters { get; } = new MBBindingList<HeroVM>();
        [DataSourceProperty] public MBBindingList<EncyclopediaSettlementVM> BoundVillages { get; } = new MBBindingList<EncyclopediaSettlementVM>();
        [DataSourceProperty] public BasicTooltipViewModel WallsHint { get; }
        [DataSourceProperty] public BasicTooltipViewModel MilitasHint { get; }
        [DataSourceProperty] public BasicTooltipViewModel ProsperityHint { get; }
        [DataSourceProperty] public BasicTooltipViewModel LoyaltyHint { get; }
        [DataSourceProperty] public BasicTooltipViewModel SecurityHint { get; }
        [DataSourceProperty] public BasicTooltipViewModel FoodHint { get; }
        [DataSourceProperty] public BasicTooltipViewModel GarrisonHint { get; }
    }
}
