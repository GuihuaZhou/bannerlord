# ModifiedPolitics 封地申请与授封承载能力再平衡 Codex 施工方案

版本：V1.0  
日期：2026-12-18  
目标仓库：`GuihuaZhou/bannerlord`  
目标模块：`ModifiedPolitics`  
远端审查基线：`main`，`907719fc3ea1e342c3e5f8b63a317af3ad33cd7b`  

## 1. 任务结论

本任务修正封地分配中的两个长期偏差：AI 国王连续把新占领城镇授予自身氏族，以及成年贵族很少的氏族仍持续获得多个封地。

实施必须覆盖三个相互衔接的阶段：

1. AI 氏族是否申请封地：分别计算已有封地价值门槛和已有封地数量门槛，两者取最大值。
2. 普通 AI 是否支持其他申请氏族：在现有政治威胁、关系、意识形态、竞争力和影响力成本之外，加入候选氏族获封后的相对人口封地能力。
3. AI 国王最终授封：用候选氏族获封后的成年贵族人数与封地数量判断承接能力，期望比例为每两名成年贵族对应一块封地；国王氏族适用同一规则。

不得设置固定的氏族封地数量上限，不得追溯剥夺已有封地，不得创建独立的治理负担或收益负担系统，不得预测实际队伍上限、总督、俘虏、工资或未来队伍创建。

## 2. 权威与施工边界

### 2.1 施工前检查

Codex 必须在实际仓库执行并记录：

```powershell
git rev-parse --show-toplevel
git branch --show-current
git rev-parse HEAD
git status --short
```

随后完整阅读根目录 `AGENTS.md`，检查 `ModifiedPolitics` 及 `SettlementAllocation` 下是否存在更深层 `AGENTS.md`。当前源码、当前 Git 状态和本方案共同构成施工权威；若实际调用链已经变化，应先报告差异，再按本方案的业务不变量适配，不得机械覆盖。

### 2.2 允许修改的范围

主要范围：

- `ModifiedPolitics/ModifiedPolitics/ClanCooperation/Models/ClanPoliticalPowerSnapshot.cs`
- `ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Domain/SettlementClaimThreshold.cs`
- `ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Domain/SettlementClaimEvaluation.cs`
- `ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Domain/SettlementRulingEvaluation.cs`
- `ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Models/SettlementClaimApplicationModel.cs`
- `ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Models/SettlementAllocationModel.cs`
- `ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Models/SettlementCooperationVoteModel.cs`
- `ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Models/RulerPoliticalInterestModel.cs`
- `ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Models/SettlementResolutionModel.cs`
- `ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Diagnostics/SettlementAllocationDiagnostics.cs`
- `ModifiedPolitics/ModifiedPolitics/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml`
- 对应的 `ModifiedPolitics/tests` 测试和验收记录

实际施工可增加一个仅包含纯计算函数的域内模型，但不得创建第二份持久化封地、人口或政治实力账本。

### 2.3 禁止修改的范围

- 不修改 ModifiedArmy、ModifiedFamily、ModifiedDiplomacy、ModifiedTroops。
- 不修改封地经济价值公式、文化系数、距离系数和村庄产业系数。
- 不修改 20、60、100、150 投票档位及本体报价逻辑。
- 不修改关系结算公式、推翻议会的影响力价格、Royal Privilege、Good Natured 减免或低影响力兜底支付顺序。
- 不修改政治实力现有 60% 封地经济、30% 影响力、10% 成年贵族权重。
- 不修改玩家申请、玩家投票和玩家国王手动选择的权利。
- 不新增 MCM、XML 平衡参数、存档字段、SaveableTypeDefiner、SyncData 键或静态 Campaign 对象缓存。
- 未经用户明确授权，不部署、不提交、不推送。

## 3. 当前实现事实与问题根因

### 3.1 申请阶段

当前 `SettlementClaimApplicationModel.CalculateThreshold` 使用：

```text
基础门槛 = 25 + 300 × 已有封地经济价值 ÷ 已有封地经济价值加3000
最终门槛 = 基础门槛 × 影响力系数 × Calculating系数 × 封地数量分段系数
```

封地数量分段系数仅为 0.70、0.85、1.00、1.05、1.10、1.15，既不能识别成年贵族不足，也可能让大量低价值城堡受到的限制过弱。

