# ModifiedArmy：Clan 财政与军事管理重构施工方案 V2（仓库实查版）

> 设计版本：2026-12-08，V2；00～06 最终业务共识 + 逐文件实施合同  
> 远端基线：`e37f276c13b2e32a07d2568eac2ba4727abcd86e`（`GuihuaZhou/bannerlord`）  
> 工作区：`D:\workspace\bannerlord`；模块根目录：`ModifiedArmy/ModifiedArmy`。  
> 本文为 Codex 施工方案，不代表已完成实现。按阶段施工并验收，可以在一次施工任务中连续完成；不擅自扩展业务范围。

## 阅读导航

- 第一部分：00～06 最终业务合同（公式、阈值、范围、操作顺序、最终验收）。
- 第二部分：施工细则 A～G（实际 Git 基线、逐文件变更、数据合同、伪代码、真实写入与事件、存档及日志、测试案例）。**施工时两部分都要读取；不能只看第一部分概述。**

## 0. 阅读顺序和施工约束

- 本文以最后一轮确认的规则为准，覆盖讨论过程中提出但已废弃的候选方案。尤其不得恢复 85% 工资增长阈值、95% Clan 优化阈值、固定战斗力达标阈值、兵种配额或主动换兵机制。
- 独立先行任务在远端基线已见实际代码变更：硬容量补员、50人创建门槛移除、驻军上限比例移除及和平复员停用；仍有旧战时休整兼容下限。详见施工细则 A.2。施工前核查本地实际代码和日志，不重复实现已完成部分。保留用户其他修改。
- 优先使用 `code/` 中的本体反编译源码检查真实方法、调用顺序及参数；必要时补充核查实际接口。本文后半部分“施工细则”以该远端提交实际源码、符号、调用链为基础；待实现的新类型和伪代码均明确标注，仍以现场本地代码为准。
- 本次只修改 ModifiedArmy 必要代码及配置、汉化和设计文档；对其他 MOD 依赖的公共接口保持兼容。不编辑本体反编译文件，不修改外交战争倾向本身，不改变玩家手动军队管理。
- 不修改解救俘虏的接收规则，不修改本体逃兵逻辑。只对已经发生的工资、编制变化进行统一评估。
- 不引入第三方数学优化库，不创建与既有任务系统重复的持久化休整状态。不自动提交或推送。

| 阶段 | 内容 | 主要验收 |
|---|---|---|
| 00 | 整体架构、前置审计 | 职责唯一、接口兼容、调用顺序明确 |
| 01 | Clan 财政模型 | 军事总工资上限及招募预算正确 |
| 02 | 工资额度动态分配 | 单部队上限、创建预留、增长回收及阈值正确 |
| 03 | 野战兵员质量评价 | 单兵质量及部队实力汇总，无额外兵种配额 |
| 04 | 封建兵到期预测与返乡 | 每日七天滚动预测、统一优化触发 |
| 05 | 局部与全局兵员优化 | 合法返乡、调拨、裁员、解散，降低工资且保留实力 |
| 06 | 集成、清理、迁移、日志及测试 | 消除多入口冲突、兼容存档、编译与实机验收 |

---

# 00 整体架构

## 00.1 两个核心 Model

以下是建议类型名；允许在现有命名空间内合理合并，不得额外引入职责重复的核心模型。

| 类型 | 职责 | 不负责 |
|---|---|---|
| `ClanFiscalModel` | 从本体有效财政模型及当前实际军费计算财政快照、Clan 军事工资总上限和招募预算 | 单支部队分配、封建兵到期预测、裁员及 AI 指令 |
| `ClanMilitaryManagementModel` | 工资额度分配、预测、创建额度审批、兵员质量评价、优化计划 | 直接修改名册、扣款、执行移动指令 |
| `ClanFinancialEvaluationService`（现有协调服务扩展） | 保证财政评估先于军事评估，统一入口、失效与去重 | 重复实现两个 Model 的公式 |
| 既有执行 Service、Behavior | 事务性执行名册操作、返乡、调拨、AI 任务与正式解散 | 自行计算另一套财政上限或优化标准 |

原则：Model 计算并输出计划，Service 执行实际操作，Behavior 响应游戏事件和调度任务。不要依靠 Behavior 注册顺序来保证模型执行顺序。

## 00.2 管理范围

- 对符合现有 AI 管理资格的 Clan，统计其受管理野战领主部队和城镇/城堡驻军。以真实 Clan 所属关系、活动状态及驻军所有权判断，去重，避免部队被重复计算。
- 排除商队、村民、民兵、封邑储备独立组件等非军事管理对象；保留现有特殊势力、叛军、小家族等合法性判断，实施时逐项核实适用范围。
- 玩家 Clan 及其手动工资控制不受新 AI 管理规则影响。
- 现有职业兵、封建兵模板、文化和兵营限制、兵源池、真实服役记录、调拨绑定、护卫预留、硬编制继续有效。

## 00.3 调用顺序与失效处理

1. 协调服务读取/刷新财政快照（需要时），无有效快照则不执行破坏性操作。
2. 军事 Model 读取当前真实名册、工资及七天预测。
3. 判断 Clan 招募预算清零、工资总量压力；统一分配/回收工资额度，确定是全局优化还是局部优化。
4. 输出优化计划，由 Service 执行即时操作、创建/更新已有 AI 任务。
5. 实际名册变化后重新核对实际工资、分配额度及招募限制；不循环触发同一评估，不重复执行当日增长。
6. 对失败、失效和在途计划按阶段05处理；财政快照无效不得使用默认零预算强制裁员。

财政快照为运行时数据，不额外存储整套模型状态。已有预算消耗记录及公共接口需保留语义。必要的一次性迁移标记可用最小兼容字段，不能变成第二套休整状态机。

---

# 01 Clan 财政模型

## 01.1 财政数据来源

统一从有效本体模型读取数据，不能实例化 `DefaultClanFinanceModel` 绕开其他 MOD 的财政修改。

```csharp
// 示意，实际签名以 code/ 及本地项目为准
G = Clan.Gold;
N = Campaign.Current.Models.ClanFinanceModel
    .CalculateClanGoldChange(clan, false, false, true).ResultNumber;
E = Math.Abs(Campaign.Current.Models.ClanFinanceModel
    .CalculateClanExpenses(clan, false, false, true).ResultNumber);
W = Sum(managedMilitaryParties.Select(p => p.TotalWage));
```

- G：当前家族金币；N：当前每日财政净变化（已经包含本体/其他 MOD 纳入的收支）；E：每日总支出绝对值；W：管理范围内实际每日军事工资。
- 不把 W 加回 N，不自行重构税收、贡金、商队收益等本体收支。
- 使用 `MobileParty.TotalWage` 或经核实等价的有效工资模型；正确包含封建兵免薪、职业兵工资、雇佣兵加成、战争倍率、Perk 和取整。不要使用平均工资乘人数估算实际军费。
- 预测封建兵到期工资由军事 Model 完成，不计入财政 Model 的 W。

## 01.2 军事工资总上限（已确认公式）

```text
R = max(30000, 0.40 * G, 14 * E)
S = max(0, G - R) / 30
I = N >= 0 ? 0.70 * N : 1.50 * N
B = max(0, W + S + I)
```

R 为安全财政储备，S 为可动用储备折算的每日额度，I 为净收入调整，B 为 Clan 每日军事工资总上限。按最终设置保留 30 天折算期限；不增加额外的 45/90 天财政检查、不增加平滑或上限增长速率限制、不限制 N 为负时必须缩军。即使 N 为负，足够的可用储备仍可能支撑更高军费。

示例：G=100000、E=6000、W=4000、N=-200，R=84000，S≈533.33，I=-300，B≈4233.33。净收入为负并不必然导致工资额度下降。

## 01.3 招募预算：保留已有公式

沿用 `ClanRecruitmentBudgetManager` 现有经济承诺及实际购买预算规则，合并计算职责，不另造一套预算：

```text
forecast = N >= 0 ? N * 0.10 * 7 : N * 1.50 * 30
commitment = 0.10 * max(0, G + forecast - R)
purchase = min(commitment, max(0, G - R))
```

一次付薪兵员招募按原规则消耗购买成本与经济承诺：购买费用以及新增每日工资乘 30 天。保留现有封建兵免薪征召的特殊规则、事务扣减和回滚。以上 forecast 是旧招募预算中的净收入预测，与阶段04七天到期军费预测完全不同，不得混淆。

Clan 实际总工资 `W > 0.80 * B` 时，有效剩余招募预算清零；免薪封建兵按阶段06准入规则仍可征召。优化至 90% 并不会自动恢复招募预算；须实际工资回到 80% 以内，且仍有原有可用预算。不得借同日重新评估将已消费的额度恢复为初始预算。建议用当日真实预算消费台账及门控状态区分“当前禁止使用”和“已实际消耗”，具体存储复用现有机制。

## 01.4 刷新时机与兼容

- 每日 Clan 评估、新游戏初始化、读取存档、新获/失去封地、宣战/议和：按已确认规则刷新财政快照，然后执行军事评估。
- 创建、解散、重大调拨、裁员、返乡、解救俘虏造成名册突变：进行军事重评估，不反复重算财政上限公式。正常招募/小额变化在实际准入及日常评估中处理，不为每名士兵启动全局搜索。
- 保留现有 `ClanFiscalStateModel.TryGetState` 及招募预算公开快照 API 的兼容外观，核实 ModifiedPolitics 等消费者；旧 Critical/Tight/Normal 财富档位不作为新裁员触发条件。
- 同日多次刷新不能重置已用招募预算；真正跨日才按现有规则初始化当日账本。用统一协调入口处理重入、重复事件和无效 Clan。

重点审计：`PartyManagement/Finance/Models/ClanFiscalStateModel.cs`、`Recruitment/Finance/ClanRecruitmentBudgetManager.cs`、`PartyManagement/Finance/Services/ClanFinancialEvaluationService.cs`、`code/DefaultClanFinanceModel.cs`、ModifiedPolitics 的 `SettlementEconomyClanFinanceModel` 与 `KingdomClanFinanceUI`。

阶段01验收：独立公式测试、有效本体财政模型调用、实际工资统计、同日消费不重置、其他 MOD 公开 API 兼容。暂未接管工资写入时不要令两个模型同时控制同一字段。

---

# 02 工资额度动态管理

## 02.1 固定参数及一次性初始化

| 项目 | 数值/规则 |
|---|---|
| 野战硬工资上限 | 6000 |
| 驻军硬工资上限 | 4000 |
| 新建野战部队初始工资额度 | 3000 |
| 已有 AI 部队首次初始化 | min(硬工资上限, ceil(实际工资 * 1.1)) |
| 新获得驻军 | 同上，按接收时实际工资初始化并进行 Clan 分配 |
| 常规增长 | 当前 PaymentLimit * 1.1；每日最多一次 |
| 零额度启动 | 300（有预算且有补员空间时） |
| 满编回收 | min(当前额度, ceil(实际工资 * 1.1))，不因回收而主动增加额度 |

以上初始化只执行一次；正常读档不得重新给所有部队赋予 1.1 倍工资。新建野战部队按 3000 专项预留，不与已有部队初始化混用。初始化及获地时若预算不足，则统一处理，不假装 Clan 有足够余额。

## 02.2 最终阈值（覆盖所有旧版本）

部队级使用实际工资 Wp 和当前 PaymentLimit Lp；Clan 级使用实际总工资 W 和总上限 B。使用金额直接比较，避免零分母。

| 层级 | 触发条件 | 行为 |
|---|---|---|
| 部队 | Wp > 0.80 * Lp | 未满编且有财政额度，尝试增长上限 |
| 部队 | Wp > 0.90 * Lp | 停止招募（含免薪封建兵）和升级；不阻止工资增长 |
| 部队 | Wp > Lp 或七天预测 Wp7 > Lp | 尝试重新分配，仍超限则启动局部优化 |
| Clan | W > 0.80 * B | 清零有效招募预算 |
| Clan | W > B 或七天预测 W7 > B | 启动全局优化，覆盖局部优化 |
| 已触发优化 | 实际及预测工资达到对应上限的 90% 以内 | 安全目标，停止继续削减 |

触发使用严格 `>`，安全目标 `<=`。80%/90% 的日常门控使用实际工资；预测工资仅用于优化。零上限且工资为零不能误判为超限。允许增长到超过当前值但不得突破硬工资上限和 Clan 总分配额度。

保留现有招募预算中“新增付薪兵员不得突破个体工资额度 90%”的准入检查，而非只在当前工资已经超过90%后才检查。升级同样核对新增实际工资，避免一次升级大批兵员跨越限制；不另设升级质量配额。现有长期工资及经济承诺约束需要审计，保留其合法经济准入语义，不以另一套独立估计工资公式替代本轮实际工资阈值。

## 02.3 常规增长、回收、分配优先级

- 缺员仅看当前人数 / 有效硬编制；未满编且实际工资超过80%，每日可增长一次，按**当前额度**乘1.1（不是实际工资乘1.1）。满编不为追求质量主动增加额度或替换士兵。驻军没有独立战斗力达标目标，按模板正常生产直至有效硬编制/财政等约束。
- 分配可按可用预算提供部分增长，不能通过大范围一次性增长绕过每日10%规则。零额度启动的300是候选分配额度；受预算和硬上限限制。取整保持一致，避免很小正额度因舍入永不增长；实施时记录选用的整数处理。
- 优先满足家族领袖野战部队和全部驻军，其次普通野战部队；同组主部队/边境驻军参考权重1.5，内陆驻军/普通部队1。权重用于闲置额度分配，不用于强制裁减或决定谁必须解散。
- 允许 Clan 有未分配工资额度，不设计额外固定 Clan 工资预留，不按预估兵员工资预先分配所有预算。
- 当 B 下降时，先回收满编/不再需要增长的闲置额度，再回收未满编普通野战部队闲置额度，再回收主部队及驻军闲置额度；如仍不足，允许回收到实际工资水平。不得通过简单设置低额度假装已经节省实际工资。
- 局部超限可从未分配额度或其他部队的合法闲置额度调整；这属于解决工资错配的重新分配，而非常规每日10%增长。不得因此突破个体硬上限、Clan总上限或动用其他部队实际工资所需额度。若无法解决则阶段05。
- 总实际工资已大于 B 时，数学上无法同时保证每支分配额度覆盖实际工资且总分配不超 B。应明确报告临时缺口，保留实际工资账实一致，按阶段05最优可行计划处理，而非虚增 B 或假报节省。

## 02.4 新建野战部队

- 创建前审批并预留3000每日工资额度。未分配额度不足时可回收其他部队闲置额度，但不得为创建新部队而裁减现役士兵。
- 同一 Clan 的多个创建候选共享预留台账，防止并发/重复审批超用；预览不扣购买预算、不生成兵源、不实际创建部队；失败/未选候选释放预留。
- 保留本体可创建条件、真实兵源、封邑绑定、基地预留和合法性检查。取消固定50人最低门槛、固定和平/战时人数目标及战争倾向造成的野战人数上限（前置任务核查）。3000是工资额度，不是最低现役部队工资，不作为解散阈值。
- 不因填满编制而强制低质量招募；现有招募优先级不改成固定配额。

重点审计：`MobilePartyWageLimitCalculator`、`ClanFinancialEvaluationPatch`、`GarrisonWageLimitModel/Behavior/Patch`、`RecruitmentBudget`、`AiRecruitmentFinancialModel`、`NewPartyWageModel`、`PartyCreationCoordinator`、`PlannedLordPartySubjectFactory`。统一所有 AI PaymentLimit 写入点；玩家原有驻军手动配置保持原状。

阶段02验收：首次与读档、0额度、80/90/100边界、日内重复、满编回收、优先级、创建预留、局部额度错配、拥有新驻军导致总额压力。

---

# 03 兵员质量评价（不再设计综合战斗力）

| Tier | 类别 | 单兵质量分 |
|---|---|---:|
| T1 | 低 | 10 |
| T2 | 低 | 20 |
| T3 | 低 | 40 |
| T4 | 中 | 65 |
| T5 | 高 | 85 |
| T6 | 高 | 100 |

普通士兵质量总值 `V = sum(count_i * score_i)`；平均质量 `Q = V / regularCount`，空名册取0；伤员计入，Hero、俘虏不计入。以真实 CharacterObject.Tier 读取，不从兵种名称或工资反推。T0/超出T6的特殊兵种没有明确评分共识，实施前检查是否实际进入受管理名册，如存在按施工细则D.1核实兼容处理，不擅自增加新的质量分档。

