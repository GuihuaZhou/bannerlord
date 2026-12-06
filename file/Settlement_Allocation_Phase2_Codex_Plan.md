# ModifiedPolitics 封地分配系统第二批施工方案 V1.0

本方案基于第一批已经实现的代码及最新补充的本体反编译源码，直接扩展现有 `SettlementAllocation` 业务域，不重新设计第一批架构。

## 一、施工目标

在第一批封地分配接管框架的基础上，实现玩家申领地图事件及正式选举时间调度。

本批次实现：

1. 封地分配决议初始化。
2. 玩家申领资格判断。
3. 玩家申领地图通知。
4. 玩家申领意愿询问。
5. 地图事件超时及移除。
6. 正式选举时间调度。
7. 地图通知存档及读档恢复。
8. 统一的正式选举准备入口。

所有王国使用相同的Mod业务流程，其他王国仅跳过玩家询问。

本批次不实现申领预算、氏族投票、国王裁决、最终结算及正式投票UI。

完整封地分配闭环实现前，继续保持正式接管默认关闭。

## 二、施工依据

仓库：`GuihuaZhou/bannerlord`

方案制定时HEAD：

```text
2e762642fefb0399c5120400d2f9ec4310bc52ef
```

施工前重新检查实际HEAD、工作区及适用的 `AGENTS.md`。

### 2.1 本体参考源码

地图事件业务逻辑仅参考英雄赎回事件。

| 文件 | 参考内容 |
|---|---|
| `code/RansomOfferCampaignBehavior.cs` | 通知创建、玩家询问、响应及超时处理 |
| `code/RansomOfferMapNotification.cs` | 通知数据结构、存档及有效性判断 |
| `code/RansomNotificationItemVM.cs` | 点击通知、取消事件及通知移除 |
| `code/MapNotificationItemBaseVM.cs` | 地图通知交互基础接口 |
| `code/MapNotificationVM.cs` | 通知类型注册及移除机制 |
| `code/CampaignInformationManager.cs` | 通知创建、重复检查、存档及恢复 |
| `code/InformationData.cs` | 通知数据基类 |
| `code/KingdomDecision.cs` | TriggerTime |
| `code/Kingdom.cs` | 原生待处理决议列表 |
| `code/SettlementClaimantDecision.cs` | 获封氏族资格 |

不得修改本体反编译源码。

### 2.2 第一批现有实现

直接复用：

```text
ModifiedPolitics/ModifiedPolitics/SettlementAllocation/
├── Behaviors/SettlementAllocationBehavior.cs
├── Coordinators/SettlementAllocationCoordinator.cs
├── Models/SettlementAllocationModel.cs
├── Services/SettlementAllocationService.cs
├── Diagnostics/SettlementAllocationDiagnostics.cs
├── Domain/PlayerClaimState.cs
├── Persistence/SettlementAllocationSaveDefiner.cs
└── Patches/SettlementAllocationPatches.cs
```

不得重新建立独立的决议管理器、通知列表或重复存档结构。

## 三、代码组织及职责

遵循 `AGENTS.md` 第3节规定。

在现有目录基础上新增地图通知数据类、VM及必要的通知注册Patch。

```text
SettlementAllocation/
├── Behaviors/
├── Coordinators/
├── Models/
├── Services/
├── Diagnostics/
├── Domain/
├── Persistence/
├── Notifications/
│   └── SettlementClaimMapNotification.cs
├── Presentation/
│   └── SettlementClaimNotificationItemVM.cs
└── Patches/
    └── SettlementClaimNotificationRegistrationPatch.cs
```

上述为新增及扩展方向，不要求移动第一批已有文件。

