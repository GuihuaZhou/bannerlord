// Feudal reinforcement domain. Daily production and weekly upgrades mutate
// native Ready rosters only through branch-aware admission; saved service and
// cooling batches remain authoritative for troops away from the village.
using Bannerlord.UIExtenderEx;
using HarmonyLib;
using ModifiedArmy.common;
using ModifiedArmy.Tool;
using ModifiedArmy.Recruitment.Pools.Behaviors;
using ModifiedArmy.Recruitment.Pools.Models;
using ModifiedArmy.Recruitment.Diagnostics;
using ModifiedArmy.Utils;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Buildings;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.SaveSystem;
using static System.Collections.Specialized.BitVector32;
using static ModifiedArmy.common.CommonConstants;

namespace ModifiedArmy.Models.Fief
{
    public partial class FiefPartyData
    {
        // Emit a repeated zero-production outcome only when its approved count
        // or rejection reason changes; success re-arms the next failure.
        private int _lastZeroProductionApproved = int.MinValue;
        private string _lastZeroProductionReason;
        /// <summary>
        /// Builds a new-game composition from the complete template. Locked
        /// entries retain their proportional share as intentionally unused
        /// capacity instead of donating it to the currently eligible entries.
        /// </summary>
        internal int InitializeFiefTroopsByTemplateWeights()
        {
            if (!IsRuntimeReady || _fiefPartyTemplate == null)
                return 0;

            List<TroopProductionEntry> templateEntries = _fiefPartyTemplate
                .TroopEntries
                .Where(entry => entry?.Troop != null && entry.Weight > 0)
                .OrderBy(entry => entry.Troop.StringId,
                    StringComparer.Ordinal)
                .ToList();
            if (templateEntries.Count == 0) return 0;

            CulturalMilitaryDoctrine doctrine = MilitaryConfigManager.Instance
                .RequireActiveConfig().GetDoctrine(_settlement);
            int produced = 0;
            foreach (VillageFiefData village in OrderedVillages(null)
                .Where(village => !village.RecoveryRequired &&
                    village.GetReadyRoster() != null))
            {
                foreach (TroopProductionEntry entry in templateEntries)
                {
                    int cost = doctrine.GetFeudalSupplyCost(entry.Troop);
                    if (cost <= 0) continue;
                    int requested = Math.Max(0, village
                        .GetSupplyBranchRemainingHearth(_fiefPartyTemplate,
                            doctrine, entry) / cost);
                    if (requested <= 0) continue;
                    produced += TryAddFeudalTroops(
                        village.VillageSettlement, entry.Troop, requested,
                        FiefTroopAdmissionDestination.Ready).AddedCount;
                }
            }
            SyncManpowerCounters();
            return produced;
        }

        /// <summary>
        /// Selects concrete XML troops for an already approved manpower amount.
        /// No saved troop inventory is consulted or consumed.
        /// </summary>
        private Dictionary<CharacterObject, int>
        WithdrawFiefTroopEntries(
            int maximumCount)
        {
            Dictionary<CharacterObject, int> result = new();
            if (_fiefPartyTemplate == null || maximumCount <= 0)
            {
                return result;
            }

            int barracksLevel = SettlementManpowerProductionBehavior
                .GetBarracksLevel(_settlement);
            List<TroopProductionEntry> eligible = _fiefPartyTemplate
                .TroopEntries
                .Where(entry => entry?.Troop != null &&
                    entry.Weight > 0 &&
                    entry.RequiredBarracksLevel <= barracksLevel)
                .ToList();
            int remainingTotal = maximumCount;
            while (remainingTotal > 0)
            {
                // 每名新兵直接按具体兵种权重抽取。这样即使每天只生产
                // 1～3 人，长期分布也不会被整数分桶永久截断。
                int totalWeight = eligible.Sum(entry => entry.Weight);
                int roll = totalWeight > 0 ? MBRandom.RandomInt(totalWeight) : -1;
                TroopProductionEntry selected = null;
                foreach (TroopProductionEntry entry in eligible)
                {
                    roll -= entry.Weight;
                    if (roll < 0)
                    {
                        selected = entry;
                        break;
                    }
                }
                if (selected == null) break;

                result[selected.Troop] = result.TryGetValue(
                    selected.Troop,
                    out int currentCount) ? currentCount + 1 : 1;
                remainingTotal--;
            }

            return result;
        }


        /// <summary>
        /// 从给定的 TroopRoster 中提取所有采邑类型士兵，返回一个新的仅含采邑部队的 TroopRoster。
        /// </summary>
        /// <param name="roster">源 TroopRoster（例如来自 MemberRoster.GetTroopRoster()）</param>
        /// <returns>新的 TroopRoster，仅包含当前封邑模板认可的士兵</returns>
        public TroopRoster GetFiefTroopRoster() => GetFiefTroopRoster(null);

        internal TroopRoster GetFiefTroopRoster(Settlement villageFilter,
            bool excludeRecovery = false)
        {
            return QueryFeudalTroops(villageFilter,
                FiefTroopState.Ready, excludeRecovery).ToTroopRoster();
        }


