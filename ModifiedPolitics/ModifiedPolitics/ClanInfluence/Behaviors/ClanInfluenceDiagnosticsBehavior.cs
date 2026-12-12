// Campaign-scoped, non-persistent diagnostic observations. Native campaign behavior retains all influence mutation ownership.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedPolitics.ClanInfluence.Diagnostics;
using ModifiedPolitics.ClanInfluence.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;

namespace ModifiedPolitics.ClanInfluence.Behaviors
{
    internal sealed class ClanInfluenceDiagnosticsBehavior : CampaignBehaviorBase
    {
        private readonly Dictionary<Clan, InfluenceDecayObservation> _observations = new Dictionary<Clan, InfluenceDecayObservation>();
        private readonly Dictionary<Clan, string> _problems = new Dictionary<Clan, string>();
        private Kingdom _playerKingdom;
        internal static ClanInfluenceDiagnosticsBehavior Current => Campaign.Current?.GetCampaignBehavior<ClanInfluenceDiagnosticsBehavior>();

        public override void RegisterEvents()
        {
            CampaignEvents.DailyTickClanEvent.AddNonSerializedListener(this, Observe);
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.OnGameLoadFinishedEvent.AddNonSerializedListener(this, Clear);
        }

        /// <summary>Introduces no save keys, persisted policies, inventory history or type IDs.</summary>
        public override void SyncData(IDataStore dataStore) { }

        private void Clear() { _observations.Clear(); _problems.Clear(); _playerKingdom = null; }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            Clear();
            var model = Campaign.Current.Models.ClanPoliticsModel;
            if (model.GetType().GetMethod("CalculateInfluenceChange", new[] { typeof(Clan), typeof(bool) })?.DeclaringType != typeof(DefaultClanPoliticsModel))
                ClanInfluenceDiagnostics.UnsupportedModel(model.GetType());
        }

        private bool InPlayerKingdom(Clan clan)
        {
            var playerKingdom = Clan.PlayerClan?.Kingdom;
            if (_playerKingdom != playerKingdom) { Clear(); _playerKingdom = playerKingdom; }
            return clan != null && playerKingdom?.IsEliminated == false && ClanInfluenceDiagnostics.ShouldLog(clan.Kingdom, playerKingdom);
        }

        /// <summary>Deduplicates temporary-input and composition warnings without changing business execution.</summary>
        internal void ObserveProblem(Clan clan, string reason)
        {
            if (reason == null || reason == "NotApplicable" || reason == "ConfigurationNotReady" || !InPlayerKingdom(clan)) return;
            if (_problems.TryGetValue(clan, out var old) && old == reason) return;
            _problems[clan] = reason;
            ClanInfluenceDiagnostics.Problem(clan, reason);
        }

        /// <summary>Samples the same pure policy on the native daily event; event order is not interpreted as a completed deduction.</summary>
        private void Observe(Clan clan)
        {
            if (!InPlayerKingdom(clan)) return;
            foreach (var stale in _observations.Keys.Where(item => item.IsEliminated || item.Kingdom != _playerKingdom).ToArray()) _observations.Remove(stale);
            foreach (var stale in _problems.Keys.Where(item => item.IsEliminated || item.Kingdom != _playerKingdom).ToArray()) _problems.Remove(stale);
            if (!ClanInfluenceDecayModel.TryEvaluate(clan, out var evaluation, out var reason)) { ObserveProblem(clan, reason); return; }
            if (_problems.TryGetValue(clan, out var problem) && problem != "UnsupportedInfluenceComposition") _problems.Remove(clan);
            _observations.TryGetValue(clan, out var previous);
            string change = InfluenceDecayObservation.Change(previous, evaluation);
            if (change != null) ClanInfluenceDiagnostics.BandChanged(clan, evaluation, previous?.CurrentBand ?? 0, change);
            _observations[clan] = new InfluenceDecayObservation(evaluation);
        }
    }
}
