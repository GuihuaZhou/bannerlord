# ModifiedPolitics 封地分配系统第一批施工方案 V1.1

## 一、施工目标

建立独立的封地分配子系统，整体接管本体 `SettlementClaimantDecision` 的业务执行流程。

设计原则：

- 本体负责决议对象、待处理决议列表及基础存档。
- Mod负责封地分配业务流程及政治计算。
- 所有王国使用相同的Mod处理流程，其他王国仅跳过玩家询问环节。
- 不在原生选举算法内部不断插入Patch。
- 不影响其他类型的王国决议。
- 严格遵循 `AGENTS.md` 的代码组织、存档兼容、日志及注释规范。

第一批实现范围：

1. 本体决议流程接管。
2. 本体自动调度及UI入口隔离。
3. 玩家申领状态持久化。
4. 封地分配业务流程框架。
5. 简单的AI氏族申领意愿计算，暂采用50%随机概率。

本批次不实现地图事件、正式投票UI、申领预算、政治支持、国王裁决及最终结算算法。

由于完整业务闭环尚未实现，本批次默认不启用正式接管。

## 二、施工前检查

方案参考 Git 仓库 `GuihuaZhou/bannerlord`，制定时的HEAD为 `73debb9599b8dce239e192e46aa7096f238f1f1b`。

施工时以实际工作区源码为准。

按照 `AGENTS.md` 要求：

- 检查仓库根目录、当前分支、HEAD及工作区状态。
- 阅读适用于 ModifiedPolitics 的项目规范。
- 核对目标函数、Harmony接管方式、存档入口及事件调用关系。
- 不覆盖其他未提交修改。

重点参考本体源码：

| 文件 | 参考函数或字段 |
|---|---|
| `code/Kingdom.cs` | AddDecision、RemoveDecision、UnresolvedDecisions |
| `code/KingdomDecision.cs` | ShouldBeCancelled、TriggerTime |
| `code/SettlementClaimantDecision.cs` | DetermineInitialCandidates、IsAllowed、ShouldBeCancelledInternal |
| `code/KingdomDecisionProposalBehavior.cs` | UpdateKingdomDecisions、OnKingdomDecisionAdded |
| `code/KingdomDecisionsVM.cs` | OnFrameTick、HandleNextDecision、HandleDecision、RefreshWith |
| `code/KingdomElection.cs` | 原生选举执行流程 |
| `code/SettlementClaimantPreliminaryDecision.cs` | ApplyChosenOutcome、GetFollowUpDecision |
| `code/KingdomSettlementVM.cs` | 待处理封地决议查询 |
| `code/KingdomManagementVM.cs` | 交还封地及直接进入决议界面 |

不得修改 `code/` 下的本体反编译源码。

## 三、代码组织及职责划分

### 3.1 目录结构

新增独立业务域：

```text
ModifiedPolitics/ModifiedPolitics/
└── SettlementAllocation/
    ├── Behaviors/
    │   └── SettlementAllocationBehavior.cs
    ├── Coordinators/
    │   └── SettlementAllocationCoordinator.cs
    ├── Models/
    │   └── SettlementAllocationModel.cs
    ├── Services/
    │   └── SettlementAllocationService.cs
    ├── Domain/
    │   └── PlayerClaimState.cs
    ├── Persistence/
    │   └── SettlementAllocationSaveDefiner.cs
    └── Patches/
        ├── SettlementAllocationEntryPatch.cs
        ├── SettlementAllocationSchedulingPatch.cs
        └── SettlementAllocationUIPatch.cs
```

文件名允许根据实际职责进行小范围调整，但必须按照业务域优先、职责其次的原则组织代码。

### 3.2 职责划分

严格按照 `AGENTS.md` 第3节执行。

| 类型 | 职责 |
|---|---|
| Behavior | Campaign事件监听、调度及存档入口 |
| Coordinator | 组织完整业务工作流 |
| Model | 计算决策，不直接修改游戏状态 |
| Service | 执行业务操作及状态变更 |
| Patch | 本体接口适配及流程移交 |
| Persistence | 存档类型注册 |
| Domain | 必要的领域类型及枚举 |

### 3.3 各核心类职责

#### SettlementAllocationBehavior

负责：

