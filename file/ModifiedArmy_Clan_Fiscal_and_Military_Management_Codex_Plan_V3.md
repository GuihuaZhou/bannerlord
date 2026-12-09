# ModifiedArmy 财政与军事管理 V3：稳定性修复、全局兵员优化补全及执行闭环

> 施工合同（增量版，自包含）。基线：`848b7415e3db66a08081ef093bdfc1f5bc5d6ce6`，`feat(ModifiedArmy): unify clan fiscal and military management`。远端已核查；实际施工必须以本地 HEAD 和工作区为准。本文覆盖 V2 中不再适用的施工指令；保留已确认业务合同，不重做已经正确实现的代码。
> 依据：V2 原文 `ModifiedArmy_Clan_Fiscal_and_Military_Management_Codex_Plan_V2.md`、运行日志 `ModifiedArmy(20261208-163021).log`、上述提交的相关源码及用户确认的七日指数平滑、日志清理、阶段05补全方案。本文只为施工设计，不代表代码修改或通过游戏验收。

## 0. 开工要求与交付边界

1. 读取根 `AGENTS.md`、`ModifiedArmy/AGENTS.md`、`ModifiedArmy/CODE_ORGANIZATION_RULES.md` 及目标目录适用规则；记录 `git rev-parse HEAD`、branch、`git status --short`。保留用户变更。相关远端路径以下均相对于 `ModifiedArmy/ModifiedArmy/`，本体 `code/` 和工具路径单独标明。行号仅对应基线，定位以方法名为准。
2. 按 A（财政及日志）、B（求解器）、C（执行与集成）顺序连续完成本次授权范围，阶段之间做独立编译/行为验证，不要求用户重复确认已同意的规则。必需门禁阻塞时依 AGENTS 报告实际阻塞，不能用假接口或跳过测试冒充完成；没有批准的业务回滚、反向补偿、失败域冻结不得新增。
3. 保留两个核心模型：`ClanFiscalModel`、`ClanMilitaryManagementModel`。人员优化子模型归属 ForceManagement，供军事模型/协调器调用；不再建一个独立财政或任务系统。Model 只计算，Service 执行，Behavior 负责事件与持久化，Harmony 薄适配。每种资源唯一权威所有者。
4. 不改本体逃兵、战后解救俘虏、军团准入/原生战斗力、战争倾向、兵源模板、文化制度、工资倍率配置、玩家军费与玩家驻军准入。不要恢复固定人数目标、和平固定减员、50人建军门槛、兵源周报或新增综合战斗力/兵种配额。既有封建兵供养约束、真实批次、冷却、驻军求援、常规调出保护和运输预留仍有效。
5. 不自动提交、推送或部署。最终列明文件、实际运行命令、PASS/FAIL/BLOCKED、未验证项。没有游戏环境时只报告编译和可执行测试，不宣称运行验收。

## 1. 当前基线差异与处理矩阵

| 真实代码位置 | 当前实现/证据 | V3动作 |
|---|---|---|
| `PartyManagement/Finance/Models/ClanFiscalModel.cs` 16–72 | 直接取活动本体财政模型 N/E，储备、B、招募公式已经正确 | 保留公式结构，输入改为持久化指数平滑值 |
| `.../Services/ClanFinancialEvaluationService.cs` 59–119、122–147 | 统一评估；`GetUnallocatedWageBudget` 传 true 强制财政刷新；`GetCurrentPlan`、`IsRecruitmentBlocked` 会评估和写额度；`Pending` 最终清空未消费 | 分开读、财政刷新、军事重评、求解/执行入口；处理重入 |
| `.../Behaviors/ClanMilitaryManagementBehavior.cs` 18–62 | schemaVersion、growthDays 已持久化，但 schema 不控制首次工资初始化；Loaded 在恢复过程中直接评估 | 扩展既有存档 owner，采样/迁移在真实数据恢复后完成 |
| `.../Models/ClanMilitaryManagementModel.cs` 50–145 | 分配、80/90/100判断、global/local信号；优先级两组，组内按ID；没有全局兵员方案 | 保留分配，补组内权重、局部重新分配与全局求解接入 |
| `.../Contracts/ClanMilitaryManagementContracts.cs` | 只含工资输入、分配与压力字段 | 扩展求解输入输出（瞬时），不把整个虚拟计划保存 |
| `.../Services/MilitaryWageAllocationService.cs` | 工资写入和3000建军预留已实现 | 继续唯一写入，支持闲置回收预留与调拨额度事务 |
| `Recruitment/Finance/ClanRecruitmentBudgetManager.cs`、`ClanRecruitmentBudgetSnapshot.cs` | 已有 ConsumedPurchase/Commitment 与 ClosedByWageGate；RestoreRaw 仍从余额反推 | 保留账本，检查同日消费/补偿真实语义，禁止重复发放 |
| `.../Models/FiefWageForecastModel.cs` 26–46 | >7日的免薪保留，≤7日到期不豁免；Round AwayFromZero | 保留批次选择，核实 TotalWage 实际取整并共用，真实模拟可用于求解 |
| `.../Models/NewPartyWageModel.cs` | 已有 `GetTotalWageWithExplicitExemptions` | 复用，不再实现第二套工资公式 |
| `ForceManagement/Models/FieldTroopQualityModel.cs` | 已有 GetTierScore/EvaluateRoster/QualityTotal/AverageQuality | 复用并用于全局目标函数，而非只按封建兵单位价值/工资排序 |
| `ForceManagement/Services/WarRestPlanningService.cs` 261–309 | IsGlobalOptimizationOwner 按 StringId 取第一支可操作野战队伍 | 删除单队承担全Clan缺口机制，改为消费统一计划 |
| `ForceManagement/Models/WarRestPolicyModel.cs` | 返乡按批次/价值工资比；调拨按平均工资和驻军空位估算，无源普通兵数量上界 | 废止独立财务求解，改为合法性适配；精确兵种/身份/工资 |
| `ForceManagement/Models/PartyExchangeModel.cs` 90–101,157–166 | FieldToGarrison 仍用 GetSafeFieldSurplus、GetTransferFreeSlots、普通 BuildPlan | 财政专用精确清单分支，不能影响常规用途 |
| `ForceManagement/Services/PartyExchangeService.cs` 172–180,219–223 | 执行期再次检查普通安全富余及普通容量 | 同一财政准入合同应用到规划、校验、真实执行三处 |
| `ForceManagement/Missions/PartyVisitExecutionService.cs` 223–263 | Professional 分支用 task.Progress 当申请人数；Fief 分支仍比较 SourceFief==TargetSettlement；只处理一个批次 | 到达重新验证剩余精确操作，分离目标地点与真实来源，不混用 Progress |
| `ForceManagement/Models/AiForcePlanningModel.cs` 85–165 | WarRest task 仅一个 batch，Professional 写 Progress；旧 PeaceDemobilize 入口仍在 | 统一财政任务消费，不创建平行任务系统；审计旧复员调用 |
| `ForceManagement/Services/PartyForceCandidateService.cs` 66–74,508–519 | WarRest 真财务上下文与 Finance=GetFinance 分离 | 不再自行求解，日志只用真实已批准计划 |
| `.../Diagnostics/ClanMilitaryFinanceDiagnostics.cs` 130–164 | LogOptimizationPlan 只识别 WarRestTaskPlanned；读不含 RequiredSaving 的 Finance 对象 | 修复 0/0 假日志及遗漏专业调拨；统一触发/方案/执行/结算 |
| `PartyManagement/Models/NewPartyTroopUpgradeModel.cs` 18–31 | XP 设为1亿作为门控，查询会触发评估 | 审计实际 AI 升级调用链，明确只读准入；保留经验成本规则 |
| `Main.cs` 218及相关 ForceManagement 代码 | DemobilizationBehavior 仍注册 | 核查实际可达路径，移除与财政优化冲突的旧自动复员，不删除普通原生解散服务 |
| `ModifiedArmy/tools/Test-ClanMilitaryManagement.ps1` | PowerShell 复制财政公式、匹配源码字符串；要求日常摘要等存在 | 更新断言；必须增加实际 C# 模型/执行入口行为测试，不能只证明符号存在 |

