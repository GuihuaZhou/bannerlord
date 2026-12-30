// Read-only political contacts. Election prompts and offers remain owned by the active council.
using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ModifiedPolitics.PoliticalBloc.UI
{
    internal static class BlocInquiry
    {
        /// <summary>Open the representative's encyclopedia entry only on explicit request.</summary>
        internal static void Show(string title, TextObject message, Hero leader)
        {
            bool available = leader?.CharacterObject != null;
            var body = available
                ? new TextObject("{=MP_BlocContact}{MESSAGE}{NL}Leader: {HERO}")
                    .SetTextVariable("MESSAGE", message).SetTextVariable("NL", Environment.NewLine)
                    .SetTextVariable("HERO", leader.Name)
                : message;
            InformationManager.ShowInquiry(new InquiryData(title, body.ToString(), available, true,
                new TextObject("{=MP_BlocViewLeader}View leader").ToString(),
                new TextObject("{=MP_BlocBack}Back").ToString(),
                () => new HeroVM(leader, true).ExecuteLink(), null, string.Empty, 0f, null, null, null),
                false, false);
        }
    }
}
