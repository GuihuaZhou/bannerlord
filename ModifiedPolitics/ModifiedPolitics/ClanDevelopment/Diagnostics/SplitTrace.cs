// Clan development diagnostics. One weekly attempt owns this transient trace. No native action or save writes.
using System;
using System.Linq;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;
using ModifiedPolitics.Tool;
using LogNames = ModifiedArmy.Tool.PartyLogFormatter;
using ModifiedPolitics.ClanDevelopment.Models;
using ModifiedPolitics.ClanDevelopment.Services;
using ModifiedPolitics.ClanDevelopment.Behaviors;

namespace ModifiedPolitics.ClanDevelopment.Diagnostics
{
    internal sealed class SplitTrace
    {
        private readonly string header;
        private readonly int adults, total;
        private readonly HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
        private readonly SortedDictionary<string,int> counts = new SortedDictionary<string,int>(StringComparer.Ordinal);
        private readonly List<Action> details = new List<Action>();
        private readonly List<Hero> governors = new List<Hero>();
        private string site = "-", keep = "-";
        internal string Actor = "-";
        internal int Pairs, Calls;
        internal int? Relation;
        internal bool Created;
        internal int Before, Personal;

        /// <summary>One aggregate per session. Does not enumerate individual clans or write save data.</summary>
        internal static void Session(int week, int tendencies, int links, int invalid)
        {
            try
            {
                ModLogger.FileInfo(Format("{=MP_ClanDevelopment_TraceSession}[Clan split] Session started, last processed week={WEEK}, tendencies={COUNT}, lineage records={LINKS}, invalid={INVALID}", week, tendencies, links, invalid));
            }
            catch (Exception) { /* Diagnostics cannot block session startup. */ }
        }

        /// <summary>Capture player scope before any kingdom changes.</summary>
        internal SplitTrace(Clan clan, int adultCount, int population)
        {
            adults = adultCount;
            total = population;
            try
            {
                if (!ClanDevelopmentDiagnostics.ShouldLog(clan)) return;
                header = Format("{=MP_ClanDevelopment_TraceHeader}[Clan split] {SCOPE}:", LogNames.GetClanDisplayName(clan));
            }
            catch (Exception) { /* Incomplete display data must not prevent planning. */ }
        }

        private static string None => new TextObject("{=MP_ClanDevelopment_TraceNone}None").ToString();

        private static string Format(string template, params object[] values)
        {
            var text = new TextObject(template);
            int i = 0;
            foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(template, @"\{([A-Z_]+)\}"))
            {
                var value = values[i++];
                string display = value is bool flag
                    ? new TextObject(flag ? "{=MP_ClanDevelopment_TraceYes}Yes" : "{=MP_ClanDevelopment_TraceNo}No").ToString()
                    : value?.ToString();
                text.SetTextVariable(match.Groups[1].Value, string.IsNullOrEmpty(display) || display == "-" ? None : display);
            }
            return text.ToString();
        }

        private void Safe(Action action)
        {
            if (header == null) return;
            try { action(); }
            catch (Exception ex) { ClanDevelopmentDiagnostics.SystemProblem("SplitTraceUnavailable: " + ex.GetType().Name); }
        }

