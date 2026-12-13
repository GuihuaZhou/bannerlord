# ModifiedPolitics｜城镇与城堡攻占后户数损失 Codex 实施方案

## 1. 任务目标与已确认规则

在现有 ModifiedPolitics 人口系统中，为城镇、城堡增加攻城处置导致的实际 Hearth（户数）损失。玩家与 AI 一视同仁；只在本体实际执行攻城处置时结算，不在所有权变更、围城开始、菜单预览或每日 Tick 时额外结算。

以下数值已由用户确认，禁止自行调整：

| 本体处置枚举 | 中文 | 当前实际户数损失比例 | 剩余比例 |
|---|---|---:|---:|
| ShowMercy | 宽恕 | 10% | 90% |
| Pillage | 洗劫 | 30% | 70% |
| Devastate | 毁灭 | 60% | 40% |

城镇与城堡统一使用上述比例。按每次攻占处置发生时的当前实际户数计算，不按初始户数、理论最大容量、繁荣度或可征募户数计算。户数为浮点值，计算不提前取整。

## 2. 施工前核查

1. 工作目录：`D:\workspace\bannerlord`。先读取根目录 `AGENTS.md`，遵守其架构、日志、兼容性和存档约定；核对工作区状态，不覆盖用户未提交改动。
2. 使用本地最新代码作为施工依据。远端 `GuihuaZhou/bannerlord` 的 `main` 分支已核查以下文件，但本地可能存在更新：
   - `code/RaidEventComponent.cs`：`Update(ref bool finish)`。
   - `code/DefaultRaidModel.cs`：`CalculateHitDamage(...)`。
   - `code/SiegeAftermathAction.cs`：`ApplyAftermath(...)`、`ApplyInternal(...)`、`SiegeAftermath` 枚举。
   - `code/SiegeAftermathCampaignBehavior.cs`：`RegisterEvents()`、`OnMapEventEnded(...)`、`OnSiegeAftermathApplied(...)`、玩家三种处置的 consequence 方法。
   - `code/CampaignEvents.cs`、`code/CampaignEventDispatcher.cs`：核对事件签名、调用和派发顺序。
   - `ModifiedPolitics/ModifiedPolitics/SettlementEconomy/Behaviors/SettlementPopulationBehavior.cs`：人口状态、事件注册、初始化、`GetHearth`、`SetHearth`、每日人口更新和 `SyncData`。
   - 搜索 `SettlementEconomyConfig`、`SettlementEconomyConfigManager`、现有经济配置 XML、语言文件、日志 helper 及人口/兵源消费者，确认实际位置与既有约定。
3. 核对本地游戏 DLL 对应 API 与反编译文件一致。遇到签名变化时按本地真实 API 适配，不硬编码未经核实的类或字段。

## 3. 原版机制依据

原版村庄劫掠在 `RaidEventComponent.Update` 中累计 `_nextSettlementDamage`，超过 `0.05f` 时执行：

```csharp
num = this._nextSettlementDamage * 0.5f * base.MapEventSettlement.Village.Hearth;
base.MapEventSettlement.Village.Hearth -= num;
```

随后扣减 `SettlementHitPoints`、累计 `RaidDamage`，并将 `_nextSettlementDamage` 清零。初始完整度为 1；以每批约 5% 伤害近似，完整洗劫的剩余户数约为 `0.975^20 = 60.27%`，即损失约 39.73%。实际批次必须超过 5%，末批可能越过剩余完整度，故这不是严格固定的原版损失比例；亦不考虑同期人口变化。

原版城镇/城堡处置经 `SiegeAftermathAction.ApplyAftermath` 调用 `ApplyInternal`，由 `CampaignEventDispatcher.Instance.OnSiegeAftermathApplied(...)` 派发事件。玩家选择和 AI 处置均使用该路径。原版已有繁荣度、建筑等处置逻辑，保持不变。10%/30%/60% 为本 MOD 用户确认的独立户数规则，不是原版城镇参数。

## 4. 实施范围与架构

