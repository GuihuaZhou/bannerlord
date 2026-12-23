// Influence diagnostics consume calculated snapshots only; they never award, spend, or recompute native income.
using System;
using System.Linq;
using ModifiedPolitics.ClanInfluence.Config;
using ModifiedPolitics.ClanInfluence.Models;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace ModifiedPolitics.ClanInfluence.Diagnostics
{
    internal static class ClanInfluenceDiagnostics
    {
        /// <summary>Configuration errors remain global and explicit; only an entirely published set is reported as loaded.</summary>
        internal static void ConfigurationLoaded()
        {
            var text = new TextObject("{=MP_InfluenceConfigLoaded}[Influence] Loaded decay policies for {COUNT} cultures.");
            text.SetTextVariable("COUNT", ClanInfluenceConfigManager.Instance.Policies.Count());
            ModLogger.FileInfo(text.ToString());
        }

        internal static void ConfigurationFailed(Exception exception)
        {
            var text = new TextObject("{=MP_InfluenceConfigFailed}[Influence] Culture decay configuration failed; native income is retained. error={ERROR}");
            text.SetTextVariable("ERROR", exception.GetType().Name + " " + exception.Message);
            ModLogger.FileError(text.ToString());
        }

        /// <summary>Reports the active model once at session start; an overridden entry cannot be assumed compatible.</summary>
        internal static void UnsupportedModel(Type type)
        {
            var text = new TextObject("{=MP_InfluenceUnsupportedModel}[Influence] Active clan politics model overrides the supported income entry; decay integration requires verification. model={MODEL}");
            text.SetTextVariable("MODEL", type.FullName);
            ModLogger.FileWarn(text.ToString());
        }

        /// <summary>Filters only diagnostic detail; the business model has no player-kingdom check.</summary>
        internal static bool ShouldLog(Kingdom kingdom, Kingdom playerKingdom) => kingdom != null && playerKingdom != null && kingdom == playerKingdom;

        internal static void Problem(Clan clan, string reason)
        {
            var text = new TextObject("{=MP_InfluenceEvaluationSkipped}[Influence] {KINGDOM} / {CLAN}: decay term not applied, reason={REASON}.");
            text.SetTextVariable("KINGDOM", clan.Kingdom.Name); text.SetTextVariable("CLAN", clan.Name);
            text.SetTextVariable("REASON", ProblemText(reason));
            if (reason == "UnsupportedInfluenceComposition") ModLogger.FileWarn(text.ToString());
            else ModLogger.FileDebug(text.ToString());
        }

        private static TextObject ProblemText(string reason)
        {
            switch (reason)
            {
                case "ConfigurationNotReady": return new TextObject("{=MP_InfluenceReasonConfigurationNotReady}settings are unavailable");
                case "UnknownKingdomCulture": return new TextObject("{=MP_InfluenceReasonUnknownKingdomCulture}the kingdom culture has no policy");
                case "InvalidInfluenceStock": return new TextObject("{=MP_InfluenceReasonInvalidInfluenceStock}the influence balance is invalid");
                case "InvalidInfluenceDecay": return new TextObject("{=MP_InfluenceReasonInvalidInfluenceDecay}the decay amount is invalid");
                case "UnsupportedInfluenceComposition": return new TextObject("{=MP_InfluenceReasonUnsupportedInfluenceComposition}income factors or limits prevent applying decay");
                case "NotApplicable": return new TextObject("{=MP_InfluenceReasonNotApplicable}this clan is ineligible");
                default: return new TextObject("{=MP_InfluenceOther}Unknown cause {CODE}").SetTextVariable("CODE", reason);
            }
        }

        /// <summary>Labels an observation-time estimate, never a claimed before/after payment.</summary>
        internal static void BandChanged(Clan clan, InfluenceDecayEvaluation evaluation,
            InfluenceDecayObservation previous, string change)
        {
            var text = new TextObject("{=MP_InfluenceDecayBandChanged}[Influence] {KINGDOM} clan {CLAN} is a {ROLE} with {INFLUENCE} influence. {CHANGE}The threshold is {THRESHOLD} and coefficient is {COEFFICIENT}. {RESULT}");
            text.SetTextVariable("KINGDOM", clan.Kingdom.Name);
            text.SetTextVariable("CLAN", clan.Name);
            text.SetTextVariable("ROLE", new TextObject(evaluation.IsRuler ? "{=MP_InfluenceRuler}Ruling clan" : "{=MP_InfluenceOrdinary}Member clan"));
            text.SetTextVariable("INFLUENCE", evaluation.Influence.ToString("F2"));
            text.SetTextVariable("THRESHOLD", evaluation.Threshold.ToString("G9"));
            text.SetTextVariable("COEFFICIENT", evaluation.Coefficient.ToString("G9"));
            TextObject context = TextObject.GetEmpty();
            if (previous != null && (change == "RoleChanged" || change == "ThresholdChanged"))
                context = new TextObject(change == "RoleChanged"
                    ? "{=MP_InfluenceRoleChange}The clan role changed. Previous threshold was {OLD}. "
                    : "{=MP_InfluenceRuleChange}The policy changed. Previous threshold was {OLD}. ")
                    .SetTextVariable("OLD", previous.Evaluation.Threshold.ToString("G9"));
            text.SetTextVariable("CHANGE", context);
            var result = evaluation.Decay > 0
                ? new TextObject("{=MP_InfluenceDailyEstimate}Estimated daily loss is {DECAY}.")
                    .SetTextVariable("DECAY", evaluation.Decay < 0.005 ? evaluation.Decay.ToString("G3") : evaluation.Decay.ToString("F2"))
                : new TextObject("{=MP_InfluenceNoLoss}No daily decay applies.");
            text.SetTextVariable("RESULT", result);
            ModLogger.FileDebug(text.ToString());
        }
    }

    internal sealed class InfluenceDecayObservation
    {
        internal InfluenceDecayObservation(InfluenceDecayEvaluation evaluation) { Evaluation = evaluation; CurrentBand = Band(evaluation.Influence, evaluation.Threshold); }
        internal InfluenceDecayEvaluation Evaluation { get; }
        internal int CurrentBand { get; }

        /// <summary>Diagnostic bands have no effect on the quadratic decay function.</summary>
        internal static int Band(double influence, double threshold) => influence <= threshold ? 0 : influence < 1.5 * threshold ? 1 : influence < 2 * threshold ? 2 : 3;

        /// <summary>Suppresses repeated UI/day observations and the first non-decaying observation.</summary>
        internal static string Change(InfluenceDecayObservation previous, InfluenceDecayEvaluation current)
        {
            int band = Band(current.Influence, current.Threshold);
            if (previous == null) return band == 0 ? null : "EnteredDecay";
            var old = previous.Evaluation;
            if (old.IsRuler != current.IsRuler) return "RoleChanged";
            if (old.CultureId != current.CultureId || old.Threshold != current.Threshold || old.Coefficient != current.Coefficient) return "ThresholdChanged";
            return previous.CurrentBand == band ? null : band == 0 ? "ExitedDecay" : previous.CurrentBand == 0 ? "EnteredDecay" : "BandChanged";
        }
    }
}
