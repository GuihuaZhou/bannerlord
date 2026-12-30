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
        internal void Reset() => _summaries.Clear();
        internal void Forget(string id) => _summaries.Remove(id);

        internal static bool Allowed(string realm, string player, bool all) =>
            !string.IsNullOrEmpty(realm) && (all || realm == player);

        /// <summary>Shared file scope for both weekly bloc activity and fief meetings, including deferred payments.</summary>
        internal static bool Visible(Kingdom k) => Allowed(k?.StringId, Clan.PlayerClan?.Kingdom?.StringId,
            Settings.Instance?.LogAllKingdomBlocs != false);

        private static string T(string key, params string[] fields)
        {
            string template = key switch
            {
                "Entry" => "{=MP_PBV2_Entry}[Kingdom blocs] {TEXT}",
                "Unknown" => "{=MP_PBV2_Unknown}unknown",
                "PlayerFounded" => "{=MP_PBV2_PlayerFounded}{L} founded a faction in {K}.",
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
                "ValidationReset" => "{=MP_PBV2_ValidationReset}the campaign started with bloc reset enabled",
                "Alone" => "{=MP_PBV2_Alone}too few members",
                "Succession" => "{=MP_PBV2_Succession}royal succession",
                "RealmGone" => "{=MP_PBV2_RealmGone}kingdom destroyed",
                "Extinct" => "{=MP_PBV2_Extinct}clan destroyed",
                "Left" => "{=MP_PBV2_Left}changed allegiance",
                "Mercenary" => "{=MP_PBV2_Mercenary}mercenary service",
                "Failure" => "{=MP_PBV2_Failure}{K}: bloc processing failed. {ERROR}",
                "System" => "{=MP_PBV2_System}Campaign",
                "Kinship" => "{=MP_PBV2_Kinship}clan lineage",
                "Protection" => "{=MP_PBV2_Protection}protection",
                "Adults" => "{=MP_PBV2_Adults}adults",
                "Power" => "{=MP_PBV2_Power}power",
                "Culture" => "{=MP_PBV2_Culture}culture",
                "Ideology" => "{=MP_PBV2_Ideology}ideology",
                "Enemies" => "{=MP_PBV2_Enemies}enemies",
                "Geography" => "{=MP_PBV2_Geography}geography",
                "Diplomacy" => "{=MP_PBV2_Diplomacy}diplomacy",
                "Leadership" => "{=MP_PBV2_Leadership}leadership",
                "Resistance" => "{=MP_PBV2_Resistance}relationship resistance",
                "Threat" => "{=MP_PBV2_Threat}leadership threat",
                "RoyalBonus" => "{=MP_PBV2_RoyalBonus}royal advantage",
                "Expansion" => "{=MP_PBV2_Expansion}expansion factor",
                "IndependentShare" => "{=MP_PBV2_IndependentShare}independent power share",
                "Competition" => "{=MP_PBV2_Competition}resource competition",
                "Threshold" => "{=MP_PBV2_Threshold}required score",
                "Land" => "{=MP_PBV2_Land}land demand",
                "Ambition" => "{=MP_PBV2_Ambition}ambition",
                "Standing" => "{=MP_PBV2_Standing}standing",
                "Satisfaction" => "{=MP_PBV2_Satisfaction}satisfaction",
                "Week" => "{=MP_PBV2_Week}{K}, {TEXT}",
                "ClanDetail" => "{=MP_PBV2_ClanDetail}In {K}, {TEXT}",
                "Plus" => "{=MP_PBV2_Plus}adds {N} points",
                "Minus" => "{=MP_PBV2_Minus}deducts {N} points",
                "Flat" => "{=MP_PBV2_Flat}has no effect",
                "PowerDetail" => "{=MP_PBV2_PowerDetail}{A} draws {E} percentage points of national power from land, {I} from influence, {N} from adults and {G} from wealth.",
                "Temper" => "{=MP_PBV2_Temper}{A} has base ambition {B}. Calculation {C} {X}, valor {V} {Y}, age {AGE} {Z}. Final ambition is {S}.",
                "Beliefs" => "{=MP_PBV2_Beliefs}{A} has authority {R}. Authoritarian {A1} {P1}, oligarchic {A2} {P2}, egalitarian {A3} {P3}, culture {P4}.",
                "DemandParts" => "{=MP_PBV2_DemandParts}Land demand starts at 50%. Holding count changes this by {C} percentage points and holding value by {V}.",
                "DemandFull" => "{=MP_PBV2_DemandFull}Without land, demand is at its maximum.",
                "SeekParts" => "{=MP_PBV2_SeekParts}{A} starts at {B} points for seeking membership. Relative weakness {W}, satisfaction {S}, land demand {L}, noble autonomy {U}.",
                "CreateParts" => "{=MP_PBV2_CreateParts}Founding contributions are {B} from ambition, {P} from standing and {U} from autonomy.",
                "ForeignRules" => "{=MP_PBV2_ForeignRules}Against {K}, adjusted military strengths are {H} at home and {F} abroad. The target holds {V}% of combined fief value. {PACT}{PAY}",
                "Allied" => "{=MP_PBV2_Allied}The alliance {N}.",
                "Trading" => "{=MP_PBV2_Trading}The trade agreement {N}.",
                "Paying" => "{=MP_PBV2_Paying}Paying {D} per day {N}.",
                "Receiving" => "{=MP_PBV2_Receiving}Receiving {D} per day {N}.",
                "Disposition" => "{=MP_PBV2_Disposition}{A} has the following general adjustments to war attitudes. Culture {C}, valor {V}, mercy {M}.",
                "ForeignDetail" => "{=MP_PBV2_ForeignDetail}Against {K} the final score is {S}. Border holdings represent {E}% of clan value. Safety {B}, expansion {O}, military balance {M}.",
                "WeightLine" => "{=MP_PBV2_WeightLine}{N} has weight {W}% and relation {R}",
                "WeightDetail" => "{=MP_PBV2_WeightDetail}{A} excluded itself when reviewing the bloc led by {L}. {LIST}.",
                "SoftLimit" => "{=MP_PBV2_SoftLimit}The base expansion threshold is {T}%. At leader ambition {A} it is {R}%. The power contribution changes from {B} to {F} points.",
                "AdmitDetail" => "{=MP_PBV2_AdmitDetail}The applicant has {N} adults versus a mean of {M}. It holds {P}% of the two clans’ combined power. Ambition {A} produces a leadership threat of {H} with cost coefficient {C}.",
                "ProtectDetail" => "{=MP_PBV2_ProtectDetail}Bloc and leader contribute {B} and {L} protection points. Leadership {U}, charm {C}, tactics {T} and stewardship {S} give a weighted skill of {V} out of {F}.",
                "SharedFoes" => "{=MP_PBV2_SharedFoes}{A} and {B} both oppose {LIST}, accounting for {P}% of political power.",
                "Profile" => "{=MP_PBV2_Profile}{A} has {F} fiefs worth {V}, {N} adult nobles, {G} gold and {I} influence. Its share of political power is {P}%, or {R} times the average. Standing {S}, ambition {B}, satisfaction {D}, support for royal authority {T}, land demand {H}%.",
                "Attitudes" => "{=MP_PBV2_Attitudes}{A} assessed the following foreign targets. {LIST}.",
                "Foreign" => "{=MP_PBV2_Foreign}{K} favors {STANCE} at intensity {N} from raw score {S}",
                "Separator" => "{=MP_PBV2_Separator}, ",
                "SkipCooling" => "{=MP_PBV2_SkipCooling}{A} is still in its withdrawal cooldown and cannot apply or found a bloc this week.",
                "SkipData" => "{=MP_PBV2_SkipData}{A} did not participate because its leader was unavailable.",
                "Choice" => "{=MP_PBV2_Choice}{A} chose to {WHY}. Independence scored {I}, seeking membership scored {J}{F}.",
                "FoundScore" => "{=MP_PBV2_FoundScore}, founding a bloc scored {N}",
                "NoRoom" => "{=MP_PBV2_NoRoom}All {N} bloc seats are taken.",
                "LowTier" => "{=MP_PBV2_LowTier}Its tier is {N}. Tier {T} or higher is required.",
                "LowInfluence" => "{=MP_PBV2_LowInfluence}It has {N} influence and needs more than {T}.",
                "CannotCreate" => "{=MP_PBV2_CannotCreate}{A} cannot found a bloc this week. {WHY}",
                "Stay" => "{=MP_PBV2_Stay}{A} remained in the bloc led by {L}. {REL}",
                "Leave" => "{=MP_PBV2_Leave}{A} decided to leave the bloc led by {L} due to {WHY}. {REL}",
                "UnknownRelation" => "{=MP_PBV2_UnknownRelation}{A} could not assess the bloc led by {L}. Membership remains unchanged because {WHY}.",
                "Relation" => "{=MP_PBV2_Relation}The relation with the leader is {L} and with the bloc is {B}. Values below {T} are hostile.",
                "LeaderVeto" => "{=MP_PBV2_LeaderVeto}The relation with the leader is {L}, below the hostility threshold of {T}.",
                "InviteYes" => "{=MP_PBV2_InviteYes}{L} invited {A} to join forces.",
                "InviteNo" => "{=MP_PBV2_InviteNo}{L} did not invite {A} to join forces.",
                "JoinInvitationYes" => "{=MP_PBV2_JoinInvitationYes}{A} is willing to help {L} found a bloc.",
                "JoinInvitationNo" => "{=MP_PBV2_JoinInvitationNo}{A} declined the invitation from {L}.",
                "JoinYes" => "{=MP_PBV2_JoinYes}{A} is willing to join the bloc led by {L}.",
                "JoinNo" => "{=MP_PBV2_JoinNo}{A} does not want to join the bloc led by {L}.",
                "ConfirmYes" => "{=MP_PBV2_ConfirmYes}{L} agreed to admit {A} after reviewing the current roster.",
                "ConfirmNo" => "{=MP_PBV2_ConfirmNo}{L} declined to admit {A} after reviewing the current roster.",
                "PairPending" => "{=MP_PBV2_PairPending}{A} and {L} could not complete the {STAGE} assessment because {WHY}.",
                "VetoReason" => "{=MP_PBV2_VetoReason}The relationship check failed because the clan is {WHY}. {REL}",
                "JoinScore" => "{=MP_PBV2_JoinScore}Willingness to join scored {S}, with {T} required. {DIFF}",
                "AdmitScore" => "{=MP_PBV2_AdmitScore}Willingness to admit scored {S}, with {T} required. {DIFF}",
                "Short" => "{=MP_PBV2_Short}The score fell short by {N}.",
                "Gain" => "{=MP_PBV2_Gain}{NAME} added {N} points",
                "Loss" => "{=MP_PBV2_Loss}{NAME} deducted {N} points",
                "Breakdown" => "{=MP_PBV2_Breakdown}Score contributions were {LIST}.",
                "Pool" => "{=MP_PBV2_Pool}{A} accounts for {I}% of independent political power. Admitting it would give the bloc {P}% of kingdom power. The expansion multiplier is {E}.",
                "Lineage" => "{=MP_PBV2_Lineage}{A} and {B} share a lineage, separated by {D} parent links.",
                "Ranked" => "{=MP_PBV2_Ranked}{A} will apply in this order, listed by leader. {LIST}.",
                "NoTarget" => "{=MP_PBV2_NoTarget}{A} wanted to join a bloc but found no acceptable option this week.",
                "Retry" => "{=MP_PBV2_Retry}{A} could not join its previous choice and will next apply to {L}.",
                "NoMatch" => "{=MP_PBV2_NoMatch}{A} exhausted all choices and remains independent.",
                "LostSeat" => "{=MP_PBV2_LostSeat}{A} could not help {L} found a bloc because all seats were taken.",
                "LostFounder" => "{=MP_PBV2_LostFounder}{A} could not help {L} found a bloc because the founder is no longer eligible.",
                "LostTarget" => "{=MP_PBV2_LostTarget}{A} could no longer apply to {L} because the target changed.",
                "LostMember" => "{=MP_PBV2_LostMember}{A} could not complete the application to {L} because eligibility or membership changed.",
                "FailedWrite" => "{=MP_PBV2_FailedWrite}{L} agreed to admit {A}, but the final eligibility check failed. The roster did not change.",
                "FoundReport" => "{=MP_PBV2_FoundReport}{L} considered {N} potential partners, invited {I}, and received {R} willing responses. {WHY}",
                "NoPartners" => "{=MP_PBV2_NoPartners}No clans sought membership this week.",
                "NoneInvited" => "{=MP_PBV2_NoneInvited}No potential partner passed the invitation check.",
                "NoneAnswered" => "{=MP_PBV2_NoneAnswered}No one was willing to respond.",
                "OtherChoice" => "{=MP_PBV2_OtherChoice}All willing partners chose other blocs first.",
                "NoConfirmation" => "{=MP_PBV2_NoConfirmation}No partner completed confirmation.",
                "FormedWith" => "{=MP_PBV2_FormedWith}{A} responded first and the bloc was founded.",
                "WeeklyIntent" => "{=MP_PBV2_WeeklyIntent}Of {N} independent AI clans making decisions, {E} could found a bloc. {I} chose independence, {S} sought membership and {F} attempted to found a bloc.",
                "WeeklyResults" => "{=MP_PBV2_WeeklyResults}There were {I} invitations and {R} willing responses. {F} blocs were founded, {J} clans joined existing blocs, {W} withdrew and {D} blocs dissolved.",
                "WeeklyRoster" => "{=MP_PBV2_WeeklyRoster}At the end of the week, {N} of {M} bloc seats were occupied. Of {C} clans, {R} were royalists, {O} were in other blocs and {I} were independent, including {D} in cooldown.",
                "OneTarget" => "{=MP_PBV2_OneTarget}{A} chose only {L}.",
                "SameReview" => "{=MP_PBV2_SameReview}The score and contributing factors are unchanged from the invitation.",
                "Direct" => "{=MP_PBV2_Direct}Their mutual relation is {N}. Values below {T} are hostile.",
                "NoFiefs" => "{=MP_PBV2_NoFiefs}{A} has no fiefs, {N} adult nobles, {G} gold and {I} influence. Its political power is {P}% of the total and {R} times the average. Standing {S}, ambition {B}, satisfaction {D}, support for royal authority {T}, land demand {H}%.",
                "FirstKin" => "{=MP_PBV2_FirstKin}{A} and {B} are direct branches of the same lineage.",
                "SlotsTaken" => "{=MP_PBV2_SlotsTaken}All seats were taken before confirmation.",
                "Invalidated" => "{=MP_PBV2_Invalidated}Eligibility changed before confirmation.",
                "TinyGap" => "{=MP_PBV2_TinyGap}The unrounded score fell short by less than 0.0001 points.",
                "SkipRoyal" => "{=MP_PBV2_SkipRoyal}Weekly decisions are suspended until the ruling clan and royal bloc are confirmed.",
                "VacantDissolved" => "{=MP_PBV2_VacantDissolved}{K} lost its royal bloc while the throne was vacant. {WHY}.",
                "Vacated" => "{=MP_PBV2_Vacated}{A} stepped down from the royal bloc of {K}. {WHY}.",
                "VacantRemoved" => "{=MP_PBV2_VacantRemoved}{A} left the royal bloc of {K} during succession. {WHY}.",
                "JoinedRoyal" => "{=MP_PBV2_JoinedRoyal}{A} joined the royal bloc of {K} led by {L}.",
                "WithdrewRoyal" => "{=MP_PBV2_WithdrewRoyal}{A} left the royal bloc of {K} led by {L}. {WHY}. Cooldown lasts {W} weeks.",
                "Friends" => "{=MP_PBV2_Friends}common friends",
                "Rivalries" => "{=MP_PBV2_Rivalries}conflicting loyalties",
                "Friend" => "{=MP_PBV2_Friend}friend {A} with relation {R}",
                "Enemy" => "{=MP_PBV2_Enemy}enemy {A} with relation {R}",
                "Neutral" => "{=MP_PBV2_Neutral}neutral",
                "War" => "{=MP_PBV2_War}war",
                "Peace" => "{=MP_PBV2_Peace}peace",
                "RankScore" => "{=MP_PBV2_RankScore}{L} with {N} points",
                "WeeklyFlow" => "{=MP_PBV2_WeeklyFlow}Of {N} target assessments, {V} failed relations, {U} lacked data, {B} fell short and {P} passed. Leaders approved {A} of {C} reviews. {X} clans had no target and {F} exhausted their applications.",
                "Network" => "{=MP_PBV2_Network}Relations above {H} indicate friendship and below {L} indicate enmity. There are {F} friendly pairs, {E} hostile pairs, {O} ordinary pairs and {M} unknown pairs.",
                "ClanCulture" => "{=MP_PBV2_ClanCulture}The clan belongs to the {C} culture.",
                "Contacts" => "{=MP_PBV2_Contacts}{A} has the following ties. {LIST}.",
                "Voice" => "{=MP_PBV2_Voice}{A} holds {W}%",
                "Voices" => "{=MP_PBV2_Voices}{L} leads a bloc with {P}% of national power. Voting weights use exponent {E} and leader multiplier {M}. {LIST}.",
                "JoinPair" => "{=MP_PBV2_JoinPair}{A} considers {B} with relation {R} and weight {W}%. Points before weighting follow. {PARTS}",
                "AdmitPair" => "{=MP_PBV2_AdmitPair}{B} evaluates {A} personally with relation {R}. {PARTS}",
                "PairNetwork" => "{=MP_PBV2_PairNetwork}{A} and {B} share enemies with {E}% of power and friends with {F}%. Conflicting loyalties cover {X}%. {U} third-party relations were unavailable.",
                "PairDiplomacy" => "{=MP_PBV2_PairDiplomacy}They disagree on {X} kingdoms, agree on {F} and have a neutral side for {N}. {MODE} has strength {S}.",
                "Disagree" => "{=MP_PBV2_Disagree}only disagreements count",
                "Agree" => "{=MP_PBV2_Agree}consensus counts",
                "NoPosition" => "{=MP_PBV2_NoPosition}neither position counts",
                "Third" => "{=MP_PBV2_Third}{C} with respective relations {L} and {R} and power {P}%",
                "SharedTies" => "{=MP_PBV2_SharedTies}{A} and {B} have these {TYPE}. {LIST}.",
                "CompareTarget" => "{=MP_PBV2_CompareTarget}{K} at {S}",
                "Counted" => "{=MP_PBV2_Counted}For {A} and {B}, {MODE}. {LIST}.",
                "DiplomaticInputs" => "{=MP_PBV2_DiplomaticInputs}{A} weighed these foreign interests. {LIST}",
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

        /// <summary>During succession the original royal seat can legally have no leader.</summary>
        internal static string EventKey(BlocChange row, string ruler)
        {
            if (row.Kind == Change.Founded && row.Clan == row.Leader) return "PlayerFounded";
            if (row.Leader == null && row.Kind == Change.Dissolved) return "VacantDissolved";
            if (row.Kind == Change.Removed)
            {
                if (row.Clan == row.Leader) return "Vacated";
                if (row.Leader == null) return "VacantRemoved";
            }
            if (row.Leader == ruler && row.Kind == Change.Joined) return "JoinedRoyal";
            if (row.Leader == ruler && row.Kind == Change.Withdrew) return "WithdrewRoyal";
            return row.Kind.ToString();
        }

        /// <summary>Record explicit offers only, never slider motion. Logging cannot replay a native transfer.</summary>
        internal static void Invitation(Clan target, Hero payer, Hero recipient, int amount,
            int before, int receivedBefore, InviteResult outcome)
        {
            try
            {
                if (target?.Kingdom == null || target.Kingdom != Clan.PlayerClan?.Kingdom) return;
                ModLogger.FileInfo($"[Bloc] {payer.Name} ({payer.Clan?.Name}) invited {target.Name} ({recipient?.Name}) " +
                    $"in {target.Kingdom.Name}. result={outcome} offer={amount} payer={before}->{payer.Gold} " +
                    $"recipient={receivedBefore}->{recipient?.Gold}");
            }
            catch (Exception ex) { Error(target?.Kingdom, ex); }
        }

        /// <summary>Write only completed mutations. Foreign kingdoms never reach notification APIs.</summary>
        internal void Flush(PoliticalBlocService store)
        {
            foreach (var row in store.Drain())
            {
                try
                {
                    var k = Kingdom.All.FirstOrDefault(x => x.StringId == row.Realm);
                    if (!Visible(k)) continue;
                    string key = EventKey(row, k.RulingClan?.StringId);
                    string text = Line(T(key, "K", k.Name.ToString(), "A", Name(row.Clan),
                        "L", Name(row.Leader), "WHY", T(row.Reason ?? "Unknown"), "W", N(row.Weeks)));
                    if (row.Reason == "Cleanup") ModLogger.FileWarn(text);
                    else ModLogger.FileInfo(text);
                }
                catch (Exception ex) { Error(null, ex); }
            }
        }

        /// <summary>All high-frequency records share one scope, MCM and file-level check per realm week.</summary>
        internal BlocWeekDiagnostics BeginWeek(Kingdom k)
        {
            try
            {
                if (Settings.Instance?.LogBlocDecisionDetails != true || !Visible(k) ||
                    !ModLogger.CanWriteToFile(LogLevel.Debug)) return null;
                var names = new Dictionary<string, string>();
                string ClanName(string id)
                {
                    if (!names.TryGetValue(id, out string name)) names[id] = name = Name(id);
                    return name;
                }
                string Country(string id) => Kingdom.All.FirstOrDefault(x => x.StringId == id)?.Name?.ToString();
                return new BlocWeekDiagnostics(T, ClanName, Country, k.Name.ToString(),
                    text => ModLogger.FileDebug(Line(text)),
                    ex => Error(k, ex), Settings.Instance?.LogBlocCalculations == true);
            }
            catch (Exception ex) { Error(k, ex); return null; }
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
