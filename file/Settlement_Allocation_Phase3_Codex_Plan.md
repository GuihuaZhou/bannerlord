# ModifiedPolitics 封地分配系统第三批施工方案 V1.0

## 一、施工目标

在第一、第二批已经实现的决议接管、地图申领事件及选举调度基础上，实现氏族申领及政治投票计算，产生可供第四批国王裁决、第五批玩家投票界面使用的运行时选举结果。

本批次实现：

- 筛选全部合法获封氏族及具有投票资格的氏族。
- 根据玩家已保存的申领选择、AI 的 50% 随机申领概率，划分申领与非申领氏族。
- 计算 AI 申领预算、实际承诺投入和投票权重。
- 新增独立的氏族合作意愿公共模型。
- 计算非申领 AI 氏族的支持对象、投入或弃权。
- 汇总票数、支持率及议会推荐结果。
- 将计算接入现有 `PrepareElection()`，避免同一运行时决议反复随机计算。

本批次只计算，不执行影响力扣除、关系结算、国王裁决、封地转移及决议完成；不实现正式投票 UI，不新增业务存档字段，不改变前两批的时间规则。所有王国继续走同一套 Mod 流程，正式接管仍默认关闭。

## 二、施工依据及施工前检查

仓库：`GuihuaZhou/bannerlord`。方案制定时 main HEAD：`ff77a003fe02f335139b76f22180ce274fb2b1f9`。

施工时以实际工作区为准，先检查仓库根目录、分支、HEAD、`git status --short`，阅读根目录及目标目录适用的 `AGENTS.md`，不得覆盖其他未提交修改。

### 2.1 现有 Mod 源码

根路径：`ModifiedPolitics/ModifiedPolitics/SettlementAllocation/`。

| 文件 | 本批次参考或修改内容 |
|---|---|
| `Coordinators/SettlementAllocationCoordinator.cs` | `Tick()`、`PrepareElection()`、`_prepared`、现有接管控制 |
| `Models/SettlementAllocationModel.cs` | `GetEligibleClans()`、`WantsSettlement()`、新增预算及投票计算 |
| `Behaviors/SettlementAllocationBehavior.cs` | `TryGetClaimState()`、状态所有权及已有生命周期事件 |
| `Domain/PlayerClaimState.cs` | 保留 Pending / Claim / NotClaim |
| `Diagnostics/SettlementAllocationDiagnostics.cs` | 新增选举计算日志 |
| `Services/SettlementAllocationService.cs` | 保持原有业务状态变更边界 |
| `Persistence/SettlementAllocationSaveDefiner.cs` | 保留已有注册，不新增业务存档 |
| `Patches/SettlementAllocationPatches.cs` | 保留接管边界；核实 AddDecision Prefix 的未使用异常参数 |

第二批实际代码已经在 `Tick()` 中按原生 `TriggerTime` 到期调用 `PrepareElection()`；后者当前通过 `_prepared.Add(decision)` 防止重复输出 `ElectionReady` 日志。第三批直接在此接入，不重新实现调度。

### 2.2 本体参考源码

| 文件 | 参考方法 |
|---|---|
| `code/SettlementClaimantDecision.cs` | `DetermineInitialCandidates()`、`DetermineSupport()`、`GetInfluenceCostOfSupportInternal()` |
| `code/KingdomDecision.cs` | `DetermineSupporters()`、`DetermineSupportOption()`、`NarrowDownCandidates()` |
| `code/KingdomElection.cs` | `DetermineOfficialSupport()`、`HandleInfluenceCosts()`（后者仅供理解边界） |
| `code/ClanPoliticsModel.cs`、`code/DefaultClanPoliticsModel.cs` | 原生影响力与王国政治规则参考，不在本批次修改 |

本体封地分配的基础支持费用为 20 / 60 / 100，官方票数分别为 1 / 2 / 3。本批次只借用这些档位，不调用本体选举计算链，不采用本体候选人前三名限制，也不沿用本体复杂的支持预算、关系加成或最终费用规则。

不得修改 `code/` 下的反编译源码。

## 三、代码组织及职责分工

严格执行 `AGENTS.md` 第 3、7、8 节：业务域优先、职责其次；Model 负责计算，Coordinator 组织流程，Behavior 负责 Campaign 事件与存档，Service 负责状态变更，Patch 仅适配本体，Presentation 负责展示及显式玩家操作。

建议新增及扩展结构：