- 野战部队理想质量**尽量超过75分**，没有上限，不因为超过75就停止招募，不因为低于75就主动替换士兵。评价可保留低/中/高显示分界50/70，但不作为工资或招募准入门槛。
- 部队缺员直接使用人数与有效硬编制之比。删除候选综合战斗力 `Q * R`、本体战斗力参考满编T4、弱/一般/强综合阈值及兵种结构评分的设计；本体既有军事战斗力及军团逻辑保持原状。
- 不新增文化兵种结构表。`professionalTroopTemplates.xml`、`fiefPartyTemplates.xml` 已决定生产兵种结构；不调整生产模板、权重、文化、兵营条件。
- 驻军是职业兵储备和防御力量。不设计驻军质量评级、质量达标线或固定步射配比。保留旧按人数判断求援和增援数量/来源/执行，保留最低常驻75人调出保护及其现有防御下限语义。常规自动补员不恢复旧75%/85%上限；硬容量包含外出护卫预留。
- 评分在常态只评价野战质量；阶段05明确允许复用单兵分值计算包括驻军在内的全局现役兵员质量损失和野战实力排序，这不等于建立驻军质量达标模型。

阶段03验收：质量算术、伤员/Hero/空名册、低级/高级结构、模板不变、求援及保护规则不变。质量分本身不成为其他准入规则。

---

# 04 封建兵到期预测与返乡

## 04.1 每日滚动七天预测

军事 Model 每天预测未来7天内所有即将结束免薪期的真实封建兵服役批次。

```text
Wp7 = Wp + sum(未来 0 < remainingDays <= 7 的批次到期后新增每日工资)
W7 = sum(受管理部队的预测每日工资)
```

使用实际免薪期限和身份记录，核实 `ServiceDays < FreeWageDays` 的边界；已经到期的工资已计入实际工资，不能重复加。第三天、第七天等所有窗口内到期者都计入。预测的是届时每日工资水平，不是七天累计支出；每个游戏日从实际状态重算，不累计旧预测。

应基于虚拟名册及对应服役身份计算到期工资，正确考虑战争倍率、有效工资模型、免薪计数、Perk 和取整，不临时修改真实服役天数或真实名册。若现有工资模型不能直接支持虚拟工资，抽取无副作用的共用计算入口；最终执行前后以真实工资复核。

例：当前2500，1天后+300、3天后+400、5天后+200、7天后+600、8天后+500，今日预测4000，不计第8天的500。

## 04.2 统一优化触发与容忍

- 不单独设置返乡触发阈值和返乡后阈值。采用阶段02/05的100%触发、90%安全目标。
- 允许到期封建兵继续服役，只要实际和预测工资在统一可承受范围内。无需到期人数比例或服役紧迫度评分。
- 当前或预测超限时，先检查合法工资额度调整；仍无法解决时，优先评估已到期/未来7天到期封建兵返乡。预测超限当天就可以下达返乡任务，不等到实际超限。
- 仅返乡即可解决优化目标时不额外裁员。正常免薪且未来7天不会到期者不作为节省工资的裁减对象；正式解散时按真实身份返乡的既有合法路径例外，不能丢失兵源账本。

## 04.3 执行地点、数量与轮换

- 前往部队**绑定定居点**，不新建独立休整定居点评分。不可用、易主、围攻等情况依赖现有绑定及安全规则处理，不伪造合法基地。
- 保持真实封建兵批次及原始来源账本。绑定点与来源不同的情况必须核实既有返乡 Service 是否支持；不能把其他来源的兵源错误归还给绑定点，也不得绕过真实来源合法性。无法合法执行则暂缓、重新规划并报告。
- 返乡数量由统一优化计划决定，不固定30人/天，不设置旧最低休整部队人数。返乡顺序优先考虑到期及即将到期批次、工资节省、质量损失和原有身份条件。
- 轮换只是先返乡，再在任务结束、招募准入允许时按现有规则征召可用封建兵。不要求数量一致或必须有替换兵员，不另设轮换算法，不绕过真实兵源最小批次和冷却。
- 保留本体任务优先级：战斗、重要军事任务及不安全路线可延后，不强行移动。
- 清理旧 `WarRestPolicyModel` 等以战争倾向、紧迫度、最大每日返乡量、固定战略兵力下限为核心的规则，以及不再使用的配置/诊断；不能误删真实返乡事务及其他用途的战争判断。

重点审计：`WarRestPlanningService`、`AiForcePlanningModel/Behavior`、`PartyForceTaskCoordinator`、`PartyVisitExecutionService`、`PartyExchangeService`、`FiefPartyManager`、`FiefReturnService`、既有持久化任务记录。沿用既有任务系统，不增加第二套休整状态。

阶段04验收：到期边界、每日滚动、不重复加薪、战时倍率、零工资、绑定点不可用、任务去重、合法返乡及冷却、没有额外返乡阈值。

---

# 05 Clan 全局兵员优化

## 05.1 触发和安全目标

严格使用02.2最终阈值。局部工资压力先重新分配；Clan实际或预测总工资超过B时直接统一规划全局优化，覆盖局部优化，不重复裁员。即使 Clan 无全局缺口，局部无法解决的超限仍需优化。

对需要优化的对应层级，分别计算当前与预测削减目标：

```text
safe = 0.90 * applicableLimit
requiredActualSaving   = max(0, actualWage - safe)
requiredForecastSaving = max(0, forecastWage - safe)
```

不因为工资仅在90～100%之间便无条件启动优化；90%只是已经触发优化时的目标。预测触发时也要核对当前与预测两种约束。全局方案还应解决已存在的部队局部超限，不能仅满足 Clan 总量而造成新的局部超限。

例：B=20000，W=21000，W7=23000，目标18000。需要实际节省3000、预测节省5000。仅返乡尚未到期的封建兵若消除2000未来工资，实际3000缺口仍存在。不得把预测节省视为已节省的实际工资。

## 05.2 优化范围及可行操作

建立内存虚拟兵员池，包含受管理野战部队和驻军，按兵种ID、所属部队、真实服役批次/身份、伤病、实际及预测工资、可合法操作类型分组。

| 操作 | 约束/效果 |
|---|---|
| 工资额度重新分配 | 无兵员损失，不降低 Clan 实际工资 |
| 到期/即将到期封建兵返乡 | 降低实际或预测工资，保留封邑兵源，现役质量总值减少 |
| 职业兵/雇佣兵合法调拨 | 不损失 Clan 现役总价值，战时野战转驻军可降低战争倍率造成的工资 |
| 直接裁减 | 永久损失现役兵员，应尽量少 |
| 正式解散野战部队 | 仅为候选操作，先规划兵员安置与资源转移 |

评估顺序：可行的工资重新分配 → 到期封建兵返乡 → 可节省工资的合法调拨 → 必要的部分裁员、解散与安置方案比较 → 复核。各层先虚拟规划，不能边搜索边写名册。前面的操作足以满足目标则不增加后续破坏性操作。

遵守现有军团/战斗/任务安全、绑定及同 Clan 调拨合法性、驻军防御保护和硬编制（含护卫预留）。最低常驻75人是原有调出保护，不新设所有驻军必须维持75人的硬财政底线。不为了节省当前工资裁减仍有超过7天免薪期的封建兵，不损坏真实服役身份。不可行时返回剩余缺口，不强制突破安全规则。

## 05.3 部队保留及解散

正常工资增长优先级与危机保留优先级独立。危机中野战实力排序使用阶段03单兵质量总值 V，不因 Clan 领袖身份享受特殊保护；固定本次优化开始时的排名。优先评估最弱部队的解散方案，再比较保留部队的部分裁员方案，不要求先裁光最弱部队才能裁其他部队。

不设置最低50人、60%编制、3000工资、75分质量等独立解散门槛。不为了减少野战部队数量而解散。真正需要解散时优先保留实力强的部队，前提是合法可行且综合损失较小。实力排序不是平时的综合战斗力或军团准入模型。

战时例：100个T5，基础工资24，野战倍率1.5，野战3600，驻军2400。全部合法转入驻军可节省1200且保留全部现役士兵；和平时则不一定存在这笔节省。用真实工资重算，不直接假定倍率固定。

## 05.4 解散及安置的虚拟合并

- 将待转入士兵与绑定驻军现有士兵虚拟合并，根据阶段05.5选择应保留/裁减兵员。不能先超编转入驻军再清理。
- 保留真实服役封建兵身份：正式解散按合法返乡接口归还，保留职业兵/雇佣兵可合法入驻军，不保留者裁减。Hero、任务及正式部队销毁交给现有合法解散路径。
- 驻军不是默认全部保留，若合并超出硬容量或工资，可在保护条件允许时裁减驻军中较不值得保留的兵员，以容纳选中的野战兵员。
- 解散时粮食进入定居点粮仓，普通及Hero俘虏进入合法俘虏名册，其他物资尽可能保留至对应库存，领主按本体处理。实施前核实粮仓容量、物品折算及本体资源转移接口，不能将俘虏写进粮仓或凭空创造库存；如不存在合法保留路径，明确报告并沿用已有合法处理，不擅自定义兑换价格。
- 现有 `DisbandSettlementService` 仅负责安置，不等于启动解散；核实本体 `DisbandPartyCampaignBehavior` 等真正启动/完成接口，防止直接清空队伍绕过 Hero、俘虏、资源和服役结算。

## 05.5 质量与工资的组合优化算法（已确认）

### 损失函数

Clan 整体质量总值包含全部受管理现役普通士兵，野战转驻军不损失总值；返乡降低现役总值但保留封邑兵源。平均质量项只针对优化后仍保留的野战部队。

```text
L_total = (V_before - V_after) / V_before
Li = max(0, Q_before_i - Q_after_i) / Q_before_i
L_quality = sum(N_before_i * Li for retained field parties)
            / sum(N_before_i for all original field parties)
Loss = L_total + L_quality
```

初始两个损失比例权重相同（lambda=1），不额外设置复杂配置项。空名册、零分母按零损失项保护；已经正式解散的部队不计算平均质量，其实际兵员损失计入总价值，部队消失通过解散方案比较及实力保留排序评估。75分是质量追求，不作为财政优化硬约束。不简单按质量/工资比直接裁减，因为T3性价比高，可能过度损失T5/T6。

### 求解方式

使用分组贪心 + 接近目标时的局部组合搜索，不引入第三方求解库，不逐个士兵全局穷举；结果不保证数学全局最优。

1. 构建虚拟快照和初始实力排序；计算实际/预测目标及合法动作组。
2. 依照05.2操作层次生成候选；评估每个动作的两类工资节省、质量损失、驻军容量、调拨合法性及是否影响正式解散。
3. 在同层合法候选中优先选择单位有效工资节省损失较小的组合；逐步更新虚拟状态，重算受影响部队的平均质量。节省为零且不解除其他约束的操作不因比值异常被选中。
4. 在接近目标时搜索替代组合，避免不必要的超额裁减。对部分裁员和解散安置候选使用同一损失计算与初始实力排名。不得将家族领袖作为额外保护权重。
5. 优先选择能满足当前与预测安全目标且满足所有合法性约束的方案；可行方案内损失尽量小，兼顾最强部队保留及减少永久损失。等价方案可采用确定性顺序及更少超额裁减作为工程决胜条件。
6. 无可行方案时输出合法范围内的最佳方案和剩余缺口，不因为无法达到90%而无限搜索、删除受保护士兵或虚报已解决。

实现时限制局部搜索节点数、候选数和单次工作量，具体上限由性能验证确定（不是新增游戏业务阈值）。只在需要优化时运行组合搜索。按兵种及真实身份分组不意味着忽略伤员/免薪、取整和 Perk 的非线性工资影响；候选节省应尽可能用无副作用的有效工资计算验证，执行后必须真实复核。

### 输出合同（字段名可按项目命名调整）

- ActualWageBefore / ForecastWageBefore，预计 ActualWageAfter / ForecastWageAfter；局部和 Clan 目标。
- FiefReturnActions / TroopTransferActions / TroopDismissActions / PartyDisbandActions。
- WageLimitAllocations、预计质量损失、UnresolvedWageDeficit（实际与预测分别记录）。
- 操作对象、兵种和数量、真实服役批次、目的地、预期工资、执行前提及可验证版本/身份；能区分已提交和未完成动作，防止重复执行。

不把虚拟名册或整个优化搜索状态额外写入存档。复用现有任务记录及必要的事务标识；如现有合同字段不足，采用最小兼容扩展，不能建立重复任务系统。

## 05.6 执行、工资额度及失效处理

1. 计划先完成全局合法性检查。明确不保留的职业兵、雇佣兵等可合法裁减的兵员，在野战和驻军立即裁减，不等抵达定居点；战斗等不安全状态则延期。封建兵按真实批次合法处理，不以直接删名册代替返乡。
2. 重新核算即时工资，释放已经实际节省的闲置额度；返乡、调拨或正式解散需要旅行时，下达前往绑定定居点任务，保留应安置的兵员。
3. 在途仍按实际工资计费，不提前宣告节省，不提前释放尚未转移士兵所需额度，不虚增财政上限或免除工资。若仍超限允许本体逃兵机制正常生效；不添加逃兵 Prefix/Transpiler、宽限期或额外保护模型。
4. 抵达后重新验证名册、身份、目的地容量、财政快照和计划仍然合法；执行返乡及调拨、资源处理，必要时正式解散。已即时裁减的操作不可逆，不能重复执行。
5. 调拨与工资额度同步作为业务事务处理：来源真实工资下降后可将额度补偿给驻军，目的地不得因本次调拨造成不可承受的超限，且不得突破硬上限/Clan可用总额。失败按仓库已有小单位提交、真实部分成功及恢复合同处理；不新增未经确认的回滚、反向补偿或冻结。确保实际名册、身份和额度一致，不能虚报成功。
6. 完成后核对实际与预测工资、总分配、兵员损失；如有剩余缺口输出。新触发评估不重置当日招募消费或重复常规增长。

在途每日复核：战斗损失、原绑定易主/被围、驻军变化、财政改善/恶化等均可令未完成计划失效。财政改善时重新评估未执行动作，不为执行旧方案继续裁员；已提交事务需要完成或按既有恢复路径安全处理。保留已有任务和来源/目的地预留，释放取消任务的预留。

## 05.7 AI 控制及招募

- 有返乡/调拨/解散任务时立即通知现有 AI 任务机制重新考虑行动，复用已有移动评分、小时 Tick、`RethinkAtNextHourlyTick` 等合法入口；保持重要军事任务和战斗优先级，不强制覆盖。
- 优化任务期间停止招募及升级（包括免薪封建兵）。任务完成或合法取消后恢复常态准入，仍受工资和财政门控。
- 每日检查现有任务以避免重复生成同一计划；不新增独立的持久化休整状态，不在优化任务之外限制正常封建兵征召。
- 本体逃兵（工资超限、欠薪、士气、超编等）全部保留。解救俘虏准入改造不属于本次施工；仅在名册实际发生变化后重新评估。

阶段05验收：单纯错配不裁员、仅返乡可解决则不裁职业兵、实际/预测节省分别记录、强部队优先保留不特殊保护家族主部队、战时调拨、和平调拨不虚报工资节省、驻军虚拟合并、立即裁员、在途不提前释放额度、失败与重复事件、无法合法达标的缺口报告。

---

# 06 全流程集成及清理

## 06.1 招募与升级最终准入矩阵

各限制叠加；表中的允许只表示该条不禁止，仍需满足其他原有合法条件。

| 条件 | 付薪招募 | 免薪封建兵 | 升级 |
|---|---|---|---|
| 正常 | 按现有规则 | 按现有规则 | 按现有规则 |
| Clan 实际工资 >80% | 招募预算清零，禁止消耗预算的招募 | 允许 | 按既有升级及工资约束 |
| 部队实际工资 >90% | 禁止 | 禁止 | 禁止 |
| 优化任务执行期间 | 禁止 | 禁止 | 禁止 |
| 达到有效硬编制 | 禁止新增 | 禁止新增 | 不因满编自动禁止 |

所有来源（职业兵、俘虏招募、雇佣兵、封建兵、普通合法调拨等）审计真实准入和事务入口。用于优化及正式解散的安置是专门的合法操作，不能被日常招募禁令误拦截，但必须满足对应容量、工资、身份与任务规则。解救俘虏本体路径不改。升级约束需要核查本体 `Upgrade` 调用点及现有 MOD 路径，不能只拦一个 UI 或一个 Behavior。Clan 清零规则不额外引入未经确认的独立升级预算；如果升级本来消耗该预算，沿用原约束。

