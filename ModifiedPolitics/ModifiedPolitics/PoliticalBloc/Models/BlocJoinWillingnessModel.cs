// Common admission and retention policy. Only compares projections from the same input snapshot.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Domain;
using static ModifiedPolitics.PoliticalBloc.Models.PoliticalBlocRules;

namespace ModifiedPolitics.PoliticalBloc.Models
{
    internal static class BlocJoinWillingnessModel
    {
        /// <summary>Native clash may be negative. Clamp only the resulting compatibility.</summary>
        internal static int Score(int raw, bool different) =>
            (int)Math.Max(0, Math.Min(100, 100L - Math.Min(100, raw) - (different ? DifferencePenalty : 0)));

        /// <summary>Use a transitive ordinal tie key without rounding threshold comparisons.</summary>
        public static double Order(double value) => Math.Round(value / UtilityEpsilon);

        /// <summary>Centralized personal, leader and incumbent thresholds shared by both founder paths.</summary>
        public static string Admission(bool founding, double gain, double personal, double utility, double delta, double min)
        {
            if (gain + UtilityEpsilon < JoinUtilityThreshold) return "NoExpectedBenefit";
            if (personal < -UtilityEpsilon) return founding ? "FounderLeaderPersonalLoss" : "LeaderPersonalLoss";
            if (founding) return utility + UtilityEpsilon < FounderLeaderUtilityThreshold ?
                "FounderLeaderUtilityInsufficient" : "AdmissionPassed";
            if (utility < -UtilityEpsilon) return "LeaderUtilityLoss";
            if (delta < -UtilityEpsilon) return "LeaderUtilityDecreased";
            return min < -UtilityEpsilon ? "IncumbentUtilityLoss" : "AdmissionPassed";
        }

        /// <summary>Check role eligibility before constructing a new partition. Ineligible risk pairs are
        /// never committed. A separate pure projection is available for retrospective fixture comparisons.</summary>
        public static BlocDecisionResult Evaluate(BlocInputs x, BlocScenario before, string path,
            string applicant, string leader, string key)
        {
            var d = new BlocDecisionResult { Before = before, Path = path, Applicant = applicant,
                Leader = leader, Key = key, Stage = "Eligibility" };
            if (before.Error != null) return d.Finish(before.Error.Split(':')[0], before.Error);
            if (applicant == leader || !x.Clans.ContainsKey(applicant) || !x.Clans.ContainsKey(leader))
                return d.Finish("ApplicantNotEligible");
            if (x.Player == applicant || x.Player == leader) return d.Finish("PlayerClan");
            var a = x.Clans[applicant];
            var l = x.Clans[leader];
            if (a.Cooldown > 0 || d.Founding && l.Cooldown > 0) return d.Finish("RejoinCooldown");
            if (before.Rosters.Any(r => r.Members.Contains(applicant) || d.Founding && r.Members.Contains(leader)))
                return d.Finish("AlreadyMember");
            bool counter = path == "CounterFounding";
            if (d.Founding)
            {
                if (before.Groups.Count >= MaxBlocCount) return d.Finish("BlocLimitReached");
                if (counter == l.Founder || path != "Founding" && !counter) return d.Finish("FounderIneligible");
                if (counter && (before.Dominant == null || before.Pressure + UtilityEpsilon < MinimumPressure))
                    return d.Finish("CounterFoundingInsufficient", "Pressure");
                if (counter && a.Share + l.Share + UtilityEpsilon < MinimumPairPower / 100d)
                    return d.Finish("CounterFoundingInsufficient", "PairPower");
            }
            else if (!before.Groups.TryGetValue(key, out var existing) || existing.Roster.Leader != leader)
                return d.Finish("BlocInactive");
            var members = d.Founding ? new[] { leader } : before.Groups[key].Roster.Members;
            d.Stage = "Relation";
            var pair = x.Pairs[(applicant,leader)];
            d.Relation = pair.Relation;
            foreach (var m in members)
            {
                int r = x.Pairs[(applicant,m)].Relation;
                if (m != leader) d.Worst = Math.Min(d.Worst ?? int.MaxValue, r);
                if (r > (m == leader ? LeaderFloor : MemberFloor)) continue;
                d.Conflict = m;
                return d.Finish(m == leader ? "LeaderClanRelationTooLow" : "ExistingMemberRelationTooLow");
            }
            if (d.Founding && x.Pairs[(leader,applicant)].Relation <= LeaderFloor)
                return d.Finish("LeaderClanRelationTooLow", "Reverse");
            d.Stage = "Compatibility";
            d.Compatibility = pair.Fit;
            foreach (var m in members)
            {
                if (x.Pairs[(applicant,m)].Fit >= (m == leader ? LeaderCompatibility : MemberCompatibility)) continue;
                d.Conflict = m;
                return d.Finish(m == leader ? "PoliticalCompatibilityTooLow" : "SevereMemberCompatibilityConflict");
            }
            if (d.Founding && x.Pairs[(leader,applicant)].Fit < LeaderCompatibility)
                return d.Finish("PoliticalCompatibilityTooLow", "Reverse");
            d.Stage = "Leadership";
            if (l.Share > UtilityEpsilon) d.RiskRatio = a.Share / l.Share;
            else if (d.Founding && a.Share <= UtilityEpsilon) return d.Finish("NoExpectedBenefit", "ZeroPower");
            d.RiskVeto = (d.RiskRatio.HasValue ? d.RiskRatio.Value + UtilityEpsilon >= Risk : a.Share > UtilityEpsilon)
                && pair.Relation < Trusted;
            if (d.RiskVeto) return d.Finish("LeadershipRiskTooHigh");
            if (counter && x.Cooperation(applicant,leader) <= 0)
                return d.Finish("CounterFoundingInsufficient", "NoCooperation");

            d.Stage = "Utility";
            d.After = Project(x, before, key, leader, applicant);
            if (d.After.Error != null) return d.Finish(d.After.Error.Split(':')[0], d.After.Error);
            var after = d.After;
            d.Scored = true;
            d.Gain = after.Values[applicant].G - before.Values[applicant].G;
            d.Delta = after.Groups[key].L - (d.Founding ? 0 : before.Groups[key].L);
            d.MinimumId = members.OrderBy(id => after.Values[id].G).ThenBy(id => id, StringComparer.Ordinal).First();
            d.Minimum = after.Values[d.MinimumId].G;
            if (counter && before.Dominant != after.Dominant)
                return d.Finish("CounterFoundingInsufficient", "DominantChanged");
            if (counter && (after.Values[leader].Counter <= 0 || after.Values[applicant].Counter <= 0))
                return d.Finish("CounterFoundingInsufficient", "NoSharedOpponent");
            return d.Finish(Admission(d.Founding, d.Gain, after.Values[leader].G, after.Groups[key].L, d.Delta, d.Minimum));
        }