        private void Info(string template, params object[] args) => ModLogger.FileInfo(header + " " + Format(template, args));
        private static string Names(IEnumerable<Hero> heroes) => string.Join(", ", heroes.Select(h => h.Name.ToString()).DefaultIfEmpty("-"));
        private string Counts => string.Join(", ", counts.Select(x => Label(x.Key) + " × " + x.Value).DefaultIfEmpty("-"));
        private static string Label(string code)
        {
            switch (code)
            {
                case "ProtectedHeir": return new TextObject("{=MP_ClanDevelopment_TraceCodeProtectedHeir}ProtectedHeir").ToString();
                case "FamilyClosureConflict": return new TextObject("{=MP_ClanDevelopment_TraceCodeFamilyClosureConflict}FamilyClosureConflict").ToString();
                case "PopulationImbalance": return new TextObject("{=MP_ClanDevelopment_TraceCodePopulationImbalance}PopulationImbalance").ToString();
                case "MemberBattle": return new TextObject("{=MP_ClanDevelopment_TraceCodeMemberBattle}MemberBattle").ToString();
                case "MemberPrisoner": return new TextObject("{=MP_ClanDevelopment_TraceCodeMemberPrisoner}MemberPrisoner").ToString();
                case "ConflictingTravel": return new TextObject("{=MP_ClanDevelopment_TraceCodeConflictingTravel}ConflictingTravel").ToString();
                case "NoFounder": return new TextObject("{=MP_ClanDevelopment_TraceCodeNoFounder}NoFounder").ToString();
                case "Eligible": return new TextObject("{=MP_ClanDevelopment_TraceCodeEligible}Eligible").ToString();
                case "FiefUnderSiege": return new TextObject("{=MP_ClanDevelopment_TraceCodeFiefUnderSiege}FiefUnderSiege").ToString();
                case "FiefPending": return new TextObject("{=MP_ClanDevelopment_TraceCodeFiefPending}FiefPending").ToString();
                case "MissingHome": return new TextObject("{=MP_ClanDevelopment_TraceCodeMissingHome}MissingHome").ToString();
                case "ClanNameExhausted": return new TextObject("{=MP_ClanDevelopment_TraceCodeClanNameExhausted}ClanNameExhausted").ToString();
                case "BannerIconExhausted": return new TextObject("{=MP_ClanDevelopment_TraceCodeBannerIconExhausted}BannerIconExhausted").ToString();
                case "NoEligibleBranch": return new TextObject("{=MP_ClanDevelopment_TraceCodeNoEligibleBranch}NoEligibleBranch").ToString();
                case "InvalidParent": return new TextObject("{=MP_ClanDevelopment_TraceCodeInvalidParent}InvalidParent").ToString();
                case "Before": return new TextObject("{=MP_ClanDevelopment_TraceCodeBefore}Before").ToString();
                case "Started": return new TextObject("{=MP_ClanDevelopment_TraceCodeStarted}Started").ToString();
                case "Canceled": return new TextObject("{=MP_ClanDevelopment_TraceCodeCanceled}Canceled").ToString();
                case "LeaderChanged": return new TextObject("{=MP_ClanDevelopment_TraceCodeLeaderChanged}LeaderChanged").ToString();
                case "Disbanded": return new TextObject("{=MP_ClanDevelopment_TraceCodeDisbanded}Disbanded").ToString();
                case "Destroyed": return new TextObject("{=MP_ClanDevelopment_TraceCodeDestroyed}Destroyed").ToString();
                case "Returned": return new TextObject("{=MP_ClanDevelopment_TraceCodeReturned}Returned").ToString();
                case "Preflight": return new TextObject("{=MP_ClanDevelopment_TraceStagePreflight}Preflight").ToString();
                case "CreateClan": return new TextObject("{=MP_ClanDevelopment_TraceStageCreateClan}CreateClan").ToString();
                case "Transfer": return new TextObject("{=MP_ClanDevelopment_TraceStageTransfer}Transfer").ToString();
                case "ClanCreated": return new TextObject("{=MP_ClanDevelopment_TraceStageClanCreated}ClanCreated").ToString();
                case "Join": return new TextObject("{=MP_ClanDevelopment_TraceStageJoin}Join").ToString();
                case "Gift": return new TextObject("{=MP_ClanDevelopment_TraceStageGift}Gift").ToString();
                case "Gold": return new TextObject("{=MP_ClanDevelopment_TraceStageGold}Gold").ToString();
                case "Relations": return new TextObject("{=MP_ClanDevelopment_TraceStageRelations}Relations").ToString();
                case "Home": return new TextObject("{=MP_ClanDevelopment_TraceStageHome}Home").ToString();
                case "Lineage": return new TextObject("{=MP_ClanDevelopment_TraceStageLineage}Lineage").ToString();
                case "RelationCheck": return new TextObject("{=MP_ClanDevelopment_TraceStageRelationCheck}RelationCheck").ToString();
                default: return code ?? "-";
            }
        }

