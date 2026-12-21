// Campaign-owned diplomacy diagnostics deduplicate complete assessments without changing scoring or saves.
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Localization;

namespace ModifiedPolitics.Models.WarDisposition.Decisions
{
    internal sealed class WarDispositionDecisionDiagnostics
    {
        // Weak decision keys release finished elections; values contain only strings.
        private readonly ConditionalWeakTable<KingdomDecision, Dictionary<string, string>> emitted =
            new ConditionalWeakTable<KingdomDecision, Dictionary<string, string>>();

        /// <summary>Logs a complete localized assessment only when its rendered values change.</summary>
        internal void Assessment(KingdomDecision decision, Clan clan, string decisionType,
            double combined, double roll, float threshold, float scale, float disposition, double contribution)
        {
            if (clan.Kingdom == null || clan.Kingdom != Clan.PlayerClan?.Kingdom) return;
            bool participates = combined != 0d && roll < WarDispositionDecisionScore.Participation(combined, threshold);
            string result = !participates ? "Abstain" : combined > 0d ? "War" : "Peace";
            var text = Template(decisionType, result);
            if (text == null) return;
            text.SetTextVariable("CLAN", clan.Name);
            text.SetTextVariable("DISPOSITION", disposition.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture));
            text.SetTextVariable("CONTRIBUTION", contribution.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture));
            if (participates)
                text.SetTextVariable("STRENGTH", WarDispositionDecisionScore.Outcome(combined, combined > 0d,
                    roll, threshold, scale).ToString("0.00", CultureInfo.InvariantCulture));
            string message = text.ToString();
            var clans = emitted.GetOrCreateValue(decision);
            if (clans.TryGetValue(clan.StringId, out string previous) && previous == message) return;
            clans[clan.StringId] = message;
            ModLogger.Info(message);
        }

        private static TextObject Template(string decisionType, string result)
        {
            switch (decisionType + "_" + result)
            {
                case "DeclareWar_Abstain": return new TextObject("{=MP_WarVote_DeclareWar_Abstain}[War tendency] {CLAN} abstains in the declare-war vote. War disposition is {DISPOSITION}; native contribution is {CONTRIBUTION}.");
                case "DeclareWar_War": return new TextObject("{=MP_WarVote_DeclareWar_War}[War tendency] {CLAN} supports declaring war in the declare-war vote, with support strength {STRENGTH}. War disposition is {DISPOSITION}; native contribution is {CONTRIBUTION}.");
                case "DeclareWar_Peace": return new TextObject("{=MP_WarVote_DeclareWar_Peace}[War tendency] {CLAN} opposes declaring war in the declare-war vote, with support strength {STRENGTH}. War disposition is {DISPOSITION}; native contribution is {CONTRIBUTION}.");
                case "MakePeace_Abstain": return new TextObject("{=MP_WarVote_MakePeace_Abstain}[War tendency] {CLAN} abstains in the peace vote. War disposition is {DISPOSITION}; native contribution is {CONTRIBUTION}.");
                case "MakePeace_War": return new TextObject("{=MP_WarVote_MakePeace_War}[War tendency] {CLAN} supports continuing the war in the peace vote, with support strength {STRENGTH}. War disposition is {DISPOSITION}; native contribution is {CONTRIBUTION}.");
                case "MakePeace_Peace": return new TextObject("{=MP_WarVote_MakePeace_Peace}[War tendency] {CLAN} supports making peace in the peace vote, with support strength {STRENGTH}. War disposition is {DISPOSITION}; native contribution is {CONTRIBUTION}.");
                case "AcceptCallToWar_Abstain": return new TextObject("{=MP_WarVote_AcceptCallToWar_Abstain}[War tendency] {CLAN} abstains in the call-to-war vote. War disposition is {DISPOSITION}; native contribution is {CONTRIBUTION}.");
                case "AcceptCallToWar_War": return new TextObject("{=MP_WarVote_AcceptCallToWar_War}[War tendency] {CLAN} supports joining the war in the call-to-war vote, with support strength {STRENGTH}. War disposition is {DISPOSITION}; native contribution is {CONTRIBUTION}.");
                case "AcceptCallToWar_Peace": return new TextObject("{=MP_WarVote_AcceptCallToWar_Peace}[War tendency] {CLAN} opposes joining the war in the call-to-war vote, with support strength {STRENGTH}. War disposition is {DISPOSITION}; native contribution is {CONTRIBUTION}.");

            }
            return null;
        }
    }
}