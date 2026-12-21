// Diplomacy scoring reads Campaign-owned disposition; no persistent state is changed.
using System;
using System.Globalization;
using ModifiedPolitics.WarDisposition.Config;
using ModifiedPolitics.Tool;
using ModifiedPolitics.Models.WarDisposition.Rules;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;
using TaleWorlds.CampaignSystem.Election;

namespace ModifiedPolitics.Models.WarDisposition.Decisions
{
    /// <summary>Compares actual opposing support scores after disposition adjustments.</summary>
    public static class WarDispositionDecisionSupport
    {


        [ThreadStatic]
        private static bool evaluatingOpponent;


        /// <summary>Evaluates direction, stable participation and continuous support for both outcomes.</summary>
        public static void Apply(KingdomDecision decision, string target, Clan clan, bool outcomeSupportsWar, string decisionType,
            string outcomeType, Func<float> evaluateOpponent, ref float support)
        {
            if (evaluatingOpponent || !WarDispositionClanEligibility.IsEligible(clan)
                || Campaign.Current == null)
                return;

            var manager = Campaign.Current.GetCampaignBehavior<WarDispositionManager>();
            if (manager == null || !manager.TryGetData(clan, out WarDispositionData data))
                return;

            evaluatingOpponent = true;
            float opposingSupport = evaluateOpponent();
            evaluatingOpponent = false;

            float originalSupport = support;
            var config = WarDispositionConfigManager.Instance.RequireActive();
            double preference = WarDispositionDecisionScore.NativePreference(
                outcomeSupportsWar ? originalSupport : opposingSupport,
                outcomeSupportsWar ? opposingSupport : originalSupport,
                config.DecisionNativeHalfSaturation);
            double contribution = config.DecisionNativeWeight * preference;
            double combined = WarDispositionDecisionScore.Combined(
                data.Value, preference, config.DecisionNativeWeight);
            string identity = decision.GetType().FullName + "|" + decision.Kingdom.StringId
                + "|" + decision.ProposerClan?.StringId + "|" + target + "|" + clan.StringId
                + "|" + decision.TriggerTime.ToDays.ToString("R", CultureInfo.InvariantCulture);
            double roll = WarDispositionDecisionScore.Roll(identity);
            support = WarDispositionDecisionScore.Outcome(combined, outcomeSupportsWar, roll,
                config.DecisionParticipationThreshold, config.DecisionSupportScale);

            manager.DecisionDiagnostics.Assessment(decision, clan, decisionType, combined, roll,
                config.DecisionParticipationThreshold, config.DecisionSupportScale, data.Value, contribution,
                outcomeSupportsWar ? originalSupport : opposingSupport,
                outcomeSupportsWar ? opposingSupport : originalSupport);
        }
    }
}