### 3.2 普通 AI 合作阶段

当前普通 AI 的外部候选合作收益为：

```text
政治合作收益 = max，0，最高候选威胁减当前候选威胁
```

候选威胁已经间接包含成年贵族，因为成年贵族占政治实力的 10%。但该维度只表示政治力量，不表示氏族是否还有足够人口承接更多封地。因此成年贵族多的氏族会更有威胁，却没有得到封地利用能力方面的正向评价。

### 3.3 国王裁决阶段

`RulerPoliticalInterestModel.Evaluate` 对国王自身候选直接返回完整 `selfValue`，而其他候选使用支持收益减政治威胁。两类候选不在同一评价尺度上。`SettlementResolutionModel.SelectAi` 又直接按 `Net` 排序，因此国王自身通常占优。

当没有任何申请者时，`GetLegalRecipients` 当前只返回国王氏族。这会在新门槛减少申请者后进一步放大国王自封，必须一并闭环处理。

## 4. 统一统计口径

### 4.1 成年贵族

所有新增计算必须复用 `ClanPoliticalPowerSnapshot` 的 Campaign 当次只读快照，不得在申请、合作和裁决三个阶段分别重新读取世界状态。

成年贵族口径：

- 使用活动 `Campaign.Current.Models.AgeModel.HeroComesOfAge`。
- 来源为 `clan.AliveLords`。
- 去重后仅统计 `hero.Clan == clan`、未死亡且年龄达到成年线的成员。
- 保持现有政治实力快照口径，不因被俘、未生成、禁用或当前职业状态改变计数。
- 非有限年龄、缺失活动模型或不一致输入继续走现有准备失败路径，不使用零值伪造正常结果。

### 4.2 已有封地

- 只统计当前由氏族所有的城镇和城堡。
- 不统计村庄。
- 排除本次待分配的目标封地，避免临时所有权或准备阶段状态导致重复计算。
- 对对象和 StringId 去重，输入不一致时失败，不静默修正。

### 4.3 快照扩展

在 `ClanPoliticalPower` 中增加只读 `Holdings`，由 `ClanPoliticalPowerSnapshot.CaptureCore` 与 Economy、Influence、Adults 同次生成。增加纯读方法：

```text
ProjectedHoldings(clan) = Holdings + 1
ProjectedAdultsPerFief(clan) = Adults ÷ ProjectedHoldings
KingdomProjectedAdultsPerFief = 全部快照成年贵族总数 ÷ 全部已有封地数加1
```

必须校验候选氏族存在于快照、封地数非负、分母大于零、结果有限。现有 `Share`、`Relative` 和政治实力权重保持不变。

## 5. AI 申请门槛

### 5.1 术语

代码和日志统一称为“申请门槛”。它表示目标封地对氏族的价值至少要达到多少，并不是氏族最多可以拥有多少封地。

申请条件保持：

```text
目标封地氏族价值 >= 最终申请门槛
```

### 5.2 输入

```text
E = 已有封地经济价值总和
F = 已有城镇和城堡数量
A = 成年贵族人数
Ae = max，2，A
I = max，0，当前影响力
C = clamp，Calculating，-2，2
```

门槛只使用已有封地，不把目标封地加入 E 或 F。目标封地已经位于比较式左侧的“目标封地氏族价值”中，若再加入右侧会重复计算。

### 5.3 价值申请门槛

```text
人均已有封地价值 P = E ÷ Ae
价值申请门槛 Tv = 25 + 300 × P ÷ P加600
```

Tv 从 25 连续趋近 325，不允许额外截断或分段。

### 5.4 数量申请门槛

```text
人口封地密度 D = 2 × F ÷ Ae
数量申请门槛 Tc = 25 + 300 × D ÷ D加6
```

D 中的 2 表示每两名成年贵族对应一块封地的期望比例。Tc 从 25 连续趋近 325，不是固定封地数量阈值。

### 5.5 最终门槛

保留当前影响力和 Calculating 修正：

```text
影响力系数 Mi = 1 + 0.2 × I ÷ I加500
性格系数 Mc = 1 + 0.1 × C
门槛基础 B = max，Tv，Tc
最终申请门槛 T = B × Mi × Mc
```

