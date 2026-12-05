// Eligibility diagnostics own no campaign state; routine rejection output is disabled by user request.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using ModifiedArmy.Army.Services;
using ModifiedArmy.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Localization;

namespace ModifiedArmy.Army.Diagnostics
{
    internal sealed class MarshalArmyEligibilityTrace
    {
        private static int _callIndex;
        private static int _modelActiveLogged;
        [ThreadStatic]
        private static EligibilityResult _completedResult;


        private MarshalArmyEligibilityTrace(MobileParty party, bool enabled, bool detailed, string traceId, string sampleKey)
        {
            Party = party;
            Enabled = enabled;
            Detailed = detailed;
            TraceId = traceId;
            SampleKey = sampleKey;
        }

        internal MobileParty Party { get; }
        internal bool Enabled { get; }
        internal bool Detailed { get; }
        internal string TraceId { get; }
        private string SampleKey { get; }

        internal static MarshalArmyEligibilityTrace Begin(MobileParty party)
        {
            _completedResult = null;
            return new MarshalArmyEligibilityTrace(party, true, false,
                System.Threading.Interlocked.Increment(ref _callIndex).ToString(), null);
        }

        internal void Entry(string modelName)
        {
            if (!Enabled) return;
            /* Logging optimization: Write("phase=ENTRY traceId=" + TraceId + " model=" + modelName +
                  " kingdom=" + DescribeKingdom(Party?.MapFaction as Kingdom) +
                  " hero=" + DescribeHero(Party?.LeaderHero) + " party=" + DescribeParty(Party)); */;
        }

        internal void Gate(string stage, string reason, string values)
        {
            if (!Enabled) return;
            /* Logging optimization: Write("phase=" + stage + " traceId=" + TraceId + " reasonCode=" + reason + " " + values); */;
        }

        internal void Candidate(MobileParty candidate, bool accepted, string reason, string values)
        {
            // Routine candidate diagnostics intentionally disabled; no cross-call cache.
            /* Logging optimization: Write("phase=CANDIDATE reasonCode=" + reason + " " + values); */;
        }

        internal void Result(bool result, string reason, int beforeClear, int returned)
        {
            _completedResult = new EligibilityResult
            {
                PartyId = Party?.StringId,
                TraceId = TraceId,
                DayIndex = (int)CampaignTime.Now.ToDays,
                Result = result,
                ReasonCode = reason ?? "Unknown",
                CandidatesBeforeClear = beforeClear,
                CandidatesReturned = returned
            };
            if (!Enabled && result) return;
            /* Logging optimization: Write("phase=RESULT path=ArmyEligibility traceId=" + TraceId + " result=" + result +
                  " reasonCode=" + reason + " candidatesBeforeClear=" + beforeClear +
                  " candidatesReturned=" + returned + " omittedCandidateDetails=" +
                  Math.Max(0, _candidateObservations - _candidateLines)); */;
        }

        /// <summary>Retains the diagnostic hook; routine strength rejection output is disabled by request.</summary>
        internal void SiegeStrengthRejected(int candidates, float strength, float threshold)
        {
            /* Routine strength rejection diagnostics disabled by user request to prevent log flooding.
            if (!ModLogger.IsEnabled(LogLevel.Debug)) return;
            var text = new TextObject("{=MA_LogSiegeRejected}[Army eligibility] {KINGDOM}: {LEADER} cannot create an army; candidates={CANDIDATES}, siege strength={STRENGTH}, required={THRESHOLD}. TraceId={TRACE_ID}.");
            text.SetTextVariable("KINGDOM", (Party?.MapFaction as Kingdom)?.Name ?? TextObject.GetEmpty());
            text.SetTextVariable("LEADER", Party?.LeaderHero?.Name ?? Party?.Name ?? TextObject.GetEmpty());
            text.SetTextVariable("CANDIDATES", candidates);
            text.SetTextVariable("STRENGTH", strength.ToString("0.##"));
            text.SetTextVariable("THRESHOLD", threshold.ToString("0.##"));
            text.SetTextVariable("TRACE_ID", TraceId);
            ModLogger.Debug(text.ToString());
            */
        }

        internal static bool TryConsumeResult(
            MobileParty party, out string reasonCode, out string modelTraceId,
            out int beforeClear, out int returned)
        {
            EligibilityResult result = _completedResult;
            _completedResult = null;
            bool matches = result != null && party != null &&
                string.Equals(result.PartyId, party.StringId,
                    StringComparison.Ordinal) &&
                result.DayIndex == (int)CampaignTime.Now.ToDays;
            reasonCode = matches ? result.ReasonCode : "UninstrumentedModel";
            modelTraceId = matches ? result.TraceId : "none";
            beforeClear = matches ? result.CandidatesBeforeClear : -1;
            returned = matches ? result.CandidatesReturned : -1;
            return matches;
        }

        private sealed class EligibilityResult
        {
            public string PartyId { get; set; }
            public string TraceId { get; set; }
            public int DayIndex { get; set; }
            public bool Result { get; set; }
            public string ReasonCode { get; set; }
            public int CandidatesBeforeClear { get; set; }
            public int CandidatesReturned { get; set; }
        }

        internal static void Audit(string values) { /* Routine audit output disabled. */ }

        internal static void ModelActive(MobileParty party)
        {
            if (System.Threading.Interlocked.Exchange(ref _modelActiveLogged, 1) != 0) return;
            /* Logging optimization: Write("phase=MODEL_ACTIVE model=" +
                  typeof(ModifiedArmy.Army.Models.DiagnosticArmyManagementCalculationModel).FullName +
                  " party=" + DescribeParty(party)); */;
        }

