// Read-only supporter presentation from the election snapshot's actual clan leader.
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Library;
using System.Collections.Generic;
using TaleWorlds.Core.ViewModelCollection.Information;

namespace ModifiedPolitics.SettlementAllocation.Presentation
{
    public sealed class SettlementElectionSupporterVM : ViewModel
    {
        private readonly Hero _hero;
        private readonly int _influence;

        internal SettlementElectionSupporterVM(Hero hero, int weight, int influence)
        {
            _hero = hero;
            VoteWeight = weight;
            _influence = influence;
            Visual = new CharacterImageIdentifierVM(hero == null ? null : CampaignUIHelper.GetCharacterCode(hero.CharacterObject, false));
            SupportWeightImagePath = WeightImage(weight);
        }

        [DataSourceProperty] public CharacterImageIdentifierVM Visual { get; }
        [DataSourceProperty] public int VoteWeight { get; }
        /// <summary>Gauntlet TextWidget.Text requires a string; keep the numeric ballot separate from its display binding.</summary>
        [DataSourceProperty] public string VoteWeightText => VoteWeight.ToString(System.Globalization.CultureInfo.InvariantCulture);
        [DataSourceProperty] public string SupportWeightImagePath { get; }

        internal static string WeightImage(int weight) =>
            weight >= 1 && weight <= 4 ? @"SPKingdom\voter_strength" + System.Math.Min(3, weight) : "";

        public void ExecuteBeginHint()
        {
            if (_hero == null)
                return;

            GameTexts.SetVariable("AMOUNT", _influence);
            GameTexts.SetVariable("INFLUENCE_ICON", "{=!}<img src=\"General\\Icons\\Influence@2x\" extend=\"5\">");
            var rows = new List<TooltipProperty>
            {
                new TooltipProperty(_hero.Name.ToString(), VoteTooltip(),
                    0, false, TooltipProperty.TooltipPropertyFlags.None, null)
            };
            InformationManager.ShowTooltip(typeof(List<TooltipProperty>), new object[] { rows });
        }

        private string VoteTooltip()
        {
            var text = new TaleWorlds.Localization.TextObject("{=MP_SupporterVote}{VOTES} votes; committed influence {COST}");
            text.SetTextVariable("VOTES", VoteWeight);
            text.SetTextVariable("COST", _influence);
            return text.ToString();
        }
        public void ExecuteEndHint() => MBInformationManager.HideInformations();
    }
}