主要修改 `ModifiedPolitics`，以 `SettlementPopulationBehavior` 为实际人口的唯一权威持有者。核查时该类已持有 `_hearth : Dictionary<Settlement, float>`，并通过既有 `HearthKey` 保存；村庄仍使用原生 `Village.Hearth`。不得在 ModifiedArmy 创建另一套人口状态、重复订阅同一结算事件或修改原版村庄劫掠。

优先复用现有配置、日志、语言资源及权威户数写入方法。除非本地已有合适的共享事件基础设施，不新增 CampaignBehavior，不引入 Harmony Patch，不创建独立人口账本，不重构无关模块。

### 4.1 事件注册与处理

在现有 `SettlementPopulationBehavior.RegisterEvents()` 注册一次 `CampaignEvents.OnSiegeAftermathAppliedEvent`，处理函数命名可沿用项目规范，例如 `OnSiegeAftermathApplied`。仓库已核实事件参数：

```csharp
MobileParty attackerParty,
Settlement settlement,
SiegeAftermathAction.SiegeAftermath aftermathType,
Clan previousSettlementOwner,
Dictionary<MobileParty, float> partyContributions
```

通过现有 `AddNonSerializedListener(this, ...)` 约定注册；补充必要 using。禁止同时在 `ApplyAftermath`、`OnMapEventEnded`、所有权变更事件或三种菜单 consequence 中再次扣减。不得假设事件发生时所有权已经完成转移，也不得要求 `attackerParty` 必须是玩家或属于王国。

### 4.2 户数损失计算与提交

按以下顺序处理：

1. 验证 `settlement` 非空，且为城镇或城堡，`settlement.Town` 非空；村庄及其他定居点直接返回。攻击者、前任 Clan、贡献字典不参与计算，只用于可选诊断；空值不得导致有效事件被跳过。
2. 显式识别 `ShowMercy`、`Pillage`、`Devastate`，从现有经济配置读取对应比例；未知枚举不扣减，输出异常诊断，不通过枚举整数顺序推导比例。
3. 从现有人口权威状态读取已初始化的实际户数。区分真正的 0 与尚未初始化/记录缺失；缺失时优先调用现有安全初始化路径并重新读取，仍无法取得则记录异常并退出，不写入猜测值，不用繁荣度临时构造人口。禁止重置已有户数。避免调用可能推进每日结算的征兵入口。
4. 验证户数、比例及计算结果为有限浮点数，户数不得为负；比例必须在 `[0,1]`。无效数据按现有错误处理约定诊断并跳过，不覆盖损坏数据。户数为 0 或比例为 0 时无实际损失。
5. 计算 `loss = before * ratio`；`after = Math.Max(0f, before - loss)`。以实际写入值计算 `appliedLoss = before - after`。不得取整、增加保护下限或将实际户数截断至自然容量。
6. 通过现有权威方法（核查时为私有 `SetHearth`）一次性写入。不要调用职业兵征募专用事务，不计入征兵消耗、训练候选消耗、招募预算、军事压力或征兵诊断；不创建征兵交易记录。保持其他人口业务的状态、事务语义不变，不因本次损失新增补偿、回滚或冻结机制。
7. 成功后记录一次真实结算日志。日志失败不得重新执行扣减或回滚已提交户数；异常处理不能破坏原版事件派发。

计算示意（非可直接粘贴的完整补丁；配置及 API 按本地真实实现）：

```csharp
float ratio = /* 已验证的处置配置 */;
float before = /* 已初始化的权威实际 Hearth */;
float after = Math.Max(0f, before - before * ratio);
SetHearth(settlement, after);
float appliedLoss = before - after;
```

### 4.3 单次结算与存档

以原版实际处置事件作为唯一触发源，核查事件派发及注册生命周期，确保同一次正常处置只被本 Behavior 处理一次。读档、界面刷新、日常更新不重放该损失。后续真实攻占即使发生在同日、同一城镇、同一攻击方，也必须重新计算损失；禁止用 `Settlement + 日期`、上一次处置类型等粗略键去重。

