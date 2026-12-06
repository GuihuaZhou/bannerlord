# ModifiedPolitics — 封地申请门槛再平衡及关键诊断日志施工方案

> 交付对象：Codex；施工目标：第二阶段 AI 封地申请意愿；不重新设计第五阶段。
>
> 仓库：`GuihuaZhou/bannerlord`；基线：`main` / `caf7a8f550dffaf2b1621477a7190b82c440918a`（`feat(ModifiedPolitics): settle clan relations after fief allocation`）。方案制作时已读取该提交下的相关源码。施工时以本地实际 HEAD、工作区和用户最新要求为准，不能回退已完成的第五阶段。

## 1. 任务目标与边界

本次修复真实游戏中低价值城堡几乎无人申请的问题。原第二阶段门槛使用影响力储备作为主要变量，与氏族的实际领地财富及扩张需求不匹配，导致诸多仅有一座低价值封地的氏族也不申请，随后触发国王免费获封的 `NoApplicantsFallback`。用户已接受以现有领地经济价值为主、领地数量为辅助乘数、影响力和精于算计为有限修正的最终方案。

- 不调整第一阶段目标价值公式（文化、距离、城镇/城堡、港口、村庄、繁荣度等原规则保留）。
- 不新增城堡专用申请折扣，不设置申请人数上限，不强制固定申请比例，不按相对综合实力筛选申请者。
- 不修改第二阶段现有影响力投入上限及档位降级规则；不修改玩家自主申请/投票。
- 不修改第三阶段合作公式、随机顺序、投票记录、政治实力权重；不修改第四阶段合法受封人、君主评分、推翻费、无申请兜底；不修改已提交的第五阶段关系规则、关系行动和影响力结算。
- 不新建存档字段、全局缓存、配置类、额外 Harmony 补丁或独立政治资源账本。
- 增加可复算、可定位阈值边界、可判断报价异常的日志，限制在玩家当前王国内；日志不得触发重复估值或重复报价。
- 本方案仅授权 Codex 修改代码及执行验证；不自动提交、推送、部署。

## 2. 施工前检查

在 `D:\workspace\bannerlord`：

```powershell
Set-Location D:\workspace\bannerlord
git status --short
git branch --show-current
git rev-parse HEAD
git log -1 --oneline
Get-Content .\AGENTS.md
Get-ChildItem .\ModifiedPolitics -Recurse -Filter AGENTS.md
Get-ChildItem .\ModifiedPolitics\tests
rg -n 'SettlementClaimValue|SettlementClaimEvaluation|SettlementClaimApplicationModel|CalculateSettlementValueForClan|MP_ClaimEvaluation|ElectionPrepared|ClanPoliticalPowerSnapshot\.Capture' ModifiedPolitics
```

读取适用的模块/子目录 AGENTS.md；如当前 HEAD 更新，先检查相关差异（不要回滚或 checkout 到旧提交）。确认所有构造函数、反射测试、UI/日志读者，再改签名。保留用户未提交的变更。

### 2.1 已核对的现状

以下相对路径以 `ModifiedPolitics/ModifiedPolitics/` 为根（测试脚本除外）：

| 文件 | 现有职责与改造点 |
|---|---|
| `SettlementAllocation/Models/SettlementClaimValueModel.cs` | `CalculateSettlementEconomicValue` 已提供原生目标价值；`CalculateSettlementValueForClan` 遍历 `clan.Settlements`，排除目标、非本人所有及非要塞，计算 Holdings、ReachableHoldings、最近距离、文化与氏族价值；未提供已有领地经济总值 |
| `SettlementAllocation/Domain/SettlementClaimValue.cs` | 不可变数据，现有构造参数 economicValue/cultureMultiplier/distanceMultiplier/travelDays/holdings/reachableHoldings/clanValue；增加已有领地经济总值 |
| `SettlementAllocation/Models/SettlementClaimApplicationModel.cs` | `Evaluate(decision, clan, value)` 读取影响力和 Calculating，再调用显式参数重载；旧门槛为 `100f + 500f * (influence / (influence + 500f)) + 50f * calculating`；报价委托由 native `GetInfluenceCostOfSupport` 提供 |
| `SettlementAllocation/Domain/SettlementClaimEvaluation.cs` | 已记录 Value、Influence、Calculating、Threshold、Weight、Cost、Reason、InvalidQuote；`ShouldApply` 由 Landless 或 ValueMeetsThreshold 决定；`ToSelfVote` 保留零票无地申请者 |
| `SettlementAllocation/Models/SettlementAllocationModel.cs` | `CalculateElection` 先计算目标经济值，再评估所有 eligible AI；玩家按 PlayerClaimState 决定；随后 self votes、remaining shuffle、Power Capture、Cooperation Run；只在此选举准备中组装应用快照 |
| `ClanCooperation/Models/ClanPoliticalPowerSnapshot.cs` | `Capture` 已使用排除目标、当前所有者相同、城镇/城堡、Distinct 的经济价值求和；接收 `Func<Settlement,float>`，可复用本次准备局部估值缓存，保持实力公式不变 |
| `SettlementAllocation/Diagnostics/SettlementAllocationDiagnostics.cs` | `LogApplication`、`ElectionPrepared`、`LogCooperation`、`ResolutionPlanned` 已有共享玩家王国过滤；旧 LogApplication 有门槛与原因，但没有 E、各乘数及比较差额 |
| `ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml` | 同步新增/修改日志翻译及占位符 |
| `ModifiedPolitics/tests/Test-SettlementCooperation.ps1`（仓库路径） | 已有 PS7 反射测试真实 DLL 的内部数学函数，参考其模式 |

