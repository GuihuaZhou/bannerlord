// Campaign-scoped fertility diagnostics only; introduces no pregnancy scheduler or save keys.
using System;
using System.Collections.Generic;
using ModifiedFamily.Pregnancy.Diagnostics;
using ModifiedFamily.Pregnancy.Patches;
using TaleWorlds.CampaignSystem;
namespace ModifiedFamily.Pregnancy.Behaviors
{
    internal sealed class PregnancyDiagnosticsBehavior : CampaignBehaviorBase
    {
        private readonly Dictionary<Hero, string> _calculations = new Dictionary<Hero, string>();
        private readonly HashSet<string> _systemProblems = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _inputProblems = new Dictionary<string, string>(StringComparer.Ordinal);
        internal static PregnancyDiagnosticsBehavior Current => TaleWorlds.CampaignSystem.Campaign.Current?.GetCampaignBehavior<PregnancyDiagnosticsBehavior>();

        /// <summary>Lifecycle checks never calculate chances or create pregnancies.</summary>
        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.OnGameLoadFinishedEvent.AddNonSerializedListener(this, ClearRuntime);
        }
        /// <summary>Fertility migration has no persisted state or save identity changes.</summary>
        public override void SyncData(IDataStore store) { }
        /// <summary>Clear transient diagnostics at the existing load/session boundary; no persisted fields.</summary>
        private void ClearRuntime()
        {
            _systemProblems.Clear(); _inputProblems.Clear(); _calculations.Clear();
        }
        /// <summary>Only discrete input changes trigger file output; age drift and random rolls never do.</summary>
        internal void ReportCalculation(Hero mother, Hero spouse, float age, int total, int common, bool virile, float bonus, float chance)
        {
            try
            {
                if (!PregnancyDiagnostics.ShouldLog(mother.Clan) || (mother != Hero.MainHero && spouse != Hero.MainHero)) return;
                string signature = spouse.StringId + "|" + total + "|" + common + "|" + virile + "|" + bonus;
                if (_calculations.TryGetValue(mother, out var old) && old == signature) return;
                _calculations[mother] = signature;
                PregnancyDiagnostics.Calculation(mother, spouse, age, total, common, virile ? bonus : 0, chance);
            }
            catch (Exception) { /* Diagnostics cannot replace a computed result. */ }
        }
        private void OnSessionLaunched(CampaignGameStarter starter)
        { ClearRuntime(); if (NativePregnancyChancePatch.CheckCompatibility()) PregnancyDiagnostics.Enabled(); }

        /// <summary>System compatibility failures are emitted once per campaign lifecycle.</summary>
        internal void ReportSystem(string reason)
        { if (_systemProblems.Add(reason)) PregnancyDiagnostics.SystemProblem(reason); }

        /// <summary>Unavailable native inputs are deduplicated by hero and reason within the player's kingdom.</summary>
        internal void ReportInput(Clan clan, Hero hero, string reason)
        {
            try
            {
                if (!PregnancyDiagnostics.ShouldLog(clan)) return;
                string key = hero == null ? "Clan:" + clan.StringId : "Hero:" + hero.StringId;
                if (_inputProblems.TryGetValue(key, out var old) && old == reason) return;
                _inputProblems[key] = reason; PregnancyDiagnostics.Problem(clan, hero, reason);
            }
            catch (Exception) { /* Diagnostics cannot turn temporary object incompleteness into a campaign exception. */ }
        }
        /// <summary>A successful read allows a later independent failure to be reported once again.</summary>
        internal void ClearInput(Clan clan, Hero hero)
        { if (clan != null) _inputProblems.Remove(hero == null ? "Clan:" + clan.StringId : "Hero:" + hero.StringId); }
    }
}