        /// <summary>
        /// 执行封邑部队的补员操作：根据可补充人数，按兵种权重分配、生成新兵、更新计数并记录日志。
        /// </summary>
        /// <param name="maxReinforcements">本次每日产能批准的最大补员人数</param>
        private List<FiefTroopProductionResult> PerformReinforcement(
            int maxReinforcements)
        {
            var produced = new List<FiefTroopProductionResult>();
            int allowed = Math.Max(0, maxReinforcements);
            if (allowed <= 0) return produced;
            List<VillageFiefData> targets = OrderedVillages(null)
                .Where(v => !v.RecoveryRequired && v.GetReadyRoster() != null)
                .ToList();
            CulturalMilitaryDoctrine doctrine = MilitaryConfigManager.Instance
                .RequireActiveConfig().GetDoctrine(_settlement);
            bool shouldLog = ModLogger.DetailedDiagnosticsEnabled && ModLogger.IsEnabled(LogLevel.Debug) && RecruitmentLogFilter.ShouldLog(
                _settlement?.OwnerClan);
            Dictionary<VillageFiefData, int> occupiedBefore = null;
            if (shouldLog)
            {
                try
                {
                    occupiedBefore = OrderedVillages(null).ToDictionary(
                        village => village,
                        village => village.GetOccupiedSupplyHearth(
                            _fiefPartyTemplate, doctrine));
                }
                catch (Exception exception)
                {
                    shouldLog = false;
                    ModLogger.Debug(string.Format(
                        "Fief production diagnostics unavailable: fief={0}, phase=Before, reason={1}.",
                        _settlement?.StringId ?? "unknown",
                        exception.GetType().Name));
                }
            }
            int recruited = 0;
            string zeroProductionReason = "NoEligibleBranch";
            while (recruited < allowed)
            {
                (VillageFiefData Village, TroopProductionEntry Entry,
                    double Gap) candidate;
                try
                {
                    int barracks = SettlementManpowerProductionBehavior
                        .GetBarracksLevel(_settlement);
                    candidate = targets.SelectMany(village =>
                        _fiefPartyTemplate.SupplyBranches
                            .Where(entry => entry.RequiredBarracksLevel <= barracks &&
                                village.CanIncreaseSupply(_fiefPartyTemplate,
                                    doctrine, entry.Troop, 1))
                            .Select(entry =>
                            {
                                int quota = village.GetSupplyBranchQuotas(
                                    _fiefPartyTemplate, doctrine)[entry];
                                int remaining = village
                                    .GetSupplyBranchRemainingHearth(
                                        _fiefPartyTemplate, doctrine, entry);
                                return (village, entry,
                                    quota <= 0 ? 0d :
                                        (double)remaining / quota);
                            }))
                        .OrderByDescending(item => item.Item3)
                        .ThenBy(item => item.village.VillageSettlement.StringId,
                            StringComparer.Ordinal)
                        .ThenBy(item => item.entry.Troop.StringId,
                            StringComparer.Ordinal)
                        .FirstOrDefault();
                }
                catch (Exception exception)
                {
                    zeroProductionReason = "CandidateEvaluationFailed:" + exception.GetType().Name;
                    ModLogger.Error(string.Format(
                        "Fief production rejected: fief={0}, troop={1}, tier={2}, reason={3}.",
                        _settlement?.StringId ?? "unknown",
                        "unknown", -1,
                        exception.Message));
                    break;
                }
                if (candidate.Village == null || candidate.Entry == null) break;
                FiefTroopAdmissionResult admission = TryAddFeudalTroops(
                    candidate.Village.VillageSettlement,
                    candidate.Entry.Troop, 1,
                    FiefTroopAdmissionDestination.Ready);
                if (admission.AddedCount <= 0)
                {
                    zeroProductionReason = "AdmissionRejected:" +
                        (admission.ReasonCode ?? "Unknown");
                    targets.Remove(candidate.Village);
                    continue;
                }
                FiefTroopProductionResult entry = produced.FirstOrDefault(
                    item => item.Village == candidate.Village.VillageSettlement &&
                        item.Troop == candidate.Entry.Troop);
                if (entry == null)
                    produced.Add(new FiefTroopProductionResult(
                        candidate.Village.VillageSettlement,
                        candidate.Entry.Troop, admission.AddedCount));
                else entry.Add(1);
                recruited += admission.AddedCount;
            }
            SyncManpowerCounters();

            if (produced.Sum(item => item.Count) <= 0)
            {
                if (shouldLog && (_lastZeroProductionApproved != allowed ||
                    _lastZeroProductionReason != zeroProductionReason))
                {
                    try
                    {
                        TextObject empty = GameTexts.FindText(
                            "str_modifiedarmy_fief_production_no_commit");
                        empty.SetTextVariable("SETTLEMENT_ID",
                            _settlement?.StringId ?? "unknown");
                        empty.SetTextVariable("SETTLEMENT_NAME", _settlement?.Name);
                        empty.SetTextVariable("OWNER_NAME", _settlement?.OwnerClan?.Name);
                        empty.SetTextVariable("APPROVED", allowed);
                        empty.SetTextVariable("REASON", zeroProductionReason);
                        ModLogger.Debug(empty.ToString());
                        _lastZeroProductionApproved = allowed;
                        _lastZeroProductionReason = zeroProductionReason;
                    }
                    catch (Exception exception)
                    {
                        ModLogger.Debug(string.Format(
                            "Fief production diagnostics unavailable: fief={0}, phase=ZeroCommit, reason={1}.",
                            _settlement?.StringId ?? "unknown",
                            exception.GetType().Name));
                    }
                }
                return produced;
            }

            _lastZeroProductionApproved = int.MinValue;
            _lastZeroProductionReason = null;

            if (!shouldLog) return produced;

            try
            {
            TextObject msg = GameTexts.FindText("str_modifiedarmy_fief_weekly_reinforcement");
            msg.SetTextVariable("SETTLEMENT_NAME", _settlement.Name.ToString());
            msg.SetTextVariable("MANIFEST", FormatTroopManifest(produced
                .GroupBy(item => item.Troop)
                .ToDictionary(group => group.Key,
                    group => group.Sum(item => item.Count))));
            msg.SetTextVariable("TROOP_COUNT", GetTotalTroopCount());
            msg.SetTextVariable("OCCUPIED_HEARTH",
                GetTotalOccupiedSupplyHearth());
            msg.SetTextVariable("FEUDAL_BUDGET_HEARTH",
                GetTotalFeudalBudgetHearth());
            msg.SetTextVariable("VILLAGE_DETAILS", string.Join(
                GameTexts.FindText("str_modifiedarmy_log_list_separator")
                    .ToString(),
                OrderedVillages(null)
                    .OrderBy(village => village.VillageSettlement?.StringId,
                        StringComparer.Ordinal)
                    .Select(village =>
                    {
                        TextObject detail = GameTexts.FindText(
                            "str_modifiedarmy_fief_production_village_detail");
                        int before = occupiedBefore != null &&
                            occupiedBefore.TryGetValue(village, out int value)
                                ? value
                                : village.GetOccupiedSupplyHearth(
                                    _fiefPartyTemplate, doctrine);
                        int after = village.GetOccupiedSupplyHearth(
                            _fiefPartyTemplate, doctrine);
                        detail.SetTextVariable("VILLAGE_ID",
                            village.VillageSettlement?.StringId ?? "unknown");
                        detail.SetTextVariable("VILLAGE_NAME",
                            village.VillageSettlement?.Name ??
                                new TextObject("unknown"));
                        detail.SetTextVariable("PRODUCED", produced
                            .Where(item => item.Village ==
                                village.VillageSettlement)
                            .Sum(item => item.Count));
                        detail.SetTextVariable("MANIFEST",
                            FormatTroopManifest(produced
                                .Where(item => item.Village ==
                                    village.VillageSettlement)
                                .GroupBy(item => item.Troop)
                                .ToDictionary(group => group.Key,
                                    group => group.Sum(item => item.Count))));
                        detail.SetTextVariable("EFFECTIVE_HEARTH",
                            village.GetEffectiveSupplyHearth());
                        detail.SetTextVariable("OCCUPIED_BEFORE", before);
                        detail.SetTextVariable("OCCUPIED_AFTER", after);
                        detail.SetTextVariable("BUDGET",
                            village.GetFeudalBudgetHearth(doctrine));
                        detail.SetTextVariable("REMAINING",
                            village.GetFeudalBudgetRemainingHearth(
                                _fiefPartyTemplate, doctrine));
                        detail.SetTextVariable("RECOVERY",
                            village.RecoveryRequired ? "true" : "false");
                        return detail.ToString();
                    })));


            ModLogger.Debug(msg.ToString());
            }
            catch (Exception exception)
            {
                ModLogger.Debug(string.Format(
                    "Fief production diagnostics unavailable: fief={0}, phase=After, reason={1}.",
                    _settlement?.StringId ?? "unknown",
                    exception.GetType().Name));
            }
            return produced;
        }

