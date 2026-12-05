// Read-only supporter presentation from the election snapshot's actual clan leader.
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Library;

namespace ModifiedPolitics.SettlementAllocation.Presentation
{
    public sealed class SettlementElectionSupporterVM : ViewModel
    {
        private readonly Hero _hero;

        internal SettlementElectionSupporterVM(Hero hero, int weight)
        {
            _hero = hero;
            Visual = new CharacterImageIdentifierVM(hero == null ? null : CampaignUIHelper.GetCharacterCode(hero.CharacterObject, false));
            SupportWeightImagePath = WeightImage(weight);
        }

        [DataSourceProperty] public CharacterImageIdentifierVM Visual { get; }
        [DataSourceProperty] public string SupportWeightImagePath { get; }

        internal static string WeightImage(int weight) =>
            weight >= 1 && weight <= 3 ? @"SPKingdom\voter_strength" + weight : "";

        public void ExecuteBeginHint()
        {
            if (_hero != null)
                InformationManager.ShowTooltip(typeof(Hero), new object[] { _hero, false });
        }

        public void ExecuteEndHint() => MBInformationManager.HideInformations();
    }
}