已确认原模型的无地判定 `value.Holdings == 0`。已有地者只有通过门槛且找到正数可支付报价才申请；无地氏族找不到正数报价也申请。必须保持。

基线 `CalculateElection` 在无候选时仍执行 shuffle、power capture、cooperation run，并产生大量 `NoClaimants` 弃权日志；此次只允许压缩无意义日志，不在这个修复中改变第三阶段 RNG 消耗、计算时序、快照结构或投票记录。若未来要做运行时短路，单独论证。

## 3. 确定的业务公式

### 3.1 输入定义

- `E`：氏族现有城镇、城堡的第一阶段**经济价值**之和（double），不包含目标封地，无文化/距离乘数，不包含村庄独立条目（村庄价值已经计入所属城镇/城堡）。
- `H`：同一有效领地集合的去重数量（int）。不计村庄、不计失去所有权的旧引用、不计目标，即使目标暂时属于氏族也排除。
- `I`：当前氏族影响力，用现有 `NonNegativeFinite` 校验并截断负数为0；不改变影响力库存。
- `C`：领袖 `DefaultTraits.Calculating`，沿用原 `[-2,2]` 限制。
- `V`：现有 `SettlementClaimValue.ClanValue`，即目标经济价值 × 文化 × 距离。保持计算方式。
- `H` 与地图可达数不同。不可达封地仍然属于领土，应参与 E 和 H，只不能参与距离计算。

### 3.2 公式与默认参数（已获用户接受）

```text
T_base = 25 + 300 * E / (E + 3000)
M_I    = 1 + 0.2 * I / (I + 500)
M_C    = 1 + 0.1 * C
M_H    = holdings multiplier (下表)
T      = T_base * M_I * M_C * M_H
margin = V - T
```

| 有效封地数量 H | M_H | 规则 |
|---:|---:|---|
| 0 | 不适用 | 无条件申请，仍检查可支付档位；允许零票申请 |
| 1 | 0.70 | 领地较少，降低门槛 |
| 2 | 0.85 | 较低的数量折扣 |
| 3 | 1.00 | 基准 |
| 4 | 1.05 | 轻微提高 |
| 5 | 1.10 | 轻微提高 |
| >=6 | 1.15 | 数量修正封顶 |

最终 `V >= T` 为通过，等于时通过，不使用随机数，不按日志格式四舍五入后比较，不使用人为 epsilon。

E 是主要经济变量；H 只作为有限比例乘数，避免同价值领土数量被完全忽略。1座与3座的门槛相差30%，6座以上至多提高15%；不再进一步增加数量惩罚。不用相对实力、成年领主数量、氏族等级或新封地的价值增长比替换已确认公式。

采用 double 计算全部中间结果及比较。若将现有 `Threshold` 从 float? 改为 double?，同时更新所有读者、测试反射和日志；避免先强制转回 float。使用 `Math.Min/Max` 兼容当前 netstandard2.0 目标框架。常量统一在申请模型内定义；无需新增配置文件。E/H 来自同一有效集合，不准用 `ReachableHoldings` 替换 H。

无地分支不计算 T/M_H，字段置 null（而不是0或NaN）；可输出 E=0、H=0、其余门槛字段“不适用”。继续保持原影响力和性格输入校验。若 H>0 但 E=0（有效估值返回0的边界夹具），仍按有地公式计算；不得由经济价值为0推断无地。对负数/非有限 E 或 H<0 视为数据异常，沿用现有选举准备失败路径，不伪装成零财富而放宽门槛。正常的经济估值本身已非负。不要新增实际运行的失败后自动重试策略。

### 3.3 理论边界

- E>=0 时基础门槛从25单调上升，渐近325；I>=0 时影响力修正从1渐近1.2；C 在[-2,2] 时 M_C 在[0.8,1.2]。
- H>=1 时 M_H 在[0.7,1.15]；门槛理论下限14（E=0、I=0、C=-2、H=1）；理论上界的极限为 325×1.2×1.2×1.15=538.2（有限输入通常达不到该值）。
- 固定其余输入时，E、I、C、H 的增加均不应降低门槛；H>=6 饱和。
- 此次参数用特定真实城堡日志校准，不保证所有城镇申请率相同；不要强制任何申请人数。

## 4. 代码施工细节

### 4.1 价值模型：新增已有领地经济总值，不改变目标价值

在 `SettlementClaimValueModel.CalculateSettlementValueForClan` 内重用已有领地遍历：

