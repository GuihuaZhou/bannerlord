// Read-only supporter presentation from the election snapshot's actual clan leader.
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.Core.ViewModelCollection.Information;

namespace ModifiedPolitics.SettlementAllocation.Presentation
{
    public sealed class SettlementElectionSupporterVM : ViewModel
    {
        private readonly BasicTooltipViewModel _hint;

        internal SettlementElectionSupporterVM(Hero hero, int weight, int influence)
        {
            _hint = new BasicTooltipViewModel(() =>
            {
                var text = new TextObject("{=MP_ElectionSupporterHint}{HERO}: {VOTES} votes, {COST} influence");
                text.SetTextVariable("HERO", hero?.Name.ToString() ?? "");
                text.SetTextVariable("VOTES", weight);
                text.SetTextVariable("COST", influence);
                return text.ToString();
            });
            Visual = new CharacterImageIdentifierVM(hero == null ? null : CampaignUIHelper.GetCharacterCode(hero.CharacterObject, false));
            SupportWeightImagePath = WeightImage(weight);
        }

        [DataSourceProperty] public CharacterImageIdentifierVM Visual { get; }
        [DataSourceProperty] public string SupportWeightImagePath { get; }

        internal static string WeightImage(int weight) =>
            weight >= 1 && weight <= 3 ? @"SPKingdom\voter_strength" + weight : "";

        public void ExecuteBeginHint() => _hint.ExecuteBeginHint();
        public void ExecuteEndHint() => _hint.ExecuteEndHint();
    }
}