        public int ProduceDailyFiefTroops(int approvedCount)
        {
            if (!IsRuntimeReady || approvedCount <= 0)
                return 0;
            return ProduceDailyFiefTroopsDetailed(approvedCount)
                .Sum(item => item.Count);
        }

        internal IReadOnlyList<FiefTroopProductionResult>
            ProduceDailyFiefTroopsDetailed(int approvedCount)
        {
            if (!IsRuntimeReady || approvedCount <= 0)
                return Array.Empty<FiefTroopProductionResult>();
            return PerformReinforcement(approvedCount);
        }

        /// <summary>
        /// 获取兵种类型的升级权重（用于加权随机）
        /// 步兵 > 骑兵 > 射手
        /// </summary>
        private int GetUpgradeWeight(CharacterObject troop)
        {
            if (troop.IsInfantry)
                return 5; // 最高偏好
            if (troop.IsRanged)
                return 2; // 最低偏好
            return 3; 
        }

        /// <summary>
        /// 从候选列表中按权重随机选择一个目标
        /// </summary>
        private CharacterObject WeightedRandomChoice(CharacterObject[] candidates)
        {
            if (candidates.Length == 0)
                return null;
            if (candidates.Length == 1)
                return candidates[0];

            int totalWeight = 0;
            var weights = new int[candidates.Length];
            for (int i = 0; i < candidates.Length; i++)
            {
                weights[i] = GetUpgradeWeight(candidates[i]);
                totalWeight += weights[i];
            }

            if (totalWeight <= 0)
                return candidates[MBRandom.RandomInt(candidates.Length)];

            int roll = MBRandom.RandomInt(totalWeight);
            int cumulative = 0;
            for (int i = 0; i < candidates.Length; i++)
            {
                cumulative += weights[i];
                if (roll < cumulative)
                    return candidates[i];
            }
            return candidates[0]; // fallback
        }