1. 过滤 `owned != null && owned != settlement && owned.OwnerClan == clan && (owned.IsTown || owned.IsCastle)`，同一对象去重。基线原条件是 `IsFortification`，先在本地 native `Settlement` 核实 `IsFortification` 与城镇/城堡等价；如果出现其他 fortification 类型，不能擅自改变第一阶段距离行为，先报告差异并明确城镇/城堡口径，保证 H 和 E 同口径。正常 native 城镇/城堡即此处有效集合。
2. 在地图距离过滤之前，增加 H 并累加 `CalculateSettlementEconomicValue(owned)` 到 double E。此时即便距离 NaN、Infinity、不可达，也必须计入 E/H。
3. 原距离、最近/第二近、速度、文化、目标价值计算全部保留；不能由于经济计算而增加或减少正常有效领地的距离权重。
4. 去重与过滤应与第三阶段 `ClanPoliticalPowerSnapshot.Capture` 的现有经济口径一致；验证目标即使临时被国王占有也不计入。
5. 向 `SettlementClaimValue` 构造函数加入 `double existingHoldingsEconomicValue`，新增只读 `ExistingHoldingsEconomicValue`。现有 `EconomicValue` 永远是目标封地的经济值，不能覆盖。
6. E 的累加采用 double；不使用 `GetSettlementValueForFaction`、繁荣度直接替代、财政收入或氏族文化修正后的总值。第一阶段经济估值函数完全复用，不能复制另一份公式。

建议局部估值缓存（实现选择，不是新持久状态）：

```csharp
// CalculateElection 内部；生命周期仅本次准备，目标和已有领地共用。
var economyCache = new Dictionary<Settlement, float>();
float EvaluateEconomy(Settlement site)
{
    if (!economyCache.TryGetValue(site, out float value))
    {
        value = _claimValue.CalculateSettlementEconomicValue(site);
        economyCache.Add(site, value);
    }
    return value;
}
```

在 `CalculateSettlementValueForClan` 增加 `Func<Settlement,float>` 估值参数（或采用私有重载），用 `EvaluateEconomy` 读取已有领地；`CalculateElection` 目标值也用该函数，原有 `ClanPoliticalPowerSnapshot.Capture(..., EvaluateEconomy)` 接口直接复用。保持政治实力捕获、shuffle、cooperation 顺序不变。该缓存纯读、只在同步准备流程有效，不跨选举，不进入 CampaignBehavior，不引入回调或异步。若有其他调用方，逐一改接或保留明确的转发重载；不要允许生产调用遗漏新 E。即使选择更简单的无缓存实现，也必须复用同一估值函数、保证日志不再次估值，并通过一致性测试。优先局部缓存方案减少重复经济计算。

### 4.2 申请模型：分解门槛与诊断快照

建议在 `SettlementAllocation/Domain/` 新建轻量不可变 `SettlementClaimThreshold`，包含：

| 属性 | 类型 | 含义 |
|---|---|---|
| Base | double | T_base |
| InfluenceMultiplier | double | M_I |
| CalculatingMultiplier | double | M_C |
| HoldingsMultiplier | double | M_H |
| BeforeHoldings | double | T_base × M_I × M_C，用于识别数量修正 |
| Final | double | T |

E/H/I/C/V 已在 Value 与 Evaluation 存在，无需重复存储。也可直接扩展 `SettlementClaimEvaluation` 的 nullable 字段实现相同契约，不要同时维护两套阈值真值。推荐一个 `ThresholdDetails` 引用，`Threshold => ThresholdDetails?.Final` 为派生属性；`Margin => Threshold.HasValue ? (double)Value.ClanValue - Threshold.Value : (double?)null`。

在 `SettlementClaimApplicationModel` 增加纯数学内部方法 `CalculateThreshold(double economy, int holdings, double influence, int calculating)`，返回上述详情（H=0 为 null）。调用该方法之前/内部严格验证输入并限制 C，I 保持原语义。可直接通过 PS7 反射测试真实程序集。

数量函数建议：

```csharp
internal static double HoldingsMultiplier(int holdings) => holdings switch
{
    1 => 0.70,
    2 => 0.85,
    3 => 1.00,
    4 => 1.05,
    5 => 1.10,
    >= 6 => 1.15,
    _ => throw new ArgumentOutOfRangeException(nameof(holdings))
};
```

若当前编译器对关系模式不支持，使用普通 if/switch；不要为了此代码升级工程依赖。

`Evaluate` 显式重载保留原影响力、性格、报价委托签名：

```text
校验 influence、clamp calculating
landless = value.Holdings == 0
thresholdDetails = CalculateThreshold(E,H,I,C)
if 有地且 V < T：
    ValueBelowThreshold, weight=0, cost=0, 不请求报价
else：
    运行原有 budget 和 quote 降级算法
```

### 4.3 保留投入规则，补充报价诊断

原有 `L = landless ? 100 : Min(100, Max(20, I * Min(0.5,V/2000)))` 完全不变。名义档位从 L 选 3/2/1（100/60/20），只允许向低档寻找。用 `GetInfluenceCostOfSupport` 实际报价判断 `cost>0 && cost<=I`。技能折扣仍属于影响力报价，不是本次阈值公式新修正；第五阶段固定关系变化规则独立，不得恢复任何关系技能/文化乘数。

追加不可变诊断字段：`double? InvestmentLimit`、`int NominalWeight`、`IReadOnlyList<SettlementClaimQuoteAttempt> QuoteAttempts` 或紧凑等价表示。每次尝试记录 `Weight, Cost, Result`，结果为 `InvalidQuote`(<=0)、`Unaffordable`(>I)、`Accepted`，按实际尝试顺序记录；不额外调用报价函数。被阈值拒绝时 limit=null、nominalWeight=0、尝试列表为空；没有报价的情况与无力支付必须区分。

保留 `InvalidQuote` 的现有语义：任何已尝试档位<=0 时为 true，即使最终降级成功。可从尝试列表派生，或者由现有 flag 与尝试列表同步赋值。保持四种 `SettlementClaimReason` 及 `ShouldApply`、`ToSelfVote` 的语义，不引入新的申请状态。具体：