删除原有按 F 选择的 0.70 至 1.15 `HoldingsMultiplier`。不得在新公式外继续乘旧封地数量系数，也不得保留旧的 `25 + 300 × E ÷ E加3000`，否则会重复惩罚已有封地。

### 5.6 无封地氏族

当 F 为 0 时，保持当前行为：

- `CalculateThreshold` 返回 null。
- AI 直接成为申请者。
- 允许零影响力、零权重进入候选集合。
- 仍选择实际可负担的最高投票档位。
- 成年贵族人数不阻止获得第一块封地。

### 5.7 参考值

以下只用于测试，不得改成查表实现：

| E | F | A | Tv | Tc | B |
|---:|---:|---:|---:|---:|---:|
| 80 | 1 | 2 | 43.750000 | 67.857143 | 67.857143 |
| 160 | 2 | 2 | 60.294118 | 100.000000 | 100.000000 |
| 240 | 3 | 2 | 75.000000 | 125.000000 | 125.000000 |
| 900 | 1 | 4 | 106.818182 | 48.076923 | 106.818182 |
| 1800 | 2 | 4 | 153.571429 | 67.857143 | 153.571429 |
| 3000 | 5 | 2 | 239.285714 | 161.363636 | 239.285714 |
| 400 | 5 | 10 | 43.750000 | 67.857143 | 67.857143 |

## 6. 普通 AI 支持其他氏族

### 6.1 适用范围

只修正普通 AI 对外部候选人的合作收益。候选人自己最初的申请意愿和自票预算继续由申请模型决定，不重复加入本节修正。玩家票和国王固定票不进入多轮普通 AI 调整。

### 6.2 动态王国基准

不能用“已有三块封地就是多”之类固定值。合作投票使用王国获封后的平均成年贵族封地比：

```text
K = 王国快照中的成年贵族总数 ÷ 王国已有封地总数加1
```

对候选氏族：

```text
R = 候选成年贵族人数 ÷ 候选已有封地数加1
相对承接指数 X = R ÷ K
承接修正 S = 20 × clamp，X减1，-1，1
```

K 必须大于零且为有限数。若快照在正式准备时无法可靠生成，沿用现有原则使本次准备失败，不使用默认平均值。

### 6.3 合作收益

现有政治收益继续计算：

```text
P = max，0，最高候选威胁减当前候选威胁
```

外部候选人的最终合作收益改为：

```text
合作收益 = max，0，P加S
```

解释：

- X 等于 1 时不修正。
- X 为 1.5 时加 10。
- X 为 2 或更高时最多加 20。
- X 为 0.5 时减 10。
- X 为 0 时最多减 20。

后续 `InvestmentLimit`、性格系数、竞争力平方、实际报价、支付能力、净效用、切换阈值 1、随机顺序和最多三轮保持不变。

### 6.4 不得重复使用

- 不把申请门槛直接加入合作收益。
- 不再次判断候选资格。
- 不改变政治实力中的成年贵族 10% 权重。
- 不用目标封地文化、距离或候选人的申请利润直接给其他氏族加分。

## 7. AI 国王授封

### 7.1 简化原则

国王只额外考虑成年贵族人数和封地数量，不读取队伍上限、现有领主队伍、总督、俘虏、工资或预测新 Party。两名成年贵族对应一块封地是期望比例，不是硬资格。

### 7.2 承接指数

对每个候选氏族按获封后状态计算：

```text
R = 成年贵族人数 ÷ 已有封地数加1
Z = clamp，R ÷ 2减1，-1，1
国王承接修正 G = 0.5 × 目标封地经济价值 × Z
```

参考：

| 获封后每块封地成年贵族 | Z | G 相对目标经济价值 |
|---:|---:|---:|
| 0 | -1.00 | -50% |
| 1 | -0.50 | -25% |
| 1.5 | -0.25 | -12.5% |
| 2 | 0 | 0 |
| 3 | 0.50 | +25% |
| 4及以上 | 1.00 | +50% |

### 7.3 非国王候选

保留现有政治支持、威胁、关系、意识形态、主观影响力成本和关系成本。将 G 加入政治利益：

```text
候选政治利益 = 原支持收益减原政治威胁加G
候选最终净收益 = 候选政治利益减主观影响力成本减关系成本
```