- Campaign事件注册。
- 封地分配决议调度。
- 玩家申领状态字典的持有及维护。
- SyncData存档入口。
- 根据本体待处理决议恢复必要的运行时状态。

不负责AI计算及具体政治业务流程。

#### SettlementAllocationCoordinator

负责：

- 统一接收封地分配请求。
- 组织各个业务阶段。
- 调用Model计算业务决策。
- 调用Service执行实际操作。
- 调用Behavior提供的申领状态接口。

不直接操作本体私有字段，不直接扣除影响力，不直接修改封地归属。

#### SettlementAllocationModel

负责：

- 决议客观合法性判断。
- 合法获封氏族筛选。
- AI氏族申领意愿计算。

不执行游戏状态变更，不负责事件发布及存档。

#### SettlementAllocationService

负责本批次需要的实际业务操作：

- 保留并执行本体必要的提案费用处理。
- 将接管的决议加入本体待处理列表。
- 执行决议取消及移除。
- 按本体语义发布必要事件。

后续批次根据实际业务需要增加结算相关Service。

#### Harmony Patch

仅负责：

- 识别接管目标。
- 判断接管功能是否启用。
- 将业务请求转交Coordinator。
- 隔离本体原生执行入口。
- 保证其他决议继续正常运行。

禁止在Patch中实现申领、投票、国王裁决或政治结算算法。

### 3.4 调用关系

```text
Harmony Patch / CampaignBehavior
              │
              ▼
SettlementAllocationCoordinator
              │
              ├── Model：计算
              ├── Service：执行业务
              └── Behavior：申领状态接口
```

Behavior拥有Campaign事件和申领状态，Coordinator组织工作流，Service负责执行，Model负责计算。

不允许仅通过拆分类或增加转发方法实现形式上的职责分离。

第一批仅创建具有实际用途的类及方法，不提前建立大量空壳接口。

## 四、本体流程接管

### 4.1 接管入口

本体文件：

`code/Kingdom.cs`

目标函数：

```csharp
public void AddDecision(
    KingdomDecision kingdomDecision,
    bool ignoreInfluenceCost = false)
```

仅接管 `SettlementClaimantDecision`。

其他类型决议，包括 `SettlementClaimantPreliminaryDecision`，继续使用本体执行流程。

### 4.2 原生执行流程

当前本体 `AddDecision()`：

```text
AddDecision()
├── 扣除提案费用（如果需要）
├── 判断玩家是否参与
├── 发布 OnKingdomDecisionAdded
│
├── 非玩家所在王国
│   └── 立即执行 KingdomElection
│
└── 玩家所在王国
    └── 加入 _unresolvedDecisions
```

### 4.3 新执行流程

```text
Kingdom.AddDecision()
│
├── 其他类型决议
│   └── 继续本体流程
│
└── SettlementClaimantDecision
    └── Mod接管
        ├── 保留必要的提案费用处理
        ├── 保留原生决议创建事件
        ├── 加入本体待处理决议列表
        └── SettlementAllocationCoordinator
```

所有王国的封地分配决议均进入本体 `_unresolvedDecisions`。

不得再为纯AI王国建立即时选举分支。

### 4.4 接管实现要求

优先采用最小范围的Harmony接管方式，尽可能复用本体 `AddDecision()` 的公共逻辑。

如果需要通过Prefix替代目标决议的完整 `AddDecision()`，必须保持：

- 原生 `ignoreInfluenceCost` 语义。
- 原生提案费用计算方式。
- 原生玩家参与判断。
- 原生决议创建事件参数。
- 原生事件发布顺序。

当前本体先发布 `OnKingdomDecisionAdded()`，再将决议加入 `_unresolvedDecisions`。

不得假设事件触发时决议已经加入列表。

不得重复扣除影响力、重复添加决议或重复发布事件。

实际业务操作由Service负责，不在Patch内实现。

## 五、本体自动调度隔离

### 5.1 目标函数

本体文件：

`code/KingdomDecisionProposalBehavior.cs`

```csharp
public void UpdateKingdomDecisions(Kingdom kingdom)
```

本体在该函数中遍历 `Kingdom.UnresolvedDecisions`，执行取消判断及自动选举。

### 5.2 修改方式

仅在当前函数的遍历入口过滤由Mod接管的封地分配决议。

逻辑等价于：