运行证据：日志第6、116、129、255行分别显示公式、10%增长、80%关闭/恢复；第180–182行财政调拨任务；第204/380/384行优化目标0/0与非零返乡/调拨批准；第66/73/241行 Local 压力日志却打印Clan目标。长日志中反复出现 NoApprovedCapacity；原分析的8人申请76人等现象，已由上表无源上界和普通富余限制的源码证实存在对应缺陷路径。不要把所有返乡认定为不必要：0/0属于诊断取错对象。不能仅凭日志推断每次失败的唯一原因。

## 2. 全局业务参数（禁止使用被覆盖的旧值）

| 参数 | 最终值 |
|---|---|
| 现金储备最低/比例/支出天数 | 30000 / 40% / 14天 |
| 可动用储备折算 | 30天 |
| 正/负净收入修正 | 0.7 / 1.5 |
| 财政输入 | G实时，N/E每日指数平滑 alpha=1/7，W为本次财政采样时实际军费 |
| 野战/驻军硬工资 | 6000/4000 |
| 新建野战额度 | 3000（不是购兵费用或最低人数） |
| 普通每日额度增长 | 当前额度乘1.1向上取整；零额度空编启动300 |
| 部队增长/停止招募升级/优化 | 实际>80% / 实际>90% / 实际或预测>100% |
| Clan付薪招募关闭/全局优化 | 实际>80% / 实际或预测>100% |
| 两级优化安全目标 | 已触发时≤90%，不以90%为启动阈值 |
| 封建兵预测 | 滚动1～7日全部批次；含第7日，已到期不重复计算 |
| 单兵质量T1–6 | 10/20/40/65/85/100；野战理想均值尽量>75，非门控 |
| 质量损失 | Ltotal+Lquality，权重各1 |

以整数乘法严格比较 `5L*W>4L*L`、`10L*W>9L*L` 等，实际工资为0/额度为0时不除零；已知有效零预算可触发优化，不等于无效财政。优化之前先重分配，只有真正仍超限时才启动。全局覆盖局部；未触发的部队不强制减到90%。免薪封建兵不消耗Clan招募预算，但部队实际>90%、活动优化任务、硬容量或其他既有条件不满足仍禁止征召。解救俘虏保持原状，名册变化后重评。

# A 阶段：财政稳定性、评估解耦与日志清理

## A1. 财政公式及持久化输入

在 `ClanFiscalModel.cs` 提取只读原始采集函数与纯公式函数；调用当前 `Campaign.Current.Models.ClanFinanceModel`，不得直接 new DefaultClanFinanceModel，也不得触发 applyWithdrawals。保持 `ClanFiscalStateModel.TryGetState` 原公共语义与 ModifiedPolitics 的预算UI兼容。

```text
G = clan.Gold
Nraw = activeFinance.CalculateClanGoldChange(clan,false,false,true).ResultNumber
Eraw = abs(activeFinance.CalculateClanExpenses(clan,false,false,true).ResultNumber)
首次有效样本: Nbar=Nraw, Ebar=Eraw
正常新日: Nbar=(6*Nbar_prev+Nraw)/7; Ebar=(6*Ebar_prev+Eraw)/7
同日/非采样重大事件: 复用已有 Nbar/Ebar，不推进
R=max(30000,0.4*G,14*Ebar)
S=max(0,G-R)/30
I=Nbar>=0?0.7*Nbar:1.5*Nbar
Braw=max(0,W_at_fiscal+S+I); B=floor(Braw)
F=Nbar>=0?0.1*Nbar*7:1.5*Nbar*30
C=0.1*max(0,G+F-R); P=min(C,max(0,G-R))
```

N仍是含工资的净变化，**不把军事工资加回N**。B 中 W 使用本次财政采集时真实去重野战+驻军工资；普通 roster 变化后固定 B，不能重新用新W配旧N计算。G 在每次授权财政刷新时取实时值，不每天平滑G，不对最终B额外平滑，不加紧急阈值、固定财富军费下限或预算下降限速。平滑E/N同时用于原招募公式，这是已确认“保留结构、替换输入”的一致口径。正/负系数按平滑后的符号选取；不先对每日修正值做平均。

本体 `code/DefaultClanFinanceModel.cs` 109–139、156–160、789–797：财政支出包括军费、非军费、AutoRecruitmentExpenses/5、余额超过100000时向王国缴纳超额1%等。V3不篡改本体各项支出，只降低短期波动影响。7天指时间常数 alpha=1/7，不是最近7个样本的算术平均；不声称已证明最佳周期。

### A1.1 现有 Behavior 为采样数据唯一持久化所有者

修改 `PartyManagement/Finance/Behaviors/ClanMilitaryManagementBehavior.cs`：保留 `_schemaVersion`、`_growthDays` 现有 SyncData 键。增加每Clan稳定ID的 `SmoothedDailyIncome`、`SmoothedDailyExpenses`、`LastFiscalSampleDay`。优先采用已有序列化支持的三个 Dictionary<string,float/int>，或实际已支持的最小记录；建议键 `modifiedarmy_fiscal_smoothed_income_v1`、`modifiedarmy_fiscal_smoothed_expenses_v1`、`modifiedarmy_fiscal_sample_day_v1`，施工核查 IDataStore 支持后决定最终名称。禁止注册未经验证的 SaveableType ID。三字段共同有效才算初始化；缺失/非有限/负E/未来日期等单Clan无效记录，以首次有效采样迁移并记录一次诊断，不能拿0作为有效历史。记录写入与更新必须在原始采集成功后发生。

旧档无记录：所有真实恢复完成后初始化有效数据，标记当天，不再同日推进。新游戏同理。已有记录的读档不推进，先恢复后重新计算B；跨多日未采样只使用下一次真实样本一次更新，不虚构缺失日的收支。无效原始采集不覆盖好样本、不推进日期；已有有效旧快照可只读用于非破坏性状态展示，但新的破坏性操作须等有效财政确认。Campaign切换清运行缓存不清加载的持久数据；已淘汰 Clan 的陈旧条目在合法生命周期清理，不能误删当前 Clan。平滑值不保存每日数组或完整财政快照。

### A1.2 财政快照合同

在 `ClanFiscalSnapshot.cs` 保留已有字段和公共 API，增加 `RawNetDailyIncome/RawDailyExpenses`、平滑值、采样日期（可沿用 `NetDailyIncome/DailyExpenses` 表示生效的平滑输入，但所有消费者需审计并注释；原始值供诊断）。`ActualMilitaryWageAtEvaluation` 不可用后续实际W覆盖。`Revision` 只在新财政快照时递增；军事 revision 单独使用内存 counter。保持 NaN/Infinity 检查及整数边界保护，使用 double 中间计算或现有等价精度；未获得有效输入不创建假0快照。原始诊断采集不能引发额外财政结算，不在日志内调用活动模型。

## A2. 评估、准入与事件边界

`ClanFinancialEvaluationService` 保留协调职责，按下面合同拆方法（可按规范改名）。

```text
TryReadFiscal(clan) / TryReadMilitary(clan): 纯读，不写工资、不推进采样、不打印
RefreshFiscal(clan, reason, samplePolicy): 只在授权事件刷新；生成B及C/P
RequestMilitaryEvaluation(clan, reason, allowDailyGrowth):
  capture actual roster+forecast -> PlanAllocation(frozen B) -> apply approved limits
  refresh gate with same B -> mark/revalidate optimization pressure
  if enabled and valid: coordinator runs solver/executor at safe point (阶段B/C)
  update committed result from actual state; handle merged dirty reasons
```