        /// <summary>
        /// 计算封邑部队每周升级概率 [0.05, 0.20]
        /// - 繁荣度提供基础晋升可能（即使无训练场）
        /// - 训练场与繁荣度协同放大效果（主通道）
        /// - 无训练场时：p ∈ [0.05, 0.09]
        /// - 有满级训练场+高繁荣：p = 0.20
        /// </summary>
        private float CalculateFiefUpgradeChance()
        {
            if (_settlement == null)
                return 0.05f;

            // 1. 归一化繁荣度 [0, 1]
            float normP;
            if (_settlement.IsCastle)
                normP = MathF.Min(1f, _settlement.Town.Prosperity / CommonConstants.CASTLE_VERY_RICH_THRESHOLD);
            else
                normP = MathF.Min(1f, _settlement.Town.Prosperity / CommonConstants.TOWN_VERY_RICH_THRESHOLD);

            // 2. 归一化训练场等级 [0, 1]
            float normT = 0f;
            foreach (Building building in _settlement.Town.Buildings)
            {
                if (building.BuildingType == DefaultBuildingTypes.CastleTrainingFields ||
                    building.BuildingType == DefaultBuildingTypes.SettlementTrainingFields)
                {
                    normT = MathF.Min(1f, building.CurrentLevel / 3f);
                    break;
                }
            }
            // 3. 双通道模型
            float baseFromProsperity = 0.05f + 0.04f * normP;     // [0.05, 0.09]
            float bonusFromSynergy = 0.11f * normP * normT;      // [0.00, 0.11]

            float upgradeChance = baseFromProsperity + bonusFromSynergy;
            return MathF.Clamp(upgradeChance, 0.05f, 0.20f);
        }


        /// <summary>
        /// 每周自动尝试将低Tier封邑士兵升级为直接下一阶的同类型高Tier士兵。
        /// - 仅处理 Tier < 4 的健康士兵
        /// - 使用 CalculateVeteranMilitiaSpawnChance 返回的概率作为单兵升级率
        /// </summary>
        private void PerformAutoUpgrade()
        {
            // 获取升级基础概率
            float upgradeChance = CalculateFiefUpgradeChance();

            if (upgradeChance <= 0f)
                return;

            // 对每个士兵独立判定是否升级
            int upgradedCount = 0;
            var upgraded = new Dictionary<
                (CharacterObject From, CharacterObject To), int>();
            var skipped = new Dictionary<string, int>(StringComparer.Ordinal);
            void RecordSkip(string reason) => skipped[reason] =
                skipped.TryGetValue(reason, out int current)
                    ? current + 1 : 1;

            foreach (VillageFiefData village in OrderedVillages(null))
            {
              if (village.RecoveryRequired) continue;
              CulturalMilitaryDoctrine doctrine = MilitaryConfigManager.Instance
                  .RequireActiveConfig().GetDoctrine(_settlement);
              TroopRoster roster = village.GetReadyRoster();
              if (roster == null) continue;
              // Upgrades mutate this roster. Enumerate a value snapshot so
              // RemoveTroop/AddToCounts cannot invalidate the live roster's
              // List<TroopRosterElement> enumerator. Snapshot counts also
              // prevent newly upgraded troops from upgrading again this week.
              foreach (var element in roster.GetTroopRoster().ToList())
              {
                var troop = element.Character;
                int count = element.Number - element.WoundedNumber;

                if (troop == null || count <= 0)
                    continue;

                // 跳过非采邑兵 或 Tier >= 4
                if (!_fiefPartyTemplate.IsEnableTroop(troop) || troop.Tier >= 4)
                    continue;

                if (troop.UpgradeTargets == null || troop.UpgradeTargets.Length == 0)
                    continue;

                // 筛选合法升级目标：非 null + 属于采邑模板
                var validTargets = troop.UpgradeTargets
                    .Where(t => t != null && _fiefPartyTemplate.IsEnableTroop(t))
                    .ToArray();

                if (validTargets.Length == 0)
                    continue;

                for (int i = 0; i < count; i++)
                {
                    if (MBRandom.RandomFloat < upgradeChance)
                    {
                        CharacterObject newTroop = WeightedRandomChoice(validTargets);

                        if (newTroop == null)
                            continue;

                        int delta;
                        try
                        {
                            delta = doctrine.GetFeudalSupplyCost(newTroop) -
                                doctrine.GetFeudalSupplyCost(troop);
                            if (!_fiefPartyTemplate.TryGetSupplyBranch(troop,
                                    out var oldBranch) ||
                                !_fiefPartyTemplate.TryGetSupplyBranch(newTroop,
                                    out var newBranch) || oldBranch != newBranch)
                            {
                                RecordSkip("BranchMismatch");
                                continue;
                            }
                            if (delta > 0 && village
                                .GetSupplyBranchRemainingHearth(
                                    _fiefPartyTemplate, doctrine,
                                    oldBranch) < delta)
                            {
                                RecordSkip("BranchHearthInsufficient");
                                continue;
                            }
                            if (delta > 0 &&
                                (village.GetFreeSupplyHearth(
                                     _fiefPartyTemplate, doctrine) < delta ||
                                 village.GetFeudalBudgetRemainingHearth(
                                     _fiefPartyTemplate, doctrine) < delta))
                            {
                                RecordSkip("TotalHearthInsufficient");
                                continue;
                            }
                        }
                        catch (Exception exception)
                        {
                            RecordSkip("SupplyCheckException");
                            // Upgrade exceptions are not routine kingdom-scoped probes.
                            // Global exception diagnostic.
                            {
                                TextObject error = GameTexts.FindText(
                                    "str_modifiedarmy_fief_upgrade_error");
                                error.SetTextVariable("VILLAGE_NAME",
                                    village.VillageSettlement.Name);
                                error.SetTextVariable("FROM_NAME", troop.Name);
                                error.SetTextVariable("TO_NAME",
                                    newTroop.Name);
                                error.SetTextVariable("EXCEPTION",
                                    exception.GetType().Name);
                                ModLogger.Error(error.ToString());
                            }
                            continue;
                        }

                        roster.RemoveTroop(troop, 1, default(UniqueTroopDescriptor), 0);
                        roster.AddToCounts(newTroop, 1, false, 0, 0, true, -1);

                        upgradedCount++;
                        var route = (troop, newTroop);
                        upgraded[route] = upgraded.TryGetValue(
                            route, out int routeCount)
                                ? routeCount + 1
                                : 1;
                    }
                }
              }
            }

            if (upgradedCount > 0 && RecruitmentLogFilter.ShouldLog(
                    _settlement?.OwnerClan))
            {
                TextObject message = GameTexts.FindText(
                    "str_modifiedarmy_fief_auto_upgrade");
                message.SetTextVariable("MANIFEST",
                    FormatUpgradeManifest(upgraded));
                ModLogger.Debug(message.ToString());
            }
            if (skipped.Count > 0 && RecruitmentLogFilter.ShouldLog(
                    _settlement?.OwnerClan))
            {
                TextObject summary = GameTexts.FindText(
                    "str_modifiedarmy_fief_upgrade_skipped");
                summary.SetTextVariable("FIEF_NAME", _settlement.Name);
                summary.SetTextVariable("COUNT", skipped.Values.Sum());
                summary.SetTextVariable("REASONS", string.Join(
                    GameTexts.FindText("str_modifiedarmy_log_list_separator")
                        .ToString(), skipped.OrderBy(pair => pair.Key)
                        .Select(pair => pair.Key + "=" + pair.Value)));
                ModLogger.Debug(summary.ToString());
            }
        }