| 场景 | ShouldApply | Reason | Weight |
|---|---|---|---:|
| 有地，V<T | false | ValueBelowThreshold | 0 |
| 有地，通过门槛且找到正报价 | true | ValueMeetsThreshold | 实际档位 |
| 有地，通过门槛但找不到可支付档位 | false | NoPayablePositiveTier | 0 |
| 无地，可支付 | true | Landless | 实际档位 |
| 无地，不可支付 | true | Landless | 0 |

不要以是否有 `VoteWeight>0` 重新定义 claimants；无地零票仍是合法候选。不要提前扣费或追加预留。

### 4.4 选举组装与阶段边界

保持 `SettlementAllocationModel.CalculateElection` 的现有结构：eligible/voters → 目标估值 → AI 应用评估 → 按 playerClaim 合并申请者 → AI 自投 → remaining/shuffle → 实力快照 → 合作模型 → `SettlementElectionResult`。

只在估值/申请阶段补输入数据，以及透传诊断快照；不能将 E 替换为第三阶段综合实力，也不能改变相对实力计算。避免把后续裁决或关系收益反馈到同一轮的门槛。既有玩家申请、不申请、超时及候选排除规则不变；国王是 AI 时同样使用新门槛，国王是玩家时由玩家决定。国王未申请且有他人申请时不可自取；无人申请仍按原第四阶段兜底。

## 5. 关键诊断日志（必须施工）

### 5.1 原则

用户要求关键位置加日志方便 Debug。复用 `SettlementAllocationDiagnostics`，沿用 `IsPlayerKingdom(decision)`；玩家无王国时不输出此类 AI 诊断。使用 `ModLogger.FileDebug/FileInfo` 等现有入口，避免屏幕刷屏、逐 tick 重复、对每个村庄输出日志。基线每次选举准备已有一次应用日志，直接扩充它，不同时保留旧行和重复新行。所有日志读取不可变的评估快照，不能为了打印再执行模型、抽签、报价或影响力扣除。实际字段精度至少4位小数（原部分字段只有2位不足以分析临界值）；内部决策不四舍五入。日志展示本地化名称，内部 ID 仅必要时作为附加字段。

### 5.2 LogApplication：每个 AI 氏族一条 Debug

沿用 `MP_ClaimEvaluation` 并同步中英文模板/参数；新增下列关键字段：

| 字段 | 中文 | 来源 |
|---|---|---|
| HOLDINGS_ECONOMY | 已有封地价值 | Value.ExistingHoldingsEconomicValue |
| HOLDINGS | 已有封地数 | Value.Holdings |
| REACHABLE / DAYS | 可达封地 / 行程天数 | 原值 |
| INFLUENCE / TRAIT | 影响力 / 精于算计 | 评估快照 |
| ECONOMY / CULTURE / DISTANCE / VALUE | 目标经济价值 / 文化 / 距离 / 氏族价值 | 原目标价值字段 |
| BASE_THRESHOLD | 基础门槛 | ThresholdDetails.Base |
| INFLUENCE_FACTOR | 影响力系数 | ThresholdDetails.InfluenceMultiplier |
| CALCULATING_FACTOR | 性格系数 | ThresholdDetails.CalculatingMultiplier |
| HOLDINGS_FACTOR | 领地数量系数 | ThresholdDetails.HoldingsMultiplier |
| BEFORE_HOLDINGS | 数量修正前门槛 | ThresholdDetails.BeforeHoldings |
| THRESHOLD | 最终门槛 | Threshold |
| MARGIN | 门槛余量 | V-T（有符号） |
| LIMIT | 投入上限 | InvestmentLimit |
| NOMINAL_TIER / TIER / COST | 名义档位 / 实际档位 / 实际报价 | 原决策及新增快照 |
| QUOTES | 报价尝试 | 顺序记录实际档位、报价、结果 |
| DECISION / REASON / INVALID | 决定 / 原因 / 异常报价 | 原结果 |

示例（以历史日志中的实际输入，假设1档报价为20）：

```text
[Debug] [封地分配] 瓦兰迪亚 / 涅维扬斯克堡：戴·阿罗曼克，已有封地数=1，已有封地价值=1153.4952，影响力=175.1951，精于算计=0，可达封地=1，行程天数=3.49，目标经济价值=80.1093，文化系数=1，距离系数=1，氏族价值=80.1093，基础门槛=108.3150，影响力系数=1.0519，性格系数=1，领地数量系数=0.7，数量修正前门槛=113.9360，最终门槛=79.7552，门槛余量=+0.3541，投入上限=20，名义档位=1，实际档位=1，实际报价=20，报价尝试=1:20:Accepted，决定=申请，原因=ValueMeetsThreshold，异常报价=0。
[Debug] [封地分配] 瓦兰迪亚 / 涅维扬斯克堡：戴·提哈，已有封地数=2，已有封地价值=1593.5439，影响力=1689.5828，精于算计=0，……最终门槛=126.6437，门槛余量=-46.5344，投入上限=不适用，名义档位=0，实际档位=0，实际报价=0，报价尝试=无，决定=不申请，原因=ValueBelowThreshold，异常报价=0。
```

示例中的省略号仅是文档展示，实际模板必须打印完整字段；报价20是假设，不是原游戏已观测报价。