禁止 `GetSnapshot -> EvaluateClan -> GetSnapshot` 递归。`GetCurrentPlan` 改为纯读已发布计划或明确标记的非写入 preview，不能由候选查询重分配。`IsRecruitmentBlocked` 纯读实际 W、L、当前活动优化任务与有效预算门控；不能调用 `EvaluateClan`。`GetUnallocatedWageBudget` 复用有效财政B，在受控建军预留事务内允许重新分配闲置额度，不得 `refreshFiscal=true`。若无快照，由已授权初始化/日事件请求刷新，不在任意getter偷偷采样。无有效财政时不批准新的付薪支出或破坏性操作，非管理范围保留现有原生/专项逻辑。

| 事件 | 更新平滑样本 | 新B | 军事评估 |
|---|---|---|---|
| Daily（主入口） | 每Clan每天至多一次 | 是 | 是，普通增长至多一次 |
| Loaded/NewGame | 仅无历史时初始化 | 是 | 是，禁重复初始化/增长 |
| OwnerChanged（新旧Clan）、WarChanged | 否，缺历史的初始化例外 | 是 | 是，不重复增长 |
| PartyCreated/Removed、TaskCommitted、MapEventEnded | 否 | 否 | 是，不重复增长 |
| 普通招募/升级/小额名册变化 | 否 | 否 | 更新门控/按需标脏，不重复全量评估 |
| UI/规划候选/招募及升级询价/建军查询 | 否 | 否 | 只读；建军实际事务可重分配 |

原生 `code/ClanVariablesCampaignBehavior.cs`：MakeClanFinancialEvaluation 在真实发钱前，UpdateClanSettlementsPaymentLimit 在后。保留 `ClanFinancialEvaluationPatch` 主入口，`GarrisonWageLimitPatch` 只补齐确实未经过主入口的Clan（每天标记防重复采样和增长），不在后置调用重复刷新。若本体特定势力不触发主入口，已证实的 DailyTickClan 补充适配亦只走一次协调入口。不能跳过真实金币、影响力、自动招募、治理。重大事件要在实际所有权、驻军/工资重置完成后评估；读取 `ChangeOwnerOfSettlementAction`/原生事件和加载顺序，避免前置事件读取旧 owner。`OnGameLoadedEvent` 可能早于绑定/服役恢复，现有日志先出现 Loaded 财政再出现绑定及批次初始化；不得据未恢复数据执行返乡或裁员。利用现有 ready 生命周期，待权威账本恢复后统一评估/恢复任务，必要时只先初始化非破坏性快照。

重入：现有 `RuntimeState.Pending` 在 finally 无条件清除。改为积累原因与最高刷新级别，外层结束后合并执行一次非普通增长的重核算；任何内部任务提交触发的回调只置 dirty，不递归求解。再出现 dirty 留到下一个确定安全事件；不得循环求解直至预算下降或反复裁员。以财政/军事 revision、roster fingerprint、active task ID 控制重复。保留真实在途/解散工资。`CaptureInputs` 去重真实 WarPartyComponents 与 Fiefs，过滤玩家/商队/民兵/村民/非法或已销毁对象；不要用能路由的条件剔除仍需付薪的战斗中或正在解散队伍；空驻军额度可以存在但不得虚造兵员。管理范围沿用现有 ManagedClan、AI party 与独立创建 predicate；确认叛军、minor、无封地Clan原有边界。

## A3. 额度分配与建军、消费台账细节

保留 `ClanMilitaryManagementModel.Plan` 的基础逻辑及硬限制，修复以下差异：

- `InitializationRequired` 目前仅判断旧额度超硬上限/负数。用已有 schema 标记做真实旧档一次迁移，对**全部**已有受管理部队初始化 `min(hard,ceil(1.1W))`，不只旧10000额度；新获得驻军同规则，已正常管理的再读档不重置。已有V2 schema=1档不能凭空判定哪些初始正确，V3选择一次受控迁移并记录版本；不要重复让旧档满编回收或成长两次。新建野战保留已批准3000，不作为旧档迁移对象。加载现有 schema 并检查本体是否另写额度后再确定迁移标记。
- 满编回收 `min(existing,ceil(1.1W))`；不增长。财政收缩按满编/已就绪闲置、非主野战、主部队及驻军顺序回收，最低到真实W（超过硬工资的部分必须由优化处理），不为算术平衡提前压低仍在途兵员额度。若实际工资大于B，明确既存缺口，不声称 sum(L)<=B 已达标，也不虚增B；新操作不得扩大缺口。
- 局部超限先合法回收其他闲置并重分配；目前 lines88–101 只从已有 remaining 给实际/预测 mismatch，若 sumL=B 但其他队伍有闲置仍会错触优化。重新分配必须检查真实/预测需要与保护，不能制造另一支超限或把预留重复使用。局部目标先解决到≤L，不因可无损重分配就立即裁到90%。
- 正常增长：实际>80%且缺员，未解散、未在当日增长、合法额度有剩余，`ceil(L*1.1)`，零额度且缺员启动300。超过90%仍可增长。两优先组：主野战+全部驻军；其他野战。组内权重主野战1.5、边境驻军1.5、内陆驻军及普通野战1。`IsBorder` 已有但未使用；实现按权重分配**有限剩余**而非用权重扩大单队10%增长。建议有上界的 weighted water filling，先计算需求cap，按权重份额反复分配剩余，向下取整后按余数及稳定ID分配整数；每队总grant≤本次需求，每日一次记录。无额外全Clan固定预留，可剩余未分配额度。财政危机的实力排序与该权重完全独立。
- `MilitaryWageAllocationService.TryReserveCreation` 保留3000预留/转换/释放真实链路。先从未分配额取，不足才回收可合法闲置（不压现有W、不得制造已知预测超限），仍不足正常拒绝；不能为建军裁兵。确认真实审批时预留唯一、`PartyCreationCoordinator` 失败释放、成功转换只写一次；`PlannedLordPartySubjectFactory`/`InitialPartyMobilizationPlanner` 预演使用批准额度，保留无最低50人机制及最小封建批次25。
- 保留 `ClanRecruitmentBudgetSnapshot.Consumed*`、`ClosedByWageGate`，同日 `SetTotals` 不清消费；`BeginCampaignDay` 幂等。检查 `RestoreRemainingBudget/RestoreRaw` 以有效余额反推消费是否会在门控0或新总额更低时误重置；已有补偿仅恢复该笔真实已消费差额，不能引入通用 rollback。现有存档跨日/同日预算行为未证明，不虚称已经持久化消费；按 V2 保留权威账本，若当前存在同日读档重发漏洞，用既有 owner 的最小兼容记录解决并验证；不可恢复不存在的历史。

## A4. 日志施工（阶段A先删噪声、修错字段；阶段C补全执行闭环）

用户已同意精简，删除常规日志调用及只用于这些日志的构造/字符串，不删除业务判断。沿用 `RecruitmentLogFilter` 等共享过滤：玩家王国及敌对王国正常业务；严重系统异常按现有规则输出。所有新增模板英文 base + `ModuleData/Languages/CNs/modifiedarmy-zho-CN.xml` 中文 + `ModuleData/submodule_strings.xml`（按当前注册机制验证）；不硬编码中文 C#，不额外打印游戏日。`ModLogger.FileInfo/FileWarn` 等实际文件通道优先，不能只显示屏幕；非预期错误仍保留堆栈/真实上下文。类别≤5汉字优先，名称带王国/Clan/领主/定居点，ID只作辅助。