| 组件 | 本批次职责 |
|---|---|
| Behavior | Campaign事件监听、周期调度、申领状态存档、Campaign范围内的通知结束事件 |
| Coordinator | 决议初始化、申领询问、响应处理、超时处理及选举准备流程 |
| Model | 玩家获封资格判断、选举等待时间计算 |
| Service | 设置TriggerTime、创建地图通知等实际操作 |
| Diagnostics | 记录关键生命周期及状态变化 |
| Notification | 地图通知数据及有效性判断 |
| Presentation | 通知显示、玩家点击及移除请求 |
| Patch | 注册通知类型，连接本体与Mod流程 |
| Persistence | 注册新增通知存档类型 |

Coordinator不直接修改本体私有字段。

Presentation不直接修改申领状态或选举时间，玩家操作统一交由Coordinator处理。

Model不执行游戏状态变更。

## 四、统一业务流程

```text
SettlementClaimantDecision
        ↓
第一批接管入口
        ↓
加入本体待处理决议列表
        ↓
初始化封地分配流程
        │
        ├─ 需要玩家询问
        │   ├─ 设置Pending
        │   ├─ 设置3天响应截止时间
        │   ├─ 创建地图通知
        │   └─ 玩家响应 / 超时
        │       └─ Claim / NotClaim
        │
        └─ 无需玩家询问
            └─ 跳过地图事件
        ↓
确定正式选举时间
        ↓
等待正式选举
        ↓
进入正式选举准备入口
```

所有王国使用相同的调度机制。

非玩家王国不得直接启动原生 `KingdomElection`，也不得建立另一套业务执行流程。

## 五、决议初始化

### 5.1 接入第一批现有入口

当前第一批已经通过以下方法确认决议完成原生入队：

```csharp
SettlementAllocationCoordinator.EndAddition(...)
```

在确认决议已经存在于本体 `Kingdom.UnresolvedDecisions` 后，进入第二批初始化流程。

不得在 `OnKingdomDecisionAdded` 事件触发时直接假设决议已经加入本体列表。

初始化必须只执行一次。

对于通过读档恢复的已有决议，不得直接按照新创建决议重新初始化计时。

注意第一批当前使用Harmony Finalizer调用 `EndAddition()`。

施工时应明确区分正常入队完成与异常结束。Finalizer负责释放添加保护，不应因原生调用异常而重复初始化、发布通知或修改选举时间。

### 5.2 玩家申领资格

由 `SettlementAllocationModel` 提供判断API，例如：

```csharp
bool RequiresPlayerClaimInquiry(
    SettlementClaimantDecision decision);
```

判定条件：

- 决议属于玩家当前王国。
- 玩家氏族具有该封地的合法获封资格。

复用第一批：

```csharp
GetEligibleClans(decision)
```

不得另行实现一套玩家专属获封规则。

玩家为国王且具有合法获封资格时，同样询问玩家是否主动申领。

玩家没有合法获封资格时，仅跳过申领询问，不在本阶段限制玩家后续政治投票或国王裁决权。

## 六、时间规则

### 6.1 时间单位

所有新增业务时间统一使用游戏日（day）。

建议定义两个业务常量：

```csharp
private const float PlayerClaimTimeoutDays = 3f;
private const float ElectionMaxDelayDays = 3f;
```

本批次不新增独立XML配置类。

### 6.2 玩家申领响应时间

地图事件产生时，将本体决议的 `TriggerTime` 设置为：

```csharp
CampaignTime.DaysFromNow(PlayerClaimTimeoutDays)
```

玩家响应时间最长3个游戏日。

玩家提前响应时立即结束地图事件，不必等待3天结束。

超时未处理，默认不主动申领。

### 6.3 正式选举时间

地图事件结束后，3个游戏日内发起正式投票。

本版建议暂采用随机等待1～3个游戏日：

```csharp
CampaignTime.DaysFromNow(
    MBRandom.RandomFloatRanged(
        1f, ElectionMaxDelayDays));
```

无需玩家询问的决议，在初始化时直接确定正式选举时间。

所有王国使用相同的时间计算API。

正式选举时间仅计算一次，存档及读档不得重新随机。

上述随机范围为本版建议的临时规则，后续可独立调整。

### 6.4 TriggerTime复用