```text
ModifiedPolitics/ModifiedPolitics/
├── ClanCooperation/
│   ├── Domain/
│   │   └── ClanCooperationType.cs
│   └── Models/
│       └── ClanCooperationModel.cs
└── SettlementAllocation/
    ├── Behaviors/SettlementAllocationBehavior.cs
    ├── Coordinators/SettlementAllocationCoordinator.cs
    ├── Models/SettlementAllocationModel.cs
    ├── Domain/
    │   ├── PlayerClaimState.cs                  # 不修改枚举
    │   ├── ClanVote.cs                         # 新增
    │   └── SettlementElectionResult.cs         # 新增
    ├── Diagnostics/SettlementAllocationDiagnostics.cs
    ├── Services/SettlementAllocationService.cs # 保持原职责
    ├── Persistence/                            # 不新增存档
    ├── Notifications/                           # 保持不变
    ├── Presentation/                           # 不实现正式选举 UI
    └── Patches/                                # 保留既有接管边界
```

文件名可根据现有项目规范小范围调整。支持结果可直接使用 `ClanVote` 表达，无需另建同义的 `SupportResult` 类型。投票档位可用 Model 内部统一常量或有实际用途的小型领域类型表示，禁止多处重复定义费用及票数。

`ClanCooperationModel` 独立于封地分配业务域，不依赖 `SettlementAllocation`。封地分配 Model 调用公共合作模型；本批次不修改军团、联姻、收养、氏族驱逐等其他业务，也不建立跨模块依赖。

Coordinator 持有当前 Campaign 的运行时选举结果，负责按顺序调用 Model；Behavior 继续拥有唯一的玩家申领状态字典。Service 不增加无实际用途的空壳结算接口，Model 不扣费、不写关系、不修改定居点归属。

## 四、统一计算流程

```text
现有 Coordinator.Tick()
    ↓
决议有效、申领询问已结束或无需询问、TriggerTime 到期
    ↓
PrepareElection(decision)
    ↓
获取合法获封氏族 / 合法投票氏族
    ↓
计算申领意愿（玩家读取保存选择，AI 独立随机）
    ↓
构建申领氏族及非申领氏族集合
    ↓
申领 AI 氏族：计算预算并支持自己
非申领 AI 投票氏族：选择支持对象及投入，或弃权
玩家投票氏族：保留真实申领选择，正式投票尚待玩家操作
    ↓
汇总现有投票记录、票数、支持率及议会推荐
    ↓
保存当前 Campaign 内的运行时选举结果
    ↓
第四批国王裁决 / 第五批玩家交互（本批次不执行）
```

所有王国共用此流程。计算对象必须是实际存在于原生 `Kingdom.UnresolvedDecisions` 中且由当前系统接管的 `SettlementClaimantDecision`。不另建权威待处理决议列表。

## 五、获封资格与投票资格

### 5.1 获封资格

复用已有 `SettlementAllocationModel.GetEligibleClans(decision)`，即本体 `SettlementClaimantDecision.DetermineInitialCandidates()` 的客观条件：属于对应王国、不是 `ClanToExclude`、不是雇佣兵、氏族未灭亡且领袖未死亡。

将结果一次性物化为本轮选举的合法氏族集合；不要多次枚举或调用 `NarrowDownCandidates()`，不按原生 merit 选取前三名。

### 5.2 投票资格

新增 `GetEligibleVoters(decision)`，参考本体 `DetermineSupporters()`，但按本次规则区分获封与投票资格：

| 身份 | 申领资格 | 普通投票资格 |
|---|---|---|
| 合法普通封臣 | 是 | 是 |
| 合法王族 | 是 | 是 |
| 被排除的原封地氏族 | 否 | 是（其他资格满足时） |
| 雇佣兵氏族 | 否 | 否 |
| 已灭亡或领袖无效的氏族 | 否 | 否 |

投票者必须属于当前王国，未灭亡，拥有有效且未死亡的领袖，并非雇佣兵。王族普通投票权与第四批国王最终裁决权分开，不能用其中一项替代另一项。

`NonClaimantClans` 表示合法获封但不主动申领的氏族；非申领投票者则是 `EligibleVoters - ClaimantClans`。因此被排除获封的氏族仍可参与支持或弃权，不应因不在 `EligibleClans` 中被漏掉。

## 六、氏族申领意愿

沿用第一批已实现的 API：

```csharp
bool WantsSettlement(Clan clan, Settlement settlement);
```