## 06.2 事件和幂等

| 事件 | 财政刷新 | 军事评估 |
|---|---|---|
| 每日评估 | 是 | 是（常规增长最多一次） |
| 新游戏/读档 | 是 | 是，读档不重复初始化 |
| 获得/失去封地 | 是 | 是，驻军工资突变 |
| 宣战/议和 | 是 | 是，倍率变化 |
| 创建/解散部队 | 否 | 是，额度预留/释放 |
| 大规模调拨/返乡/裁员 | 否 | 是，实际工资更新 |
| 解救俘虏导致名册突变 | 否 | 是，不改俘虏接收逻辑 |
| 免薪期结束 | 否 | 每日预测与实际变化评估 |

优先复用已有事件与事务完成通知。具体事件名称、重大调拨触发条件、事件时序在本地代码核查后确定；不注册无条件的每兵员变化全局求解。统一服务去重，避免事件递归和重复工资增长；不假定本体每日逃兵发生在 MOD 财政评估之后。

## 06.3 清理旧代码和公共接口

| 旧机制 | 处理 |
|---|---|
| 独立基于财富档位计算野战工资 | 替换为统一分配 |
| 独立驻军目标人数工资算法 | 替换为统一分配 |
| 旧财政档位及招募预算 | 统一职责，保留其他模块使用的接口与预算语义 |
| 战争倾向野战目标、和平固定目标、最低创建50人 | 前置核查，删除残留限制，不修改外交倾向 |
| 常规驻军75%/85%补员上限 | 前置核查，移除残留，保留硬容量及护卫预留 |
| 固定和平人数复员 | 删除/停用，旧任务安全迁移 |
| 战争倾向休整、紧迫度、每日最大返乡人数 | 删除并同步配置/诊断 |
| 驻军旧防御下限、人数求援、75人调出保护 | 保留，检查没有误删 |
| 职业兵/封建兵生产模板、质量以外的原有招募优先级 | 保留 |
| 服役批次、真实来源、冷却、绑定、事务、护卫预留 | 保留 |
| 玩家手动工资、本体逃兵、解救俘虏接收 | 保留 |

全仓搜索所有旧配置消费者与 PaymentLimit 写入者，确认不存在 Native Prefix、Garrison Behavior、旧 Finance Service 同时覆盖新额度。清理无引用 XML 配置、解析属性、日志与中英文文本。不要机械删掉被其他 MOD、存档枚举、恢复中事务或其他业务仍引用的类型。前置计划里仅为旧战时休整临时保留的兼容逻辑在替换完成后再删除。

## 06.4 存档兼容

首次启用执行02.1一次性初始化；后续读档保留已分配额度并重新计算运行时财政快照。迁移不得重置真实服役天数、兵源、预算消费、绑定及任务记录。对旧 `PeaceDemobilize`、`WarRest` 等任务逐项判断是否继续合法、取消或转为现有兼容任务；恢复中事务不能直接删除。避免引入新的保存类型；如确需一次性迁移标记或现有任务合同扩展，说明版本、默认值及向后兼容方式。

## 06.5 日志

正常业务仅打印玩家所在王国及与其敌对王国相关信息，沿用 MOD 现有范围过滤、去重和汉化机制；异常/事务失败按现有错误日志策略记录。保持简洁：

- 记录招募预算门控状态变化、优化触发和方案摘要、真实返乡/调拨/裁员/解散结果、无法解决的剩余缺口、异常。
- 不打印正常每日财政/预测、日常增长及重复拒绝；不要添加游戏日字段、兵源周报、大量逐兵种逐士兵日志。
- 摘要区分实际/预测、计划/执行、部队/Clan，记录上限、触发原因、目标及真实节省；在途预测节省不能伪装为实际结果。
- 新文本通过 `submodule_strings.xml` 和现有 CNs 汉化文件管理，删除已无引用的旧文本，保持公共键兼容。

## 06.6 验收清单

| 测试 | 预期 |
|---|---|
| 净收入为正/负，储备不足/富裕 | 01公式准确，无额外安全公式 |
| 同日刷新、多事件、跨日 | 招募预算消费不重置，常规增长不重复 |
| 工资恰好80%、90%、100% | 严格大于触发；优化目标小于等于90% |
| 0额度且0工资 | 不误触发裁员；有空间时可合法启动增长 |
| 部队工资超过90% | 停止招募升级，仍尝试增长额度 |
| Clan工资超过80%、不超过100% | 清空招募预算，不仅因此全局优化；免薪兵按其他准入判断 |
| 仅预测工资超过上限 | 提前规划优化，不提前虚报实际节省 |
| Clan工资超过100% | 全局优化覆盖局部优化，目标90% |
| 局部超限，Clan仍有空间 | 优先合法重分配，不直接裁员 |
| 满编且质量低于75 | 不主动替换，不因质量增长工资 |
| 野战质量超过75但未满编 | 有预算时仍可继续补员 |
| 新建部队仅少量合法兵源 | 不恢复旧50人要求；须3000额度预留 |
| 多个创建候选 | 预留不超卖、失败释放，不裁现役兵腾额度 |
| 封建兵1/3/7/8天后到期 | 1/3/7计入，8不计入；已到期不重复 |
| 仅超期封建兵返乡足够 | 不额外裁员职业兵/雇佣兵 |
| 主部队刚重建且较弱 | 无特殊保留保护，实力强部队优先 |
| 调拨或解散，目标驻军空间不足 | 先虚拟合并，合法裁减/保留，实际不超编 |
| 调拨失败/目标易主/被围 | 合法取消或重算，额度和名册不双重提交 |
| 优化在途 | 禁招募升级、按真实工资计费，本体逃兵不改 |
| 财政恢复 | 重评估未执行动作，不重复已完成裁员 |
| 新获封地/解救俘虏 | 财政/军事按事件矩阵评估；不修改俘虏接收 |
| 解散资源 | 真实封建兵返乡、合法驻军安置、俘虏/粮食/物资合法转移 |
| 驻军求援及护卫回营 | 旧人数求援、保护、有效硬容量正常 |
| 玩家及其他 MOD | 玩家手动控制、本体逃兵、兼容 API 不受破坏 |
| 老存档、新存档 | 初始化一次、任务兼容、无兵源丢失 |
| 优化无法达到目标 | 输出合法最佳方案和剩余缺口，无无限搜索 |

## 06.7 交付和实施方式

按 00→01→02→03→04→05→06 顺序施工，每一阶段先读取本方案及前置代码，编译、运行相应测试，再进入下一阶段。用户可以要求一次执行全部阶段，无须反复确认已定业务规则；实际阻塞依仓库规则报告。若阶段间存在依赖，保留明确的临时兼容桥或尚未启用的入口，不允许半实现新旧模型共同写工资上限。阶段05与06集成后做完整存档及实机测试。

施工报告至少包括修改文件、公式及阈值验证、旧入口移除情况、公共接口兼容、存档迁移、事务失败路径、编译/测试结果和实机待验证事项。不能把静态检查当作实际游戏验证。

部署（用户自行执行或明确授权时执行）：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File D:\workspace\bannerlord\tools\Deploy-Mods.ps1 -Modules ModifiedArmy
```

由用户决定提交和推送，实际变更后提供精确 `git add` 文件列表与阶段对应的 `fix(modifiedarmy): ...` 提交命令。不要提交未涉及的用户修改。

---

# 附录 A：最终参数速查

| 参数 | 最终值 |
|---|---|
| 财政最低储备 | 30000 |
| 财富储备比例 | 40% |
| 支出储备天数 | 14 |
| 可用储备折算期 | 30天 |
| 正/负净收入系数 | 0.7 / 1.5 |
| 部队硬工资上限 | 野战6000 / 驻军4000 |
| 新野战部队额度 | 3000 |
| 初始化与闲置回收参考 | 实际工资 * 1.1（回收不主动增加） |
| 日常额度增长 | 当前额度 * 1.1，每日最多一次 |
| 零额度启动 | 300 |
| 部队增长触发 | 实际工资 >80% |
| 部队停止招募升级 | 实际工资 >90% |
| 部队优化触发 | 实际或预测工资 >100%，重新分配仍不足 |
| Clan招募预算清零 | 实际总工资 >80% |
| Clan全局优化触发 | 实际或预测总工资 >100% |
| 两级优化安全目标 | <=90% |
| 封建兵预测 | 每日滚动未来7天内所有到期批次 |
| T1～T6质量分 | 10、20、40、65、85、100 |
| 野战质量追求 | 尽量超过75，不设硬门槛 |
| 优化损失权重 | 总质量损失 + 平均质量下降损失，lambda=1 |
| 旧驻军人数求援及调出75人保护 | 保持现有实现 |

# 附录 B：工程审计事项（不新增业务规则）

以下不属于新的数值设计，施工时应先核实并报告实际结果：

- 本地最新分支的先行任务实际完成度，旧模型及各入口真实调用关系。
- T0及非标准Tier是否进入管理名册，工资取整及虚拟工资对真实服役身份的支持。
- 已有合法返乡是否允许在绑定点归还不同来源的兵源；本体正式解散启动和资源/粮仓接口。
- 本体升级、名册变化和财政事件时序；同日预算门控及增长去重的存档兼容。
- 局部/全局优化在容量、安全限制及财政缺口无法同时满足时的最佳可行方案，不能假称所有约束必然有解。
- 局部组合搜索性能、确定性及回归测试。初始方案不承诺数学全局最优。

上述事项只需工程核实；遇到需要改变已确认业务规则的情况，报告差异和原因，不擅自增加阈值、模型、配置或功能。

---

# 施工细则（V2）：以实际代码为基线的逐文件改造说明

本部分是实施合同，不是另一套业务设计。前文给出业务公式和规则，本部分给出代码所有权、替换顺序、接口和验收方法。若前文的概括与本部分的工程细节存在差异，以最终业务规则及本部分的明确约束为准。下文路径除 `code/`、`ModifiedPolitics/` 和根目录文件外，均相对于 `ModifiedArmy/ModifiedArmy/`。代码块是待实现的伪代码/合同，不是已经存在的 API；不得直接粘贴后声称完成。

## A. 基线审计与前置任务验收（阶段00）

### A.1 已读取的远端版本

- 仓库 `GuihuaZhou/bannerlord`，远端最近提交 `e37f276c13b2e32a07d2568eac2ba4727abcd86e`，提交标题 `fix(ModifiedArmy): remove fixed recruitment targets and party creation minimum`。[提交](https://github.com/GuihuaZhou/bannerlord/commit/e37f276c13b2e32a07d2568eac2ba4727abcd86e)
- 本次读取该 SHA 的核心财政、工资、招募、创建、休整、任务、正式解散、粮仓及原版代码；不是对用户 Windows 未提交工作区的检查。施工者先执行 `git rev-parse --show-toplevel`、`git branch --show-current`、`git rev-parse HEAD`、`git status --short`，如与该 SHA 不同，针对下表重新定位并保留已有修改。不能把历史计划当实现。
- 已读取根 `AGENTS.md`、`ModifiedArmy/CODE_ORGANIZATION_RULES.md`。施工时按实际适用的 AGENTS 约束执行：资源唯一所有者、Model 只算、Service 执行、小单位提交、如实报告部分成功、不要默认新增回滚/反向补偿/冻结。保留已存在的合法事务恢复路径，不得擅自新增通用补偿框架。若新增跨资源原子性无法通过现有合同实现，报告触发条件和数据风险；不得用未经确认的补偿掩盖失败。
- 不改变历史 SaveId 8/9、已有 SyncData 键、注册 ID、启动新游戏奖励、退休的旧增援加载行为。先读实际项目文件、已有验证脚本及其参数。禁止未经授权的提交、推送、部署、修改反编译源码。

### A.2 前置任务已实施部分：不得重复改造

| 当前路径/符号 | SHA 上已见事实 | 本轮要求 |
|---|---|---|
| `ForceManagement/Models/ForceManagementModels.cs` `PartyForceTargetModel.EvaluateCore` | `TargetCount=limit`、`GapCount=max(0,limit-current)`；旧目标只保存在 `WarRestSafeFloor` | 保留硬容量补员，阶段04替换休整后再删除旧目标计算和仅其使用的字段 |
| `ForceManagement/Contracts/ForceManagementTypes.cs` | 新增 `WarRestSafeFloor` 兼容字段 | 不把它用作新财政裁员下限 |
| `ForceManagement/Models/WarRestPolicyModel.cs` | 仍读取 `WarRestSafeFloor` | 替换审批后删除该依赖 |
| `PartyManagement/Services/PartyCreationCoordinator.cs` 27–180 | 已无50人门槛；合法生成和绑定成功后即使实际少招也保留队伍 | 只加3000工资额度预留，保持原本实际兵源/基地选择与事务边界 |
| `ForceManagement/Contracts/InitialMobilizationContracts.cs` | `Approved` 只检查 `RejectReason`，已删除 `MinimumPartyMembers/RequiredNewTroops` | 不恢复最低人数；不把3000解释成最低实际工资 |
| `Garrison/Models/GarrisonRecruitmentCapacity.cs` | `GetUpperTarget(settlement, hardLimit)=>max(0,hardLimit)`；旧75/85%上限常量已删除 | 保持上限为硬容量；`GetLowerTarget`、75人保护、护卫预留及求援不改 |
| `Garrison/Models/GarrisonTransferPolicyModel.cs`、`ForceManagement/Services/ForceManagementFacade.cs` | `GetAllowedDonationCount` 和 `GetSafeFieldSurplus` 已使用 `GetOperationalSurplus`，不再依赖固定战略目标 | 普通交换逻辑不改成强制满编后才能捐兵；优化安置用明确目的而非复用普通捐兵限制 |
| `ForceManagement/Models/PeaceDemobilizationModel.cs`、`Behaviors/DemobilizationBehavior.cs` | `Evaluate` 固定拒绝、`IsEnabled()=>false` | 不重新启用；处理旧任务/恢复事务后清理可安全删除的旧分支，保存兼容外观如需要 |
| `common/MilitaryConfig.cs`、`ModuleData/militaryConfig.xml` | 驻军上限比例已删；仍保留旧 `PeaceTargetRatio` 等和 WarRest 配置；自动和平复员已设 false | 只在消费者已迁移后删死配置，禁止删除驻军下限与真实战争判断 |

### A.3 运行时所有权和建议文件布局

继续遵循已有按领域分目录，不新增独立顶层 `Economy` 或第二套 ForceManagement。以下为建议的新类型/路径；名称可按现有风格调整，但职责和唯一写入者不可改变。

| 文件（新建或修改） | 实际责任 | 写入 |
|---|---|---|
| `PartyManagement/Finance/Models/ClanFiscalModel.cs`（新增） | 从只读输入计算 B、储备、原购买/承诺预算；可抽出纯函数供测试 | 无 |
| `PartyManagement/Finance/Contracts/ClanFiscalSnapshot.cs`（新增） | 一次有效财政评估的不可变数据与版本 | 无 |
| `PartyManagement/Finance/Models/ClanMilitaryManagementModel.cs`（新增） | 额度分配、局部/全局触发、预测、委托优化子计算 | 无 |
| `PartyManagement/Finance/Contracts/ClanMilitaryManagementContracts.cs`（新增） | 部队输入、实际/预测工资、分配、预留、优化输入输出 | 无 |
| `PartyManagement/Finance/Services/ClanFinancialEvaluationService.cs`（扩展） | 财政→军事→执行协调、会话级缓存/日内去重 | 仅协调，不复制公式 |
| `PartyManagement/Finance/Services/MilitaryWageAllocationService.cs`（新增或复用现有服务） | 唯一 AI 工资额度写入者；实际/计划分离、创建额度预留 | `PaymentLimit`/驻军工资上限 |
| 现有 `Recruitment/Finance/ClanRecruitmentBudgetManager.cs` | 唯一当日招募消费台账；计算职责迁入财政Model | 原预算扣减、门控、已消费 |
| `PartyManagement/Finance/Behaviors/ClanMilitaryManagementBehavior.cs`（如现有 Behavior 无法承担） | 会话生命周期、已证实事件适配、最小初始化/日标记 | 仅已有或最小必要存档字段 |
| `ForceManagement/Models/FieldTroopQualityModel.cs`（新增） | Tier质量值、总值、平均值、缺员统计 | 无 |
| `ForceManagement/Models/MilitaryPersonnelOptimizationModel.cs`（新增） | 受约束分组搜索，纯虚拟计划 | 无 |
| `ForceManagement/Services/MilitaryPersonnelOptimizationService.cs`（新增或扩展现有执行层） | 校验、即时裁员、登记任务、已提交结果和重新评估 | 通过既有资源所有者执行 |
| 现有 `AiForcePlanningBehavior` / `PartyForceTaskCoordinator` / `PartyVisitExecutionService` | 唯一 AI 任务生命周期、移动候选、抵达执行 | 已有任务记录 |
| 现有 `FiefPartyManager`、`FiefReturnService`、`PartyExchangeService`、`TroopTransferService`、`DisbandSettlementService` | 真实服役、返乡、调拨、解散安置 | 各自现有资源 |

不要为一条公式新增独立核心 Model；质量与搜索是军事 Model 的内部计算组件，不另设业务入口或缓存。依赖方向：Finance 读取 Recruitment/Fief 真实快照；ForceManagement 读取已计算的财政快照和额度，不在搜索内调用财政重算；执行 Service 返回实际结果给协调器；Harmony 只转发。禁止 `GetSnapshot -> MilitaryEvaluate -> GetSnapshot` 递归。

### A.4 管理范围需要明确分开（不能仅复用一个 predicate）

实际 `ForceManagement/Services/ManagedPartyPolicy.cs`：`IsModManagedAiParty` 排除玩家、非领主、已解散、minor、未激活；`IsModManagedAiLeader` 额外排除 rebel/eliminated；`IsEnabled()` 读取 `EnableUnifiedAiForcePlanning`。原工资 Patch 的覆盖范围比此策略宽，驻军旧 Behavior 也有自己的王国/叛军条件。因此施工时区分 `IsManagedForWage`、`CanPlanFieldTask`、`CanCreateManagedLordParty`：前者统一财政与额度统计，后两者保留现有创建/路由政策，不用“能执行任务”作为“是否需付工资”的依据。已经开始解散但仍有实际工资的队伍必须计入 W，不能因为 `IsDisbanding` 就虚报节省；禁止给其常规增长和新招募。特殊势力如果没有安全的现有安置路径，保持其现行工资管理/合法性并记录不纳入理由，不扩大创建范围。玩家 Clan 保留当前行为，包括玩家驻军独立消费。对禁用开关、非管理范围、无效 Clan 明确原有回退路径，不用默认0预算接管。

## B. 阶段01：财政模型、当日预算台账及唯一评估入口

### B.1 当前代码证据

| 文件 | 现状/定位 | 必须改造 |
|---|---|---|
| `PartyManagement/Finance/Models/ClanFiscalStateModel.cs` 21–45 | `TryGetState` 用领袖金币30k/90k划分 Critical/Tight/Normal | 保留旧 API 语义供税收使用；不作为兵员优化触发。统一到财政域，不能把档位替换成 B 使用率后破坏消费者 |
| `Recruitment/Finance/ClanRecruitmentBudgetManager.cs` 14–217 | `Snapshots` 静态字典；`BeginCampaignDay` 41–45 无条件 Clear；`GetSnapshot` 68–133 内部调用本体财政；`CommitRecruitment` 140–179 扣双预算，Fief 及玩家驻军例外；`RestoreRemainingBudget` 186–198 有现有事务补偿 | 抽出公式、保留消费台账、增加实际工资门控、修复同日重置及读写互相触发风险 |
| `PartyManagement/Finance/Services/ClanFinancialEvaluationService.cs` 15–27 | 遍历 WarPartyComponents，调用旧 calculator 并写额度 | 扩展为全 Clan 协调入口，阶段01只影子计算；阶段02切换写入 |
| `PartyManagement/Finance/Patches/ClanFinancialEvaluationPatch.cs` 12–27 | Prefix `MakeClanFinancialEvaluation` 走现有服务 | 保留薄适配，管理对象按新入口，不管理对象保留原来的合理路径 |
| `code/ClanVariablesCampaignBehavior.cs` 365–497 | `DailyTickClan` 先调用 `MakeClanFinancialEvaluation`，再真正扣/发金币，末尾更新驻军工资及自动招募 | 不 Patch 整个 DailyTickClan 跳过原生发钱、治理或招募开关；按一个明确时点采集快照 |
| `ForceManagement/Services/ForceManagementFacade.cs` | `Current` 切换 Campaign 时重置 `ClanRecruitmentBudgetManager` | 统一真实 Campaign 边界；防止第一次懒初始化在评估之后清掉已消费额度 |
| ModifiedPolitics 相关消费者 | `SettlementEconomyClanFinanceModel`、`SettlementTaxPolicyBehavior`、`KingdomClanFinanceUI` 为已知依赖（旧快照读取，施工前按 HEAD 再查） | 保留接口、调用有效模型，不反向新增 ModifiedArmy→ModifiedPolitics 引用 |

### B.2 数据合同和计算精度

建议 `ClanFiscalSnapshot` 字段：`ClanId, Day, Revision, IsValid, Gold, NetDailyIncome, DailyExpenses, ActualMilitaryWageAtEvaluation, Reserve, AvailableReserveDaily, NetIncomeAdjustment, MilitaryWageBudget, RecruitmentTotalPurchase, RecruitmentTotalCommitment, ReasonCode`。实际 W 可由后续军事快照变化而更新，但冻结的 B 不得在普通招募/裁员/调拨后自动重算；否则裁员使 W 下降，同时 B 下降，循环自我收缩。

```text
TryEvaluate(clan, actualWage, out fiscal):
    if invalid clan/model OR non-finite inputs: return invalid
    G = clan.Gold
    N = activeFinance.CalculateClanGoldChange(clan,false,false,true).ResultNumber
    E = abs(activeFinance.CalculateClanExpenses(clan,false,false,true).ResultNumber)
    W = sum(unique owned actual military parties.TotalWage)
    R = max(30000,0.4*G,14*E)
    Braw = max(0,W + max(0,G-R)/30 + (N>=0?0.7*N:1.5*N))
    B = floor(Braw)   // 建议整数分配上限，保证 sum<=原公式；不改变原浮点快照
    F = N>=0 ? N*0.1*7 : N*1.5*30
    C = 0.1*max(0,G+F-R); P=min(C,max(0,G-R))
    return valid snapshot(Braw,B,C,P,...)