| 当前阶段 | TriggerTime含义 |
|---|---|
| Pending | 玩家申领响应截止时间 |
| Claim | 正式选举发起时间 |
| NotClaim | 正式选举发起时间 |
| 无需玩家询问 | 正式选举发起时间 |

通过Service统一设置原生 `TriggerTime`。

由于该属性为protected setter，应核实实际访问方式，必要时使用缓存的Harmony AccessTools访问接口。

不得在各个类中重复通过反射修改该属性。

同时检查本体 `KingdomDecisionProposalBehavior` 中依赖TriggerTime的历史决议清理及相关业务。

不新增独立时间存档字段。

## 七、地图通知实现

### 7.1 通知数据类

新增：

```text
SettlementClaimMapNotification.cs
```

继承：

```csharp
InformationData
```

参考原生：

```text
RansomOfferMapNotification.cs
```

建议数据结构：

```csharp
public sealed class SettlementClaimMapNotification
    : InformationData
{
    [SaveableProperty(1)]
    public Settlement Settlement { get; private set; }

    // TitleText
    // SoundEventPath
    // IsValid()
}
```

仅保存对应定居点，不重复保存王国、申领状态或截止时间。

通知标题：

```text
封地申领
```

通知描述示例：

```text
瓦兰迪亚王国即将分配肖农，请决定您的氏族是否申领该封地。
```

全部文本采用本地化机制。

### 7.2 通知有效性

实现 `IsValid()`。

有效条件：

- 封地存在对应的本体待处理封地分配决议。
- 决议由当前Mod接管。
- 玩家仍具有对应申领资格。
- 玩家申领状态为Pending。
- 响应时间尚未截止。

有效性判断只读取状态，不产生任何游戏状态变更。

注意原生 `CampaignInformationManager.OnGameLoaded()` 会调用 `IsValid()`，因此需要核实其与Behavior存档恢复的执行顺序。

不得因Behavior尚未初始化而错误丢弃有效通知。

### 7.3 通知创建

使用本体API：

```csharp
Campaign.Current.CampaignInformationManager
    .NewMapNoticeAdded(notification);
```

创建前使用原生：

```csharp
InformationDataExists<SettlementClaimMapNotification>(
    notice => notice.Settlement == settlement)
```

检查通知是否已经存在。

不允许重复生成同一定居点的申领通知。

不建立Mod自己的地图通知列表。

### 7.4 通知VM

新增：

```text
SettlementClaimNotificationItemVM.cs
```

继承：

```csharp
MapNotificationItemBaseVM
```

参考：

```text
RansomNotificationItemVM.cs
```

实现：

- 通知标题及描述显示。
- 点击通知后请求Coordinator打开申领询问。
- 通知结束后调用原生 `ExecuteRemove()`。
- 注册及解除通知结束事件监听。
- 防止同一通知重复执行响应。

优先复用现有王国决议类型通知图标和提示音。

具体 `NotificationIdentifier` 应核对原生GUI资源，不新增专用图片或修改GUI XML。

### 7.5 通知类型注册

新增Harmony Postfix。

目标：

```text
MapNotificationVM.PopulateTypeDictionary()
```

使用本体公开API注册：

```csharp
__instance.RegisterMapNotificationType(
    typeof(SettlementClaimMapNotification),
    typeof(SettlementClaimNotificationItemVM));
```

不直接修改 `_itemConstructors` 私有字典。

通知VM构造函数应符合原生 `Activator.CreateInstance()` 的调用要求。

## 八、玩家申领询问

### 8.1 打开询问

仅当玩家主动点击地图通知时打开询问。

参考：

```text
RansomOfferCampaignBehavior.OnRansomOffered()
```

暂停游戏时间：

```csharp
Campaign.Current.TimeControlMode =
    CampaignTimeControlMode.Stop;
```

使用：

```csharp
InformationManager.ShowInquiry(...)
```

询问内容示例：