AI 继续使用 `MBRandom.RandomFloat < 0.5f`。每个合法 AI 获封氏族独立判断，同一次正式选举只调用一次，不根据影响力余额二次筛选或重复抽取。

玩家氏族不调用 AI 随机 API：从 Behavior 的 `TryGetClaimState()` 读取真实选择。`Claim` 加入申领集合，`NotClaim` 不加入；`Pending` 说明申领阶段未结束，不允许准备该轮选举。对于按第二批流程没有玩家询问记录的决议，只认定为没有主动申领确认，不伪造玩家选择，不追加存档记录或重开询问。当前无获封资格时不得加入申领集合。

申领意愿与预算独立。即使氏族没有 20 点影响力，仍可以成为申领者，仍可获得其他氏族支持或被国王选中。

无人申领时保留完整的合法获封氏族集合，不自动选出临时申领者。

## 七、申领预算及投票档位

### 7.1 申领预算

新增 Model API：

```csharp
float CalculateClaimBudget(Clan clan, Settlement settlement);
```

第三批临时公式：

```text
申领预算 = max(0, 当前影响力) × 0.1
```

预算仅表示愿意投入的上限，不是实际扣费。选取不超过预算且不超过当前可用影响力的最高档位。

### 7.2 统一费用和票数

| 档位 | 承诺影响力 | 投票权重 |
|---|---:|---:|
| 无投入 / 弃权 | 0 | 0 |
| 轻度支持 | 20 | 1 |
| 强烈支持 | 60 | 2 |
| 全力支持 | 100 | 3 |

投票权重由实际承诺档位决定，不按影响力线性比例计算。预算不需要强制取整；按实际值与档位阈值比较即可。

示例：

| 当前影响力 | 申领预算 | 承诺投入 | 票数 |
|---:|---:|---:|---:|
| 100 | 10 | 0 | 0 |
| 200 | 20 | 20 | 1 |
| 599 | 59.9 | 20 | 1 |
| 650 | 65 | 60 | 2 |
| 1000 | 100 | 100 | 3 |
| 2000 | 200 | 100 | 3 |

申领 AI 氏族只支持自己；如果最高可用档位为 0，仍保留该氏族的申领身份，可记录目标为自身、投入 0、票数 0。此记录不等同于放弃申领，也不产生有效票。

玩家的实际投入由第五批 UI 决定；本批次不得自动使用 10% 预算替玩家承诺影响力。

不使用本体技能、政策修正改变上述档位；后续费用规则在第四批独立设计。本批次不调用 `ChangeClanInfluenceAction`，也不预扣、冻结或预留影响力。

## 八、氏族合作意愿公共模型

新增 `ClanCooperation/Models/ClanCooperationModel.cs`。

建议 API：

```csharp
float CalculateCooperationScore(
    Clan initiator,
    Clan target,
    ClanCooperationType cooperationType);
```

`initiator` 为评估合作意愿的氏族，`target` 为合作对象。`ClanCooperationType` 本批次仅需定义实际使用的封地分配支持场景，例如 `SettlementAllocation`。其他类型待对应业务真实接入时再添加，不提前修改其他模块。

本批次临时模型：

```text
合作意愿 = 氏族关系（限制在 -100 ～ 100）
```

参考本体 `SettlementClaimantDecision.DetermineSupport()` 中的 `FactionManager.GetRelationBetweenClans(...)`，使用已有原生氏族关系 API，不建立新关系账本。施工时核实实际关系 API 的参数顺序与返回值。

接口保留评估方向，便于后续加入实力、利益、领袖性格及派系等因素；当前仅使用氏族关系，若原生关系是对称的，则本版分值也是对称的，不人为加入方向差异或随机噪声。

合作意愿低不等于主动反对。该模型只返回分数，不在计算中改变氏族关系，不在每次评分时打印日志。

## 九、非申领氏族投票

新增 Model API（签名可按现有代码规范适当调整）：

```csharp
ClanVote DetermineSupport(
    Clan voter,
    Settlement settlement,
    IReadOnlyList<Clan> claimantClans);
```

仅对非申领的合法 AI 投票氏族调用。

### 9.1 支持对象

- 遍历全部主动申领氏族，调用 `ClanCooperationModel` 计算合作意愿。
- 选择最高分申领氏族，分数不大于 0 时弃权。
- 没有任何申领氏族时直接弃权。
- 同分时使用稳定规则，例如按 `Clan.StringId` 的序号比较选择首个；不得因 UI 刷新反复随机。内部 ID 仅用于程序比较，不作日志主要身份。