```

不可使用 `CalculateClanGoldChange(clan,false,true,false)`（本体实际结算路径）。保留 `N` 为净变化而非税收/利润中剔除工资后的值；不另加 W。所有临界比较优先用整数乘法或明确的小数精度：`100L*w > 80L*limit` 等，避免浮点边界触发差异。工资按实际本体 TotalWage 的整数语义，B 原始值可保留供诊断；实际分配 floor，安全工资目标 floor(0.9*L/B)。`NaN/Infinity` 不可按0处理，明确无效并停破坏性行为。

### B.3 招募消费账本重构

现有 `GetSnapshot` 既计算又缓存，不能在财政刷新时简单 Clear。改成单一当日记录，逻辑区分原始总额、实际已消费、当前有效余额：

```text
DayLedger { Day, ClanId, TotalPurchase, TotalCommitment,
            ConsumedPurchase, ConsumedCommitment, ClosedByWageGate }
RawRemaining = max(0, Total - Consumed)
EffectiveRemaining = ClosedByWageGate ? 0 : RawRemaining
```

- 消费以**真实成功数量**入账；`CommitRecruitment` 继续保留 purchase + 30*新增日工资，Fief 特殊豁免和玩家驻军的 `AutoRecruitmentExpenses`，不双扣金币。现有 `RestoreRemainingBudget` 若用于已有失败事务，要确保还原的是该笔原始账本而不是门控后的0；检查调用方是否把可变 snapshot 当事务对象。禁止拿一个新建 snapshot 恢复另一个版本的余额。只保留已有事务补偿语义，不新建全局 rollback。
- 同日财政重算允许新的总额 C/P，但 `Consumed*` 不减少；`newRemaining=max(0,newTotal-consumed)`，不可用 `oldTotal-oldEffectiveRemaining` 反推消费（门控为0会误判用光）。若总额降到消费之下，保留真实消费以便当日恢复额度时不重新发钱。
- `BeginCampaignDay()` 改为按实际 Campaign 日幂等；和 `ResetCacheWhenDayChanges` 合并唯一跨日路径，禁止同日提前访问后被日事件再次清空。会话切换清缓存应发生在第一次读取之前。已有瞬时缓存不凭空承诺跨读档仍精确保持消费；若需同日保存/读档防刷预算，最小可序列化消费记录由现有 Behavior 持有（不要持久化模型快照）。对旧档无消费数据的情况明确迁移行为，不编造历史消费；需核实保存格式及授权范围。
- 门控：用最新实际 W 与本次冻结 B 比较；`W>0.8B` 时所有消耗预算的 AI 入口读0。恢复 `W<=0.8B` 时只开放未消费余额，不重置。若已实现的调用者直接读/写 `RemainingPurchaseBudget`，保留可读 API，收敛写入到 Manager；检查跨模块 UI 是否只读。
- `RecruitmentBudget.Create`、候选预演、诊断查询不消耗、不触发优化，不导致财政刷新。预演使用 detached snapshot。对 `RecruitmentSource.Transfer` 现有零购买且不受维护额度的行为，不误计为新招募；详见阶段06准入。

### B.4 统一协调调用及事件边界

建议服务入口（名称可改）：`EvaluateClan(clan, EvaluationReason, bool refreshFiscal, bool allowDailyGrowth)`、`TryGetValidFiscalSnapshot(clan, out snapshot)`、`RequestMilitaryReevaluation(clan, reason)`。运行时持有 per-clan `InProgress, PendingReasons, LastGrowthDay, FiscalRevision`，由 Campaign-scoped owner 管理。禁止静态跨档残留；只在既有生命周期边界 reset。`EvaluateClan` 采用单次更新：先采集财政或复用有效快照，再采集最新军事输入，算额度和计划，写入已批准额度，执行即时操作/登记任务，最后重新读实际工资更新门控。执行发出的回调若再次 Request，只合并 dirty reasons，退出后做一次非增长核算，不递归调用。若仍有异步游戏任务未完成，保留任务并在下次事件/每日再验证，不循环到“全部成功”为止。

现有本体每天 `MakeClanFinancialEvaluation` 在金币结算前，驻军 `UpdateClanSettlementsPaymentLimit` 在后；选用前者作为日主入口以维持现有财政时点，后者对已接管 AI 仅做适配/跳过旧写入（如前者不被特定势力调用，复用同一服务的补充入口，不重复增长）。新获得/失去封地要保证在本体重置 `GarrisonWagePaymentLimit` 后评估；检查 `OnSettlementOwnerChanged` 本体写入顺序，使用确定的 Postfix 或真实完成事件，不能只订阅一个未知先后顺序的 listener。旧/新 owner Clan 均标记；围城驻军尚未稳定时只安排下一次安全评估。不要跳过 `DailyTickClan` 的发钱、影响力、治理、自动招募逻辑。

### B.5 本阶段测试（可用纯函数单测，不依赖游戏）

| ID | 输入 | 期望 |
|---|---|---|
| F01 | G=100000,E=6000,N=-200,W=4000 | R=84000,S=533.333...,Braw=4233.333...,可分配4233 |
| F02 | G=30000,E=1000,N=-1000,W=500 | R=30000,B=0，快照仍有效；不把有效0当无效 |
| F03 | G=100000,E=1000,N=1000,W=4000 | R=40000,S=2000,B=6700；C=P=6070 |
| F04 | G=100000,E=6000,N=-200,W=4000 | 旧招募 F=-9000,C=P=700；与B相互独立 |
| F05 | 同日总额1000、消费300、门控关/开、刷新总额900 | 余额700→0→700→600；不得变成900 |
| F06 | total 降至200、已消费300，再升900 | 0→600；不能把已消费截成200 |
| F07 | 同一日 BeginCampaignDay 两次 | 第二次不重置；跨日一次清账 |
| F08 | 财政调用异常或非有限数 | invalid，不下调额度、不裁员、不使用假0 |
| F09 | 同一驻军同时由 Fiefs/WarPartyComponents 枚举 | 仅算一次；在途解散未清空仍算实际工资 |
| F10 | ModifiedPolitics 有活动财政 Model | 调用该实例，旧档位 API/预算 UI 保持合同 |

阶段01先做影子计算、纯逻辑测试和兼容 API，旧工资写入不变；阶段02原子切换。不要发布“新财务上限已生效”但仍旧写额度的混合版本。

## C. 阶段02：唯一工资额度写入、创建预留、招募及升级准入

### C.1 需要替换的真实写入点

| 文件 | 现状 | 改造 |
|---|---|---|
| `PartyManagement/Finance/Models/MobilePartyWageLimitCalculator.cs` 22–99 | 财富分档、领袖1.5、T5工资比例、战争倍率给单支额度 | 停止作为 AI 单部队额度计算来源；迁移所有消费者后删除/保留兼容读值，非管理对象不得误丢既有路径 |
| `Garrison/Models/GarrisonWageLimitModel.cs` 34–151 | 目标驻军人数、预估平均工资、经济系数、边境加成 | 不再写新系统额度；`ExpectedAverageTroopWageFloor` 等若其他场景仍引用，按实际引用保留纯辅助逻辑 |
| `Garrison/Behaviors/GarrisonWageLimitBehavior.cs` 17–115 | load/new/daily三处独立写 `SetGarrisonWagePaymentLimit` | 改为协调入口的生命周期适配或移除注册，禁止独立日写入 |
| `Garrison/Patches/GarrisonWageLimitPatch.cs` 22–98 | Prefix 拦截本体 `UpdateClanSettlementsPaymentLimit` 并自己逐城写；玩家保留本体 | AI管理对象调用同一评估结果/阻止旧写；玩家/非管理范围走原约定 |
| `code/GarrisonPartyComponent.cs` | `SetWagePaymentLimit` 转发给 Settlement | 驻军只写一次，不同时写两个字段 |
| `code/LordPartyComponent.cs`、`MobileParty.cs` | 领主工资存于 `_wagePaymentLimit`，`MobileParty.SetWagePaymentLimit` 转发 | 保留本体存储，不增加重复上限存档 |
| `code/ClanVariablesCampaignBehavior.cs` | 所有权变更会重置驻军额度为本体最大值 | 对获地/失地在重置后重新评估；不篡改所有权行为 |
| `Main.cs` | 当前注册 `GarrisonWageLimitBehavior`，`DebugDefaultPartyDesertionModel` 已注释 | 注册唯一适配 Behavior，保留其他初始化、逃兵、奖励、补给路径 |

全仓 `rg -n 'SetWagePaymentLimit|SetGarrisonWagePaymentLimit|MobilePartyWageLimitCalculator|GarrisonWageLimitModel' ModifiedArmy ModifiedPolitics code`；记录每个实际写入位置、适用范围、是否已切换。不是只把 calculator 返回值换公式。

### C.2 输入合同与分配算法

每个 `PartyWageInput`：`PartyId, ClanId, IsGarrison, IsLeaderParty, IsBorder, IsActive, IsDisbanding, CurrentActualWage, ForecastWage7, ExistingLimit, HardWageLimit, EffectiveMemberCount, HardPartySize, HasPendingOptimization, LastGrowthDay, InitializationRequired`。驻军容量来自 `GarrisonRecruitmentCapacity` 的有效统计，包含在外护卫；野战来自真实 `Party.NumberOfAllMembers/PartySizeLimit`。边境权重使用 `GarrisonTransferPolicyModel.IsEnemyBorderFortification`（真实敌方邻居），不保留旧工资算法另一套边境判定。初始化来源标记与现有存档 `PaymentLimit` 兼容，必须区别已有队伍、创建新队伍、新获驻军。

推荐整数实现（工程取整选择，不是新游戏参数）：`ceil(1.1*L)` 可写 `(11L+9)/10`；`safe=floor(0.9*L)`；`min(L,ceil(1.1*W))`。普通增长比较 `5*W>4*L`，90门控 `10*W>9*L`，均 long 乘法防溢出。`L=0,W=0` 不超限，有缺额时单独允许300启动。常规增长目标以原 L 为基准，即使当日发生多次事件也只能获得一次增长（部分批准即本日已增长）。硬上限6000/4000。

```text
PlanAllocation(inputs, fiscal, pendingCreationReservations):
    if !fiscal.valid: no-op, report invalid
    B = fiscal.integerBudget; reserved = sum(valid creation tokens not represented by live party)
    L = clamp(existing or first-init desired, 0, partyHardWage)
    // 满编回收：不得主动提高额度，保留合法真实工资需要
    for full party: L[p] = min(L[p],ceil(1.1*actual[p]))
    // 收缩优先级，只处理真实闲置额度
    if sum(L)+reserved > B:
       reclaim full/ready idle, then ordinary field idle, then leader+garrison idle;
       release other remaining idle down to actual where possible
    // 局部错配：先尝试用未分配/闲置额度覆盖实际/预测超限
    allocate feasible rebalancing for over-limit parties; never reduce another party below actual to create new one
    // 常规增长：仅未满编，W>0.8L 或 L=W=0 startup；一天一次
    group1 = leader and garrisons; group2 = ordinary field
    for group in priority order:
       distribute residual budget up to min(hard-L,ceil(1.1*L)-L) or startup amount
       intra group weight main=1.5,border=1.5,interior=1,ordinary=1
    if actual/forecast exceeds B: mark global optimization
    else if individual still exceeds L: mark local optimization
    return planned allocations + unresolved deficits + growth markers