无地实例打印 E=0、H=0、门槛字段=不适用、limit=100、实际报价尝试、Reason=Landless，即使零票也显示“申请”。通过门槛但未支付的例子应显示正 margin 及 NoPayablePositiveTier，不能误记成价值不足。

报价异常优先在该评估 Debug 行记录；如增加 Warn，必须按一次选举聚合且仍只在玩家王国内，不对每个尝试另打重复 Warn。用现有 `MP_ClaimNotApplicable`、`MP_ElectionNone`，新模板/结果标签使用 TextObject 和 CN 翻译；稳定英文原因码可保留用于 grep。校验所有 `{PLACEHOLDER}` 与 SetTextVariable、CN XML 占位符匹配。没有尝试时打印“无”，不能将未查询的报价当成0价异常。

### 5.3 ElectionPrepared：新增一次申请阶段汇总 Info

现有 prepared/tally 行保留原意义。建议在 `LogApplication` 遍历后、`LogCooperation` 前输出一条 `MP_ClaimThresholdSummary`：

- 王国、封地、目标经济值（从已经记录的快照获取；如 AI 评估为空且 Power 为空，不重算，打印不适用）。
- AI评估数、无地申请数、通过门槛且付得起的有地申请数、价值不足数、报价不足数、存在异常报价氏族数。
- 玩家申请状态（若现有 result 能准确区分是否申请则打印实际 claimant membership；不能从未参与推断玩家显式放弃。仅“玩家是否为申请者”即可）；全部申请人数；可供后续合作的 AI 非申请者数（按 EligibleVoters 排除玩家和 claimants，而非 eligible minus claimants，因为被排除候选仍可投票）。
- 所有有地评估中按阈值最小/最大、最接近门槛的氏族及其 margin，可选用小集合排序/聚合。无有地评估打印不适用。
- 如需输出公式参数版本，使用一个固定诊断版本 `EconomyHoldingsV1`，不创建存档状态；参数已在每氏族评估中清晰可复算，无需每 tick 打印全局配置。

示例（历史数据复算、假设所有达标氏族可支付）：

```text
[Info] [封地分配] 瓦兰迪亚 / 涅维扬斯克堡：AI评估=12，目标经济价值=80.1093，无地申请=0，有地申请=6，价值不足=6，无可支付档位=0，异常报价氏族=0，玩家申请=否，全部申请=6，剩余AI合作氏族=6，最接近门槛=戴·阿罗曼克（+0.3541）。
```

汇总计数必须由已经生成的 `AiClaimEvaluations`、`ClaimantClans`、`EligibleVoters` 推导，不能重复执行 Evaluate。

### 5.4 无申请场景压缩日志（只改诊断层）

当 `result.ClaimantClans.Count == 0` 时仍保留准备摘要、逐氏族申请评估、新申请汇总、原 tally 和最终裁决/获封日志；不输出每个氏族的 `NoClaimants` 合作细节、实力表、每个零票弃权行。新增单条本地化 Debug `MP_NoClaimantsCooperationSummary`（或复用 Info 汇总中的说明）：`无人申请，合作投票无候选；已有AI弃权记录={COUNT}，有效票数={VOTES}`。不得写成“已跳过计算”——本次未改变实际计算，仅省略重复诊断。

`ResolutionPlanned` 中对 Kind=NoApplicantsFallback 的单一候选的全空评分行可省略；裁决主摘要和 ResolutionCompleted 必须保留。该压缩是针对已经观察到的噪音的实现选择，正常有申请者时保留第三、第四、第五阶段的关键日志，不削弱成功或失败诊断。

### 5.5 失败、日志约束与精度

- `NonNegativeFinite`、现有选举准备异常处理 `ElectionFailed` 原样保留；可在异常上下文增加氏族/封地名称，但不能为每轮重试制造额外错误日志。沿用现有准备失败退出行为。
- 日志只读，异常诊断不得重新计算或返回另一套门槛；生产决策不能依赖日志开关。
- 所有新中文字符串放 CN XML，不硬编码在 C#。`MP_ClaimEvaluation` 改动时不要遗留失效占位符或重复 string id。英文基模板保持完整；字段顺序和语义一致。
- 保存计算的原始 double，日志采用 `0.####` 或 `0.0000`；门槛余量可用 `+0.0000;-0.0000;0.0000`。若要求可逐位复现，可在调试行使用 round-trip 格式记录关键浮点值，但不得用格式化字符串参与计算。

## 6. 真实日志复算基准（独立 Python 复算）

原测试时间 `2026-12-06 16:44:35`，瓦兰迪亚/涅维扬斯克堡，13个可投票氏族；12个 AI 申请评估、玩家未申请。E 来自同一次政治实力日志，I 使用4位精度的实力日志，C/H 来自申请日志。V=80.1093（戴·科尔坦原氏族价值只打印81.55，此处用81.55作近似）。本表只验证门槛意愿，不声称新代码已经游戏实测。原始日志的 E/I/V 是有限精度输出，验收用固定输入时按表内数值计算，不要求游戏实际未舍入数据与表逐位一致。

