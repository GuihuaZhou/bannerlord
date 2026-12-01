# 03 · 封建兵实际权重持久化、更新与生命周期

## 任务与前置条件

依赖阶段01（每封地独立模板、三个预设、零权重、Update + 主动缓存失效）和阶段02（统一权重 Behavior、职业兵旧存档兼容）。在同一个 Behavior 增加独立封建兵字典；不新增独立封建兵 CampaignBehavior，不在 FiefPartyData 增加持久化权重字段。不修改 UI 布局；本阶段提供玩家 UI 所需后台接口。

本文用 `SettlementRecruitmentPreferenceBehavior` 指统一 Behavior；若阶段02为兼容而保留 `SettlementProfessionalPreferenceBehavior` CLR 类型，全部调用使用实际类型，不另注册一个。路径相对于 `ModifiedArmy/ModifiedArmy/`。先阅读 AGENTS.md/agent.md，核对前两阶段 API、当前分支及未提交修改。只做本阶段。

## 1. 数据结构及存档

新增 `Recruitment/Preferences/Models/SettlementFiefPreferenceRecord.cs`，命名空间同现有职业兵 Record：

```csharp
public sealed class SettlementFiefPreferenceRecord
{
    [SaveableProperty(1)] public string SettlementId { get; set; }
    [SaveableProperty(2)] public string OwnerClanId { get; set; }
    [SaveableProperty(3)] public string TemplateId { get; set; }
    [SaveableProperty(4)] public Dictionary<string,int> ActiveWeights { get; set; }
        = new Dictionary<string,int>();
}
```

统一 Behavior 维护 `_professionalRecords`（既有）和 `_fiefRecords`（新增 Dictionary<string, SettlementFiefPreferenceRecord>）。外层 Settlement.StringId，内层 Troop.StringId，保存实际完整权重（包含0），不保存 mode，不保存运行时模板/CharacterObject 引用，不在 FiefPartyData 增加 SaveableProperty。持久化唯一数据源为 Behavior。模式只用于由 XML 取整套配置。

`SyncData` 保留职业兵旧 key、新增 `modifiedarmy_settlement_fief_preferences_v1`，null 初始化为空字典。`Fief/Models/FiefPartyManager.cs` 内 `FiefSaveDefiner` 当前 base=20251116、既有类ID1～12，职业兵=11、VillageFiefData=12。核对本地历史/新增类型后使用未占用 ID（建议13），注册新 Record 和 `Dictionary<string, SettlementFiefPreferenceRecord>`。`Dictionary<string,int>` 已注册，不重复定义或重排既有 ID。无雇佣兵字段/占位。

## 2. 数据来源和接口

XML Profiles：三种预设的只读原始数据；_fiefRecords：实际权重持久化；独立 `_troopEntries`：实际运行时权重。日常生产不查询 Behavior，继续依赖 entry.Weight。Behavior 不直接调用 entry.UpdateWeight；统一使用阶段01 `FiefPartyData.UpdateTroopWeights(weights)` 清除村庄缓存。

对外 API（可按实际代码调整签名，但职责一致）：

```csharp
public IReadOnlyDictionary<string,int> GetFiefWeights(Settlement settlement);
internal IReadOnlyDictionary<string,int> ReconcileFiefWeights(
    Settlement settlement, FiefPartyTemplate template);
public bool TrySetFiefWeights(Settlement settlement, FiefWeightMode mode, Clan actor);
```

`GetFiefWeights` 为只读快照：已就绪使用实际运行时 Entry（应与合法记录一致），未就绪不提供可提交的伪模板；UI 应禁用封建兵页应用或显示不可用。模板原始预设通过 `GetTroopWeights(mode)` 取得，不能从已经改变的 Weight 推导 Default。FiefPartyManager 必须使用已有获取城镇/城堡 FiefPartyData 的入口，必要时提供内部只读查找（不隐式创建/初始化）；不为村庄或 AI UI 创建记录。无效输入明确失败，不默认为任意封地。

## 3. 权重恢复与校验规则

