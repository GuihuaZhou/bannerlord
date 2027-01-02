// File-only record of one clan's stance on one allocation. Receives captured factors
// from the stance model and never looks up another clan's plans or recomputes scores.
using System.Collections.Generic;
using System.Text;
using ModifiedPolitics.PoliticalStances.Domain;
using ModifiedPolitics.SettlementAllocation.Domain;
using ModifiedPolitics.SettlementAllocation.Models;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;
using static ModifiedPolitics.SettlementAllocation.Diagnostics.CouncilDiagnostics;

namespace ModifiedPolitics.SettlementAllocation.Diagnostics
{
    internal sealed class StanceTrace
    {
        private readonly TextObject _settlement, _owner;
        private readonly List<string> _options = new List<string>();
        private readonly StringBuilder _details;

        /// <summary>Bind this record to one observer before evaluating any candidate.</summary>
        internal StanceTrace(TextObject settlement, TextObject owner, bool details)
        {
            _settlement = settlement;
            _owner = owner;
            if (details) _details = new StringBuilder();
        }

        /// <summary>Describe the observer's comparison baseline once for all its candidates.</summary>
        internal void Factors(double influence, double maximum, double lower, double upper)
        {
            if (_details == null) return;
            _details.Append(' ').Append(T("{=MP_StanceThresholds}Scores below {V0} indicate opposition and scores above {V1} indicate support. All other scores are neutral.", lower, upper));
            _details.Append(' ').Append(T("{=MP_StanceObserver}The clan has {V0} influence and rates the greatest threat at {V1}.", influence, maximum));
        }

        /// <summary>Use the actual attitude even when a small score lies close to a boundary.</summary>
        private void Result(StanceOption<Clan> option, bool self)
        {
            var target = self ? T("{=MP_StanceOwnClan}its own clan") : option.Target.Name.ToString();
            var template = option.Attitude switch
            {
                PoliticalAttitude.Support => "{=MP_StanceSupport}supports awarding the fief to {V0}, scoring it at {V1} points",
                PoliticalAttitude.Oppose => "{=MP_StanceOppose}opposes awarding the fief to {V0}, scoring it at {V1} points",
                _ => "{=MP_StanceNeutral}is neutral about awarding the fief to {V0}, scoring it at {V1} points"
            };
            _options.Add(T(template, target, option.Score));
        }

        /// <summary>Keep the no-promise baseline separate from the gain.</summary>
        internal void Self(double willingness, int votes, double basis, double gain, StanceOption<Clan> option)
        {
            Result(option, true);
            _details?.Append(' ').Append(T("{=MP_StanceSelf}Its willingness to claim the fief is {V0}, giving a base score of {V1}. The {V2} votes promised by other clans add {V3} points.",
                willingness, basis, votes, gain));
        }

        /// <summary>Use the political benefit and cost already calculated for this candidate.</summary>
        internal void Rival(CooperationThreat threat, double benefit, SettlementFiefSaturation saturation, int price, double cost,
            StanceOption<Clan> option)
        {
            Result(option, false);
            _details?.Append(' ').Append(T("{=MP_StanceRival}If {V0} receives the fief, the evaluating clan's relative power will be {V1} and the recipient's will be {V2}. Their relation of {V4} gives a factor of {V5}. Applying this and the ideology factor of {V6} changes the base threat from {V3} to {V7}. The difference from the highest threat adds {V8} points. Fief count adjusts the score by {V9} points and fief value by {V10}. The pledge of {V11} influence costs {V12} points.",
                option.Target.Name, threat.Observer, threat.Candidate, threat.Base, threat.Relation, threat.RelationFactor,
                threat.Ideology, threat.Value, benefit, saturation.Count, saturation.Value, price, cost));
        }

        /// <summary>Render the captured results without requesting another evaluation.</summary>
        public override string ToString()
        {
            var summary = _options.Count == 0
                ? T("{=MP_StanceEmpty}For {V0}, {V1} has no eligible candidates to assess.", _settlement, _owner)
                : T("{=MP_StanceHeader}For {V0}, {V1} {V2}.", _settlement, _owner,
                    string.Join(T("{=MP_StanceSeparator}; "), _options));
            return summary + _details?.ToString();
        }

        /// <summary>Flush the completed evaluation as one file record.</summary>
        internal void Write() => ModLogger.FileDebug(ToString());
    }
}