| 目标日志（按文本及调用点全仓搜索） | 处理 |
|---|---|
| `ClanMilitaryFinanceDiagnostics.LogDailySummary`、`LogAllocationChanges` | 取消正常每日摘要、普通增长与回收；仅在初始迁移摘要/异常压力或真正优化结果中保留必要信息，不逐队刷屏 |
| `LogCreationReserved/Converted/Released`、PartyCreationDiagnostics、创建检查 | 正常中间过程聚合至成功建军一条；达到上限/无领队不打印；财务预留不足首次/原因变化打印Debug，真实事务失败Warn |
| `AiForcePlanningBehavior`/候选诊断：补员评分、HigherPriorityOrder、RecruitmentRandomGateClosed、NoFeasibleRecruitmentSource | 正常评分、随机门、优先军事任务不打印；无合法来源只状态变化可诊断；避免同任务每Tick未获得移动指令反复告警 |
| `[统一调兵]` / `PartyExchangeModel` / `PartyExchangeService` | 预演及预期拒绝不刷屏；实际成功或非预期失败记录一次，不重复打印同一个操作的多层摘要 |
| `[兵源结算]`、驻军正常职业兵/封邑兵生产、普通无招募 | 取消正常日常结算；保留异常、真正需要的兵员事务结果，勿改生产逻辑 |
| `[封建供养]` 周报、`[PlayerFiefCooling]` 常规进度、驻军后勤正常周报 | 取消；保留非法记录、供养实际裁减等重要业务结果及异常，不改变冷却、生产、军粮行为 |
| `LogGateTransition` | 保留关闭/恢复，真实W/B、有效剩余，不因普通数值变化重复 |
| `LogOptimizationTransition` | Global/Local触发、重要目标变化、解除；Local 必须记录实际超限部队 W0/W7/L、安全目标，不能打印Clan目标假装局部缺口 |
| `LogOptimizationPlan` | 当前0/0来自 `PartyForceCandidateService.GetFinance` 未填字段；改用真实 solver plan，不再取独立快照；Professional 路由也必须覆盖 |
| `LogOptimizationExecution` | 按实际行动与最终结算记录；失败按业务原因去重；只打印本次真正完成数量及前后工资，不假定预测已实现 |

稳定去重键：`campaign + clanId + partyId/settlementId + semanticOperation + reason`（必要时实际目标），不要只使用每日重新生成的 TaskId/AttemptId；记录状态和实际结果签名。首次、原因/状态实质改变、恢复后再失败才重复，成功/取消/对象销毁清理相应条目。金额微小浮动不刷屏：建议目标变化跨既有压力状态或与执行清单实质变化时打印；如需数值量化诊断，仅工程级日志阈值，明确记录选择，不改业务阈值。真正异常不能被普通业务去重吞掉，必要时聚合次数。保存不持久化日志去重表。

四环节日志合同（示例为虚构验收格式）：

```text
[财政优化] Clan/范围/实际及预测W/预算/安全目标/两缺口/G/原始N,E/平滑N,E/R/原因
[优化方案] planId/涉及部队及驻军/返乡、裁员、调拨、解散数量/预计即时与抵达W0,W7/质量损失/未解决缺口
[优化执行] planId/actionId/taskId/源及目的/实际申请批准提交人数/身份/实际W前后/额度前后/结果
[优化结算] 真实W0,W7及目标/实际返乡、裁员、调拨、解散/在途未实现/实际质量变化/剩余缺口/Completed或Partial等真实状态
```

## A5. 阶段A可执行验收

| ID | 输入/操作 | 期望 |
|---|---|---|
| A01 | 首次 G100000,N1000,E1000,W4000 | R40000,B6700,C=P6070；旧公式一致 |
| A02 | 前Nbar1923,Ebar4686，新N=-4686,E=11623,G=66912,W=4416 | Nbar=978.857...,Ebar=5677,R=79478,S=0,B=floor(5101.2)=5101；关闭付薪招募，不触发实际Clan超限（若预测另超则独立处理） |
| A03 | 同日重复请求100次，建军、UI、升级询价、日志 | Nbar/Ebar/LastSampleDay不变，B不变，无重复写入或求解 |
| A04 | 读档已有平滑值、新游戏/旧档无值、次日 | 已有值不重置；无值初始化一次；次日推进一次 |
| A05 | 持续7个样本 N=-4686，从1923开始 | Nbar= -4686+6609*(6/7)^7 约-2440，不能假装平滑永久屏蔽亏损；G随真实状态减少 |
| A06 | 重大事件同日多次、丢封地/宣战 | N/E不重复推进，B按当前G/W及既有平滑值更新，真实军事评估及时 |
| A07 | 非有限数/原生异常，或有效B=0 | 前者无破坏性执行不覆盖历史；后者是真实有效危机 |
| A08 | 同日预算1000消费300，门关/开，总额变900 | 700→0→700→600，不能复位到900 |
| A09 | W=91%L且有剩余额度/缺员 | 正常增长仍可发生；招募升级按增长后真实L重新判断 |
| A10 | sumL=B、局部超限，另一队有合法闲置 | 先重分配，不误裁员；创建3000同理，不能裁兵筹额度 |
| A11 | 仅权重分配：主1.5边境1.5内陆1同级，有限额度、各需求充分 | 比例尽量3:3:2，总额及单队10%需求cap不超；先同级再普通队伍 |
| A12 | 正常连续多日、相同拒绝重复出现、新任务ID变化 | 无日常财政/创建检查/兵源周报刷屏；状态变化仍有文件日志及汉化 |

阶段A不能单独宣告V3完成。阶段B/C未接通前不要启用新的破坏性求解；保留可编译、可验证的过渡状态，最终同一交付替换旧财政休整决策。

# B 阶段：补齐真正的Clan全局兵员优化

## B1. 现有入口改造与运行时架构

新增 `ForceManagement/Models/MilitaryPersonnelOptimizationModel.cs`（纯计算）及适量同域 Contracts/Services；不是第三核心财务模型。`ClanMilitaryManagementModel` 继续产生 allocation/trigger，扩展调用该求解器的合同；`ClanFinancialEvaluationService` 在冻结财政及真实军事快照后，仅压力触发/有效计划失效时协调一次Clan求解。模型/候选查询/日志不能读写真实Roster或启动计划。`WarRestPlanningService.IsGlobalOptimizationOwner/HasFinancialOptimizationAction` 删除；`WarRestPolicyModel.Evaluate` 不再独立根据平均工资或按ID承担Clan缺口，只可保留经验证的合法性小函数供统一计划使用。`PartyForceCandidateService.BuildContext` 读取协调器已批准任务及剩余行动，不进行新全局求解。不得在旧路径和新求解器同时生效的情况下裁员。

全局压力: W0>B 或 W7>B；局部压力: 重新分配后 W0>L 或 W7>L。优先全局统一覆盖局部，但仍验证已有局部压力目标。对应安全目标 floor(0.9*B/L)。需要实际/预测节省分别计算，不相加为金币；局部目标在实际获批L上冻结，不能通过无依据扩大额度实现。无压力时返回空行动，不为达75分、减少部队数或单纯高工资/人数主动换兵。既有活动计划在压力解除后重新验证剩余动作是否还有必要，若恢复到触发线以下且合法应取消未执行的过期动作；如仍有已启动的合法事务则完成/按现有恢复规则处理。已触发且同一财政/军事约束仍有效的优化按90%目标推进，不能每次部分执行后只因降到99%就把本轮目标重置；重大财政改善可重新判断。任务/触发状态由现有协调器的内存计划和任务记录重建，不新建持久化休整状态。

## B2. 质量与工资模拟实现

保留 `FieldTroopQualityModel.GetTierScore/EvaluateRoster` 的真实T1–6实现，核查T0/T7+兼容（以现有分值钳制/既有语义为准；未知身份/工资不可证明的组不自动裁减，不能给0诱导优先删除）。V=ΣN*q，Q=V/N，普通兵含伤员、不含Hero与俘虏；驻军仅全局优化使用分值，不设质量目标；野战>75只是理想。强度排名固定初始V降序，最弱先考虑解散，不能自动保护Clan主部队，不能给最低50、60%、3000或75设置解散门槛。