| 氏族 | H | E | I | C | V | T_base | M_I | M_C | M_H | 数量修正前T | 最终T | V-T | 通过门槛 | 若通过时 L |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|---:|
| 戴·梅罗克 | 3 | 1532.0683 | 4771.9204 | 0 | 80.1093 | 126.4152 | 1.1810 | 1.00 | 1.00 | 149.3003 | 149.3003 | -69.1910 | 否 | — |
| 戴·提哈 | 2 | 1593.5439 | 1689.5828 | 0 | 80.1093 | 129.0728 | 1.1543 | 1.00 | 0.85 | 148.9926 | 126.6437 | -46.5344 | 否 | — |
| 戴·阿罗曼克 | 1 | 1153.4952 | 175.1951 | 0 | 80.1093 | 108.3150 | 1.0519 | 1.00 | 0.70 | 113.9360 | 79.7552 | +0.3541 | 是 | 20.0000 |
| 戴·科尔坦 | 3 | 441.7464 | 500.9032 | 1 | 81.5500 | 63.5048 | 1.1001 | 1.10 | 1.00 | 76.8472 | 76.8472 | +4.7028 | 是 | 20.4243 |
| 戴·贡里克 | 3 | 1042.9194 | 177.4498 | -1 | 80.1093 | 102.3886 | 1.0524 | 0.90 | 1.00 | 96.9772 | 96.9772 | -16.8679 | 否 | — |
| 戴·瓦朗 | 2 | 912.3460 | 710.9622 | 1 | 80.1093 | 94.9590 | 1.1174 | 1.10 | 0.85 | 116.7201 | 99.2121 | -19.1028 | 否 | — |
| 戴·佛特斯 | 2 | 1243.4669 | 296.5646 | -1 | 80.1093 | 112.9093 | 1.0745 | 0.90 | 0.85 | 109.1849 | 92.8072 | -12.6979 | 否 | — |
| 戴·莫拉恩 | 5 | 1225.5174 | 247.4120 | 0 | 80.1093 | 112.0083 | 1.0662 | 1.00 | 1.10 | 119.4238 | 131.3662 | -51.2569 | 否 | — |
| 戴·热兰 | 1 | 162.0040 | 106.5062 | 0 | 80.1093 | 40.3704 | 1.0351 | 1.00 | 0.70 | 41.7882 | 29.2518 | +50.8575 | 是 | 20.0000 |
| 戴·佛尔坎 | 2 | 587.3088 | 264.1713 | 0 | 80.1093 | 74.1155 | 1.0691 | 1.00 | 0.85 | 79.2398 | 67.3539 | +12.7554 | 是 | 20.0000 |
| 戴·洛塔德 | 1 | 76.2884 | 66.7509 | -1 | 80.1093 | 32.4397 | 1.0236 | 0.90 | 0.70 | 29.8834 | 20.9184 | +59.1909 | 是 | 20.0000 |
| 阿泰加尔的家族 | 1 | 69.2828 | 48.0109 | 1 | 80.1093 | 31.7719 | 1.0175 | 1.10 | 0.70 | 35.5615 | 24.8930 | +55.2163 | 是 | 20.0000 |

旧原公式0/12通过，加入经济主门槛但无数量修正5/12，通过最终数量修正6/12（50%）。六个均为名义1档，假设正报价20且可支付，则六个申请者产生六张自身票；真实报价由 native 决定，不预判合作票和君主最终裁决。未申请的AI有六个，仍可根据第三阶段自主选择支持/弃权。玩家仍可自主申请/投票，不从日志中的过去选择推断新的选择。

戴·阿罗曼克是临界重点：原新版无数量修正时门槛113.9360，新门槛79.7552；目标80.1093，通过差值0.3541。注意戴·科尔坦即便 H=3 不享数量折扣，也因经济总值较低且距离加成通过。国王戴·提哈不申请，不能在有申请者时直接获封。

## 7. 自动化测试与验收矩阵

建议新增 `ModifiedPolitics/tests/Test-SettlementClaimApplication.ps1`；基线未发现此文件，若本地已有则扩展。参照 `Test-SettlementCooperation.ps1` 的 PS7 反射方式加载实际 Debug DLL（不是在 PS 中重写一遍公式然后自测）。需要时使用 `RuntimeHelpers.GetUninitializedObject` 作为仅身份用途的 Clan 夹具，避免未初始化的 native 对象调用真实 campaign 方法；显式 `Evaluate(clan,value,influence,calculating,quote)` 重载正好适合测试。通过明确参数类型/个数定位重载，不依赖反射返回次序。真实 native 估值、地图和事件留给游戏集成验证，不能伪称已执行。

### 7.1 数学/边界