### 7.4 国王自身候选

删除当前 `candidate == ruler` 时直接令 `Benefit = selfValue` 的特殊结果。国王自身候选的政治利益只使用 G：

```text
国王自身候选政治利益 = G
```

原因：目标封地的私人价值不能继续以完整正数与其他候选的净政治收益直接比较。国王若成年贵族充足、封地较少，G 为正；比例正好两人一地时 G 为零；人口不足时 G 为负。这样国王自封与其他候选进入相同的目标经济价值尺度。

`selfValue` 可以从国王裁决接口中删除；若仍被其他诊断或兼容代码引用，只能保留为日志输入，不得参与国王自身候选排序。

### 7.5 选择顺序与成本

`SettlementResolutionModel.SelectAi` 继续按以下顺序：

1. 排除 `Blocked` 不为空的候选。
2. `Net` 从高到低。
3. 是否属于最高票候选。
4. 获得票数从高到低。
5. StringId 稳定排序。

不得让承接指数绕过投票推翻权限、绝对影响力限制、相对影响力限制或实际支付能力。

## 8. 无申请者闭环

### 8.1 AI 国王

当 `ClaimantClans.Count == 0` 且统治者不是玩家氏族时，不再把国王设为唯一合法接收者。使用全部 `EligibleClans` 作为行政兜底候选，按以下顺序选择：

1. 获封后每块封地成年贵族人数 R，从高到低。
2. 已有封地数量，从少到多。
3. 已有封地经济价值，从低到高。
4. StringId，从小到大。

此路径没有议会投票和推翻行为：

- 不产生普通投票费用。
- 不产生国王推翻费用。
- 不伪造申请、自票或支持票。
- 仍通过现有 `SettlementResolutionService` 和本体授封动作执行。
- 结果类型改为 `NoApplicantsCapacityFallback`。
- 关系结算继续按无申请者语义，不伪造反对者。

国王氏族包含在候选中，但没有特殊优先级。

### 8.2 玩家国王

玩家国王的现有交互和选择范围不在本任务中扩大。无申请者时保持当前玩家路径，避免未经设计新增强制授予非申请氏族的 UI 和确认语义。

### 8.3 失败边界

若 AI 无申请者路径不存在合法氏族、快照缺失或排序输入无效，本次自动结算失败并使用现有一次性失败保护和错误日志；不得退回“默认授予国王”，不得创建补偿或重复执行。

## 9. 数据结构与实现映射

### 9.1 `ClanPoliticalPowerSnapshot`

- `ClanPoliticalPower` 增加 `Holdings`。
- `CaptureCore` 同次读取经济价值、影响力、成年贵族和封地数。
- 增加本方案第 4 节所需的纯函数。
- 更新所有反射构造测试。

### 9.2 `SettlementClaimThreshold`

用以下只读字段替代 `Base`、`HoldingsMultiplier` 的旧语义：

- `Adults`
- `EffectiveAdults`
- `Holdings`
- `ExistingEconomy`
- `PerAdultEconomy`
- `FiefDensity`
- `ValueThreshold`
- `CountThreshold`
- `SelectedThreshold`
- `InfluenceMultiplier`
- `CalculatingMultiplier`
- `Final`
- `SelectedSource`，固定为 `Value`、`Count` 或 `Equal`

该类型不是存档类型，可以安全重构；不得保留含义错误的兼容别名来掩盖日志或测试未更新。

### 9.3 `SettlementClaimApplicationModel`

- `Evaluate` 增加成年贵族输入，生产入口从冻结快照传入。
- `CalculateThreshold` 改为纯函数：`economy, holdings, adults, influence, calculating`。
- 保持门槛相等时允许申请。
- 保持通过门槛后才查询实际报价。
- 保持有地氏族必须找到正数可支付档位。
- 保持无地氏族允许零票申请。

### 9.4 `SettlementCooperationVoteModel`

- 冻结每个候选的 R、K、X、S，与现有威胁和报价一起在首轮前完成。
- 多轮内部不得重新读取 Campaign。
- `Strategy.Benefit` 存最终合作收益。
- 诊断记录政治收益 P 和承接修正 S，不能只记录合计。

### 9.5 `RulerPoliticalInterestModel`