`FiefWageForecastModel.GetForecastWage7` 已按真实批次剩余天数构建七日后免薪集合，保留并复用 `NewPartyWageModel.GetTotalWageWithExplicitExemptions`。核实 `code/MobileParty.cs` 的 TotalWage 具体取整及 base wage 对 party context 的读取；抽出共享换算，不用 Math.Round 与本体截断混用。用同一真实工资上下文，虚拟 roster 与 explicit exemptions 两套计算 W0/W7；战争倍率取实际配置（日志1.2，V2例示1.5仅算例）。不得直接用平均工资或 tier 基础工资*人数作为最终节省。不得为了虚拟计算临时修改真实兵员、免薪、PaymentLimit、服务天数或战争状态。预测仅改变真实批次的免薪资格，已到期不重复；大于7天仍免薪；若实际基线模拟不能复现 TotalWage，禁止基于错误虚拟工资实施破坏性动作，报告原因。

每个虚拟兵员组必须用真实 `FiefPartyManager.GetServingDetachments/GetServingTroopCounts` 对账；普通可操作数量≤roster对应兵种人数-真实保护人数。按兵种、身份、batch、伤病分组；可合法返乡批次与普通兵组不重叠。若账本不能区分具体伤员归属，复用权威服务的可证明分配规则，不猜测；禁止删除名册后依靠对账随机吞掉未选服役批次。不得在纯求解器中推进服务天数。驻军有效人数含现有外出护卫预留，预留不是重复军费。目标驻军的 virtual wage 按驻军上下文计算，不能用野战倍率。

## B3 约束合同：统一计划而不是逐部队先删后算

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

## B4 候选操作及合法性判断

| Action | 前置约束 | 工资、质量、执行 |
|---|---|---|
| AllocateIdle | 合法未分配或其他队伍真实闲置额度、硬工资上限 | 不降低 W/V，不算作裁员节省；即时 |
| ReturnFief | 已到期或0<remaining<=7、真实 batch、合法绑定/返乡地点；正式解散例外由既有规则处理 | 节省 W0 或 W7，V减少、保留兵源；抵达执行 |
| TransferOrdinaryToGarrison | 同Clan合法绑定、源和目的安全、有效硬容量、可批准额度、不动受保护服务身份 | 通过双方有效工资模型重算 W0/W7；V总值不变；抵达执行 |
| DismissOrdinary | 可合法裁减的非英雄、非真实受保护服务兵、明确不保留，军事安全通过 | 真实工资减少，V减少；即时小批提交 |
| DisbandField | 该部队已被评估为可行候选，能安置/返乡/处理资源，正式解散安全 | 仅在所有动作及资源处理完成后进入本体解散；不得只设 IsDisbanding 或直接销毁 |

按已确认顺序先评估合法重分配、返乡、降低工资的调拨，再评估必要裁员及解散。仅返乡能满足时停止，不追加裁员。不能把不存在的可调拨驻军算作0成本无限容量；在虚拟合并时可考虑合法裁减目标驻军普通士兵，为应保留的来兵腾容量，但必须同时计入质量损失和真实工资变化。原 `GarrisonDefenseRequirementModel`、外援与75人调出保护是合法性边界；不要扩大成所有财政裁员一律不得低于75人的新硬底线，也不要借财政优化之名绕过普通外援保护。对已存在真实服务封建兵，正式解散按已确认返乡/合法安置规则，不能仅因为当前免薪就删除其身份。

## B5 求解步骤：分组贪心 + 有界局部组合搜索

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

## B6 例子：双目标与虚拟合并

1. Clan B=20000，W0=21000，W7=23000。安全18000，需要实际3000、预测5000。只返乡未到期批次省W0=0/W7=2000，不可返回“完成”；若随后超期返乡再省W0=W7=3000，累计实际3000、预测5000，两个目标同时满足，不裁其他兵。
2. 战时100T5，基础24，例示1.5倍率，野战3600、驻军2400；合法全部转入可省1200，V=8500保持。和平同一示例省0，不凭“部队数量减少”批准解散。实际值仍用有效工资模型。
3. 主部队50人Q65→3250，B队180人Q80→14400，C队150人Q70→10500。解散候选先主部队，再C，再B。若保留所有队伍的部分裁员合法且损失更低，不能强制解散主部队。
4. 驻军当前200，待解散野战120，硬容量250且外出护卫预留20，则真实可容纳上限230（以已有 `GarrisonRecruitmentCapacity` 实际合同核验）。至少90名现役需要其他合法安置/返乡/裁减，而不是只删70。对T3/T4/T5/T6的保留组合同时考虑4,000驻军硬工资、Clan额度、原服务保护。容量可满足但工资不满足的方案仍非法。
5. 优化到Clan90%仍>80%招募门控，不能重新开启职业兵生产招募支付；保留模板和生产池，等工资下降/上限增加至80%才恢复可用预算。

## B7. 求解器与阶段C的交接条件

- 输出必须有实际与预测安全目标、每条动作精确 manifest、初始强度排序、实际/预计即时/预计抵达三种工资视图、Ltotal/Lquality、剩余缺口和原因。不能仅输出 `RequiresGlobalOptimization` 或 `ApprovedRegularDonationCount`。同一批次/兵员/目的容量不能被多个计划重复使用。建议所有对同一驻军的来兵动作使用共享虚拟剩余空间；已登记在途任务的未提交量只做容量规划占用，不是实际军费节省。
- 先返乡即可解决，不裁其他兵；仅预测超限且当前已安全，只做能降低预测缺口的合法动作。战时转驻军有真实正节省才作单独财政操作；局部错配的合法转移即使Clan节省为0也可改善该局部约束。和平不为减少队伍数量解散。直接裁员在同一损失函数内比较保留与解散候选；不能把最强保留当成简单硬禁止任何最强部队裁员。
- 对有解散候选的组合，虚拟安置全部需要保留的兵员和资源后才能判可行；未满足的约束不得伪造为已解决。搜索工程上限（V2建议256局部邻域/16解散变体）是实现选择，不新增游戏可配参数；记录实际耗时，允许返回有证据的最佳合法部分解。比较候选不能靠每次生成的 GUID 或随机数。
- B阶段以纯求解器实际行为测试完成门禁；此时不允许单纯把所有候选转换为未经实现的裁员/解散。完成C阶段再接通破坏性动作，并移除旧独立策略。

# C 阶段：执行、AI任务、准入、旧代码清理及最终验收

## C1. 精确财政调拨：必须同时修复三层入口

`PartyExchangePurpose.FinancialOptimization` 在当前源码已存在，继续复用，不重编号。具体变更：

| 文件/方法 | 施工 |
|---|---|
| `PartyExchangeModel.BuildRosterPlan` 90–101 | 当 purpose=FinancialOptimization 且有最新统一批准清单，使用源当前合法普通兵数、目标有效硬编制与计划额度；不使用 GetSafeFieldSurplus。普通/新占领用途原逻辑不变 |
| 同方法157–166 | 财政清单不走普通 `RecruitmentModelManager.Model.BuildPlan` 重选兵种，不以正常90%准入拒绝已批准安置；精确 manifest 复核兵种/数量/伤员/保护/身份 |
| `PartyExchangeService` 172–180 | 执行前校验同一个财政准入合同，避免 planning 放行而 execute 拒绝；禁止只修改模型不改执行器 |
| 同服务219–223 | 真正提交时使用批准的硬容量和当前精确可转移数量；不能再使用普通上限/富余条件 |
| `WarRestPolicyModel` | 删除平均工资估算人数；统一方案同时约束源数量、身份、目的空间、源/目的真实W0/W7及额度，不允许申请76而源只有8 |
| `PartyVisitExecutionService.ExecuteWarRest` Professional | 不从 task.Progress 取原批准量。使用最新计划及实际到达时校验，按真实 manifest 操作；Progress 只作已完成量或保持旧序列化语义，不混用计划数量 |