对目标封地校验 IsFortification、owner、实际解析后的 TemplateId（港口 fallback 时不能用 ExpectedTemplateId）、合法根 ID 集合。使用当前模板的**全部基础兵种**，不使用 `ProfessionalRecruitmentEligibilityModel`，不受兵营等级、库存、当前权重是否0影响。

- 新游戏、旧档没有记录、记录 owner/template identity 不匹配：使用原始 Default；玩家可建立默认记录；AI 默认且可不存记录（建议移除非玩家自定义记录，避免陈旧权重复活）。
- 存档中同 owner/template 的合法权重：保留实际值。XML 模式数字改变不得覆盖；新增兵种用该兵种 Default，移除旧兵种键；所有权重须为非负整数，完整键集合，正权重和大于0，遵守阶段01结构根及算术校验。
- 负值、null/无效记录、同步后全零或结构禁用根获得正权重：回退整套合法 Default，记录一次有 settlement/template/reason 的日志。未知/删除兵种键不是整体回退理由，按上条同步。
- 不使用职业兵0～9裁剪。读取/同步失败不能以部分数据修改运行时模板；Default 本身不合法时沿原模板初始化失败路径处理。

建议分离内部“计算/校验完整权重快照”与“应用并提交记录”两个步骤；Reconcile 不在模板 Update 成功前覆盖已有有效持久化记录。允许新旧字典字段未初始化时正常恢复；同一状态重复 reconcile 幂等，不反复失效缓存或刷日志。

## 4. 关键初始化顺序（不能只在最终 Recovery 中恢复）

实际源码：`FiefPartyManager.OnSessionLaunched` 先 `InitAllEnableTroops()`、`InitializeFiefData()`、`ClearRetiredPlacementRecoveryFlags()`、`RemoveInvalidPersistentFeudalTroops()`，新游戏还会 `InitializeNewGameFiefTroops()`，之后各类索引/服役恢复。`FiefPartyData.InitialFeifPartyData()` 在解析模板后校验 native militia、修复村庄、`SyncManpowerCounters()`、最后 `IsRuntimeReady=true`。`CampaignRecoveryCoordinator` 在 Main 最后注册，既有 OnGameLoadFinished 调 FinalizeRecovery(false) 可能早于 Fief 初始化，OnSessionLaunched 调 FinalizeRecovery(true) 才设置 Ready。

因此必须在 `InitialFeifPartyData()` **创建独立模板后、首次配额/生产/供养查询和 SyncManpowerCounters 前**恢复实际权重。建议先完成必要村庄容器/修复且无配额查询，再调用统一 Behavior 的初始化/恢复接口，使用传入 settlement/template 或 FiefPartyData（不要要求 IsRuntimeReady 已真，也不要从尚未完成初始化的 manager 再递归获取 FiefPartyData）；确保任何先行配额缓存也被 Update 主动失效。检查加载的 SyncData 已完成、模板可用；若不能保证，设置原有 runtime failure reason 并阻止生产，不能静默用默认覆盖旧玩家记录。新游戏初始兵力使用该时点的实际权重。

`CampaignRecoveryCoordinator.RevalidateAfterCampaignRecovery()` 保留职业兵行为；封建兵部分只对已经就绪的实例做一致性校验/修复，尚未创建实例时跳过，不能提前抹掉存档或创建第二实例。最终 Ready 前验证所有可用封地状态一致。不要调整整个 RecoveryCoordinator 的阶段/事件顺序来规避问题。

## 5. 玩家提交事务

`TrySetFiefWeights(settlement, mode, actor)`：

1. 校验非空、城镇/城堡、actor == Clan.PlayerClan == settlement.OwnerClan、CampaignRecoveryCoordinator 已 Ready、FiefPartyManager session ready、FiefPartyData.IsRuntimeReady；未知 mode 拒绝。UI 应另校验打开时 owner/template identity 未变化。
2. 从独立模板的不可变 Profiles 获取完整预设快照，校验合法且对应当前实际 template ID/根集合。准备完整新 Record（包括实际权重及身份），不修改现有 Record。
3. 调用阶段01 `FiefPartyData.UpdateTroopWeights(weights)`（统一运行时入口；更新原 Entry、清除全部关联村庄缓存）；失败不得写记录，返回 false。运行时权重与存档权重提交保持一致；在单线程 campaign callback 内无事件回调/部分写入，若出现可恢复提交异常，应恢复旧权重/缓存并报告失败，不吞异常。
4. 成功替换 `_fiefRecords[settlement.StringId]`，返回 true；重复相同权重允许幂等成功，不重建升级树、不重新生产、不清兵、不改变 Hearth。