```text
遍历 Kingdom.UnresolvedDecisions
├── 已由Mod接管的封地分配决议：跳过
└── 其他决议：执行完整本体逻辑
```

建议采用精确匹配的局部Harmony Transpiler。

必须保持原生集合类型、枚举器及IL调用签名兼容。

禁止：

- 全局修改 `Kingdom.UnresolvedDecisions` Getter。
- 直接禁止整个 `UpdateKingdomDecisions()` 执行。
- 临时移除并重新添加原生待处理决议来实现过滤。
- 修改其他类型决议的执行条件。
- 建立另一份Mod待处理决议列表。

Transpiler匹配失败时，应保持原生指令不变，记录错误，并禁止新系统启用。

## 六、决议合法性检查

本体文件：

`code/KingdomDecision.cs`

目标函数：

```csharp
public bool ShouldBeCancelled()
```

本体该函数前半部分负责客观合法性检查，后半部分涉及前三候选人筛选及提案氏族投票意愿判断。

对于已接管的封地分配决议，仅保留以下客观判断：

1. 王国是否已经灭亡。
2. 提案氏族是否已经离开所属王国。
3. 是否满足原生 `IsAllowed()`。
4. 定居点是否仍属于该王国。

第四项参考：

```text
SettlementClaimantDecision.cs
└── ShouldBeCancelledInternal()
```

不再使用原生前三候选人及投票意愿判断作为取消依据。

客观合法性判断由Model负责，实际取消操作由Service负责。

取消决议时，复用本体移除及取消事件机制，并清理对应玩家申领状态。

其他类型决议继续执行完整本体判断。

不额外设计复杂的异常管理、回滚、补偿或存档迁移系统。

## 七、本体UI入口隔离

本体文件：

`code/KingdomDecisionsVM.cs`

重点函数：

```text
OnFrameTick()
HandleNextDecision()
HandleDecision()
RefreshWith()
```

要求：

- 不允许已接管的封地分配决议进入原生决议询问流程。
- 不允许创建原生 `KingdomElection` 处理已接管决议。
- 不允许进入原生封地分配投票界面。
- 不影响其他类型决议的正常显示及处理。

重点注意：

`HandleNextDecision()` 会选择尚未查看的第一条待处理决议。

不能仅在 `HandleDecision()` 中直接返回，否则封地分配决议可能长期占据队列首位，导致其他决议无法显示。

同时需要考虑：

- `OnFrameTick()` 自动发现待处理决议。
- `GetFollowUpDecision()` 获取后续决议。
- `KingdomSettlementVM` 直接打开待处理封地决议。
- `KingdomManagementVM` 在交还封地后直接进入决议界面。

应在必要的UI入口进行局部过滤及保护，不修改全局待处理决议列表。

本批次不修改GUI XML，不实现新投票界面。

## 八、存档机制

### 8.1 本体存档

继续复用：

```text
Kingdom._unresolvedDecisions
SettlementClaimantDecision
KingdomDecision.TriggerTime
```

本体待处理决议列表是唯一权威数据源。

不新增Mod决议对象，不重复保存封地、王国、提案氏族等本体已有字段。

### 8.2 玩家申领状态

本体 `SettlementClaimantDecision.Settlement` 为单个定居点对象，并非列表。

使用 `Settlement` 作为Key，仅额外保存玩家申领状态。

```csharp
public enum PlayerClaimState
{
    Pending = 0,
    Claim = 1,
    NotClaim = 2
}
```

在 `SettlementAllocationBehavior` 中维护：

```csharp
private Dictionary<Settlement, PlayerClaimState>
    _playerClaimStates =
        new Dictionary<Settlement, PlayerClaimState>();
```

状态定义：

| 状态 | 含义 |
|---|---|
| Pending | 等待玩家选择 |
| Claim | 玩家主动申领 |
| NotClaim | 玩家不主动申领，包括超时 |

通过 `CampaignBehaviorBase.SyncData()` 保存字典。

建议使用独立且稳定的SaveKey：

```text
_modifiedPoliticsSettlementClaimStates
```

### 8.3 存档注册

新增：

```text
SettlementAllocationSaveDefiner.cs
```

仅注册必要的：

- PlayerClaimState枚举。
- Dictionary<Settlement, PlayerClaimState>容器。

参考仓库已有的：