        internal static void AuditRuntimeModelChain()
        {
            try
            {
                AuditChain("ARMY_MANAGEMENT",
                    Campaign.Current?.Models?.ArmyManagementCalculationModel,
                    typeof(ModifiedArmy.Army.Models
                        .DiagnosticArmyManagementCalculationModel));
                AuditChain("TARGET_SCORE",
                    Campaign.Current?.Models?.TargetScoreCalculatingModel,
                    typeof(ModifiedArmy.Army.Models
                        .DiagnosticTargetScoreCalculatingModel));
                Audit("phase=AUTHORITY_PROVIDER provider=" +
                    ArmyAuthorityProviderRegistry.ProviderTypeName +
                    " fallback=" +
                    (ArmyAuthorityProviderRegistry.ProviderTypeName == "none"
                        ? "VANILLA_AUTHORITY" : "REGISTERED_POLICY"));
                AuditModelPatch(typeof(DefaultArmyManagementCalculationModel),
                    nameof(DefaultArmyManagementCalculationModel.CanLordCreateArmy));
                AuditModelPatch(typeof(DefaultTargetScoreCalculatingModel),
                    nameof(DefaultTargetScoreCalculatingModel
                        .GetTargetScoreForFaction));
            }
            catch (Exception exception)
            {
                ModLogger.FileError("Army model audit failed: " + exception);
            }
        }

        private static void AuditChain(
            string kind, object current, Type expectedType)
        {
            var names = new List<string>();
            var seen = new HashSet<object>();
            bool cycle = false;
            for (int depth = 0; current != null && depth < 12; depth++)
            {
                if (!seen.Add(current)) { cycle = true; break; }
                names.Add(current.GetType().FullName);
                PropertyInfo property = current.GetType().GetProperty(
                    "BaseModel", BindingFlags.Instance | BindingFlags.Public |
                    BindingFlags.NonPublic);
                current = property?.GetValue(current);
            }
            Audit("phase=MODEL_CHAIN kind=" + kind +
                " activeModel=" + (names.FirstOrDefault() ?? "none") +
                " chain=\"" + string.Join(" -> ", names) + "\" depth=" +
                names.Count + " cycleDetected=" + cycle +
                " diagnosticPresent=" + names.Contains(expectedType.FullName) +
                " navalPresent=" + names.Any(item => item?.Contains(
                    "NavalDLC") == true));
        }

        private static void AuditModelPatch(Type type, string methodName)
        {
            MethodInfo method = AccessTools.Method(type, methodName);
            HarmonyLib.Patches patches = method == null
                ? null
                : Harmony.GetPatchInfo(method);
            string owners = patches == null ? "none" : string.Join(",",
                patches.Owners.Where(owner => owner == "com.mod.ModifiedArmy" ||
                    owner == "com.mod.ModifiedPolitics"));
            Audit("phase=MODEL_PATCH_AUDIT target=" + type.FullName + "." +
                methodName + " armyPoliticsPatchOwners=" +
                (string.IsNullOrEmpty(owners) ? "none" : owners));
        }

        internal static string F(float value) => value.ToString("0.000", CultureInfo.InvariantCulture);

        internal static string DescribeParty(MobileParty party) => party == null ? "none" :
            Quote(party.Name?.ToString()) + "(" + (party.StringId ?? "none") + ")";
        private static string DescribeHero(Hero hero) => hero == null ? "none" :
            Quote(hero.Name?.ToString()) + "(" + (hero.StringId ?? "none") + ")";
        private static string DescribeKingdom(Kingdom kingdom) => kingdom == null ? "none" :
            Quote(kingdom.Name?.ToString()) + "(" + (kingdom.StringId ?? "none") + ")";
        private static string Quote(string value) => "\"" + (value ?? "unknown").Replace("\"", "'") + "\"";

        private static void Write(string fields)
        {
            try
            {
                string prefix = new TextObject(
                    "{=MP_ArmyEligibilityModelPrefix}[ModifiedArmy][Army eligibility model]").ToString();
                string map = new TextObject(
                    "{=MP_ArmyEligibilityFieldMap}phase=phase|traceId=traceId|model=model|kingdom=kingdom|hero=hero|party=party|candidate=candidate|leader=leader|clan=clan|result=result|reasonCode=reasonCode|influence=influence|foodDays=foodDays|threshold=threshold|partyRatio=partyRatio|distance=distance|maximum=maximum|influenceCost=influenceCost|estimatedStrength=estimatedStrength|score=score|candidateCountBeforeStrengthCheck=candidateCountBeforeStrengthCheck|leaderSiegeStrength=leaderSiegeStrength|candidatesSiegeStrength=candidatesSiegeStrength|totalSiegeStrength=totalSiegeStrength|strengthThreshold=strengthThreshold|candidatesBeforeClear=candidatesBeforeClear|candidatesReturned=candidatesReturned|eligibleBeforeSort=eligibleBeforeSort|kingdomWarPartyCount=kingdomWarPartyCount|existingArmyPartyCount=existingArmyPartyCount|maxNewMembers=maxNewMembers|afterTruncationCount=afterTruncationCount|removedCandidateIds=removedCandidateIds|sortedCandidates=sortedCandidates|omitted=omitted|omittedCandidateDetails=omittedCandidateDetails").ToString();
                string localized = fields ?? string.Empty;
                foreach (string pair in map.Split('|'))
                {
                    int separator = pair.IndexOf('=');
                    if (separator <= 0) continue;
                    localized = localized.Replace(pair.Substring(0, separator) + "=",
                        pair.Substring(separator + 1) + "=");
                }
                ModLogger.FileDebug(prefix + " " + localized);
            }
            catch
            {
                // File diagnostics must not affect native eligibility execution.
            }
        }
    }
}
