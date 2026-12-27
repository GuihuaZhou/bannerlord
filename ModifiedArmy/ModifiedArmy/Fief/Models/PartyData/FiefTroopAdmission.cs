// Feudal troop admission: FiefPartyData is the sole writer for genuinely new
// village supply obligations. Existing service/return state transitions remain
// owned by their established workflows and preserve save identities.
using System;
using System.Collections.Generic;
using System.Linq;
using ModifiedArmy.Recruitment.Models;
using ModifiedArmy.common;
using ModifiedArmy.Recruitment.Pools.Behaviors;
using ModifiedArmy.Recruitment.Diagnostics;
using ModifiedArmy.Recruitment.Pools.Models;
using ModifiedArmy.Tool;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ModifiedArmy.Models.Fief
{
    /// <summary>Destination for a genuinely new village supply obligation.</summary>
    internal enum FiefTroopAdmissionDestination
    {
        Ready,
        Cooling,
        Serving,
        SettlementCooling
    }

    /// <summary>Read-only supply decision for one troop type in one village.</summary>
    internal readonly struct FiefTroopAdmissionDecision
    {
        internal TroopProductionEntry Branch { get; }
        internal int UnitCost { get; }
        internal int FreeHearth { get; }
        internal int BranchHearth { get; }
        internal string ReasonCode { get; }
        internal int Capacity => UnitCost > 0
            ? Math.Max(0, Math.Min(FreeHearth, BranchHearth) / UnitCost) : 0;
        internal bool CanAdd => Capacity > 0;

        internal FiefTroopAdmissionDecision(string reason,
            TroopProductionEntry branch = null, int cost = 0,
            int freeHearth = 0, int branchHearth = 0)
        {
            Branch = branch;
            UnitCost = cost;
            FreeHearth = freeHearth;
            BranchHearth = branchHearth;
            ReasonCode = reason ?? (Math.Min(freeHearth, branchHearth) >= cost
                ? "Accepted" : "HearthCapacityUnavailable");
        }
    }

    /// <summary>
    /// Temporary reservations for a single village during one planning or
    /// validation pass. Mixed tiers can compete for the same branch.
    /// </summary>
    internal sealed class FiefAdmissionReservations
    {
        private readonly Dictionary<TroopProductionEntry, int> _byBranch = new();
        internal int Total { get; private set; }

        internal int Capacity(FiefTroopAdmissionDecision decision)
        {
            if (!decision.CanAdd) return 0;
            _byBranch.TryGetValue(decision.Branch, out int used);
            return Math.Max(0, Math.Min(decision.FreeHearth - Total,
                decision.BranchHearth - used) / decision.UnitCost);
        }

        internal bool TryReserve(FiefTroopAdmissionDecision decision, int count)
        {
            if (count <= 0 || count > Capacity(decision)) return false;
            int cost = checked(count * decision.UnitCost);
            _byBranch.TryGetValue(decision.Branch, out int used);
            _byBranch[decision.Branch] = used + cost;
            Total += cost;
            return true;
        }
    }

    /// <summary>Observed result of one live, non-persistent admission attempt.</summary>
    internal sealed class FiefTroopAdmissionResult
    {
        public int AddedCount { get; internal set; }
        public string ReasonCode { get; internal set; }
        public Settlement Village { get; internal set; }
        public CharacterObject Troop { get; internal set; }
        public CharacterObject BranchRoot { get; internal set; }
    }

    public partial class FiefPartyData
    {
        /// <summary>
        /// Finds the first current village that can support the whole request.
        /// Does not reserve supply or mutate a roster. Party permissions are
        /// validated when registering an actual serving batch.
        /// </summary>
        internal bool CanAddFeudalTroop(CharacterObject troop,
            out Settlement sourceVillage, int count = 1,
            FiefTroopAdmissionDestination destination = FiefTroopAdmissionDestination.Ready)
        {
            sourceVillage = null;
            if (troop == null || count <= 0 || !IsRuntimeReady) return false;
            foreach (var village in OrderedVillages(null))
            {
                if (EvaluateFeudalTroopAdmission(village.VillageSettlement,
                    troop, destination).Capacity < count) continue;
                sourceVillage = village.VillageSettlement;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Adds one soldier by default without requiring a caller to pick a
        /// village. Never spreads a single request across multiple villages.
        /// </summary>
        internal FiefTroopAdmissionResult TryAddFeudalTroops(
            CharacterObject troop, int requestedCount = 1,
            FiefTroopAdmissionDestination destination = FiefTroopAdmissionDestination.Ready,
            MobileParty sourceParty = null, int requestedWounded = 0,
            TroopRoster settlementRoster = null)
        {
            if (!CanAddFeudalTroop(troop, out Settlement village,
                requestedCount, destination))
                return new FiefTroopAdmissionResult
                {
                    Troop = troop,
                    ReasonCode = "NoEligibleVillage"
                };
            return TryAddFeudalTroops(village, troop, requestedCount,
                destination, sourceParty, requestedWounded, settlementRoster);
        }

        /// <summary>
        /// All new admissions, including garrison and prison transfers,
        /// require an unlocked production root. Only ordinary returns use
        /// the less restrictive cooling policy.
        /// </summary>
        internal FiefTroopAdmissionDecision EvaluateFeudalTroopAdmission(
            Settlement sourceVillage, CharacterObject troop,
            FiefTroopAdmissionDestination destination = FiefTroopAdmissionDestination.Ready)
        {
            VillageFiefData village = GetVillageData(sourceVillage);
            if (!IsRuntimeReady || village == null || village.RecoveryRequired ||
                !IsCurrentVillage(sourceVillage) || troop == null || troop.IsHero ||
                _fiefPartyTemplate == null)
                return new("InvalidRequest");
            if (!_fiefPartyTemplate.IsEnableTroop(troop) ||
                !_fiefPartyTemplate.TryGetSupplyBranch(troop, out var branch))
                return new("SupplyBranchUnavailable");
            if ((destination == FiefTroopAdmissionDestination.Serving ||
                 destination == FiefTroopAdmissionDestination.SettlementCooling) &&
                RecruitmentTroopEligibilityPolicy.IsBanditTroop(troop))
                return new("BanditTroop", branch);
            if (destination != FiefTroopAdmissionDestination.Cooling)
            {
                if (destination != FiefTroopAdmissionDestination.Serving &&
                    destination != FiefTroopAdmissionDestination.SettlementCooling &&
                    destination != FiefTroopAdmissionDestination.Ready)
                    return new("InvalidRequest");
                if (branch.Weight <= 0 || branch.RequiredBarracksLevel >
                    SettlementManpowerProductionBehavior.GetBarracksLevel(_settlement))
                    return new("ProductionBranchLocked", branch);
                if (village.GetReadyRoster() == null)
                    return new("ReadyRosterUnavailable", branch);
            }
            CulturalMilitaryDoctrine doctrine = MilitaryConfigManager.Instance
                .RequireActiveConfig().GetDoctrine(_settlement);
            if (!doctrine.TryGetFeudalSupplyCost(troop, out int cost) || cost <= 0)
                return new("SupplyCostUnavailable", branch);
            return village.MeasureAdmission(_fiefPartyTemplate, doctrine, branch, cost);
        }

        /// <summary>
        /// Registers a mixed serving batch as one unit. Recheck every type
        /// against live supply and all previous assignments. Already serving
        /// soldiers never leave the party and never consume resident Hearth.
        /// </summary>
        internal bool TryAddFeudalTroops(Settlement sourceVillage,
            MobileParty servingParty, Dictionary<CharacterObject, int> troops)
        {
            FiefPartyManager manager = Campaign.Current?
                .GetCampaignBehavior<FiefPartyManager>();
            VillageFiefData village = GetVillageData(sourceVillage);
            if (manager == null || village == null || servingParty?.MemberRoster == null ||
                troops == null || troops.Count == 0 ||
                !manager.GetDailyEnrollmentSources(servingParty).Contains(_settlement) ||
                !manager.TryResolveOperationScope(_settlement, servingParty, false,
                    out FiefOperationScope scope) || scope.FiefData != this ||
                !village.TryGetRawServingCount(out int serving, out _) ||
                serving != village.MobilizedHearth)
                return false;

            var assigned = manager.GetServingTroopCounts(servingParty);
            var reservations = new FiefAdmissionReservations();
            foreach (var pair in troops)
            {
                assigned.TryGetValue(pair.Key, out int tracked);
                if (servingParty.MemberRoster.GetTroopCount(pair.Key) - tracked < pair.Value ||
                    !reservations.TryReserve(EvaluateFeudalTroopAdmission(
                        sourceVillage, pair.Key, FiefTroopAdmissionDestination.Serving),
                        pair.Value))
                    return false;
            }

            int count = troops.Values.Sum();
            if (count > int.MaxValue - serving) return false;
            FiefServiceBatch batch = CreateServingDetachment(village, servingParty, troops);
            if (batch == null) return false;
            village.RecordExternalMobilization(count);
            if (!manager.IsServingDetachmentRegistered(_settlement, sourceVillage, batch))
                throw new InvalidOperationException("MissingDailyServiceIndex");
            return true;
        }

        /// <summary>
        /// Adds one soldier by default. Always re-evaluate live eligibility.
        /// Ready and cooling admissions can accept part of a request. Serving
        /// admissions use the same all-or-nothing per-village batch as daily enrollment.
        /// </summary>
        internal FiefTroopAdmissionResult TryAddFeudalTroops(
            Settlement sourceVillage, CharacterObject troop,
            int requestedCount = 1,
            FiefTroopAdmissionDestination destination = FiefTroopAdmissionDestination.Ready,
            MobileParty sourceParty = null, int requestedWounded = 0,
            TroopRoster settlementRoster = null)
        {
            var result = new FiefTroopAdmissionResult
            {
                Village = sourceVillage,
                Troop = troop,
                ReasonCode = "InvalidRequest"
            };
            if ((destination == FiefTroopAdmissionDestination.SettlementCooling) !=
                    (settlementRoster != null) ||
                requestedCount <= 0 || requestedWounded < 0 ||
                requestedWounded > requestedCount) return result;
            FiefTroopAdmissionDecision decision = EvaluateFeudalTroopAdmission(
                sourceVillage, troop, destination);
            result.BranchRoot = decision.Branch?.Troop;
            result.ReasonCode = decision.ReasonCode;
            VillageFiefData village = GetVillageData(sourceVillage);
            if (!decision.CanAdd)
            {
                if (destination != FiefTroopAdmissionDestination.Serving)
                    LogAdmission(result, requestedCount, destination, village,
                        decision.Branch, decision.UnitCost, 0,
                        decision.ReasonCode != "HearthCapacityUnavailable" &&
                        decision.ReasonCode != "ProductionBranchLocked");
                return result;
            }
            if (destination == FiefTroopAdmissionDestination.Serving)
            {
                if (TryAddFeudalTroops(sourceVillage, sourceParty,
                    new Dictionary<CharacterObject, int> { [troop] = requestedCount }))
                    result.AddedCount = requestedCount;
                else result.ReasonCode = "ServingAdmissionRejected";
                return result;
            }

            // Only the live member or prison roster can supply settlement
            // admissions. A prisoner goes directly to cooldown, without a
            // garrison credit, conformity purchase or training slot.
            TroopRoster source = settlementRoster ?? sourceParty?.MemberRoster;
            int available = source == null ? requestedCount : Math.Min(
                requestedCount, source.GetTroopCount(troop));
            int woundedBefore = 0;
            int coolingBefore = 0;
            int totalBefore = 0;
            if (settlementRoster != null)
            {
                if (sourceParty != null || requestedWounded != 0 ||
                    (source != _settlement.Town?.GarrisonParty?.MemberRoster &&
                     source != _settlement.Party?.PrisonRoster) ||
                    !FiefTroopRosterFilter.TryGetCounts(source, troop,
                        out totalBefore, out woundedBefore) ||
                    totalBefore - woundedBefore < requestedCount)
                {
                    result.ReasonCode = "SettlementSourceChanged";
                    return result;
                }
                coolingBefore = village.GetCoolingFiefTroopCount(_fiefPartyTemplate);
            }
            int accepted = Math.Min(available, decision.Capacity);
            if (accepted <= 0)
            {
                result.ReasonCode = "SourceTroopUnavailable";
                return result;
            }
            int wounded = Math.Min(accepted, requestedWounded);
            if (destination == FiefTroopAdmissionDestination.Ready)
            {
                village.GetReadyRoster().AddToCounts(troop, accepted, false,
                    wounded, 0, true, -1);
            }
            else
            {
                CulturalMilitaryDoctrine doctrine = MilitaryConfigManager.Instance
                    .RequireActiveConfig().GetDoctrine(_settlement);
                int cooldown = Math.Max(0,
                    doctrine.Service.ReturnCooldownWeeks);
                FiefReturnBatch batch = village.ReturnBatches.FirstOrDefault(
                    item => item != null && item.WaitWeeks == cooldown);
                if (batch == null)
                {
                    batch = new FiefReturnBatch(cooldown);
                    village.ReturnBatches.Add(batch);
                }
                accepted = batch.AddTroops(
                    new Dictionary<CharacterObject, int> { [troop] = accepted });
            }
            if (source != null && accepted > 0)
                source.AddToCounts(troop, -accepted, false, -wounded, 0, true, -1);
            if (settlementRoster != null)
            {
                FiefTroopRosterFilter.TryGetCounts(source, troop,
                    out int totalAfter, out int woundedAfter);
                if (totalBefore - totalAfter != accepted || woundedAfter != woundedBefore ||
                    village.GetCoolingFiefTroopCount(_fiefPartyTemplate) - coolingBefore != accepted)
                    throw new InvalidOperationException("SettlementCoolingCountMismatch");
            }
            result.AddedCount = accepted;
            result.ReasonCode = accepted == requestedCount
                ? "Accepted" : "PartiallyAccepted";
            if (accepted != requestedCount)
                LogAdmission(result, requestedCount, destination, village,
                    decision.Branch, decision.UnitCost, decision.Capacity, false);
            SyncManpowerCounters();
            return result;
        }

        /// <summary>
        /// Emits bounded, localized diagnostics for rejected or partial
        /// admission. Routine full success is summarized by the owning caller.
        /// </summary>
        private void LogAdmission(FiefTroopAdmissionResult result,
            int requestedCount, FiefTroopAdmissionDestination destination,
            VillageFiefData village, TroopProductionEntry branch, int cost,
            int capacity, bool warning)
        {
            if (!RecruitmentLogFilter.ShouldLog(_settlement?.OwnerClan)) return;
            int quota = 0;
            int occupied = 0;
            try
            {
                if (village != null && branch != null)
                {
                    CulturalMilitaryDoctrine doctrine = MilitaryConfigManager
                        .Instance.RequireActiveConfig().GetDoctrine(_settlement);
                    quota = village.GetSupplyBranchQuotas(
                        _fiefPartyTemplate, doctrine)[branch];
                    occupied = village.GetOccupiedSupplyBranchHearth(
                        _fiefPartyTemplate, doctrine, branch);
                }
            }
            catch (Exception)
            {
                // Diagnostics must never turn an already determined business
                // result into a second failure or repeat resource reads.
            }
            TextObject message = GameTexts.FindText(
                "str_modifiedarmy_fief_admission_result");
            message.SetTextVariable("FIEF_NAME", _settlement?.Name ??
                new TextObject("{=ModifiedArmy_UnknownFief}Unknown fief"));
            message.SetTextVariable("VILLAGE_NAME",
                village?.VillageSettlement?.Name ??
                    new TextObject("{=ModifiedArmy_UnknownVillage}" +
                        "Unknown village"));
            message.SetTextVariable("TROOP_NAME", result.Troop?.Name ??
                new TextObject("{=ModifiedArmy_UnknownTroop}Unknown troop"));
            message.SetTextVariable("BRANCH_NAME", branch?.Troop?.Name ??
                new TextObject("{=ModifiedArmy_UnknownBranch}" +
                    "Unknown branch"));
            message.SetTextVariable("DESTINATION", GameTexts.FindText(
                destination == FiefTroopAdmissionDestination.Ready
                    ? "str_modifiedarmy_fief_admission_ready"
                    : "str_modifiedarmy_fief_admission_cooling"));
            message.SetTextVariable("REQUESTED", requestedCount);
            message.SetTextVariable("ACCEPTED", result.AddedCount);
            message.SetTextVariable("CAPACITY", capacity);
            message.SetTextVariable("UNIT_COST", cost);
            message.SetTextVariable("QUOTA", quota);
            message.SetTextVariable("OCCUPIED", occupied);
            message.SetTextVariable("REASON_CODE", result.ReasonCode);
            if (warning) ModLogger.Warn(message.ToString());
            else ModLogger.Debug(message.ToString());
        }
    }
}
