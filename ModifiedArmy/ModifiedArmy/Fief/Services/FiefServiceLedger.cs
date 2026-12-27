// Field service domain. Village batches own saved assignments. Rebuild retires
// legacy garrison identities without moving soldiers or restoring resident Hearth.
using ModifiedArmy.Recruitment.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using ModifiedArmy.Tool;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ModifiedArmy.Models.Fief
{
    /// <summary>Runtime index over save-owned village service batches.</summary>
    internal sealed class FiefServiceLedger
    {
        private readonly Dictionary<MobileParty, List<ServingDetachmentRef>> _index;
        private readonly HashSet<MobileParty> _blockedParties;

        public FiefServiceLedger(
            Dictionary<MobileParty, List<ServingDetachmentRef>> index,
            HashSet<MobileParty> blockedParties)
        {
            _index = index;
            _blockedParties = blockedParties;
        }

        public void Rebuild(IReadOnlyDictionary<Settlement, FiefPartyData> data)
        {
            _index.Clear();
            _blockedParties.Clear();
            Dictionary<string, VillageFiefData> batchOwners =
                new Dictionary<string, VillageFiefData>(
                    System.StringComparer.Ordinal);
            Dictionary<string, MobileParty> batchParties =
                new Dictionary<string, MobileParty>(
                    System.StringComparer.Ordinal);
            Dictionary<Settlement, HashSet<MobileParty>> partiesBySource =
                new Dictionary<Settlement, HashSet<MobileParty>>();
            foreach (var pair in data)
            foreach (VillageFiefData village in pair.Value?.Villages?.Values ??
                Enumerable.Empty<VillageFiefData>())
            {
                RetireGarrisonService(village);
                foreach (FiefServiceBatch batch in village?.ServiceBatches ??
                    Enumerable.Empty<FiefServiceBatch>())
                {
                    batch?.ResolveServingParty();
                    VillageFiefData existingOwner = null;
                    bool duplicate = batch != null &&
                        !string.IsNullOrEmpty(batch.BatchId) &&
                        batchOwners.TryGetValue(batch.BatchId,
                            out existingOwner);
                    if (batch == null || batch.SourceFief != pair.Key ||
                        batch.SourceVillage != village.VillageSettlement ||
                        string.IsNullOrEmpty(batch.BatchId) ||
                        duplicate)
                    {
                        ModLogger.Error(string.Format(
                            "Fief service source mismatch: holderFief={0}, holderVillage={1}, batch={2}, sourceFief={3}, sourceVillage={4}, duplicate={5}.",
                            pair.Key?.StringId ?? "unknown",
                            village?.VillageSettlement?.StringId ?? "unknown",
                            batch?.BatchId ?? "missing",
                            batch?.SourceFief?.StringId ?? "unknown",
                            batch?.SourceVillage?.StringId ?? "unknown",
                            duplicate));
                        continue;
                    }
                    batchOwners[batch.BatchId] = village;
                    batchParties[batch.BatchId] = batch.ServingParty;
                    if (batch.ServingParty == null || batch.IsEmpty())
                    {
                        string reason = batch.ServingParty == null
                            ? "MissingServingParty" : "EmptyServiceBatch";
                        ModLogger.FileError(string.Format(
                            "Invalid fief service batch skipped during index rebuild: " +
                            "sourceFief={0}, sourceFiefId={1}, sourceVillage={2}, " +
                            "sourceVillageId={3}, batchId={4}, reason={5}.",
                            pair.Key?.Name, pair.Key?.StringId,
                            village.VillageSettlement?.Name,
                            village.VillageSettlement?.StringId,
                            batch.BatchId, reason));
                        continue;
                    }
                    batch.Repair(batch.ServingParty);
                    Register(batch.SourceFief, batch.SourceVillage, batch);
                    if (batch.ServingParty.IsLordParty)
                    {
                        if (!partiesBySource.TryGetValue(batch.SourceFief,
                                out HashSet<MobileParty> sourceParties))
                            partiesBySource[batch.SourceFief] = sourceParties =
                                new HashSet<MobileParty>();
                        sourceParties.Add(batch.ServingParty);
                    }
                }
            }
            foreach (var conflict in partiesBySource.Where(item =>
                item.Value.Count > 1))
            {
                ModLogger.FileError(string.Format(
                    "Fief source has conflicting serving parties: " +
                    "sourceFief={0}, sourceFiefId={1}, parties={2}, " +
                    "reason=FiefSourceMultipleServingParties.",
                    conflict.Key?.Name, conflict.Key?.StringId,
                    string.Join(",", conflict.Value.OrderBy(party =>
                        party.StringId).Select(party => string.Format(
                            "{0}({1})", party.Name, party.StringId)))));
            }
        }

        /// <summary>
        /// Remove obsolete garrison identities before indexing. Preserve the
        /// markers needed by field parties if an old save has a deficit.
        /// Normal launch reconciliation handles unrelated marker mismatches.
        /// </summary>
        private static void RetireGarrisonService(VillageFiefData village)
        {
            if (village?.ServiceBatches == null) return;
            int retired = 0;
            for (int i = village.ServiceBatches.Count - 1; i >= 0; i--)
            {
                FiefServiceBatch batch = village.ServiceBatches[i];
                if (batch?.ResolveServingParty() != true || !batch.ServingParty.IsGarrison)
                    continue;
                retired += batch.GetTotalCount();
                village.ServiceBatches.RemoveAt(i);
            }
            if (retired == 0) return;
            int released = 0;
            if (village.TryGetRawServingCount(out int serving, out _))
                released = village.RemoveInvalidMobilization(
                    System.Math.Min(retired, village.MobilizedHearth - serving), false);
            if (RecruitmentLogFilter.ShouldLog(village.VillageSettlement?.OwnerClan))
                ModLogger.FileDebug(string.Format(
                    "Retired legacy garrison service at {0}, soldiers={1}, markersReleased={2}.",
                    village.VillageSettlement.Name, retired, released));
        }

        public void Register(Settlement source, Settlement sourceVillage,
            FiefServiceBatch batch)
        {
            if (source == null || sourceVillage == null ||
                batch?.ServingParty == null || batch.ServingParty.IsGarrison || batch.IsEmpty() ||
                batch.SourceFief != source ||
                batch.SourceVillage != sourceVillage) return;
            if (!_index.TryGetValue(batch.ServingParty, out var list))
                _index[batch.ServingParty] = list = new List<ServingDetachmentRef>();
            if (!list.Any(item => item.SourceFief == source &&
                item.SourceVillage == sourceVillage && item.Detachment == batch))
                list.Add(new ServingDetachmentRef(
                    batch.SourceFief, batch.SourceVillage, batch));
        }

        public void Unregister(Settlement source, Settlement sourceVillage,
            FiefServiceBatch batch)
        {
            MobileParty party = batch?.ServingParty;
            if (party == null || !_index.TryGetValue(party, out var list)) return;
            list.RemoveAll(item => item.SourceFief == source &&
                item.SourceVillage == sourceVillage && item.Detachment == batch);
            if (list.Count == 0) _index.Remove(party);
        }

        public List<ServingDetachmentRef> Get(MobileParty party) =>
            party != null && _index.TryGetValue(party, out var list)
                ? list.ToList() : new List<ServingDetachmentRef>();

        public bool Contains(Settlement source, Settlement sourceVillage,
            FiefServiceBatch batch)
        {
            MobileParty party = batch?.ServingParty;
            return party != null && _index.TryGetValue(party, out var list) &&
                list.Any(item => item.SourceFief == source &&
                    item.SourceVillage == sourceVillage &&
                    item.Detachment == batch);
        }
    }
}
