// Read-only campaign-scoped diagnostics. Only PoliticalBlocService owns membership and save writes.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Models;
using ModifiedPolitics.PoliticalBloc.Services;
using ModifiedPolitics.PoliticalBloc.Coordinators;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;
using static ModifiedPolitics.PoliticalBloc.Models.PoliticalBlocRules;

namespace ModifiedPolitics.PoliticalBloc.Diagnostics
{
    internal sealed class PoliticalBlocDiagnostics
    {
        private readonly Dictionary<string, string> _last = new Dictionary<string, string>();
        private string _scope;

        /// <summary>Clear campaign observations without changing business state.</summary>
        internal void Reset() { _last.Clear(); _scope = null; }

        private bool Changed(string key, string value)
        {
            if (_last.TryGetValue(key, out var prior) && prior == value) return false;
            _last[key] = value;
            return true;
        }

        /// <summary>Null kingdoms never match. This filter never governs AI execution.</summary>
        internal static bool ShouldLog(string kingdom, string playerKingdom) =>
            !string.IsNullOrEmpty(kingdom) && !string.IsNullOrEmpty(playerKingdom) && kingdom == playerKingdom;

        private bool Allowed(string kingdom)
        {
            string current = Clan.PlayerClan?.Kingdom?.StringId;
            if (_scope != current) { _last.Clear(); _scope = current; }
            return ShouldLog(kingdom, current);
        }