| ID | 测试 | 预期 |
|---|---|---|
| M01 | E=0,H=1,I=0,C=0 | T=17.5，有地 |
| M02 | E=3000,H=3,I=0,C=0 | T=175 |
| M03 | E=3000,H=3,I=500,C=0 | T=192.5 |
| M04 | E=3000,H=1,I=500,C=1 | T=148.225 |
| M05 | E=3000,H=2,I=500,C=-1 | T=147.2625 |
| M06 | H=1,2,3,4,5,6,7,100 | 数量系数分别0.70,0.85,1,1.05,1.10,1.15,1.15,1.15 |
| M07 | H=0,E=0 | ThresholdDetails=null，不能以 T=0 代替 |
| M08 | H<0，E<0，E=NaN/+Infinity/-Infinity | 明确异常，不能错误申请 |
| M09 | I<0 | 沿用 NonNegativeFinite 截断0 |
| M10 | I=NaN/±Infinity | 沿用拒绝非有限值异常 |
| M11 | C=-99,+99 | 分别限制到-2,+2 |
| M12 | E=0,100,500,3000,10000,极大有限值 | T单调非降、有限；不能溢出 |
| M13 | I=0,100,500,10000,极大有限值 | T单调非降、有限 |
| M14 | 固定 E/I/C 遍历 H=1..10 | 单调非降，6后相等 |
| M15 | V恰等于可精确表示的T=175 | 通过门槛（还需报价） |
| M16 | V=174.999、175.001，T=175 | 前拒绝、后通过 |
| M17 | V=79.755近似边界 | 使用原始数值比较，不以日志两位小数判定 |
| M18 | 第6节12氏族固定输入 | 各阈值容差1e-4（表格四舍五入）；恰好6个意愿通过 |
| M19 | 戴·阿罗曼克 H=1 vs H=3，E/I/C/V不变 | H=1通过、H=3拒绝 |
| M20 | 相同 E/I/C，城镇/城堡目标价值 V 相同 | 门槛相同（不增加类型门槛） |

注意实现若采用 `300 * E / (E+3000)` 对极端 double 值乘法可溢出；使用 `300 * (E/(E+3000))`（影响力同理），并确保有限性。实际原生经济值远小于 double 上限，但测试应覆盖。M04/M05 等固定结果需要通过独立断言检查而非复制生产代码表达式。

### 7.2 申请、预算及报价

| ID | 测试 | 预期 |
|---|---|---|
| A01 | 有地 V<T，报价委托若被调用就抛错 | 不查询报价，Weight/Cost=0，ValueBelowThreshold |
| A02 | 有地 V>=T，L=20，报价1=20，I>=20 | ValueMeetsThreshold，档位1 |
| A03 | 有地 V>=T，I<20，报价1=20 | NoPayablePositiveTier，不申请 |
| A04 | 有地 V>=T，I=16，报价1=16 | 折扣允许支付，档位1 |
| A05 | L=100，报价3=101，2=60，库存100 | 从3降到2，记录两次尝试 |
| A06 | L=100，报价3=0，2=60，库存100 | 降到2，InvalidQuote=true |
| A07 | L=60，报价2<0，1=20 | 降到1，InvalidQuote=true |
| A08 | L=60，报价2与1均0 | 不申请，NoPayablePositiveTier，InvalidQuote=true |
| A09 | L<60但报价2极低 | 不尝试2档，名义上限不变 |
| A10 | L=60与L=100恰等于分档线 | 分别名义2、3档 |
| A11 | 有地I=0，V足够 | 正报价不可支付，拒绝申请 |
| A12 | 无地I=0，任意V | Landless，零票，ShouldApply=true |
| A13 | 无地I足够，V极低 | Landless，从3档起找正报价 |
| A14 | 无地I=20，报价3=100/2=60/1=20 | Landless，降到1档 |
| A15 | 无地所有报价无效 | Landless，零票，InvalidQuote=true |
| A16 | 已有一座但E=0 | 仍按有地阈值与报价检查 |
| A17 | quote 委托计数/顺序 | 每尝试档位一次；达到接受档位停止；日志不重复调用 |
| A18 | 所有拒绝/申请的 Reason/Weight/Cost | 保留旧语义；`ToSelfVote` 仅改变输入结果，不改变实现 |
| A19 | 使用真实12组固定输入，统一报价20/60/100 | 6名申请者，全部1档；拒绝者报价调用0次 |
| A20 | 负的/零的实际报价与费用折扣 | 只接受正报价；不把0价当免费票 |

预算夹具必须自行选合适 V/I 使得 `L` 达到声明档位并通过门槛，例如有地 V=2000,I=100 时 L=50 而非100，L=100 测试可用 I=200,V=2000；要测试报价3=101对库存不足，则可用无地 I=100 或报价大于实际库存的有地夹具，不要制造不符合预算逻辑的断言。A05/A06 所列 I=100、L=100 的组合使用无地路径；有地对应测试用 I=200、L=100、3档报价201。此说明是防止错误测试前提。

### 7.3 估值口径与集成（需 native 环境或可靠夹具）

| ID | 测试 | 预期 |
|---|---|---|
| G01 | 一座城镇+一座城堡及附属村庄 | H=2，E为两座要塞原经济值之和，村庄不独立计数 |
| G02 | 正在分配的目标暂时挂在现有所有者列表 | 目标不计H/E/距离 |
| G03 | `clan.Settlements` 有旧所有权引用 | OwnerClan不匹配，排除 |
| G04 | 同一封地重复引用 | 仅计一次，E/H一致 |
| G05 | 不可达领地、距离异常 | 计E/H，不计reachable；原距离回退不变 |
| G06 | 同一氏族的 E 与 Power.GetInputs(clan).Economy | 同一选举准备内一致（允许浮点容差） |
| G07 | 两次准备间领地被攻陷或繁荣改变 | 重新读取；缓存不跨选举 |
| G08 | 玩家不申请/申请/超时 | 自主选择不被新门槛替换 |
| G09 | AI国王没有申请且其他候选存在 | 国王不在合法受封集合；原裁决规则不变 |
| G10 | 无人申请 | 原 NoApplicantsFallback，0费用，不发生额外关系变化 |
| G11 | 有申请却无有效票 | 原 NoEffectiveVotes，仍只在申请者中选择 |
| G12 | 无地申请者无力支付 | 保留零票候选，不被过滤 |
| G13 | 普通合作/君主推翻/第五阶段结算 | 保持已实现规则，不引入额外资源写入 |
| G14 | 玩家王国之外/玩家无王国 | 新应用/汇总/异常诊断不输出 |
| G15 | 同一快照反复查看 UI | 不重复应用评估或打印准备日志 |
| G16 | 无申请日志 | 12条有用申请评估可保留，省略无候选合作和弃权细节；主结论仍可见 |
| G17 | 候选存在日志 | 保留原第三、四、五阶段详细信息及新申请字段 |
| G18 | 真实城镇分配至少一次 | 收集目标价值、E/H、申请比例、合作投票、裁决；记录观察结果，不自动调整参数 |
| G19 | 真实低价值城堡、较高价值城堡各至少一次 | 同上；关注只有一座城镇的氏族、门槛边界及报价降级 |
| G20 | CN/EN 环境 | 模板变量完整、无重复 ID、无未替换占位符 |

