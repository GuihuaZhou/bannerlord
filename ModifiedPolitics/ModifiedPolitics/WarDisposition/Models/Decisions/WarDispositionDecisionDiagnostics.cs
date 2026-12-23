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
            double combined, double roll, float threshold, float scale, float disposition, double contribution,
            float warNative, float peaceNative)
        {
            if (clan.Kingdom == null || clan.Kingdom != Clan.PlayerClan?.Kingdom) return;
            bool participates = combined != 0d && roll < WarDispositionDecisionScore.Participation(combined, threshold);
            string result = !participates ? "Abstain" : combined > 0d ? "War" : "Peace";
            var text = Template(decisionType, result);
            if (text == null) return;
            text.SetTextVariable("KINGDOM", clan.Kingdom.Name);
            text.SetTextVariable("CLAN", clan.Name);
            text.SetTextVariable("DISPOSITION", disposition.ToString("0.00", CultureInfo.InvariantCulture));
            text.SetTextVariable("CONTRIBUTION", contribution.ToString("0.00", CultureInfo.InvariantCulture));
            if (participates)
                text.SetTextVariable("STRENGTH", WarDispositionDecisionScore.Outcome(combined, combined > 0d,
                    roll, threshold, scale).ToString("0.00", CultureInfo.InvariantCulture));
            Context(text, decision);
            text.SetTextVariable("WAR_NATIVE", warNative.ToString("0.00", CultureInfo.InvariantCulture));
            text.SetTextVariable("PEACE_NATIVE", peaceNative.ToString("0.00", CultureInfo.InvariantCulture));
            text.SetTextVariable("COMBINED", combined.ToString("0.00", CultureInfo.InvariantCulture));
            text.SetTextVariable("REASON", new TextObject(combined == 0d
                ? "{=MP_WarVote_NeutralReason}The combined inclination is neutral."
                : "{=MP_WarVote_DrawReason}The participation check did not pass."));
            string message = text.ToString();
            var clans = emitted.GetOrCreateValue(decision);
            if (clans.TryGetValue(clan.StringId + "_assessment", out string previous) && previous == message) return;
            clans[clan.StringId + "_assessment"] = message;
            ModLogger.FileDebug(message);
        }

        /// <summary>Describes the selected tier, not a completed influence deduction; preview and relationship passes stay distinct.</summary>
        internal void Vote(KingdomDecision decision, Clan clan, DecisionOutcome outcome,
            Supporter.SupportWeights weight, bool relationshipPass, string reason)
        {
            if (clan.Kingdom == null || clan.Kingdom != Clan.PlayerClan?.Kingdom) return;
            TextObject text;
            if (outcome == null)
            {
                text = reason == "Funds"
                    ? new TextObject("{=MP_WarVote_NoFunds}[War tendency] {KINGDOM} clan {CLAN} abstains on {TARGET} during {PHASE}: influence {BALANCE} is below the minimum cost {MINIMUM}.")
                    : new TextObject("{=MP_WarVote_NoParticipation}[War tendency] {KINGDOM} clan {CLAN} abstains on {TARGET} during {PHASE}: neither option has a positive score.");
            }
            else
            {
                text = reason == "Minimum"
                    ? new TextObject("{=MP_WarVote_MinimumTier}[War tendency] {KINGDOM} clan {CLAN} selects {CHOICE} during {PHASE}. Support tier: {TIER}; expected cost is {COST}, influence balance {BALANCE}.")
                    : new TextObject("{=MP_WarVote_NativeTier}[War tendency] {KINGDOM} clan {CLAN} selects {CHOICE} during {PHASE}. Native tier is {TIER}; expected cost is {COST}, influence balance {BALANCE}.");
                var choice = Choice(outcome);
                Context(choice, decision);
                text.SetTextVariable("CHOICE", choice);
                text.SetTextVariable("TIER", new TextObject(weight == Supporter.SupportWeights.FullyPush
                    ? "{=MP_WarVote_TierFull}Full support" : weight == Supporter.SupportWeights.StronglyFavor
                    ? "{=MP_WarVote_TierStrong}Strong support" : "{=MP_WarVote_TierSlight}Slight support"));
                text.SetTextVariable("COST", decision.GetInfluenceCost(outcome, clan, weight));
            }
            Context(text, decision);
            text.SetTextVariable("KINGDOM", clan.Kingdom.Name);
            text.SetTextVariable("CLAN", clan.Name);
            text.SetTextVariable("BALANCE", clan.Influence.ToString("0.00", CultureInfo.InvariantCulture));
            text.SetTextVariable("MINIMUM", decision.GetInfluenceCostOfSupport(clan, Supporter.SupportWeights.SlightlyFavor));
            text.SetTextVariable("PHASE", new TextObject(relationshipPass
                ? "{=MP_WarVote_RelationshipPass}relationship-adjusted evaluation"
                : "{=MP_WarVote_PreliminaryPass}preliminary evaluation"));
            string message = text.ToString();
            var clans = emitted.GetOrCreateValue(decision);
            string key = clan.StringId + (relationshipPass ? "_vote_relation" : "_vote_initial");
            if (clans.TryGetValue(key, out string previous) && previous == message) return;
            clans[key] = message;
            ModLogger.FileDebug(message);
        }

        private static TextObject Choice(DecisionOutcome outcome)
        {
            if (outcome is DeclareWarDecision.DeclareWarDecisionOutcome war)
                return new TextObject(war.ShouldWarBeDeclared ? "{=MP_WarVote_ChoiceWar}declaring war involving {TARGET}" : "{=MP_WarVote_ChoiceNoWar}opposing war involving {TARGET}");
            if (outcome is MakePeaceKingdomDecision.MakePeaceDecisionOutcome peace)
                return new TextObject(peace.ShouldPeaceBeDeclared ? "{=MP_WarVote_ChoicePeace}making peace involving {TARGET}" : "{=MP_WarVote_ChoiceContinue}continuing war involving {TARGET}");
            var call = (AcceptCallToWarAgreementDecision.AcceptCallToWarAgreementDecisionOutcome)outcome;
            return new TextObject(call.ShouldAcceptCallToWar ? "{=MP_WarVote_ChoiceJoin}joining war involving {TARGET}" : "{=MP_WarVote_ChoiceReject}declining war participation involving {TARGET}");
        }

        private static void Context(TextObject text, KingdomDecision decision)
        {
            TextObject target = decision is DeclareWarDecision war ? war.FactionToDeclareWarOn.Name
                : decision is MakePeaceKingdomDecision peace ? peace.FactionToMakePeaceWith.Name
                : ((AcceptCallToWarAgreementDecision)decision).KingdomToCallToWarAgainst.Name;
            text.SetTextVariable("TARGET", target);
        }
        private static TextObject Template(string decisionType, string result)
        {
            switch (decisionType + "_" + result)
            {
                case "DeclareWar_Abstain": return new TextObject("{=MP_WarVote_DeclareWar_Abstain}[War tendency] {KINGDOM} clan {CLAN} abstains when assessing declaring war on {TARGET}. Disposition is {DISPOSITION}, native contribution {CONTRIBUTION}, combined inclination {COMBINED}; native war and non-war scores are {WAR_NATIVE} and {PEACE_NATIVE}. {REASON}");
                case "DeclareWar_War": return new TextObject("{=MP_WarVote_DeclareWar_War}[War tendency] {KINGDOM} clan {CLAN} supports war concerning {TARGET}, with strength {STRENGTH}. Disposition is {DISPOSITION}, native contribution {CONTRIBUTION}, combined inclination {COMBINED}; native war and non-war scores are {WAR_NATIVE} and {PEACE_NATIVE}.");
                case "DeclareWar_Peace": return new TextObject("{=MP_WarVote_DeclareWar_Peace}[War tendency] {KINGDOM} clan {CLAN} opposes war concerning {TARGET}, with strength {STRENGTH}. Disposition is {DISPOSITION}, native contribution {CONTRIBUTION}, combined inclination {COMBINED}; native war and non-war scores are {WAR_NATIVE} and {PEACE_NATIVE}.");
                case "MakePeace_Abstain": return new TextObject("{=MP_WarVote_MakePeace_Abstain}[War tendency] {KINGDOM} clan {CLAN} abstains when assessing peace with {TARGET}. Disposition is {DISPOSITION}, native contribution {CONTRIBUTION}, combined inclination {COMBINED}; native war and non-war scores are {WAR_NATIVE} and {PEACE_NATIVE}. {REASON}");
                case "MakePeace_War": return new TextObject("{=MP_WarVote_MakePeace_War}[War tendency] {KINGDOM} clan {CLAN} supports continuing war concerning {TARGET}, with strength {STRENGTH}. Disposition is {DISPOSITION}, native contribution {CONTRIBUTION}, combined inclination {COMBINED}; native war and non-war scores are {WAR_NATIVE} and {PEACE_NATIVE}.");
                case "MakePeace_Peace": return new TextObject("{=MP_WarVote_MakePeace_Peace}[War tendency] {KINGDOM} clan {CLAN} supports peace concerning {TARGET}, with strength {STRENGTH}. Disposition is {DISPOSITION}, native contribution {CONTRIBUTION}, combined inclination {COMBINED}; native war and non-war scores are {WAR_NATIVE} and {PEACE_NATIVE}.");
                case "AcceptCallToWar_Abstain": return new TextObject("{=MP_WarVote_AcceptCallToWar_Abstain}[War tendency] {KINGDOM} clan {CLAN} abstains when assessing joining war against {TARGET}. Disposition is {DISPOSITION}, native contribution {CONTRIBUTION}, combined inclination {COMBINED}; native war and non-war scores are {WAR_NATIVE} and {PEACE_NATIVE}. {REASON}");
                case "AcceptCallToWar_War": return new TextObject("{=MP_WarVote_AcceptCallToWar_War}[War tendency] {KINGDOM} clan {CLAN} supports joining war concerning {TARGET}, with strength {STRENGTH}. Disposition is {DISPOSITION}, native contribution {CONTRIBUTION}, combined inclination {COMBINED}; native war and non-war scores are {WAR_NATIVE} and {PEACE_NATIVE}.");
                case "AcceptCallToWar_Peace": return new TextObject("{=MP_WarVote_AcceptCallToWar_Peace}[War tendency] {KINGDOM} clan {CLAN} opposes joining war concerning {TARGET}, with strength {STRENGTH}. Disposition is {DISPOSITION}, native contribution {CONTRIBUTION}, combined inclination {COMBINED}; native war and non-war scores are {WAR_NATIVE} and {PEACE_NATIVE}.");

            }
            return null;
        }
    }
}