- 为每个候选计算 R、Z、G。
- 非国王候选在现有 `support - threat` 上加入 G。
- 国王自身候选只使用 G，删除完整 `selfValue` 特判。
- 扩展 `RulerPoliticalInterest` 保存 Adults、Holdings、ProjectedHoldings、AdultsPerFief、CapacityIndex、CapacityAdjustment，供日志和测试复算。

### 9.6 `SettlementResolutionModel`

- 正常有申请者路径保持现有合法接收者、成本和选择顺序。
- 增加 AI 无申请者行政兜底路径。
- 不把行政兜底伪装成最高票或议会选择。
- `Kind` 明确区分 `NoApplicantsCapacityFallback`。
- 玩家路径保持原样。

## 10. 诊断日志

### 10.1 总体要求

- 只在玩家当前王国内打印逐氏族 AI 封地日志；玩家无王国时不打印。
- 全局配置或兼容性失败仍按系统错误记录。
- 英文为源模板，补齐中文本地化，字段完全一致。
- 不使用加号拼接结果，不使用无意义符号堆叠；保留正常中文标点和方括号分类。
- 同一正式准备只计算和打印一次，不因 UI 刷新、预览或支付复检重复刷屏。

### 10.2 申请日志

每个 AI 氏族至少记录：

```text
氏族，成年贵族，有效成年贵族，已有封地数，已有封地价值，
人均价值，人口封地密度，价值门槛，数量门槛，采用项，
影响力系数，谋算系数，最终门槛，目标氏族价值，差额，
申请结果，投票档位，实际报价，原因。
```

### 10.3 普通合作日志

对实际比较或改变选票的策略记录：

```text
投票氏族，候选氏族，候选成年贵族，候选已有封地数，
候选获封后封地数，候选获封后成年贵族每地，王国预计平均，
相对承接指数，政治合作收益，承接修正，最终合作收益，
竞争力，影响力主观成本，净效用，旧选择，新选择，原因。
```

维持现有轮次汇总，禁止为每个未进入有效策略的零收益组合输出重复屏幕日志。

### 10.4 国王裁决日志

每个合法候选至少记录：

```text
候选氏族，是否国王氏族，成年贵族，已有封地数，获封后封地数，
获封后每地成年贵族，承接指数，目标经济价值，承接修正，
原政治支持，原政治威胁，主观影响力成本，关系成本，最终净收益，
票数，是否议会最高票，支付限制，最终结果。
```

无申请者兜底必须打印完整排序键和最终接收者，不能继续使用“无人申请所以归国王”的旧文案。

## 11. 自动化测试

### 11.1 申请模型

更新 `Test-SettlementClaimApplication.ps1`：

- 验证第 5.7 节全部参考值，误差不超过 `1e-6`。
- Tv 主导、Tc 主导和两者相等。
- A 为 0、1、2 时 Ae 均为 2；A 大于 2 时使用真实人数。
- F 为 0 时返回 null，无地零影响力仍申请。
- 门槛相等允许申请，低 `0.001` 拒绝。
- 保留影响力和 Calculating 的边界测试。
- 保留 20、60、100、150 档位、折扣报价、降档、非法报价和零票无地申请测试。
- 负经济、负封地、负成年人数、NaN 和 Infinity 必须拒绝。
- 原历史城堡案例增加明确成年贵族字段并重新计算预期；不得继续断言旧公式数值。

### 11.2 合作模型

更新 `Test-SettlementCooperation.ps1`：

- 政治实力原有数值不变，新增 Holdings 只影响新承接计算。
- K、R、X、S 的正常值、上下限和非法输入。
- 相同政治威胁下，获封后人口封地比更高的候选获得更高合作收益。
- 候选低于王国平均时受到负修正，但最终收益不低于零。
- 申请者自己的自票收益不重复加入 S。
- 冻结输入、多轮最多三轮、随机顺序、循环检测、切换阈值、报价次数和 Campaign 零重读保持现有断言。

### 11.3 国王裁决

更新 `Test-SettlementRuling.ps1` 和 `Test-SettlementRulerRelations.ps1`：