```text
封地申领

瓦兰迪亚王国即将举行肖农的封地分配会议。

您是否希望您的氏族获得该封地？

[是] [否]
```

不得在封地决议刚创建时立即强制弹出询问。

点击通知、弹出询问及玩家确认时均应核实对应决议仍然有效。

### 8.2 玩家选择

| 操作 | 状态 |
|---|---|
| 选择是 | Claim |
| 选择否 | NotClaim |
| 超时未处理 | NotClaim |
| 主动右键移除 | NotClaim |

玩家选择仅代表是否主动申领封地。

不主动申领不代表放弃后续投票权。

本阶段不扣除影响力，不进行国王裁决，不修改封地归属。

### 8.3 统一响应入口

由Coordinator提供统一的响应处理接口，例如：

```csharp
CompletePlayerClaim(
    Settlement settlement,
    PlayerClaimState state);
```

执行顺序：

1. 查找对应的有效本体决议。
2. 检查当前申领状态是否为Pending。
3. 检查响应截止时间。
4. 确定正式选举时间。
5. 更新玩家申领状态及TriggerTime。
6. 发布通知结束事件。
7. 输出状态变化日志。

时间和状态更新成功后再移除通知。

重复响应、已经超时的响应、已经取消的决议不得重新改变申领状态或选举时间。

如果时间设置失败，不应先将玩家状态标记为已完成。

## 九、通知结束与移除

### 9.1 原生移除链路

复用：

```text
MapNotificationItemBaseVM.ExecuteRemove()
    ↓
MapNotificationVM.RemoveNotificationItem()
    ↓
OnFinalize()
    ↓
移除NotificationItems中的对应项
    ↓
MBInformationManager.MapNoticeRemoved()
    ↓
CampaignInformationManager移除存档通知
```

不得仅从UI绑定列表移除通知而保留原生存档通知。

### 9.2 通知结束事件

参考原生：

```text
OnRansomOfferCancelledEvent
```

Mod通过Campaign生命周期范围内的事件通知对应VM结束显示。

事件需要区分对应定居点，避免移除其他封地的申领通知。

正常结束、超时及决议取消均使用同一条通知移除链路。

无地图VM时，需要核实原生通知移除API的实际行为，确保已经结束的通知不会在之后重新出现。

### 9.3 手动移除

玩家主动右键移除通知，视为不主动申领。

注意原生 `ExecuteRemove()` 为非虚方法，且 `MapNotificationVM.RemoveAllNotifications()` 也会触发 `OnFinalize()`。

不得将所有 `OnFinalize()` 调用直接认定为玩家拒绝。

需要核实并区分：

- 玩家主动移除。
- 业务流程结束后的自动移除。
- 界面整体清理。

必要时增加最小范围的Harmony适配，仅作用于本Mod申领通知。

禁止因为关闭地图界面、切换场景或读档等操作，错误改变玩家申领意愿。

## 十、周期性调度

### 10.1 Tick机制

参考英雄赎回：

```text
RansomOfferCampaignBehavior.HourlyTick()
```

在第一批 `SettlementAllocationBehavior` 中注册原生 `HourlyTickEvent`。

虽然原生事件名称为HourlyTick，但全部新增业务时间仍使用day。

不新增自定义计时器。

第一批已有的DailyTick客观合法性检查可以保留，不重复执行相同的业务操作。

### 10.2 调度范围

扫描各王国本体待处理决议列表。

不得仅扫描玩家所在王国。

不得维护另一份Mod待处理决议列表。

只处理由Coordinator接管的 `SettlementClaimantDecision`。

### 10.3 调度逻辑

```text
遍历待处理封地分配决议
    │
    ├─ 决议无效
    │   └─ 使用第一批取消机制
    │
    ├─ 玩家状态为Pending
    │   ├─ 未到截止时间：等待
    │   └─ 已到截止时间：自动NotClaim
    │
    └─ 已进入选举准备阶段
        ├─ 未到TriggerTime：等待
        └─ 已到TriggerTime：进入正式选举准备入口
```