```text
HeroOffices/Persistence/HeroOfficeSaveDefiner.cs
SettlementEconomy/Persistence/SettlementPopulationSaveDefiner.cs
```

施工前检查整个仓库已有SaveDefiner ID，避免冲突。

不得修改现有存档类型ID、字段ID及SyncData Key。

不新增 `SettlementAllocationData` 等用于重复保存决议信息的存档对象。

### 8.4 状态生命周期

| 事件 | 操作 |
|---|---|
| 需要询问玩家 | 初始化为Pending |
| 玩家选择是 | 更新为Claim |
| 玩家选择否 | 更新为NotClaim |
| 玩家超时 | 更新为NotClaim |
| 决议完成或取消 | 删除对应记录 |
| 不需要玩家交互 | 不创建玩家申领记录 |

第一批实现必要的状态读取、写入、清理及持久化接口，不提前实现地图事件。

旧存档不存在该字典时，初始化为空字典即可。

需要核实同一定居点是否可能同时存在多个有效封地分配决议。

如果发现Settlement作为Key存在冲突，记录具体场景并报告，不得擅自扩大存档结构或静默覆盖申领状态。

### 8.5 时间字段

优先复用本体 `KingdomDecision.TriggerTime`。

后续使用规则：

| 阶段 | TriggerTime含义 |
|---|---|
| 等待玩家响应 | 地图事件截止时间 |
| 等待正式投票 | 正式投票发起时间 |

第一批核实该字段的访问方式及其他原生业务依赖。

特别检查 `KingdomDecisionProposalBehavior` 中根据TriggerTime清理历史决议的逻辑。

所有新增业务时间统一使用游戏日（day）。

本批次不提前实现两个3天的计时流程，不新增时间存档字段。

## 九、Mod业务流程框架

统一由 `SettlementAllocationCoordinator` 组织全部王国的封地分配。

完整目标流程：

```text
SettlementAllocationCoordinator
│
├── 接收本体封地分配决议
├── 判断是否需要玩家交互
│   ├── 是：询问玩家申领意愿
│   └── 否：跳过询问
│
├── 等待正式投票
├── 筛选合法获封氏族
├── 计算氏族申领意愿
├── 计算申领预算
├── 非申领氏族投票
├── 国王裁决
├── 执行封地分配结算
└── 移除决议
```

所有王国采用相同的业务执行链。

第一批只实现当前实际需要的流程入口、接管操作及必要计算接口。

不得为了后续阶段提前创建大量没有实际调用者的空壳方法。

## 十、AI氏族申领意愿

在 `SettlementAllocationModel` 中实现简单的申领意愿API。

```csharp
public bool WantsSettlement(
    Clan clan,
    Settlement settlement)
{
    return MBRandom.RandomFloat < 0.5f;
}
```

要求：

- 暂时采用50%的随机申领概率。
- 每个合法AI氏族独立判断。
- 每次正式选举只计算一次。
- 不在周期性检查及UI刷新过程中重复随机。
- 玩家使用主动选择，不进行随机判断。
- 不限制申领氏族数量。

合法获封氏族筛选参考：

```text
SettlementClaimantDecision.cs
└── DetermineInitialCandidates()
```

保留本体客观获封资格条件，但不调用 `NarrowDownCandidates()`，不限制前三个候选氏族。

本批次仅提供计算能力，不在尚未实现完整选举的正式游戏流程中提前执行随机申领。

50%概率仅用于申领意愿，不涉及申领预算。

## 十一、模块初始化及接管控制

参考：

`ModifiedPolitics/ModifiedPolitics/Main.cs`

沿用现有初始化机制：

```text
OnSubModuleLoad()
└── Harmony.PatchAll(assembly)

OnGameStart()
└── campaignStarter.AddBehavior(...)
```

注册 `SettlementAllocationBehavior`，按当前Campaign生命周期创建所需业务组件。

要求：

- 不新增跨Campaign的全局可变对象引用。
- 不在不同Campaign之间保留申领状态及决议缓存。
- 不重复注册Campaign事件。
- 不改变其他模块初始化行为。

第一批采用统一接管控制，默认关闭正式接管。

接管关闭时：

- 所有Patch放行原生流程。
- 不生成新的玩家申领记录。
- 不改变本体决议时间。
- 不影响现有封地分配及其他王国决议。

接管能力必须作为整体启用，不允许部分Patch生效而其他接管环节未就绪。