### 9.2 支持力度

| 合作意愿分数 | 期望投入 | 期望票数 |
|---|---:|---:|
| ≤ 0 | 0 | 0 |
| > 0 且 < 40 | 20 | 1 |
| ≥ 40 且 < 70 | 60 | 2 |
| ≥ 70 | 100 | 3 |

在期望档位基础上按当前可用影响力向下匹配可支付档位。例如评分 82、当前影响力 75，则实际承诺 60、2 票；当前影响力 15 则弃权。

非申领支持的投入不套用申领预算的 10% 限制（上一轮讨论仅对申领预算规定该比例）。本版暂不考虑对方胜率、氏族实力或自己的长期影响力储备。

弃权记录为 `Target = null`、`Influence = 0`、`VoteWeight = 0`。每个合法 AI 投票氏族只产生一份投票记录；不得对多个申领对象同时投票，也不得让一个申领氏族再作为非申领者投票。

玩家非申领时仍可在第五批选择支持其他申领氏族或弃权，本批次不代替玩家计算正式支持行为。

## 十、运行时选举结果及汇总

### 10.1 领域对象

新增 `ClanVote`，建议包含：

```csharp
Clan Voter;
Clan Target;       // 弃权为 null
float Influence;   // 承诺投入，不是已扣除影响力
float VoteWeight;  // 仅 0 / 1 / 2 / 3，可改用 int
```

新增 `SettlementElectionResult`，建议包含：

- 原生 `SettlementClaimantDecision` 引用（不复制权威决议）。
- `EligibleClans`、`EligibleVoters`、`ClaimantClans`、`NonClaimantClans`。
- 各合法 AI 投票者的 `ClanVote` 集合。
- 是否尚待合法玩家投票（例如 `RequiresPlayerVote`）。
- 各申领者票数、支持率及最高票对象集合，可从投票记录推导，不维护另一套独立可写票数账本。

使用只读集合或只读访问方式，确保后续 UI 刷新只读取结果。不要为了保存阶段引入额外持久化对象；结果是当前选举的计算快照，不是新的决议管理列表。

### 10.2 票数与支持率

```text
某申领氏族票数 = 所有 Target 为该氏族的有效 VoteWeight 之和
总票数 = 所有申领氏族票数之和
支持率 = 该氏族票数 / 总票数 × 100%
```

总票数为 0 时，所有支持率为 0，不产生议会推荐，不除以 0。

票数最多且票数大于 0 的氏族为议会推荐候选。若并列第一，保留全部并列对象，不在第三批擅自替国王决定最终获得者。只有一个唯一最高票氏族且投票已经完整时，才是唯一议会推荐对象。

### 10.3 汇总示例

| 氏族 | 申领 | 支持对象 | 承诺影响力 | 票数 |
|---|---|---|---:|---:|
| A | 是 | A | 60 | 2 |
| B | 是 | B | 100 | 3 |
| C | 是 | C | 20 | 1 |
| D | 否 | A | 100 | 3 |
| E | 否 | B | 20 | 1 |
| F | 否 | 弃权 | 0 | 0 |

总计 10 票：A 5 票（50%），B 4 票（40%），C 1 票（10%）。假设全部合法投票者已完成投票，议会推荐 A；国王仍可从全部合法获封氏族中裁决，不限申领者。

### 10.4 玩家尚未正式投票

玩家申领选择只是是否申领，不代表实际投票或承诺投入。对于有普通投票资格的玩家，结果明确标记尚待玩家投票；不生成虚构的玩家投票，不将待投票视为已弃权。

此时 AI 票数、支持率和最高票对象只能作为暂定结果，不能标记整个选举已经完成。玩家没有普通投票资格时，可产生完整的 AI 普通投票结果；国王裁决仍在第四、第五批实现。纯 AI 王国可产生完整投票结果，但本批次仍不得结算。

## 十一、Coordinator 接入及生命周期

### 11.1 扩展 PrepareElection

当前源码：

```csharp
private void PrepareElection(SettlementClaimantDecision decision)
{
    if (_prepared.Add(decision))
        SettlementAllocationDiagnostics.ClaimStage(decision, "ElectionReady");
}
```

将其从仅记录到期日志扩展为一次性选举准备入口。建议由 Coordinator 维护 Campaign 范围的运行时结果索引，例如：

