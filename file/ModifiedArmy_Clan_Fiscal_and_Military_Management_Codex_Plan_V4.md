# ModifiedArmy V4 — 氏族财政与军事工资优化、AI 建军及军团执行修复

> Codex 完整施工任务书 | 2026-12-10 | UTF-8 Markdown
>
> 工作目录：`D:\workspace\bannerlord`；仓库：`GuihuaZhou/bannerlord`；远端 `main` 核查基线：[`4c155a37aa27ae1245a59f42ce33f9a42d36fdc4`](https://github.com/GuihuaZhou/bannerlord/commit/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4)。
>
> 本文是 V3 实施后的增量修复及替代设计。以本文明确修改的规则覆盖 V3 对应规则，其余已正确实现的功能保留。不是重写 ModifiedArmy，也不是只修日志或只加几个 if。要求在一次施工任务中顺序完成所有可实施阶段，形成真实执行闭环，不以阶段性报告替代实现。禁止未经授权自动提交、推送、部署。

## 0. 施工合同、基线与边界

### 0.1 开工前必须执行

1. 在仓库根目录执行 `git rev-parse --show-toplevel`、`git branch --show-current`、`git rev-parse HEAD`、`git status --short`。核实实际当前源码、分支、用户未提交修改；不得强制 checkout/reset 覆盖用户工作。若本地领先远端基线，按实际代码核对本文差异，不机械复刻历史代码。
2. 阅读根 `AGENTS.md`、`ModifiedArmy/CODE_ORGANIZATION_RULES.md` 以及实际存在的模块/目标目录 `AGENTS.md`，阅读 `file/ModifiedArmy_Clan_Fiscal_and_Military_Management_Codex_Plan_V3.md` 的原有约束及测试。远端此次读取 `ModifiedArmy/AGENTS.md` 返回 404；本地若有必须遵守，若没有记录即可，不虚造内容。
3. 从实际生产调用链、原生反编译 `code/`、真实资源写入点、事件、存档、测试反查差异。下文除特别注明外，运行时代码相对 `ModifiedArmy/ModifiedArmy/`；`code/`、`file/`、`ModifiedArmy/tests/`、`ModifiedArmy/tools/` 为仓库根相对路径。行号仅定位基线，最终以方法名为准。
4. 先确认实际 API 签名及 Harmony 匹配，后编写代码。反编译缺失时用本地已安装游戏 DLL/ILSpy 补查，不能用假 API、假事件或伪造调用绕过。需要补反编译的重点：Army 构造/销毁、DisbandArmyAction、真实军团事件、MobileParty.TotalWage 及取整、正式解散位置选择和资源事件、升级真实入口、BuildingEffectModel 可能的修正。
5. 逐阶段验证。必需门禁失败不推进依赖阶段；独立可实施的阶段仍完成。无游戏环境时区分代码/编译/模型测试与游戏验收，不声称全部运行通过。保留用户既有变更。

### 0.2 用户最终确认的行为

| 项目 | V4 最终规则 |
|---|---|
| 财政预算 | 保持 V3 公式、平滑与真实采样规则 |
| 优化范围 | 整个 AI Clan：主部队、其他野战部队、全部驻军 |
| 算法 | 全 Clan 加权贪心；取消组合穷举、分支定界、局部搜索、第三方求解器 |
| 保护权重 | 主部队 1.5；城镇/城堡驻军 1.5；其他野战 1.0 |
| 兵员质量 | T1/T2/T3/T4/T5/T6 = 10/20/40/65/85/100，复用现有 FieldTroopQualityModel |
| 工资 | 统一实际计算：建筑、总督/带兵 Hero/军需官 Perk、文化、政策、封建免薪及战时倍率 |
| 优化排序 | 加权质量 / 对尚未解决工资缺口的有效节省，低者优先；无收益不作为财务优化 |
| 军事保护 | 不设置新固定最低兵数或新兵种比例；保留现有安全约束；主部队/驻军优先但并非禁止减员 |
| 财政调拨 | 野战→同氏族驻军；目标容量、工资合法且 Clan 净工资下降；优先可节省最多的合法目的地；和平/战争均可 |
| 驻军→驻军 | 本轮不新增运输调拨，不改变已有正常驻军求援/调拨 |
| 即时裁员 | 普通兵合法直接裁减；有可行安置优先安置，但不因在途或失败任务堵住整个优化 |
| 封建兵 | 维持现有征召、免薪、批次、冷却、Hearth、最小批量25；不新增全 Clan 禁征召/额外预测准入/冷却；返乡重征本身不是异常 |
| 主动财政解散 | 仅其他野战；财政优化仍活跃、普通士兵数严格低于编制上限20%、无足够额度及合法补员恢复有效兵力、无高优先级军事任务；每 Clan 同时最多1个（含在途）；无法安置的普通兵允许遣散 |
| 压力滞回 | 实际或七日预测 >100% 启动；已触发后两者均 ≤90% 解除；中间保持状态 |
| 普通门控 | Clan 实际 >80% 关闭付薪招募，Party 实际 >90% 自身额度停止对应招募/升级；既有活动任务与免薪豁免规则保持 |
| 工资硬上限 | 野战6000，驻军4000 |
| 已有部队初始化 | min(硬上限, ceil(实际工资×1.1))；现有迁移、后续分配规则保留 |
| 日常额度增长 | 现有每日最多10%，合法空编零额度启动300；不把 V4 当成新一轮全量额度初始化 |
| 建军 | 固定3000保留；Clan入口及循环提前查余额，正式事务二次校验；不调整金额、不恢复固定50人门槛 |
| Army | CreateArmy入口防重；生命周期诊断；不新增重建冷却，不擅改评分、准入、召集权限、影响力及原生解散规则 |
| 日志 | 玩家所在王国、汉化、关键业务/真实异常、去重、不恢复兵源周报 |

### 0.3 不做的事情

- 不改财政收入支出结构、储备比例/天数、平滑时间常数、招募现金预算结构、工资基础表、XML 战时倍率、军事制度/封邑供养、文化、政治规则、战争倾向、现有野战人数目标、玩家管理、原生逃兵、战后解救俘虏。
- 不因财政不足直接删除所有部队，不自动裁减 Hero，不修改本体非财政解散，不新增兵种配额、保护固定人数、全局优化第三方 DLL、独立财务/任务/资源账本。不得重新启用已经废弃的旧强制和平裁员；仍有效的正常和平复员等非财政行为保留，以实际可达路径为准。
- 不因为 V4 新增压力状态就全量重置旧档工资额度、财政平滑或招募消费账本。不能为了让数值看起来达标而篡改实际工资或虚增预算。
- 运行时资源只有一个权威 owner：Roster、FiefPartyManager、招募预算、绑定 Behavior、正式任务 Behavior、事务 journal。规划可以有瞬时虚拟状态，不得增加平行权威账本。遵守小单位真实提交、可核对的部分成功；禁止新增通用 rollback、反向补偿、失败触发领域冻结。
- 保留 Mod 依赖关系、现有 SaveableTypeDefiner/field IDs、SyncData 键、Harmony 签名/返回语义。新增兼容字段必须有旧档测试，不改动无关模块。

## 1. 基线缺陷证据及修复映射

| ID | 已核查的源码 | 缺陷/已实现情况 | V4 行动 |
|---|---|---|---|
| F01 | `PartyManagement/Finance/Models/ClanMilitaryManagementModel.cs` 171–200；`ForceManagement/Services/WarRestPlanningService.cs` 42–60,264–299 | 工资统计包含驻军，缺口却只按野战工资分摊，可能给低薪主部队分配超过其工资的任务 | 删除 AllocateClanDeficit 路径，真正统一候选池 |
| F02 | `ForceManagement/Models/MilitaryPersonnelOptimizationModel.cs` 74–140,172–310；`FinancialOptimizationExecutionService.cs` 83–118 | 有整数搜索器，但唯一实质调用是单队普通兵即时裁减；固定行为分层 | 原位置替换为轻量贪心、全 Clan 唯一调用 |
| F03 | `FinancialOptimizationExecutionService.cs` 50–69,153–224 | 只要返乡/调拨被批准就跳过即时裁员；解散仅从裁员后进入且未明确保护主部队 | 统一调度、真实剩余缺口、独立解散条件 |
| F04 | `WarRestPolicyModel.cs` 35–82,100–144 | 返乡用基础工资×倍率；调拨用平均工资、只考虑战时、不限制实际普通兵清单 | 改为消费精确全局计划，不独立估算 |
| F05 | `PartyExchangeModel.cs` 91–108,147–203 | V3 已有财政专用硬容量、普通兵数量及4000硬工资检查，但仍用常规 BuildPlan 选兵，不能保证精确清单和财政准入一致 | 保留已实现的财务用途分支，补齐清单、额度/净工资和三层一致性 |
| F06 | `PartyVisitExecutionService.cs` 229–268；`PartyForceTaskPersistence.cs` | Professional 已用 RequestedCount−Progress，Fief 到达重选审批；存档支持9/12/13字段，缺精确清单 | 保留正确 Progress 语义，新增兼容任务数据及重新核验 |
| F07 | `ClanMilitaryManagementModel.cs` 175–183；`ClanFinancialEvaluationService.cs` | 压力仅判断>100%，跌到99%即解除；90%目标无滞回 | 压力状态持久/恢复、正确解除 |
| F08 | `ClanMilitaryFinanceDiagnostics.cs` 137–173；`PartyForceCandidateService.cs` 509–519 | 日志取到错误 Finance 快照，节省目标0/0 | 诊断读取真实批准计划 |
| F09 | `NewPartyWageModel.cs` 127–170,218–237；`code/ExplainedNumber.cs` 82–87,171–200 | Add 修改 BaseNumber，已应用因子的金额被再次乘因子；免薪/战时倍率不精确 | 精确合成最终结果，统一工资接口 |
| F10 | `AiRecruitmentFinancialModel.cs` 66–80；`DefaultAIRecruitmentModel.cs` 191–272；`RecruitmentSimulationState.cs` | 单兵工资只考虑基础及战时倍率，未计建筑和 Perk；模拟状态仅累加近似工资 | 现役 Party 使用虚拟名册真实边际工资；规划中尚无 Party 的路径如实区分 |
| F11 | `PartyCreationCoordinator.cs` 29–55；`HeroSpawnSettlementPatch.cs`；`code/HeroSpawnCampaignBehavior.cs` 194–219 | 正式预留已在兵源地搜索前，但在 Clan 循环及领队/评分之后；重复尝试 | Clan 入口/循环前置，实时余额及正式保留 |
| F12 | `PartyCreationDiagnostics.cs` 189–191 | 非 SpawnReturnedNull 全记绑定失败；工资不足产生黄色误报 | 按实际阶段分类，正常拒绝无 Warn |
| F13 | `Army/Patches/MarshalArmyPatches.cs` 26–62；`MarshalArmyAiBehavior.cs` 80–92,332–340；`code/Kingdom.cs` 957–969；`code/AiPartyThinkBehavior.cs` 133–145 | AI 和 Mod 评分已有 Army 非空检查，最终 CreateArmy 无防重，日志缺解散原因 | 最终入口保护+生命周期证据；不预判循环根因 |
| F14 | `Garrison/Behaviors/GarrisonCaptureSupplyBehavior.cs` 108–138,285–348；`PartyVisitExecutionService.cs` 150–169 | 兵粮双条件结束；同日同 donor 事务ID重复，反复无效审批 | 独立检查兵/粮，按已提交贡献及状态变化重试，稳定幂等步骤 |
| F15 | `Recruitment/Services/GarrisonRecruitmentExecutionService.cs` 149–154,200–205；`GarrisonRecruitFromPrisonersBehavior.cs` 393–412 | dailyLimit 达标 break 后剩余审批未记录；俘虏失败丢原因 | 来源级审批/提交/未执行原因闭环 |
| F16 | `PartySettlementBindingBehavior.cs` 315–410 | 重复/非法/已占用统一 conflicts++，正常易主被误报 | 分类、诊断、检查真实索引一致性 |
| F17 | `PartyExchangeService.cs` 550–585 | Executed 缺映射；成功事务显示审批失败 | 完整结果码映射及日志分级 |

日志事实（此前用户提供日志的观测，不是游戏运行验收）：戴·佛尔坎一支野战工资46、两驻军2504及1512，总4062，预算3204；目标2883，缺口1179。之前有任务申请76人但可用普通兵很少，频繁 NoApprovedCapacity/NoApprovedTroops。阿娜海德在约9.25秒现实时间有7次 CreateArmy 尝试和 ArmyCreated 事件；不能确定期间 Army 是重建、重复入口还是其他状态异常。日志批准0/0 已证实部分为诊断字段错误，不能据此推断真实求解缺口为0。四次兵源审批未提交无拒绝原因也不证明真实兵源丢失。

## 2. 阶段 A：统一工资模型（所有后续决策的前置）

### A1. 实际工资保持本体计算链，修复最终数值合成

相关源文件：`PartyManagement/Finance/Models/NewPartyWageModel.cs`（实际 namespace 为 `ModifiedArmy.Models`）、`FiefWageForecastModel.cs`、`code/DefaultPartyWageModel.cs`、`code/CharacterObject.cs`、`code/ExplainedNumber.cs`。

当前本体 `CharacterObject.TroopWage` 对普通兵调用 active PartyWageModel.GetCharacterWage，Hero 单独计算（2+Level×2，本体另有 ClanLeader 等免除）。`DefaultPartyWageModel.GetTotalWage` 根据传入 roster 汇总，处理城镇/城堡建筑（`Town.AddEffectOfBuildings(GarrisonWageReduction)`）、文化、总督及兵种权重 Perk、野战领队/军需官 Perk、军团/围城/位置等状态及政策。保持全部原生判断，不将所有部队变成统一折扣系数。

`DefaultBuildingTypes.cs` 基础定义：城镇兵营5/10/15%；城堡兵营10/20/30%、城堡管理所10/20/30%，对应日常项目额外5%；`Building.cs` 194–225 使用 active BuildingEffectModel，真实效果可能还有其他 Mod/修正，不能写死15/60。`ExplainedNumber` 因子相加（`BaseNumber*(1+SumOfFactors)`），不是逐一相乘。`Add(value)` 修改 BaseNumber，不能把已折算金额直接 Add 到仍带因子的 ExplainedNumber。

正确合同：

```text
nativeFull = base.GetTotalWage(party, roster)
chargeableRoster = roster - 已验证的免薪普通兵身份/批次数量（Hero永不剔除）
nativeChargeable = base.GetTotalWage(party, chargeableRoster)
W = max(0, nativeChargeable.ResultNumber) × applicableWarMultiplier
```

- 如果无免薪兵，直接使用 nativeFull 为免薪前结果。现有 `GetTotalWage`、`GetTotalWageWithoutFiefExemption`、`GetTotalWageWithExplicitExemptions` 共用同一最终值合成逻辑，不保留三份不同公式。显式免薪路径严格使用传入虚拟免薪表，不读取旧 live 批次覆盖它。
- 保留现有战时适用范围：正式战争中的活跃 LordParty，驻军等不乘战时倍率。`ModuleData/militaryConfig.xml` 当前1.2，代码默认1.5；继续读配置，不硬编码1.2。
- 对 `ExplainedNumber` 的最终值处理：优先利用已核实可构造准确说明的 API，必要时以最终已修正本体结果为新无额外因子的基值，再以真实免薪差/倍率增量合成；或者以 `nativeChargeable` 作为基准构建准确的最终结果和说明。绝不能把 `normalWage*(m−1)` 加到仍有本体因子的原对象 BaseNumber。保留 `includeDescriptions` 的有效本体条目与免薪/战争汉化说明；若无法无损组合本体说明，先验证 Explanation API（`AddFromExplainedNumber` 也会修改基值），采用单独说明合成，不伪造各项金额。UI 说明总和必须与最终结果一致，0工资安全、因子≤−1安全、无 NaN/Inf。禁止仅修正日志而实际支付值未变。
- 免薪表用真实批次及 roster 上界。相同 CharacterObject 下普通/免薪/到期/伤员混合时，虚拟名册必须尊重现有批次身份及伤员规则。`BuildChargeableRoster` 若对伤员保留顺序影响真实本体计费，核实原生和 ledger 约定后统一；不要猜测。
- 用同一个取整入口输出与 `MobileParty.TotalWage` 相同的整数（必须本地反编译确认 TotalWage 的真实 cast/round；不能凭 `RoundedResultNumber` 的名字假设）。保持真实支付 API 仍通过 active model，统一 helper 与七日预测，不在不同路径随意用 floor/ceil/RoundAwayFromZero。若实际使用整数与 UI 有不同取整，明确两者，财政取真实支付口径。

**验收算例：** 基础1000、因子−20%、无免薪，战时倍率1.2，最终960而非928；基础1000、免薪500、因子−20%，和平400而非480、战时480；无因子时与原实现一致。城堡100名T5基础2400、建筑−60%、其他因子0，960；城镇−15%为2040；带总督−10个百分点的城堡为720。均为隔离算例，不代表所有实际城镇。

### A2. 统一真实及七日预测工资接口

继续保留 `FiefWageForecastModel.GetForecastWage7`。增加适量只读重载或内部 helper（具体方法名按现有风格）：输入真实 Party 上下文、虚拟 roster、真实或虚拟封建批次/免薪映射，输出 W0、W7。使用同一工资模型和取整。W7 表示七日后每日工资，不是七日工资总和。

- 当前免薪：remainingDays>0；七日后仍免薪：remainingDays>7；正好第7日到期纳入 W7。已到期不重复计费。当前财政快照使用真实在册批次，不推演将来战斗损失、建筑变化或新总督。W7 冻结当前角色/建筑/战争条件，只推进免薪状态。
- 对任意虚拟操作，先对名册与对应批次做虚拟修改，再计算完整 W0/W7。禁止 `GetCharacterWage×人数×战时倍率` 作为最终工资收益。已有 `GetTotalWageWithExplicitExemptions` 就是复用入口。
- 实际无到期变化时 W0=W7（同口径取整）；同兵种不同批次返乡时只从该批次减员，不把同兵种的其他免薪额度误减。
- 对传入 live Party 不变更任何字段，禁止临时替换真实 roster、Governor、Army、技能、CurrentSettlement 或进入定居点来模拟。虚拟 roster 使用本体 dummy roster；验证 base model 的读取是否存在对实时名册/角色的依赖并记录。

### A3. AI 招募及普通调拨工资估算

改造 `AiRecruitmentFinancialModel.EstimateUnitDailyWage`、`Recruitment/Models/DefaultAIRecruitmentModel.cs`、`RecruitmentSimulationState.cs`、`RecruitmentBudget.cs`、`RecruitmentSubject.cs`、`Fief/Models/PartyData/FiefPartyRecruitment.cs` 及实际消费 `UnitDailyWage`、`GetAffordableCount`、`GetLongTermWage` 的调用点。

当前 `RecruitmentSubject` 已区分 ExistingParty/PlannedLordParty，已有 LiveParty、Leader、Clan、Location、PaymentLimit；`RecruitmentSimulationState` 只有人数和累计工资，`Clone()` 共享 Budget 对象，需核对 Budget 是否只读、分支是否会串改。`DefaultAIRecruitmentModel` 的主路径目前直接调用无 Party 的单位工资接口，即使实际已有驻军也丢掉了上下文。

1. 已有 Party：建立一次独立模拟名册及真实免薪表；逐候选增加具体兵种并用 A2 算边际工资。可先用单兵/小批量工资估算候选数，再对拟批准整批精确复算并按容量/工资/现金/承诺费规则缩量。取整导致单兵0不等于无限招募；用整批总工资及真实预算上限判断。边际费用取 max(0, after−before) 用于消费约束，真实差值用于财政记录。所有后续候选看到前面批准后的模拟名册，不重复占用额度。
2. 已有驻军：必须使用目标驻军真实 Party、Settlement、Governor 和建筑，不再按24作为所有T5单兵成本；正常招募保留原软/硬容量、返回护卫、Hearth、每日配额、现金及 Clan 承诺预算。已有兵员转移不虚构购买支出，财政专用调拨见C。
3. 已有野战：使用实际 leader、有效军需官及当前状态，不能统一按 war multiplier 抹掉 Perk。正常付薪招募依据已批准额度及既有长期开支/承诺口径，按 A2 区分实际和 W7，保持 V3 已确认的80/90门控及购买+30日承诺模型，不以“所有封建兵最终都到期”的长期工资偷偷新增封建征召门槛。对普通付薪费用不要混入免薪封建兵购兵费。核对模拟、执行账本真实消费一致，不重复扣费。
4. **尚未创建的 Party 特例**：`PlannedLordPartySubjectFactory` 有 leader/clan/site/war/assumed size/3000，但没有真实 MobileParty。不得为了读工资创建真实 Party 或修改 Hero 状态。保留已有纯预演接口，优先实现可验证的计划上下文边际估算（以真实本体可访问的适用 Leader/文化/政策等为依据；不假设未来军需官/军团/围城）。无法等价模拟的修正明确用保守近似、标记 `PlannedWageEstimate`，实际创建后在提交初始名册前用真实 Party 复核，报告差异；不承诺预演与实际完全一致，不因此改变固定3000、最低建军人数或创建评分。禁止未核实的 perk 公式复制、伪造 Party。该特例是工程边界，不新增业务门槛。
5. 保留封建兵现有免薪征召豁免，不增加七日预测征召门控或冷却。名册变化后正常财政重评即可；正在进行正式财政解散的队伍不得补员，已有活动减员任务的门控按现有规则继续，不扩大到整个 Clan。
6. 所有预演/UI/询价均纯读，不执行全局优化、不触发真实扣费，不写工资上限；实际提交重新校验。保留现有玩家/特殊势力分支及其他非本次授权的规则。

## 3. 阶段 B：全 Clan 加权贪心与压力管理

### B1. 保留预算、额度初始化和实际/预测输入

`ClanFiscalModel`、`FiscalSmoothingModel`、`ClanMilitaryManagementModel`、`ClanFinancialEvaluationService`、`ClanMilitaryManagementBehavior` 仍是财政/军事管理主体。V3 已有持久化平滑样本及 schemaVersion 2：不重复施工。

```text
Nbar = 首次 Nraw；正常新日 (6*NbarPrev+Nraw)/7
Ebar = 同理；同日重大事件不推进样本
R = max(30000,0.4*G,14*Ebar)
S = max(0,G-R)/30
I = Nbar>=0 ? 0.7*Nbar : 1.5*Nbar
B = floor(max(0,W_at_fiscal+S+I))
F = Nbar>=0 ? 0.1*Nbar*7 : 1.5*Nbar*30
C = 0.1*max(0,G+F-R); P = min(C,max(0,G-R))
```

保持 `G` 真实、`N/E` 每日采样；`W_at_fiscal` 用该次授权采样时真实总工资。兵员裁减后仅更新军事状态，不拿下降后的W与旧N反复重算B形成持续裁员。有效B=0是实际危机，无效财政数据则不得破坏性执行。回收闲置额度只能改变 L，不计入真实工资节省。

`CaptureInputs` 当前已统计 Clan.WarPartyComponents 和 Fiefs 去重（野战及驻军）；保留。战斗中/在途/已开始解散但仍付薪对象必须计入支出，不能为了“不可操作”而从W中排除。已有部队初始化 min(hard,ceil(1.1W0))，正常读档不重置；保留满编回收、每日增长、0启动和原先分配策略，不将1.5优化权重直接替换现有额度增长算法。无损闲置再分配先执行，仍实际超限才进入优化；保护已发生工资、预测及正式预留。检查新捕获驻军和其他合法新增对象沿用现有初始化规则。

### B2. 滞回状态机

建议扩展现有 `ClanMilitaryManagementBehavior` 持久化轻量状态（ClanId→active；局部可用 Party/Settlement 稳定ID→active，复用现有 owner；具体 SyncData 新键遵守兼容约定），运行时计划从真实数据重建。不要为了保存状态而重置 schemaVersion 2 工资迁移。旧档无压力状态时按当前真实 >100% 触发，不将 90–100% 的健康 Clan 擅自置为优化中；若可从真实仍有效的旧财政任务恢复已触发事实则需核验，不能把任意历史任务当证据。

```text
GlobalActiveNext = validFiscal && (previousActive
    ? (W0 > floor(0.9*B) || W7 > floor(0.9*B))
    : (W0 > B || W7 > B))
D0 = active ? max(0,W0-floor(0.9*B)) : 0
D7 = active ? max(0,W7-floor(0.9*B)) : 0
```

实际与预测都必须达标才解除；用 long 乘法避免整数溢出；B=0时 W0=W7=0才安全。无效 fiscal 不清除原 active 事实但暂停破坏性动作。全局压力覆盖局部，重分配后仍有单队 W0 或 W7>L 时保留局部约束；局部同样采用已触发后90%解除，局部任务不得扩大 Clan 全局缺口；局部压力不能让整个 Clan 进入无关裁员。若全局安全而局部安全目标无法同时满足（如已有硬上限/资源保护），报告剩余局部缺口。

门控与压力是不同概念：`RecruitmentBudgetClosed = actual > 80%B`；Party 实际>90%L停止对应普通招募/升级；不能把“已在优化状态”自动解释为整个氏族禁止免薪征召。V4 不新增封建兵征召条件。

### B3. 统一快照及候选构建（纯决策、轻量）

修改/复用 `ForceManagement/Models/MilitaryPersonnelOptimizationModel.cs`，不再保留固定 Layer 或有界搜索、DFS、求解超时最优解等旧实现（测试同步）。允许同域 Contracts/Services 补少量数据结构，不能新建第三财务模型。

每次全局优化建立只读 Clan 快照与临时虚拟状态：

| 数据 | 内容 |
|---|---|
| Clan | stableId、财政revision、预算、W0/W7、两缺口、当前全局/局部状态 |
| Party/驻军 | PartyId/SettlementId、实际名册副本、主部队/驻军身份、权重、W0/W7、工资L和hard、当前与可操作容量、安全状态 |
| 兵员组 | PartyId + CharacterId + 身份(普通/封建) + BatchId(封建)；健康/伤员实际数量及可操作上界；同组不拆为逐个士兵对象 |
| 可执行性 | 安全、本氏族归属、绑定/真实封建来源、目的地、现有容量/护卫/预留、行动状态、真实任务版本 |
| 输出 | planId/修订、每批 actionId、操作类型、精确兵种及批次、源/目的、数量、前后工资及预计净节省、状态/未解决原因 |

`FieldTroopQualityModel.GetTierScore` 现有 T1–6 数值继续用，特殊 Tier 复用原模型的合法映射；不新增战斗力评分。主部队使用 `party.LeaderHero == clan.Leader`，驻军依据 IsGarrison + 所属城镇/城堡；权重整数化可用3与2避免浮点不稳定，展示为1.5/1.0。

候选范围：普通兵裁减（含驻军）、合法野战普通兵转驻军、真实封建批次返乡、必要时触发次要部队主动解散。主部队和驻军都能减员但不整体财政解散。保留现有安全规则，明确区分野战和驻军（现有 `ManagedPartyPolicy.IsModManagedAiParty` 排除驻军，不能用它作为全部候选判定）。驻军处于围城/即时高优先级军事威胁时按已有防御安全规则处理，不新造固定人数保护。不得把正常调出下限机械当成财政裁员最低人数；也不得跳过已有真实安全保护。无现有财政驻军减员入口时新增同域小单位 Service，由实际驻军 roster 权威执行。

### B4. 贪心评分及执行计划（最终算法，不引入搜索器）

核心公式：

```text
WeightedQualityLoss = count × TierScore × PartyWeight
S0 = W0_before − W0_after
S7 = W7_before − W7_after
EffectiveSaving = min(D0,max(0,S0)) + min(D7,max(0,S7))
Score = WeightedQualityLoss / EffectiveSaving
```

说明：`EffectiveSaving` 用于排序，是对当前两缺口的覆盖量之和，不是金币、不作为实际/预测工资合并账本；两个缺口仍独立验收。无对应缺口的收益不参与评分，`EffectiveSaving<=0` 跳过。该取法是为实现用户已确认简化算法而选定的工程细节（未单独要求数学最优）；确定性比较、相同得分按实际/预测缺口覆盖、稳定对象ID/兵种ID/批次ID，避免浮点异常。为保持军事优先级，排序使用**源兵员的加权质量**，即使之后可调拨保留兵员，也不能凭目标权重凭空产生无限调拨收益或让主部队被免费搬空；具体安置方式独立选择。若候选使任一尚未达标指标更差，或令已达标指标再超目标，则拒绝。局部压力另以相应队伍的 L 计算缺口，仍以 Clan 净工资不恶化为约束。

**批量方式：** 以兵种/批次为单位，先计算小批或整组真实工资差（包含当前虚拟快照），得到可比较的每单位收益/得分；选择最低者后计算能覆盖剩余缺口的最小有用数量，受实际可操作数/目标容量限制。不能因为一整组可节省1000、只需100而裁全组。可利用单调段上的二分或有界缩量，若取整/Perk 导致非单调则用简单有限回退及精确复核；不做复杂组合搜索。两缺口不同，不为已经满足的维度单独追加操作。选中兵员后优先尝试合法同 Clan 驻军安置（见C2）；封建兵使用对应返乡；不可安置的普通兵裁减。收益必须按**选中的真实操作**复算，调拨不得使用直接裁员的收益作为最终记账。

```text
OnAuthorizedClanEvaluation(clan):
  capture/validate fiscal and live military inputs
  reclaim/reallocate lawful idle wage limits (no wage saving claimed)
  update global/local hysteresis
  if not pressure: cancel obsolete unstarted fiscal actions; return
  revalidate in-flight plans; keep actual wages until commit
  build one virtual clan state (including outstanding manifests/reservations)
  while remaining relevant deficit > 0 and legal candidates remain:
      rank candidate groups by score on current virtual state
      choose best group; choose legal return/transfer/dismiss method
      determine minimal useful batch within real resource bounds
      simulate exact before/after W0/W7 and capacity/limits
      reject if no improvement; remove exhausted/unchanged invalid candidate
      accept a legal batch into plan; update virtual state and relevant deficits
      stop at target or bounded work/no candidates
  evaluate eligible secondary-party disband independently (C4)
  publish ONE clan plan; execute legal immediate batches and assign routes
  after each real commit re-read authoritative state, keep B frozen
  revalidate rest, stop when target reached; record actual unresolved deficit
```

工程限制：不在所有 Clan 的每小时事件运行全局循环；预算刷新、重大真实事件、任务提交/失效、确定需要的 dirty 处理时运行。对同 revision/名册/安全状态重复请求复用结果；不要把原本纯读取的 UI、升级询价、候选打分变成全图求解。一次最多处理有限兵员组/合法批次；可设内部固定工作量上界（例如依据候选数和实际可处理组数，不新增业务配置），到界如实保留剩余缺口并在下一合法事件继续；记录实际耗时与批次数，测试最大典型 Clan，不承诺未经测量的毫秒值。不要逐个士兵跨全图反复计算工资。

**重要：** 规划预计工资和已实现工资严格区分。不同源可并行提供候选，但同一真实资源只批准一次，目的地容量/工资空间共享扣减；在途预期覆盖可用于避免重复任务，但不得提前写实际额度或把在途任务宣布为节省。即时可行操作不应被一个仅覆盖部分缺口的在途调拨阻塞。若某在途计划能够覆盖全部缺口，等待其合法执行，不为同一缺口重复裁员；若计划失败/失效，根据当前真实状态重排，不机械重试。若在途无法合法执行或不再需要，释放本任务预留及其拥有的移动指令，不影响原生军团/军事 AI。

### B5. 具体接入链路及旧路径退出

- `ClanFinancialEvaluationService.EvaluateCore` 当前142–163仅做 Plan、Apply、budget、log；在安全财政快照与额度/压力确定后，向同域协调入口提交唯一 Clan 优化请求。事件回调仅标 dirty，避免 roster commit→EvaluateCore→再次裁员的递归；现有 pending followup 在 finally 清理第二次回调的代码与注释不完全一致，核实并修复为保留待处理 dirty；最多一次合并非增长 followup，更多留后续确定安全事件。不能因 V4 每批重读再推进 EMA 或重复每日增长。返回给读者最终已重核的有效快照。
- `CampaignRecoveryCoordinator` 已有 Ready barrier，先重建服役索引、绑定、任务、journal，再允许新资源提交。当前 `ClanMilitaryManagementBehavior.Initialize` 在 Loaded/NewGame 遍历 Clan 评估，务必确认 Ready 前只读/非破坏性工作，Ready 后重新取得可信实际名册及免薪批次再执行。不能在 `OnGameLoadFinished` 早期直接遣返/裁员。新增状态按 ClanId 解析并清理销毁对象。
- `WarRestPlanningService.AllocateClanDeficit` 删除；`BuildContext`/`WarRestPolicyModel.Evaluate` 不再单独决定财政人数/平均工资/批次；改为读取统一已批准计划及当前合法性。保留 legacy WarRest intent/存档兼容、真实绑定及源批次查询，不创立平行任务系统。
- `AiForcePlanningBehavior` 491–499 当前每 Party 调 `TryDismissOrdinary`，移除独立裁员入口；该方法可成为按 action manifest 执行的小单位服务，而非自行建立新的节省目标。`PartyForceCandidateService.BuildContext`/`AiForcePlanningModel` 只消费已批准行动或正常招募规划。全局和局部不能同时对同一兵员产生两套优化。
- 运行期 snapshot/plan 缓存按 campaign 生命周期清理；真实任务由现有任务 Behavior 保存，财政状态由现有军事财政 Behavior 保存。全局虚拟计划不用整份序列化；已批准在途行动必要的精确清单、版本、幂等 ID 需要可恢复。见 C5。

## 4. 阶段 C：真实执行闭环（与B一起验收）

### C1. 即时普通兵裁减及封建兵返乡

1. `FinancialOptimizationExecutionService` 只消费 B 已批准的操作，不再独立求解；根据 actionId、实际 Clan、源 Party、身份、兵种和数量重新核验。普通兵可裁数量 = 实际对应兵种数量 − FiefPartyManager 真实服役保护数量，且不得含 Hero。若同兵种有伤员、XP 等，按已有权威名册操作和批次分配规则处理，确切记录健康/伤员人数，避免把伤员减少成负数；不得直接 Clear 全 roster。
2. 为合法驻军实现同样的财政普通兵裁减路径。检查所属 Clan、围城及现有军事安全保护；不经野战 `IsModManagedAiParty` 错误拒绝所有驻军；不得把普通调兵/普通招募入口当作裁员入口。保留玩家/非受管理势力行为。已有 `CanMutate` 只检查军团/战斗/目标/饥饿等部分条件；统一复用 `PartyForceCandidateService.IsProtected` 或相应权威保护判定，补现有逃避/围城保护的缺失，不修改军事行动优先级。不能只靠单个 Army==null 判断。
3. 普通裁员可以在安全野外或驻军内立即真实提交，无需为了裁员强制前往基地；已存在可以合法执行的转移则优先安置相应被选中兵员。已选的兵员无法安置或剩余缺口不能由合法返乡/调拨覆盖时，执行其他合法裁员；不得保留 `if (route.IsApproved) return LosslessRouteAvailable` 这一全局阻断。
4. 封建兵绝不走普通裁员，使用 `FiefPartyManager` 对应真实服役批次返乡路径；仍复用现有绑定互动地点、真实源封邑、原村庄、Hearth、回归及冷却规则，不把互动地点误当原封邑。一个批次里有多个兵种时保存精确批准清单；多个批次分步骤真实提交。免薪期剩余超过7日且无其他真实收益者不作财政返乡候选；≤7日只看预测收益；已经到期可有双收益。实际、预测各自是否改善以 A2 为准。
5. 当前 `WarRestPlanningService.BuildReturnExchangeContext` 已把互动地点与真实来源分开；保留已有正确部分，改为接收 B 已选 action，不再按最新平均工资重选兵种或重定批次。目标封邑易主/被围攻/服役账本变化则重验，安全时继续原合法返乡规则；不能为了完成工资数字删封建服役记录或把其他批次当本次返乡。
6. 每批提交后从真实 roster、实际工资、Fief 记录读取结果。回调/异常可能发生在资源变化后，必须核对实际变化并如实返回 `Committed`/`PartiallyCommitted`/`Rejected`/既有 `RecoveryRequired` 等，不做通用反向补偿，不对未执行剩余重复扣兵。只记录真实完成的数量、工资差、下一步缺口；回调只请求军事重评，不推进财政采样。
7. 封建兵免薪期内返乡后按现有机制再次合法征召不属于 V4 缺陷，不新增独立禁止规则；此前日志中低薪主部队被分配全部财政缺口的问题由全局排序解决。正常补员、和平复员、既有征召冷却等仅审计重复旧财政入口，不改变独立业务。

### C2. 财政性调拨：从野战部队转入同氏族驻军

范围只限野战→同 Clan 驻军，不新增驻军之间运输，不通过其他 Clan 的驻军降低自身工资而转嫁成本。战争与和平都允许，是否节省由实际工资模型决定，不由战时倍率是否>1决定。原有跨 Clan 攻占捐兵、正常补员等用途保持不变。

#### C2.1 目标选择及收益

对于 B 已选的普通兵组，枚举当前合法可达的同 Clan 城镇/城堡驻军，依据 existing settlement/route/owner/safety policy 过滤；核实绑定模型允许财务调拨到非本队绑定的同 Clan 驻军，不把封建兵来源权限扩大到普通兵调拨。本轮允许其他同 Clan 合法驻军作为目的地，不能因此重写永久绑定或解除其他部队占有。若现有 native 任务接口对此有硬性限制，明确适配该财务用途的路由并保留绑定语义。

- 使用实际硬容量、返回护卫/供给队预留、已批准的其他转入行动，不能只看当前裸人数；禁止无意放宽普通非财务用途软容量/调出保护。
- 源普通兵可用数量、目的地容量、4000硬工资上限及实际批准/可合法调拨额度同时约束人数。没有目标驻军或无法确认安全时不虚造 roster；如已有合法建立驻军机制可以复用，先明确时序和容量，不能在规划阶段创建真实驻军。
- 虚拟转移前后同时计算源、目的地 W0/W7：

```text
S0 = (sourceW0Before + destinationW0Before)
   - (sourceW0After  + destinationW0After)
S7 = 同样计算七日预测净变化
```

必须至少改善一个待解缺口，不能恶化其他财政约束；不可用只计算源工资减少的方式夸大收益，也不能计算所有普通兵为免薪。目标驻军建筑和总督 Perk 由 A2 真实模型体现，目标本身必须符合军事需要及现有安全规则，不人为强制全 Clan 士兵搬到城堡。

- 针对同一被选中兵员，优先可提供最大有效工资节省的合法目的地，按真实可批准人数与相应净收益比较；同等收益时优先更安全、距离更短的已有路由，再用 stableId。无须新增距离/权重配置，不新增全图最短路或运输网络。
- 在途仅是预计的安置，不代表财政已经改善。若调拨只有部分可行，剩余选中普通兵可继续贪心评估，不能因存在一个转入计划停止整个氏族优化。

例：100 T5，基础工资24，战时1.2，无 Perk；野战2880→满级城镇2040（节省840）或满级城堡960（节省1920）；和平2400→960也节省1440。若城堡工资额度/容量只容纳10人，不能批准100；实际模拟时不得硬编码上述折扣。若源领队减免使转入目标反而增加净工资，财务用途拒绝，即使目标驻军缺兵。

#### C2.2 精确清单与三层准入一致

`ForceManagement/Contracts/UnifiedForceContracts.cs`、`Models/PartyExchangeModel.cs`、`Services/PartyExchangeService.cs`、`Missions/PartyVisitExecutionService.cs`、`Missions/PartyForceTaskCoordinator.cs`、`Behaviors/AiForcePlanningBehavior.cs`。

- V3 已实现 `Purpose==FinancialOptimization` 时使用未受封建兵保护普通人数及驻军硬容量，执行层也有相应检查；保留并逐项确认。当前 `PartyExchangeModel` 仍走 `RecruitmentModelManager.Model.BuildPlan(destination,candidates)` 选择实际兵种，可能被普通招募工资/软限制拒绝或选出与全局优化不同的兵种。为财务用途传入已批准 manifest（扩展现有合同，不新增第二种事务引擎），用同一财政专用准入检查精确清单；不得重新按普通招募偏好从 roster 全量选兵，不受普通现金购买/招募预算门控（既有士兵调拨不买兵），但仍必须满足合法安全、真实人数、实际/预测工资与容量约束。
- 在**候选构建、路线/任务重验、真实提交**三处复用同一准入规则。实际提交前校验 SourceSnapshot、DestinationSnapshot、身份/批次、同 Clan、位置 `field.CurrentSettlement==destination settlement`、任务版本、源/目标容量和工资、目标非围城、军事状态。规划阶段允许源尚未到达；执行必须到达并安全。原生任务、路线移动的 owner 不变。
- 计划清单的 RequestedCount 与实际普通兵数一致，保留 RequestedCount−Progress 现有正确语义。不得重新使用 Progress 作为初始申请总数。提交时如果资源只剩部分，按真实合法清单减量或取消重新规划，不替换其他未批准兵种；记录批准/提交/未执行人数。
- `PartyExchangeService` 保持现有 operation journal、双向快照校验、资源守恒与小批真实提交机制；财务分支在执行时仍检查实际容量/工资，不得在审批时旁路后执行使用普通 SafeFieldSurplus/SoftCapacity 拒绝。反之，普通捐兵、常规调拨、攻占补给仍使用原规则，财务特权不能泄漏。
- 若目标当前已超工资硬上限、无合法可转入数或计划净收益非正，返回清晰状态，立即交回统一贪心。禁止每次 tick 重新产生同样的76人无效申请。失败状态依据真实原因（如 `NoUnprotectedRegulars`、`NoGarrisonCapacity`、`GarrisonHardWageExceeded`、`NoNetWageSaving`、`HigherPriorityMilitaryTask`），已有 reason code 能表达的优先复用。

### C3. 工资额度同步及执行后再评估

`MilitaryWageAllocationService` 继续是 Mod 工资额度唯一写入 owner。财政优化不是简单改 `PaymentLimit`：必须先真实调整名册，再按新实际/预测工资、批准计划、剩余预算重新分配。任何时点仍在源名册中的在途士兵仍正常计薪。禁止为计划中的未来调拨提前释放源额度、禁止虚增 Clan 预算、禁止用临时极低 PaymentLimit 触发本体逃兵代替裁员。

- 规划时验证转移后存在合法额度配置，源和目的仍满足硬上限及有效工资保护；在 `B` 小于现有总工资的危机下，以真实缺口和净改善为准，不强制先使所有额度和≤B 才能执行减债操作；新动作不得制造目标超额或扩大其他缺口。若需要把源合法闲置额度拨给目标，统一由 `MilitaryWageAllocationService` 规划/应用；预留容量仅限本任务计划层，不复制工资账本。
- 执行后更新真实 `W0/W7` 及 L；回收不再需要的额度，给真正需要的现有主队/驻军进行现有优先分配，再允许正常增长。工资额度回收不是实际节省。保持已批准的3000建军预留和其他合法占用，不双重回收。
- `ClanFinancialEvaluationService.RequestMilitaryEvaluation(...TaskCommitted,false)` 或既有等价入口用于合并重评，保持本次财政 B 冻结。日志显示真实前后 W0/W7/L、Clan总工资及净节省，不能用源队伍单边下降冒充 Clan 净收益。
- 若已达到两安全目标，取消不再需要的未执行操作并释放本任务拥有的资源/移动指令；已经启动正式解散的合法事务按原生生命周期完成，不能把不可逆状态假装取消。若无法达标，记录真实剩余缺口与合法性阻塞，在后续状态改变时再尝试。

### C4. 主动财政解散（仅次要野战部队）

#### C4.1 决策条件

所有条件同时满足：

```text
Managed AI lord party, non-clan-leader-party, active, not already disbanding
Clan.GlobalOptimizationActive == true
party.MemberRoster.TotalRegulars * 5 < party.Party.PartySizeLimit
cannot restore effective strength with current approved/reallocatable lawful wage
  AND actually available lawful recruitment sources under current rules
no higher priority military action, no other active/planned fiscal disband in clan
```

编制上限为有效本体 PartySizeLimit，人数为普通士兵（包括封建兵、伤员，Hero不计入）；上限≤0时不按比例贸然解散。严格低于20%，等于20%不满足。主部队无论工资/兵员规模均不走主动财政解散，驻军永不整体解散。次要部队即使只剩 Hero 也不能无条件解散：如果真实可补员（特别是免薪封建兵），且满足现有准入规则，应保留。当前用户没有规定另一条“有效兵力”固定阈值；实施时用现有 Party 目标和真实合法来源/财务预演，判断是否能恢复到至少上述20%（作为解散阈值的对称检查），而不是另建最低人数配置。可用免薪封建兵必须纳入合法补员能力。该对称阈值是本方案为消除歧义采用的工程口径，不新增第二阈值。

如多个合格对象，按原有 `FieldTroopQualityModel.EvaluateRoster().QualityTotal` 由低到高、再 stableId 选一个。每 Clan 同时最多一个任务，**包含在途未开始和已 StartDisband 的对象**；现有 `FinancialDisbandBehavior.HasActiveForClan` 仅查 `IsDisbanding && IsApproved`，需覆盖在途任务。不能为了释放额度人为裁到20%以下再无条件启动解散；全局贪心真实选择减员，解散为符合条件后独立决策。若压力恢复、工资可重新分配或兵源改善，尚未正式开始的解散必须重新验证、可取消。无需新增解散冷却，既有3000新建门槛和真实财务状态控制重建。

#### C4.2 路线和安置

`FinancialOptimizationExecutionService.TryStartFormalDisband` 当前只从即时裁员不足后进入，要求已位于本队绑定基地、全部普通兵均能安置、驻军工资≤4000等；这使野外候选无法计划，且与“无法安置普通兵允许遣散”不一致。

1. 产生合法的返回安全基地后解散计划，复用现有 `PartyForceTaskCoordinator` 与已有 `FinancialDisbandBehavior` 标记。优先本队绑定己方安全城镇/城堡；若绑定失效，使用原生与现有绑定机制允许的合法处理，不擅自建立跨 Clan 安置。找不到合法目的地或高优先军事事件时延后；不在野外强行删除队伍。
2. 到达时重新验证是否仍符合 C4.1；在正式不可逆 StartDisband 前评估全部兵员和物资的真实合法安置。封建兵使用原来源批次返回；普通兵优先安置到合法驻军（容量、4000硬上限、财政额度），无法安置的普通兵允许按真实裁员机制遣散。取消现有必须安置全部普通兵的过强条件，但不取消 Hero、封建兵及物资安全规则。任何不合法/无法对账的真实封建批次不能假装已返乡；尚未正式启动时应保留队伍并重新规划。
3. 复用 `DisbandPartyAction.StartDisband(party)`，验证原生目标选择、到达/合并/销毁事件顺序及标记持久化。若原生重新选点，按已核实的 native/现有任务接口保持合法目标；禁止手工 DestroyParty/Clear 当作正式财政解散。已真实返乡/转移的资源在正式合并服务中不得重复处理。
4. **不要重复施工 V3 已完成的功能**：`DisbandSettlementCoordinator.HandleFortificationMerge` 26–48 已区分 financial，调用 `HandlePrisoners`、`TransferFoodCargo`，再由 `DisbandSettlementService` 结算；`HandlePrisoners` 103–107 已对财政解散尝试普通俘虏转移，剩余走合法原机制；`TransferFoodCargo` 133–151 已逐项转移 `EquipmentElement` 到驻军真实 ItemRoster。核查这些路径的资源守恒、异常部分成功、事件和最终清空处理；保留正确部分，不再实现一份粮仓或俘虏系统。普通俘虏合法入定居点 PrisonRoster；敌对/非敌对 Hero 俘虏遵守原规则，容量外剩余按原合法处理并记录，不双卖；粮食不写民用 FoodStocks。非粮食物资/金币/牲畜按现有合法路径，不凭空兑换，不擅自改变所有普通解散处理。
5. `DisbandSettlementService` 若仍通过普通 BuildPlan 选兵/受普通预算门控而误拒财政已批准的安置，复用 C2 财务精确准入，避免正常招募门把已有士兵当成新购买兵。最终 `MemberRoster.Clear()` 只能沿原生正式合并流程对真实剩余已结算对象执行，记录明确无法安置而遣散的普通兵；不能悄然清掉未核实 Hero、封建身份。检查 `TransferHeroes`、正式销毁及 `ApplyInfluence` 的真实语义，避免重复结算或不必要的奖励变更；不改变普通解散的影响力等现有机制。
6. `FinancialDisbandBehavior` 原 `_approved` (`modifiedarmy_financial_disband_v1`) 保存正式财政解散标记，`OnLoaded` 清理非 IsDisbanding 项；不要把在途审批写入这个标记后被加载清理。使用现有任务保存方式保存未开始任务，正式启动后才批准/标记，恢复时合并判断。`OnDisbanded`/Destroyed 清理生命周期并请求 Clan 工资重评；任务不再补员，正式解除绑定和原生 Hero 生命周期保持不变。

### C5. 任务持久化、幂等及重新规划

- 当前 `PartyForceTaskPersistence` 支持9/12/13字段分隔记录，RequestedCount 已追加为第13字段。若需新增 actionId、精确 manifest、用途/步骤等，采用可版本化的兼容尾字段或同 owner 的兼容扩展；不得改变现有字段索引/enum 数值、已有 `SyncData` 键。只有在任务仍有效时恢复；旧 WarRest 无精确清单者不直接按旧人数执行，加载完成后从真实财政/兵员重新批准。已提交操作通过 journal 去重，不回放旧动作。
- 既有 `PartyVisitExecutionService.BuildOperationId` 使用任务标识/步骤；审计 `TaskId`、Version、Progress、`UsesLegacyOperationId` 与 `TransferOperationJournalBehavior` 的合同。每个真正独立的精确小批有稳定 operationId；重试同一次提交使用同ID，成功后下一合法步骤用新ID；绝不使用每次 Tick 随机GUID绕过幂等。保存/恢复之后同一步不重复扣兵。
- 所有目标重新校验必须读取统一批准计划，旧 `WarRestPolicyModel.Evaluate` 不能在到达时独立重新产生未经全局批准的另一批；状态变化后由协调器重排。已执行部分以真实结果更新 Progress/剩余清单，拒绝、取消、部分成功分别记录；普通任务 owner 与军团/原生避险优先级保持不变。
- 计划/任务保留必要的真实源和目标预留；预留不直接修改真实人数或工资。两支野战同时转向同一驻军，容量/工资只可被占用一次；任务取消/目标变化释放其未执行部分。读档后依据真实剩余清单重建，不保存冗余虚拟 Clan 名册。若旧存档的任务已失效，不能在恢复过程中为了“修复”而擅自移动真实士兵。

## 5. 阶段 D：AI 新建 MobileParty 的 Clan 级财政前置

### D1. 实际路径与实现

`code/HeroSpawnCampaignBehavior.cs:194–219`：`ConsiderSpawningLordParties(Clan,bool)` 先算上限与现有数，再循环 `GetBestAvailableCommander(clan)`，`CalculateScoreToCreateParty`、Hero综合评分>100才 `SpawnLordParty`，成功再给初始物品。`Recruitment/Patches/HeroSpawnSettlementPatch.cs` 已有 SpawnLordParty Prefix 和 ConsiderSpawningLordParties 诊断 Transpiler。`PartyManagement/Services/PartyCreationCoordinator.cs` 已在 `FindEligibleBase` 前执行 `TryReserveCreation`，但为时已晚：原生已遍历 Hero 及评分。

1. 为 `ConsiderSpawningLordParties(Clan,bool)` 增加最小 Prefix，仅现有统一军力管理范围内的 AI Clan 生效，复用 `ClanFinancialEvaluationService.IsManagedClan`、`ManagedPartyPolicy` 的实际交集；玩家、小势力、叛军等保持现有边界，核实 Clan predicate 与领队 predicate 不一致时的处理，不误跳过 native 非管理路径。
2. 复用 `MilitaryWageAllocationService` / `ClanFinancialEvaluationService.GetUnallocatedWageBudget` 的正式口径：有效预算减已批准额度及未转换预留。小于3000（常量 `NewPartyInitialWageLimit`）直接 Prefix return false，跳过整个本体 ConsiderSpawningLordParties；等于3000允许。前置是纯查询，不创建任务、不求解、不正式扣额度。快照缺失/无效按现有正式预留的拒绝口径处理并由合法财政初始化补齐，不能在查询时为建军刷新整图。
3. 每轮本体循环在寻找 Hero 前再次检查同一条件，余额不足直接 break。优先在现有 `ClanPartySpawnLimitTracePatch` 的精确 Transpiler 中插入与实际循环控制流匹配的轻量 gate，保留原生数量、领队、综合评分、SpawnLordParty、初始物品调用；不要另写整份本体逻辑或把所有原生评分复制一遍。匹配唯一方法、循环 header/end、正确分支/栈及 IL labels/exception blocks，失败时保留本体 IL、入口 Prefix 与正式事务防护，打印一次可定位系统诊断并标记该循环功能未通过；不能用不精确匹配宣告完成。亦可在已核实 native 循环等价的 hook 处实现 break，但不能将正常拒绝误用作假 Hero 或在低额度时遍历所有 Hero。
4. `PartyCreationCoordinator.TryCreateManagedLordParty` 保留正式 `TryReserveCreation`、兵源地检查、预留/commit binding、ConvertCreation、实际入城与初始招募顺序。3000是固定工资额度，不是购兵金币/最低人数。失败释放真实预留，成功转换只一次。审查预留作用域：现有部分查找异常路径与 selectedToken 取消异常可能漏工资预留，应使用覆盖完整事务的可靠 finally（保持原有恢复合同，不新增业务 rollback）；只释放本次拥有的 token。
5. 确保成功 ConvertCreation 后的3000立即可被**同一次原生循环下一轮**的余额查询看到：现有 `GetUnallocatedWageBudget` 读取当前 plan allocations，而 `GetReserved` 排除 Converted；若新 Party 已写入 PaymentLimit 但 plan 尚未重建，可能形成瞬时漏计。核实并在既有 owner 内解决，例如余额只读时使用真实现存已分配 L（与已批准 plan/现有驻军等合法对象同口径）及尚未转换 token，或在成功正式转换完成后同步更新军事快照，再查询；不能将已转换 token 与真实新队额度重复扣减。选择最小可靠方式，不能在普通 getter 调全局求解，也不改变已批准额度的实际分配策略。失败清理后的余额也必须正确。
6. 本轮**不调整正式3000预留准入策略**。现有正式路径如果只允许未分配余额则保持；不借此新增为建军回收额度、裁兵或改变氏族财务分配的策略。若本地领先版本已有合法闲置回收，则前置与其同口径、保持原合法约束，禁止为了建军裁兵。额度初始化、主部队权重、原生评分和兵源绑定均不因本阶段变化。

验收：Clan可用7500，有3个空位且连续成功，第一轮7500、第二4500、第三1500直接停止；小于3000时 `GetBestAvailableCommander`/score/FindEligibleBase/正式预留均不被调用；工资不足在普通游戏不产生任何黄色警告。直接调用 SpawnLordParty 或同 tick 余额变化仍有正式校验。验证原生非管理势力与新游戏路径不变，不恢复已移除的50人最低建军门槛。

### D2. 日志与清理

`PartyCreationDiagnostics.Failed(leader,attempt,reason)` 当前除了 SpawnReturnedNull 一律用 BindingText，必须按真实阶段选择文本与严重级别。`MilitaryWageAllocationService.TryReserveCreation` 的正常不足、`ClanMilitaryFinanceDiagnostics.LogCreationRejected` 的常规不足不作为 Warn，不显示屏幕。

| 事件 | 行为 |
|---|---|
| Clan工资额度不足3000、已达数量上限、没有Hero、评分不足 | 不打印，不产生 attempt 及失败警告 |
| 正常基地选择/预留/预演不通过、目标低于实际合法要求 | 不打印常规 Warn；常规不输出，必要受控测试可用内存计数/专门诊断 |
| 正式创建事务已批准后绑定提交失败 | Warn，真实 `BindingCommitRejected`，含对象及 attemptId |
| 正式工资转换失败 | Warn/异常 Error，明确工资转换而非绑定失败 |
| SpawnReturnedNull/真实异常、清理异常 | 按实际异常 Error，阶段和原因真实 |
| 成功创建 | Info 一条，领队、Clan、基地、实际兵员、工资额度；不重复打印每个预留步骤 |

保留开发测试可验证的计数/异常日志；禁止为“解决刷屏”把真实错误一起隐藏。状态/等级变化应可核查。

## 6. 阶段 E：Army 重复创建防护与生命周期诊断

### E1. 证据与边界

- `Army/Behaviors/MarshalArmyAiBehavior.OnAiHourlyTick` 80–92 已检查 party.Army!=null，不重复添加相同的保护；`code/AiPartyThinkBehavior.cs:138–145` 本体也检查 Army==null；但 `code/Kingdom.cs:957–969` 构造 Army、Gather、OnArmyCreated，未再次检查已有 Army。`Army/Patches/MarshalArmyPatches.RequireMarshalForArmy` 仅权限保护，统治者早期 return true，缺最后防线。
- 之前日志七次 ArmyCreated 表明重复创建事件，不足以证明引用为何为空。`AiPartyThinkBehavior` 134–137 可由非军事行为主动解散，创建后重建循环只是待验证假设；不把假设写成已定位根因。

### E2. 最终入口

在现有 `Kingdom.CreateArmy` Prefix 中先取得真实领队/实际领队 Party，保留全部原有权限规则（统治者、大元帅及无大元帅的 native 条件），检查必须覆盖早期允许分支。对已有 Army 的领队拒绝再次创建，包含正在领导或附属于其他 Army；避免空引用、无效领队及已失效 Party；针对 null/非法调用保留原生合法错误语义，不把玩家正常手动创建或正在加入军团的其他调用路径误认为重复。

核实实际本体方法签名：`CreateArmy(Hero, Settlement, Army.ArmyTypes, MBReadOnlyList<MobileParty> partiesToCallToArmy = null)`，现有 Harmony target/参数绑定是否唯一，不猜新 overload。必要时在实际同一次 CreateArmy 尚在执行期间用临时调用 scope 防重入（仅同步重入防护，不是重建冷却），确保异常/return 清理，按现有 owner/lifecycle scope 实现；不增加基于天数或秒数的重建限制。正常拒绝不打印 Warn/屏幕；受控状态变化 Debug 可说明 `AlreadyLeadingArmy`/`AttachedToArmy`。

### E3. 生命周期日志（不是改本体军事策略）

1. 保留 `OnArmyCreated` 真实事件订阅；核实 native Army 对象实际身份（若无稳定 StringId，使用 campaign runtime 唯一诊断序号与对象引用映射，只作诊断，不写业务存档）。创建时记录领队/Clan/Kingdom、真实 target、Army type、Army标识、实际部队数、影响力前后、游戏时间；`CreateArmy` 调用与事件可关联同 attempt/trace，避免重复 Info。
2. 本地补读 `Army.cs`、`DisbandArmyAction`、`CampaignEvents`/Dispatcher，选择真实解散事件或精确 Harmony 观察点获取原因（不能凭猜测 API 名）；记录对应 Army 标识、领队、目标、创建至解散的游戏时间、解散原因/调用来源、部队数、必要时影响力。如果原生只能提供 Unknown，明确 `Unknown` 并提供实际调用点/受控调试上下文，不伪造细分原因。
3. 保留现有军团目标评分、`WillGatherAnArmy`、影响力消耗、候选数、权限、本体解散行为。`MarshalArmyAiBehavior` 的目标去重不能作为每次重新评分的证据；诊断仅在玩家所在王国、生命周期关键事件/实质状态变化打印，不恢复全图目标评分刷屏。保留其他已实现的 Army 权限和跨模块 provider 合同。
4. 下一轮游戏实测如出现同一领队七次事件，必须能区分：同一对象重复事件、已有 Army 再进 CreateArmy 被拒、不同 Army 创建/正常解散、创建后无有效 Army 引用；如仍是异常解散/重建循环，记录根因和后续修复建议。本轮用户未授权修改评分/解散/冷却，所以不能为了“完全修好”强行修改这些行为，也不能宣称已解决尚未观察的循环。完成入口防护及日志后，该循环根因仍为独立运行验收项。

## 7. 阶段 F：攻占驻军补充、兵源审批及绑定

### F1. 攻占后补充驻军 — 独立兵/粮、状态驱动、幂等

相关：`Garrison/Behaviors/GarrisonCaptureSupplyBehavior.cs`（三个触发入口 AfterSiegeCompleted、SettlementEntered、HourlyTick）、`ForceManagement/Missions/PartyVisitExecutionService.ExecuteCaptureContribution`、`CaptureContributionAllocationModel`、`GarrisonTransferPolicyModel`、`PartyExchangeService`、`TransferOperationJournalBehavior`。

当前任务 `_pendingCaptures` 保存 Settlement→capturing leader，`CompletePendingCaptureIfEstablished` 要兵和粮同时达标；每小时遍历 donor 并以 `capture-army:{partyId}:{settlementId}:{day}` 为操作ID。保留既有初始驻军/军粮目标与贡献分配，不调整捕获城市/城堡的兵员目标数，也不修改原捐兵安全余量。

- 兵与粮分别计算实时缺口，兵已达标时跳过兵员审批，粮达标时跳过粮食调拨。目标未满足但现有 donor 无合法可贡献兵/粮，则保持等待，不重复提交完全相同的无效事务。可用轻量状态签名记录当前 capture、目标缺口、owner、安全/围城状态、可用 donor roster/普通保护量、目标容量、当期贡献余量及粮库存；仅实质变化或合法既有重试条件满足时重试对应资源。不要将普通兵源变化、军团成员进入定居点、容量变化后的新合法贡献一律禁止。完成一个资源不强制将其“永远完成”：任务仍活跃时如真实目标又缺口，允许合法再评估，不能重复执行已提交贡献。
- 每个攻占任务要区分真实 capture 生命周期和实际 Army 身份（同一 Hero 解散后再建的新 Army 不能继续旧 capture permit）；若 Army 解散、失效、城归属改变或实际已离开不再合法贡献则结束对应任务并清理诊断。对旧存档 `_pendingCaptures` 兼容读取，无法证明是原捕获 Army 时从真实合法状态重验，不能将新 Army 当旧任务。保留 `IsCapturingArmyLeader` 只读查询、不消耗 permit 语义。
- 修正操作ID：不要单独用 campaign day 或每次随机GUID。建议沿现有 owner 扩展稳定 captureId、donor、step，独立合法新增贡献才分配下一步骤；同一批重试必须使用同一ID。已提交人数和真实 journal 是幂等依据；未成功的相同状态不反复发送；partial 提交只按实际数更新剩余贡献。捕获同一 settlement 的新生命周期应获得新 captureId，保存/恢复时延续同一任务步骤；用现有 SyncData owner 的兼容数据，避免平行资源账本。
- 每个 donor 实际贡献仍受 `GetAllowedCaptureContributionCount` 和 `CaptureContributionAllocationModel.Allocate` 的现有合法规则、驻军真实容量、现有封建保护，不能以本轮财务调拨特权绕过正常攻占捐兵。保留军粮独立仓 `ItemRoster` 的真实物资守恒。
- 日志：注册/实际有效贡献/任务结束记录一次，重复同原因只状态变化；0/0且无可行贡献不重复 Warn/Debug。保存结束状态不回放已完成批次。测试同日成功一次、同日资源变化后新的合法贡献、同日无变化重试、部分提交及存档恢复等。

### F2. 驻军职业兵/俘虏统一招募结果

`Recruitment/Services/GarrisonRecruitmentExecutionService.ExecuteDetailed` 当前达到 dailyLimit 后直接 break，未进入执行的后续职业兵审批缺少失败原因；俘虏 TryCommit false 分支丢弃 reason；外层 `GarrisonRecruitFromPrisonersBehavior.ExecuteUnifiedPlan` 将无提交/无原因视为 `ApprovedWithoutCommitOrRejection`。

- 保留原有候选优先排序、共享每日配额及真实职业兵/俘虏资源 owner。完善 `GarrisonRecruitmentExecutionResult` 的来源级统计（approved/attempted/committed/unexecuted/reason；可复用现有结构，不必新建每候选日志）。达到配额后，将剩余已批准候选标明 `DailyQuotaExhausted`（按来源/聚合统计，不额外调用提交）；候选没有批准数时不要把它当执行异常。区分全部模型审批总数和当前可执行/实际提交数。
- 捕获俘虏提交失败返回的真实 reason，未知 reason 仅用明确 `SourceCommitRejected` 等准确兜底，不声称发生数据丢失。工资、Hearth、兵源或资源在提交期间变化时，保留实际批准/实际提交、部分成功原因。资源消耗/工资预算扣费真实异常依权威结果核查；已加入名册却财政扣费失败，记录真实部分结果与原因，不能只显示0提交；不新增未经授权 rollback/资源补偿。
- 外层根据职业兵来源级未执行原因判断严重级别，而不是共用首个其他来源的失败原因。正常配额/容量/兵源缺失属于预期结果，不打印 Warn（普通不输出或受控 Debug）；审批>0且确实无任何执行/拒绝/终止记录才是真实诊断异常。

验收例：每日2，优先俘虏2、后职业兵1，实际俘虏2职业0，职业未执行原因 `DailyQuotaExhausted`，无黄色/异常；俘虏真实失败、职业继续成功时分别统计；资源提交失败前/后异常、共享 quota 不超限、源/目的实际守恒；不重新排序招募模型或提高每日配额。

### F3. 部队绑定正常失效与实际冲突

`PartyManagement/Bindings/PartySettlementBindingBehavior.RevalidateAndRebuildIndexes` 315–387，`ValidateSlot` 389–410；目前 duplicate、illegal、unavailable 均 `conflicts++`。保留现有绑定 owner、合法性、恢复顺序及 secondary legacy 兼容处理，不改每个 Party 的基地数量、不放开封建来源争用。

- 分类：正常失效（易主、不可用/不存在、部队已不合法等按具体实际原因）、重复主/次槽位、真实其他 Party 争用、真实服役来源冲突、legacy secondary 隔离、恢复成功、无可用基地。不要把所有 `IsAvailable==false` 都猜作别的 Party 重复绑定；区分 pending reservation、服役账本和 reverse index 的实际拒绝原因。
- `ValidateSlot` 输出实际 Party/Hero/Clan、Settlement、slot、owner/reason（ID作辅助），正常失效清除及现有重新分配，不 Warn；真实重复/所有权不一致需一次可行动 Warn。`LogRecovery` 不把正常失效记作 conflict，不把重复重建次数当新的冲突；只在实质异常/恢复变化或合法生命周期汇总时记录。不能为了压日志删除正常恢复逻辑或强制覆盖已有 owner。
- 对账 `_records` 与 `_settlementOwners`；每合法槽唯一、reverse index 对应正向合法记录、无 stale reservation；恢复过程本来清理 `_reservations`，须确认只在合法恢复边界或不会误释放在途建军事务。恢复无资源移动。若发现已有无效绑定留下重复索引，按现有真实修复规则处理并记录实际结果，禁止擅自移动 Fief 批次。

### F4. 统一调兵成功原因汉化

`ForceManagement/Services/PartyExchangeService.GetReasonText` 550–585 缺 `Executed` 分支；新增对应本体/Mod现有成功 text key 或新增英/中一致 key，明确“执行成功”。`Committed` 不得显示审批未通过；`PartiallyCommitted` 有实际数量并附未执行原因，`Rejected` 真实拒绝；未知原因以中性“原因代码：{REASON_CODE}”而非所有结果都落到“审批失败”。审计 `PartyExchangeModel` 与 runner 两层是否重复打印同一事务，正常预演不输出最终执行日志。常规拒绝无需 Warn，资源不一致/真实异常仍可定位。

## 8. 阶段 G：日志与汉化（各阶段随改随验证，最终统一审计）

遵循根 AGENTS 日志等级及共享 `RecruitmentLogFilter`；频繁 AI 诊断仅玩家所在王国，玩家无王国时抑制。系统级配置/补丁匹配错误按规范保留，不隐藏真正异常。日志不读取即变更状态、不反复调用财政计算。中文只在 localization XML，C# 英文 base text/stable reason code，所有可显示文本汉化，placeholder parity。现有资源 `ModuleData/submodule_strings.xml`、`ModuleData/Languages/CNs/modifiedarmy-zho-CN.xml`（实际键位置以仓库为准）。不恢复兵源周报。

### G1. 财政关键日志合同

`ClanMilitaryFinanceDiagnostics`、`ClanFinancialEvaluationService.LogOptimizationTransition`、各真实任务执行诊断。特别修复：

- `LogOptimizationPlan` 当前从 `PartyForceCandidateService.GetFinance` 未初始化字段读0/0。直接读统一批准计划/真实 action 的 D0,D7，区分 Clan 全局与局部，不再为日志拼另一份 Finance 快照。
- `LogImmediateOptimization` 提前 `UnsafeImmediateMutation`/`LosslessRouteAvailable` 返回时字段默认为0，不能当真实剩余目标。所有已进入财政计划的结果都填明确 original/remaining，尚未评估用缺省/Unknown而非0；取消旧全局阻断后以实际 action 状态输出。
- `LogDailySummary`/`LogAllocationChanges` 按现有门控与 V3 降噪原则修复，不必每个日Tick打印所有健康 Clan，不打印微小不重要额度变化；对优化状态开始/结束、真实大额/关键分配变化及实际动作保留诊断。不能删除用于审计财政公式的全部关键字段；需要详细采样时使用现有受控 DetailedDiagnostics 设置，而非新增游戏业务配置。

建议日志格式（下列为字段合同，实际须英/中本地化，示例数字不代表实测）：

```text
[财政优化] 戴·佛尔坎：范围=Global，状态=Started，实际/预测=4062/4065，预算=3204，安全目标=2883，缺口=1179/1182，金币/储备/平滑净收入=...，财政修订=...
[优化方案] 戴·佛尔坎：计划=...，主部队/驻军/其他野战候选=...，预计即时节省=...，在途预计=...，未覆盖缺口=...，原因=...
[优化执行] 埃卡尔（戴·佛尔坎）：动作=ReturnFief/Dismiss/Transfer/Disband，兵种/批次=...，源/目标=...，请求/批准/实际=...，真实W0/W7前后=...，额度前后=...，状态/原因=...，任务/事务=...
[优化结算] 戴·佛尔坎：真实W0/W7=...，目标=...，在途未实现=...，未解决缺口=...，状态=Completed/Partial/Waiting，阻塞原因=...
```

其中 `Completed` 必须真实两目标都达标（局部另按相应 L），预计在途达标不能冒充完成；若仅额度变化，日志不说“节省真实工资”。关键动作含人名/城名及 Clan，内部ID二级。`PlanId`/`ActionId` 用于关联，不是去重唯一条件；重复拒绝按 campaign+对象+业务动作+原因/关键状态变化去重，避免每日新 taskId/guid 绕过去重。真实成功每次实际事务只一次，真实异常按重要性记录。

### G2. 其他日志验收

| 业务 | 常态 | 真实成功/状态改变 | 异常 |
|---|---|---|---|
| Clan 建军 | 余额/评分/来源拒绝不打印 | 创建成功 Info | 正式 binding/wage commit 失败 Warn，异常 Error |
| Army | 重复拒绝不刷屏 | 创建/解散生命周期 Info | 真实不一致 Warn/Error，带真实身份 |
| 攻占驻军 | 无资源/重复状态不打印 | 贡献/结束一次 | 真实资源冲突/异常 |
| 财政调拨 | 普通不可行不 Warn | 实际调拨、部分成功及剩余 | 不一致/异常有上下文 |
| 兵源招募 | quota/容量/无来源正常 | 真实关键结算按现有级别 | 确实无法解释的提交状态 |
| 部队绑定 | 易主失效正常 | 恢复/真正变动汇总 | 重复争用、真实索引不一致 |

屏幕级别信息用真实 localized TextObject，不硬编码汉字。文件 Debug 不要求常态输出大量日志。新增键同时 base/CNs，检查变量名一一对应。对已经存在且正确的日志，不为重命名而大量新增 XML 键。

## 9. 施工顺序、文件责任与交付门禁

### 9.1 阶段顺序（连续完成，不要求用户逐阶段再确认）

| 阶段 | 关键修改 | 必须先验证 |
|---|---|---|
| A | 工资最终值、虚拟名册、真实/七日预测、招募估算 | 实际工资与建筑/Perk算例、取整、纯读模拟 |
| B | 全局贪心候选、状态滞回、唯一 Clan 请求、既有预算保持 | 真实生产模型单测、全部候选含驻军、无无效重复动作 |
| C | 即时裁员、返乡、财政调拨、额度同步、解散、存档 | 真实调用链接通、清单、三层准入、资源与任务幂等 |
| D | 建军前置及循环退出、正式事务与错误分类 | 7500/3空位测试、转换实时可见、非管理 native 路径 |
| E | Army 入口防护、创建/解散诊断 | native API/事件签名、重复创建被拒、正常重建不受阻 |
| F | 攻占驻军、兵源审批、绑定、调兵文案 | 现有业务保留、幂等和明确终止原因 |
| G | 所有日志与汉化、回归和发布检查 | 关键日志、去重、真实异常及全部适用测试 |

B 与 C 为同一完整业务交付，不允许只交付新求解器却不接真实执行。开发过程中保持可编译的中间状态，不能让旧裁员路径和新全局执行同时生效。阶段 A–C 是相互依赖的关键路径；D/E/F 中独立工作遇 A/C 的游戏验证阻塞仍可完成代码和适用测试，但必须明确整体运行验收未完成。

### 9.2 主要文件清单（不是必须新增文件的清单）

- 工资及财政：`PartyManagement/Finance/Models/{NewPartyWageModel,FiefWageForecastModel,AiRecruitmentFinancialModel,ClanMilitaryManagementModel,ClanFiscalModel,FiscalSmoothingModel}.cs`；`Contracts/ClanMilitaryManagementContracts.cs`；`Services/{ClanFinancialEvaluationService,MilitaryWageAllocationService}.cs`；`Behaviors/ClanMilitaryManagementBehavior.cs`；`Diagnostics/ClanMilitaryFinanceDiagnostics.cs`。财政公式及平滑类优先回归验证而不是重写。
- 全局与执行：`ForceManagement/Models/{MilitaryPersonnelOptimizationModel,WarRestPolicyModel,AiForcePlanningModel,PartyExchangeModel,FieldTroopQualityModel}.cs`；`ForceManagement/Services/{WarRestPlanningService,FinancialOptimizationExecutionService,PartyForceCandidateService,PartyExchangeService,DisbandSettlementService,DisbandSettlementCoordinator,ForceManagementFacade}.cs`；`ForceManagement/Contracts/UnifiedForceContracts.cs`；`ForceManagement/Missions/{PartyForceTaskCoordinator,PartyVisitExecutionService,PartyForceTaskPersistence}.cs`；`ForceManagement/Behaviors/{AiForcePlanningBehavior,FinancialDisbandBehavior,CampaignRecoveryCoordinator,TransferOperationJournalBehavior}.cs`。只改受影响的业务方法，不能为重命名而移动整域。
- 招募及升级：`Recruitment/Models/{DefaultAIRecruitmentModel,RecruitmentSimulationState,RecruitmentSubject,RecruitmentBudget}.cs`；`Recruitment/Finance/ClanRecruitmentBudgetManager.cs`；`Fief/Models/PartyData/FiefPartyRecruitment.cs`；`Fief/Models/FiefPartyManager.cs`；`PartyManagement/Models/NewPartyTroopUpgradeModel.cs`。服役权威 owner 保持，升级真实准入只审计/修复本轮一致性所需，不变更合法 XP 成本。
- 建军：`Recruitment/Patches/HeroSpawnSettlementPatch.cs`、`PartyManagement/Services/{PartyCreationCoordinator,PlannedLordPartySubjectFactory,InitialPartyMobilizationPlanner,InitialPartyMobilizationCommitter}.cs`、`PartyManagement/Diagnostics/{PartyCreationDiagnostics,PartyCreationDryRunDiagnostics}.cs`。
- Army：`Army/Patches/MarshalArmyPatches.cs`、`Army/Behaviors/MarshalArmyAiBehavior.cs`、`Army/Diagnostics/` 现有诊断 helper；必要时新增同域精确生命周期观察 Patch/Service；不新增跨模块依赖。
- 其他：`Garrison/Behaviors/GarrisonCaptureSupplyBehavior.cs`、`Recruitment/Services/GarrisonRecruitmentExecutionService.cs`、`Recruitment/Behaviors/GarrisonRecruitFromPrisonersBehavior.cs`、`PartyManagement/Bindings/PartySettlementBindingBehavior.cs` 及各域诊断。
- Localization：`ModuleData/submodule_strings.xml`、`ModuleData/Languages/CNs/modifiedarmy-zho-CN.xml`。`ModuleData/militaryConfig.xml` 本轮不新增业务参数、不改现有 WarWageMultiplier=1.2。
- 测试：`ModifiedArmy/tests/ModifiedArmy.BehaviorTests/{Program.cs,ModifiedArmy.BehaviorTests.csproj}`、`ModifiedArmy/tools/Test-ClanMilitaryManagement.ps1` 以及现有发布检查。新/改文件头与关键 API XML docs 按 AGENTS。

### 9.3 明确退出的旧机制

必须通过搜索和真实调用链证明：旧 `AllocateClanDeficit`、每队自行执行财政裁员、固定行为 Layer 求解、平均工资财务转移、旧 `LosslessRouteAvailable` 全阻断、日志另构0/0快照不再进入生产财政路径。V3 中已修改的财务用途容量、RequestedCount、俘虏/粮食安置等不是待重新实现项目；仅补齐实际缺口。删除无引用旧搜索器 helper/纯模型合同及过时测试；兼容存档读取、仍有效的普通军事用途不删。V3 的“最弱部队可以是主队”“无固定解散阈值”“组合搜索/质量双目标”对应规则及测试以V4明确替换，不保留相互冲突的期望。

## 10. 验收用例（至少覆盖全部本轮核心行为）

以下数据均为可控测试输入；实际运行用真实游戏模型及名册验证。生产纯模型测试可注入明确的虚拟工资计算/合法性输入，但不得以假实现代替真实服务验证。每条测试记录输入、预期、实际、PASS/FAIL/BLOCKED、日志/证据。已有V3兼容用例继续执行；与V4冲突的期望明确替换，不为让测试通过删除有效覆盖。

### 10.1 工资、预算、招募与压力

| ID | 输入/场景 | 必须符合 |
|---|---|---|
| A01 | 原生修正后800、战时1.2 | 最终960；本体因子不会二次折扣增量 |
| A02 | 基础1000、免薪500、因子−20% | 当前和平400、战时480；免薪到期后预测正确 |
| A03 | 100T5、城镇满级兵营、无其他减免 | 基础2400，实际2040；模拟同真实模型 |
| A04 | 100T5、城堡两满级建筑、无其他减免 | 实际960；若额外−10个百分点720；实际 active BuildingEffectModel 如有其他修正以真实值为准 |
| A05 | 两个 Hero 不同领队/军需官Perk，同名册 | 不同实际工资，招募/裁员预测跟随真实差值 |
| A06 | 已有城堡余额1000，T5，−60%，无其他约束 | 可容纳约104名；真实取整及整批门控一致，不固定按41人 |
| A07 | 兵种混合、免薪及到期批次、伤员、Hero、0工资 | 真实与虚拟同口径，无超保护/NaN/负数；名册未被纯读修改 |
| A08 | 到期 remainingDays=1/3/5/7/8 | W7仅1/3/5/7转为付薪；无到期变化时W0=W7 |
| A09 | 招募模拟 Clone 分支、多个候选依次批准 | 虚拟名册与预算不串改，不双占额度；真实提交精确复核 |
| A10 | 尚无Party建军预演，Hero有Perk | 无真实对象创建/状态变更；近似明确，创建后真实复核，不假装完全等价 |
| A11 | G100000,N1000,E1000,W4000 | R40000、B6700、C=P6070，财政公式不变 |
| A12 | 前Nbar1923,Ebar4686；新N−4686,E11623,G66912,W4416 | Nbar≈978.857、Ebar5677、R79478、B5101；不重复平滑 |
| A13 | 同日 roster 变更100次/查询 | EMA、财政B冻结；实际工资及时更新，预算消费不重复发放 |
| A14 | 旧档已schema2，工资L2000 | 正常读档不初始化；未初始化旧档实际1000→1100；硬上限6000/4000 |
| A15 | 实际0/额度0空编；正常增长；满编 | 启动300；既有每日最多10%及满编回收行为不变 |
| B01 | B10000, W0/W7=10000/10000，原本正常 | 不启动优化；付薪招募门关闭 |
| B02 | B10000, 10001/11000 | 启动；D0=1001、D7=2000 |
| B03 | 已活跃，B10000, 9500/9000 | 继续，不能提前解除；D0=500,D7=0 |
| B04 | 已活跃，9000/9000；健康9500/9500 | 前者解除，后者仍正常不强制减员 |
| B05 | 有效B0 与无效fiscal | 前者合法危机；后者暂停破坏性执行并保留历史 |
| B06 | Clan实际8000/8001、Party实际9000/9001（额度10000） | 严格>80%/90%门控；等于不额外关闭 |
| B07 | 读档处在90–100%已活跃、旧档无状态 | 前者继续；后者依据实际触发；不重置工资迁移/消费账本 |
| B08 | 局部超限但Clan正常，其他队有闲置 | 先无损分配，仍超限才优化该队；不让无关队承担局部缺口 |

### 10.2 全局优化与执行

| ID | 输入/场景 | 必须符合 |
|---|---|---|
| C01 | 戴·佛尔坎：W0=4062、B3204，野战46、驻军2504+1512 | 目标2883、缺口1179；候选含两驻军，不把1179分给工资46的主队；真实合法性允许时驻军减员能产生收益 |
| C02 | 同T5，同工资，主/驻军与其他野战均合法 | 1.5 vs 1.0，其他野战优先；不是硬禁止主/驻军 |
| C03 | 次要队高性价比、驻军极高工资且同级价值 | 按真实有效节省加权排序，允许优化驻军，非固定逐队分摊 |
| C04 | D0>0,D7=0，某免薪批次8日后到期 | 当前无收益，不因低质量返乡 |
| C05 | D0=0,D7>0，批次3日到期 | 可以返乡只改善W7，不虚报当前工资节省 |
| C06 | 需要100，候选组总可节省1000 | 选择最小有用合法批量，整批复核，不整组无故裁完 |
| C07 | 战时100T5，野战2880、城镇2040、城堡960 | 若两目标均合法，优先净收益更高城堡；和平仍可合法节省 |
| C08 | 目标驻军硬容量10，计划50；目标工资接近4000 | 只批真实容量和工资均合法人数，不能先50后让执行必然失败 |
| C09 | 埃卡尔10普通兵及其他封建保护，目标空位76 | 申请/批准≤真实未保护普通人数；不能重复申请76 |
| C10 | 源10普通+20封建同兵种，拟裁15普通 | 上界10，封建批次不损坏；伤员、XP按真实规则 |
| C11 | 两支部队争用同一个目标容量/工资 | 共享预留，不重复使用，同一源兵员只批准一次 |
| C12 | 一个在途任务预计只覆盖20%缺口 | 其余合法候选继续评估，不阻止全部即时裁员；在途仍计实际工资 |
| C13 | 在途预计覆盖全部缺口，未到达 | 等待合法执行，不重复裁同一缺口；未宣布实际完成 |
| C14 | 到达时源战损/目标易主/容量变化 | 按真实剩余清单缩量或重排；无相同失败每tick刷屏 |
| C15 | 财政调拨与普通捐兵同一组士兵，普通安全富余为0 | 财务用途若依法批准可用精确清单；普通用途仍遵守原规则 |
| C16 | Fief绑定互动地A，真实来源B，同Clan合法 | 返乡操作真实写B批次，不写A；非法地点/归属拒绝 |
| C17 | 普通裁员实际提交成功后又收到 roster 回调 | W立即重新评估，B不因裁员变化；不递归求解或重复扣兵 |
| C18 | 已完成部分，下一步异常/失败；读档 | 真实部分成功、剩余清单、事务journal准确；不重复返乡/调拨，不业务回滚 |
| C19 | 无合法方案能达90%、军团/战斗/威胁保护 | 返回合法部分方案、分别记录剩余缺口，停止无效重复，不强制突破安全 |
| C20 | 次要队编制100、普通兵19/20，无法合法补员，Clan压力 | 19可成为解散候选，20不满足；主队19也不走主动解散 |
| C21 | 次要队仅Hero，但可按现有规则合法征召免薪兵 | 不因工资低或人数少直接解散，评估真实可恢复兵力 |
| C22 | 两次要队均符合解散条件，一队在途 | 同Clan只能一个；在途计入上限；不得再创建第二任务 |
| C23 | 解散前恢复财政/兵源，或目标失效 | 尚未StartDisband可取消/重排；正式已开始按合法生命周期完成 |
| C24 | 正式财政解散驻军空间不足，普通/封建/Hero/粮/俘虏混合 | 普通可合法遣散；封建真实返乡；Hero原生；粮入驻军ItemRoster；俘虏合法转移/剩余原生处理；无重复清空/销售 |
| C25 | 财政主动解散在途及正式开始各一次读档 | 恢复唯一任务、真实批次及标记；无重复启动或错误补员 |
| C26 | 主队合法免薪征召/返乡再征召，Clan仍压力 | 不新增全Clan封建禁令、预测准入或冷却；遵守已有批次/供养/门控 |
| C27 | 正常非财政解散、补员、驻军调出、逃兵、获救俘虏、玩家 | 原规则不变；实际名册变化后正常重评 |
| C28 | 大Clan多兵种多驻军、多个Clan同时压力 | 实际耗时/批次有记录；无组合搜索、无每小时全图求解、无 getter 写状态 |

### 10.3 建军、Army 与其他

| ID | 输入/场景 | 必须符合 |
|---|---|---|
| D01 | 未分配额度2999、空位3 | 整Clan提前退出，Hero/评分/基地/正式预留零调用，无警告 |
| D02 | 可用3000、有可用Hero、满足其他准入 | 允许继续，正式预留固定3000，不额外要求50人 |
| D03 | 可用7500、3空位、两次创建成功 | 7500→4500→1500，第三轮不遍历Hero；转换及释放不漏计 |
| D04 | 直接调用SpawnLordParty、余额变化、正式绑定失败/异常 | 正式预留仍校验；真实失败原因分类，token按本次作用域释放 |
| D05 | 原生非管理势力、玩家、新游戏初始化 | 保留本体路径及原评分、初始物品，无意外跳过 |
| E01 | LeaderParty已有Army，直接CreateArmy | 拒绝，不new Army/Gather/OnArmyCreated/影响力重复消耗 |
| E02 | 已附属于Army、权限拒绝/无marshal/合法统治者 | 保护及原权限正确；合法首次创建不被阻止 |
| E03 | 合法军团创建、正常解散、随后合法重建 | 不引入冷却；创建/解散身份、原因、时间可对应 |
| E04 | 同Leader疑似连续7次事件 | 日志能区分同对象/不同对象及解散原因；无真实运行证据不得标“循环根因已解决” |
| F01 | 驻军兵员已达标、粮不足；反向场景 | 仅处理不足资源，无重复兵/粮审批 |
| F02 | 同日同donor提交成功；状态无变化/出现新合法贡献 | 原步骤幂等、无效重试抑制；新步骤合法且不同稳定ID |
| F03 | 攻占任务保存/加载，Army解散或领队重建新Army | 不重放已提交步骤，不把新Army当旧捕获任务 |
| F04 | dailyLimit2，俘虏2先完成，职业审批1未进入循环 | 职业原因DailyQuotaExhausted；不报无审批/无拒绝异常 |
| F05 | 俘虏TryCommit false，职业仍成功 | 来源级原因保留，真实提交统计准确 |
| F06 | 正常封地易主；主次重复；两Party争用 | 分类正确，正常失效不Warn，真冲突含人名/基地/owner |
| F07 | 调兵Committed/PartiallyCommitted/Rejected | 成功译文正确；部分成功有实际数；拒绝不伪报成功 |
| G01 | 计划真实D0=300、D7=500 | 日志不再错误0/0，预计/真实分开 |
| G02 | 健康Clan多日重复检查、相同拒绝反复新ID | 无正常建军/补员/捕获刷屏，无兵源周报；实质变化和真实异常仍记录 |
| G03 | 玩家无王国、其他王国频繁诊断、当前王国关键操作 | 正确过滤；系统级真实故障保留；英文及CNs变量一致 |

## 11. 构建、实际测试及验收报告

### 11.1 本地命令（PowerShell，在根目录运行）

基线 `ModifiedArmy/tests/ModifiedArmy.BehaviorTests/ModifiedArmy.BehaviorTests.csproj` 为 net10.0 可执行测试，直接 Link 生产 `MilitaryPersonnelOptimizationModel.cs` 和 `FiscalSmoothingModel.cs`。优先继续该测试工程，将旧分支定界/固定行为层测试替换成实际贪心模型、压力滞回和新规则测试，保留财政公式、资源边界测试；不把生产模型复制成仅供测试的另一套算法。生产 Mod csproj 为 netstandard2.0，引用本地 Steam DLL，不能为通过测试而引入不兼容框架 API。

```powershell
Set-Location D:\workspace\bannerlord
git rev-parse --show-toplevel
git branch --show-current
git rev-parse HEAD
git status --short

# 先查 dotnet SDK 和本地游戏依赖；实际命令按可用版本运行
 dotnet --info
 dotnet build .\ModifiedArmy\ModifiedArmy.sln -c Release --nologo
 dotnet build .\ModifiedArmy\tests\ModifiedArmy.BehaviorTests\ModifiedArmy.BehaviorTests.csproj -c Debug --nologo
 dotnet run --no-build --project .\ModifiedArmy\tests\ModifiedArmy.BehaviorTests\ModifiedArmy.BehaviorTests.csproj
 powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\ModifiedArmy\tools\Test-ClanMilitaryManagement.ps1
 powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\ModifiedArmy\tools\Test-ArchitectureReleaseGate.ps1
 powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\ModifiedArmy\tools\Test-RuntimeAcceptanceEvidence.ps1
 powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\ModifiedArmy\tools\Invoke-ReleaseValidation.ps1 -RequireGo
 git diff --check
 git diff --stat
 git status --short
```

- 当前 `Test-ClanMilitaryManagement.ps1` 有 `-RepositoryRoot`、唯一工资写入扫描、旧配置扫描、日志方法名检查，以及 `dotnet run --no-build`；先真实构建其默认 Debug 测试产物，不能跑旧二进制。日志方法签名重构后按真实新日志合同更新断言；不能只删检查让脚本绿。测试真实生产代码，而非只用 PowerShell 复制公式。
- `Test-ArchitectureReleaseGate.ps1` 有 `-RepositoryRoot`、`-ProtectionBase`，实际构建 ModifiedArmy 和 ModifiedPolitics、检查无依赖环、SaveId 8/9、保护文件及已退役 helper 等。不要修改历史 `ARCHITECTURE.md` 或受保护的 `Test-LocalizationPlaceholders.ps1` 逃避检查；如现有脚本对合法新代码过时，必须说明并最小兼容调整非保护规则，保留实际有效门禁。
- `Test-RuntimeAcceptanceEvidence.ps1` 有 `-MatrixPath` 和 `-RequireGo`，要求 T01–T24 证据；不能伪造实际游戏证据。`Invoke-ReleaseValidation.ps1 -RequireGo` 在运行证据不足时可能返回2，正确报告为运行验收未达到GO，不得改 gate 或填假 PASS。无本地 DLL/SDK 时说明哪一步 BLOCKED，纯模型等独立验证仍运行。
- 按当前实际脚本检查 XML 可解析及 localization placeholder parity、Harmony target/IL匹配、唯一工资 owner、旧配置清理、存档格式兼容、无重复事件订阅。若需验证新游戏/旧档、本体升级或俘虏事件，使用真实本体/Mod环境或已有合法 harness；不要用模拟通过代替本体调用通过。

### 11.2 游戏运行验收（用户或拥有实际游戏环境的施工者）

1. 新游戏与已有 schema2 旧存档各测试；旧档包含在途 WarRest、封建服役批次、绑定及财政样本。加载不破坏 roster、已提交事务、额度、任务；Ready 后才执行财政调整。
2. 持续运行至少覆盖多个实际游戏日及七日到期边界，包含财政恶化/改善、宣战/议和、封地易主、真实即时裁员/转移/返乡/正式解散。保留真实前后 W0/W7、目标、Clan 金币、各 Party 工资、实际军力及仍未解决缺口；不能把预算上涨当成裁员节省。
3. 重现类似戴·佛尔坎的“驻军主要承担开支，主部队极低工资”场景，观察驻军是否实际参与优化且主部队保留价值合理，预算严重不足时能否合法产生净节省。若安全保护导致无法优化，日志应解释。
4. 记录部队创建前余额、成功后的余额、是否重复 Hero 评估；确认常规不足不再产生黄色绑定失败警告。
5. 军团创建/解散日志能够重建真实生命周期。如仍出现阿娜海德重复创建，提供 Army 标识/创建解散对应/原因/时间，保留实际根因未证实项；本轮不盲改原生策略。
6. 攻占驻军粮兵分别补充，观察无变化时不刷屏、真正有新资源时仍可提交。验证招募无资源丢失、基地易主不误报冲突、成功调兵汉化正确。
7. 记录至少一个较大 Clan 真实优化的耗时、候选组数、实际批次数，确认大地图没有由频繁求解造成的明显阻塞。性能结果必须是实测，不宣称绝对最优或固定延迟。

### 11.3 最终交付格式与禁止事项

Codex 完成后按以下结构给用户报告：

```text
仓库根目录/分支/实际HEAD/工作区状态
阶段 A/B/C/D/E/F/G：Implemented / Partial / Blocked（具体原因）
实际调用链变化与删除的旧入口
新增/修改/删除文件（按业务域）
测试命令及真实退出码、PASS/FAIL/BLOCKED（附实际证据）
旧档兼容、资源守恒、工资唯一写入、日志/汉化验证
仍需游戏验证的用例及风险，尤其Army解散根因
```

禁止仅报告“全部实现”而没有真实代码接入证据；禁止自动 `git add`/commit/push、自动部署或破坏用户工作区。用户另外要求部署时使用根目录 `tools/Deploy-Mods.ps1 -Build -Modules ModifiedArmy` 等现有合法命令，按用户授权决定是否实际执行。

## 12. 未验证项、工程取舍及引用索引

### 12.1 当前文档制作时的真实边界

- 已直接通过 GitHub 读取远端 `main` 指向的提交 `4c155a37aa27ae1245a59f42ce33f9a42d36fdc4`、根规范、模块组织规则、V3相关段落及上述实际生产代码、原生反编译、测试项目/脚本。当前没有访问用户 Windows 工作区的未提交源码、游戏DLL/存档或执行实际编译。本文件是施工方案，不是已经实现代码的报告。`ModifiedArmy/AGENTS.md` 远端404，需现场核查。
- Army.cs 完整反编译及实际解散原因、原生 TotalWage 的精确取整、尚未生成 Party 的 Perk 等价模拟、正式解散目标控制、普通俘虏/物资事件与本体升级真正执行入口需要 Codex 本地验证。未确认签名不可猜测。Army 重建循环根因尚未确定，本轮只做已授权防护及诊断。
- 在不增加业务复杂度的前提下，本文选择了有效节省的双缺口截断和、稳定排序、20%恢复能力对称判断、轻量滞回持久化、兼容任务清单及稳定捕获步骤等工程实现口径。这些是落实已同意简化方案的具体取舍，并非额外用户授权的游戏规则。允许按真实接口选择更简单等价实现并在报告中说明；不得重新引入组合搜索、固定保护人数或额外冷却。
- 不新增驻军→驻军财务运输，不新增封建兵征召限制，不调整3000正式准入及已有部队初始化。此前讨论中曾提议对封建征召增加预测限制、额外固定保护人数等，最终用户确认不采用，本文明确覆盖这些旧提议。V3 其他合法功能和原生玩法保留。

### 12.2 关键源码链接（固定基线）

以下是快速定位入口；施工以实际本地 HEAD 为准。

- [根 AGENTS.md](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/AGENTS.md)；[CODE_ORGANIZATION_RULES.md](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/ModifiedArmy/CODE_ORGANIZATION_RULES.md)；[V3施工方案](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/file/ModifiedArmy_Clan_Fiscal_and_Military_Management_Codex_Plan_V3.md)。
- [DefaultPartyWageModel](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/code/DefaultPartyWageModel.cs#L144-L266)；[DefaultBuildingTypes](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/code/DefaultBuildingTypes.cs)；[ExplainedNumber](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/code/ExplainedNumber.cs#L170-L200)；[NewPartyWageModel](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Models/NewPartyWageModel.cs)。
- [ClanMilitaryManagementModel](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Models/ClanMilitaryManagementModel.cs)；[ClanFinancialEvaluationService](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Services/ClanFinancialEvaluationService.cs)；[WarRestPlanningService](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/ModifiedArmy/ModifiedArmy/ForceManagement/Services/WarRestPlanningService.cs#L258-L299)；[MilitaryPersonnelOptimizationModel](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/ModifiedArmy/ModifiedArmy/ForceManagement/Models/MilitaryPersonnelOptimizationModel.cs)。
- [FinancialOptimizationExecutionService](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/ModifiedArmy/ModifiedArmy/ForceManagement/Services/FinancialOptimizationExecutionService.cs)；[PartyExchangeModel](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/ModifiedArmy/ModifiedArmy/ForceManagement/Models/PartyExchangeModel.cs)；[PartyVisitExecutionService](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/ModifiedArmy/ModifiedArmy/ForceManagement/Missions/PartyVisitExecutionService.cs)；[PartyForceTaskPersistence](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/ModifiedArmy/ModifiedArmy/ForceManagement/Missions/PartyForceTaskPersistence.cs)。
- [HeroSpawnCampaignBehavior](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/code/HeroSpawnCampaignBehavior.cs#L194-L219)；[HeroSpawnSettlementPatch](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/ModifiedArmy/ModifiedArmy/Recruitment/Patches/HeroSpawnSettlementPatch.cs)；[PartyCreationCoordinator](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/ModifiedArmy/ModifiedArmy/PartyManagement/Services/PartyCreationCoordinator.cs)。
- [Kingdom.CreateArmy](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/code/Kingdom.cs#L957-L979)；[AiPartyThinkBehavior](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/code/AiPartyThinkBehavior.cs#L129-L145)；[MarshalArmyPatches](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/ModifiedArmy/ModifiedArmy/Army/Patches/MarshalArmyPatches.cs)；[MarshalArmyAiBehavior](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/ModifiedArmy/ModifiedArmy/Army/Behaviors/MarshalArmyAiBehavior.cs)。
- [GarrisonCaptureSupplyBehavior](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/ModifiedArmy/ModifiedArmy/Garrison/Behaviors/GarrisonCaptureSupplyBehavior.cs)；[GarrisonRecruitmentExecutionService](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/ModifiedArmy/ModifiedArmy/Recruitment/Services/GarrisonRecruitmentExecutionService.cs)；[PartySettlementBindingBehavior](https://github.com/GuihuaZhou/bannerlord/blob/4c155a37aa27ae1245a59f42ce33f9a42d36fdc4/ModifiedArmy/ModifiedArmy/PartyManagement/Bindings/PartySettlementBindingBehavior.cs)。

**完成判定：A–G 真实业务路径全部接通并完成适用代码/行为门禁，游戏验收单独给出证据；不是只新增模型、日志或配置。**
