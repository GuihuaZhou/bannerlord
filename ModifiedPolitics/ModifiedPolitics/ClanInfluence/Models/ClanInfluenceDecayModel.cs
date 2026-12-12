// Natural influence decay only computes a model term. Native ClanVariablesCampaignBehavior and Clan.Influence own daily writes.
using System;
using ModifiedPolitics.ClanInfluence.Config;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace ModifiedPolitics.ClanInfluence.Models
{
    internal readonly struct InfluenceDecayEvaluation
    {
        internal InfluenceDecayEvaluation(double influence, InfluenceDecayPolicy policy, bool ruler)
        {
            Influence = influence; CultureId = policy.CultureId; IsRuler = ruler;
            Threshold = ruler ? policy.RulerDecayThreshold : policy.ClanDecayThreshold;
            Coefficient = policy.DecayCoefficient;
            Decay = ClanInfluenceDecayModel.CalculateDecay(influence, Threshold, Coefficient);
        }
        internal double Influence { get; }
        internal string CultureId { get; }
        internal bool IsRuler { get; }
        internal double Threshold { get; }
        internal double Coefficient { get; }
        internal double Decay { get; }
    }

    internal static class ClanInfluenceDecayModel
    {
        /// <summary>Returns min(excess, k*excess squared/T), without integer rounding, income pre-addition or a hard inventory cap.</summary>
        internal static double CalculateDecay(double influence, double threshold, double coefficient)
        {
            if (!Finite(influence)) throw new ArgumentException("InvalidInfluenceStock");
            InfluenceDecayPolicy.Validate(threshold); InfluenceDecayPolicy.Validate(coefficient);
            double excess = Math.Max(0, influence - threshold);
            if (excess == 0) return 0;
            double ratio = coefficient * (excess / threshold);
            return ratio >= 1 ? excess : excess * ratio;
        }

        internal static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        /// <summary>Shares the scope decision with fixtures; being a minor faction is intentionally not a rejection.</summary>
        internal static bool IsEligible(bool campaign, bool kingdom, bool kingdomAlive, bool clanAlive, bool bandit,
            bool leaderAlive, bool rulerValid, bool mercenary, bool member) =>
            campaign && kingdom && kingdomAlive && clanAlive && !bandit && leaderAlive && rulerValid && !mercenary && member;

        /// <summary>Reads current kingdom culture and ruler identity on every calculation, independently of diagnostic filtering.</summary>
        internal static bool TryEvaluate(Clan clan, out InfluenceDecayEvaluation evaluation, out string reason)
        {
            evaluation = default;
            reason = "NotApplicable";
            var kingdom = clan?.Kingdom;
            if (!IsEligible(Campaign.Current != null, kingdom != null, kingdom?.IsEliminated == false, clan?.IsEliminated == false,
                clan?.IsBanditFaction == true, clan?.Leader?.IsDead == false && clan.Leader.Clan == clan,
                kingdom?.RulingClan?.IsEliminated == false && kingdom.RulingClan.Kingdom == kingdom && kingdom.RulingClan.Leader?.IsDead == false && kingdom.RulingClan.Leader.Clan == kingdom.RulingClan,
                clan?.IsUnderMercenaryService == true, kingdom != null && clan.Kingdom == kingdom)) return false;
            return TryEvaluatePolicy(kingdom.Culture?.StringId, clan == kingdom.RulingClan, clan.Influence, out evaluation, out reason);
        }

        /// <summary>Uses only published policies; unknown cultures and non-finite temporary stock retain native income.</summary>
        internal static bool TryEvaluatePolicy(string kingdomCulture, bool ruler, double influence,
            out InfluenceDecayEvaluation evaluation, out string reason)
        {
            evaluation = default;
            reason = "ConfigurationNotReady";
            if (!ClanInfluenceConfigManager.Instance.IsReady) return false;
            reason = "UnknownKingdomCulture";
            if (!ClanInfluenceConfigManager.Instance.TryGet(kingdomCulture, out var policy)) return false;
            reason = "InvalidInfluenceStock";
            if (!Finite(influence)) return false;
            evaluation = new InfluenceDecayEvaluation(influence, policy, ruler);
            reason = null;
            return true;
        }

        /// <summary>Adds one negative explanation only when native composition can express the promised net decrement; never writes clan stock.</summary>
        internal static bool TryApply(ref ExplainedNumber value, double decay, out string reason)
        {
            reason = null;
            if (!Finite(decay) || decay < 0 || decay > float.MaxValue) { reason = "InvalidInfluenceDecay"; return false; }
            if (decay == 0) return true;
            // Supported native influence sources are additive. Preserve unsupported third-party factors/limits rather than invent a second charge.
            double expected = value.ResultNumber - decay;
            if (!Finite(value.ResultNumber) || value.SumOfFactors != 0 || value.BaseNumber < value.LimitMinValue || value.BaseNumber > value.LimitMaxValue ||
                expected < value.LimitMinValue || expected > value.LimitMaxValue)
            { reason = "UnsupportedInfluenceComposition"; return false; }
            value.Add(-(float)decay, new TextObject("{=MP_InfluenceNaturalDecay}Influence decay"));
            return true;
        }
    }
}