        /// <summary>Count one first blocking reason per distinct member set. Details are emitted only on state changes.</summary>
        internal void Candidate(Dictionary<Relative,Hero> lookup, Relative root, Relative[] group, string status, Relative actor) => Safe(() =>
        {
            if (!seen.Add(string.Join("\0", group.Select(x => x.Id)))) return;
            counts.TryGetValue(status, out var n);
            counts[status] = n + 1;
            details.Add(() =>
            {
                int moving = group.Count(x => x.Adult);
                ModLogger.FileDebug(header + " " + Format("{=MP_ClanDevelopment_TraceCandidate}Root={ROOT}, adults/total={SIZE}, remaining={LEFT}, distance from 8={DELTA}, outcome={WHY}, relevant hero={ACTOR}", lookup[root].Name,
                    moving + "/" + group.Length, (adults-moving) + "/" + (total-group.Length),
                    Math.Abs(adults-moving-8), Label(status), actor == null ? null : lookup[actor].Name));
            });
        });

        private string selection, blocker, selectionKey;

        /// <summary>Retain only display data for this attempt. Defer emission until the wait has been deduplicated.</summary>
        internal void Winner(Family family, Dictionary<Relative,Hero> lookup, Relative blocked) => Safe(() =>
        {
            int remaining = adults - family.Adults;
            counts.TryGetValue("Eligible", out int eligible);
            blocker = blocked == null ? null : lookup[blocked].Name.ToString();
            selectionKey = family.Root.Id + "/" + family.Leader.Id + "/" + blocked?.Id + "/" +
                family.Adults + "/" + family.Members.Length;
            selection = Format("{=MP_ClanDevelopment_Ranked}Of {COUNT} eligible branches, {ROOT} ranks first. Founder: {LEADER}. Moving: {MOVING} adults of {SIZE}. Remaining: {LEFT} adults of {TOTAL}, distance from target 8: {DELTA}.",
                eligible, lookup[family.Root].Name, lookup[family.Leader].Name, family.Adults,
                family.Members.Length, remaining, total - family.Members.Length, Math.Abs(remaining - 8));
        });

        /// <summary>Record the actual selected site even when siege or a pending vote blocks execution.</summary>
        internal void Land(Settlement gift, int count, bool affiliated) => Safe(() =>
        {
            site = gift?.Name?.ToString() ?? "-";
            details.Add(() => ModLogger.FileDebug(header + " " + Format("{=MP_ClanDevelopment_TraceLand}Kingdom eligible={VALID}, holdings={COUNT}, selected={SITE}, castle={CASTLE}, prosperity={PROS}, under siege={SIEGE}", affiliated, count, site,
                gift?.IsCastle, gift?.Town.Prosperity, gift?.IsUnderSiege)));
        });

        /// <summary>Suppress identical waits only after passing the kingdom filter.</summary>
        internal void Wait(Dictionary<string,string> waiting, string id, string reason) => Safe(() =>
        {
            if (seen.Count > 0 && !counts.ContainsKey("Eligible")) reason = "NoEligibleBranch";
            var key = selectionKey + "/" + reason + "/" + Counts + "/" + site + "/" + adults + "/" + total;
            if (waiting.TryGetValue(id, out var previous) && previous == key) return;
            if (blocker != null)
                Info("{=MP_ClanDevelopment_BranchBlocked}{RANK} Deferred because of {HERO}: {WHY}. No substitute branch. Tendency stays at 100.", selection, blocker, Label(reason));
            else if (selection != null)
                Info("{=MP_ClanDevelopment_PlanBlocked}{RANK} Members passed. Deferred: {WHY}. Selected holding: {SITE}. No substitution. Tendency stays at 100.", selection, Label(reason), site);
            else
                Info("{=MP_ClanDevelopment_TraceWait}Deferred: {WHY}, adults/total={POP}, unique households={N}, outcomes={COUNTS}, site={SITE}", Label(reason), adults + "/" + total, seen.Count, Counts, site);
            waiting[id] = key;
            foreach (var detail in details) detail();
        });