        /// <summary>Leave original records, sequence and every other political unit untouched.</summary>
        public static BlocScenario Project(BlocInputs x, BlocScenario before, string key, string leader, string applicant)
        {
            var rows = before.Rosters.Where(b => b.Key != key).ToList();
            string[] roster = before.Groups.TryGetValue(key, out var old) ? old.Roster.Members : new[] { leader };
            rows.Add(new BlocRoster(key, leader, roster.Concat(new[] { applicant }).ToArray()));
            return BlocScenarioModel.Evaluate(x, rows.ToArray());
        }

        /// <summary>Each free role ranks all viable options. Minimize worst rank to break cycles.</summary>
        public static BlocDecisionResult Select(BlocInputs x, BlocDecisionResult[] choices)
        {
            var passed = choices.Where(d => d.Accepted).ToArray();
            foreach (var id in x.Clans.Keys)
            {
                int rank = 0;
                foreach (var d in passed.Where(v => v.Applicant == id || v.Founding && v.Leader == id)
                    .OrderByDescending(v => Order(v.Applicant == id ? v.Gain : v.Delta))
                    .ThenByDescending(v => x.Pairs[(id, v.Applicant == id ? v.Leader : v.Applicant)].Relation)
                    .ThenByDescending(v => x.Pairs[(id, v.Applicant == id ? v.Leader : v.Applicant)].Fit)
                    .ThenBy(v => v.Identity, StringComparer.Ordinal))
                {
                    if (id == d.Applicant) d.ApplicantRank = ++rank;
                    else d.LeaderRank = ++rank;
                }
            }
            return passed.OrderBy(d => d.WorstRank).ThenByDescending(d => Order(d.Gain))
                .ThenByDescending(d => Order(d.Delta)).ThenByDescending(d => d.Relation)
                .ThenByDescending(d => d.Compatibility).ThenBy(d => d.Identity, StringComparer.Ordinal).FirstOrDefault();
        }
    }

    internal static class BlocRetentionModel
    {
        /// <summary>Only strictly negative utility erodes membership. Leaders keep their true group role.</summary>
        public static bool Loss(double personal, bool leader, double utility) =>
            personal < -UtilityEpsilon || leader && utility < -UtilityEpsilon;

        /// <summary>Use elapsed campaign weeks and consecutive observed losses.</summary>
        internal static bool ShouldExit(double weeks, int streak) =>
            weeks >= MinimumMembershipWeeks && streak >= UnprofitableWeeksBeforeExit;
    }
}