```

组内建议 capped weighted water-fill：只对仍有正需求的对象按权重分配剩余池，floor 份额并截断到需求，剩余整数按小数余量、稳定 StringId 分配；满额对象移出再分配。不能为增长强行把所有 B 发完；无需求时允许剩余。局部重新分配不同于常规增长，不以事件重复增长；其最大目的是覆盖当前/七天预测工资，可在触发前合法解决压力，不以安全90%作为无条件提前扩额目标。对于已经触发且仅靠额度调整可解决的局部超限，优先可行额度覆盖，随后核实是否仍需进入实际兵员优化。

若 `sum(actual)>B`，或者某部队实际工资>硬上限，不能同时满足所有真实工资和分配上限；不要把降低 PaymentLimit 当作降低实际军费，不虚报解决。可行的即时裁员完成后再提交重新分配；在途保留真实需要、记录临时不可行缺口，既不虚增 B，也不以强制全局低额度制造非计划逃兵。若需要实际写入临时额度，遵守硬上限并明确该次 `sum(L)>B` 是旧/不可行额度尚未解决而非新增分配权利；不可对新招募/创建开放额度。无有效财政快照时不以0写全 Clan。

### C.3 创建工资额度预留：嵌入真实调用链

当前 `Recruitment/Patches/HeroSpawnSettlementPatch.cs` 调 `PartyCreationCoordinator.TryCreateManagedLordParty`。当前 Coordinator 27–98 枚举/预留基地并 `RunSingleDryRun`；109–110 `MobilePartyHelper.SpawnLordParty`；119 `TryCommitCreation`；129 `EnterSettlementAction.ApplyForParty`；133 `InitialPartyMobilizationCommitter.Commit`；finally 168–179 释放未提交基地。`PlannedLordPartySubjectFactory.Create` 63 仍调用旧 calculator，预演与真实创建工资可能不一致。

施工步骤：

1. `TryCreateManagedLordParty` 在任何真实生成、基地预演资源消耗前调用统一工资额度审批。建立 per-clan attempt token（复用 `attemptId`）与3000预留，**同一个创建尝试仅预留一次**，不能按候选基地重复预留。没有足够未分配额度时，只允许从可回收闲置额度中预留；预留应考虑其他已存在预留，不通过裁员或提高B完成。候选搜索失败立即释放；纯 DryRun 不动任何真实账本。
2. `PlannedLordPartySubjectFactory` 接收预留批准的3000，传到 `RecruitmentSubject.PaymentLimit`；`InitialPartyMobilizationPlanner` 的预览、诊断字段、真实提交使用同一个额度，不再另算财富分档。已取消 `RequiredNewTroops`，批准不得恢复旧人数条件。
3. 在合法 `SpawnLordParty` 后、任何 EnterSettlement/初始招募之前，把预留转换为真实部队 `PaymentLimit=3000`，由唯一额度 Service 写入；同步把 token 从“未生成预留”移入“已有真实队伍”，不能重复计算。处理 spawn 触发的创建事件时先识别已有 attempt，避免常规初始化覆盖为 1.1*W。
4. 提交绑定/预览到真实的安全检查仍存在。若 spawn/绑定失败，沿用 Coordinator 现有 cleanup 和 finally；工资 token 只释放未实际转换或确实已销毁的部分。实际招募已开始、队伍合法保留的现有分支（catch `retain`）必须保留其已分配额度，不在 finally 无条件释放。禁止对保留队伍再补发3000。
5. 对同时多次创建的情形使用同一个 Clan 预留台账（按 Campaign-scoped 现有创建所有者或统一额度 Service 管理），`sum(L)+pendingReservations<=B`，审批/执行时校验版本及真实资源。拒绝理由区分 `InsufficientClanWageAllocation` / 旧 `NoApprovedCreationBase`，日志不逐基地刷屏。

### C.4 招募预算现状与改造（不能只改阈值常量）

已核实 `Recruitment/Models/RecruitmentBudget.cs` 36–128：`CurrentLongTermWage=GetLongTermDailyWage`，`UsableWageLimit=PaymentLimit*0.90`；planned subject 版本也如此。`DefaultAIRecruitmentModel.EvaluateRecruitmentCore` 123–269：容量审批，`EstimateUnitDailyWage`，Fief 跳过三种财政限制，Transfer 跳过购买/维护但仍有工资限制。`PartyManagement/Finance/Models/AiRecruitmentFinancialModel.cs` 21–45 还计算 `operatingFunds/AiNeedEconomicWeeks` 与 PaymentLimit 的 min，并用完全免薪结束后的工资。此辅助用于候选评分，必须与新门控一致，否则实际有工资空间却无法生成补员任务。

- 针对新接管 AI，日常 80/90 阈值按**当前实际工资**，不是 `GetTotalWageWithoutFiefExemption` 的所有未来到期工资。将实际当前工资与长期估算字段分离：现有长远工资接口可保留给诊断/其他仍需的消费估算，但不得继续作为新 AI 日常工资额度/缺员准入的替代上限。统一 `RecruitmentSimulationState` 的已投影付薪工资，Fief 新征召当前免薪计0，实际批准时仍核对现有真实服役机制。已到期现役 Fief 的工资已在实际 W 中。
- 保留购买价、30天新付薪维护承诺、真实现金与兵源最小批次；不要直接以 clan.gold 或 `GetOperatingFunds/旧AiNeedEconomicWeeks` 的另一套额度替代已统一的 B。检查 `GetAvailableAdditionalDailyWage/GetAffordableTroopCount` 的每个消费者：用于新 AI 补员候选的可用工资改成 `max(0,0.9L-currentProjectedActualWage)` + 已有预算门控；对玩家/未接管场景保持旧语义。若旧经济周数仍被其他业务使用，不删配置。
- 在 `EvaluateRecruitmentCore` 中，Fief 财务豁免之前执行统一部队级门控：当前实际工资严格>90%或优化任务在途则禁止所有普通补员（包括免薪）。Clan>80%时禁止消耗招募预算的操作但允许 Fief；Transfer 按其既有零购买/维护语义，不一律误判成新付薪购买，同时必须满足目标工资、Clan实际工资变动/配额和真实来源保护。正常招募模拟不得让一次实际新增付薪兵跨过90%；优化安置专用 purpose 不走普通招募门控而走阶段05专用审批，绝不是放行任意 Transfer。
- `DefaultAIRecruitmentModel.GetPriority` 保持现有兵种/来源优先级，不添加质量75、文化配额、兵种偏差。职业兵、俘虏招募（不是解救俘虏）、雇佣兵、封建兵和常规驻军调拨所有提交入口实际执行前再次检查统一准入；同一日不同驻军共享余额。`Recruitment/Behaviors/ClanGarrisonRecruitmentCoordinator.cs` 是实际 DailyTickClan 招募入口之一；不能只在 UI 显示预算0。
- 升级：已读取 `code/DefaultPartyTroopUpgradeModel.cs`，`CanPartyUpgradeTroopToTarget(PartyBase,CharacterObject,CharacterObject)` 只检查兵种、Perk、物品等，不含数量。可以作为最小单次准入适配的候选，但**不足以控制批量升级**。施工者需从真实 DLL 补反编译 AI 升级执行者及每次 roster/XP/金币变更，确认是否调用此方法、数量参数和分支，然后在真实批准数量/提交前统一校验。当前仓库未通过 `UpgradeReadyTroops/UpgradeParty` 搜到该执行者，不能臆造 Harmony target。保持原升级树、金钱、XP、马匹、封建兵身份跟踪，禁止直接删升级后兵员。对于满编部队，仍允许现有合法升级，只要工资门控允许；75分不作为升级硬条件。未找到真实入口则该项 BLOCKED，而非假称完成。

### C.5 验收用例

- A01: L=4000，W=3200不增长，3201增长到4400（有预算且未满编）；W=3600本身不触发“已超过90%”停止，但新增付薪仍受投影上限；3601停止全部常态招募及升级，增长仍可评估；4000不触发优化，4001触发。用增长前后的实时 L 分别核对，不能把旧门控缓存到全天。
- A02: 0/0启动300，若仅剩100预算可合法分配100；0/正工资属于局部压力。L=5990、增长目标不可超6000；驻军不能超过4000。
- A03: 满编 L=4000,W=2000→2200；满编 L=2100,W=2000→2100（不主动加）；平均质量40或90均同样处理。
- A04: B=10000，普通队伍有闲置1000，主部队和边境驻军各需300，普通需300，先满足第一组；可用不足时按权重和上限。初始数据、分配结果、剩余预算可以逐项复算。
- A05: B=10000，W=8000不清零；8001清零，免薪征召仍允许（其他门控通过）；W=10000不全局优化；10001触发，目标9000。完成到9000预算仍关闭。
- A06: 部队工资高于L但全 Clan 有可重新分配的闲置额度，无裁员；分配后再次计算当前工资比。不能通过增加 L 来掩盖 B 已超限。
- A07: 两个创建请求同时各需3000，Clan只有5000可分配，仅一个批准；第一个失败释放后另一个可通过。预演失败不消耗3000；实际生成保留的低人数队伍不因少于50被销毁。
- A08: 获新驻军使真实W突增；旧 owner 额度释放、新 owner 以 `ceil(1.1W)` 初始化并触发全局检查，不能被本体 MaxWagePaymentLimit 覆盖；老存档第二次读档不重置全部额度。
- A09: 原长期工资5000、实际1000、L=3000、8天以上免薪，实际有工资空间，不因全期限长期工资自动拒绝所有普通补员；未来7天预测独立处理。
- A10: Clan预算为0，部队实际使用80%，免薪可征召；部队91%即便Fief也禁止；任务期间均禁止；玩家不受新门控。

## D. 阶段03～04：质量计算、真实服役批次预测、替换旧休整入口

### D.1 质量计算只提供已确认的指标

`FieldTroopQualityModel`（建议名）提供 `GetTierScore(CharacterObject)`、`EvaluateRoster(roster)`、`GetQualityValue(roster)`；输入为普通士兵数量，包含伤员但不含英雄/俘虏。输出 `RegularCount, LowCount, MiddleCount, HighCount, QualityTotal, AverageQuality, TierCounts`；`QualityTotal` 用 long，空名册平均值0。T1～6为10/20/40/65/85/100。旧档中若存在T0或T7+，先统计真实类型；兼容建议将低于T1按最低已定义分值、高于T6按最高已定义分值用于临时计算并一次性诊断，这只是边界归一建议、未新增Tier业务分档，正式采用前核实实际数据及原需求。未确认时将该组标成不能自动裁减而不是给0诱导算法优先删除。驻军仅在全局优化时使用其单兵分值；不要给驻军设质量达标线。75不是阈值门控、招募优先级或主动替换条件。

### D.2 真实工资计算必须抽出一个无副作用的共用路径

已读取 `PartyManagement/Finance/Models/NewPartyWageModel.cs`：55–67 `GetTotalWage` 先计算免薪再应用战争倍率；74–85 `GetTotalWageWithoutFiefExemption` 调 `base.GetTotalWage` 后应用倍率；96–189 以真实 `FiefPartyManager` 免薪计数建立 chargeable roster；190–250 应用战争倍率及资格；380–418 基础工资及雇佣加成。仅调用 `GetTotalWage(party,dummyRoster)` 并不保证正确：它仍可能按真实 party 的服役免薪计数抵扣，而不是虚拟批次。直接按 Tier基础工资*人数同样会遗漏 Perk、战争倍率、取整等。

施工要求：

1. 保留 `GetTotalWage` 公共签名和正常行为，提取其共享内部计算函数，例如 `CalculateWageForRoster(party, roster, IReadOnlyDictionary<CharacterObject,int> exemptCounts, includeDescriptions)`。正常路径从真实 ledger 取免薪计数；预测/优化路径传明确、只读、已与虚拟 roster 对齐的免薪计数。免薪抵扣沿用现有 chargeable roster/差值及取整方法，不自行另造工资算法。用相同 party context 算源部队与目标驻军，不能将 field wage context 直接用于 garrison。
2. 检查本体 `DefaultPartyWageModel.GetTotalWage` 是否读取 `mobileParty.MemberRoster`、其他真实上下文或会触发写操作；只替换无副作用、可证明等价的部分。必要时提取 explicit context 或使用现有模型中的 base 计算入口；禁止临时修改真实 roster、PaymentLimit、服役天数、War 状态来模拟。若有其他 MOD 替换工资模型且不能用显式免薪计数预测，使用保守可验证的现有接口并标记预测不可用，不进行破坏性裁员。不可假装精准。预测精度应通过真实名册对照测试验证。
3. 收集 `Fief/Models/FiefPartyManager.cs` 的 `GetServingDetachments`、`GetServingTroopCounts`、`AdvanceServiceDays`、`ReconcilePartyFiefTroops` 及免薪计算调用链。服役推进/名册对账属于已有资源所有者，先在受控时点执行已有逻辑，再读取快照。Model 不能为了计算预测重复 AdvanceServiceDays；若 Advance 使用真实日期差而非简单+1仍需保证幂等。真实兵源批次、升级映射、伤员身份及同兵种不同身份必须保持可验证。不要从 `troop.Tier` 或名称推断职业/封建身份。
4. 每个真实批次计算其 `remaining = FreeWageDays - ServiceDays`，使用现有免薪判定 `ServiceDays < FreeWageDays` 和实际 doctrine 获取 FreeWageDays。若配置按来源文化确定，就按该来源的原有规则而非当前 party culture。`remaining>0 && remaining<=7` 为即将到期；已到期不再免薪，8天以上保持免薪。未来7日的预测免薪计数=当前免薪计数减去即将到期批次中仍真实存在的对应兵种计数。
5. 对同一虚拟名册计算 `W0=EvalWage(currentExemptCounts)`，`W7=EvalWage(exemptAfterSevenDays)`。结果按 `MobileParty.TotalWage` 同样的整数取整；`delta7=W7-W0`。当前实际 `TotalWage` 与模拟 W0 必须可对账；若不一致先诊断原因，不能直接用虚拟计算覆盖真实值。预测只改变免薪状态，不假设未来招募、升级、战损、返乡已完成或战争变化。每天重算，不累计 delta7。
6. 虚拟动作改变真实兵种、人数及身份时分别重算两套工资；未来7天免薪的兵员返乡可能只节省预测工资、当前0节省。相同兵种有职业兵和免薪封建兵时，先精确确定本次动作所针对的身份，不可用简单删 roster 然后让 Reconcile 随机消耗真实服务记录。

### D.3 现有休整代码与真实改造点

| 文件/入口 | 当前事实 | 施工要求 |
|---|---|---|
| `ForceManagement/Models/WarRestPolicyModel.cs` | `Evaluate` 使用 `WarRestSafeFloor`、紧迫度、军事安全、日配额、正式战争 | 移除旧财政触发/紧迫度、war-only和固定人数下限；保留合法任务/战斗/路线安全判断，改为消费军事Model已批准的返乡计划 |
| `ForceManagement/Services/WarRestPlanningService.cs` 23–227 | `BuildContext` 读取旧 WarRestConfig/批次并构建候选；`RecordCompleted`、`GetRemainingDailyQuota`；`ShouldSuppressRecruitment` 使用当天已完成；`BuildReturnExchangeContext` | 复用批次和 return context；不再自行算钱、休整分数或每日最大30；招募抑制改为活动中的统一优化任务，而非已返乡当天 |
| `ForceManagement/Models/AiForcePlanningModel.cs` | 旧 WarRest 在 Recruit 前；存在“和平取消休整”分支 | 新任务不受和平/战争状态限制；已批准优化任务高于普通补员/访问，低于原生重要战斗任务；不每天重造相同任务 |
| `ForceManagement/Services/PartyForceCandidateService.cs` | `BuildContext` 直接调用旧 WarRest evaluate；有候选评分及 finance snapshot | 改为读取协调器/军事Model已批准的当前计划或活动任务；不在每小时路径启动全局组合搜索；保留外援、补员及候选逻辑 |
| `ForceManagement/Missions/PartyForceTaskCoordinator.cs` | `FindTask/FindLatestTask/ApplyLivePlan/CancelTask/NextVersion`；任务提交后 `RethinkAtNextHourlyTick=true` | 扩展统一任务目的与注册入口，复用 owner/version/ID，执行登记即时唤醒，不新建路线状态机 |
| `ForceManagement/Behaviors/AiForcePlanningBehavior.cs` | `OnAiHourlyTick` 70附近过滤 intent；`IsTravelTaskStillValid` 128附近要求 formal war、精确批次；`RevalidateLoadedTask` 322–330 重新走旧 WarRest；`SyncData` 245/248 两个旧键；`OnDailyTick` 441–494 | 所有入口同步替换，不遗漏读档检查、计划评分、日志 switch、活动状态；每日重验计划，不强改原生高优先级命令 |
| `ForceManagement/Missions/PartyVisitExecutionService.cs` 219–250 | `ExecuteWarRest` 到达时重新走旧 policy，并构建交换 context | 到达改为从最新统一优化计划取得精确批准、复核 binding，执行实际批次；禁止旧逻辑重新否决合法的财政任务 |
| `ForceManagement/Services/PartyExchangeService.cs` | 执行真实 return，WarRest 成功时记日配额；普通操作有原来源地点检查 | 替换日配额，不绕过 batch/identity/实际数量校验；区分财政优化返乡目的和普通返乡 |
| `Fief/Services/FiefReturnService.cs` 14–75 | `forcedDisband` 可例外地点；普通要求交互点等于 source fief 或原 village | 新合法目的：绑定定居点返乡但归还原账本，见D.4，不能滥用 PartyDisbandment |
| `ForceManagement/Services/ForceManagementFacade.cs` | 实例化旧 `WarRest`、`WarRestPlanning`、`RegisteredWarDispositionProvider` | 统一适配后删死服务/注入依赖；先搜索其他用途；`IsAtFormalWar` 仍为战争工资及其他真实军事规则使用，必须保留 |

### D.4 返乡目的地：实际代码存在的地点冲突

用户明确前往绑定定居点，不需要原 `WarRestPlanningService` 根据 `SourceFief` 打分选择目的地。实际 `FiefReturnService.TryReturn` 当前 `locationAllowed = forcedDisband || interaction != null && currentSource && party.CurrentSettlement==interaction && (interaction==source || interaction.IsVillage && ... selected.SourceVillage ...)`。仅改 AI 路线会导致 `InvalidReturnLocation`。

应增加明确的财政优化返乡 purpose（沿用现有 `PartyExchangePurpose` 或追加新枚举值，不改原数值），在 `PartyExchangeService` 与 `FiefReturnService` 的地点校验中只对这一 purpose 允许以下条件：

```text
party is managed and active && party.ActualClan != null
interaction == party.CurrentSettlement == verifiedCurrentBinding
interaction.IsFortification && interaction.OwnerClan == party.ActualClan
!interaction.IsUnderSiege && party.MapEvent == null
source.OwnerClan == party.ActualClan && batch exists for party
source village still valid by existing ownership rules && tracked mobilization > 0
```

- 绑定查询必须使用 `PartyManagement/Bindings/PartySettlementBindingBehavior.cs` 的现有真实映射/访问决策，而不是简单读取 HomeSettlement；实际方法名在本地代码确认，勿造不存在的 `GetBoundSettlement` 后不测试。保留 `FiefReturnService` 原真实 batch、`TryCommitFiefReturn`、兵源/村庄Hearth、数量及冷却的全部执行约束；返乡账本仍是 `source/selected.SourceVillage/batchId`，不会计入 interaction 的兵源。
- 此扩展来自用户明确的绑定点返乡规则，仅作用于财政批准任务；不全局取消所有地点检查，不把正常休整伪装成正式解散。若来源已经易主、原村不存在或服务身份不一致，则按现有合法性拒绝并报告，不能凭空退回兵源；正式解散仍遵循现有合法安置/真实损失规则。
- 支持一个任务包含多个批次；已有 `PartyForceTask.SourceBatchId` 只支持单批，不能用它假装已经保存全部计划。可以在抵达时根据现有任务目标重新求解合法剩余批次，逐小单位提交，复用 task/operation ID 和真实服务账本；无需额外持久化每条未来操作的完整虚拟计划。若需要确切持久字段，按E.7兼容策略最小扩展。

### D.5 验收（预测和休整）

| 用例 | 输入与预期 |
|---|---|
| Q01 | 10T1+20T3+30T4+30T5+10T6 → V=6400，Q=64；英雄、俘虏不增加分子分母；伤员包含 |
| Q02 | 同样100人全部T5，Q85，未满编仍允许工资增长；满编Q40不主动替换 |
| P01 | W=2500，1/3/5/7/8日新增300/400/200/600/500，W7=4000；已到期不再额外计入 |
| P02 | 同一兵种60人，其中免薪期内40、已到期10、普通10；未来7日内到期15；W0只对20按有效模型计薪，W7对35计薪（其他工资影响由真实模型计算） |
| P03 | 预测在同一天重复调用10次，服务天数、roster版本和账本不变；真实工资取整与 `TotalWage` 对照 |
| P04 | 无正式战争但未来工资超限，合法返乡任务仍生成；宣告和平不自动取消该任务 |
| P05 | 绑定A、真实来源B，同Clan且所有条件合法；抵达A仅归还B的真实批次；非绑定C或敌对B拒绝 |
| P06 | 多个来源批次连续返乡，部分成功后保存/读取不重复返乡、不绕过冷却；不使用旧每日30限制 |
| P07 | 未来工资超过L但可合法重新分配，避免不必要返乡；预算不足才进入优化；1～7日滚动纳入，不仅第7日 |
| P08 | 无有效财政、source村非法、战斗、绑定失效时不强行执行；保留明确拒绝/剩余缺口 |

## E. 阶段05：全局/局部优化求解与真实执行

### E.1 约束合同：统一计划而不是逐部队先删后算

建议内部合同如下（不是新持久状态）：

```text
MilitaryOptimizationInput {
  ClanId, FiscalRevision, Cause, ActualBudget, ExistingAllocations,
  PartySnapshots[], PendingTaskSummaries[], CreationReservations[],
  ActiveLocalTriggers[], GlobalTrigger, SafeActualTargets, SafeForecastTargets
}
VirtualParty {
  PartyId, BindingId, Type, OriginalW0, OriginalW7, CurrentLimit, HardWageLimit,
  HardCapacity, EffectiveCount, ExternalEscortReservedCount,
  OriginalRegularCount, OriginalQualityTotal, OriginalAverageQuality,
  CanDismissNow, CanRoute, IsDisbanding, SourceProtection, Groups[]
}
TroopGroup {
  GroupId, PartyId, TroopId, TierScore, Healthy, Wounded, XP/identity summary,
  ServiceBatchId, SourceFiefId, SourceVillageId, ExemptNow, ExemptIn7Days,
  AllowedOperations, EligibleDestinationIds
}
OptimizationAction {
  ActionId, Kind, SourcePartyId, TargetSettlementId, TargetPartyId,
  TroopId, Count, Wounded, BatchId, Purpose, Preconditions,
  EstimatedSaving0, EstimatedSaving7, QualityImpact, Phase(Immediate/Arrival)
}
MilitaryOptimizationPlan {
  PlanId, ClanId, FiscalRevision, TriggerSet, StableInitialStrengthOrder,
  ActualWageBefore, ForecastWageBefore, ProjectedWageAfterImmediate,
  ProjectedWageAfterArrival, RequiredSaving0, RequiredSaving7,
  PartyTargets[], Allocations[], Actions[], Ltotal,Lquality,Loss,
  UnresolvedActualDeficit, UnresolvedForecastDeficit, ReasonCode
}
```

兵员身份分组使用真实 batch/服役映射，而不是假设普通同兵种全部可裁。若现有 ledger 只能证明某兵种保护数量而无法区分哪名伤员属于哪个批次，使用既有服务的确定性规则，候选组的普通可裁数量不得超过 `roster count - serving count`。保留普通/伤员数量，转移 XP 采用现有 roster 转移机制；不能复制整行 XP 到源和目的两边。优化前已有的在途补给护卫不能重复算入驻军名册，又要按现有有效容量预留逻辑约束其归队。财政统计若护卫实际另有计薪路径，以真实所有者核实，不能把虚拟人数直接再乘工资。

局部优化范围为超限部队及合法的调拨目的地；不能因为局部错配就裁无关队伍。全局优化以所有受管理野战、驻军为输入；全局覆盖局部，但仍要在最终解检查单部队硬工资及已触发局部安全目标。两级目标都为90%；非触发部队不因普遍达到91%被强制裁员。若实际/预测超限触发，全局所需节省分别为 `max(0,W0-floor(.9B))` 和 `max(0,W7-floor(.9B))`；局部用经合法重新分配后仍超限的 L。预测节省仅标记未来，不能冲抵实际已经需要的节省。实际和预测使用相同冻结 B 与最新输入，阶段中不得重算财政公式。

### E.2 候选操作及合法性判断

| Action | 前置约束 | 工资、质量、执行 |
|---|---|---|
| AllocateIdle | 合法未分配或其他队伍真实闲置额度、硬工资上限 | 不降低 W/V，不算作裁员节省；即时 |
| ReturnFief | 已到期或0<remaining<=7、真实 batch、合法绑定/返乡地点；正式解散例外由既有规则处理 | 节省 W0 或 W7，V减少、保留兵源；抵达执行 |
| TransferOrdinaryToGarrison | 同Clan合法绑定、源和目的安全、有效硬容量、可批准额度、不动受保护服务身份 | 通过双方有效工资模型重算 W0/W7；V总值不变；抵达执行 |
| DismissOrdinary | 可合法裁减的非英雄、非真实受保护服务兵、明确不保留，军事安全通过 | 真实工资减少，V减少；即时小批提交 |
| DisbandField | 该部队已被评估为可行候选，能安置/返乡/处理资源，正式解散安全 | 仅在所有动作及资源处理完成后进入本体解散；不得只设 IsDisbanding 或直接销毁 |

按已确认顺序先评估合法重分配、返乡、降低工资的调拨，再评估必要裁员及解散。仅返乡能满足时停止，不追加裁员。不能把不存在的可调拨驻军算作0成本无限容量；在虚拟合并时可考虑合法裁减目标驻军普通士兵，为应保留的来兵腾容量，但必须同时计入质量损失和真实工资变化。原 `GarrisonDefenseRequirementModel`、外援与75人调出保护是合法性边界；不要扩大成所有财政裁员一律不得低于75人的新硬底线，也不要借财政优化之名绕过普通外援保护。对已存在真实服务封建兵，正式解散按已确认返乡/合法安置规则，不能仅因为当前免薪就删除其身份。

### E.3 求解步骤：分组贪心 + 有界局部组合搜索

以下是可编码的实现算法建议。有限搜索边界、整数取整和稳定 tie-break 属于工程选择，不是新的业务参数。初始建议搜索按操作组而非逐士兵暴力枚举，局部搜索只在接近目标时运行；性能不足应降低搜索范围并记录，而不是改变游戏阈值。

```text
Solve(input):
  initial = BuildVirtualState(input)
  V0 = SumQuality(initial); fieldRank = sort(original field V desc, stable PartyId)
  goals = BuildGoals(input)   // two horizons, relevant local goals, hard constraints
  if no trigger: return empty
  candidates = EvaluateAllocationWithoutTroopLoss(initial)
  if local solved and not global: return allocation-only
  state = clone(initial)
  for layer in [return_due_fief, positive_saving_transfer]:
     while not Satisfies(goals, state):
        actions = EnumerateLegalGroupsAndDestinations(state, layer)
        for a in actions: simulate approved batch, re-evaluate both wages/quality/capacity
        choose best legal positive useful saving candidate (see below)
        if none: break
        commit to virtual state only; recompute affected source/target and remaining gaps
     if Satisfies(goals,state): return validate(plan)
  // compare retain-field and disband alternatives; never automatically disband weakest
  variants = [keep all with partial dismiss]
  for field in original order weakest -> strongest:
     variants += feasible candidate disband weakest available field plus exact destination merge
     // multiple disband candidates when needed, bounded; no fixed headcount trigger
  for v in variants:
     greedily choose legal groups and necessary batches; update state and loss
     perform bounded neighborhood search near safety target
     validate hard constraints and projected actual/forecast goals
  return best feasible variant OR best legal partial variant with unresolved gaps