若本地审计发现原版或现有 MOD 确实存在同一次处置重复派发，须先确定稳定的处置身份或修复重复注册；不得凭空声称事件自带唯一 ID 或引入不能区分真实再攻占的去重键。正常单事件路径不新增持久化标记。保留全部现有 Saveable IDs、SyncData keys 与类型；沿用现有 `_hearth` 存档写入路径。若确需新增持久化结构，先报告具体证据及兼容性影响，不擅自变更存档契约。

## 5. XML 配置

在现有定居点经济配置 XML 中增加一组全局参数，不新增独立配置文件或独立配置类。以下为期望语义，具体节点位置与命名须遵循项目现有 XML schema：

```xml
<SiegeAftermath
    ShowMercyHearthLossRatio="0.10"
    PillageHearthLossRatio="0.30"
    DevastateHearthLossRatio="0.60" />
```

在现有 `SettlementEconomyConfig` 和加载器中扩展对应字段，遵守原有解析、校验、错误日志约定；缺少新字段的旧配置使用 0.10/0.30/0.60 默认值，以兼容旧配置。非法值、NaN/Infinity 不得用于结算；使用项目现有的非法配置处理策略并明确诊断，不静默夹取为其他比例。不要将百分比重复乘除 100，不按文化复制配置。默认值及 XML 保持一致。

## 6. 经济与军事联动边界

| 机制 | 处理要求 |
|---|---|
| 当前实际 Hearth | 按处置比例扣减 |
| 自然户数容量、文化、城墙等级 | 不因本功能直接调整；原版建筑变化及现有容量计算照常 |
| 繁荣度、建筑、忠诚度、治安、影响力、战利品 | 原版处置照常执行，不再人为扣减 |
| 户数自然恢复 | 沿用已有增长模型，不增加临时惩罚或恢复加速 |
| 职业兵训练、可招募户数、经济人口支撑 | 通过既有读取链路自然感知新户数；核查相关缓存是否需要使用既有失效机制 |
| 现有驻军、候选兵、在役职业兵、封建兵 | 不因户数损失直接删除、退款或重新结算 |
| 下属村庄 | 不连带扣减；村庄原生劫掠机制保持不变 |
| 和平割让、交易、分封、普通所有权变化 | 不触发户数损失 |

若现有模型读取有效户数、招募上限或人口缓存，必须实测其在正常刷新后使用新户数；不得因此重做军事模型或改变训练公式。已退休的征兵压力机制不得恢复。本次不新增 UI 页面或额外通知，不修改原版处置菜单；户数显示沿用现有 UI 的刷新逻辑。

## 7. 日志与汉化

遵循根目录 AGENTS.md 和当前日志工具、级别、文件路径及本地化方式。正常成功结算仅在涉及玩家王国时记录：可复用/扩展现有玩家相关判断，考虑攻城方及前任所有者，因为事件时当前所有者可能尚未切换。玩家独立氏族的相关事件也应按既有玩家氏族规则处理。对象逐级判空，不假定 `Clan.Kingdom`、`Hero`、`MobileParty` 均存在。

一次实际处置只输出一条结构化日志，字段建议：

```text
[人口] 攻城处置户数结算: 定居点=萨哥特, ID=town_..., 处置=毁灭, 原户数=3000.00, 损失比例=60%, 损失户数=1800.00, 剩余户数=1200.00, 攻城方=..., 原所有者=...
```

以上为示意，不硬编码示例定居点 ID。沿用现有语言资源和格式化机制，补充需要的中英文词条；实际日志显示两位小数不影响内部计算。异常记录包括定居点 ID（可取得时）、处置类型、原因、异常信息；不因玩家王国过滤而掩盖数据异常。不在每日 Tick、预览、读档或无损失分支刷屏；不引入人口周报/兵源周报。

## 8. 验收与测试矩阵