日志沿现有诊断/本地化风格（中文，短标签，按玩家相关过滤，异常持久化日志）；不每次读取重复打印。UI 后续根据 bool 决定是否关闭/提示错误。

## 6. 所有权及生命周期

统一 Behavior 已订阅 OnSettlementOwnerChangedEvent、OnClanChangedKingdomEvent。保持职业兵监听行为不变。封建兵处理：

- 跨家族易主（玩家→AI、AI→玩家、AI→AI）：目标封地运行时恢复 XML Default 并清配额缓存；旧自定义记录不得复活；新玩家可保存默认快照，AI 删除记录。相同家族更换领主保留权重。
- 家族更换王国但 owner/template 不变：封建兵权重不重置；模板 ID 或结构实际变化时按同步规则处理。
- AI 封地不允许玩家提交，任何旧非默认记录忽略/删除。兵营等级变化不删除封建兵权重。
- `FiefPartyManager` 现有所有权回调先 `DetachForeignFiefServiceAfterCapture(settlement)`，再 `fiefData.OnSettlementOwnerChanged()`；Main 中 manager 先于权重 Behavior 注册。必须保持现有服役解绑/Hearth处理不变。检查事件顺序，确保权重恢复在下一次权重敏感查询或生产前完成，且同一事件不在 manager 和 Behavior 重复执行重置。建议 Behavior 负责唯一权重重置，manager 必要时通过内部入口协调，而非再写一个权重 owner handler；若顺序需在 manager 原事件同步触发，则让统一 Behavior 提供方法，并在独立监听中避免重复调用。若未就绪则删旧记录，后续初始化按默认恢复，不隐式创建模板。
- 不改每周 AI 超额清理阈值、不新增玩家超额清理、不在权重更新时回收任何兵员；易主本身原有处理继续存在。

## 7. 修改范围与验收

主要文件：统一 Behavior、Record、`FiefSaveDefiner` 所在 FiefPartyManager.cs、`FiefPartyData.cs` 初始化、必要时 manager 运行时访问/事件协调、`CampaignRecoveryCoordinator.cs` 恢复校验。无需修改阶段01配额公式或职业兵生产算法，不加 UI。

| 场景 | 期望 |
|---|---|
| 旧档只有职业兵配置 | 职业兵不丢失；封建兵默认 |
| 玩家同文化两城分别质量、数量，保存再读 | 恢复实际字典含0，Entry 对应独立实例，配额一致 |
| 模拟 XML 预设数字修改 | 旧合法权重不自动跟随新预设；重新选择才更新 |
| 新增/删除模板兵种；非法负值/全零 | 按上述迁移和 fallback 规则，无异常或全零配额 |
| 兵营降级/升级 | 封建兵实际权重不变，生产仍受兵营限制 |
| 非所有者、AI、未知模式、尚未就绪 | 提交拒绝，记录/运行时/兵员不变 |
| 当天连续质量→数量→默认 | 下一次配额查询立即生效，旧缓存不残留 |
| 玩家→AI→玩家，同家族换领主 | 跨家族默认；同家族保留；无旧权重复活 |
| 有零权重 Ready/Serving/Cooling 的读档 | 兵种身份、供养和返回保持原行为，无强制清理 |
| 重复恢复调用 | 幂等，不重建兵力或重复写日志 |

至少用真实存档验证持久化和易主（无法启动游戏明确报告）。检查 `git diff --check`、编译 ModifiedArmy，报告实际命令结果、初始化顺序、存档注册 ID 与未验证风险；不部署/提交。建议 commit `fix(recruitment): persist settlement feudal troop weights`。