校验层必须拒绝没有可信当前批准、版本失效、目标不同/易主/被围、战斗、同Clan不符、源或目标不存在、保护数量不足、不可安置的清单。财政用途不是绕过安全的通行证；不能因 destination 有空间就忽略 source 所有真实普通兵。普通调拨、外援、75人调出保护和新占领捐兵保持原路径。对财政安置只改变特定业务约束，不全局移除普通 `GetTransferFreeSlots` 或 `GetSafeFieldSurplus`。

### C1.1 事务边界

执行前模拟 roster 后的实际/预测源/目的工资，批准 allocation delta，核查硬上限、同Clan、合法容量、真实已占预留；只有完成 roster/身份小批提交才释放对应源额度并补给目标。通过 `MilitaryWageAllocationService` 唯一写入，禁止其他服务直接 SetWagePaymentLimit/SetGarrisonWagePaymentLimit。已有总工资超限时允许真实改善且不增加原有缺口的合法部分动作，不能要求每一步必须立刻把全Clan全部恢复，否则无可执行部分解；不创造新局部超限、不虚增总预算。若目标驻军需先裁减腾位置，必须由全局虚拟合并明确批准并实际成功，不能先超编转入。失败按真实提交数量重核账本及工资；未执行的动作不算完成。无新通用回滚、补偿、冻结。事务 callback 重入由 A2 协调，期间普通新招募不得重复利用同一未提交预留。

## C2. 返乡与任务生命周期

`WarRestPlanningService.BuildReturnExchangeContext` 已允许交互点=绑定目标、真实 Destination=SourceFief；`FiefReturnService` 和 `PartyExchangeService` 已有财政 purpose 放行分支，保留并收紧合法性，不重复新建底层入口。关键错误是 `PartyVisitExecutionService.ExecuteWarRest` 用 `item.SourceFief == task.TargetSettlement` 筛选。删除错误相等条件，改为 batch属于该party且本次真实交互点是已批准绑定地；必须使用 `PartySettlementBindingBehavior.GetBoundSettlements(party)` 真实映射确认。

- 来源B与绑定A可不同；必须同Clan合法、绑定是当前实际所在的安全定居点、原来源/村庄真实存在、批次真实归属、没有被围/战斗等禁止条件。返乡写原B/village的真实批次、Hearth、冷却，不写A的兵源。普通非财政返乡仍遵守原来源地点约束。不得把财政返乡伪装正式解散或在不绑定的地点执行。来源失效按原权威合法规则拒绝并报告。
- 已批准多个批次时复用现有一个party任务目标，到达时重新计算合法剩余操作，并按各批真实清单逐小单位提交。不能把只保存一个SourceBatchId伪装成完整计划；同一个 batch 已归还部分，最新账本为唯一真值。不能因为首批成功将仍需要的全局行动全部标记完成。
- 当前 WarRest task 在 `AiForcePlanningModel.BuildWarRestPlan`、`AiForcePlanningBehavior.IsTravelTaskStillValid/RevalidateLoadedTask/OnDailyTick/OnAiHourlyTick`、`PartyForceTaskCoordinator`、`PartyVisitExecutionService`、`PartyForceCandidateService` 均有分支。复用既有任务 owner、Version、OperationId、状态、移动指令机制。建议新增末尾 enum `FinancialOptimization`，或复用原 intent 并有明确财政用途；按真实存档编码（现有 `_savedTaskRecords`）实现兼容并检查所有 switch。原 enum 数值/SyncData keys不得重排。保留 legacy记录解析；旧WarRest与和平复员任务重验，无新批准则安全取消，只释放自己持有的移动指令。已真实提交的事务先恢复，不能重复提交。
- 任务只保存恢复所需的最小意图/绑定/ID/version/status，不持久化整个虚拟池及搜索结果，不新建持久休整状态。加载后基于A1的财政、真实服役、真实Roster重新规划剩余动作。使用已有 RethinkAtNextHourlyTick/native think评分，不持续强制移动。战斗、军团、高优先级任务保留优先权；被围、敌威胁、归属/绑定变化时暂停或取消/重新规划，而非反复向旧地点发命令。
- 任务执行期间停正常补员及升级；资金恢复、容量/目标/人员变化后取消无效的未执行动作。正在执行的合法小单位事务保持幂等，已裁员不可撤销；每日与到达重验，不按旧 task.Progress 执行。相同失败条件不每小时/每日重建相同计划；记录可重试前提（财政版本变化、名册/容量/绑定/安全变化）而非固定任意冷却。恢复后按80/90常态规则决定是否允许补员，不额外禁止同日合法新批次征召。

## C3. 即时裁员及正式解散

新增/扩展 `ForceManagement/Services/MilitaryPersonnelOptimizationService.cs` 执行统一计划，不在 Model 直接写Roster。完整计划通过合法性校验后，对明确不保留、可操作的普通兵在野战及驻军立即裁减，无需抵达定居点；不安全的动作延期。裁员前验证实际兵种数量、伤员、XP、真实服务保护身份、有效行动审批、战斗/军团/围城安全；用权威 roster 修改接口保持计数。不得直接 Clear、删除Hero、伪造本体 OnTroopsDeserted 或使用 `SettleRemainingFiefServiceAsLoss` 充当普通裁员。源与目的真实前后数量、工资与质量核对，避免跨事件重复裁减。既有本体逃兵照常发生，在途仍按实际支付。

正式解散：全局求解比较保留全部队伍与按初始V从弱到强的合法解散变体；与绑定驻军虚拟合并，必要时裁减已批准的驻军普通兵。只有实际安置、返乡、裁减与资源处理确认后，调用实际本体 `DisbandPartyAction.StartDisband` 等已核实入口（需读取 code/DisbandPartyCampaignBehavior.cs 及本地DLL，确认 StartDisband 的真实签名/目标选择/完成顺序）；不能用设置 IsDisbanding、手工 DestroyParty 或清空代替。若目标选择不合法或安置资源不能处理，尚未正式开始时保留队伍并重新规划。资源转移、正式合并与普通解散现有服务必须互斥幂等。

### C3.1 资源安置合同（V2原规则保留；旧服务行号须现场复核）

V2审计所见 `ForceManagement/Services/DisbandSettlementService.cs` 52–185：`SettleDisbandingParty` 在正式解散时推进/对账、按原批次全量返乡、`FiefTroopPlacementService.TryPlaceAfterReturn`、合法驻军转移，最后将无法安置的真实服务/普通兵报告为损失。`TransferRoster` 仍构造 RecruitmentCandidate 和 BuildPlan，可能在新工资/招募门控下误拒已计划保留的士兵。该服务不负责启动解散或指挥移动。`ForceManagement/Services/DisbandSettlementCoordinator.cs` 的 `HandleFortificationMerge` 调此服务、处理俘虏/英雄、规范化驻军，最后清空名册并返回 false 跳过本体合并。`Recruitment/Patches/DisbandPartyGarrisonMergePatch.cs` 是其 Harmony 适配。`HandlePrisoners` 72–101：敌对Hero使用 `TransferPrisonerAction.Apply`，非敌对Hero结束俘虏；剩余俘虏执行 `SellPrisonersAction.ApplyForAllPrisoners`。这不满足用户“俘虏转入驻军所属定居点”的新优化解散要求。