| 编号 | 场景 | 预期 |
|---|---|---|
| T01 | 城镇 3000 户，宽恕 | 2700，损失 300 |
| T02 | 城镇 3000 户，洗劫 | 2100，损失 900 |
| T03 | 城镇 3000 户，毁灭 | 1200，损失 1800 |
| T04 | 城堡 1000 户，三种独立场景 | 900 / 700 / 400 |
| T05 | AI 攻城三种处置 | 与玩家规则一致 |
| T06 | 玩家军团成员或其他原版 AI 代选路径 | 实际处置结算一次 |
| T07 | 3000 户连续两次真实毁灭（无同期增长） | 3000 → 1200 → 480；同日再攻占也不能漏扣 |
| T08 | 3000 户连续三次真实毁灭（无同期增长） | 192，累计损失 93.6% |
| T09 | 100.5 户毁灭 | 40.2（浮点容差），不设保护线 |
| T10 | 0 户、低户数、超过自然容量的当前户数 | 0 保持 0；低户数按比例；超容量也按实际值结算 |
| T11 | 原版村庄完整/部分劫掠 | 无新增 MOD 人口扣减 |
| T12 | 和平割让、普通分封、交易、围城失败 | 无本功能户数损失 |
| T13 | 保存已结算状态并读档、打开界面、触发日常更新 | 不重放战争扣减；自然增长仍正常 |
| T14 | 旧存档/缺少新 XML 配置节点 | 正常加载，已有户数不重置，使用默认比例 |
| T15 | 空对象、未知枚举、无效比例/户数、缺失人口记录 | 防御处理；不崩溃、不产生虚假扣减或猜测状态 |
| T16 | 原版繁荣度、建筑、驻军和军事状态 | 原版结算不被跳过或重复；MOD 不额外直接扣减 |
| T17 | 招募与人口经济 UI | 正常刷新后反映实际剩余户数；不产生征兵事务或训练候选扣款 |
| T18 | 玩家王国相关及无关的 AI 战争 | 全部实际扣减；成功日志按范围过滤，异常日志保留 |
| T19 | 调整 XML 比例 | 合法配置生效；不硬编码覆盖；非法配置按既有策略诊断 |
| T20 | 攻城后紧接每日 Tick/招募结算 | 两者各自正常执行，无重复损失、旧快照覆盖或新增冻结 |

测试浮点结果用合理容差（例如 0.001），不要求二进制浮点逐位相等。优先复用现有测试设施；若当前环境无法执行游戏实测，列出未验证项，禁止声称全部通过。

## 9. 施工交付要求

1. 读取 AGENTS.md 后完成上述全部实现，检查修改范围、事件注册唯一性、日志本地化、XML 默认值与兼容性。
2. 对实际修改的 XML 进行解析校验；按仓库既有构建方式编译 ModifiedPolitics，若存在相关共享依赖变化则编译受影响模块。报告真实编译结果及警告/错误。不得为了通过编译而删除现有功能。
3. 检查 `git diff --check`、`git status --short` 和实际 diff，确保未改动无关模块、未覆盖用户现有改动。
4. 按 AGENTS.md 更新需要同步的规则文档；输出变更文件、实际事件入口、公式、验证结果与未完成测试。未经用户明确要求，不自动部署、提交或推送。
5. 提供基于实际修改文件的部署、git add、commit、push 命令供用户自行执行。建议部署模块名 `ModifiedPolitics`，建议提交消息 `fix(modifiedpolitics): 增加攻城处置户数损失机制`，最终以仓库实际约定为准。

参考部署命令（须核对本地脚本参数）：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File D:\workspace\bannerlord\tools\Deploy-Mods.ps1 -Modules ModifiedPolitics
```

## 10. 设计限制

60% 毁灭损失是用户确认的规则，连续毁灭会造成严重人口衰退；不擅自增加冷却、损失上限或恢复加成。当前方案依据已读远端反编译和人口管理代码编写，尚未在本地游戏编译或实测；配置 XML 具体位置、日志接口及任何缓存刷新细节由 Codex 按最新工作区核实。本文不是实现完成报告。
