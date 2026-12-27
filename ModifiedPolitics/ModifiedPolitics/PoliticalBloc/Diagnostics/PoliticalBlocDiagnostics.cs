// Localized, file-only diagnostics. Reading or disabling logging must never change a decision.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using ModifiedPolitics.PoliticalBloc.Domain;
using ModifiedPolitics.PoliticalBloc.Services;
using ModifiedPolitics.Tool;
using ModifiedPolitics.Utils;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace ModifiedPolitics.PoliticalBloc.Diagnostics
{
    internal sealed class PoliticalBlocDiagnostics
    {
        private readonly Dictionary<string, string> _summaries = new Dictionary<string, string>();
        private readonly HashSet<string> _missing = new HashSet<string>();
        internal void Reset() { _summaries.Clear(); _missing.Clear(); }
        internal void Forget(string id) => _summaries.Remove(id);

        internal static bool Allowed(string realm, string player, bool all) =>
            !string.IsNullOrEmpty(realm) && (all || realm == player);
        private static bool Visible(Kingdom k) => Allowed(k?.StringId, Clan.PlayerClan?.Kingdom?.StringId,
            Settings.Instance?.LogAllKingdomBlocs != false);

        private static string T(string key, params string[] fields)
        {
            string template = key switch
            {
                "Entry" => "{=MP_PBV2_Entry}[Kingdom blocs] {TEXT}",
                "Unknown" => "{=MP_PBV2_Unknown}unknown",
                "Founded" => "{=MP_PBV2_Founded}{K}: {A} joined {L} as a founding member.",
                "Joined" => "{=MP_PBV2_Joined}{K}: {A} joined the bloc led by {L}.",
                "Withdrew" => "{=MP_PBV2_Withdrew}{K}: {A} left the bloc led by {L}. {WHY}. Cooldown {W} weeks.",
                "Removed" => "{=MP_PBV2_Removed}{K}: {A} left the bloc led by {L}. {WHY}.",
                "Dissolved" => "{=MP_PBV2_Dissolved}{K}: the bloc led by {L} dissolved. {WHY}.",
                "Crown" => "{=MP_PBV2_Crown}{K}: {L} leads the royal bloc.",
                "Realm" => "{=MP_PBV2_Realm}{K}: {N} clans, {B} blocs, {I} independent clans with {P}% of power.",
                "Group" => "{=MP_PBV2_Group}{K}: {L} leads {TYPE} with {N} clans and {P}% of power.",
                "Royal" => "{=MP_PBV2_Royal}the royal bloc",
                "Ordinary" => "{=MP_PBV2_Ordinary}a bloc",
                "Intent" => "{=MP_PBV2_Intent}political intention",
                "Review" => "{=MP_PBV2_Review}membership",
                "Invite" => "{=MP_PBV2_Invite}invitation",
                "Join" => "{=MP_PBV2_Join}candidate",
                "Confirm" => "{=MP_PBV2_Confirm}confirmation",
                "PreviousFailed" => "{=MP_PBV2_PreviousFailed}previous choice failed",
                "Fallback" => "{=MP_PBV2_Fallback}next option",
                "Detail" => "{=MP_PBV2_Detail}{K}: {A} / {STAGE}{TARGET}: {WHY}{SCORE}.",
                "Target" => "{=MP_PBV2_Target} with {L}",
                "Score" => "{=MP_PBV2_Score} score {N}",
                "Factor" => "{=MP_PBV2_Factor} {NAME} {N}",
                "Pending" => "{=MP_PBV2_Pending}scoring pending",
                "RelationshipPending" => "{=MP_PBV2_RelationshipPending}bloc relation pending",
                "Unavailable" => "{=MP_PBV2_Unavailable}information unavailable",
                "HostileLeader" => "{=MP_PBV2_HostileLeader}hostile to the leader",
                "HostileBloc" => "{=MP_PBV2_HostileBloc}hostile to the bloc",
                "CannotFound" => "{=MP_PBV2_CannotFound}cannot found a bloc",
                "Independent" => "{=MP_PBV2_Independent}remain independent",
                "SeekMembership" => "{=MP_PBV2_SeekMembership}seek membership",
                "FoundBloc" => "{=MP_PBV2_FoundBloc}seek to found a bloc",
                "Willing" => "{=MP_PBV2_Willing}willing",
                "Declined" => "{=MP_PBV2_Declined}declined",
                "Ineligible" => "{=MP_PBV2_Ineligible}ineligible",
                "NotEvaluated" => "{=MP_PBV2_NotEvaluated}not evaluated",
                "Cleanup" => "{=MP_PBV2_Cleanup}invalid membership removed",
                "Alone" => "{=MP_PBV2_Alone}too few members",
                "Succession" => "{=MP_PBV2_Succession}royal succession",
                "RealmGone" => "{=MP_PBV2_RealmGone}kingdom destroyed",
                "Extinct" => "{=MP_PBV2_Extinct}clan destroyed",
                "Left" => "{=MP_PBV2_Left}changed allegiance",
                "Mercenary" => "{=MP_PBV2_Mercenary}mercenary service",
                "Failure" => "{=MP_PBV2_Failure}{K}: bloc processing failed. {ERROR}",
                "System" => "{=MP_PBV2_System}Campaign",
                "Kinship" => "{=MP_PBV2_Kinship}kinship",
                "Protection" => "{=MP_PBV2_Protection}protection",
                "Adults" => "{=MP_PBV2_Adults}adults",
                "Power" => "{=MP_PBV2_Power}power",
                "Culture" => "{=MP_PBV2_Culture}culture",
                "Ideology" => "{=MP_PBV2_Ideology}ideology",
                "Enemies" => "{=MP_PBV2_Enemies}enemies",
                "Geography" => "{=MP_PBV2_Geography}geography",
                "Diplomacy" => "{=MP_PBV2_Diplomacy}diplomacy",
                "Leadership" => "{=MP_PBV2_Leadership}leadership",
                _ => "{=MP_PBV2_Unknown}unknown"
            };
            var text = new TextObject(template);
            for (int i = 0; i < fields.Length; i += 2) text.SetTextVariable(fields[i], fields[i + 1]);
            return text.ToString();
        }
        private static string Name(string id) => id == null ? T("Unknown") :
            Clan.FindFirst(c => c.StringId == id)?.Name?.ToString() ?? T("Unknown");
        private static string N(double n) => n.ToString("0.##", CultureInfo.InvariantCulture);
        private static string Line(string body) => T("Entry", "TEXT", Regex.Replace(body, @"[=;；()（）\r\n]", " "));

        /// <summary>Write only completed mutations. Foreign kingdoms never reach notification APIs.</summary>
        internal void Flush(PoliticalBlocService store)
        {
            foreach (var row in store.Drain())
            {
                try
                {
                    var k = Kingdom.All.FirstOrDefault(x => x.StringId == row.Realm);
                    if (!Visible(k)) continue;
                    string text = Line(T(row.Kind.ToString(), "K", k.Name.ToString(), "A", Name(row.Clan),
                        "L", Name(row.Leader), "WHY", T(row.Reason ?? "Unknown"), "W", N(row.Weeks)));
                    if (row.Reason == "Cleanup") ModLogger.FileWarn(text);
                    else ModLogger.FileInfo(text);
                }
                catch (Exception ex) { Error(null, ex); }
            }
        }

        /// <summary>Unimplemented factors do not emit a line for every pair every week.</summary>
        internal void Trace(Kingdom k, string stage, string applicant, string other, BlocDecisionResult result)
        {
            try
            {
                if (Settings.Instance?.LogBlocDecisionDetails != true || !Visible(k) ||
                    !ModLogger.CanWriteToFile(LogLevel.Debug)) return;
                if (result.State == Assessment.NotEvaluated && !_missing.Add(k.StringId + "/" + stage + "/" + result.Reason)) return;
                string why = result.Intent?.ToString() ?? result.Reason ?? result.State.ToString();
                string score = result.Score.HasValue ? T("Score", "N", N(result.Score.Value)) : "";
                if (result.Factors != null)
                    foreach (var f in result.Factors)
                        score += T("Factor", "NAME", T(f.Key), "N", N(f.Value));
                ModLogger.FileDebug(Line(T("Detail", "K", k.Name.ToString(), "A", Name(applicant), "STAGE", T(stage),
                    "TARGET", other == null ? "" : T("Target", "L", Name(other)), "WHY", T(why), "SCORE", score)));
            }
            catch (Exception ex) { Error(k, ex); }
        }

        /// <summary>Key on composition only, never on fluctuating gold, influence or weekly power.</summary>
        internal void Summary(Kingdom k, PoliticalBlocService store, RealmObservation realm)
        {
            if (!Visible(k)) return;
            var groups = store.In(realm.Kingdom).OrderBy(b => b.BlocId, StringComparer.Ordinal).ToArray();
            var free = realm.Clans.Values.Where(c => store.Find(c.Id) == null).ToArray();
            var signature = realm.Ruler + "|" + string.Join(",", free.Select(c => c.Id).OrderBy(id => id)) +
                "|" + string.Join("|", groups.Select(b => b.LeaderClanId + ":" + string.Join(",", store.Members(b))));
            if (_summaries.TryGetValue(realm.Kingdom, out string previous) && previous == signature) return;
            _summaries[realm.Kingdom] = signature;
            ModLogger.FileInfo(Line(T("Realm", "K", k.Name.ToString(), "N", N(realm.Clans.Count), "B", N(groups.Length),
                "I", N(free.Length), "P", N(free.Sum(c => c.Power)))));
            foreach (var b in groups)
            {
                var members = store.Members(b);
                ModLogger.FileInfo(Line(T("Group", "K", k.Name.ToString(), "L", Name(b.LeaderClanId),
                    "TYPE", T(b.LeaderClanId == realm.Ruler ? "Royal" : "Ordinary"), "N", N(members.Length),
                    "P", N(members.Where(realm.Clans.ContainsKey).Sum(id => realm.Clans[id].Power)))));
            }
        }

        internal static void Error(Kingdom k, Exception ex)
        {
            try
            {
                if (k != null && !Visible(k)) return;
                string detail = ex.GetType().Name + (k == null ? " " + ex.Message : "");
                ModLogger.FileError(Line(T("Failure", "K", k?.Name?.ToString() ?? T("System"), "ERROR", detail)));
            }
            catch (Exception) { System.Diagnostics.Trace.TraceError(ex.GetType().Name); }
        }
    }
}