        private static string FormatTroopManifest(
            IReadOnlyDictionary<CharacterObject, int> troops)
        {
            return string.Join(GameTexts.FindText(
                    "str_modifiedarmy_log_list_separator").ToString(),
                troops.Where(item => item.Key != null && item.Value > 0)
                    .OrderBy(item => item.Key.StringId)
                    .Select(item =>
                    {
                        TextObject entry = GameTexts.FindText(
                            "str_modifiedarmy_manpower_manifest_entry");
                        entry.SetTextVariable("COUNT", item.Value);
                        entry.SetTextVariable("TROOP_NAME", item.Key.Name);
                        return entry.ToString();
                    }));
        }

        private static string FormatUpgradeManifest(
            IReadOnlyDictionary<
                (CharacterObject From, CharacterObject To), int> upgrades)
        {
            return string.Join(GameTexts.FindText(
                    "str_modifiedarmy_log_list_separator").ToString(),
                upgrades.Where(item => item.Key.From != null &&
                        item.Key.To != null && item.Value > 0)
                    .OrderBy(item => item.Key.From.StringId)
                    .ThenBy(item => item.Key.To.StringId)
                    .Select(item =>
                    {
                        TextObject entry = GameTexts.FindText(
                            "str_modifiedarmy_fief_auto_upgrade_entry");
                        entry.SetTextVariable("COUNT", item.Value);
                        entry.SetTextVariable("FROM_NAME", item.Key.From.Name);
                        entry.SetTextVariable("TO_NAME", item.Key.To.Name);
                        return entry.ToString();
                    }));
        }


        /// <summary>
        /// 每周调用一次，处理封邑军队的自动恢复与补员。
        /// </summary>
        public void WeeklyUpdate()
        {
            if (!IsRuntimeReady)
            {
                LogRuntimeCoolingUnavailable();
                return;
            }

            // 升级封邑士兵
            PerformAutoUpgrade();

            // Process returned soldiers whose cooldown has completed.
            int readyTroops = 0;
            foreach (VillageFiefData village in OrderedVillages())
                readyTroops += ProcessVillageCooling(
                    village, true, "WeeklyTick");
            ShowReadyNotification(readyTroops);
            NormalizeWeeklyFeudalSurplus();

            // Active service has no fixed expiry. Daily reconciliation owns
            // losses and wage eligibility; weekly processing only advances
            // returned detachments, upgrades ready troops and trims feudal surplus.

            SyncManpowerCounters();

            // Daily manpower production is the only path that adds new fief
            // troops. Weekly updates retain expiry, cooldown and upgrades only.
        }