同一次响应不得同时触发重复计时或重复通知创建。

### 10.4 正式选举准备入口

第二批只完成正式选举到期判断及后续接入边界。

由于第三、第四批尚未完成，不执行真正的选举和封地结算。

受控测试可以记录一次到期结果并验证流程。

不得在每次Tick中重复打印选举到期日志，不得反复调用AI随机申领API。

不为尚未实现的正式选举提前增加存档阶段字段。

## 十一、存档及读档恢复

### 11.1 权威数据归属

| 数据 | 权威保存位置 |
|---|---|
| 封地分配决议 | Kingdom._unresolvedDecisions |
| 玩家申领状态 | SettlementAllocationBehavior._playerClaimStates |
| 响应截止时间 | KingdomDecision.TriggerTime |
| 正式选举时间 | KingdomDecision.TriggerTime |
| 地图通知 | CampaignInformationManager._mapNotices |

继续使用第一批：

```csharp
Dictionary<Settlement, PlayerClaimState>
```

状态枚举保持不变：

```csharp
public enum PlayerClaimState
{
    Pending = 0,
    Claim = 1,
    NotClaim = 2
}
```

不得修改既有枚举值。

不新增业务存档字典。

### 11.2 通知类型注册

扩展第一批：

```text
SettlementAllocationSaveDefiner.cs
```

保留现有SaveDefiner ID：

```text
2026120501
```

保留现有枚举及字典注册。

新增 `SettlementClaimMapNotification` 类型注册，选择未使用的类型ID。

不得修改第一批既有注册ID及SyncData Key：

```text
_modifiedPoliticsSettlementClaimStates
```

### 11.3 读档恢复

原生 `CampaignInformationManager.OnGameLoaded()` 会：

1. 移除无效通知。
2. 恢复剩余有效通知。

Mod负责保证申领状态与通知有效性判断一致。

| 读档状态 | 处理方式 |
|---|---|
| Pending且未超时 | 保留原截止时间及有效通知 |
| Pending但已超时 | 转为NotClaim并安排正式选举 |
| Claim | 保留正式选举时间 |
| NotClaim | 保留正式选举时间 |
| 无需玩家询问 | 保留正式选举时间 |
| 决议已不存在 | 清理对应申领状态及失效通知 |

不能因为读档重新给予玩家3天响应时间。

不能因为读档重新随机正式选举时间。

如果Pending记录缺少对应通知，应在本体通知恢复完成后进行必要补建，并保持原截止时间。

对于第一批之前的旧存档中已经存在的原生决议，不设计复杂迁移机制。

需要明确区分新创建决议的初始化入口与已有决议的恢复入口。

尤其注意纯AI决议没有玩家申领状态，不能简单将“字典中不存在记录”作为尚未初始化的依据。

### 11.4 决议结束

沿用第一批取消及完成事件处理。

在对应决议结束时：

- 清理申领状态。
- 结束尚未移除的申领通知。
- 不再进入选举准备流程。

不重复发布本体决议取消事件。

## 十二、接管控制

继续使用第一批：

```text
SETTLEMENT_ALLOCATION_PHASE_ONE_TEST
```

如需调整测试编译条件名称，应说明原因及兼容性影响。

正式接管仍然默认关闭。

关闭时：

- 不修改原生封地分配决议时间。
- 不创建新的申领状态。
- 不创建新的申领地图通知。
- 不接管原生选举及UI。
- 不影响英雄赎回事件。

新增通知数据类型仍需保持可加载，不能因为正式接管关闭而破坏已有测试存档的类型解析。

所有接管所需Patch及通知注册机制准备完成之前，不得部分启用新流程。

不允许使用正常游戏存档测试尚未实现结算闭环的封地分配流程。

## 十三、日志及汉化

扩展现有：

```text
SettlementAllocationDiagnostics.cs
```

遵循 `AGENTS.md` 第7节、第8节。

