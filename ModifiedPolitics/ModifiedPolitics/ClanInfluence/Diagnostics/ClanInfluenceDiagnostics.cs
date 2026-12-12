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
            var rows = ClanInfluenceConfigManager.Instance.Policies.OrderBy(policy => policy.CultureId, StringComparer.Ordinal).ToArray();
            var text = new TextObject("{=MP_InfluenceConfigLoaded}[Influence] Loaded culture decay policies: count={COUNT}, policies={POLICIES}.");
            text.SetTextVariable("COUNT", rows.Length);
            text.SetTextVariable("POLICIES", string.Join("; ", rows.Select(row => FormattableString.Invariant($"{row.CultureId}: ruler={row.RulerDecayThreshold}, clan={row.ClanDecayThreshold}, coefficient={row.DecayCoefficient}"))));
            ModLogger.FileInfo(text.ToString());
        }

        internal static void ConfigurationFailed(Exception exception)
        {
            var text = new TextObject("{=MP_InfluenceConfigFailed}[Influence] Culture decay configuration failed; native income is retained. error={ERROR}");
            text.SetTextVariable("ERROR", exception.ToString());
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
            text.SetTextVariable("REASON", reason);
            if (reason == "UnsupportedInfluenceComposition") ModLogger.FileWarn(text.ToString());
            else ModLogger.FileDebug(text.ToString());
        }

        /// <summary>Labels an observation-time estimate, never a claimed before/after payment.</summary>
        internal static void BandChanged(Clan clan, InfluenceDecayEvaluation evaluation, int oldBand, string reason)
        {
            var text = new TextObject("{=MP_InfluenceDecayBandChanged}[Influence] {KINGDOM} / {CLAN}: culture={CULTURE}, role={ROLE}, influence={INFLUENCE}, threshold={THRESHOLD}, coefficient={COEFFICIENT}, estimated daily decay={DECAY}, band={OLD_BAND}->{NEW_BAND}, reason={REASON}.");
            text.SetTextVariable("KINGDOM", clan.Kingdom.Name); text.SetTextVariable("CLAN", clan.Name);
            text.SetTextVariable("CULTURE", clan.Kingdom.Culture.Name);
            text.SetTextVariable("ROLE", new TextObject(evaluation.IsRuler ? "{=MP_InfluenceRuler}Ruling clan" : "{=MP_InfluenceOrdinary}Member clan"));
            text.SetTextVariable("INFLUENCE", evaluation.Influence.ToString("G9"));
            text.SetTextVariable("THRESHOLD", evaluation.Threshold.ToString("G9"));
            text.SetTextVariable("COEFFICIENT", evaluation.Coefficient.ToString("G9"));
            text.SetTextVariable("DECAY", evaluation.Decay.ToString("G9"));
            text.SetTextVariable("OLD_BAND", BandText(oldBand));
            text.SetTextVariable("NEW_BAND", BandText(InfluenceDecayObservation.Band(evaluation.Influence, evaluation.Threshold)));
            text.SetTextVariable("REASON", reason);
            ModLogger.FileDebug(text.ToString());
        }

        private static TextObject BandText(int band) => new TextObject(band == 0 ? "{=MP_InfluenceBandNone}None" :
            band == 1 ? "{=MP_InfluenceBandMild}Mild" : band == 2 ? "{=MP_InfluenceBandElevated}Elevated" : "{=MP_InfluenceBandSevere}Severe");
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