所有必要Patch及业务组件验证通过之前，不得启用正式接管。

第一批可通过受控测试验证入口接管、状态存档及调度隔离，但不得让未完成的封地分配业务在正常游戏中处于永久等待状态。

不提前增加正式玩家配置界面。

## 十二、日志、汉化及代码注释

严格遵循 `AGENTS.md` 第7节、第8节。

### 12.1 日志

| 场景 | 日志等级 |
|---|---|
| 接管初始化结果 | Info |
| 决议接管 | Info |
| 决议取消及原因 | Info |
| 申领状态变化 | Debug |
| AI申领意愿计算 | Debug |
| 记录冲突 | Warn |
| Patch匹配失败 | Error |

正常业务及逐氏族诊断仅在玩家所在王国内打印。

玩家没有所属王国时，不输出逐王国、氏族、封地业务诊断。

全局Patch安装失败等系统级错误保留必要日志。

要求：

- 使用现有ModLogger及王国过滤机制。
- 英文基础文本及技术原因码。
- 使用本地化机制，补充中文翻译。
- 中文日志类别建议为 `[封地分配]`。
- 优先显示封地、王国、氏族的可读名称。
- 不在周期性扫描中重复输出相同日志。
- 日志不得触发或重复执行任何业务操作。

### 12.2 代码注释

新增运行时代码文件应包含文件级注释，说明：

- 所属业务域。
- 权威数据所有者。
- 主要集成及兼容性边界。

公共和内部业务API，以及涉及存档、状态变更、AI和Harmony特殊语义的方法，应提供必要的XML文档注释。

重点说明业务意图、状态所有权、执行顺序及存档兼容要求。

## 十三、验收标准

| 编号 | 验收内容 |
|---|---|
| T01 | ModifiedPolitics编译通过 |
| T02 | 代码职责划分符合AGENTS.md |
| T03 | 仅接管SettlementClaimantDecision |
| T04 | 所有王国使用相同接管流程 |
| T05 | 本体待处理列表为唯一权威数据源 |
| T06 | 不重复添加决议、扣除提案费用或发布创建事件 |
| T07 | 已接管决议不进入原生自动选举 |
| T08 | 已接管决议不进入原生投票界面 |
| T09 | 不阻塞其他王国决议处理 |
| T10 | 玩家申领状态能够保存及恢复 |
| T11 | 决议取消时正确清理申领记录 |
| T12 | 合法AI氏族独立使用50%申领概率 |
| T13 | 必要Patch匹配失败时不发生部分接管 |
| T14 | 默认关闭时原生封地分配正常运行 |
| T15 | 日志、汉化及代码注释符合AGENTS.md |

通过实际代码检查、编译及可执行测试验证。

需要游戏环境或真实存档才能验证的项目，应明确标记 `PASS`、`FAIL` 或 `BLOCKED`。

不得将编译成功视为存档兼容性或游戏运行验收成功。

## 十四、后续批次边界

以下内容已确定，但不在第一批施工。

### 第二批：地图事件及计时

- 地图事件仅参考本体Hero赎回事件。
- 玩家最多有3个游戏日响应。
- 超时未处理默认不主动申领。
- 地图事件结束后3个游戏日内发起正式投票。
- 其他王国跳过玩家询问，直接进入相同的选举准备流程。
- 所有业务时间使用day。

### 第三批：氏族申领及政治支持

实现正式申领意愿模型、申领预算、氏族合作意愿及投票模型。

### 第四批：国王裁决及结算

国王从全部合法获封氏族中裁决，完成封地转移、影响力及关系结算。

### 第五批：正式投票UI及整体联调

参考本体投票UI，候选氏族列表支持水平滚动，不限制候选人数量。

## 十五、施工交付要求

施工完成后，按照AGENTS.md要求：

1. 给出实际新增及修改文件列表。
2. 说明各类职责及实际业务调用链。
3. 说明Harmony目标函数、接管方式及隔离范围。
4. 说明存档实现及数据所有权。
5. 检查git diff并报告实际编译和测试结果。
6. 报告未验证事项、兼容性风险及与本方案存在的差异。
7. 不自动部署、不自动提交Commit。

第一批以建立可靠、职责清晰、可验证的封地分配接管框架为目标，不要求立即改变正式游戏中的封地分配结果。