        /// <summary>Keep original assignments before native callbacks can remove them.</summary>
        internal void Start(ClanSplitPlan p) => Safe(() =>
        {
            governors.AddRange(p.Moving.Where(h => h.GovernorOf != null));
            int age = Campaign.Current.Models.AgeModel.HeroComesOfAge;
            Info("{=MP_ClanDevelopment_BranchReady}{RANK} Member and holding checks passed.", selection);
            Info("{=MP_ClanDevelopment_TraceStart}Creating {NEW}, root={ROOT}, founder={FOUNDER}, leader={LEADER}, heir={KEEP}, candidates={COUNTS}, holdings={FIEFS}, gift={SITE}, grant={GRANT}", p.Name, p.Root.Name, p.Founder.Name, p.Payer.Name, keep, Counts, p.Parent.Fiefs.Count, site, p.Gold);
            Info("{=MP_ClanDevelopment_TraceRoster}Adults={ADULTS}, minors={MINORS}, governors={GOV}, commanders={COMMAND}", Names(p.Moving.Where(h => h.Age >= age)), Names(p.Moving.Where(h => h.Age < age)),
                string.Join(", ", governors.Select(h => h.Name + "/" + h.GovernorOf.Settlement.Name).DefaultIfEmpty("-")),
                Names(p.Moving.Where(h => h.PartyBelongedTo?.LeaderHero == h)));
            foreach (var detail in details) detail();
        });

        /// <summary>Capture the actual protected heir, without repeating native heir scoring.</summary>
        internal void Heir(Hero hero) => Safe(() => keep = hero?.Name?.ToString() ?? "-");
        /// <summary>Keep the current person or relation pair for partial failures.</summary>
        internal void Processing(Hero a, Hero b = null) => Safe(() => Actor = a.Name + (b == null ? "" : "/" + b.Name));
        private string Removed => Names(governors.Where(h => h.GovernorOf == null));
        private string Balances(ClanSplitPlan p) => Format(
            "{=MP_ClanDevelopment_BalanceChanges}from {OLD} to {NEW} and from {START} to {END}",
            Before, p.Payer.Gold, Personal, p.Founder.Gold);
        private string Site(ClanSplitPlan p) => p.Gift == null ? None : site + " / " + LogNames.GetClanDisplayName(p.Gift.OwnerClan);
        private string Verified(ClanSplitPlan p) => Pairs + "/" + ((long)p.Adults * p.Remaining);

        /// <summary>Report membership only after both partitions have been validated.</summary>
        internal void Moved(ClanSplitPlan p, Clan child) => Safe(() =>
            Info("{=MP_ClanDevelopment_TraceMoved}Verified migration={SIZE}, governors removed={REMOVED}, native disband calls returned={COUNT}", p.Moving.Count(h => h.Clan == child) + "/" + p.Moving.Length, Removed, Calls));
        /// <summary>Report verified account deltas after gift and payment.</summary>
        internal void Assets(ClanSplitPlan p, Clan child, int paid) => Safe(() =>
            Info("{=MP_ClanDevelopment_TraceAssets}Created {NEW}, tier={TIER}, kingdom={KINGDOM}, site/owner={SITE}, planned={PLAN}, paid={AMOUNT}, balances={GOLD}", child.Name, child.Tier, child.Kingdom?.Name, Site(p), p.Gold, paid, Balances(p)));
        /// <summary>Called only after both tendency entries have been removed.</summary>
        internal void Done(ClanSplitPlan p) => Safe(() =>
            Info("{=MP_ClanDevelopment_TraceDone}Completed {NEW}, founder={FOUNDER}, branch adults={ADULTS}, total={SIZE}, parent adults={LEFT}, total={TOTAL}, gift={SITE}, balances={GOLD}, verified pairs={PAIRS}, relation={VALUE}, lineage={IDS}, tendencies=0/0", p.Name, p.Founder.Name, p.Adults, p.Moving.Length, p.Remaining, p.Staying.Length,
                site, Balances(p), Verified(p), Relation, p.Parent.StringId + " / " + p.Id));