```

**有效节省的计算。** 对当前存在的每个尚未解决约束，用 `reduction=max(0, deficit_before-deficit_after)`；不得用对已满足的约束超额削减当作收益。为比较实际/预测与不同部队目标，建议按各自最初的正缺口归一化，`benefit=sum(reduction/initialPositiveDeficit)`，排除使其他尚未解决约束恶化且无合法后续配套的候选。单位损失排名 `incrementalLoss/benefit`（benefit=0不选择，除非其是已验证的容量合并动作组件）。当前与预测同时减少不是两笔金币；两项 benefit 只是多约束的贪心排序，不在财务结果中相加。每个组合都必须用完整虚拟状态重新计算实际/预测工资与缺口，不能仅凭估计加总。若候选组合存在某一项短期增幅、但通过明确配套操作可以改善整体合法性（如先裁驻军后转入），评价整个组合，不单独提交临时不可行的一半。

**批量选择与邻域。** 对一个合法组，至少评估1、可消除当前目标的近似最小数量、最大可用数量及临界点附近±1数量；不能为优化500工资而无条件删完整百人组。采用工资近似找候选数量，再用真实虚拟计算验证。若单位工资非线性，使用有效计算的边界测试，不假设简单线性。局部搜索可对最后若干选择尝试增减/互换兵种批次、替换相邻解散候选、部分裁员与解散安置的差异。设工程级确定性工作量上限（建议初始最多256个局部邻域候选/每个优化变体、16个解散组合变体；非业务参数，按实测调整），不可用无界循环或每小时对全图求解。每次动作必须使某个尚未解决的约束改善或是同一经过验证组合的一部分；否则停止，输出剩余缺口。采用稳定 ID 顺序、无随机数，便于复现日志。

**目标函数。** V 包含所有原受管理野战和驻军普通士兵（伤员也算），返乡减少现役V，调拨不减少V。`Ltotal=max(0,V0-V1)/V0`，V0=0则0；对优化后保留的野战部队 `Li=max(0,Q0-Q1)/Q0`，Q0=0则0；`Lquality=sum(N0i*Li)/sum(all original field N0i)`，分母为所有原野战人数。解散队伍不算Li，但其兵员损失计入V，兵员转移不能把已经解散队伍的质量损失当成另一套分数。仍存在的0兵部队Q1=0。`Loss=Ltotal+Lquality`，lambda=1，不新增配置项。最强部队排名固定在原始快照；仅解散候选排序，部分裁员全局比较，家族主部队不特殊保护。

**比较顺序。** 先剔除非法（重复使用士兵、硬容量/工资/身份不合法），优先选满足两个时间范围安全目标的方案。已确定的无损重新分配/返乡/调拨层次优先，不额外裁员。可行候选用同一 Loss 比较；等价方案优先保留原排名更强的部队、减少永久损失、减少超额削减、稳定 ID 决胜。不能用原领袖身份替换排名。若所有方案不可行，按剩余约束缺口优先（可用归一化最大缺口及总缺口作稳定比较），然后 Loss，并返回明确 `UnresolvedActualDeficit/ForecastDeficit`。任何本轮搜索返回的“最佳”均指已搜索可行候选中的最佳，不宣称数学全局最优。

### E.4 例子：双目标与虚拟合并

1. Clan B=20000，W0=21000，W7=23000。安全18000，需要实际3000、预测5000。只返乡未到期批次省W0=0/W7=2000，不可返回“完成”；若超期返乡省W0=W7=3000，两个目标同时满足，不裁其他兵。
2. 战时100T5，基础24，例示1.5倍率，野战3600、驻军2400；合法全部转入可省1200，V=8500保持。和平同一示例省0，不凭“部队数量减少”批准解散。实际值仍用有效工资模型。
3. 主部队50人Q65→3250，B队180人Q80→14400，C队150人Q70→10500。解散候选先主部队，再C，再B。若保留所有队伍的部分裁员合法且损失更低，不能强制解散主部队。
4. 驻军当前200，待解散野战120，硬容量250且外出护卫预留20，则真实可容纳上限230（以已有 `GarrisonRecruitmentCapacity` 实际合同核验）。至少90名现役需要其他合法安置/返乡/裁减，而不是只删70。对T3/T4/T5/T6的保留组合同时考虑4,000驻军硬工资、Clan额度、原服务保护。容量可满足但工资不满足的方案仍非法。
5. 优化到Clan90%仍>80%招募门控，不能重新开启职业兵生产招募支付；保留模板和生产池，等工资下降/上限增加至80%才恢复可用预算。

### E.5 与现有返乡、调拨、裁员代码对接

| 当前路径/入口 | 要做什么 |
|---|---|
| `ForceManagement/Models/PartyExchangeModel.cs` / `PartyExchangeService.cs` | 现有 exact batch、manifest、合法性和实际执行结果是主路径。增加财政优化 purpose/审批适配，使用精确计划数量，不再靠普通补员优先级重选保留兵员；保持旧用途行为 |
| `ForceManagement/Services/TroopTransferService.cs` | 常规 FieldToGarrison 用安全 surplus 和可招募容量；优化安置可使用专用已批准 manifest，不因普通捐兵目标/90招募门控误拒，但仍核查实际身份、硬容量、工资、所有权；禁止绕过所有来源校验 |
| `Garrison/Models/GarrisonRecruitmentCapacity.cs` | 通过已有有效容量 API 计护卫预留，不使用 `roster.Count` 作为人数；实际提交再次计算容量 |
| `Garrison/Models/GarrisonTransferPolicyModel.cs` | 普通调出继续用原驻军防御/75人及服役保护；优化方案不得重用 `GetOperationalSurplus` 作为新的固定裁员下限 |
| `Fief/Models/FiefPartyManager.cs` | 真实身份查询、精确批次返乡、现有 reconciliation，禁止直接 `SettleRemainingFiefServiceAsLoss` 充当普通裁员 |
| `ForceManagement/Services/MilitaryPersonnelOptimizationService`（新） | 校验计划的版本、对象、身份、容量；立即裁减已确认不保留的普通兵；输出真实成功数量；申请现有任务系统登记剩余在途动作 |
| `PartyManagement/Behaviors/PartyPersonnelLossLogBehavior.cs` | 已有逃兵等损失诊断；不要把MOD主动裁员伪造成本体 `OnTroopsDeserted`，使用独立本次业务结果摘要，避免重复统计 |

直接裁员前核实当前 roster 兵种数量、伤员、保护数量、战斗/围城/高优先级军事任务。确保从真实普通组移除的数量不影响服务身份保护；若同时有同兵种保护兵，则使用既有安全方法或明确可证明的普通数量裁减，不能破坏其 XP/伤员计数。先记真实 before；按小批提交既有方法；重新读 after 计算真实实际工资、结果数量与质量；对事件重入去重。没有真实扣减就不计算工资节省。已实施成功的裁员不可逆，不再执行计划原始数量。不可直接清空全队或强制触发 DestroyParty 作为裁员。

### E.6 解散流程及粮仓/俘虏：已核实具体冲突

当前 `ForceManagement/Services/DisbandSettlementService.cs` 52–185：`SettleDisbandingParty` 在正式解散时推进/对账、按原批次全量返乡、`FiefTroopPlacementService.TryPlaceAfterReturn`、合法驻军转移，最后将无法安置的真实服务/普通兵报告为损失。`TransferRoster` 仍构造 RecruitmentCandidate 和 BuildPlan，可能在新工资/招募门控下误拒已计划保留的士兵。该服务不负责启动解散或指挥移动。`ForceManagement/Services/DisbandSettlementCoordinator.cs` 的 `HandleFortificationMerge` 调此服务、处理俘虏/英雄、规范化驻军，最后清空名册并返回 false 跳过本体合并。`Recruitment/Patches/DisbandPartyGarrisonMergePatch.cs` 是其 Harmony 适配。`HandlePrisoners` 72–101：敌对Hero使用 `TransferPrisonerAction.Apply`，非敌对Hero结束俘虏；剩余俘虏执行 `SellPrisonersAction.ApplyForAllPrisoners`。这不满足用户“俘虏转入驻军所属定居点”的新优化解散要求。

- 正式财政解散前，先到绑定且安全的己方定居点；在抵达阶段复核所有兵员安置和资源方案，执行实际返乡/调拨/必要裁减。仅对仍需要正式解散且可以合法完成的对象使用本体 `DisbandPartyAction.StartDisband(party)`；当前 `code/DisbandPartyCampaignBehavior.cs` 确认该入口存在，注册 `OnPartyDisbandStarted/OnPartyDisbanded/HourlyTick` 等生命周期，原生有目标选择及正式合并。施工者需检查 `OnPartyDisbandStarted`、`GetTargetSettlementForDisbandingParty`、`CheckDisbandedPartyDaily` 和 `DisbandPartyAction` 的真实行为，确认到达绑定点后启动不会改走别处、重复结算或漏Hero；若本体重新选点，使用现有任务/正式解散入口合法锁定已批准目的地，不能伪造事件或提前销毁队伍。
- 计划安置与原 `DisbandSettlementService` 必须互斥/幂等：已在抵达阶段返乡/转移的真实数量不应在正式合并时重复操作；合并服务只处理真实剩余 roster/资源。如果有本轮专用 manifest，则执行该 manifest 而非再次调用常态招募优先级选择不同兵种。普通本体解散不在本次主动财政任务范围时维持原来的既有合法处理。禁止“先清空再补回”。存在失败/合法残余时，根据现有正式解散时序如实报告，不能把未安置但被 Clear 的士兵记为保留。若任务尚未正式开始且资源不可安置，可保留队伍、重新规划，而非进入不可逆正式解散后才发现冲突。
- **粮仓已明确**：`Garrison/Behaviors/GarrisonGranaryMenuBehavior.cs` 注释明确真实军粮仓为 `settlement.Town.GarrisonParty.ItemRoster`；`Garrison/Models/NewSettlementFoodModel.cs` 将民用 FoodStocks 与军粮分离，`GarrisonLocalProductionSupplyBehavior` 将 Grain 放入驻军 ItemRoster。粮食必须从待解散 party.ItemRoster 按实际 `EquipmentElement` 与数量转入真实驻军 ItemRoster，保留品类与数量，不能写 `Town.FoodStocks`、凭空换成谷物、重建一套军粮仓。若驻军不存在，使用现有合法 `AddGarrisonParty` 后再操作。检查现有军粮供给目标是否真是硬库存容量，若只是补给目标不把它变成新硬上限。粮食以 `ItemObject.IsFood` 等实际本体定义为准（核实属性），不要按名称推断；非粮食物资优先复用已有合法库存/仓库路径，不把无合法仓储路径的物资强行混入军粮仓。金钱、牲畜、武器等不擅自兑换。每个小批提交后核对 source/target 数量守恒。
- **俘虏**：财政优化主动解散时，在正式合并 `HandlePrisoners` 前使用定居点合法俘虏名册及现有 `TransferPrisonerAction` 等接口，将可保留俘虏转移到目标定居点。Hero 遵守原敌对关系及结束俘虏规则；普通俘虏不能仍无条件 `SellPrisonersAction.ApplyForAllPrisoners` 后声称转入库存。施工者核实普通兵批量转移、囚犯上限、事件和真实目标名册（`settlement.Party.PrisonRoster` 与 garrison roster 不是同一数据）；超出合法容量/不允许保留的俘虏按已有机制处理并分别报告，不随意新建俘虏账本或给金币。该规则只针对本次批准的解散资源安置，不修改战后解救俘虏、普通俘虏招募和其他用途。未查清普通俘虏批量转移 API 时必须补充反编译再施工，不以猜测的签名实现。
- Hero领主、正式解散/销毁、绑定释放、影响力等继续使用现有合法生命周期。禁止手工删除Hero或直接设置不可逆标记代替 `StartDisband`。已处理资源在正式合并时应通过真实剩余 roster 幂等，不创建第二个物资账本。对普通游戏解散保持原有条件，不把本次专用优化行为扩展到玩家。

### E.7 任务记录与读档迁移：复用现有系统

`ForceManagement/Contracts/UnifiedForceContracts.cs` 的 `PartyForceTask` 已有 `TaskId, CreationAttemptId, UsesLegacyOperationId, Party, OwnerKey, Version, CreatedDay, Intent, SourceKind, SourceBatchId, TargetSettlement, ReasonCode, PartyId, ClanId, LastValidatedDay, Status, Progress, OwnsMovementOrder`。`AiForcePlanningBehavior` 保存 `_savedTaskRecords` 和 `_warRestDailyActual`，旧键 `modifiedarmy_force_task_records_v1`、`modifiedarmy_war_rest_daily_actual_v1`。已有 task version、operation ID、恢复机制就是持久化所有者。

建议追加 `PartyForceIntent.FinancialOptimization`（按真实枚举末尾追加，原值保持），或在原 intent 合同中明确新增财政 purpose；必须在全部 intent switch、状态转换、恢复验证、日志本地化和移动候选中处理。不要用一个新的 `FinancialRestBehavior` 保存第二套 route/party state。任务保存只需要“需要重新评估的财政优化意图 + 绑定目标 + 现有ID/version/status”；完整组合计划为内存缓存，存档/读档后重新根据真实 roster、财政快照和已提交记录计算未执行动作。若原 `PartyForceTask` 自定义序列化为字典，先阅读序列化和解析代码，保留旧记录格式及旧枚举，采用可向后读取的追加字段；不重编号。旧 WarRest 任务：无合法新触发时取消并释放自己拥有的 movement order；有合法触发时转为新任务并重新规划，不能因为曾有旧任务就继续返乡；恢复中已实际提交的业务须先由已有恢复路径处理。旧和平复员任务安全取消，但不能直接删除仍用于恢复的记录。`_warRestDailyActual` 只在不再有消费者且读档兼容确认后退休；不继续执行日30限制。

任务执行过程建议用已有状态（以真实枚举为准）：Planned/Travelling/Executing/Suspended/Completed/Cancelled 等，不擅自重命名保存值。`PartyForceTaskCoordinator` 创建任务后设置 `RethinkAtNextHourlyTick`；`AiForcePlanningBehavior.OnAiHourlyTick` 按真实 native think score 提供合法移动候选，而不是每小时强制 `SetMoveGoToSettlement`。已有 battle/army/avoidance/target/unsafe gate 保持更高优先级；合法任务在途不强制取消本体军事行为。每次每日重验和抵达执行先读真实财政/兵员；预算恢复时取消未执行动作，不撤销已裁减兵。任务存在且实际处于优化中时停止常态招募及升级；已经完成/合法取消后解除任务门控，仍受80/90规则限制。普通兵员变化触发重验，不能令每次事件重复创建任务或重复裁员。

### E.8 同步工资额度与部分执行边界

- 优化是计划、即时提交、在途、抵达提交的组合，不能假装整套异步操作一次原子完成。每条小单位动作先审批；立即裁员真实执行后回收相应闲置工资；尚在野战 roster 的士兵继续按实际付薪，不把未来返乡/调拨节省记为已节省，不提前释放额度。原逃兵完全保留，不新增豁免、宽限期或 Harmony 逃兵修改。
- 调拨前模拟 source 减员与 target 加员后的实际工资，验证 `targetW <= 4000` 且合法可安排 destination L；若属于已触发优化的目标，最终对应安全约束需满足。对尚未触发的目标至少不制造新局部超限；正常招募的90门控不能否决已批准的优化安置。原有 L/B 不够时需要从源真实节省释放的额度补偿目标，不能只增驻军不减野战。预先计算合法 `AllocationDelta` 并锁定本次审批；通过现有小单位提交语义执行 roster/身份后读取真实变化，在同一协调调用内同步实际限额，并最终重新核算。中间不让其他正常招募入口观察到可重复使用的未提交预留。不要新建通用回滚框架；若现有提交失败，在真正资源写入前拒绝，部分成功后如实报告真实状态、核对账本与额度，按已有合法恢复机制处理，不把成功数量反向补偿或重新复制。若必须引入新的原子回滚，遵循根 AGENTS 的明确确认要求。
- 示例：field L4000,W3600，garrison L2000,W1800；转移导致field W1200、garrison W3400。可合法分配 field1500、garrison3800（合计5300<原6000），W从5400降至4600。未实际转移前不能提前释放 field 2500额度。目的地硬工资4k、源6k、Clan总额全部检查。若存在真实不可行缺口，记录未解决而非冒险迁移。
- 本体 `code/DesertionCampaignBehavior.cs` 24–42 在 DailyTickParty 直接选逃兵并减 roster；`DefaultPartyDesertionModel.cs` 53–79 工资超限最低1最高20，与超编取max，驻军欠薪另加。无一天宽限。`Main.cs` 的 `DebugDefaultPartyDesertionModel` 注册已注释。无需接管任何逃兵逻辑；用及时评估和即时合法裁员降低发生概率。若在途出现逃兵，真实 roster/服务记录重验，不能再按原计划重复删。解救俘虏本身不处理，仅在其导致实际工资突增时触发重验。

### E.9 优化单元与集成测试

| ID | 输入/事件 | 必须验证 |
|---|---|---|
| O01 | B=10000,W0=W7=10000 | 无全局优化，门控关闭（因>80%）；不能无条件削减到90% |
| O02 | B=10000,W0=10001,W7=11000 | 两目标1001/2000；合法完成后真实/预计分别验证<=9000 |
| O03 | 仅预测超限，未到期返乡后 W7 达标，W0本来安全 | 不裁职业兵、不虚报实际节省 |
| O04 | 超期返乡能同时达两目标 | 不新增调拨或裁员；任务数不重复 |
| O05 | 同一目标驻军有多个待转入部队，另有护卫未回 | 共享虚拟容量/工资预留；不能两个计划分别使用同一剩余空间 |
| O06 | T3高性价比、T6贵，比较仅总质量损失与双目标损失 | 计算 Loss 正确、无硬性75限制；确定性搜索比较合法方案 |
| O07 | 原最强部队不是家族主部队 | 解散候选按 V 升序；不因主部队身份改变 |
| O08 | 能保留全部部队且损失更低 | 不自动解散弱队伍；无50/60%/3000固定解散线 |
| O09 | 转入驻军有容量但目标工资超4k | 禁止方案或先合法虚拟合并再选择，不超编写入 |
| O10 | 本体逃兵发生、战斗损失、目标易主、绑定变化 | 重算剩余计划；已裁减/返乡不会重复；不新增逃兵保护 |
| O11 | 财政改善、已有未执行的解散任务 | 重验后可取消，不继续旧裁员；只释放本任务 movement order/预留 |
| O12 | 已提交半批，下一批失败 | 实际成功数量和工资真实核算，不重复或静默回滚；剩余缺口有原因 |
| O13 | 同一个兵种有免薪、超期、普通、伤员混合 | 精确保护身份和计数；实际/预测节省分别正确；不减少未选中的批次 |
| O14 | 最终只有安全保护对象，预算仍不足 | 返回部分合法计划、剩余缺口，停止搜索；不强制删除 |
| O15 | 财政主动解散资源安置 | 俘虏合法转入相应名册、军粮实物入驻军ItemRoster，民用FoodStocks不变；不双卖/双写/重复结算 |
| O16 | 连续多个Clan全局触发、最大典型Clan名册 | 记录求解耗时、候选/节点数；只在触发时搜索；超过工程预算返回已验证候选，不阻塞常态AI |

## F. 阶段06：调用链收尾、兼容、日志和施工验收

### F.1 生命周期和真实调用链的最终核对

| 入口/事件 | 施工动作 | 禁止行为 |
|---|---|---|
| `ClanVariablesCampaignBehavior.MakeClanFinancialEvaluation` | 统一协调器；日常一次财政→军事，记录当日增长 | 重复触发日增长或跳过本体金币结算 |
| `UpdateClanSettlementsPaymentLimit` | 对接管对象不再独立写额度；需要时复用同一日快照 | 驻军旧算法随后覆盖 |
| 新游戏完成、读取档案完成 | 恢复原存档所有者之后再建立运行时缓存、一次性初始化，保证任务恢复已可读取真实身份 | 每次加载全部重置 PaymentLimit；触碰历史奖励/ID |
| `OnSettlementOwnerChangedEvent`（实际参数见 `code/ClanVariablesCampaignBehavior.cs` 等） | 标记旧/新Clan，确认 native reset 和驻军合并完成后刷新 | 旧 owner 还算该驻军；在本体重置前写新额度 |
| `WarDeclared` / `MakePeace`、必要的 `OnClanChangedKingdomEvent` | 对受影响 Clan 刷新 B 与军事工资；战争倍率来自有效 wage model | 改外交倾向、遍历全图无条件求解 |
| `HeroSpawnSettlementPatch` / 真实创建成功或失败 | 使用3000 token，提交/释放准确；非增长评估 | 多候选重复预留、成功队伍额度丢失 |
| `OnPartyDisbandedEvent` / `MobilePartyDestroyed` / `OnPartyRemovedEvent` | 在真实资源结算完成后释放额度和取消已无效任务；绑定所有者保持唯一 | 在队伍仍付薪时提前释放；重复资源转移 |
| `PartyExchangeService`、Fief返乡、普通裁员成功 | 统一实际工资和门控重验，使用已有业务结束点 | 每个 AddToCounts 单独递归求解 |
| 战斗/大规模兵员变化（包含解救俘虏） | 查实际 `MapEventEnded` 或其他真实完成点及 roster 变化；只重验受影响Clan | Patch 俘虏接收、重新分配获救士兵、修改战利品规则 |
| `AiForcePlanningBehavior.OnDailyTick/OnAiHourlyTick/ExecuteAtSettlement` | 读活动财政意图和最新合法批准；每日重验；小时仅提供路由候选；抵达执行 | 每小时全局搜索、绕过 native 军事优先级 |
| `ClanGarrisonRecruitmentCoordinator.OnDailyClan` | 真实招募前读取统一有效余额和准入，若尚无有效财政快照只走安全读取/准备流程，不自行重算并写额度 | 依赖订阅注册顺序、复制一套独立B |

若选择在原生财务 Prefix 或新增 Behavior 内组合调用，必须明确唯一主入口与补充入口、当日幂等规则，证明 `FiefPartyManager` 服役推进、`ClanRecruitmentBudgetManager.BeginCampaignDay`、`ForceManagementFacade.Current` 初始化的相对顺序，不要求用事件注册顺序碰运气。对所有重新评估记录稳定 `EvaluationReason`（例如 Daily、OwnerChanged、WarChanged、RosterChanged、TaskCommitted），事件同一次作用域合并。重大名册变化可在真实完成点比较工资是否跨越已确认阈值，不新增随意的“超过N名才算重大”业务阈值。

### F.2 一次性存档初始化与最小状态设计

使用本体已保存的 Party.PaymentLimit / Settlement.GarrisonWagePaymentLimit，不另存第二份工资额度。仅需要能够识别旧档首次迁移、后续新增部队/获地、当日常规增长是否已执行。建议在现有拥有生命周期的 Behavior 中增加最小迁移版本标记（例如 `modifiedarmy_military_wage_schema_version`，名称先全仓确认未冲突）及必要的按稳定PartyId记录日标记；这是工程建议，不是批准重编旧 SaveableTypeDefiner ID。首次迁移先读真实 W，初始化已存在受管队伍，再在同一有效财政快照中统一分配；新生成的3000额度、已获新驻军初始化不能又被旧档迁移覆盖。若 B 不足，记录真实压力，按统一优化规则，而不是给每支队伍超卖额度。空驻军尚无真实 GarrisonParty 时保留合法现有创建逻辑，真正生成后用同一入口登记，不能创建一个假 roster 为了领取分配。

运行时快照/搜索候选不存档；已持久化任务继续由现有 `AiForcePlanningBehavior.SyncData` 保存。防止同一日读档重复增长/重新发招募余额所需的最小记录归入现有相应 Behavior，必须先核查旧档兼容和真实保存支持；无可用历史记录的老档仅在首次迁移采用真实状态，不造历史消费或任务。保留所有原字段/ID，运行时引用随 Campaign 变化重建，旧队伍销毁后清理日标记和预留，不能跨 Campaign 持有真实 Clan/Party/Settlement。至少用两个不同旧存档、一个新游戏、保存后同日读取、读档后的次日分别验收。不要因没有可用实机存档而声称验证通过。

### F.3 旧代码清理逐项检索（阶段04/05接管稳定后进行）

建议执行以下命令并保存结果到施工报告，分别检查 C#、XML、语言、保存解析和测试：

```powershell
rg -n 'PeaceTargetRatio|PeaceMinimumCount|AggressiveWarDispositionThreshold|OwnFiefDefenseTargetRatio|WarRestSafeFloor|GetWarTargetRatio|IsAggressiveWarClan|WarDisposition' ModifiedArmy
rg -n 'EnableAutomaticDemobilization|EnableDemobilizationRouting|PeaceStabilityDays|MaxDailyDemobilization|WarRestConfig|MaximumDailyCount|WarRestDailyActual|GetRemainingDailyQuota|ShouldSuppressRecruitment' ModifiedArmy
rg -n 'DefaultInteriorUpperPercentage|DefaultBorderUpperPercentage|InteriorGarrisonUpperRatio|BorderGarrisonUpperRatio|GetUpperTarget|GetLowerTarget|MinimumResidentGarrisonCount|ReinforcementNeed' ModifiedArmy
rg -n 'MinimumPartyMembers|RequiredNewTroops|TargetBelowMinimum|PartyLimitBelowMinimum|NoEstimatedSupply|MobilePartyWageLimitCalculator|GarrisonWageLimitModel' ModifiedArmy
rg -n 'ClanFiscalStateModel|ClanRecruitmentBudgetManager|RemainingPurchaseBudget|RemainingCommitmentBudget|GetLongTermDailyWage|GetAvailableAdditionalDailyWage|GetAffordableTroopCount|AiNeedEconomicWeeks' ModifiedArmy ModifiedPolitics ModifiedDiplomacy
rg -n 'SetWagePaymentLimit|SetGarrisonWagePaymentLimit|CanPartyUpgradeTroopToTarget|PartyForceIntent|PartyExchangePurpose|modifiedarmy_force_task_records_v1' ModifiedArmy
```

处理原则：旧战略 target 已被硬容量替代，不能误删 `GetPartyTarget`/`GapCount` 等当前补员接口；在 WarRest 新入口全部切换后删除 `WarRestSafeFloor` 及仅它使用的旧分支。`ForceManagementFacade.IsAtFormalWar`、真实战争工资、外交模块 `WarDispositionProviderRegistry` 其他消费者不属于待删除业务。已禁用和平复员如果有旧档恢复/原生接口依赖，保留安全空操作外观，去掉无效配置和运行分支，不删除序列化旧枚举。保留 `GetLowerTarget`、驻军需求与增援调拨保护、最低常驻75、护卫预留、原生产模板、真实服务批次、兵营等级和最小批次。原 `MA_CreatePreviewCapacity` 等无引用旧诊断可能仍在 XML；确认没有真实 C# 消费者后清理英文基准和 CNs 翻译，不只是删中文。删除旧日志的同时维护仍被其他模块引用的公共本地化键。

### F.4 日志：具体应记录什么

遵循 `AGENTS.md`、`CODE_ORGANIZATION_RULES.md`，通过现有共享过滤及本地化 `GameTexts.FindText`、`TextObject.SetTextVariable`。`PartyCreationDiagnostics` 已有玩家王国/敌对王国调试范围，正常业务沿用该范围，不无条件全地图刷屏。异常按现有错误日志约定。建议新稳定 reason codes（命名可按项目惯例调整），同时保留计划ID、真实对象ID供文件诊断；UI/普通日志只打印必要摘要。以下为示例中文语义，英文 base + CNs 对应，不在 C# 硬编码汉语。

| 事件/原因 | 必须记录的关键数据 | 去重 |
|---|---|---|
| `RecruitmentBudgetClosed` / `Reopened` | Clan、实际总工资、总上限、有效剩余招募预算 | 仅状态转换 |
| `InsufficientClanWageAllocation` | Clan、创建领主、需要3000、实际可预留额度 | 同一次创建一个摘要，不逐基地 |
| `MilitaryOptimizationTriggered` | Clan、部队（若局部）、实际/预测工资、适用上限、实际/预测90%目标、触发原因 | 同一有效计划一次 |
| `MilitaryOptimizationPlanned` | PlanId、返乡/调拨/裁减/解散数量、预计即时/抵达后工资、预计质量损失 | 仅新方案或有意义变化 |
| `MilitaryOptimizationImmediateCommitted` | 实际裁员人数、实际工资前后、剩余缺口 | 按实际成功动作合并摘要 |
| `MilitaryOptimizationTaskRouted` | Party、绑定目标、计划意图/返乡调拨数量 | 新任务或目的地变化一次 |
| `MilitaryOptimizationArrivalCommitted` | 实际返乡/调拨数量、来源/目标真实工资/额度、结果 | 同一到达事务一次 |
| `MilitaryOptimizationDisbanded` | 部队、定居点、实际安置/损失、军粮物资/俘虏转入数量 | 正式解散完成一次 |
| `MilitaryOptimizationUnresolved` | 实际/预测剩余缺口、无法满足的约束、当前合法最佳结果 | 同原因/未变化不重复打印 |
| `FiscalSnapshotInvalid` / `OptimizationPartialFailure` | 发生阶段、异常类型或稳定 reason、已成功数量/真实状态 | 按已有异常策略，不能静默吞错 |

不要输出游戏日字段、正常每日日志、每次工资+10%日志、兵源周报、大量每兵种每士兵拒绝日志。文件 debug 可以记录汇总的候选/节点数与耗时用于验证搜索性能；不在正常业务每个Clan每Tick打印。日志不得把预计节省记成实际已发生，不得把返回 false 等同于“所有资源已回滚”。汉化文件：`ModuleData/submodule_strings.xml` 与 `ModuleData/Languages/CNs/modifiedarmy-zho-CN.xml`，检查文本变量一致、无重复 ID、中文可读。

### F.5 施工顺序（同一次任务可完成全阶段，不要求用户逐轮确认已确定设计）

| 施工批次 | 必须完成的依赖 | 验收门槛 |
|---|---|---|
| 0 基线 | 根规则、当前HEAD、实际资源所有者、前置任务 diff、编译/测试入口 | 记录当前分支/工作区及已完成项；不得重复修改固定人数限制 |
| 1 财政 | 纯公式、快照、原预算 API、同日消费台账、门控准备 | F01–F10；保留旧写入直至2切换 |
| 2 额度及准入 | 唯一写入者、日增长、初始化、创建3000预留、实际工资门控、真实升级调用链 | A01–A10；玩家/特殊对象回退，未找到批量升级入口则标为阻塞 |
| 3 质量与预测 | Tier值、显式免薪工资共用入口、真实批次七天滚动 | Q/P 算术、真实工资对照，保持模板/求援 |
| 4 任务替换 | 绑定地点新合法返乡purpose、旧WarRest入口切换、任务兼容及在途禁招募升级 | P04–P08、存档及多批次；不再使用旧战争倾向和日配额 |
| 5 优化 | 双时点目标、分组搜索、即时裁员、真实调拨、正式解散、资源转移及工资同步 | O01–O16，保护身份及真实部分成功；不修改逃兵与解救俘虏 |
| 6 清理集成 | 删除死代码/配置/汉化、事件幂等、保存兼容、诊断、发布验证 | 完整回归，实际编译及可用实机证据；报告未验证内容 |

各批次可以在一次 Codex 施工任务中连续执行，前提是依赖门槛通过；不要要求用户反复确认已经确定的业务参数，也不要把提交操作当成每阶段必须执行。真正阻塞、需改变业务/保存合同或新增补偿路径的事项按仓库规则处理，不擅自跳过。阶段2/4/5切换时避免暴露半实现功能：临时保留兼容桥或关闭尚未完整接管的入口，但最终不允许新旧同时写工资、同时规划休整。测试仅针对本次改造，不顺便重构其它模块。

### F.6 验证命令及最终交付合同

施工者在 Windows 工作区实际执行以下审计，具体编译命令先读取现有 `.csproj/.sln` 与脚本参数；不要编造不存在的项目文件或参数。

```powershell
Set-Location D:\workspace\bannerlord
git status --short
git rev-parse HEAD
git diff --check
git diff --stat
Get-ChildItem ModifiedArmy -Recurse -Filter *.csproj
Get-ChildItem ModifiedArmy/tools -File
# 先查看真实参数/依赖，再按实际要求运行：
Get-Content ModifiedArmy/tools/Invoke-ReleaseValidation.ps1 -TotalCount 100
Get-Content ModifiedArmy/tools/Test-ArchitectureReleaseGate.ps1 -TotalCount 100
Get-Content ModifiedArmy/tools/Test-RuntimeAcceptanceEvidence.ps1 -TotalCount 100
```

- 有适用的单元测试框架则将纯计算/计划测试接入现有框架，不能只做文档中的数字举例；若没有测试项目，使用现有验证脚本或轻量无外部数学依赖的可运行测试入口，明确测试对象和结果。核对 `rg` 残留写入者、各入口、XML解析和汉化变量。验证工程构建依赖及跨模块接口，不用“编译通过”代替存档/实机证据。
- 实机重点：富裕AI逐步增长，贫困AI超限优化，新建普通部队与刚重建主部队，封建兵3/7天到期，战时转驻军，财政恢复任务取消，获地工资突增，解救俘虏不改行为，旧存档二次加载，玩家手动操作，本体逃兵正常，驻军求援及护卫归营正常。对于没有实际游戏环境的验证标记 `BLOCKED`，给出需要用户复测的具体步骤和日志预期。
- 最终报告包括：实际HEAD/当前状态、逐文件变更、唯一写入点列表、财政与军费公式对照、预算同日消费证明、创建预留并发、真实工资预测对照、任务及身份迁移、优化结果和耗时、解散资源守恒、日志及汉化、测试逐项 PASS/FAIL/BLOCKED、遗留风险。不要仅给泛泛“已全部实现”。用户明确要求一次执行整份施工时，依次执行全部可验证批次，不只做第一步然后停；真正不可验证部分要清楚报告。
- 不自动提交或推送；实际修改后根据 `git diff` 提供精确 `git add` 与 `git commit -m "fix(modifiedarmy): ..."` 命令。部署脚本使用用户已有 `tools/Deploy-Mods.ps1 -Modules ModifiedArmy`，未经授权不执行部署。

## G. 已核实与尚需现场核实的边界

本 V2 以远端提交为依据，读取了财政写入/预算/计划创建、现有招募模型、真实工资模型、旧休整任务、解散及粮仓、相关本体反编译源；路径和方法的已读事实如前表。以下事项仍不能从远端已读片段直接断言实现成功，故给 Codex 明确现场核实及阻塞要求：

1. 用户本地可能存在尚未推送的财政军队重构；远端最新提交是本次审计基线，不代表本地状态。第一步必须查实际工作区，不覆盖用户修改。
2. 本体 AI 升级执行者的实际批量接口尚未在仓库搜索结果中定位；须补反编译及追踪真实提交点。普通俘虏合法批量转入目标名册、正式解散到指定绑定点的完整调用顺序，仍需在本地核对；不能用猜测的 API 名称作为完成证明。
3. `PartyForceTask` 自定义字典序列化的具体编码/解析器、最小初始化日标记的实际保存支持、跨读档已消费记录的兼容仍需读取完整实现及测试，保留旧键/ID。无授权不得引入破坏性格式迁移。
4. 虚拟工资精确性须对有效本体模型、Perk、真实服役身份和取整实测；若无法建立一致计算，不允许按猜测工资执行破坏性裁员。T0/T7+边界需先核实实际名册。无固定新的质量阈值。
5. 分组搜索的具体局部候选数、稳定排序、整数取整、暂时不可行额度处理为工程建议，需以测试证明，不属于新游戏规则。无数学全局最优保证。任何新补偿、冻结或保存合同破坏性变化遵守根 AGENTS 的授权限制。
6. 未修改任何仓库源码、未编译、未部署、未执行 Git 提交或推送。本文提供的是可执行的施工设计和验证合同，而不是已实现报告。