        /// <summary>
        /// Trims eligible player and AI Ready and Cooling troops after weekly returns.
        /// The village roster and saved return batches remain the sole owners;
        /// serving batches, Hearth and mobilization records are never written.
        /// A missing Ready roster makes occupancy unknowable, so that village is skipped.
        /// </summary>
        private int NormalizeWeeklyFeudalSurplus()
        {
            if (!IsRuntimeReady || _fiefPartyTemplate == null ||
                _settlement?.OwnerClan == null) return 0;
            var config = MilitaryConfigManager.Instance.RequireActiveConfig()
                .WeeklyFeudalSurplusNormalization;
            if (config?.Enabled != true) return 0;
            bool shouldLog = config.LogEnabled &&
                RecruitmentLogFilter.ShouldLog(_settlement.OwnerClan);
            CulturalMilitaryDoctrine doctrine = MilitaryConfigManager.Instance
                .RequireActiveConfig().GetDoctrine(_settlement);
            if (doctrine == null) return 0;
            int totalRemoved = 0;
            foreach (VillageFiefData village in OrderedVillages())
            {
                if (village == null || village.RecoveryRequired ||
                    village.GetReadyRoster() == null) continue;
                IReadOnlyDictionary<TroopProductionEntry, int> quotas;
                try { quotas = village.GetSupplyBranchQuotas(_fiefPartyTemplate, doctrine); }
                catch (Exception ex)
                {
                    if (shouldLog)
                    {
                        TextObject message = GameTexts.FindText(
                            "str_modifiedarmy_weekly_surplus_skipped");
                        message.SetTextVariable("FIEF_NAME", _settlement.Name);
                        message.SetTextVariable("VILLAGE_NAME",
                            village.VillageSettlement?.Name);
                        message.SetTextVariable("REASON_CODE", ex.GetType().Name);
                        ModLogger.FileWarn(message.ToString());
                    }
                    continue;
                }
                foreach (var branchQuota in quotas.OrderBy(pair =>
                    pair.Key?.Troop?.StringId, StringComparer.Ordinal))
                {
                    int readyWounded = 0, readyHealthy = 0, cooling = 0;
                    int before = -1, after = -1;
                    string result = "SkippedInvalidData";
                    try
                    {
                        TroopProductionEntry branch = branchQuota.Key;
                        int quota = branchQuota.Value;
                        if (branch?.Troop == null || quota < 0)
                            throw new InvalidOperationException("InvalidBranchQuota");
                        before = village.GetOccupiedSupplyBranchHearth(
                            _fiefPartyTemplate, doctrine, branch);
                        after = before;
                        if (100L * before <= (long)config.TriggerPercent * quota)
                            continue;
                        long target = (long)quota * config.TargetPercent / 100;
                        // Snapshot candidates before mutating either authoritative collection.
                        var candidates = new List<(CharacterObject Troop, int Kind,
                            FiefReturnBatch Batch, int BatchIndex)>();
                        foreach (var entry in FiefTroopRosterFilter.GetEntries(
                            village.GetReadyRoster(), _fiefPartyTemplate))
                        {
                            if (entry.Character.IsHero ||
                                !_fiefPartyTemplate.TryGetSupplyBranch(
                                    entry.Character, out var owner) || owner != branch)
                                continue;
                            if (entry.WoundedNumber > 0)
                                candidates.Add((entry.Character, 0, null, -1));
                            if (entry.Number > entry.WoundedNumber)
                                candidates.Add((entry.Character, 2, null, -1));
                        }
                        for (int i = 0; i < village.ReturnBatches.Count; i++)
                        {
                            var batch = village.ReturnBatches[i];
                            if (batch?.Troops == null || batch.Troops.Any(pair =>
                                pair.Key == null || pair.Value <= 0)) continue;
                            foreach (var pair in batch.Troops)
                                if (!pair.Key.IsHero && _fiefPartyTemplate
                                    .TryGetSupplyBranch(pair.Key, out var owner) &&
                                    owner == branch)
                                    candidates.Add((pair.Key, 1, batch, i));
                        }
                        foreach (var candidate in candidates
                            .OrderBy(item => item.Troop.Tier)
                            .ThenBy(item => item.Kind)
                            .ThenBy(item => item.Troop.StringId, StringComparer.Ordinal)
                            .ThenBy(item => item.BatchIndex))
                        {
                            if (after <= target) break;
                            int cost = doctrine.GetFeudalSupplyCost(candidate.Troop);
                            if (cost <= 0) throw new InvalidOperationException("InvalidTroopCost");
                            int available, wounded = 0, originalCount = 0;
                            TroopRoster roster = village.GetReadyRoster();
                            if (candidate.Kind == 1)
                            {
                                if (!candidate.Batch.Troops.TryGetValue(candidate.Troop,
                                    out available)) continue;
                            }
                            else
                            {
                                if (roster == null || !FiefTroopRosterFilter.TryGetCounts(
                                    roster, candidate.Troop, out int count,
                                    out wounded) || count < 0 || wounded < 0 ||
                                    wounded > count)
                                    throw new InvalidOperationException("InvalidReadyRoster");
                                available = candidate.Kind == 0 ? wounded : count - wounded;
                                originalCount = count;
                            }
                            if (available <= 0) continue;
                            int remove = (int)Math.Min(available,
                                ((long)after - target + cost - 1) / cost);
                            if (candidate.Kind == 1)
                            {
                                int remaining = available - remove;
                                if (remaining == 0)
                                    candidate.Batch.Troops.Remove(candidate.Troop);
                                else candidate.Batch.Troops[candidate.Troop] = remaining;
                                if (candidate.Batch.Troops.Count == 0)
                                    village.ReturnBatches.Remove(candidate.Batch);
                                cooling += remove;
                            }
                            else
                            {
                                roster.AddToCounts(candidate.Troop, -remove, false,
                                    candidate.Kind == 0 ? -remove : 0, 0, true, -1);
                                if (!FiefTroopRosterFilter.TryGetCounts(roster,
                                    candidate.Troop, out int newCount, out int newWounded))
                                { newCount = 0; newWounded = 0; }
                                if (newCount != originalCount - remove ||
                                    newWounded != wounded -
                                        (candidate.Kind == 0 ? remove : 0))
                                    throw new InvalidOperationException("ReadyPostconditionMismatch");
                                if (candidate.Kind == 0) readyWounded += remove;
                                else readyHealthy += remove;
                            }
                            int actual = village.GetOccupiedSupplyBranchHearth(
                                _fiefPartyTemplate, doctrine, branch);
                            if ((long)after - actual != (long)remove * cost)
                                throw new InvalidOperationException("PostconditionMismatch");
                            after = actual;
                        }
                        result = after <= target ? "Normalized" :
                            readyWounded + readyHealthy + cooling == 0 ?
                                "NoEligibleTroops" : "RemainingOverQuota";
                    }
                    catch (Exception ex)
                    {
                        result = "PostconditionMismatch:" + ex.GetType().Name +
                            ":" + ex.Message;
                        try { after = village.GetOccupiedSupplyBranchHearth(
                            _fiefPartyTemplate, doctrine, branchQuota.Key); }
                        catch { /* Preserve the recorded last known occupancy. */ }
                    }
                    totalRemoved += readyWounded + readyHealthy + cooling;
                    if (shouldLog || (result != "Normalized" && result != "RemainingOverQuota" && result != "NoEligibleTroops"))
                    {
                        string key = result == "Normalized"
                            ? "str_modifiedarmy_weekly_surplus_normalized"
                            : result == "RemainingOverQuota" ||
                                result == "NoEligibleTroops"
                                ? "str_modifiedarmy_weekly_surplus_remaining"
                                : "str_modifiedarmy_weekly_surplus_failed";
                        TextObject message = GameTexts.FindText(key);
                        message.SetTextVariable("FIEF_NAME", _settlement.Name);
                        message.SetTextVariable("VILLAGE_NAME", village.VillageSettlement?.Name);
                        message.SetTextVariable("BRANCH_NAME", branchQuota.Key?.Troop?.Name);
                        message.SetTextVariable("BRANCH_ID", branchQuota.Key?.Troop?.StringId);
                        message.SetTextVariable("QUOTA_HEARTH", branchQuota.Value);
                        message.SetTextVariable("OCCUPIED_BEFORE", before);
                        message.SetTextVariable("TRIGGER_PERCENT", config.TriggerPercent);
                        message.SetTextVariable("TARGET_PERCENT", config.TargetPercent);
                        message.SetTextVariable("OCCUPIED_AFTER", after);
                        message.SetTextVariable("READY_WOUNDED_REMOVED", readyWounded);
                        message.SetTextVariable("READY_HEALTHY_REMOVED", readyHealthy);
                        message.SetTextVariable("COOLING_REMOVED", cooling);
                        message.SetTextVariable("REMOVED_TOTAL", readyWounded + readyHealthy + cooling);
                        message.SetTextVariable("RESULT", result);
                        string summary = message.ToString();
                        if (result == "Normalized" || result == "RemainingOverQuota" || result == "NoEligibleTroops") ModLogger.FileInfo(summary);
                        else ModLogger.FileError(summary);
                    }
                }
            }
            return totalRemoved;
        }