        /// <summary>Log the exception independently of optional world reads, which may themselves fail.</summary>
        internal void Failed(ClanSplitPlan p, Clan child, string stage, Exception ex, ClanDevelopmentBehavior behavior)
        {
            Safe(() => ModLogger.FileError(header + " " + Format("{=MP_ClanDevelopment_TraceFailed}Stopped at {STAGE}, actor={ACTOR}, child={NEW}, ids={IDS}, error={ERROR}", Label(stage), Actor, p.Name,
                p.Parent.StringId + "/" + (child?.StringId ?? p.Id), ex)));
            Safe(() =>
            {
                var actual = child ?? Clan.All.FirstOrDefault(c => c.StringId == p.Id);
                behavior.TryGetSplitTendency(p.Parent, out var tendency);
                ModLogger.FileError(header + " " + Format("{=MP_ClanDevelopment_TraceState}Registered={REGISTERED}, leader={LEADER}, tier={TIER}, creation callback returned={EVENT}, kingdom={KINGDOM}, moved={MOVED}, governors removed={REMOVED}, gift/owner={SITE}, balances={GOLD}, verified pairs={PAIRS}, relation={VALUE}, lineage={LINK}, parent tendency={TENDENCY}", actual != null && Clan.All.Contains(actual),
                    actual?.Leader?.Name, actual?.Tier, Created, actual?.Kingdom?.Name,
                    Names(p.Moving.Where(h => actual != null && h.Clan == actual)), Removed, Site(p), Balances(p),
                    Verified(p), Relation, behavior.Lineages.TryGetParentClanId(p.Id, out _), tendency));
            });
        }

        /// <summary>Capture party identity before removing its leader. The campaign observer retains only pending parties and their original labels.</summary>
        internal void Watch(PartyObservation observation, Hero hero, MobileParty party) => Safe(() =>
            observation.Begin(header, hero, party));

        internal sealed class PartyObservation
        {
            private readonly Dictionary<MobileParty, (string Header, string Name)> pending =
                new Dictionary<MobileParty, (string, string)>();

            /// <summary>Transient listeners are owned by the campaign behavior, with no saved continuation.</summary>
            internal void Register()
            {
                CampaignEvents.OnPartyLeaderChangedEvent.AddNonSerializedListener(this, (p, old) => Report(p, "LeaderChanged"));
                CampaignEvents.OnPartyDisbandStartedEvent.AddNonSerializedListener(this, p => Report(p, "Started"));
                CampaignEvents.OnPartyDisbandCanceledEvent.AddNonSerializedListener(this, p => Report(p, "Canceled"));
                CampaignEvents.OnPartyDisbandedEvent.AddNonSerializedListener(this, (p, site) => Report(p, "Disbanded", true));
                CampaignEvents.MobilePartyDestroyed.AddNonSerializedListener(this, (p, source) => Report(p, "Destroyed", true));
            }

            /// <summary>Never carry delayed outcomes across session or save boundaries.</summary>
            internal void Clear() => pending.Clear();
            /// <summary>Retain the original leader name before native removal fires the first callback.</summary>
            internal void Begin(string prefix, Hero hero, MobileParty party)
            {
                pending[party] = (prefix, hero.Name + " / " + LogNames.GetDisplayName(party));
                Report(party, "Before");
            }

            /// <summary>Only an observed new leader or a terminal event establishes the outcome.</summary>
            internal void Report(MobileParty party, string phase, bool terminal = false)
            {
                if (party == null || !pending.TryGetValue(party, out var record)) return;
                try
                {
                    var leader = party.LeaderHero;
                    terminal |= phase == "LeaderChanged" && leader != null;
                    var roster = party.MemberRoster;
                    ModLogger.FileInfo(record.Header + " " + Format("{=MP_ClanDevelopment_TraceParty}Party phase={PHASE}, previous command={OLD}, clan={CLAN}, leader={LEADER}, troops={SIZE}, wounded={WOUNDED}, entries={ENTRIES}, army leader={ARMY}, partyId={ID}", Label(phase), record.Name,
                        LogNames.GetClanDisplayName(party.ActualClan), leader?.Name, roster?.TotalManCount, roster?.TotalWounded, roster?.Count,
                        party.Army?.LeaderParty?.LeaderHero?.Name, party.StringId));
                }
                catch (Exception) { /* Never interrupt native succession. */ }
                finally { if (terminal) pending.Remove(party); }
            }
        }
    }
}