- 正式财政解散前，先到绑定且安全的己方定居点；在抵达阶段复核所有兵员安置和资源方案，执行实际返乡/调拨/必要裁减。仅对仍需要正式解散且可以合法完成的对象使用本体 `DisbandPartyAction.StartDisband(party)`；当前 `code/DisbandPartyCampaignBehavior.cs` 确认该入口存在，注册 `OnPartyDisbandStarted/OnPartyDisbanded/HourlyTick` 等生命周期，原生有目标选择及正式合并。施工者需检查 `OnPartyDisbandStarted`、`GetTargetSettlementForDisbandingParty`、`CheckDisbandedPartyDaily` 和 `DisbandPartyAction` 的真实行为，确认到达绑定点后启动不会改走别处、重复结算或漏Hero；若本体重新选点，使用现有任务/正式解散入口合法锁定已批准目的地，不能伪造事件或提前销毁队伍。
- 计划安置与原 `DisbandSettlementService` 必须互斥/幂等：已在抵达阶段返乡/转移的真实数量不应在正式合并时重复操作；合并服务只处理真实剩余 roster/资源。如果有本轮专用 manifest，则执行该 manifest 而非再次调用常态招募优先级选择不同兵种。普通本体解散不在本次主动财政任务范围时维持原来的既有合法处理。禁止“先清空再补回”。存在失败/合法残余时，根据现有正式解散时序如实报告，不能把未安置但被 Clear 的士兵记为保留。若任务尚未正式开始且资源不可安置，可保留队伍、重新规划，而非进入不可逆正式解散后才发现冲突。
- **粮仓已明确**：`Garrison/Behaviors/GarrisonGranaryMenuBehavior.cs` 注释明确真实军粮仓为 `settlement.Town.GarrisonParty.ItemRoster`；`Garrison/Models/NewSettlementFoodModel.cs` 将民用 FoodStocks 与军粮分离，`GarrisonLocalProductionSupplyBehavior` 将 Grain 放入驻军 ItemRoster。粮食必须从待解散 party.ItemRoster 按实际 `EquipmentElement` 与数量转入真实驻军 ItemRoster，保留品类与数量，不能写 `Town.FoodStocks`、凭空换成谷物、重建一套军粮仓。若驻军不存在，使用现有合法 `AddGarrisonParty` 后再操作。检查现有军粮供给目标是否真是硬库存容量，若只是补给目标不把它变成新硬上限。粮食以 `ItemObject.IsFood` 等实际本体定义为准（核实属性），不要按名称推断；非粮食物资优先复用已有合法库存/仓库路径，不把无合法仓储路径的物资强行混入军粮仓。金钱、牲畜、武器等不擅自兑换。每个小批提交后核对 source/target 数量守恒。
- **俘虏**：财政优化主动解散时，在正式合并 `HandlePrisoners` 前使用定居点合法俘虏名册及现有 `TransferPrisonerAction` 等接口，将可保留俘虏转移到目标定居点。Hero 遵守原敌对关系及结束俘虏规则；普通俘虏不能仍无条件 `SellPrisonersAction.ApplyForAllPrisoners` 后声称转入库存。施工者核实普通兵批量转移、囚犯上限、事件和真实目标名册（`settlement.Party.PrisonRoster` 与 garrison roster 不是同一数据）；超出合法容量/不允许保留的俘虏按已有机制处理并分别报告，不随意新建俘虏账本或给金币。该规则只针对本次批准的解散资源安置，不修改战后解救俘虏、普通俘虏招募和其他用途。未查清普通俘虏批量转移 API 时必须补充反编译再施工，不以猜测的签名实现。
- Hero领主、正式解散/销毁、绑定释放、影响力等继续使用现有合法生命周期。禁止手工删除Hero或直接设置不可逆标记代替 `StartDisband`。已处理资源在正式合并时应通过真实剩余 roster 幂等，不创建第二个物资账本。对普通游戏解散保持原有条件，不把本次专用优化行为扩展到玩家。

### C3.2 在途与结算

只对真实已提交行动核算实际节省；在途未返回的封建兵、未转移的职业兵仍在源Roster、实际工资照常，不能提前释放源额度，不能豁免逃兵。计划分阶段记录预计即时和预计抵达结果，最终以真实 W0/W7、真实名册及实际质量值更新；无论是否达标都输出结果及未解决缺口，原因明确（安全、容量、身份、预算、版本变化等）。例如野战L4000/W3600，驻军L2000/W1800，实际调拨后W分别1200/3400，允许调整L到1500/3800，合计由6000降至5300；未真正调拨之前不可提前释放2500。目标硬上限4000，源6000。示例使用约定工资值，不假定真实游戏所有兵种线性。

## C4. 普通招募、升级及旧逻辑清理

| 条件 | 新付薪招募 | 免薪封建征召 | 士兵升级 |
|---|---|---|---|
| Clan实际>80%B | 禁止消费招募预算 | 可，其他门控通过 | 按独立升级条件 |
| 部队实际>90%L | 禁止 | 禁止 | 禁止 |
| 活动财政优化任务 | 禁止 | 禁止 | 禁止 |
| 达硬编制 | 禁止新增 | 禁止新增 | 可，其他门控通过 |
| 正常 | 现有预算/兵源/金币规则 | 现有来源/批次规则 | 现有XP/金币/马匹规则 |

所有允许项目仍需合法性校验。全局工资压力不能误作为“所有Clan部队一律停止免薪征召”的新规则；仅实际部队门控和活动优化任务使其禁止。明确区分正常招募、既有兵员转移、财政专用转移、驻军生产池、兵源池自身升级和野战/驻军现役升级。不要把封建兵池每周升级错误当成现役部队升级。玩家与特殊势力保持原有范围。

`DefaultAIRecruitmentModel.EvaluateRecruitmentCore`、`RecruitmentBudget`、`AiRecruitmentFinancialModel`、`RecruitmentSimulationState`、驻军招募协调器、真实 Fief mobilization/雇佣兵/俘虏招募/普通转移提交入口逐项核对；现有长期全部到期工资如果仍作隐性准入，改为已确认实际工资与七日预测分开，不取消真实购买+30日承诺费用。预演使用独立状态，真实提交再次验证，不在 getter 触发全局计划。80/90门控按实际，不因仅预测超过90就提前普通停招；预测超过100可合法触发优化，此时活动任务独立门控。

`NewPartyTroopUpgradeModel.GetXpCostForUpgrade` 当前用1亿XP阻止，改为真实AI准入路径（先查本体 `DefaultPartyTroopUpgradeModel.CanPartyUpgradeTroopToTarget`、`IsTroopUpgradeable`、实际批量执行入口及调用者）。如果证实真正执行使用 CanPartyUpgradeTroopToTarget，适配 active model override / 最小 Harmony 准入，保留合法升级的XP成本，不篡改询价。未核实入口不得声称所有升级已经阻止；需要补充反编译时执行本地审计并报告。避免玩家UI受影响，不为本任务改其他升级成本/兵种分配。

清理清单：`IsGlobalOptimizationOwner`、旧平均工资估算、独立 WarRest 资金目标/评分、旧每日返乡额度及只用于它的配置/汉化；审计 `PeaceDemobilizationModel/DemobilizationService/DemobilizationBehavior`、`AiForcePlanningModel`、`PartyForceCandidateService`、`PartyVisitExecutionService` 及 `Main.cs` 旧自动和平复员可达入口，移除与新财政优化冲突的固定裁员而保留普通本体解散安置、保存恢复及共享合法性；`ForceManagementFacade` 不再实例化退休独立求解器；保留 `IsAtFormalWar`、跨模块 war disposition registry 的其他消费者，不为无关政治功能删接口。确认原有固定招募人数/旧WarRest XML在基线已清理，不重复删除或恢复。删除无引用的旧日志键（base和CNs同步）、配置、死字段和过时注释。legacy save key 的兼容读取不等于业务仍使用，不可粗暴删除。

## C5. 验收、回归及发布门禁

### C5.1 V2核心求解验收（全部保留）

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

### C5.2 本次日志问题的针对性测试