```csharp
Dictionary<SettlementClaimantDecision, SettlementElectionResult>
```

此字典仅缓存计算结果，不持久化、不替代原生待处理决议列表。优先用结果是否已经生成替代 `_prepared` 的重复标记职责；不要保留两个可能不一致的“已准备”状态源。

执行顺序：

1. 验证系统启用、决议仍在原生队列、客观合法、到期且不处于 Pending。
2. 如果已有本轮结果，直接复用，不重复计算随机申领。
3. 物化合法获封及投票氏族集合，读取玩家申领选择。
4. 一次性计算申领集合、AI 投票及汇总。
5. 构造完整运行时结果后发布到结果索引，再记录一次准备完成日志。

不要先永久标记 `_prepared` 再执行可能失败的计算。计算异常应明确记录，不得发布半成品，也不得因失败而每个 Tick 无界地重试抽取申领意愿；沿用项目已有异常处理规范，如需额外失败恢复机制，先报告具体问题，不擅自引入回滚或域冻结。

### 11.2 结果清理与读档

在本体决议被取消、完成或不再存在于本体待处理列表时清理运行时结果；现有 Tick 清理逻辑可扩展，不额外建立周期任务。保持第一、第二批玩家申领状态和地图通知清理机制。

当前结果不存档，重新加载受控测试存档后，已到期决议可能重新计算 AI 随机申领及投票。这是本批次明确的限制，不改变保存的玩家选择及 `TriggerTime`。第四、第五批启用正式流程前，应根据玩家投票界面是否允许中途存档，验证一次正式选举的结果能否跨读档稳定；若需要持久化更多数据，另行取得用户确认。

不得为本批次引入新的业务存档字段、修改既有 SaveDefiner ID、枚举值、字段 ID 或 SyncData Key。保留 `Dictionary<Settlement, PlayerClaimState>` 以及原生地图通知和决议存档机制。

## 十二、集成及兼容性边界

- 保持 `SETTLEMENT_ALLOCATION_PHASE_ONE_TEST` 当前受控编译条件及默认关闭行为，不新增正式开关或配置界面。
- 不修改第一、第二批的三天申领时限、1～3 天正式选举延迟、通知创建、响应、存档及读档规则。
- 不调用 `KingdomElection`、`NarrowDownCandidates()` 或原生 `DetermineSupportOption()` 进行新选举计算。
- 不修改其他王国决议、原生英雄赎回事件、其他模块的计算或共享关系规则。
- 不执行实际影响力、关系、封地归属变更；不发布决议完成事件，不调用 `Kingdom.RemoveDecision()` 完成正常选举（既有客观取消路径保持）。
- 不为第四、第五批提前创建无调用者的结算、UI、存档类。

已知需核实事项：第二批 `AddDecisionPatch.Prefix()` 目前带有未使用的 `Exception __exception` 参数；异常由 Finalizer 使用。施工时验证当前 Harmony 版本是否支持 Prefix 此参数，若属于无效或多余注入，按最小范围移除 Prefix 参数，保留 Finalizer 原有异常处理，并报告该修正及实测结果。不得以此为由重构整个接管系统。

## 十三、日志、汉化及注释

扩展已有 `SettlementAllocationDiagnostics.cs`，遵循 `AGENTS.md` 第 7、8 节及现有 ModLogger / 本地化机制。

| 场景 | 建议等级 | 内容 |
|---|---|---|
| 选举结果准备完成 | Info | 王国、封地、合法获封氏族数、申领数、投票人数、待玩家投票状态 |
| 申领及预算 | Debug | 氏族名称、是否申领、预算、实际承诺投入、票数 |
| 非申领者投票 | Debug | 氏族、支持对象或弃权、合作分、投入、票数 |
| 投票汇总 | Info | 各申领者票数及支持率、暂定/完整、推荐或并列/无推荐 |
| 计算失败 | Error | 对应封地、王国及可定位的异常原因 |

正常业务日志及逐氏族诊断仅在玩家当前王国内打印；玩家无所属王国时不打印逐实体日志。日志过滤不得影响任何王国的实际计算。全局 Patch/配置错误保持系统级诊断。

每个运行时结果只记录一次关键日志，避免每 Tick、每 UI 刷新、每次合作分数调用重复打印。不额外遍历执行随机或业务计算仅为生成日志。

英文基础文本及技术原因码，补充中文本地化，保持占位符一致；中文分类使用 `[封地分配]`，优先显示王国、封地、氏族名称，不以内部 ID 为主要身份。不得在 C# 中硬编码中文可见文本。