- 每地成年贵族为 0、1、1.5、2、3、4 时 Z 和 G 精确符合第 7.2 节。
- 国王自身候选不再使用完整 selfValue。
- 国王成年贵族少且封地多时，自身候选净收益下降。
- 非国王候选保留原政治收益，并正确加入 G。
- G 不改变 `Blocked`、报价、支付、推翻成本和关系成本。
- 正常议会路径仍只允许申请者获封。
- AI 无申请者从全部合法氏族按 R、F、E、StringId 排序。
- AI 无申请者不收费、不伪造票、不伪造关系反对。
- 玩家国王无申请者路径保持当前行为。
- 所有候选人口不足时仍能选择比例最高者，不形成硬性禁止。
- 平手排序确定且与枚举顺序无关。

### 11.4 静态和本地化检查

- 新增日志模板与中文条目一一对应，变量集合完全一致。
- 搜索确认旧 `HoldingsMultiplier`、旧无人申请归国王文案和国王 `selfValue` 排序逻辑不再处于活动路径。
- 搜索确认没有新增存档字段、静态 Campaign 引用和跨模块依赖。

## 12. 构建与回归

必须依次执行并报告：

1. 当前仓库已有的相关静态检查。
2. `dotnet build` Debug。
3. `dotnet build` Release。
4. `Test-SettlementClaimApplication.ps1`。
5. `Test-SettlementCooperation.ps1`。
6. `Test-SettlementRuling.ps1`。
7. `Test-SettlementRulerRelations.ps1`。
8. `Test-SettlementRelations.ps1`。
9. `Test-SettlementVoteTiers.ps1`。
10. 其他因签名或日志变化受到影响的 ModifiedPolitics 测试。

每项只报告实际观察到的 PASS、FAIL 或 BLOCKED。编译通过不等于游戏运行通过。

如仓库存在真实封地分配日志或历史回放夹具，必须用新公式回放并报告：

- 各王国申请者数量变化。
- 价值门槛与数量门槛各自主导次数。
- 国王氏族成为最终接收者的次数变化。
- 无申请者行政兜底次数。
- 成年贵族少、封地多的氏族继续获封次数。

不得为了让回放“更好看”自行调整本方案常量。若真实日志显示尺度不合理，只报告结果和建议，不在同一次施工中擅自改参数。

## 13. 存档和运行时兼容性

- 本任务只改变正式封地决议准备后的纯计算和最终候选选择，不新增持久化数据。
- 已存在的待处理决议在加载后应按当前 Behavior 的重建规则重新准备；不得序列化新的快照或选票缓存。
- 已经拥有的封地不追溯重分配。
- 正在进行的玩家申请和投票交互不得因新增 AI 字段失效。
- 原生授封 Action、完成事件、影响力扣除和关系写入仍由现有 Service 执行，禁止新增第二写入路径。
- 回调异常继续遵循仓库现有“记录实际写入状态并停止”的规则，不新增回滚或补偿。

## 14. 验收标准

全部满足才可报告代码施工完成：

1. 有地 AI 使用 Tv、Tc 最大值作为唯一申请门槛基础。
2. 无地氏族原有优先申请行为不变。
3. 普通 AI 外部合作使用动态王国人口封地基准，没有固定封地数阈值。
4. 国王使用两名成年贵族对应一块封地的简化评分，不读取 Party、总督、俘虏或工资。
5. 国王自身候选不再直接获得完整 selfValue。
6. AI 无申请者不再无条件归国王。
7. 玩家申请、玩家投票和玩家国王路径保持原有权限。
8. 影响力成本、关系成本、投票档位和原生写入链未改变。
9. 日志能够逐项复算申请、合作和国王裁决。
10. Debug、Release 和全部相关自动化测试通过；无法运行的游戏内验证明确标记 BLOCKED。
11. `git diff` 只包含 ModifiedPolitics 本任务文件，没有部署、提交或推送。

## 15. Codex 最终交付格式

最终报告必须包含：

- 实际分支和 HEAD。
- 实际修改文件列表。
- 三段公式分别落在哪些方法。
- 与本方案的任何差异及原因。
- Debug、Release、每项测试的 PASS、FAIL 或 BLOCKED。
- 历史回放的关键统计。
- 存档兼容性结论。
- 未验证的游戏内风险。
- 明确确认未部署、未提交、未推送。

不得只说“全部完成”，不得把静态测试通过表述为真实游戏长期平衡已经验证。