| 场景 | 建议等级 |
|---|---|
| 决议进入申领阶段 | Info |
| 创建玩家申领通知 | Info |
| 玩家确认申领 | Info |
| 玩家不申领 | Info |
| 玩家申领超时 | Info |
| 确定正式选举时间 | Info |
| 正式选举准备完成 | Info |
| 无效响应 | Debug或Warn |
| 通知注册或时间设置失败 | Error |

业务日志仅在玩家所在王国内打印。

建议日志示例：

```text
[封地分配] 瓦兰迪亚王国的肖农进入申领阶段，玩家响应期限为3天。

[封地分配] 玩家决定申领肖农，正式选举将在2.3天后发起。

[封地分配] 肖农申领事件已超时，玩家默认不主动申领，正式选举将在1.8天后发起。
```

上述中文为翻译示例，不允许在C#代码中直接硬编码中文。

所有日志及通知文本使用本地化机制。

禁止在周期性等待检查、UI刷新或IsValid调用中重复打印相同日志。

新增或修改运行时代码应包含必要的文件级及函数级文档注释。

## 十四、验收标准

| 编号 | 验收项目 |
|---|---|
| T01 | ModifiedPolitics编译通过 |
| T02 | 代码组织符合AGENTS.md |
| T03 | 合法玩家氏族能够收到申领地图通知 |
| T04 | 非玩家王国不产生玩家申领通知 |
| T05 | 不具有获封资格的玩家不收到申领询问 |
| T06 | 地图通知不会重复创建 |
| T07 | 点击通知后正确弹出是/否询问 |
| T08 | 玩家选择是，保存Claim |
| T09 | 玩家选择否，保存NotClaim |
| T10 | 玩家右键主动移除，保存NotClaim |
| T11 | 3天未响应，自动NotClaim |
| T12 | 界面整体清理不会错误改变申领状态 |
| T13 | 地图事件结束后正确移除UI及原生存档通知 |
| T14 | 正式选举时间不超过地图事件结束后3天 |
| T15 | 其他王国使用相同选举准备流程 |
| T16 | 选举时间只计算一次 |
| T17 | Pending状态及响应截止时间正确读档恢复 |
| T18 | Claim/NotClaim状态及选举时间正确读档恢复 |
| T19 | 纯AI决议读档后不重新初始化时间 |
| T20 | 多个封地申领通知能够独立处理 |
| T21 | 决议取消后通知及状态正确清理 |
| T22 | 不影响本体英雄赎回及其他地图通知 |
| T23 | 不影响其他王国决议 |
| T24 | 默认关闭接管时保持原生游戏行为 |
| T25 | 日志、汉化及代码注释符合项目规范 |

对实际验收结果标记PASS、FAIL或BLOCKED。

编译成功不能代替游戏运行及存档验证。

## 十五、交付要求

施工完成后：

1. 给出实际新增及修改文件列表。
2. 说明第一批代码的实际扩展方式及职责分工。
3. 说明地图通知创建、响应、超时及移除的完整调用链。
4. 说明TriggerTime设置方式及存档恢复流程。
5. 汇报实际编译及测试结果。
6. 报告与本方案的差异、未验证事项及技术风险。
7. 不自动部署，不自动提交Commit。

第二批完成后，封地分配系统应具备从原生决议接管、玩家申领意愿收集，到正式选举时间确定的完整准备流程。

第三批再实现实际氏族申领预算及政治支持模型。

## 本版需要说明的设计决定

有三项细节是在既定规则基础上补充的，方便 Codex 直接施工：

| 事项 | 本版处理方式 |
|---|---|
| 正式选举等待时间 | 暂定随机1～3个游戏日 |
| 玩家右键移除通知 | 视为不主动申领 |
| 时间配置 | 暂使用常量，不新增XML配置 |

技术上仍需验证 `TriggerTime` 的设置与读档时序、没有地图VM时的通知移除，以及玩家主动关闭与界面清理的区别。

**第二批不增加新的业务存档结构，不重构第一批代码，不提前实现第三批算法。**
