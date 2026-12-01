// Settlement recruitment weight owner. The original CLR behavior identity,
// professional record and SyncData key remain intact for existing saves;
// feudal records can join this same behavior without another event subscriber.
using ModifiedArmy.Recruitment.Preferences.Models;
using ModifiedArmy.Recruitment.Preferences.Diagnostics;
using ModifiedArmy.Models.Fief;
using ModifiedArmy.ForceManagement.Behaviors;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedArmy.Recruitment.Preferences.Behaviors
{
    public sealed class SettlementProfessionalPreferenceBehavior : CampaignBehaviorBase
    {
        public const int MaximumCustomWeight = 9;
        private Dictionary<string, SettlementProfessionalPreferenceRecord> _professionalRecords =
            new Dictionary<string, SettlementProfessionalPreferenceRecord>();
        private Dictionary<string, SettlementFiefPreferenceRecord> _fiefRecords =
            new Dictionary<string, SettlementFiefPreferenceRecord>();

        public override void RegisterEvents()
        {
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(
                this, OnSettlementOwnerChanged);
            CampaignEvents.OnClanChangedKingdomEvent.AddNonSerializedListener(
                this, OnClanChangedKingdom);
        }

        public override void SyncData(IDataStore dataStore)
        {
            dataStore.SyncData(
                "modifiedarmy_settlement_professional_preferences_v1", ref _professionalRecords);
            _professionalRecords ??= new Dictionary<string, SettlementProfessionalPreferenceRecord>();
            dataStore.SyncData("modifiedarmy_settlement_fief_preferences_v1", ref _fiefRecords);
            _fiefRecords ??= new Dictionary<string, SettlementFiefPreferenceRecord>();
        }

        /// <summary>Reads the effective instance weights without changing saved records.</summary>
        public IReadOnlyDictionary<string, int> GetFiefWeights(Settlement settlement)
        {
            if (settlement == null) return new Dictionary<string, int>();
            FiefPartyData data = Campaign.Current?.GetCampaignBehavior<FiefPartyManager>()?
                .GetFiefData(settlement);
            FiefPartyTemplate template = data?.GetFiefPartyTemplate();
            return template?.TroopEntries.ToDictionary(x => x.Troop.StringId,
                x => x.Weight, StringComparer.Ordinal) ??
                new Dictionary<string, int>();
        }

        /// <summary>
        /// Restores effective weights before village queries. Invalid saved keys
        /// receive current XML defaults; a corrupt all-zero record is discarded.
        /// </summary>
        internal IReadOnlyDictionary<string, int> ReconcileFiefWeights(
            Settlement settlement, FiefPartyTemplate template)
        {
            if (settlement?.IsFortification != true || template == null ||
                settlement.OwnerClan == null) return new Dictionary<string, int>();
            var defaults = template.GetTroopWeights(FiefWeightMode.Default);
            if (defaults.Count == 0 || defaults.Values.All(value => value == 0))
                throw new InvalidOperationException("Fief template lacks default weights: " + template.TemplateId);
            if (!_fiefRecords.TryGetValue(settlement.StringId, out var record))
            {
                ApplyRestoredFiefWeights(settlement, template, defaults);
                return defaults;
            }
            if (record == null || record.OwnerClanId != settlement.OwnerClan.StringId ||
                record.TemplateId != template.TemplateId ||
                record.SettlementId != settlement.StringId)
            {
                _fiefRecords.Remove(settlement.StringId);
                ApplyRestoredFiefWeights(settlement, template, defaults);
                return defaults;
            }
            var restored = defaults.ToDictionary(x => x.Key, x => x.Value,
                StringComparer.Ordinal);
            foreach (var pair in record.ActiveWeights ?? new Dictionary<string, int>())
                if (restored.ContainsKey(pair.Key) && pair.Value >= 0)
                    restored[pair.Key] = pair.Value;
            if (restored.Values.All(value => value == 0))
            {
                _fiefRecords.Remove(settlement.StringId);
                ApplyRestoredFiefWeights(settlement, template, defaults);
                return defaults;
            }
            if (!ApplyRestoredFiefWeights(settlement, template, restored))
                throw new InvalidOperationException("Fief weight restoration failed: " + settlement.Name);
            if (!restored.OrderBy(x => x.Key).SequenceEqual(
                (record.ActiveWeights ?? new Dictionary<string, int>()).OrderBy(x => x.Key)))
                record.ActiveWeights = restored;
            return restored;
        }

        /// <summary>Changes only differing runtime weights and clears village views if initialized.</summary>
        private static bool ApplyRestoredFiefWeights(Settlement settlement,
            FiefPartyTemplate template, IReadOnlyDictionary<string, int> weights)
        {
            if (template.TroopEntries.All(entry => weights.TryGetValue(
                entry.Troop.StringId, out int value) && value == entry.Weight))
                return true;
            FiefPartyData data = Campaign.Current?.GetCampaignBehavior<FiefPartyManager>()?
                .GetFiefData(settlement);
            return data?.IsRuntimeReady == true
                ? data.UpdateTroopWeights(weights)
                : template.TryUpdateTroopWeights(weights);
        }

        /// <summary>Commits a full XML preset to one ready player-owned settlement.</summary>
        public bool TrySetFiefWeights(Settlement settlement, FiefWeightMode mode, Clan actor)
        {
            FiefPartyManager manager = Campaign.Current?.GetCampaignBehavior<FiefPartyManager>();
            FiefPartyData candidate = settlement?.IsFortification == true
                ? manager?.GetFiefData(settlement) : null;
            FiefPartyTemplate candidateTemplate = candidate?.GetFiefPartyTemplate();
            if (settlement?.IsFortification != true || actor == null ||
                actor != Clan.PlayerClan || actor != settlement.OwnerClan)
                return RejectFiefWrite(settlement, candidateTemplate, mode, "InvalidOwnerOrSettlement");
            if (!Enum.IsDefined(typeof(FiefWeightMode), mode))
                return RejectFiefWrite(settlement, candidateTemplate, mode, "UnknownMode");
            if (!CampaignRecoveryCoordinator.CanMutateCampaignState() ||
                manager?.IsSessionReady != true || candidate?.IsRuntimeReady != true)
                return RejectFiefWrite(settlement, candidateTemplate, mode, "RuntimeNotReady");
            FiefPartyData data = candidate;
            FiefPartyTemplate template = data.GetFiefPartyTemplate();
            bool portFallback = settlement.IsTown && settlement.HasPort &&
                template?.TemplateId == settlement.Culture?.StringId + "_town";
            if (template == null || template.TemplateId != data.ExpectedTemplateId &&
                !portFallback)
                return RejectFiefWrite(settlement, template, mode, "TemplateChanged");
            var weights = template.GetTroopWeights(mode);
            if (weights.Count == 0 || weights.Values.All(value => value == 0))
                return RejectFiefWrite(settlement, template, mode, "InvalidPreset");
            var before = GetFiefWeights(settlement);
            var record = new SettlementFiefPreferenceRecord
            {
                SettlementId = settlement.StringId,
                OwnerClanId = settlement.OwnerClan.StringId,
                TemplateId = template.TemplateId,
                ActiveWeights = weights.ToDictionary(x => x.Key, x => x.Value)
            };
            try
            {
                if (!data.UpdateTroopWeights(weights))
                    return RejectFiefWrite(settlement, template, mode, "RuntimeUpdateRejected");
            }
            catch (Exception exception)
            {
                FiefPreferenceDiagnostics.Failed(settlement, template, mode, exception);
                throw;
            }
            _fiefRecords[settlement.StringId] = record;
            FiefPreferenceDiagnostics.Applied(settlement, template, mode,
                before, GetFiefWeights(settlement));
            return true;
        }

        private static bool RejectFiefWrite(Settlement settlement,
            FiefPartyTemplate template, FiefWeightMode mode, string reason)
        {
            FiefPreferenceDiagnostics.Rejected(settlement, template, mode, reason);
            return false;
        }

        /// <summary>
        /// Rebuilds the save-compatible record only when owner/template identity
        /// changes, then incrementally aligns eligible keys and normalizes legacy values.
        /// </summary>
        public IReadOnlyDictionary<string, int> ReconcileProfessionalWeights(Settlement settlement)
        {
            ProfessionalRecruitmentEligibilitySnapshot snapshot =
                ProfessionalRecruitmentEligibilityModel.Evaluate(settlement);
            if (snapshot?.Template == null || settlement?.OwnerClan == null)
                return new Dictionary<string, int>();
            string id = settlement.StringId;
            string owner = settlement.OwnerClan.StringId;
            string template = snapshot.Template.TemplateId;
            bool rebuild = !_professionalRecords.TryGetValue(id, out var record) || record == null ||
                record.OwnerClanId != owner || record.TemplateId != template;
            int beforeCount = record?.ActiveWeights?.Count ?? 0;
            if (rebuild)
                record = new SettlementProfessionalPreferenceRecord
                {
                    SettlementId = id, OwnerClanId = owner, TemplateId = template,
                    ActiveWeights = new Dictionary<string, int>()
                };
            record.ActiveWeights ??= new Dictionary<string, int>();
            var eligible = snapshot.EligibleEntries.ToDictionary(
                x => x.Troop.StringId, x => x, StringComparer.Ordinal);
            int removed = 0;
            foreach (string key in record.ActiveWeights.Keys.ToList())
                if (!eligible.ContainsKey(key))
                {
                    record.ActiveWeights.Remove(key);
                    removed++;
                }
            int added = 0;
            foreach (var pair in eligible)
                if (!record.ActiveWeights.ContainsKey(pair.Key))
                {
                    record.ActiveWeights[pair.Key] = NormalizeProfessionalWeight(pair.Value.Weight);
                    added++;
                }
            int normalized = 0;
            foreach (string key in record.ActiveWeights.Keys.ToList())
            {
                int value = record.ActiveWeights[key];
                int safeValue = NormalizeProfessionalWeight(value);
                if (safeValue == value) continue;
                record.ActiveWeights[key] = safeValue;
                normalized++;
            }
            _professionalRecords[id] = record;
            if (rebuild || added > 0 || removed > 0 || normalized > 0)
                ProfessionalPreferenceDiagnostics.LogReconciled(settlement,
                    rebuild ? "OwnerOrTemplateRebuild" : normalized > 0
                        ? "WeightRangeNormalized" : "EligibilityChanged",
                    beforeCount, record.ActiveWeights.Count, added, removed);
            return new Dictionary<string, int>(record.ActiveWeights);
        }

        /// <summary>
        /// Returns a read-safe eligible snapshot. Values are normalized even
        /// before campaign recovery has had an opportunity to persist migration.
        /// </summary>
        public IReadOnlyDictionary<string, int> GetProfessionalWeights(Settlement settlement)
        {
            var snapshot = ProfessionalRecruitmentEligibilityModel.Evaluate(settlement);
            if (snapshot?.Template == null) return new Dictionary<string, int>();
            if (_professionalRecords.TryGetValue(settlement.StringId, out var record) &&
                record?.OwnerClanId == settlement.OwnerClan?.StringId &&
                record.TemplateId == snapshot.Template.TemplateId)
            {
                var eligible = new HashSet<string>(snapshot.EligibleEntries
                    .Select(x => x.Troop.StringId), StringComparer.Ordinal);
                return (record.ActiveWeights ?? new Dictionary<string, int>())
                    .Where(x => eligible.Contains(x.Key))
                    .ToDictionary(x => x.Key, x => NormalizeProfessionalWeight(x.Value),
                        StringComparer.Ordinal);
            }
            return snapshot.EligibleEntries.ToDictionary(
                x => x.Troop.StringId, x => NormalizeProfessionalWeight(x.Weight),
                StringComparer.Ordinal);
        }

        /// <summary>
        /// Atomically replaces the complete eligible key set for the owning clan,
        /// then delegates offer cleanup to the existing production behavior.
        /// </summary>
        public bool TrySetProfessionalWeights(Settlement settlement,
            IReadOnlyDictionary<string, int> weights, Clan actor)
        {
            if (settlement?.OwnerClan == null || actor != settlement.OwnerClan ||
                weights == null)
            {
                ProfessionalPreferenceDiagnostics.LogWriteRejected(
                    settlement, "InvalidOwnerOrPayload");
                return false;
            }
            var current = ReconcileProfessionalWeights(settlement);
            if (weights.Count != current.Count || weights.Any(x =>
                !current.ContainsKey(x.Key) || x.Value != NormalizeProfessionalWeight(x.Value)))
            {
                ProfessionalPreferenceDiagnostics.LogWriteRejected(
                    settlement, "StaleEligibilityOrWeightOutOfRange");
                return false;
            }
            var record = _professionalRecords[settlement.StringId];
            record.ActiveWeights = weights.ToDictionary(x => x.Key, x => x.Value);
            Campaign.Current?.GetCampaignBehavior<
                ModifiedArmy.Recruitment.Pools.Behaviors.SettlementManpowerProductionBehavior>()?
                .FilterProfessionalOffers(settlement);
            return true;
        }

        public void RevalidateAfterCampaignRecovery()
        {
            foreach (Town town in Town.AllFiefs) ReconcileProfessionalWeights(town.Settlement);
            FiefPartyManager manager = Campaign.Current?.GetCampaignBehavior<FiefPartyManager>();
            if (manager == null) return;
            foreach (Town town in Town.AllFiefs)
            {
                FiefPartyData data = manager.GetFiefData(town.Settlement);
                if (data?.IsRuntimeReady == true)
                    ReconcileFiefWeights(town.Settlement, data.GetFiefPartyTemplate());
            }
        }

        /// <summary>
        /// Applies the single effective weight policy used by templates, old
        /// save records, production reads, and the presentation layer.
        /// </summary>
        internal static int NormalizeProfessionalWeight(int value) =>
            Math.Max(0, Math.Min(MaximumCustomWeight, value));

        private void OnSettlementOwnerChanged(Settlement settlement, bool openToClaim,
            Hero newOwner, Hero oldOwner, Hero capturer,
            ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            if (oldOwner?.Clan != null && oldOwner.Clan == newOwner?.Clan)
            {
                ReconcileProfessionalWeights(settlement);
                return;
            }
            if (settlement?.StringId != null)
            {
                _fiefRecords.Remove(settlement.StringId);
                FiefPartyData data = Campaign.Current?
                    .GetCampaignBehavior<FiefPartyManager>()?.GetFiefData(settlement);
                FiefPartyTemplate template = data?.GetFiefPartyTemplate();
                if (data?.IsRuntimeReady == true && template != null)
                    data.UpdateTroopWeights(template.GetTroopWeights(FiefWeightMode.Default));
            }
            if (settlement?.StringId != null) _professionalRecords.Remove(settlement.StringId);
            Campaign.Current?.GetCampaignBehavior<
                ModifiedArmy.Recruitment.Pools.Behaviors.SettlementManpowerProductionBehavior>()?
                .InvalidateProfessionalOffersForOwnershipChange(settlement);
        }

        private void OnClanChangedKingdom(Clan clan, Kingdom oldKingdom,
            Kingdom newKingdom, ChangeKingdomAction.ChangeKingdomActionDetail detail,
            bool showNotification)
        {
            foreach (Town town in clan?.Fiefs ?? Enumerable.Empty<Town>())
                ReconcileProfessionalWeights(town.Settlement);
        }
    }
}
