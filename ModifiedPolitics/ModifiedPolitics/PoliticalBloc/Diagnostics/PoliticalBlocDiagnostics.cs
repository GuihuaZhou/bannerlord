// Campaign-local change suppression. No game mutations or business retries from diagnostics.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using ModifiedPolitics.PoliticalBloc.Coordinators;
using ModifiedPolitics.PoliticalBloc.Services;
using ModifiedPolitics.Utils;
using MCM.Abstractions.Base.Global;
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
                case "FounderLeaderPersonalLoss": return new TextObject("{=MP_PB_FounderLeaderPersonalLoss}Founder Leader Personal Loss").ToString();
                case "FounderLeaderUtilityInsufficient": return new TextObject("{=MP_PB_FounderLeaderUtilityInsufficient}Founder Leader Utility Insufficient").ToString();
                case "LeaderPersonalLoss": return new TextObject("{=MP_PB_LeaderPersonalLoss}Leader Personal Loss").ToString();
                case "LeaderUtilityLoss": return new TextObject("{=MP_PB_LeaderUtilityLoss}Leader Utility Loss").ToString();
                case "LeaderUtilityDecreased": return new TextObject("{=MP_PB_LeaderUtilityDecreased}Leader Utility Decreased").ToString();
                case "IncumbentUtilityLoss": return new TextObject("{=MP_PB_IncumbentUtilityLoss}Incumbent Utility Loss").ToString();
                case "PairDataUnavailable": return new TextObject("{=MP_PB_PairDataUnavailable}Pair Data Unavailable").ToString();
                case "PoliticalPartitionUnavailable": return new TextObject("{=MP_PB_PoliticalPartitionUnavailable}Political Partition Unavailable").ToString();
                case "RetentionStable": return new TextObject("{=MP_PB_RetentionStable}Retention Stable").ToString();
                case "RetentionLoss": return new TextObject("{=MP_PB_RetentionLoss}Retention Loss").ToString();
                case "VoluntaryExit": return new TextObject("{=MP_PB_VoluntaryExit}Voluntary Exit").ToString();
                case "FounderIneligible": return new TextObject("{=MP_PB_FounderIneligible}Founder Ineligible").ToString();
                case "BlocInactive": return new TextObject("{=MP_PB_BlocInactive}Bloc Inactive").ToString();
                case "RecheckRejected": return new TextObject("{=MP_PB_RecheckRejected}Recheck Rejected").ToString();
                case "ReviewMismatch": return new TextObject("{=MP_PB_ReviewMismatch}Review Mismatch").ToString();
                default: return code;
            }
        }

        /// <summary>Report structural damage once per change without enumerating the world.</summary>
        internal void Conflicts(int count)
        {
            if (Changed("schema", count.ToString()) && count > 0)
                ModLogger.FileWarn(new TextObject("{=MP_PB_Conflict}[Kingdom Bloc] Isolated {COUNT} conflicting or unresolved bloc keys. Original records retained.").SetTextVariable("COUNT", count).ToString());
        }

        private bool _debug;
        private readonly Dictionary<string,string> _records = new Dictionary<string,string>();

        // File-only machine records are space-separated key=value fields with percent-escaped values.
        private static string Encode(object value)
        {
            string raw = value is double d ? d.ToString("R", CultureInfo.InvariantCulture) :
                Convert.ToString(value, CultureInfo.InvariantCulture);
            return Uri.EscapeDataString(raw ?? "");
        }

        private static string Fields(params object[] values)
        {
            var items = new List<string>();
            for (int i = 0; i < values.Length; i += 2)
                if (values[i+1] != null) items.Add(values[i] + "=" + Encode(values[i+1]));
            return string.Join(" ", items);
        }

        private static string Header(BlocInputs x) => Fields("model","Phase2V2","week",x.Week,"kingdom",x.Name,"kingdomId",x.Kingdom);
        private static string Name(BlocInputs x, string id) => id != null && x.Clans.TryGetValue(id, out var c) ? c.Name : "-";

        // Keep localization and optional output failures outside the business result.
        private static void Observe(Action write)
        {
            try { write(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        }

        private static void Event(bool screen, string message)
        {
            if (screen) ModLogger.Info(message);
            else ModLogger.FileInfo(message);
        }

        /// <summary>Native validation cleanup, separate from voluntary reviews.</summary>
        internal void Change(Kingdom k, Clan clan, Clan leader, string action, string reason) => Observe(() =>
        {
            var text = action == "ClanMembershipRemoved" ?
                new TextObject("{=MP_PB_ClanMembershipRemoved}[Kingdom Bloc] {CLAN} left the bloc led by {LEADER} in {KINGDOM} ({REASON}).") :
                new TextObject("{=MP_PB_BlocDissolved}[Kingdom Bloc] The bloc led by {LEADER} in {KINGDOM} dissolved after {CLAN} became ineligible ({REASON}).");
            Event(OnScreen(k), text.SetTextVariable("KINGDOM", k.Name).SetTextVariable("LEADER", leader.Name)
                .SetTextVariable("CLAN", clan.Name).SetTextVariable("REASON", Reason(reason)).ToString());
        });

        private static void Record(BlocInputs x, string kind, string detail)
        {
            ModLogger.FileDebug(new TextObject("{=MP_PB_Record}[Kingdom Bloc] {KINGDOM} replay")
                .SetTextVariable("KINGDOM", x.Name) + " | " + Header(x) + " record=" + kind + " " + detail);
        }

        private void Matrix(BlocInputs x, int round, Action<string,string> output)
        {
            void Row(string kind, string key, string payload)
            {
                string index = kind + "/" + key;
                if (round > 0 && _records.TryGetValue(index, out var old) && payload == old) return;
                _records[index] = payload;
                output(kind,"round=" + round + " " + payload);
            }
            foreach (var c in x.Clans.Values)
            {
                Row("Clan", c.Id, Fields("name",c.Name,"id",c.Id,"sharePct",c.SharePct,"holdings",c.Holdings,"demand",c.Demand,
                    "tier",c.Tier,"influence",c.Influence,"regularFounder",c.Founder,"eligible",c.Id != x.Player && !c.Opaque,
                    "cooldownUntil",c.Cooldown == 0 ? 0 : x.Week+c.Cooldown,"opaqueReserved",c.Opaque));
                foreach (var other in x.Clans.Keys.Where(id => StringComparer.Ordinal.Compare(c.Id,id) < 0))
                {
                    if (!x.Pairs.TryGetValue((c.Id,other),out var ab) || !x.Pairs.TryGetValue((other,c.Id),out var ba)) continue;
                    Row("Pair", c.Id + "/" + other, Fields("aName",c.Name,"bName",Name(x,other),"aId",c.Id,"bId",other,
                        "relationAB",ab.Relation,"relationBA",ba.Relation,"rawAB",ab.Raw,"rawBA",ba.Raw,
                        "differentAB",ab.Different,"differentBA",ba.Different,"fitAB",ab.Fit,"fitBA",ba.Fit,
                        "cooperation",Math.Min(ab.Direction,ba.Direction)));
                }
            }
            foreach (var o in x.Offices)
                Row("Office",o.Type,Fields("type",o.Type,"limit",o.Limit,"occupied",o.Occupied,"eligibleTotal",o.Total,
                    "eligibleByClan",string.Join(",", o.Counts.Select(e => Encode(e.Key)+":"+e.Value))));
        }

        /// <summary>One full capture per weekly input. The observer never fetches additional pairs from Native.</summary>
        internal void Snapshot(BlocInputs x, BlocScenario s, PoliticalBlocService store,
            Func<PoliticalBlocRecord,string,double> age, double time) => Observe(() =>
        {
            _records.Clear();
            _debug = false;
            var settings = GlobalSettings<Settings>.Instance;
            _debug = (settings?.EnableFileLogging ?? true) && settings?.FileMinLogLevel?.SelectedValue == LogLevel.Debug;
            if (!_debug) return;
            Record(x,"SnapshotStart", Fields("valid",s.Error==null,"clanCount",x.Clans.Count,"rulerId",x.Ruler,
                "playerId",x.Player,"weekTime",time));
            string error = s.Error;
            int rows = 0;
            try
            {
                Matrix(x,0,(kind,data) => Record(x,kind,data));
                foreach (var b in store.Active.Where(b => b.KingdomId == x.Kingdom).OrderBy(b => b.BlocId,StringComparer.Ordinal))
                {
                    var ids = store.Members(b);
                    var previews = ids.Select(id => store.PreviewReview(b,id,age(b,id),false)).ToArray();
                    Record(x,"Partition",Fields("leader",Name(x,b.LeaderClanId),"blocId",b.BlocId,"leaderId",b.LeaderClanId,
                        "memberIds",string.Join(",",ids.Select(id => Encode(id))),
                        "joinedWeeks",string.Join(",",previews.Select(p => Math.Floor(time-p.Age).ToString(CultureInfo.InvariantCulture))),
                        "lossStreaks",string.Join(",",previews.Select(p => p.Previous)),
                        "lastReviewedWeeks",string.Join(",",previews.Select(p => p.LastWeek))));
                    rows++;
                }
            }
            catch (Exception ex) { error = "CaptureIncomplete/" + ex.GetType().Name; }
            Record(x,"SnapshotEnd",Fields("clanRecords",_records.Keys.Count(k => k.StartsWith("Clan/")),
                "pairRecords",_records.Keys.Count(k => k.StartsWith("Pair/")),"officeRecords",_records.Keys.Count(k => k.StartsWith("Office/")),
                "blocRecords",rows,"complete",error==null,"reason",error ?? "OK"));
        });

        /// <summary>Emit only changed observations at the service boundary.</summary>
        internal void Changes(BlocInputs old, BlocInputs x, int round) => Observe(() =>
        {
            if (!_debug) return;
            if (old.Ruler != x.Ruler || old.Player != x.Player || x.Error != null)
                Record(x,"Update",Fields("round",round,"rulerId",x.Ruler,"playerId",x.Player,"reason",x.Error));
            Matrix(x,round,(kind,data) => Record(x,kind,data));
        });

        private static string Unit(BlocInputs x, PoliticalUnit u) => u == null ? "-" :
            (u.IsBloc ? "Bloc/" : "Clan/") + Name(x,u.Head) + "/" + u.Key;

        private static string Politics(BlocInputs x, BlocScenario s, string key, string prefix)
        {
            s.Groups.TryGetValue(key,out var g);
            return Fields(prefix+"S",g?.S ?? 0,prefix+"H",g?.H ?? 0,prefix+"B",g?.B ?? 0,prefix+"P",g?.P ?? 0,
                prefix+"First",Unit(x,s.First),prefix+"S1",s.First?.Share,prefix+"Second",Unit(x,s.Second),prefix+"S2",s.Second?.Share ?? 0,
                prefix+"Dominant",s.Dominant ?? "-",prefix+"Pressure",s.Pressure,prefix+"Opposition",g?.Opposition,
                prefix+"Ratio",g?.Ratio,prefix+"Viability",g?.Viability,prefix+"CounterPool",g?.CounterPool);
        }

        private static string Personal(BlocClan c, ClanUtility v) => Fields("holdings",c.Holdings,"D",c.Demand,
            "Q",v.Q,"R",v.R,"W",v.W,"fiefBase",v.FiefBase,"fiefBonus",v.FiefBonus,"officeBase",v.OfficeBase,
            "officeBonus",v.OfficeBonus,"counterBonus",v.Counter,"counterWeight",v.CounterWeight,"hostility",v.Hostility,
            "coordinationCost",v.Cost,"G",v.G);

        /// <summary>Gate evidence excludes unobserved scores. Selection is a proposal until the service completes.</summary>
        internal void Decision(BlocInputs x, BlocDecisionResult d, int round, bool selected, bool fresh) => Observe(() =>
        {
            if (!_debug) return;
            if (!fresh && !Changed(x.Kingdom+"/"+d.Identity,
                $"{d.Reason}/{d.Detail}/{d.Conflict}/{selected}/{d.ApplicantRank}/{d.LeaderRank}/{d.Before.Dominant}/{d.After?.Dominant}")) return;
            var a = x.Clans[d.Applicant];
            var l = x.Clans[d.Leader];
            string detail = Header(x)+" "+Fields("round",round,"path",d.Path,"applicant",a.Name,"leader",l.Name,
                "blocKey",d.Key,"candidateKey",d.Identity,"stage",d.Stage,"reason",d.Reason,"subreason",d.Detail,
                "relation",d.Relation,"compatibility",d.Compatibility,"worstMember",d.Worst,"conflictingMember",Name(x,d.Conflict),
                "founderEligible",l.Founder,"riskRatio",d.RiskRatio,"riskVeto",d.RiskVeto,"cooldownRemaining",a.Cooldown,
                "applicantSharePct",a.SharePct,"leaderSharePct",l.SharePct,"scored",d.Scored,"selected",selected,
                "fresh",fresh,"accepted",d.Accepted,"applicantRank",d.ApplicantRank,"leaderRank",d.LeaderRank,
                "mutualFirst",d.WorstRank==1)+" "+Politics(x,d.Before,d.Key,"before");
            if (d.Scored)
            {
                var v = d.After.Values[a.Id];
                var group = d.After.Groups[d.Key];
                detail += " "+Politics(x,d.After,d.Key,"after")+" "+Personal(a,v)+" "+Fields("Wtotal",group.Wtotal,
                    "applicantBeforeG",d.Before.Values[a.Id].G,"applicantAfterG",v.G,"applicantGain",d.Gain,
                    "leaderBeforeG",d.Before.Values[l.Id].G,"leaderAfterG",d.After.Values[l.Id].G,
                    "leaderBeforeL",d.Founding ? 0 : d.Before.Groups[d.Key].L,"leaderAfterL",group.L,"leaderDelta",d.Delta,
                    "incumbentMinG",d.Minimum,"minClan",Name(x,d.MinimumId),"counterShare",v.Counter);
            }
            ModLogger.FileDebug(new TextObject("{=MP_PB_Decision}[Kingdom Bloc] {KINGDOM} / {CLAN} considering {LEADER} | {DETAIL}")
                .SetTextVariable("KINGDOM",x.Name).SetTextVariable("CLAN",a.Name).SetTextVariable("LEADER",l.Name)
                .SetTextVariable("DETAIL",Reason(d.Path)+" / "+Reason(d.Reason))+" | "+detail);
        });

        /// <summary>Report only a published change, using the final approval evidence.</summary>
        internal void Committed(BlocInputs x, BlocDecisionResult d, BlocScenario current) => Observe(() =>
        {
            var text = d.Founding ? new TextObject("{=MP_PB_BlocCreated}[Kingdom Bloc] {LEADER} founded a bloc with {CLAN} in {KINGDOM}.") :
                new TextObject("{=MP_PB_ClanJoinedBloc}[Kingdom Bloc] {CLAN} joined the bloc led by {LEADER} in {KINGDOM}.");
            var group = current.Groups.Values.Single(g => g.Roster.Leader == d.Leader);
            string message = text.SetTextVariable("KINGDOM",x.Name).SetTextVariable("CLAN",Name(x,d.Applicant))
                .SetTextVariable("LEADER",Name(x,d.Leader)).ToString() +
                new TextObject("{=MP_PB_Net} {PATH}, applicant net {NET}, leader net {LEADERNET}, dominant leader {TARGET}.")
                .SetTextVariable("PATH",Reason(d.Path)).SetTextVariable("NET",d.Gain.ToString("F3"))
                .SetTextVariable("LEADERNET",group.L.ToString("F3")).SetTextVariable("TARGET",
                    current.Dominant == null ? "-" : Name(x,current.First.Head)).ToString();
            Event(x.Clans.ContainsKey(x.Player ?? ""), message);
            if (_debug) Record(x,"Commit",Fields("candidateKey",d.Identity,"blocId",group.Roster.Key,"leaderId",d.Leader,
                "applicantId",d.Applicant,"path",d.Path,"memberIds",string.Join(",",group.Roster.Members.Select(m => Encode(m)))));
        });

        /// <summary>Only committed observations are emitted. Passive releases never receive a cooldown.</summary>
        internal void Retention(BlocInputs x, BlocUtility group, ClanUtility value, ReviewPreview p,
            int joined, bool left, bool dissolved, int released) => Observe(() =>
        {
            string head = group.Roster.Leader;
            int until = left ? x.Week + PoliticalBloc.Models.PoliticalBlocRules.RejoinCooldownWeeks : 0;
            string reason = left ? "VoluntaryExit" : p.Reason;
            if (_debug && Changed("review/"+group.Roster.Key+"/"+p.Id, $"{reason}/{p.Previous}/{p.Next}/{joined}"))
            {
                string detail = Header(x)+" "+Fields("role",head == p.Id ? "Leader" : "Member","blocKey",group.Roster.Key,
                    "clanId",p.Id,"joinedWeek",joined,"tenureWeeks",p.Age,"previousStreak",p.Previous,"nextStreak",p.Next,
                    "lastReviewedWeek",p.LastWeek,"L",group.L,"loss",p.Loss,"shouldExit",p.ShouldExit,"actualExit",left,
                    "dissolved",dissolved,"passiveReleased",released,"cooldownUntilWeek",until,"reason",reason)+" "+Personal(x.Clans[p.Id],value);
                ModLogger.FileDebug(new TextObject("{=MP_PB_Retention}[Kingdom Bloc] {KINGDOM} / {CLAN} under {LEADER}, joined week {WEEK}, consecutive losses {STREAK}. {DETAIL}")
                    .SetTextVariable("KINGDOM",x.Name).SetTextVariable("CLAN",Name(x,p.Id)).SetTextVariable("LEADER",Name(x,head))
                    .SetTextVariable("WEEK",joined).SetTextVariable("STREAK",p.Next).SetTextVariable("DETAIL",Reason(reason))+" | "+detail);
            }
            if (left) Event(x.Clans.ContainsKey(x.Player ?? ""), new TextObject("{=MP_PB_Exit}[Kingdom Bloc] {KINGDOM} / {CLAN} left the bloc of {LEADER} after sustained losses. Eligible again in week {UNTIL}. {STATE}")
                .SetTextVariable("KINGDOM",x.Name).SetTextVariable("CLAN",Name(x,p.Id)).SetTextVariable("LEADER",Name(x,head))
                .SetTextVariable("UNTIL",until).SetTextVariable("STATE",dissolved ?
                    new TextObject("{=MP_PB_Dissolved}Bloc dissolved. Other clans released: {COUNT}.").SetTextVariable("COUNT",released).ToString() : "").ToString());
        });

        /// <summary>Preview disagreement stops the affected review without replaying it.</summary>
        internal void Mismatch(BlocInputs x, string id) => Observe(() =>
            ModLogger.FileError(new TextObject("{=MP_PB_Mismatch}[Kingdom Bloc] {KINGDOM} / {CLAN}: review mismatch. Stopped reviewing this bloc.")
                .SetTextVariable("KINGDOM",x.Name).SetTextVariable("CLAN",Name(x,id)).ToString()));

        /// <summary>Report the final partition once per kingdom, even in an unchanged week.</summary>
        internal void Summary(BlocInputs x, BlocWeekReport report) => Observe(() =>
        {
            var start = report.Start;
            var end = report.End;
            if (end.Error != null)
            {
                ModLogger.FileWarn(new TextObject("{=MP_PB_Incomplete}[Kingdom Bloc] {KINGDOM} week {WEEK}: incomplete inputs. No further observations. {WHY}")
                    .SetTextVariable("KINGDOM",x.Name).SetTextVariable("WEEK",x.Week).SetTextVariable("WHY",end.Error)
                    + " | "+Header(x)+" "+Fields("unavailable",report.Unavailable,"opaque",report.Conflicts,"streakWritten",report.Reviewed.Count));
                return;
            }
            int ai = x.Clans.Count - (x.Clans.ContainsKey(x.Player ?? "") ? 1 : 0);
            int Count(BlocScenario scene) => scene.Groups.Values.Sum(g => g.Roster.Members.Length);
            var names = end.Groups.Values.Select(g => string.Join(" / ",g.Roster.Members.Select(id => Name(x,id)))+
                " ("+Fields("n",g.Roster.Members.Length,"S",g.S,"H",g.H,"B",g.B,"P",g.P,
                    "leaderG",end.Values[g.Roster.Leader].G,"L",g.L,"minG",g.Min,"meanG",g.Mean)+")");
            string counts = string.Join(", ",report.Reasons.Select(e => Reason(e.Key.Split('/')[0])+"["+e.Key+"]="+e.Value));
            string message = new TextObject("{=MP_PB_Summary}[Kingdom Bloc] Week {WEEK}, {KINGDOM}: eligible founders at start {FOUNDERS}, remaining independent AI clans {FREE}, active blocs {COUNT} (leader first): {ROSTER}. Candidate results: {RESULTS}.")
                .SetTextVariable("WEEK",x.Week).SetTextVariable("KINGDOM",x.Name).SetTextVariable("FOUNDERS",report.Founders)
                .SetTextVariable("FREE",ai-Count(end)).SetTextVariable("COUNT",end.Groups.Count)
                .SetTextVariable("ROSTER",end.Groups.Count == 0 ? "-" : string.Join(" | ",names))
                .SetTextVariable("RESULTS",counts.Length == 0 ? "-" : counts).ToString();
            ModLogger.FileInfo(message+" | "+Header(x)+" "+Fields("valid",x.Clans.Count,"ai",ai,"playerIncluded",ai<x.Clans.Count,
                "shareTotal",x.Clans.Values.Sum(c => c.Share),"beforeBlocs",start.Groups.Count,"afterBlocs",end.Groups.Count,
                "beforeMembers",Count(start),"afterMembers",Count(end),"beforeFree",ai-Count(start),"afterFree",ai-Count(end),
                "cooling",x.Clans.Values.Count(c => c.Cooldown>0),"opaque",report.Conflicts,"created",report.Created,
                "joined",report.Joined,"exited",report.Exited,"dissolved",report.Dissolved,"released",report.Released,
                "unique",report.Unique.Count,"calls",report.Calls,"selected",report.Selected,"failed",report.Failed,
                "unavailable",report.Unavailable,"counterCreated",report.CounterCreated));
        });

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