        internal int ProcessVillageCooling(VillageFiefData village,
            bool advanceWeeklyClock, string trigger)
        {
            if (village?.ReturnBatches == null ||
                village.ReturnBatches.Count == 0)
                return 0;

            bool trace = PlayerFiefDiagnostics.ShouldTracePlayerOwnedFief(
                _settlement, village.VillageSettlement);
            int campaignDay = (int)CampaignTime.Now.ToDays;
            TroopRoster roster = village.GetReadyRoster();
            int movedTroops = 0;
            for (int index = village.ReturnBatches.Count - 1;
                index >= 0; index--)
            {
                FiefReturnBatch batch = village.ReturnBatches[index];
                bool valid = batch?.Troops != null && !batch.IsEmpty() &&
                    batch.Troops.All(pair => pair.Key != null &&
                        pair.Value > 0) &&
                    batch.Troops.Values.Sum() == batch.GetTotalCount();
                if (!valid)
                {
                    if (trace)
                        LogCooling(batch, index, campaignDay,
                            batch?.WaitWeeks ?? 0, batch?.WaitWeeks ?? 0,
                            "InvalidCoolingBatch", trigger, village);
                    continue;
                }
                int before = batch.WaitWeeks;
                if (advanceWeeklyClock) batch.Tick();
                int after = batch.WaitWeeks;
                if (!batch.IsReady())
                {
                    if (trace)
                        LogCooling(batch, index, campaignDay, before, after,
                            "CoolingProgress", trigger, village);
                    continue;
                }
                if (roster == null)
                {
                    if (trace)
                        LogCooling(batch, index, campaignDay, before, after,
                            "MaturedWaitingForRoster", trigger, village,
                            " rosterActive=false militiaComponent=" +
                            (village.VillageSettlement?.MilitiaPartyComponent !=
                                null ? "present" : "missing"));
                    continue;
                }
                movedTroops += CommitMaturedBatch(village, batch, index,
                    roster, campaignDay, before, after, trigger, trace);
            }
            return movedTroops;
        }