| ID | 场景 | 期望 |
|---|---|---|
| R01 | 昂托有104普通兵，普通safe surplus=0；财政批准合法调入45，驻军硬容量/工资可承受 | 财政用途可通过规划、验证、提交；普通用途仍拒绝 |
| R02 | 埃卡尔仅8常规兵、目标空位76，部分可能为受保护封建兵 | 申请/批准≤真实可操作普通数量；无法满足缺口时明确部分或无可行，不反复申请76 |
| R03 | 财政方案中需要实际300、预测500 | 方案日志与求解输入一致，不再0/0；仅专业调拨也记录 |
| R04 | 绑定A、真实来源B、同Clan合法 | 到A归还B批次；A账本不被误写；错误地点/敌对B拒绝 |
| R05 | 多批次一批已返乡、后来战损或新兵加入 | 重算剩余真实批次；不按旧Progress重复裁员；不把新兵当成旧返乡批次 |
| R06 | 真实计划已达目标，旧任务还在；财政改善/恢复 | 取消不必要未执行行动，解除活动任务门控；已实际提交动作不重复 |
| R07 | Global+Local同时触发 | 只有统一Clan计划，局部约束也验证；不得每支部队都承担全Clan缺口 |
| R08 | 同一兵种有普通10、保护20（部分免薪），拟裁减15普通 | 上界10，不损坏真实batch；健康/伤员及XP符合权威实现 |
| R09 | 读档任务+批次+财政样本，已完成部分，原生逃兵/部队被俘或销毁 | 真实恢复完成后重验，不重复释放、返乡、转移；原生逃兵未改动 |
| R10 | 即时裁减导致W下降 | B在本次财政快照固定，不因W下降又立刻下降产生循环裁员 |
| R11 | 局部超限但Clan安全 | 局部日志记录真实该队W0/W7/L与90%目标，不误写Clan目标 |
| R12 | 连续相同 NoApprovedCapacity/NoFeasibleRecruitmentSource | 无每日新ID导致刷屏；发生可执行条件变化时重验 |
| R13 | 新建47人队伍，3000预留充足，46免薪封建兵可用 | 允许建军，不恢复50人门槛，实际额度转换/预留释放一次 |
| R14 | 边境驻军求援及供给护卫归队 | 保留正常人数下限/既有75调出保护/真实护卫容量，不恢复旧自动补员75/85%比例上限 |
| R15 | 非优化普通转移/普通本体解散、玩家招募/升级/驻军工资 | 不受财政专用准入或新日志之外的业务改变 |
| R16 | 无即将到期批次 | 预测与实际工资采用同一取整且相等；有1/3/5/7/8日批次只改变前四项 |
| R17 | 财政预算已超过阈值但某队本身安全且无优化任务 | 付薪预算门关闭，免薪征召可合法进行；不要用 Global=true 全Clan禁征召 |
| R18 | 无合法解可达90% | 最佳已验证合法部分解，未解决实际/预测缺口分别列出，不循环或强制越过保护 |
| R19 | 大量UI/升级询价、候选计算 | 纯读，不启动财政刷新、全局求解、额度写入或重复日志 |
| R20 | 普通士兵接收获救俘虏导致W突增 | 本体解救机制原样，军费重验；不新增接收准入或逃兵保护 |

### C5.3 测试方式与验收强度

1. 在本地查看 `ModifiedArmy/tools/Test-ClanMilitaryManagement.ps1` 的参数（当前 `-RepositoryRoot`），改为适用新公式/去重后的日志约束，保留唯一工资写入扫描与旧配置扫描。原脚本复制PowerShell Fiscal公式、匹配 `IsRecruitmentBlocked`、要求 `LogDailySummary`/`LogAllocationChanges` 存在；这些断言不能证明真实C#行为，删除过时要求，不能只改脚本让测试绿。新增可运行的 C# 纯模型测试：直接引用实际求解/分配/平滑/质量/预算逻辑（无需游戏时抽取明确输入合同并用真实生产代码），提供最小可控工资/合法性依赖，不再复制一份不同算法。测试真实 solver 的清单、两时间范围、全局/局部、源约束、排名与损失，不仅反射类型名。
2. 有 DLL 的本地环境：使用实际本体/Mod编译引用，验证真实工资模拟和原生 TotalWage、升级真实入口、事件订阅、保存格式、真实执行服务的可测试小单位。可按项目已有 harness 做测试，不能把模拟通过当成本体执行通过。若测试项目缺失，可建立最小同域测试适配，遵守代码组织，不加入生产假模型。对所有数值测试输出输入、预期、实际、结果。
3. 检查 `ModifiedArmy/tools/Invoke-ReleaseValidation.ps1`、`Test-ArchitectureReleaseGate.ps1`、`Test-RuntimeAcceptanceEvidence.ps1` 是否存在及实际参数，按根AGENTS运行适用检查；检查 `git diff --check`、真实 csproj 构建、现有静态验证、XML可解析、汉化占位符匹配、原SaveID/SyncData键兼容、唯一工资写入、重复任务入口、依赖方向。不要直接执行假定参数；以本地脚本实际帮助/内容为准。编译失败或关键行为测试失败阻塞依赖阶段，报告实际原因，不伪造。
4. 游戏验收需要实际新游戏+旧存档读档，至少持续多个游戏日（覆盖7日到期、战争/封地变化、持续亏损和反复日Tick）。高压场景应验证真实裁员/调拨/解散、普通AI补员、免薪征召、完整日志前后工资、Clan整体质量变化。对无游戏环境的施工标记 `BLOCKED: runtime evidence required`，不要把未观察到的行为标 PASS。可以提供游戏验收清单给用户，不宣称已有实际运行数据。
5. 使用 `ModifiedArmy(20261208-163021).log` 做离线回放只可作财政稳定性辅助：原始日志不是每个Clan每日一个固定时点样本，含 RosterChanged、Loaded、Daily 等多种记录，且有整数显示/去重。选每天真实Daily有效样本，按可证实日期关联；不能把931条摘要当931游戏日逐条推进EMA。A02是单步算例，不是完整历史回放；日志不足以证明新公式最优。新运行仅保留关键日志，可在测试环境采集受控样本做验证，不恢复常规刷屏。

## 3. 最终施工检查表（不能只提交部分实现）

- [ ] A：平滑样本持久化、实际采样及读档幂等、重大事件顺序、财政/军事解耦、额度及预算账本、日志降噪。
- [ ] B：全Clan虚拟池、实际/预测精确工资、质量双目标、分组贪心+有界局部搜索、最弱先比较解散、完整计划与合法部分解；实际C#行为测试。
- [ ] C：立即裁员、精确财政调拨三层准入、工资额度同步、绑定地真实返乡、多批次、任务恢复及失效、主动正式解散及资源安置、普通招募与升级准入、清理旧入口、完整诊断。原生逃兵和解救俘虏不动。
- [ ] 编译与适用测试真实PASS/FAIL/BLOCKED，报告未完成门禁和已知风险。

交付报告必须列出当前 HEAD、工作区状态、新增/修改/删除文件、每阶段业务完成状态、测试命令及原始结果、仍未验证的接口和运行用例。明确是否实际触发了立即裁员、真实调拨、正式解散，而不是仅在代码中有方法/字段。不得自动提交或推送。

## 4. 未决工程核查与实施选择（不是额外业务规则）

- 当前远端基线已读取相关核心源码；本地未提交变化、本体DLL实际AI批量升级执行点、普通俘虏批量合法转移接口、正式解散目标控制、完整保存格式以及实际 `TotalWage` 取整仍由Codex现场确认。不得按示例方法名猜测接口。
- 七日指数平滑系数已获用户同意，未对完整历史财政序列进行闭环游戏验证。G实时指授权财政刷新时实际余额；不在getter改变快照。平滑使真实收入结构突变的响应变慢，用户已接受不额外加紧急阈值。
- 新增 SyncData 键建议、同级权重整数分配算法、有限搜索上限、日志去重粒度、过渡schema迁移属于实施细节；按仓库规则与可运行测试验证，具体选型记录在报告，不扩大业务范围。
- 本方案明确允许逐小单位真实提交、部分成功及既有恢复合同，不授权新的通用业务回滚/反向补偿/失败冻结。如发现必须新增，按AGENTS说明实际风险并标记相应门禁；其余独立已授权任务仍完成。
