# 02 · 统一招募权重 Behavior（职业兵兼容重构）

## 任务与边界

依赖阶段01已经完成。将现有 `SettlementProfessionalPreferenceBehavior` 扩展为统一的定居点招募权重管理 Behavior，目标名称 `SettlementRecruitmentPreferenceBehavior`。本阶段仅迁移现有职业兵管理，保持完整的职业兵功能、存档和 UI 行为，不新增封建兵存档或操作，不实现雇佣兵。阶段03在此唯一 Behavior 中增加独立封建兵字典。

路径相对于 `ModifiedArmy/ModifiedArmy/`。先阅读 AGENTS.md/agent.md 和当前源码，检查未提交改动。只完成本阶段，编译回归，不部署、不提交。

## 1. 当前实现及引用点

- `Recruitment/Preferences/Behaviors/SettlementProfessionalPreferenceBehavior.cs`：`_records` 是 `Dictionary<string, SettlementProfessionalPreferenceRecord>`；通过 `SyncData("modifiedarmy_settlement_professional_preferences_v1", ref _records)` 存档；`MaximumCustomWeight=9`，NormalizeWeight 限定 0～9。
- `Recruitment/Preferences/Models/SettlementProfessionalPreferenceRecord.cs`：SaveableProperty 1 SettlementId、2 OwnerClanId、3 TemplateId、4 ActiveWeights（Dictionary<string,int>）。
- `Fief/Models/FiefPartyManager.cs` 中 `FiefSaveDefiner`（base ID 20251116）：职业兵 Record 注册 ID 11；已注册 `Dictionary<string, SettlementProfessionalPreferenceRecord>` 和 `Dictionary<string,int>`。
- `Main.cs` 注册 Behavior；`ForceManagement/Behaviors/CampaignRecoveryCoordinator.cs` 调用 `RevalidateAfterCampaignRecovery()`；`Recruitment/Pools/Behaviors/SettlementManpowerProductionBehavior.cs` 调用 Reconcile、GetEffectiveWeights；`Recruitment/Preferences/Presentation/` 下 MenuBehavior、ScreenService、VM、TroopItemVM 都引用当前类型及方法。
- `ProfessionalRecruitmentEligibilityModel` 和 `ProfessionalPreferenceDiagnostics` 现有实现继续使用，不重写职业兵资格判断。

## 2. 重构目标与 API

最终只注册一个权重管理 Behavior。保留当前职业兵 Record 的类型、字段、命名空间、序列化 ID；将字段 `_records` 可重命名为 `_professionalRecords`，不改变其类型。目标 API：

```csharp
public IReadOnlyDictionary<string,int> ReconcileProfessionalWeights(Settlement settlement);
public IReadOnlyDictionary<string,int> GetProfessionalWeights(Settlement settlement);
public bool TrySetProfessionalWeights(Settlement settlement,
    IReadOnlyDictionary<string,int> weights, Clan actor);
internal static int NormalizeProfessionalWeight(int value);
public void RevalidateAfterCampaignRecovery();
```

保持 MaximumCustomWeight=9。旧的 Reconcile、GetEffectiveWeights、TrySetWeights、NormalizeWeight 可一次性重命名并更新所有调用点；若存在公共 API 或兼容需要，保留薄转发（不能实现第二套逻辑）。搜索所有实际 C# 引用，包含 Main.cs、RecoveryCoordinator、SettlementManpowerProductionBehavior 与 UI，不以过期实施文档代替源码。不得全局替换无关同名方法。

## 3. 严格保留职业兵行为

迁移方法体，而非重新实现算法：

- Reconcile：按当前 `ProfessionalRecruitmentEligibilityModel.Evaluate` 获得合法模板/兵种；根据 owner clan/template ID 重建；删除失去资格的键，新加入键使用 XML 默认值，旧值归一化；对外返回副本。
- GetProfessionalWeights：保持现有只读查询及 fallback，不改变候选生成语义。
- TrySetProfessionalWeights：保持 actor/owner 验证、完整合法键校验和0～9范围；成功提交后仍调用 `FilterProfessionalOffers(settlement)`，避免已禁用兵种的职业兵候选残留。
- 保留 OnSettlementOwnerChanged（同家族保留并 reconcile，跨家族删除记录并调用 `InvalidateProfessionalOffersForOwnershipChange`）；OnClanChangedKingdom 继续按原规则同步资格；保留恢复阶段 `RevalidateAfterCampaignRecovery()`。
- 维持职业兵现有 UI：740×512、原列表、加减按钮、恢复默认、应用、取消、ESC、百科跳转和现有资源管理。本阶段只调整类型/API 依赖，不改布局、不改菜单文字或职业兵存储语义。

## 4. 存档兼容：实施前必须核查

不得把“SyncData key 不变”视为已证实存档兼容。先查看项目已有 TaleWorlds 反编译代码（若有）或本地游戏程序集实现，检查 CampaignBehaviorBase 的行为身份/数据存储定位（例如 CampaignBehaviorManager、IDataStore 实现）是否包含 CLR 类型名或 StringId。记录所核实的机制与依据。

- 若确认兼容：可将类/文件重命名为 `SettlementRecruitmentPreferenceBehavior`，保持旧 SyncData key 字面值不变，更新全部 `GetCampaignBehavior<T>()` 和 Main 注册。
- 若重命名会导致旧记录找不到、或缺乏足够证据/无法完成迁移验证：**优先保留旧 CLR 类型名和原注册身份**，在原唯一 Behavior 中扩展职责；必要时文件名与类型名保持一致。文档后续的统一 Behavior 名指实际采用的唯一类型。不要为追求命名而清空旧记录，也不要同时注册两个权重 Behavior、重复订阅事件。若确需临时迁移器，必须先证明数据定位机制，并单独报告设计及风险，不引入第二长期权威数据源。

始终保留：

```csharp
dataStore.SyncData("modifiedarmy_settlement_professional_preferences_v1",
    ref _professionalRecords);
_professionalRecords ??= new Dictionary<string, SettlementProfessionalPreferenceRecord>();
```

不修改 `FiefSaveDefiner` 的既有 ID 11、容器注册或 Record SaveableProperty 编号，不新增空雇佣兵记录，不改现有 FiefPartyData 保存结构。

## 5. 测试/验收与交付

| 验证项 | 预期 |
|---|---|
| 修改前旧存档：至少两个同文化封地有不同非默认职业兵权重，包含0 | 新版本读档保留全部符合当前资格的实际权重 |
| 保存新档再重新读取 | 权重仍正确；没有重复记录或重复 Behavior |
| 原 UI 加减、恢复默认、应用、取消、ESC、百科返回 | 完全保持原行为 |
| 0权重职业兵已有未消耗候选 | 仍按原 FilterProfessionalOffers 规则处理 |
| 兵营/文化资格变化 | 继续按原 Reconcile 规则同步 |
| 同家族易主 / 跨家族易主 | 原行为不变 |
| 新游戏 / 老存档无权重字段 | 原默认初始化逻辑正常 |

检查 `git diff --check`，搜索旧类型/API 残留（保留旧身份时应符合实际命名选择），编译 ModifiedArmy。真实旧档游戏验证无法执行时明确报告“未验证”，不要宣布迁移成功；选择保留旧身份的稳妥方案。交付时注明阶段03应使用的最终类名、API、存档身份验证结论、变更文件和测试结果。建议 commit `fix(recruitment): consolidate settlement weight management`。不部署/提交。