        private int CommitMaturedBatch(VillageFiefData village,
            FiefReturnBatch batch, int batchIndex, TroopRoster roster,
            int campaignDay, int waitBefore, int waitAfter, string trigger,
            bool trace)
        {
            int moved = batch.GetTotalCount();
            int readyBefore = batch.Troops.Keys.Sum(troop =>
                roster.GetTroopCount(troop));
            int coolingBefore = village.ReturnBatches.Sum(item =>
                item?.GetTotalCount() ?? 0);
            foreach (var pair in batch.Troops.OrderBy(item =>
                item.Key.StringId, StringComparer.Ordinal))
            {
                roster.AddToCounts(pair.Key, pair.Value, false, 0, 0,
                    true, -1);
            }
            bool removed = village.ReturnBatches.Remove(batch);
            int readyAfter = batch.Troops.Keys.Sum(troop =>
                roster.GetTroopCount(troop));
            int coolingAfter = village.ReturnBatches.Sum(item =>
                item?.GetTotalCount() ?? 0);
            bool countsMatch = removed && readyAfter - readyBefore == moved &&
                coolingBefore - coolingAfter == moved;
            RefreshManpowerCounters();
            if (trace)
            {
                LogCooling(batch, batchIndex, campaignDay, waitBefore,
                    waitAfter, countsMatch ? "MovedToReady" :
                        "CoolingPostconditionMismatch", trigger, village,
                    string.Format(" readyBefore={0} readyAfter={1} " +
                        "coolingBefore={2} coolingAfter={3} moved={4}",
                        readyBefore, readyAfter, coolingBefore, coolingAfter,
                        moved));
                if (!countsMatch)
                    ModLogger.FileError(string.Format(
                        "[PlayerFiefCooling] fief={0} fiefId={1} " +
                        "village={2} villageId={3} day={4} batchIndex={5} " +
                        "troops={6} waitBefore={7} waitAfter={8} result=" +
                        "CoolingPostconditionMismatch removed={9} " +
                        "readyDelta={10} coolingDelta={11}.",
                        _settlement?.Name,
                        _settlement?.StringId,
                        village.VillageSettlement?.Name,
                        village.VillageSettlement?.StringId, campaignDay,
                        batchIndex, moved, waitBefore, waitAfter, removed,
                        readyAfter - readyBefore,
                        coolingBefore - coolingAfter));
            }
            return countsMatch ? moved : 0;
        }

        internal void ShowReadyNotification(int readyTroops)
        {
            if (readyTroops <= 0 ||
                !PlayerFiefDiagnostics.ShouldTracePlayerOwnedFief(_settlement))
                return;

            TextObject message = new TextObject(
                "{=FiefTroopsReady}{SETTLEMENT_NAME}'s feudal troops are ready!");
            message.SetTextVariable("SETTLEMENT_NAME", _settlement.Name);
            MBInformationManager.AddQuickInformation(message);
        }

        private void LogRuntimeCoolingUnavailable()
        {
            if (!PlayerFiefDiagnostics.ShouldTracePlayerOwnedFief(_settlement))
                return;
            foreach (VillageFiefData village in OrderedVillages()
                .Where(item => item.ReturnBatches?.Count > 0))
                ModLogger.FileDebug(string.Format(
                    "[PlayerFiefCooling] fief={0} fiefId={1} village={2} " +
                    "villageId={3} day={4} troops={5} result=FiefRuntimeNotReady " +
                    "reason={6}.", _settlement?.Name, _settlement?.StringId,
                    village.VillageSettlement?.Name,
                    village.VillageSettlement?.StringId,
                    (int)CampaignTime.Now.ToDays,
                    village.ReturnBatches.Sum(batch =>
                        batch?.GetTotalCount() ?? 0),
                    RuntimeInitializationFailureReason ?? "missing"));
        }

        private void LogCooling(FiefReturnBatch batch, int batchIndex,
            int campaignDay, int waitBefore, int waitAfter, string result,
            string trigger, VillageFiefData village, string extra = null)
        {
            ModLogger.FileDebug(string.Format(
                "[PlayerFiefCooling] fief={0} fiefId={1} village={2} " +
                "villageId={3} day={4} trigger={5} batchIndex={6} " +
                "troops={7} waitBefore={8} waitAfter={9} result={10}{11}.",
                _settlement?.Name, _settlement?.StringId,
                village.VillageSettlement?.Name,
                village.VillageSettlement?.StringId, campaignDay,
                trigger ?? "unknown", batchIndex,
                batch?.GetTotalCount() ?? 0, waitBefore, waitAfter, result,
                extra ?? string.Empty));
        }
    }
}
