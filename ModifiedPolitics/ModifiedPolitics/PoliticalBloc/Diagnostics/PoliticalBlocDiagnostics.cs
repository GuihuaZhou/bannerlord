// Campaign-local change suppression. No game mutations or business retries from diagnostics.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace ModifiedPolitics.PoliticalBloc.Diagnostics
{
    internal sealed class PoliticalBlocDiagnostics
    {
        private readonly Dictionary<string,string> _last = new Dictionary<string,string>();
        private static bool OnScreen(Kingdom k) => k != null && Clan.PlayerClan?.Kingdom == k;

        /// <summary>Invalidate prior campaign observations at launch.</summary>
        internal void Reset() => _last.Clear();

        private bool Changed(string key, string value)
        {
            if (_last.TryGetValue(key, out var prior) && prior == value) return false;
            _last[key] = value;
            return true;
        }

        private static string Reason(string code)
        {
            switch (code)
            {
                case "AdmissionPassed": return new TextObject("{=MP_PB_AdmissionPassed}Admission Passed").ToString();
                case "LeaderClanRelationTooLow": return new TextObject("{=MP_PB_LeaderClanRelationTooLow}Leader Clan Relation Too Low").ToString();
                case "ExistingMemberRelationTooLow": return new TextObject("{=MP_PB_ExistingMemberRelationTooLow}Existing Member Relation Too Low").ToString();
                case "PoliticalCompatibilityTooLow": return new TextObject("{=MP_PB_PoliticalCompatibilityTooLow}Political Compatibility Too Low").ToString();
                case "SevereMemberCompatibilityConflict": return new TextObject("{=MP_PB_SevereMemberCompatibilityConflict}Severe Member Compatibility Conflict").ToString();
                case "TraitUnavailable": return new TextObject("{=MP_PB_TraitUnavailable}Trait Unavailable").ToString();
                case "OfficeUnavailable": return new TextObject("{=MP_PB_OfficeUnavailable}Office Unavailable").ToString();
                case "PoliticalPowerSnapshotUnavailable": return new TextObject("{=MP_PB_PoliticalPowerSnapshotUnavailable}Political Power Snapshot Unavailable").ToString();
                case "NoExpectedBenefit": return new TextObject("{=MP_PB_NoExpectedBenefit}No Expected Benefit").ToString();
                case "LeadershipRiskTooHigh": return new TextObject("{=MP_PB_LeadershipRiskTooHigh}Leadership Risk Too High").ToString();
                case "AdmissionRejected": return new TextObject("{=MP_PB_AdmissionRejected}Admission Rejected").ToString();
                case "BlocLimitReached": return new TextObject("{=MP_PB_BlocLimitReached}Bloc Limit Reached").ToString();
                case "FoundingMemberNotFound": return new TextObject("{=MP_PB_FoundingMemberNotFound}Founding Member Not Found").ToString();
                case "KingdomEliminated": return new TextObject("{=MP_PB_KingdomEliminated}Kingdom Eliminated").ToString();
                case "NoPartner": return new TextObject("{=MP_PB_NoPartner}No Partner").ToString();
                case "ClanEliminated": return new TextObject("{=MP_PB_ClanEliminated}Clan Eliminated").ToString();
                case "DifferentKingdom": return new TextObject("{=MP_PB_DifferentKingdom}Different Kingdom").ToString();
                case "Mercenary": return new TextObject("{=MP_PB_Mercenary}Mercenary").ToString();
                case "PlayerClan": return new TextObject("{=MP_PB_PlayerClan}Player Clan").ToString();
                case "AlreadyMember": return new TextObject("{=MP_PB_AlreadyMember}Already Member").ToString();
                case "ApplicantNotEligible": return new TextObject("{=MP_PB_ApplicantNotEligible}Applicant Not Eligible").ToString();
                case "CounterFoundingInsufficient": return new TextObject("{=MP_PB_CounterFoundingInsufficient}Insufficient counter-founding leverage").ToString();
                case "CounterFounding": return new TextObject("{=MP_PB_CounterFounding}Counter-founding").ToString();
                case "Founding": return new TextObject("{=MP_PB_Founding}Regular founding").ToString();
                case "Join": return new TextObject("{=MP_PB_Join}Joining").ToString();
                case "RejoinCooldown": return new TextObject("{=MP_PB_RejoinCooldown}Rejoin cooldown").ToString();
                default: return code;
            }
        }

        /// <summary>Report structural damage once per change without enumerating the world.</summary>
        internal void Conflicts(int count)
        {
            if (Changed("schema", count.ToString()) && count > 0)
                ModLogger.FileWarn(new TextObject("{=MP_PB_Conflict}[Kingdom Bloc] Isolated {COUNT} conflicting or unresolved bloc keys. Original records retained.").SetTextVariable("COUNT", count).ToString());
        }

        /// <summary>Record completed mutations only.</summary>
        internal void Change(Kingdom k, Clan clan, Clan leader, string action, string reason = "", BlocDecisionResult decision = null)
        {

            var text = action == "BlocCreated" ? new TextObject("{=MP_PB_BlocCreated}[Kingdom Bloc] {LEADER} founded a bloc with {CLAN} in {KINGDOM}.") :
                action == "ClanJoinedBloc" ? new TextObject("{=MP_PB_ClanJoinedBloc}[Kingdom Bloc] {CLAN} joined the bloc led by {LEADER} in {KINGDOM}.") :
                action == "ClanMembershipRemoved" ? new TextObject("{=MP_PB_ClanMembershipRemoved}[Kingdom Bloc] {CLAN} left the bloc led by {LEADER} in {KINGDOM} ({REASON}).") :
                new TextObject("{=MP_PB_BlocDissolved}[Kingdom Bloc] The bloc led by {LEADER} in {KINGDOM} dissolved after {CLAN} became ineligible ({REASON}).");
            string message = text.SetTextVariable("KINGDOM", k.Name).SetTextVariable("LEADER", leader.Name)
                .SetTextVariable("CLAN", clan.Name).SetTextVariable("REASON", Reason(reason)).ToString();
            if (decision != null)
            {
                message += new TextObject("{=MP_PB_Outcome} Members: {COUNT}, relation: {REL}, compatibility: {FIT}, power share: {OLD}% -> {NEW}%, fief: {FIEF}, office: {OFFICE}, counter: {COUNTER}.")
                    .SetTextVariable("COUNT", decision.MemberCount + 1)
                    .SetTextVariable("REL", decision.Relation).SetTextVariable("FIT", decision.Compatibility)
                    .SetTextVariable("OLD", decision.Power.ToString("F2"))
                    .SetTextVariable("NEW", (decision.Power + decision.Applicant).ToString("F2"))
                    .SetTextVariable("FIEF", decision.Fief.ToString("F1")).SetTextVariable("OFFICE", decision.Office.ToString("F1"))
                    .SetTextVariable("COUNTER", decision.Counter.ToString("F1")).ToString();
                message += new TextObject("{=MP_PB_Net} {PATH}, applicant net {NET}, leader net {LEADERNET}, dominant leader {TARGET}.")
                    .SetTextVariable("PATH", Reason(decision.Path)).SetTextVariable("NET", decision.JoinNet.ToString("F1"))
                    .SetTextVariable("LEADERNET", decision.LeaderNet.ToString("F1")).SetTextVariable("TARGET", decision.Dominant ?? "-").ToString();
            }
            if (OnScreen(k)) ModLogger.Info(message);
            else ModLogger.FileInfo(message);
        }

        /// <summary>Report first observation and changed results only. Week and passive score drift do not affect deduplication.</summary>
        internal void Summary(Kingdom k, int week, int founders, int free, string[] groups, IEnumerable<string> results)
        {
            string roster = groups.Length == 0 ? "-" : string.Join(" | ", groups);
            string counts = string.Join(", ", results.GroupBy(x => x).OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => Reason(g.Key) + "=" + g.Count()));
            if (!Changed("summary:" + k.StringId, $"{founders}/{free}/{roster}/{counts}")) return;
            ModLogger.FileInfo(new TextObject("{=MP_PB_Summary}[Kingdom Bloc] Week {WEEK}, {KINGDOM}: eligible founders at start {FOUNDERS}, remaining independent AI clans {FREE}, active blocs {COUNT} (leader first): {ROSTER}. Candidate results: {RESULTS}.")
                .SetTextVariable("WEEK", week).SetTextVariable("KINGDOM", k.Name)
                .SetTextVariable("FOUNDERS", founders).SetTextVariable("FREE", free).SetTextVariable("COUNT", groups.Length)
                .SetTextVariable("ROSTER", roster).SetTextVariable("RESULTS", counts.Length == 0 ? "-" : counts).ToString());
        }

        /// <summary>Report creation failures only on transitions.</summary>
        internal void Skip(Kingdom k, Clan leader, string reason)
        {
            if (!Changed("skip:" + k.StringId + "/" + leader.StringId, reason)) return;
            ModLogger.FileInfo(new TextObject("{=MP_PB_Skip}[Kingdom Bloc] {KINGDOM} / {LEADER} did not found a bloc ({REASON}).")
                .SetTextVariable("KINGDOM", k.Name).SetTextVariable("LEADER", leader.Name).SetTextVariable("REASON", Reason(reason)).ToString());
        }

        /// <summary>Ignore passive share drift until a gate, conflict or benefit changes.</summary>
        internal void Decision(Kingdom k, Clan clan, Clan leader, int count, BlocDecisionResult d, Clan conflict)
        {
            if (!Changed(d.Path + "/" + k.StringId + "/" + clan.StringId + "/" + leader.StringId,
                $"{count}/{d.Reason}/{d.BenefitReason}/{d.Conflict}/{d.Dominant}")) return;
            string detail = $"members={count} stage={d.Stage} result={d.Status} reason={d.Reason} benefit={d.BenefitReason} " +
                $"relation={d.Relation} worstMember={d.WorstMember} conflict={conflict?.Name} pairRelation={d.PairRelation} " +
                $"compatibility={d.Compatibility} raw={d.Raw} different={d.Different} applicantShare={d.Applicant:F2} " +
                $"leaderShare={d.Leader:F2} blocShare={d.Power:F2} projected={d.Power+d.Applicant:F2} " +
                $"fief={d.Fief:F2} office={d.Office:F2} counter={d.Counter:F2} demand={d.ApplicantDemand}/{d.MemberDemand} " + Evidence(d);
            string message = new TextObject("{=MP_PB_Decision}[Kingdom Bloc] {KINGDOM} / {CLAN} considering {LEADER} | {DETAIL}")
                .SetTextVariable("KINGDOM", k.Name).SetTextVariable("CLAN", clan.Name).SetTextVariable("LEADER", leader.Name)
                .SetTextVariable("DETAIL", detail).ToString();
            if (d.Status == "Unavailable") ModLogger.FileWarn(message);
            else ModLogger.FileDebug(message);
        }

        private static string Evidence(BlocDecisionResult d) =>
            $"path={d.Path} scored={d.Scored} soloFief={d.IndependentFief:F2} soloOffice={d.IndependentOffice:F2} " +
            $"fiefNet={d.FiefNet:F2} officeNet={d.OfficeNet:F2} joinNet={d.JoinNet:F2} dominant={d.Dominant} " +
            $"opposition={d.Opposition:F2} pressure={d.Pressure:F2} viability={d.Viability:F2} counter={d.Counter:F2} " +
            $"leaderScored={d.LeaderScored} marginal={d.Marginal:F2} counterGain={d.AlignmentGain:F2} stability={d.Stability:F2} " +
            $"fiefCost={d.FiefCost:F2} officeCost={d.OfficeCost:F2} conflict={d.ConflictCost:F2} risk={d.RiskCost:F2} leaderNet={d.LeaderNet:F2}";

        /// <summary>Record only changes to eligibility, including the first blocked week.</summary>
        internal void Cooldown(Kingdom k, Clan c, int remaining)
        {
            if (!Changed("cool:" + c.StringId, remaining > 0 ? k.StringId : "-") || remaining == 0) return;
            ModLogger.FileDebug(new TextObject("{=MP_PB_Cooldown}[Kingdom Bloc] {KINGDOM} / {CLAN} cannot found or join for {WEEKS} more weeks.")
                .SetTextVariable("KINGDOM", k.Name).SetTextVariable("CLAN", c.Name).SetTextVariable("WEEKS", remaining).ToString());
        }

        /// <summary>Voluntary departures are recorded only after membership and cooldown have both changed.</summary>
        internal void Retention(Kingdom k, Clan c, Clan leader, BlocDecisionResult d, double day, int streak,
            bool left, bool dissolved, int until)
        {
            if (Changed($"stay:{k.StringId}/{c.StringId}/{leader.StringId}", $"{day}/{d.Scored}/{streak}/{left}"))
            {
                var message = new TextObject("{=MP_PB_Retention}[Kingdom Bloc] {KINGDOM} / {CLAN} under {LEADER}, joined day {DAY}, consecutive losses {STREAK}. {DETAIL}")
                    .SetTextVariable("KINGDOM", k.Name).SetTextVariable("CLAN", c.Name).SetTextVariable("LEADER", leader.Name)
                    .SetTextVariable("DAY", day.ToString("F1")).SetTextVariable("STREAK", streak)
                    .SetTextVariable("DETAIL", $"fief={d.Fief:F2} office={d.Office:F2} reason={d.Reason} " + Evidence(d)).ToString();
                if (d.Scored) ModLogger.FileDebug(message);
                else ModLogger.FileWarn(message);
            }
            if (left) ModLogger.FileInfo(new TextObject("{=MP_PB_Exit}[Kingdom Bloc] {KINGDOM} / {CLAN} left the bloc of {LEADER} after sustained losses. Eligible again in week {UNTIL}. {STATE}")
                .SetTextVariable("KINGDOM", k.Name).SetTextVariable("CLAN", c.Name).SetTextVariable("LEADER", leader.Name)
                .SetTextVariable("UNTIL", until).SetTextVariable("STATE", dissolved ? new TextObject("{=MP_PB_Dissolved}Bloc dissolved.").ToString() : "").ToString());
        }

        /// <summary>Report failures worldwide once per distinct error transition.</summary>
        internal void Failure(Kingdom k, Exception ex, bool snapshot = false)
        {
            if (!Changed("error:" + k?.StringId + snapshot, ex.Message)) return;
            var text = snapshot ? new TextObject("{=MP_PB_Snapshot}[Kingdom Bloc] Political power unavailable in {KINGDOM}. {DETAIL}") : new TextObject("{=MP_PB_Failure}[Kingdom Bloc] Bloc processing failed in {KINGDOM}. {DETAIL}");
            string message = text.SetTextVariable("KINGDOM", k?.Name?.ToString() ?? "Campaign")
                .SetTextVariable("DETAIL", ex.ToString()).ToString();
            if (snapshot) ModLogger.FileWarn(message);
            else ModLogger.FileError(message);
        }
    }
}