        // Logging or localization failures cannot interrupt or repeat a business write.
        private static void Observe(Action write)
        {
            try { write(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        }

        private static string T(string key, params object[] values)
        {
            TextObject text;
            switch (key)
            {
                case "Entry": text = new TextObject("{=MP_PBL_Entry}[Kingdom Bloc] {TEXT}"); break;
                case "InputContext": text = new TextObject("{=MP_PBL_InputContext}{REASON} Related input {CONTEXT}."); break;
                case "RosterChanged": text = new TextObject("{=MP_PBL_RosterChanged}kingdom clan roster changed"); break;
                case "Configuration": text = new TextObject("{=MP_PBL_Configuration}office configuration"); break;
                case "Ruler": text = new TextObject("{=MP_PBL_Ruler}ruling clan"); break;
                case "Counts": text = new TextObject("{=MP_PBL_Counts}office candidate counts"); break;
                case "Total": text = new TextObject("{=MP_PBL_Total}total political power"); break;
                case "Inputs": text = new TextObject("{=MP_PBL_Inputs}kingdom inputs"); break;
                case "Roster": text = new TextObject("{=MP_PBL_Roster}bloc membership roster"); break;
                case "ClanInput": text = new TextObject("{=MP_PBL_ClanInput}clan political power"); break;
                case "Unknown": text = new TextObject("{=MP_PBL_Unknown}unknown object"); break;
                case "UnknownReason": text = new TextObject("{=MP_PBL_UnknownReason}Unrecognized diagnostic reason {CODE}."); break;
                case "Join": text = new TextObject("{=MP_PBL_Join}{KINGDOM} clan {CLAN} applies to join the bloc led by {LEADER}."); break;
                case "Founding": text = new TextObject("{=MP_PBL_Founding}{KINGDOM} clans {LEADER} and {CLAN} consider founding a bloc."); break;
                case "CounterFounding": text = new TextObject("{=MP_PBL_CounterFounding}{KINGDOM} clans {LEADER} and {CLAN} consider founding a counterbalancing bloc."); break;
                case "Rejected": text = new TextObject("{=MP_PBL_Rejected}Evaluation rejected. {DETAIL}"); break;
                case "Selected": text = new TextObject("{=MP_PBL_Selected}Evaluation passed and selected. {DETAIL}"); break;
                case "Passed": text = new TextObject("{=MP_PBL_Passed}Evaluation passed but another candidate was selected. Applicant rank {ARANK}, leader rank {LRANK}. {DETAIL}"); break;
                case "RecheckPassed": text = new TextObject("{=MP_PBL_RecheckPassed}Final check passed. {DETAIL}"); break;
                case "ExecutionRejected": text = new TextObject("{=MP_PBL_ExecutionRejected}Execution did not complete. {DETAIL}"); break;
                case "Benefits": text = new TextObject("{=MP_PBL_Benefits}Applicant gain {GAIN}, required {THRESHOLD}, leader personal net {PERSONAL}, leader utility {UTILITY}, utility change {DELTA}, incumbent minimum {MINIMUM}, clan {MEMBER}."); break;
                case "Gain": text = new TextObject("{=MP_PBL_Gain}Applicant gain {GAIN}, below the required {THRESHOLD}."); break;
                case "Personal": text = new TextObject("{=MP_PBL_Personal}Leader {LEADER} personal net {VALUE}, must not be negative."); break;
                case "FounderUtility": text = new TextObject("{=MP_PBL_FounderUtility}Founder utility {VALUE}, required {THRESHOLD}."); break;
                case "UtilityLoss": text = new TextObject("{=MP_PBL_UtilityLoss}Leader utility {VALUE}, must not be negative."); break;
                case "UtilityDecreased": text = new TextObject("{=MP_PBL_UtilityDecreased}Leader utility changed from {BEFORE} to {AFTER}, change {DELTA}, must not decrease."); break;
                case "IncumbentLoss": text = new TextObject("{=MP_PBL_IncumbentLoss}Existing member {MEMBER} personal net {VALUE}, must not be negative."); break;
                case "Relation": text = new TextObject("{=MP_PBL_Relation}Relation from {FROM} to {TO} is {VALUE}, must exceed {THRESHOLD}."); break;
                case "Compatibility": text = new TextObject("{=MP_PBL_Compatibility}Political compatibility from {FROM} to {TO} is {VALUE}, required {THRESHOLD}."); break;
                case "Risk": text = new TextObject("{=MP_PBL_Risk}Applicant to leader power ratio {RATIO}, risk threshold {THRESHOLD}, relation {RELATION}, trusted relation required {TRUSTED}."); break;
                case "PairPower": text = new TextObject("{=MP_PBL_PairPower}Combined political power {VALUE} percentage points, required {THRESHOLD}."); break;
                case "Pressure": text = new TextObject("{=MP_PBL_Pressure}Current dominant leader {TARGET}, pressure {VALUE}, required {THRESHOLD}."); break;
                case "NoSharedOpponent": text = new TextObject("{=MP_PBL_NoSharedOpponent}No shared effective opponent, applicant counter benefit {APPLICANT}, leader counter benefit {LEADER}, dominant leader {TARGET}."); break;
                case "DominantChanged": text = new TextObject("{=MP_PBL_DominantChanged}Projected dominant leader changed from {BEFORE} to {AFTER}, common counterbalancing condition no longer holds."); break;
                case "NoCooperation": text = new TextObject("{=MP_PBL_NoCooperation}Cooperation coefficient {VALUE}, must be positive."); break;
                case "ZeroPower": text = new TextObject("{=MP_PBL_ZeroPower}Both founding clans have zero political power."); break;
                case "Cooldown": text = new TextObject("{=MP_PBL_Cooldown}{CLAN} remains in rejoin cooldown for {DAYS} days."); break;
                case "FounderIneligible": text = new TextObject("{=MP_PBL_FounderIneligible}Leader {LEADER} no longer meets founding eligibility, tier {TIER}, required {TIERLIMIT}, influence {INFLUENCE}, must exceed {INFLUENCELIMIT}, holdings {HOLDINGS}, at least one required."); break;
                case "Created": text = new TextObject("{=MP_PBL_Created}{KINGDOM} clan {LEADER} founded a bloc with {CLAN}, members {COUNT}, applicant gain {GAIN}, leader utility {UTILITY}."); break;
                case "CounterCreated": text = new TextObject("{=MP_PBL_CounterCreated}{KINGDOM} clan {LEADER} founded a counterbalancing bloc with {CLAN}, members {COUNT}, applicant gain {GAIN}, leader utility {UTILITY}."); break;
                case "Joined": text = new TextObject("{=MP_PBL_Joined}{KINGDOM} clan {CLAN} joined the bloc led by {LEADER}, members changed from {BEFORE} to {AFTER}."); break;
                case "LeaderRetained": text = new TextObject("{=MP_PBL_LeaderRetained}{KINGDOM} clan {CLAN} continues leading the bloc, personal net {PERSONAL}, leader utility {UTILITY}. {DETAIL}"); break;
                case "MemberRetained": text = new TextObject("{=MP_PBL_MemberRetained}{KINGDOM} clan {CLAN} remains in the bloc led by {LEADER}, personal net {PERSONAL}. {DETAIL}"); break;
                case "Loss": text = new TextObject("{=MP_PBL_Loss}Consecutive loss observations changed from {BEFORE} to {AFTER}, required {LIMIT}, membership {AGE} days, minimum {MINIMUM} days."); break;
                case "Recovered": text = new TextObject("{=MP_PBL_Recovered}Consecutive loss observations cleared from {BEFORE}."); break;
                case "Stable": text = new TextObject("{=MP_PBL_Stable}No consecutive losses."); break;
                case "Exit": text = new TextObject("{=MP_PBL_Exit}{KINGDOM} clan {CLAN} left the bloc led by {LEADER}, personal net {PERSONAL}, leader utility {UTILITY}, consecutive losses {STREAK}, membership {AGE} days, rejoin cooldown {DAYS} days."); break;
                case "Dissolved": text = new TextObject("{=MP_PBL_Dissolved}{KINGDOM} bloc led by {LEADER} dissolved, released {COUNT} other clans without an exit cooldown."); break;
                case "Removed": text = new TextObject("{=MP_PBL_Removed}{KINGDOM} clan {CLAN} left the bloc led by {LEADER}. {DETAIL}"); break;
                case "InvalidDissolved": text = new TextObject("{=MP_PBL_InvalidDissolved}{KINGDOM} bloc led by {LEADER} dissolved after {CLAN} became ineligible. {DETAIL}"); break;
                case "Loaded": text = new TextObject("{=MP_PBL_Loaded}{KINGDOM} bloc data loaded, active blocs {COUNT}, members {MEMBERS}, clans in cooldown {COOLING}."); break;
                case "Conflicts": text = new TextObject("{=MP_PBL_Conflicts}{KINGDOM} has {COUNT} isolated or unresolved bloc records, original records retained."); break;
                case "Incomplete": text = new TextObject("{=MP_PBL_Incomplete}{KINGDOM} bloc processing stopped because inputs are incomplete. {DETAIL} Completed creations {CREATED}, joins {JOINED}, exits {EXITED}, dissolutions {DISSOLVED}."); break;
                case "Mismatch": text = new TextObject("{=MP_PBL_Mismatch}{KINGDOM} clan {CLAN} under {LEADER} had a review mismatch, expected exit {EXPECTED}, actual exit {ACTUAL}, expected loss count {NEXT}, actual count {STREAK}. {DETAIL} Further reviews of this bloc stopped."); break;
                case "Failure": text = new TextObject("{=MP_PBL_Failure}{KINGDOM} bloc processing failed during {STAGE}, exception {TYPE}, message {MESSAGE}, call chain {STACK}."); break;
                case "CaptureStage": text = new TextObject("{=MP_PBL_CaptureStage}input capture"); break;
                case "ProcessStage": text = new TextObject("{=MP_PBL_ProcessStage}membership processing"); break;
                case "Yes": text = new TextObject("{=MP_PBL_Yes}yes"); break;
                case "No": text = new TextObject("{=MP_PBL_No}no"); break;
                case "None": text = new TextObject("{=MP_PBL_None}none"); break;
                case "ReasonKingdomEliminated": text = new TextObject("{=MP_PBL_ReasonKingdomEliminated}The kingdom was eliminated."); break;
                case "ReasonNoPartner": text = new TextObject("{=MP_PBL_ReasonNoPartner}The bloc has too few partners."); break;
                case "ReasonClanEliminated": text = new TextObject("{=MP_PBL_ReasonClanEliminated}The clan was eliminated."); break;
                case "ReasonDifferentKingdom": text = new TextObject("{=MP_PBL_ReasonDifferentKingdom}The clan no longer belongs to the same kingdom."); break;
                case "ReasonMercenary": text = new TextObject("{=MP_PBL_ReasonMercenary}The clan is serving as mercenaries."); break;
                case "ReasonPlayerClan": text = new TextObject("{=MP_PBL_ReasonPlayerClan}The player clan does not participate in autonomous bloc actions."); break;
                case "ReasonAlreadyMember": text = new TextObject("{=MP_PBL_ReasonAlreadyMember}A participating clan is already reserved by a bloc."); break;
                case "ReasonApplicantNotEligible": text = new TextObject("{=MP_PBL_ReasonApplicantNotEligible}A participating clan no longer meets eligibility."); break;
                case "ReasonBlocInactive": text = new TextObject("{=MP_PBL_ReasonBlocInactive}The target bloc is no longer active."); break;
                case "ReasonBlocLimitReached": text = new TextObject("{=MP_PBL_ReasonBlocLimitReached}The kingdom has reached its bloc limit."); break;
                case "ReasonRecheckRejected": text = new TextObject("{=MP_PBL_ReasonRecheckRejected}Live eligibility or roster changed during the final check."); break;
                case "ReasonInvalidFoundingPair": text = new TextObject("{=MP_PBL_ReasonInvalidFoundingPair}The founding pair is invalid."); break;
                case "ReasonTraitUnavailable": text = new TextObject("{=MP_PBL_ReasonTraitUnavailable}Clan leader personality inputs are unavailable."); break;
                case "ReasonOfficeUnavailable": text = new TextObject("{=MP_PBL_ReasonOfficeUnavailable}Office inputs are unavailable."); break;
                case "ReasonPairDataUnavailable": text = new TextObject("{=MP_PBL_ReasonPairDataUnavailable}Pair relation or compatibility inputs are unavailable."); break;
                case "ReasonPoliticalPowerSnapshotUnavailable": text = new TextObject("{=MP_PBL_ReasonPoliticalPowerSnapshotUnavailable}Political power inputs are invalid or changed."); break;
                case "ReasonPoliticalPartitionUnavailable": text = new TextObject("{=MP_PBL_ReasonPoliticalPartitionUnavailable}Bloc membership inputs are incomplete or conflicting."); break;
                case "ReasonInvalidMembership": text = new TextObject("{=MP_PBL_ReasonInvalidMembership}Membership or joining time is invalid."); break;
                case "ReasonAlreadyReviewed": text = new TextObject("{=MP_PBL_ReasonAlreadyReviewed}The membership has already been reviewed."); break;
                case "ReasonAdmissionPassed": text = new TextObject("{=MP_PBL_ReasonAdmissionPassed}Final eligibility check passed."); break;
                default: throw new ArgumentOutOfRangeException(nameof(key));
            }
            for (int i = 0; i < values.Length; i += 2)
                text.SetTextVariable((string)values[i], Convert.ToString(values[i + 1], CultureInfo.InvariantCulture));
            return text.ToString();
        }

        /// <summary>Show three decimals normally. Preserve small nonzero values near decision boundaries.</summary>
        private static string N(double value, double? boundary = null) => value.ToString(
            Math.Abs(value) > UtilityEpsilon && Math.Abs(value) < .0005 ||
            boundary.HasValue && Math.Abs(value - boundary.Value) > UtilityEpsilon && Math.Abs(value - boundary.Value) < .0005
                ? "0.000#########" : "F3",
            CultureInfo.InvariantCulture);

        /// <summary>Dynamic names and exception text follow the same punctuation contract as localized templates.</summary>
        private static string Clean(string text)
        {
            var result = new StringBuilder();
            string input = text ?? "";
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                bool numeric = (c == '.' || c == '-') && i + 1 < input.Length && char.IsDigit(input[i + 1])
                    && (c == '-' || i > 0 && char.IsDigit(input[i - 1]));
                if (char.IsLetterOrDigit(c) || numeric || c == ' ') result.Append(c);
                else if (c == '\u3002' || c == '\uFF0C') result.Append(c);
                else if (c == '\u00B7' || c == '_') continue;
                else if (result.Length > 0 && result[result.Length - 1] != '\uFF0C') result.Append('\uFF0C');
            }
            return result.ToString().Trim(' ', '\uFF0C');
        }

        private static string Message(string text) => T("Entry", "TEXT", Clean(text));
        private static string Name(BlocInputs x, string id) =>
            id != null && x.Clans.TryGetValue(id, out var c) ? c.Name : T("Unknown");

        /// <summary>Replace whole internal identities before punctuation is normalized. Unresolved identities never become labels.</summary>
        private static string DisplayNames(string text, IDictionary<string, string> names)
        {
            string result = text ?? "";
            foreach (var entry in names.Where(n => !string.IsNullOrEmpty(n.Key)).OrderByDescending(n => n.Key.Length))
                result = Regex.Replace(result, @"(?<![\p{L}\p{N}_])" + Regex.Escape(entry.Key) + @"(?![\p{L}\p{N}_])",
                    match => string.IsNullOrEmpty(entry.Value) ? T("Unknown") : entry.Value);
            return Regex.Replace(result,
                @"(?<![\p{L}\p{N}_])(?:(?:clan_|mp_branch_|lord_|kingdom_|settlement_|town_|castle_|village_|party_)[\w]+|player_faction|(?:bloc|proposed):[^\s,;()]+)",
                match => T("Unknown"));
        }

        private static string Reason(string reason)
        {
            string code = reason?.Split(':')[0] ?? "";
            switch (code)
            {
                case "KingdomEliminated": return T("ReasonKingdomEliminated");
                case "NoPartner": return T("ReasonNoPartner");
                case "ClanEliminated": return T("ReasonClanEliminated");
                case "DifferentKingdom": return T("ReasonDifferentKingdom");
                case "Mercenary": return T("ReasonMercenary");
                case "PlayerClan": return T("ReasonPlayerClan");
                case "AlreadyMember": return T("ReasonAlreadyMember");
                case "ApplicantNotEligible": return T("ReasonApplicantNotEligible");
                case "BlocInactive": return T("ReasonBlocInactive");
                case "BlocLimitReached": return T("ReasonBlocLimitReached");
                case "RecheckRejected": return T("ReasonRecheckRejected");
                case "InvalidFoundingPair": return T("ReasonInvalidFoundingPair");
                case "TraitUnavailable": return T("ReasonTraitUnavailable");
                case "OfficeUnavailable": return T("ReasonOfficeUnavailable");
                case "PairDataUnavailable": return T("ReasonPairDataUnavailable");
                case "PoliticalPowerSnapshotUnavailable": return T("ReasonPoliticalPowerSnapshotUnavailable");
                case "PoliticalPartitionUnavailable": return T("ReasonPoliticalPartitionUnavailable");
                case "InvalidMembership": return T("ReasonInvalidMembership");
                case "AlreadyReviewed": return T("ReasonAlreadyReviewed");
                case "AdmissionPassed": return T("ReasonAdmissionPassed");
                default: return T("UnknownReason", "CODE", code.Length == 0 ? T("None") : code);
            }
        }

        private static string Proposal(BlocInputs x, BlocDecisionResult d) =>
            T(d.Path, "KINGDOM", x.Name, "CLAN", Name(x, d.Applicant), "LEADER", Name(x, d.Leader));

        /// <summary>Resolve validation context into names while keeping exception type names available for diagnosis.</summary>
        private static string InputEvidence(BlocInputs x, string code)
        {
            int separator = code?.IndexOf(':') ?? -1;
            if (separator < 0) return Reason(code);
            var parts = code.Substring(separator + 1).Split('/').Select(part =>
            {
                if (x.Clans.TryGetValue(part, out var clan)) return clan.Name;
                switch (part)
                {
                    case "rosterChanged": return T("RosterChanged");
                    case "configuration": return T("Configuration");
                    case "ruler": return T("Ruler");
                    case "counts": return T("Counts");
                    case "total": return T("Total");
                    case "inputs": return T("Inputs");
                    case "roster": return T("Roster");
                    case "clan": return T("ClanInput");
                    default:
                        // Native exception type names are useful evidence. Unknown input tokens may be unresolved IDs.
                        return part.EndsWith("Exception", StringComparison.Ordinal) ? part :
                            part.Any(c => c >= '\u4e00' && c <= '\u9fff') && !part.Contains("_") ? part : T("Unknown");
                }
            });
            return T("InputContext", "REASON", Reason(code), "CONTEXT", string.Join("\uFF0C", parts));
        }

        /// <summary>Describe the gate that actually ran. Never substitute zero for an unobserved score.</summary>
        private static string Evidence(BlocInputs x, BlocDecisionResult d)
        {
            var a = x.Clans[d.Applicant];
            var l = x.Clans[d.Leader];
            switch (d.Reason)
            {
                case "AdmissionPassed":
                    return T("Benefits", "GAIN", N(d.Gain), "THRESHOLD", N(JoinUtilityThreshold),
                        "PERSONAL", N(d.After.Values[l.Id].G), "UTILITY", N(d.After.Groups[d.Key].L),
                        "DELTA", N(d.Delta), "MINIMUM", N(d.Minimum), "MEMBER", Name(x, d.MinimumId));
                case "NoExpectedBenefit":
                    return d.Detail == "ZeroPower" ? T("ZeroPower") : T("Gain", "GAIN", N(d.Gain, JoinUtilityThreshold), "THRESHOLD", N(JoinUtilityThreshold));
                case "FounderLeaderPersonalLoss":
                case "LeaderPersonalLoss":
                    return T("Personal", "LEADER", l.Name, "VALUE", N(d.After.Values[l.Id].G));
                case "FounderLeaderUtilityInsufficient":
                    return T("FounderUtility", "VALUE", N(d.After.Groups[d.Key].L, FounderLeaderUtilityThreshold), "THRESHOLD", N(FounderLeaderUtilityThreshold));
                case "LeaderUtilityLoss":
                    return T("UtilityLoss", "VALUE", N(d.After.Groups[d.Key].L));
                case "LeaderUtilityDecreased":
                    return T("UtilityDecreased", "BEFORE", N(d.Before.Groups[d.Key].L),
                        "AFTER", N(d.After.Groups[d.Key].L), "DELTA", N(d.Delta));
                case "IncumbentUtilityLoss":
                    return T("IncumbentLoss", "MEMBER", Name(x, d.MinimumId), "VALUE", N(d.Minimum));
                case "LeaderClanRelationTooLow":
                case "ExistingMemberRelationTooLow":
                case "PoliticalCompatibilityTooLow":
                case "SevereMemberCompatibilityConflict":
                    bool reverse = d.Detail == "Reverse";
                    string from = reverse ? l.Id : a.Id;
                    string to = reverse ? a.Id : d.Conflict ?? l.Id;
                    var pair = x.Pairs[(from, to)];
                    bool relation = d.Stage == "Relation";
                    bool leader = reverse || to == l.Id;
                    return T(relation ? "Relation" : "Compatibility", "FROM", Name(x, from), "TO", Name(x, to),
                        "VALUE", relation ? pair.Relation : pair.Fit,
                        "THRESHOLD", relation ? (leader ? LeaderFloor : MemberFloor) : (leader ? LeaderCompatibility : MemberCompatibility));
                case "LeadershipRiskTooHigh":
                    return T("Risk", "RATIO", d.RiskRatio.HasValue ? N(d.RiskRatio.Value, Risk) : T("Unknown"),
                        "THRESHOLD", N(Risk), "RELATION", d.Relation, "TRUSTED", Trusted);
                case "CounterFoundingInsufficient":
                    switch (d.Detail)
                    {
                        case "PairPower": return T("PairPower", "VALUE", N(a.SharePct + l.SharePct, MinimumPairPower), "THRESHOLD", N(MinimumPairPower));
                        case "Pressure": return T("Pressure", "TARGET", Name(x, d.Before.First?.Head),
                            "VALUE", N(d.Before.Pressure, MinimumPressure), "THRESHOLD", N(MinimumPressure));
                        case "NoSharedOpponent": return T("NoSharedOpponent", "APPLICANT", N(d.After.Values[a.Id].Counter),
                            "LEADER", N(d.After.Values[l.Id].Counter), "TARGET", Name(x, d.Before.First?.Head));
                        case "DominantChanged": return T("DominantChanged", "BEFORE", Name(x, d.Before.First?.Head), "AFTER", Name(x, d.After.First?.Head));
                        case "NoCooperation": return T("NoCooperation", "VALUE", N(x.Cooperation(a.Id, l.Id)));
                    }
                    return T("UnknownReason", "CODE", d.Detail);
                case "RejoinCooldown":
                    var c = a.Cooldown > 0 ? a : l;
                    return T("Cooldown", "CLAN", c.Name, "DAYS", c.Cooldown * CampaignTime.DaysInWeek);
                case "FounderIneligible":
                    return T("FounderIneligible", "LEADER", l.Name, "TIER", l.Tier, "TIERLIMIT", Tier,
                        "INFLUENCE", N(l.Influence), "INFLUENCELIMIT", Influence, "HOLDINGS", l.Holdings);
                default: return InputEvidence(x, d.Detail ?? d.Reason);
            }
        }

        /// <summary>Suppress unchanged outcomes while retaining explicit final approval evidence.</summary>
        internal void Decision(BlocInputs x, BlocDecisionResult d, int round, bool selected, bool fresh) => Observe(() =>
        {
            if (!Allowed(x.Kingdom)) return;
            string signature = string.Join("/", d.Reason, d.Detail, d.Conflict, selected, d.ApplicantRank, d.LeaderRank);
            if (!fresh && !Changed("decision/" + d.Identity, signature)) return;
            string status = fresh ? (d.Accepted ? "RecheckPassed" : "ExecutionRejected") :
                !d.Accepted ? "Rejected" : selected ? "Selected" : "Passed";
            string body = Proposal(x, d) + T(status, "DETAIL", Evidence(x, d), "ARANK", d.ApplicantRank, "LRANK", d.LeaderRank);
            if (fresh && !d.Accepted) ModLogger.FileWarn(Message(body));
            else ModLogger.FileDebug(Message(body));
        });

        /// <summary>Cover service rejection before fresh scores exist, without misreporting a successful approval.</summary>
        internal void Rejected(BlocInputs x, BlocDecisionResult offer, string reason) => Observe(() =>
        {
            if (!Allowed(x.Kingdom)) return;
            string detail = InputEvidence(x, reason);
            if (reason == "RejoinCooldown" && x.Clans.TryGetValue(offer.Applicant, out var a))
                detail = T("Cooldown", "CLAN", a.Name, "DAYS", a.Cooldown * CampaignTime.DaysInWeek);
            ModLogger.FileWarn(Message(Proposal(x, offer) + T("ExecutionRejected", "DETAIL", detail)));
        });

        /// <summary>Only confirmed ledger writes produce lifecycle messages.</summary>
        internal void Committed(BlocInputs x, BlocDecisionResult d, BlocScenario current) => Observe(() =>
        {
            if (!Allowed(x.Kingdom)) return;
            var group = current.Groups.Values.Single(g => g.Roster.Leader == d.Leader);
            int count = group.Roster.Members.Length;
            string text = d.Founding ? T(d.Path == "CounterFounding" ? "CounterCreated" : "Created",
                "KINGDOM", x.Name, "CLAN", Name(x, d.Applicant), "LEADER", Name(x, d.Leader),
                "COUNT", count, "GAIN", N(d.Gain), "UTILITY", N(group.L)) :
                T("Joined", "KINGDOM", x.Name, "CLAN", Name(x, d.Applicant), "LEADER", Name(x, d.Leader),
                    "BEFORE", count - 1, "AFTER", count);
            ModLogger.Info(Message(text));
        });

        /// <summary>Observed loss counts and elapsed days do not imply an uninterrupted measured loss duration.</summary>
        internal void Retention(BlocInputs x, BlocUtility group, ClanUtility value, ReviewPreview p,
            bool left, bool dissolved, int released) => Observe(() =>
        {
            if (!Allowed(x.Kingdom)) return;
            string leader = Name(x, group.Roster.Leader);
            if (left)
            {
                ModLogger.Info(Message(T("Exit", "KINGDOM", x.Name, "CLAN", Name(x, p.Id), "LEADER", leader,
                    "PERSONAL", N(value.G), "UTILITY", N(group.L), "STREAK", p.Next,
                    "AGE", N(p.Age * CampaignTime.DaysInWeek), "DAYS", RejoinCooldownWeeks * CampaignTime.DaysInWeek)));
                if (dissolved) ModLogger.Info(Message(T("Dissolved", "KINGDOM", x.Name, "LEADER", leader, "COUNT", released)));
                return;
            }
            if (!Changed("review/" + group.Roster.Key + "/" + p.Id, string.Join("/", p.Loss, p.Previous, p.Next))) return;
            string detail = p.Loss ? T("Loss", "BEFORE", p.Previous, "AFTER", p.Next, "LIMIT", UnprofitableWeeksBeforeExit,
                "AGE", N(p.Age * CampaignTime.DaysInWeek), "MINIMUM", MinimumMembershipWeeks * CampaignTime.DaysInWeek) :
                p.Previous > 0 ? T("Recovered", "BEFORE", p.Previous) : T("Stable");
            ModLogger.FileDebug(Message(T(group.Roster.Leader == p.Id ? "LeaderRetained" : "MemberRetained",
                "KINGDOM", x.Name, "CLAN", Name(x, p.Id), "LEADER", leader,
                "PERSONAL", N(value.G), "UTILITY", N(group.L), "DETAIL", detail)));
        });

        /// <summary>Keep both predicted and observed review results without retrying the write.</summary>
        internal void Mismatch(BlocInputs x, string leader, ReviewPreview p, bool actual, int streak, string reason) => Observe(() =>
        {
            if (!Allowed(x.Kingdom)) return;
            ModLogger.FileError(Message(T("Mismatch", "KINGDOM", x.Name, "CLAN", Name(x, p.Id), "LEADER", Name(x, leader),
                "EXPECTED", T(p.ShouldExit ? "Yes" : "No"), "ACTUAL", T(actual ? "Yes" : "No"),
                "NEXT", p.Next, "STREAK", streak, "DETAIL", reason == null ? T("None") : Reason(reason))));
        });

        /// <summary>Report incomplete processing only. No successful periodic report is emitted.</summary>
        internal void Incomplete(BlocInputs x, BlocWeekReport report) => Observe(() =>
        {
            if (!Allowed(x.Kingdom)) return;
            if (report.End.Error == null) { _last.Remove("incomplete"); return; }
            if (!Changed("incomplete", report.End.Error)) return;
            ModLogger.FileWarn(Message(T("Incomplete", "KINGDOM", x.Name, "DETAIL", InputEvidence(x, report.End.Error),
                "CREATED", report.Created, "JOINED", report.Joined, "EXITED", report.Exited, "DISSOLVED", report.Dissolved)));
        });

        /// <summary>Native eligibility cleanup reports the actual mutation and objective cause.</summary>
        internal void Change(Kingdom k, Clan clan, Clan leader, string action, string reason) => Observe(() =>
        {
            if (!Allowed(k?.StringId)) return;
            ModLogger.Info(Message(T(action == "ClanMembershipRemoved" ? "Removed" : "InvalidDissolved",
                "KINGDOM", k.Name, "CLAN", clan.Name, "LEADER", leader.Name, "DETAIL", Reason(reason))));
        });

        /// <summary>Only count conflicting records attributable to the player's current kingdom.</summary>
        internal void Conflicts(Kingdom k, int count) => Observe(() =>
        {
            if (!Allowed(k?.StringId) || !Changed("conflicts", count.ToString()) || count == 0) return;
            ModLogger.FileWarn(Message(T("Conflicts", "KINGDOM", k.Name, "COUNT", count)));
        });

        /// <summary>One load observation without calendar or week indices.</summary>
        internal void Loaded(Kingdom k, int count, int members, int cooling) => Observe(() =>
        {
            if (!Allowed(k?.StringId)) return;
            ModLogger.FileInfo(Message(T("Loaded", "KINGDOM", k.Name, "COUNT", count, "MEMBERS", members, "COOLING", cooling)));
        });

        /// <summary>Keep exception type, message, call chain and source locations within the selected kingdom.</summary>
        internal void Failure(Kingdom k, Exception ex, bool snapshot = false) => Observe(() =>
        {
            if (!Allowed(k?.StringId) || !Changed("error/" + snapshot, ex.ToString())) return;
            var names = new Dictionary<string, string>();
            foreach (var clan in Clan.All)
                if (clan != null && !string.IsNullOrEmpty(clan.StringId)) names[clan.StringId] = clan.Name.ToString();
            foreach (var kingdom in Kingdom.All)
                if (kingdom != null && !string.IsNullOrEmpty(kingdom.StringId)) names[kingdom.StringId] = kingdom.Name.ToString();
            ModLogger.FileError(Message(T("Failure", "KINGDOM", k.Name, "STAGE", T(snapshot ? "CaptureStage" : "ProcessStage"),
                "TYPE", ex.GetType().FullName, "MESSAGE", DisplayNames(ex.Message, names), "STACK", DisplayNames(ex.ToString(), names))));
        });
    }
}