新增或修改运行时代码添加文件级说明及必要的函数 XML 文档注释，重点阐明权威状态、随机计算次数、承诺投入不等于扣费，以及运行时结果的生命周期。

## 十四、验收标准

| 编号 | 验收项目 |
|---|---|
| T01 | ModifiedPolitics 编译通过，职责分工符合 AGENTS.md |
| T02 | 所有王国沿用现有 PrepareElection 入口，不改前两批时间规则 |
| T03 | 本体合法获封条件保留，不存在前三候选人限制 |
| T04 | 王族保留普通投票权，被排除获封氏族仍可投票 |
| T05 | 雇佣兵、灭亡或领袖无效氏族不能申领或投票 |
| T06 | 合法 AI 氏族独立 50% 随机申领，每轮只计算一次 |
| T07 | 玩家 Claim/NotClaim 正确覆盖 AI 随机逻辑，Pending 不进入选举 |
| T08 | 无影响力的申领者仍保留申领资格，不强行弃领 |
| T09 | 10% 预算计算正确，20/60/100 阈值及 1/2/3 票正确 |
| T10 | 合作意愿使用原生氏族关系且独立于封地分配业务域 |
| T11 | 非申领 AI 正确选择最高正分申领者，同分处理稳定 |
| T12 | 非申领投票档位及影响力不足降档正确 |
| T13 | 每名合法 AI 投票者仅一份记录，申领者只能支持自己 |
| T14 | 无申领者、零票、并列第一等汇总正确，不除以零 |
| T15 | 多名候选者的票数及支持率计算正确（含本文 10 票示例） |
| T16 | 玩家尚未投票明确标记待操作，不虚构玩家投入或弃权 |
| T17 | 重复 Tick 复用结果，不重复抽签或重复日志 |
| T18 | 决议取消、完成或移出原生队列后清理结果 |
| T19 | 不新增业务存档，已有选择及时间存档保持兼容 |
| T20 | 未调用影响力扣除、关系变更、封地转移或正式结算 |
| T21 | 默认关闭时不改变原生封地分配、其他决议及地图通知 |
| T22 | 日志、汉化、注释符合项目规范 |
| T23 | Harmony Patch 实际安装无错误，受控测试入口能够运行 |

优先使用仓库现有测试设施；对公式边界、集合划分、票数汇总使用可执行的确定性用例。随机规则应通过调用路径检查和合理统计测试验证，不要求有限样本恰好 50%。禁止只检查代码存在就宣称游戏运行、Patch 安装或存档测试通过。

每项实际测试标明 `PASS`、`FAIL` 或 `BLOCKED`，列出实际命令、输出摘要及原因。编译成功不等于游戏运行或存档验收成功；未通过关键门槛不得宣称第三批完整验收。

## 十五、交付要求及后续边界

施工完成后报告实际新增/修改文件、职责与调用链、临时业务公式、结果生命周期、实际 `git diff` 检查和编译测试结果、未验证事项及与方案差异。按项目规范记录当前 HEAD，未经用户明确要求不部署、不提交、不推送。

第四批：实现国王从全部合法获封氏族中裁决、实际影响力及关系结算、封地转移与原生决议完成链。第三批的承诺投入不等于第四批的最终费用。

第五批：实现玩家正式投票及国王裁决 UI、候选列表水平滚动、真实玩家投票接入、整体运行及存档联调。只有完整业务闭环与兼容性验证完成后才考虑正式启用接管。

---

## 本版临时设计说明

50% 的 AI 申领概率沿用已经确定并实现的规则。10% 申领预算、20/60/100 及 1/2/3 档位、关系合作分数与阈值、王族普通投票权和被排除氏族的投票权，来自第三批讨论中的建议，作为本次施工的临时规则而非长期定稿。

为保证施工可执行，文档进一步明确：同分支持目标使用稳定顺序、并列最高票保留全部对象、非申领支持不额外套用 10% 预算、玩家尚未投票时结果仅为暂定、无已保存申领确认时不伪造申领、运行时 AI 结果不跨读档保存。这些是对未明确细节的暂定处理，Codex 不得借此扩展到其他政治业务或实际结算。

本方案基于远程仓库源码核对制定，尚未实际编译、运行游戏或验证真实存档。施工前仍需核实 Harmony 安装、原生关系 API、投票资格及实际测试环境。