若游戏存档/运行环境不可用，G类相应条目标记 BLOCKED，不能凭静态分析标 PASS。建议保存3类实测日志（城镇、低价城堡、高价城堡）再做下一轮调参，不强行要求某固定比例。

## 8. 建议文件清单及施工顺序

1. 读 AGENTS 与调用链、确认 native IsFortification 和 test fixtures；核对工作区。
2. 扩展 `SettlementClaimValue.cs`、`SettlementClaimValueModel.cs`：已有经济价值与领地去重/排除目标。
3. `SettlementAllocationModel.cs`：局部缓存、同一 valuation delegate，避免重复求值；不移动合作或裁决顺序。
4. 新增 `SettlementClaimThreshold.cs`（及轻量 QuoteAttempt 类型，可同文件或按职责拆分）；扩展 `SettlementClaimEvaluation.cs`；调整 `SettlementClaimApplicationModel.cs`，保留影响力预算和原返回语义。
5. `SettlementAllocationDiagnostics.cs`：应用字段、汇总、无申请日志压缩；同步 `ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml`（检查是否还有其他英文资源需要同步）。
6. 新增/扩展 `ModifiedPolitics/tests/Test-SettlementClaimApplication.ps1`；修正因构造参数变化受影响的测试调用，不降低旧测试覆盖。
7. 运行构建、静态检查及回归测试；最后报告结果，不自动部署或提交。

必要的代码注释使用英文，按照 AGENTS.md 新文件文件头说明领域、数据权威和边界，关键内部 API 具有 XML doc。若有新文件使用 SDK-style csproj 自动包含，检查项目文件是否有显式 Compile Include，不无理由修改 csproj。

## 9. 验证命令（Codex 本地执行）

```powershell
Set-Location D:\workspace\bannerlord
git diff --check
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj -c Debug --no-restore
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementClaimApplication.ps1
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementCooperation.ps1
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementRuling.ps1
# 枚举现有第五阶段测试脚本，实际文件名/参数以本地源码为准
Get-ChildItem .\ModifiedPolitics\tests -Filter '*.ps1'
# 执行适用的第五阶段现有测试；不凭猜测执行不存在的脚本
[xml](Get-Content .\ModifiedPolitics\ModifiedPolitics\ModuleData\Languages\CNs\modifiedpolitics-zho-CN.xml -Raw) | Out-Null
git status --short
git diff --stat
git diff --check
```

检查新增/修改的本地化 ID 唯一性和占位符集合。检查原公式搜索结果已不在 AI 申请决策路径（不要删除其他业务中相同数字）。确认没有在第三至第五阶段加入新写操作、没有修改所有权、费用、关系动作或本体其他王国决议 Patch。测试脚本须按实际 DLL 路径加载，不因缺少依赖静默跳过。若 --no-restore 遇到依赖或本机 DLL 缺失，报告阻塞原因，不能伪造成功。

## 10. 最终交付报告模板

- 实际 HEAD/分支；有无原有未提交改动；实际修改文件及职责。
- 新公式及 H 系数，旧参数是否从活动路径彻底移除；说明未改投入规则、阶段3-5、玩家自主选择、存档。
- 真实日志夹具12个氏族复算输出：6个门槛通过、6个拒绝；戴·阿罗曼克 79.7552 / 80.1093；报价假设明确。若实测结果不同，展示原始输入和原因，不能为了命中数字修改已确认公式。
- 附一条实际新 LogApplication 和一条实际汇总日志（未运行游戏则注明示例，不冒充实测）。确认不在非玩家王国内刷日志。
- 构建、各测试脚本、XML、diff、游戏验收逐项 PASS/FAIL/BLOCKED；明确哪些是测试夹具哪些是真实游戏。
- 未运行游戏的情况下不得宣布运行验收通过。提供风险：高价值城镇可能多数氏族都申请，戴·阿罗曼克的临界差小，后续需要多场景调参。
- 未经用户明确授权不部署、不 commit、不 push；保留可审查 diff。

---

方案编制说明：已读取远程 `caf7a8f5` 相关源码并独立 Python 复算表中12组输入；没有修改仓库、没有在本机游戏环境编译或运行。局部估值缓存、不可变诊断字段、无申请情况下只压缩日志、测试脚本组织属于建议的实现选择；若实际源码/环境有差异，应按本方案业务公式与边界适配并报告，不重置第五阶段。
