# ModifiedArmy — Clan 财政与军事管理简化重构：Codex 施工方案

> 日期：2026-12-11。仓库 `GuihuaZhou/bannerlord`，远端 `main` 核查基线 `c4c45aab9d06f89fc490959056b915ca8d077404`（`fix(ModifiedArmy): correct clan finances and military management`）。本文件是施工指令，不是实现或验收报告。它**整体替代未实施的 V4 六阶段施工方案**及其中 B/C 的复杂算法。已实现且有效的 V4 A/D/E/F 部分保留，不回滚整笔提交。建议文件放在 `D:\workspace\bannerlord\file\ModifiedArmy_Clan_Fiscal_and_Military_Management_Simplified_Codex_Plan.md`。

## 0. 施工约束与交付范围

### 0.1 Codex 开工前核验（必须执行，不需要再次等待常规批准）

1. 在 `D:\workspace\bannerlord` 执行 `git rev-parse --show-toplevel`、`git branch --show-current`、`git rev-parse HEAD`、`git status --short`。确认本地 HEAD 是否等于/包含上述基线；如有后续提交，以实际源码和本方案业务合同为准，核查差异，不覆盖用户变更。不自动切分支、reset、拉取覆盖、提交、推送或部署。
2. 读取根 `AGENTS.md`、`ModifiedArmy/CODE_ORGANIZATION_RULES.md` 及本地实际存在的适用层级 `AGENTS.md`。远端本次查询 `ModifiedArmy/AGENTS.md` 返回 404，不能假设它在本地不存在；若存在必须读。读取 `ModifiedArmy/baseline/V4_Implementation_Status.md`。它明确 B/C 未实现、A/D/E/F/G 部分完成；不能以 commit 标题判断实现完成。
3. 先沿本文第 2 节列出的实际调用链核查入口、读写 owner、SaveData、已安装 DLL API 和本体反编译。远端 `code/DisbandPartyAction.cs` 未找到，`code/DisbandPartyCampaignBehavior.cs` 已核查；本地用 ILSpy/实际 DLL 补查 `DisbandPartyAction.StartDisband` 签名、调用副作用、事件时序及 `MobileParty.TotalWage` 整数口径，不猜测。若新版本签名不同，保留有效行为后最小适配。
4. 用户此前已明确接受临时解除**缺少游戏运行、长期运行、存档回归证据而阻塞代码施工**的限制。此次授权延续至本方案：允许在这些验收为 BLOCKED 时完成独立及依赖代码；保留真实 API/Harmony、编译、核心行为测试、资源守恒、存档兼容和原生 AI 安全门禁。不要修改 `AGENTS.md`、测试矩阵、保护文件以获得假 PASS；不把临时授权当成发布 GO。新发现真正资源一致性风险需要按 AGENTS 处理；不得自行增加回滚/反向补偿/领域冻结。
5. 按阶段 I（额度与状态）、II（每日优化及执行）、III（清理和回归）连续施工并分别验证。技术门禁失败先修复；缺少实际游戏验证如实 BLOCKED，不因这一点提前结束任务。各阶段只提交报告，不擅自 git commit。若用户指定仅做某阶段，按该阶段的中间态边界交付。
6. 仅修改 ModifiedArmy 和其测试/报告的相关路径。保持 ModifiedPolitics 的战争倾向集成、其他模块、兵源生产、军事制度、文化、装备、政治、军团评分、建军人数目标、本体正常招募/复员、玩家行为不变。不要修改历史 `ModifiedArmy/ARCHITECTURE.md` 规避门禁。

### 0.2 本轮目标与非目标

目标是让 AI 氏族在每天一次的军事财政管理中，合理分配有限工资额度，避免持续超支，保住封地并尽可能维持至少一支有效野战部队；允许不最优的决策。禁止重新实现全局组合优化/整数规划/全 Clan 虚拟名册搜索；不要以财务精度为理由复制一套财政、兵员、资源、任务账本。继续使用本体和既有 Mod 权威接口。

## 1. 最终业务合同（覆盖旧文档冲突项）

| 规则 | 最终设计 |
|---|---|
| Clan 财政 | 保持既有 `ClanFiscalModel`、EMA、真实采样、储备/收入/现金及承诺预算公式 |
| 现役初始额度 | `min(hard, ceil(1.1 × 实际日工资))`；正常读档不重复重置已经初始化的合法额度 |
| 野战硬上限 | 6000 |
| 驻军硬上限 | 3000，替换旧 4000 |
| 新建野战 | 固定预留并转换为 3000；不按实际工资重新设初始额度，不恢复固定50人创建门槛 |
| 正常发展 | 每日每对象最多增加 500，而非 10%；合法零额度空编启动也统一最多500（非满编、Clan有剩余额度） |
| 分配优先级 | 驻军 > Clan 首领主部队 > 其他野战；同档按需求比例分配 |
| 闲置回收 | 优先其他野战、主部队、驻军；保留 `ceil(1.1 × max(W0,W7))`，受硬上限约束；只在总额度不足或更高优先级合理需求存在时回收 |
| 真实工资 | 保留现有本体工资、建筑/Perk/文化/政策/战时倍率/封建免薪计算修正 |
| W7 | 七日后的**每日**工资，不是累计七日工资；保留现有显式免薪计算 |
| Clan 付薪招募 | W0 > 80%B 禁止，≤80%B 恢复；保持其他已有准入和免薪豁免 |
| 单队 80% | W0 > 80%L 且未满编时可申请正常增长；额度不足/硬上限仍限制 |
| 单队 90% | W0 > 90%L 停止现有适用的招募/升级；保留已有封建免薪豁免和活动任务约束，不扩大禁令 |
| 单队 100% | 实际或 W7 > L，先无损分配，再局部优化，已激活后双指标 ≤90%L 解除 |
| Clan 压力 | W0>B 或 W7>B 启动；激活后双指标 ≤90%B 解除；中间保持 |
| 建军 | 财政优化期间不创建；正常且未分配真实额度≥3000才可进入原生创建链；每次正式事务再校验 |
| 每日一次 | Clan 每游戏日启动至多一次完整优化（含局部处理）；允许该轮内分批实际裁员；其他事件更新数据/状态，不能再次启动优化 |
| 裁员排序 | 先按部队优先级/质量/人数；兵种使用既有质量评分÷原始工资，从低到高；同等原始工资优先保留封建兵；免薪且七日内无相关收益者不裁 |
| 裁员数量 | 单支部队局部副本精算包含全部减免的 W0/W7 边际差额，实际分批提交；不得只按基础工资估算最终人数 |
| 最低有效兵力 | 75名非Hero在册士兵（普通、职业、雇佣、封建，含伤员）；不是创建门槛，不按编制比例；局部财政裁员也不得无理由突破野战75 |
| 保留至少一支 | 优先维持75人及以上有战斗力的野战力量；财政极端困难允许全部正式解散，主部队不是绝对保护 |
| 兵员安置 | 可将领薪或7日内将领薪的封建兵返乡；职业/雇佣普通兵可向合法同 Clan 绑定驻军调拨，须有真实净工资节省；优先预测情形，和平/战时均可 |
| 解散前比较 | 当拟解散弱小部队时，比较其与其他可保留75人的野战部队（含主部队）局部裁员，按质量损失/有效工资节省选更合理者；不全局求解 |
| 正式解散 | 仅当前 Clan 实际 W0>B 且已无较合理裁员手段时才允许（局部超支先修复/裁员，不自行解散）；仅预测压力或实际处于滞回带不启动新的财政解散；同时最多1支/Clan，使用本体 `DisbandPartyAction.StartDisband`，不提前结算，不自建解散系统 |
| 驻军 | Clan 全局最后裁减；非边境优先，同组质量较低、人数较少优先；围攻/高优先级军事保护不裁；独立局部超支不必等待野战全部解散 |
| 日志 | 玩家所在王国；关键状态/实际事务/可行动异常，汉化、去重；不增加兵源周报 |

### 1.1 口径、术语及工程边界（请勿擅自延伸）

- `B` 为 Clan 当次授权财政快照的军事工资预算；`L` 为实际已分配单队额度；`W0`/`W7` 是该对象或 Clan 两维真实工资（独立）。全 Clan 预算不是实际金币，工资额度不是实际工资。闲置额度回收不会降低 W0/W7。
- 全局 W0/W7 统计所有受管理 Clan 实际野战及驻军付薪对象，包含暂时不可裁、在军团/战斗中及已进入正式解散但尚未结束的对象。驻军所有权取 Settlement.OwnerClan，不错误使用 LordParty 判定过滤驻军；去重。玩家、雇佣小家族等按现有 `IsManagedClan`/`ManagedPartyPolicy` 排除，不扩大适用范围。
- 主部队 `LeaderHero == clan.Leader`，不是玩家 `MobileParty.MainParty`。75使用 `FieldTroopQualityModel.EvaluateRoster(...).RegularCount`（非Hero人数）；包含伤兵、不含俘虏，质量模型不变；50个免薪封建兵+25职业兵=75。75只是财政减员到解散的分界，不认为75必然有战斗力，不设额外最低质量分数或新部队比例。
- 工资和人数使用非负整数、乘法用 long；安全目标 `floor(9L*B/10)`（局部为 L），严格 `>` 触发、`<=` 解除。B=0 有效财政仍允许优化；无效财政暂停破坏性操作，不能把无效当作零预算。
- **严格执行频率**：实际资源改变以后读数必须更新，但不调用第二次优化；禁止同日读档重跑。每日一次包括选择本日允许的路径、分批裁员和至多启动一支正式解散，不是每人一天一批。到达执行已批准任务仍走原事务，不属于新一轮每日决策。局部任务只处理自己的超支，不能通过局部入口绕开全局每日门禁。
- **关于未明确的边界，采用保守的施工默认**：已合法初始化的旧存档不做全量额度重置，4000→3000仅钳制超硬上限驻军；本体解散已有 Mod 资源钩子保留，不新增专用资源安置，不绕过真实封建兵账本。若全局仍有野战但其全部受军事保护或对相关缺口没有任何收益（例如完全免薪且7日仍免薪），不为形式上的“全解散”主动消灭零收益部队；也不擅自突破驻军最后裁减顺序；记录未解决缺口，等待下一日，局部驻军超支仍按局部合同处理。若希望允许此时直接全局裁驻军，应单独确认该例外；本方案不暗中新增。仅预测压力时同样不借局部状态解散。相关边界要有测试、写入交付报告。
- 不再引入旧 V4 的1.5权重、全局虚拟Roster、全局候选池整数搜索、按工资占比分摊 Clan 缺口、跨多个目的地最大净节省搜索、全局财政在途预留/精确持久化清单。单支当前 roster 或一对源/目的 roster 的短生命周期预演不是被禁止的全局模拟。

## 2. Git 基线的真实调用链和缺陷（本次核查，不是推测已实现）

以下运行时相对路径均相对于 `ModifiedArmy/ModifiedArmy/`。行号对应 `c4c45aab`，施工后用方法名定位，不以旧行号硬贴 patch。

| 路径 / 已核查方法 | 基线行为与必须修改点 |
|---|---|
| `PartyManagement/Finance/Patches/ClanFinancialEvaluationPatch.cs` 1–28；`code/ClanVariablesCampaignBehavior.cs` 365–432 | Harmony Prefix `MakeClanFinancialEvaluation` 调 `EvaluateClan(clan, Daily, true, true)` 并跳过原生额度写入。原生 `DailyTickClan` 调它后才计算当日 GoldChange；这是已有每日唯一入口，不能另挂一个全图每日优化同时执行。 |
| `PartyManagement/Finance/Models/ClanMilitaryManagementModel.cs` 12–15,47–169,171–223 | 硬上限6000/4000，新队3000，零启动300。回收先按实际工资底线，另有按max(W0,W7)供受分配；主队/驻军同级，边境权重3与其他2，增长10%。全局仅>100%判定，无滞回。替换为第3节合同。 |
| `PartyManagement/Finance/Contracts/ClanMilitaryManagementContracts.cs` 24–71 | `PartyWageInput`、`WageLimitAllocation`、`ClanMilitaryManagementPlan` 已有 W0/W7/L/Hard/StableId、LocalPressureParties、RequiresGlobalOptimization、RequiredActualSaving/ForecastSaving 等，优先扩展既有合同，不新财政对象体系。StableId 当前 PartyId 优先；驻军可能创建/销毁导致 ID 变化，持久化局部状态用明确 SettlementId 区分。 |
| `PartyManagement/Finance/Services/ClanFinancialEvaluationService.cs` 25–180,183–223,225–288,302–357 | `EvaluateCore` 每次调用都会 `Plan`+`MilitaryWageAllocationService.Apply`；持久化增长 ledger；`RefreshFiscal` 正常新日更新 EMA；非日常调用也可能写额度。当前 pending followup 注释说留 dirty，但 finally 实际清除第二轮 pending。需要拆分每日写额度/优化与非日常刷新，防递归。`GetUnallocatedWageBudget` 已从 live limits + reservation 读取，保留。 |
| `PartyManagement/Finance/Behaviors/ClanMilitaryManagementBehavior.cs` 28–99,101–153 | 当前注册 Loaded/NewGame、封地易主、战争、销毁、解散、MapEventEnded，**没有 DailyTickClan 订阅**。已保存 schema=2、growth day、EMA。新增轻量日标记和滞回状态，保留原键，非日常事件不新开优化。 |
| `PartyManagement/Finance/Services/MilitaryWageAllocationService.cs` 33–118 | `TryReserveCreation`、`ConvertCreation`、`ReleaseCreation`、`Apply` 为额度权威写入口。保留3000 token 和 live allocation，不在优化器直接 SetWagePaymentLimit。 |
| `PartyManagement/Finance/Models/FiefWageForecastModel.cs` 17–61、`NewPartyWageModel.cs`、`WageResultComposition.cs` | 已有显式免薪表、dummy roster 工资 helper、七日预测、本体最终值 flatten/战时修正与整数口径。复用，不复制建筑/Perk公式。active model fallback 不能当精确预测证明；见第4节。 |
| `Recruitment/Models/RecruitmentSimulationState.cs`、`DefaultAIRecruitmentModel.cs`、`PartyManagement/Finance/Models/AiRecruitmentFinancialModel.cs` | 现役招募虚拟名册及边际工资修正已实现，计划中新队估算仍有已知近似，保持现状并在真实初始兵员提交前现有审批复核，不为本轮财政重写普通招募。 |
| `ForceManagement/Models/FieldTroopQualityModel.cs` 24–59 | 已有 T1–6 质量10/20/40/65/85/100，`EvaluateRoster` 非Hero人数/总质量/平均质量，直接用。 |
| `ForceManagement/Services/FinancialOptimizationExecutionService.cs` 41–157,160–241 | 当前 `TryDismissOrdinary` 按单Party分摊缺口，任何 route approved 都直接跳过裁员；单兵差值重复用于 actual/forecast，调用旧 Solver；主动解散必须当前同Clan绑定城且所有人能安置，无75和预测禁止。替换执行入口及决策，保留安全资源写方式。 |
| `ForceManagement/Models/MilitaryPersonnelOptimizationModel.cs` 74–354 | 旧 Layer/SearchLayer/DFS/组合枚举等；替换为简单排序和小范围决策或删除旧类并改真实调用/测试，不能保留并行活跃优化路径。 |
| `ForceManagement/Behaviors/AiForcePlanningBehavior.cs` 491–499 | `EvaluateParty` 每次先 `TryDismissOrdinary` 并打日志，再 `Coordinator.EvaluateParty`。必须移除副作用入口，否则每日 Clan 决策重复裁员。正常 recruit/peace 等保留。 |
| `ForceManagement/Services/WarRestPlanningService.cs` 28–100,158–308 | `BuildContext` 读取当前 Plan，`AllocateClanDeficit` 264–299 将全局缺口分摊野战，绑定地候选和真实源批次查找可复用。删除分摊，改为本轮明确选择/既有任务重验；不得由普通 per-party planning 自行创建财政任务。 |
| `ForceManagement/Models/WarRestPolicyModel.cs` 16–147 | 当前批次按基础工资×战时倍率，职业兵仅战时+actualNeed，平均工资×战争差估计；人数可能大于普通兵真实可用数。改为局部精算与真实容量，支持仅预测和和平。 |
| `ForceManagement/Services/PartyForceCandidateService.cs` 32–83,509–534；`ForceManagement/Models/AiForcePlanningModel.cs` 15–168 | `BuildContext` 自动 `WarRest.Evaluate(BuildContext)`，`BuildDailyPlan` 自动选 WarRest；`GetFinance` 不填实际/预测节省导致0/0日志；`IsProtected` 包含军团、战斗、目标、饥饿、围城、native avoidance。复用保护，限制 fiscal task 创建权在每日协调入口。 |
| `ForceManagement/Missions/PartyForceTaskCoordinator.cs` 32–67,78–92,220–297；`PartyForceTaskPersistence.cs` 17–163；`ForceManagement/Contracts/UnifiedForceContracts.cs` 130–154,200–256 | 现有唯一任务 owner，TaskId/Version/Intent/SourceKind/TargetSettlement/SourceBatchId/RequestedCount/Progress/Status/OwnsMovementOrder；存档9/12/13字段，保持兼容；不新建财政任务系统或序列化全局计划。 |
| `ForceManagement/Missions/PartyVisitExecutionService.cs` 227–298 | Professional 到达用 RequestedCount−Progress 走 `FinancialOptimization` 调拨；Fief 到达按真实批次重验；`ApplyResult` 记录真实提交。改为实际压力、75、合法源/目的、净节省复验，保持真实进度、operationId与journal。 |
| `ForceManagement/Models/PartyExchangeModel.cs`、`ForceManagement/Services/PartyExchangeService.cs` | 已有财政用途、硬容量/普通兵和驻军4000上限相关路径，但使用通用招募选择，部分预测用 RoundedResultNumber；补齐现有额度、真实净工资、W7、计数与重验，统一3000常量。不影响非财政正常调兵。 |
| `ForceManagement/Behaviors/FinancialDisbandBehavior.cs` 13–78 | `modifiedarmy_financial_disband_v1` marker + `IsApproved`/`HasActiveForClan`/`Approve`、销毁/读档清理。沿用，避免 stale marker 和重复启动；仅辅助生命周期，本体 IsDisbanding 权威。 |
| `Recruitment/Patches/DisbandPartyGarrisonMergePatch.cs`、`ForceManagement/Services/DisbandSettlementCoordinator.cs` 20–161、`DisbandSettlementService.cs` | 本体解散现有 Mod 钩子已经处理封建服役、普通兵归宿、俘虏及部分财政标记专用粮食/俘虏逻辑；**不新写替代本体的解散/资源搬运系统**。核实现有钩子与 StartDisband 的调用，不扩大现有行为，不重复清理。 |
| `code/DisbandPartyCampaignBehavior.cs` 231–301,339–413 | 原生自行选择目的地，可能不是当前 Clan 封地；解散合并至同势力驻军等由原生生命周期控制。不得强制改目的地、假设所有原队工资必然节省。 |
| `Recruitment/Patches/HeroSpawnSettlementPatch.cs` 38–90、`PartyManagement/Services/PartyCreationCoordinator.cs` | 已修复 native entry/loop 空栈 gate 与正式预留，保留；本轮在纯读 CanSpawn 和正式 TryReserveCreation 增加财政压力/在途解散门禁，不再次改 IL 注入位置。保留原 rebel 特殊分支，不把它变成新业务。 |
| `ForceManagement/Behaviors/CampaignRecoveryCoordinator.cs` | 已有 Ready/rebuild/reservation cleanup；执行必须等真实批次/绑定/任务恢复完成。新旧档都不在 OnLoaded 直接裁员。 |
| `PartyManagement/Finance/Diagnostics/ClanMilitaryFinanceDiagnostics.cs` 27–279、`PartyManagement/Diagnostics/PartyCreationDiagnostics.cs` | 当前财政计划0/0、无操作日志过多；按真实缺口与状态输出，正常拒绝静默。 |

### 2.1 之前运行日志的回归观察（仅证据，不是本轮测试结果）

上一份 `ModifiedArmy(20261210-152908).log` 的前次完整分析：约23游戏日，6880行，Error 0、Warn12；37个 Clan、862财政快照；303次即时优化记录却未实际裁减普通兵，旧算法仍活跃；财政调拨失败重复，少量封建返乡成功。戴·佛尔坎无野战部队时出现两驻军超支（B3895，W4352，90%目标3505，缺847）；本轮必须支持驻军最后裁员与独立硬上限。胡尔德莉莲只有14普通兵却申请26、伦格尼尔斯瓦尔纳58申请190，需约束真实可用数。旧档恢复105绑定记录、102成功、3未绑定、0冲突；日志19次建军成功并完整预留转换释放，未见工资额度不足正式创建失败。攻占驻军与军团行为已见正常路径，应回归而非重写。

## 3. 阶段 I：额度管理、财政压力与每日入口

### 3.1 保持财政公式与采样时序

`ClanFiscalModel` 和 `FiscalSmoothingModel` 不改公式。V3/V4 当前预算合同（核实实际公式，不另写一份）：

```text
Nbar = 首次 Nraw；正常新日 (6*NbarPrev+Nraw)/7
Ebar 同理；同日重大事件不推进样本
R = max(30000, 0.4*G, 14*Ebar)
S = max(0, G-R)/30
I = Nbar>=0 ? 0.7*Nbar : 1.5*Nbar
B = floor(max(0, W_at_fiscal + S + I))
F = Nbar>=0 ? 0.1*Nbar*7 : 1.5*Nbar*30
C = 0.1*max(0,G+F-R); P=min(C,max(0,G-R))
```

每日开始捕获一次授权财政快照 B；本轮裁员/任务提交后只重读军事工资、分配状态与招募剩余承诺，不用下降后的工资搭配旧的平滑收入再次计算 B，防止追着下降的预算继续裁员。非日常封地/战争重大事件可按现有合同重新获取财政快照，若处于本轮执行中只合并 dirty，不替换本轮固定 B。正常本体 `DailyTickClan` 金币支付仍正常执行，不能把优化从 Prefix 扩展成跳过原生整个 DailyTickClan。注意已核查原生 `MakeClanFinancialEvaluation` 在当天金币计算之前：若选择现有该调用中的每日执行，同日支付基于真实改变后 roster，这是本体实际顺序，不手工补扣/补偿。优先复用该入口；若实际 DLL 回调安全要求在原生日结之后执行，限定一个经过验证的日结末端入口，禁止同时两个入口。

### 3.2 分离每日额度写与日内只读刷新

建议改 `ClanFinancialEvaluationService` 现有入口，不扩展多套服务：

- `EvaluateCore` 核心支持明确的 evaluation purpose（例如 `DailyAllocation`、`Initialize`、`RefreshOnly`），或最少参数；原 `allowDailyGrowth` 不能被误解为允许破坏性优化。只有唯一每日入口执行全量回收、再分配、普通500增长；初始化例外只给真正未初始化/非法额度对象设置合法值。新建3000正式转换保留；封地易主/新增驻军处理必要初始化和硬上限钳制，不触发正常增长。
- `CaptureInputs` 继续读取真实 roster、所有权、`TotalWage`、forecast、实际已分配限额。非日常 `RequestMilitaryEvaluation`/`EvaluateClan(reason!=Daily)` 只刷新可信财政/军事快照、滞回、招募门控及缓存，不能调用每日 `Apply` 写全 Clan 额度。普通 getter `TryReadMilitary`、`TryReadFiscal`、`GetUnallocatedWageBudget`、UI、询价全为读，不触发解散/裁员/预留。
- 每次优化成功真实提交后同步捕获当前 W0/W7、L、兵员数、保护状态，不推进 EMA、每日增长或每日优化日标记。若提交调用原生事件再次 `RequestMilitaryEvaluation`，只标 dirty；当小单位事务结束后合并一次无增长刷新，第二次回调留待下一个合法事件，不能在 finally 无条件清除，也不能无限递归。日志不可作为触发器。
- 日内可更新压力进入/退出和付薪/建军 gate，不额外开启优化。例如战争发生后可立即关付薪招募和建军许可，裁员等到下一日。`IsRecruitmentBlocked` 读取对应真实 W0、L 及有效 Clan 快照，区分普通付薪 Clan gate 与原有免薪例外。核查 `GarrisonRecruitFromPrisonersBehavior`、正常 AI 招募、升级、初始建军是否正确读取当地 Settlement 额度（不能只看 field PaymentLimit）；维持现有各来源准入和预算口径。

### 3.3 初始化和3000驻军上限

- `ClanMilitaryManagementModel.GarrisonHardWageLimit = 3000`；`FieldHardWageLimit=6000`、`NewPartyInitialWageLimit=3000` 不变。用唯一常量贯穿 `CaptureInputs`、`PartyExchangeModel`、`PartyExchangeService`、现有正常驻军上限相关消费；全仓检索字面4000/300/10%只修改确属军事工资的活跃代码，不误改军团/兵源/其他常量。
- `Init(W0,hard) = min(hard,ceil(11L*W0/10))`，W0=0时0。保留 `schemaVersion` 现有旧档迁移；已经合法初始化的 schema2 不强制全部重置，以免正在服役的新队3000或此前分配被读档改变。超过新驻军 hard 的对象钳到 `min(3000,ceil(1.1*W0))` 或直接 `min(oldL,3000)` 的区别必须明确：**本方案采用后者，仅钳制既有已初始化额度**；真正初始化/无效负值用前者。若 W0>3000，工资不伪造，形成局部压力后在每日优化执行。不得把当前超硬上限标记成需要全档迁移。
- 新队正式创建使用既有 `TryReserveCreation`→`ConvertCreation`→`ReleaseCreation`；转换后保持3000，直至后续合法每日分配/回收，不在初始兵员招募或同一读档回调中改成110%。现有绑定/预留事务不改。
- garrison 对象尚不存在时记录 Settlement 真实额度，预算时不可双计已存在 garrison；在零额度合法空编需求出现时每日最多500。实际已满编不参与正常增长。

### 3.4 工资额度回收、严格优先级及比例分配

预算的分配余额：`A=max(0,B-pendingCreationReservations)`；`U=max(0,A-sum(L_i))`。`L_i` 是真实当前额度；不把待完成返乡、调拨、解散算成可用额度。用真实 `MilitaryWageAllocationService` 写入且同Clan归属重验。

每个对象计算 `keep_i = min(hard_i, ceil(1.1*max(W0_i,W7_i)))`，`idle_i=max(0,L_i-keep_i)`。在此之外不偷回收仍需用的工资额度，不把110%保留规则变成所有对象无条件每天上调到110%。如实际/预测已超过硬上限，保留上限仍 hard，不能通过增加限额消除实际超支。

每日流程：

1. 合法初始值/硬上限钳制后统计实际/预测/已分配。若 `sum(L)>A`，按低→高优先级回收闲置，够用即停；同档按可回收量比例或确定性稳定ID顺序（本方案为减小实现复杂度采用**可回收量降序、稳定ID**，只用于回收而非分配）。只在必要时回收，不无条件满编每天 shrink，避免10%缓冲/增长500互相抵消；满编不再参与日常增长，满编闲置可按同样公式回收。
2. 高优先级有合法实际/预测超限修复或正常500增长需求，而现有 U 不足时，可回收**严格低优先级**的 idle；不得为了低优先级发展回收高优先级正常额度，也不得让同级两队反复互相回收。低档未使用额度按 1 的顺序回收。只有真实缺口/合理需求才回收，不扩大已预留创建token。
3. 无损修复：`needRepair_i = max(0,min(hard_i,max(W0_i,W7_i))-L_i)`。按驻军、主部队、其他野战三档分配，同档按需求比例。此步骤可超过500，仅解决已发生/预测工资超现额，不被正常增长上限限制；不得直接分配到硬上限而无需求。预算不足时允许合法未解决局部缺口，不能借用假余额。
4. 正常增长：已满编/解散中/本日已获正常增长/受管理范围外不增长；`L==0 && W0==0` 合法空编启动，否则 `5*W0 > 4*L`，申请 `min(500,hard-L)`。为避免滞回优化时扩大无关发展，**先完成超限修复、压力计算；活跃全局财政优化时不做普通发展性增长**（只修复现有合法工资），财政恢复后下一正常日增长；保持付薪80% gate独立。正常增长可使用余额，也可在高档需求存在时回收更低档真正闲置额度；不降低别人 actual/forecast。每个对象一天总正常增长最多500；分得小于500亦视为当日正常增长已发生，沿用 ledger 一次授权语义。
5. 同档比例分配：给定实际 `pool=min(U,sum(need))`，`grant_i=floor(pool*need_i/sum(need))`，余数按小数余量降序、稳定ID分配，不超过需求/硬上限/总余额；纯整数 long。不要复用旧 `Weight=3/2` 或跨档权重，先满足一个档的可满足需求后才给下一档。同一档先修复后正常发展；所有合法超限修复优先于纯发展，避免为扩张而裁员。分配后校验每对象L合法、预留不受影响，`sum(L)+pending≤B` 或如实报告无法回收的差额，不能因此把真实未超支的 Clan 标为需要裁员。
6. 最后按当前 W0/W7 与新 L 计算压力。若只有总额度超 B、但实际与预测均≤B且无先前活跃压力，则**不因账面额度超额触发全局裁员**。记录 `AllocationOvercommit`，等待自然消耗/下一日；不得突破保留110%约束来追求账面等式。若确有全局/局部实际或预测缺口再启动第5节。分批实际裁员完成后当日只复核实际工资，最后可再应用一次本轮未执行的无损回收/修复（不额外正常增长、无第二次优化），或留待下一日；本方案默认后一种，减少同日反复写额度。

**示例**：正常发展余额500；两驻军各申请500、主队500、次要队500，则两驻军各250，主队和次队0。驻军实际超额需要800且余额足，修复800不受500限制；此后正常发展当日最多500。L3000,W0=1000,W7=1500 的 idle=1350。若 W7=2800，keep 被硬上限钳制，不能以W0低为由回收必要额度。

### 3.5 全局/局部压力滞回与当日授权

在现有 `ClanMilitaryManagementBehavior.SyncData` 增加少量 primitive 字典；建议键名（具体经现有命名冲突检查后使用）：

- `modifiedarmy_military_global_pressure_v1`：ClanId→int(0/1)，或仅保存 active id。
- `modifiedarmy_military_local_pressure_v1`：稳定键 `field:<PartyId>` / `garrison:<SettlementId>`，同时核实当前 Clan 归属，易主时不把旧 owner 状态传给新 owner。可用 ownerId 前缀，避免重复 key。
- `modifiedarmy_military_last_optimization_day_v1`：ClanId→game day。若另需额度每日授权，优先共用同日标记而不是增加新的全量 ledger；使用现有 `_growthDays` 保存普通增长结果。上述只是控制状态，不是重复资源账本。

现有 `_schemaVersion`、`modifiedarmy_military_wage_growth_days_v1`、`modifiedarmy_fiscal_smoothed_income_v1`、`modifiedarmy_fiscal_smoothed_expenses_v1`、`modifiedarmy_fiscal_sample_day_v1` 保留。不要为了添加 primitive key 修改 SaveableTypeDefiner IDs、旧 task schema 或重置 EMA。旧档缺新 key 初始化为空；根据当前 W0/W7 是否>100%启动，90–100%不能无事实推断 active；有效旧财政任务也须重验。无效快照不清除已激活事实，不产生裁员。清理无效Clan/Party/Settlement和归属变更状态，不能让同一ID复用继承旧任务；Campaign 重置清理运行态。

```text
Safe(B) = floor(9*B/10)
GlobalActiveNext = valid ? (previousActive
  ? (W0>Safe(B) || W7>Safe(B)) : (W0>B || W7>B)) : previousActive
D0 = GlobalActive && valid ? max(0,W0-Safe(B)) : 0
D7 = GlobalActive && valid ? max(0,W7-Safe(B)) : 0
LocalActiveNext(i) = valid ? (previousLocal
  ? (w0_i>Safe(L_i) || w7_i>Safe(L_i)) : (w0_i>L_i || w7_i>L_i)) : previousLocal
ActualOver = W0>B                 // 仅此允许启动全局解散
ForecastOver = W7>B
PaidGate = W0>0.8*B
```

全局覆盖局部优先级；不要在全局和局部同一对象同时跑两套减员。全局轮完成/被安全限制阻塞后，仍存在真实独立单队超限的对象才可按局部处理；局部操作只对目标队伍，不扩大 Clan 缺口、不借局部压迫解散本不该解散的其他队。**全局仅预测超支时禁止一切由该全局压力派生的解散**；独立局部实际超L仍先额度/裁员，主动正式解散只在 Clan 实际也超B时由全局统一入口决定（保守默认，避免健康Clan仅因单队分配不合理损失整队）。局部75人以下且无法修复时记未解决，等待下一日而非自动解散。已被原生其他原因启动解散的部队不干预。

### 3.6 唯一每日执行入口与重入保护

`ClanFinancialEvaluationPatch.Prefix` 继续只替换受管理 Clan 原生限额分配，其他 Clan `return true`。在现有每日入口引入 `RunDailyClanMilitaryManagement`（名称可按实际职责定）或等价服务：

```text
OnNativeDailyEvaluation(clan):
  if !managed: allow native
  ensure recovery Ready for any mutation
  if alreadyStartedToday(clan) or inDailyRun(clan):
      refresh-only if needed; return
  evaluate valid fiscal and capture current inputs
  if !valid: refresh diagnostics; do not mutate or advance daily execution
  mark day started BEFORE first allocation/roster/task mutation; set inDailyRun
  try:
      apply lawful daily allocations once (including pressure state)
      if globalActive or independentLocalActive: run simple optimizer (stage II)
      refresh final W0/W7, live limits, active status; summary
  finally:
      clear inDailyRun, coalesce pending read-only refresh
```

- `CampaignRecoveryCoordinator.Ready` 具体 API 以当前代码核验；未Ready允许安全初始化和记录，不允许裁员、创建财政任务或主动解散。首次 ready 后等待真实每日事件；不要在读档、初始化、UI getter、Army/战斗事件直接执行财政。当天已执行标记存入旧 owner Behavior，保存再读取同一天不能再次执行。若同一日第一次回调无效财政，只有在无任何资源操作时允许后续真实每日入口重新尝试；非每日入口不补跑。
- 不能通过 event reason==Daily 由任意调用模拟权限；只有已核查唯一 `ClanFinancialEvaluationPatch` 或经实际验证的唯一原生日事件入口赋予授权。避免额外 DailyTickClan 订阅与 Prefix 双跑。检查 `ClanVariablesCampaignBehavior.DailyTickClan` 内非bandit/非player条件，保持原生金钱、外交副作用。Native `MakeClanFinancialEvaluation` Prefix 仍在所有非管理对象正常执行原生。
- 同日局部处理、普通招募规划、战后刷新、封邑易主事件不会新启动；到达事务可以重验并执行既有批准任务，但不新建整轮计划。日志应输出 `DailyRunAlreadyExecuted` 仅调试/测试而非日常刷屏。

### 3.7 建军入口（固定3000，保留本次崩溃修复）

统一纯读判断 `CanCreateManagedParty(clan)`：有效财政/恢复状态、实时压力已非 active（包括预测与滞回）、无 active financial disband（避免同日释放额度再扩军）、live 可用工资额度≥3000。不要重新计算评分、领队或搜索基地后才判断。`ClanPartySpawnLimitTracePatch.CanSpawn` 现有不受管理/rebel 原生分支保持；核实 rebel 是否进入正式 Mod coordinator，保持原有特殊行为，不自行扩大管理范围。正式 `TryReserveCreation` 再检查相关 gate 与 live余额，包括 reservation 重入身份和同一尝试 token，正常拒绝返回原因 `FinancialOptimizationActive`/`FinancialDisbandActive`/`InsufficientUnallocatedWageBudget`，不误报绑定失败，不打重复 Warn。仅回收自身 token；已转换的3000从 live owner 计数，不重复释放。

已知旧 startup 崩溃是 Harmony IL 在 `ldarg.0` 后插 branch→ret 留 receiver 栈；当前已修正，在完整 receiver/args 前插入，转移 back-edge label。本轮只改 CanSpawn 业务条件，禁止重写 Transpiler 注入；继续运行 `Test-NativeSpawnPatch.ps1` 真实 CLR4/Harmony probe，不用 IL 形状检查代替实际 patch generation。

### 3.8 阶段 I 中间态与验收

如果阶段I被单独部署：新的额度与滞回可以运行，但不能让新的滞回扩大旧版 `TryDismissOrdinary`/`AllocateClanDeficit` 破坏范围。应在阶段I关闭旧财政新决策入口（停止旧 per-party 财政裁员/解散和新建旧 fiscal WarRest，不关闭正常招募/复员），已有合法任务只做必要重验，若没有新的可用批准接口则安全取消/等阶段II，不改变兵员。该临时过渡是阶段隔离，不新增永久功能开关；阶段II立即接通替代路径。禁止同一真实 roster 两套优化并存。

阶段I通过：真实生产 model 测试覆盖3000/6000、固定500、比例分配、回收顺序、过度分配与真实超支区别、局部压力滞回、有效B=0、无效快照、同日读档/重入、建军3000逐次扣减；ModifiedArmy Release 编译；说明未验证的游戏/保存证据。不把旧17测试通过视为本阶段新合同已覆盖。

## 4. 阶段 II 前置：精确工资计算与轻量候选（不做全局虚拟名册）

### 4.1 统一 W0/W7 读取与单批预演

复用 `FiefWageForecastModel.GetWage(party, roster, exemptions)`、`GetExemptions(party, days)`、`GetForecastWage7(party, out reason)`、`NewPartyWageModel.GetTotalWageWithExplicitExemptions`、`ToPayableWage` 及 `WageResultComposition`。已有虚拟名册的招募路径继续使用，不改为全 Clan 模拟。可以在同域新增小型内部 helper（具体命名按现有风格，如 `EvaluateWagesForRoster`），输入真实 party、独立 dummy roster、两份显式免薪映射，返回 `(W0,W7, IsValid,Reason)`；只供当前选中兵种、单队或源/目的两队的预演使用。无权威 batch 数据或 active 工资模型不支持显式免薪、native 返回非有限值、实际 roster 无法等价预演时，不能以基础工资替代精确审批；跳过此候选并记录真实原因，其他可验证操作继续。

```text
paid0 = remainingFreeWageDays <= 0
paid7 = remainingFreeWageDays <= 7
before0 = Payable(active model, liveRoster, currentExemptions)
before7 = Payable(active model, liveRoster, day7Exemptions)
after0/after7 = Payable(active model, detachedRosterAfterAction, adjustedExemptions)
S0 = before0 - after0; S7 = before7 - after7
```

- 对真实 Party 的 leader、governor、quartermaster、army、siege、CurrentSettlement、culture、policy、building、war context 等**只读**；不得临时替换真实名册或角色状态模拟。W7只推进免薪期，冻结其它现在条件。使用现有显式免薪 helper 的统一整数口径；确认与本体 `MobileParty.TotalWage` 一致，不在 `PartyExchangeModel`/`PartyExchangeService` 继续混用 `RoundedResultNumber`。两维均独立，不把实际一人差值复制成预测差值。
- `FiefPartyManager.GetServingTroopCounts` 为封建身份权威；`GetServingDetachments` 读取 `ServingDetachmentRef.Detachment`、SourceFief/SourceVillage/BatchId/Troops/FreeWageDays/ServiceDays。普通可减量=`roster.Number - servingCount`；封建兵即使同兵种同名也不得由普通裁员误删。已过期但仍在真实服役账本上的身份仍需按返乡合同结算；不重新定义流亡兵或合法服役。
- 删除普通兵时保留显式免薪映射（必要时核实 roster bound），删除某个封建批次时从对应仍免薪的 W0/W7 表减去该批次特定兵种数；同一兵种其它批次的免薪额度不变。剩余免薪>7天：单纯返乡 S0/S7=0，排除；剩余1–7天：通常只有S7；已领薪：可有双收益。任何实际模型出现不同值以实测为准。无需按日期修改真实 ServiceDays。
- 核实伤员与 XP 的现有权威增减接口（旧即时裁员 `AddToCounts(...,-count,false,-wounded,0,true,-1)` 已有使用，但其健康/伤员分配仅按总健康数，混合普通/封建身份需校验真实保护数量）。必须保证兵种总数、伤员数合法，尽量遵循既有 `PartyExchangeService`/Fief 事务的伤员策略。不得仅按 roster 计数相等推断服役批次安全。无法安全区分时缩小到有证据的可操作数量或跳过，不做猜测清理。
- 排序基础工资取现有 active `PartyWageModel.GetCharacterWage(troop)` 原始兵种工资（未叠加 war、建筑、Perk）；不写死 T1–T6 工资表。质量取 `FieldTroopQualityModel.GetTierScore`。例如旧讨论 T6 34、T5 24 是示例，不是新数据配置。0 原始工资且无实际/预测收益者跳过；若确有正收益，排序安全处理，不出现除0、NaN。
- 确定性顺序：免薪且当前及预测都无收益的封建兵先保护；可操作兵种 `TierScore/baseWage` 从低到高，**在相同原始薪水的封建与非封建之间优先保留封建**（若同薪水但质量不同，非封建先裁；建议先在相同薪水组内完成非封建候选再开放封建候选，随后按性价比比较，不使用非传递 comparer）；相同性价比、相同薪水身份再按质量、CharacterId、真实 BatchId 稳定排序。领薪封建兵只有可合法返乡才进入减员；不是普通直接删除对象。预测性任务优先处理即将领薪/已领薪返乡选项，但不为已无相关工资缺口的维度过度减员。

### 4.2 只计算当前操作的数量，不构建整套方案

设相关目标为 T0/T7（全局均为 floor(0.9B)，局部均为 floor(0.9L)）。当前 `D0=max(0,W0-T0)`、`D7=max(0,W7-T7)`。任何预演需有正的有效节省，且不能使某一已达标维度重新超标或使任何尚有缺口维度更差。对全局按 Clan 两维计算；局部按本队两维计算，同时要求 Clan 净工资不恶化。对于调拨，源队工资下降不等于 Clan 净节省。

```text
D0After=max(0,W0After-T0); D7After=max(0,W7After-T7)
if D0After>D0 or D7After>D7: reject
EffectiveSaving=(D0-D0After)+(D7-D7After)
if EffectiveSaving<=0: reject
```

EffectiveSaving 仅用于选择操作，**不是实际金币或累计工资**，两个目标必须分别满足；不能把两个缺口之和一次性当作应裁工资。可用低成本基础工资估计初始批量，但正式批准人数以精确局部预演为准。给定当前候选真实最大数量 M（普通可裁、75、实际保护、容量共同限制）：先试最大合法批次；若能同时达到当前两目标，则在已验证单调的区间内找最小满足批量（简单二分或按近似缩量后精确检查）；若只能覆盖一部分缺口，选择能达到该候选最大有效节省且不作额外无收益删除的最小合法批量。整数取整造成单人0而多人才节省时允许按整批验证，不能无限增加无收益士兵。模型非单调时使用有限试算+最接近合法量或跳过，不引入组合求解，不保证数学最优。所有真实提交前再次确认现状和最大合法量；提交后只信真实 W0/W7。不得先模拟全部 Clan 的终局然后一次性执行。性能要求：以兵种、服役批次为单位，不逐士兵循环全图；本轮每次实际操作必须产生真实正进展，否则停止该候选（本日不反复尝试），有限候选耗尽后停止。

**数量测试**（隔离算例，非真实每城数值）：100名T5基础24；城堡减免60%、无其它因素时960。目标节省480，需50人，不是20人；野战倍率1.2时100人2880，需约17人；最终以 native integer 结果确认。另测同兵种2免薪、3付薪、2到期、伤员混合；不能裁错封建身份、W7过期恰好7天正确、0成本单人/批量差、保留75边界。

## 5. 阶段 II：每日 Clan 简化优化器及真实执行

### 5.1 单一协调器和职责划分

建议在 `ForceManagement/Services` 增加一个薄 `ClanFinancialOptimizationCoordinator`（名称可按现有命名调整），由现有每日财政入口调用。财政域负责 B/L/pressure/每日授权；ForceManagement 负责选择兵员与执行既有任务。避免财政域与 ForceManagement 模型互相递归。复用 `FinancialOptimizationExecutionService` 作为**只消费明确本轮操作**的小单位执行服务，替换旧 `TryDismissOrdinary(party)` 自行建立缺口、旧 solver 和主动解散耦合。允许少量 transient 结构（`PartyWagePair`、当前操作结果、比较摘要），不建立完整 Clan 兵种候选持久化计划。

运行时唯一权威：W0来自实际模型/roster；L由 `MilitaryWageAllocationService`；封建身份由 `FiefPartyManager`；任务由 `AiForcePlanningBehavior`/`PartyForceTaskCoordinator`；正式解散由原生 `IsDisbanding`/事件+现有 `FinancialDisbandBehavior` marker；事务ID与实际提交由现有 exchange journal。不要另开字典保存实际兵员或“已预计工资”。本日对失败候选的 transient 跳过集合/局部试算允许，轮结束释放，不参与存档。

### 5.2 保护规则和候选对象

- `IsManagedClan` 仅用于确定 Clan 适用范围；野战候选再核查 `ManagedPartyPolicy.IsModManagedAiParty`、active、actualClan、leader 所属、非玩家主队。`PartyForceCandidateService.IsProtected` 已有 `Army!=null`、MapEvent、TargetParty、ShortTermTargetParty、starving、CurrentSettlement.SiegeEvent、TransportThreatModel.IsNativeAvoidanceActive 等。抽取同域共享纯判断或复用真实条件，不修改已有军事优先级。原 `CanMutate` 缺少围城/avoidance 等，不要只复制它。检查 flee、native order、军团/攻城实际保护是否有其它现有权威 predicate；不能改 AI 当前行动来满足财政。
- 驻军候选必须真实为该 Clan 的 Fortification、Town.GarrisonParty 活跃、正确 Settlement 归属、无围攻、既有高优先级威胁保护。不能用 `IsModManagedAiParty` 排除所有驻军。普通驻军调出需尊重已有编制/护卫/返程容量；财政性直接裁员不另造固定驻军最低兵数，不误用野战75，也不将普通招募/捐兵的软容量下限直接变成新的裁员业务规则。无法确认安全则本日跳过。
- 正式解散中的部队仍算工资，禁止新招募、重复裁员/重复发任务；其原生生命周期拥有移动。现有合法在途财政任务的源兵员不能被另一财政操作重复消费；不把一个 route 存在解释成全 Clan 禁止裁员。可选择其他队；必要时对原任务安全取消后重选，保持 task/version/journal，一旦已真实提交不得反向恢复。
- 当候选已不足或等于75时，不再普通财政裁员（局部/全局均同），仅考虑合法完整解散；只有正常战斗损失/原生行为可低于75。归乡/财政调拨也计入野战总人数变化，原则上保留75；原先不足75的队不因健康财政自动解散或强制补至75。已启动正式解散的结算由本体/既有钩子处理，不受75约束。保护免薪封建兵并非保护 Hero/士兵必须绝对留在野战；如果整体解散确有财政必要，走现有返乡结算。

### 5.3 每日执行顺序（主路径）

```text
RunOneClanDay(clan, frozenFiscal):
  apply Stage I legal allocation/reclaim once
  read actual W0/W7 + pressure and actual-over status
  if no active pressure: cancel obsolete unstarted fiscal tasks; return
  if global active:
      try existing legal return/transfer options (prediction-first)
      if only prediction + valid progressing relief route:
          may defer destructive actions for today's decision; actual wages unchanged
      else:
          repeat safe, bounded immediate batches:
              refresh live W0/W7; stop if both <= target
              choose weak secondary party with usable paid/soon-paid soldiers >75
              choose legal batch by base-wage quality order (prefer return/transfer if timely)
              if no valid candidate among secondary or next action would be disband:
                  compare small local cut/disband alternatives (5.5)
              if chosen batch is immediate:
                  commit exact batch; recapture true wages; continue if still needed
              if chosen is formal disband:
                  start at most one if actual W0>B now; stop initiating disbands this day
                  do not claim wage reduction; wait next daily decision for next disband
              if all field actually gone and global pressure remains:
                  safely cut garrisons by non-border/quality order
              if no useful legal action: break; report remaining gap
  independently process remaining local pressure (5.7), without duplicate source work
  publish final actual results; daily guard remains set
```

具体执行要求：

1. 全局压力首次进入或滞回仍活跃，先读当前预算和剩余缺口。实际≤B而预测>B，或处于滞回区，优先使用现有任务调兵/返乡，允许等待合法、有效、仍按既有生命周期进展的任务；不是预扣工资。无需为每个氏族全局模拟未来任务合计收益。若已有任务已失效、暂停于军团/高优先级且不再合法，按原任务取消/暂停及重验，不永远等待；本日可以考虑其他安全选项。已有任务只覆盖一部分压力不意味着整个 Clan 禁止其它优化；尤其实际 W0>B 时继续处理其他可行安全部队。避免同时为同一个明显可由现有短期任务解决的缺口重复过度裁员。工程默认：预测压力时，本日发现有效正在执行的缓解任务可暂缓新增破坏性裁员，下一日重评；已失效/无合法任务才进入必要裁员。不另加固定超时、不把暂停中的任务当成有效节省。
2. 普通全局裁员先按次要野战 `QualityTotal ascending`、`RegularCount ascending`、稳定ID 顺序；在当前选中队伍内按兵种性价比处理，保留75。不能简单平均分摊每队缺口，不需要对所有兵种求全 Clan 排名。已经≤75、不存在有益合法兵员的队跳过普通裁减。选中的封建兵不能直接裁，使用第6节真实批次返乡；选中普通兵若可合法即时调入驻军并有节省，可优先安置。跨地图路径尚未完成不当作裁员已执行。
3. 当次要队普通裁员选项耗尽，或者下一合理步骤需要解散某一弱小次要队，才进入5.5 的局部比较。**不要先机械地解散75人次要队，再处理主队**。如果主队尚有可裁空间且少量裁员即可避免解散低工资/高封建占比队，允许先裁主队。无需恢复旧1.5权重；主队只在比较结果同等时优先保留。次要队的常规裁减也以当前真实工资缺口为前提；免薪无收益的队不是财政目标。
4. 达到目标立即停止，不再执行后续预先选过的兵员操作。每次真实提交后检查是否从 actual over 变为仅预测/滞回；即使 `GlobalActive` 仍true，也必须禁止启动新的正式解散。新的一轮重大事件/日内到达只更新状态及已有任务，不触发新轮。当天如果已启动解散，不再启动第二支，即便第一支瞬时完成；之后的实际超支仅做其他必要安全裁员或留到次日，不连续启动全队解散。默认在本日启动解散后暂停后续全局升级层级（尤其驻军），避免提前摧毁军事力；下一日按真实工资继续，必要的独立驻军局部超限仍可合法处理。未启动解散的在途其他队也不能使全局驻军提前开放。
5. 全局驻军层级只在实际所有受管理野战已不存在（非仅 `IsDisbanding`）后开放；不把所有“当前不可操作的野战”算作已解散。对零收益野战/安全阻塞的保守处理见1.1。若 Clan 原本无野战，直接允许驻军阶段（即使是预测压力，只要可实际有效裁减且安全）。驻军排序 `IsBorder false first`、`QualityTotal ascending`、`RegularCount ascending`、稳定 SettlementId。每批后重算缺口，已满足停止；正在围攻或高优先级保护驻军跳过。驻军不做财政性整体解散，保留本体驻军实体和正常保护。

### 5.4 实际即时普通兵裁员

替换 `FinancialOptimizationExecutionService.TryDismissOrdinary` 的核心职责，建议接口接受 selected party + character + max/count + 当前 scope/授权 day，而不是仅接 party 后再次调用全局/局部算法。调用先检查 daily auth、真实归属、现役/非解散、军事安全、fief ledger、count、75、最新 B/目标及 W0/W7。建议步骤：

1. 建立当前 `before` 真实读数和权威可裁普通兵数；必要的 `ReconcilePartyFiefTroops` 只在既有安全执行路径按其语义调用，不在纯预演中写账本，不借 reconcile 删除真实兵员。返回伤员等信息。
2. 对当前候选局部预演，选合法数量及伤员数量（使用既有安全 roster API 及真实规则）；无有效收益、超过硬界或身份无法确认时返回拒绝，不改变真实 roster。
3. 小批提交：仅改变当前 roster 指定普通兵种，不调用 `Clear()`、不删Hero、不混入封建兵批次、不改 gold/Hearth/招募预算。记录提交前/后实际 count 和 wounded 差；若 callback 异常，观测真实已经发生的差额，按照已有结果语义报告 partial/recovery，禁止假装成功或自动 reverse compensation。调用只记录本次 observed actual result，不重复执行同一已真实提交动作。避免操作循环继续使用旧 roster 引用。
4. 真实 W0/W7 重新计算，若差额与预演不符记录实际与预计（Warn只用于真正异常），重新判断剩余缺口。若有副作用导致相关缺口不改善，不在相同候选无进展重复裁减。`TaskCommitted` 或相应现有 reason 仅刷新军事数据，不能启动第二轮、推进EMA或额外增长。
5. 仅对当前队进行局部计算；正常同 Clan 资源不需要出队/进入基地才能直接裁普通兵，野外安全时可直接裁；返乡/调拨仍需要真实合法任务到达，不能瞬移。

### 5.5 解散前的小范围选择（替代全局优化）

目的：避免“次要部队75人其中50免薪，主队全职业兵工资6000，却先解散低成本次要队”的明显不合理情况。比较仅发生在**即将选择正式解散**的时点；正常处理不反复做跨 Clan 全兵种最优化。

候选组：

- **C（cut）**：其他有普通/可合法处理兵员且 `RegularCount>75` 的安全野战（含主部队），每支最多构造一个当前合法局部裁员批次。使用4.1/4.2，不尝试组合多个队伍。若需要返乡/调拨且尚未到达，不能当即时已节省；仅作为实际可执行/预计方案分开记录。对预测-only，C可以使用相同局部选择；D不可用。
- **D（disband）**：当前已≤75、仍有实际工资正收益并满足安全条件的次要野战；最后才考虑主部队/最后一支野战。若某队>75但有许多免薪士兵、无可裁付薪兵且存在实际净工资节省，允许在普通有益裁员完全耗尽时把它纳入比较（75是通常裁减底线，不是必须人为先删免薪兵的前置条件）。若根本无实际收益则不因预测大而解散。所有D要求 `actualOver==true`、无同时 active financial disband、真实目标及安全允许。优先保留至少一个≥75的野战；当已没有更合理合法裁员、实际仍超预算且无法维持时允许最后一支解散，不设绝对主队豁免。

对每个 C 计算 `QualityLoss=count*GetTierScore(character)`（若一个小批多种则总和；推荐单兵种）。对 D 使用 `EvaluateRoster(party.MemberRoster).QualityTotal` 作为**失去野战质量**，即使部分兵进入驻军也不视为仍保留野战力量；不把 Hero 计入质量。用两维真实缺口有效节省 E（4.2）作为收益。比较 `Score=QualityLoss/E`，低者优先；整数交叉乘法或 decimal 安全比较，不添加旧权重或复杂收益分层。等效分数时优先不解散、保留主队、保留更多有效野战力量，再按总质量/人数/稳定ID。无需设任意“接近”的阈值；同等条件优先保护主队的含义是同分决策，不是主队永远不参与裁员。任何节省不可重复计数；E最多为当前剩余D0+D7。

**解散净工资估算边界（重要）**：

- 本体 `GetTargetSettlementForDisbandingParty` 可能去同势力非本 Clan 定居点，且路径/所有权可能变化。不可假设全部士兵立即消失、全工资都节省。若原生已知/当前可信目的地（如当前合法 fortification）及现有 Mod 结算规则能够纯读局部推导同Clan驻军接收兵员，使用现有 `DisbandSettlementService` 的合法接收条件/容量和当前工资 helper，仅对该目标做短时局部估算；封建归乡复用真实身份，不人为改变原生路线。若确认本体目标属于其它 Clan，源 Clan 的账面净节省可以按该 Clan 不承担目的驻军工资估算，但不虚构目的地、不能为了转嫁财政而故意选目标；本体拥有最终目标。
- 如果目的地或接收量不可可靠获知，不为了求精确而反射调用可能有副作用的 private 方法，不复制整套本体目标评分、不新加 route patch。标记 `DisbandSavingEstimateUnknown`，**不以 gross 当作已知净收益与可验证的 C 比较**；优先可验证的安全裁员。只有实际超支、已无其它有益安全裁员或已知有效合法D、候选仍有付薪开支且正式解散合法时，允许作为最后兜底按弱队质量/人数排序选择D，记录预计收益未知、等待真实结算；不得宣称节省已发生。若有证据解散净收益≤0或使相关缺口更坏，则不以财政名义选择。禁止为了评分而调用 `StartDisband` 预演、提前清 roster 或创建真实 garrison。
- 实际批准解散后本日最多一次，不预先写 L=0，不从 W0/W7 或可用额度扣掉队伍；完成后根据实际接收/返乡及新 roster 重新评估，次日才考虑下一支。不新增持久化预演计划或特殊财务解散分配规则。

**主要回归算例（用户提出）**：主队200名付薪职业兵、W0/W7=6000；次队75（50名未来7日仍免薪封建、25职业），W0/W7=750；B 令当前需节省750。假设兵员质量相近、主队每人实际节省30，主队裁25保留175；次队整体解散损失75野战质量且净节省最多750（可能更低）。应选择主队裁员，而不是优先解散次队。若次队实际/预测工资更高、质量低、主队已无可裁空间，则可以选择次队解散；若仅 W7 超支，即使 D 评分最好也不可启动。测试 actual 已从 >B 降到 B 或 B 内滞回仍活跃时不能新启动D。

### 5.6 主动解散入口（仅本体原生行为）

`FinancialOptimizationExecutionService` 原 `TryStartFormalDisband` 160–218 改为由每日唯一协调器选择的队伍执行。原方法只允许位于本 Clan 绑定基地且 `CanSettleWithoutLoss` 能全部塞进驻军；本轮**不再以自定义全员驻军安置作为前置条件**。原生自行选择目标及行进；保留军事安全、有效 leader、当前 party、实际归属、本体必要前置。`CanSettleWithoutLoss` 不应作为强制前提，也不要新增自定义目的地。不能把“主队”等于玩家 MainParty 错误保护/允许。新条件：

```text
DailyAuthorized && GlobalActive && LiveActualWage > FrozenBudget
&& managedActiveLordParty && !IsDisbanding && !MilitaryProtected
&& !FinancialDisbandBehavior.HasActiveForClan(clan)
&& !StartedFinancialDisbandThisDay
&& eligible under 5.5 && actual positive cost && native legal
```

- 使用现有 `FinancialDisbandBehavior.Approve` marker 和 `DisbandPartyAction.StartDisband(party)`；核对实际本体同步/异步事件、IsDisbanding 状态。审批必须在需要识别财政原因的本体回调前存在，同时处理调用拒绝/异常：只有已确认 native disband start/真实生命周期才算启动成功，未启动且无真实变化则移除自己的无效 marker（新增小型明确清理 API 可复用现有 behavior）；若 native 已实际启动，不能擅自取消/清 marker/回滚。若本体同步完成甚至销毁，观测真实事件，仍算本日已启动，不开启第二支。不要因 `HasActiveForClan` 只检查 IsDisbanding 而允许重入重复启动；以本轮 guard + 当前 marker/真实事件为证据。
- 已有 `DisbandPartyGarrisonMergePatch`、`DisbandPartyFinalizationPatch`、`DisbandSettlementCoordinator` 和 `DisbandSettlementService` 是既有 Mod 的兼容钩子；**保留其真实服役回收、绑定、普通兵、Hero、俘虏和物资结算合同，不另编资源分配算法、不先裁清再 StartDisband**。用户要求走本体逻辑，指启动与完成生命周期由本体负责，不新增定制移动/终结路径；本轮不擅自删除现有 Mod 钩子（删除会影响既有非财政解散及封建兵一致性），也不扩展 marker 专用粮食/俘虏代码。如核实既有钩子中存在与本体重复结算的具体问题，报告路径并按真实 owner 最小修复，不重写全套解散。日志区分 native start、native finalization 和实际净节省观察；不得称为“已解散”直到真实状态完成。
- 现有 `modifiedarmy_financial_disband_v1` 键保留；`IsApproved`/`HasActiveForClan`/read-load pruning 的 marker 清理按实际生命周期核对事件顺序，避免先移除导致后续既有结算不识别。销毁、回调异常、读档同ID复用安全。正式解散中的实际部队仍计入 Clan W0/W7 和已分配额度（直至权威对象实际离开集合）；普通招募/升级准入明确禁止 disbanding（不能靠 marker 单独判定）。本体其它原因解散保持原样。

### 5.7 局部压力（与全局不同，避免误伤其它队）

当全局财务健康但个别 W0/W7>L，先 Stage I 无损修复；仍超或硬上限阻止时，按该队实际 L 的90%目标选择该队的单批合法操作。局部 active 持续到两指标≤90%L。单队的实际/预测都是其真实 party context，不把 Clan 缺口分摊给它。局部野战同样75和封建身份；局部驻军可在所有野战仍存在时执行必要安全裁员（只修复自身超支，不承担其他部队财政压力）。只在每日授权内新决策；日内招募/升级 gate 仍实时。

若 Clan 全局压力仍 active：先全局策略，之后独立局部处理真正未解决的本队 L 超支；当全局操作已经处理过本对象且仍不足，应以最新 roster/L/缺口重新验证，不能从旧 local plan 再扣相同数量。全局及局部同一 action 只提交一次；局部调拨仅在 Clan W0/W7 不恶化并满足目的地额度时批准。预测-only 无主动解散；局部不足75、无可裁、Clan健康时记 `LocalPressureUnresolved`，不擅自解散整队或放宽硬上限。对于有效B=0且完全无可行操作，保留压力、正常付薪gate关闭，不清除状态伪造恢复。

## 6. 阶段 II：复用现有返乡/调拨任务（不是新财政任务系统）

### 6.1 删除自动分摊与旧新任务入口，保留现有任务 owner

基线 `WarRestPlanningService.BuildContext` 在所有野战上下文读取全局压力，并通过 `AllocateClanDeficit` 自动分给各队，`PartyForceCandidateService.BuildContext` 直接调用 `WarRestPolicyModel.Evaluate`，`AiForcePlanningModel.BuildDailyPlan` 自动创建 `WarRest`。这种结构是原复杂行为的重要来源，必须实际替换：

- 移除 `AllocateClanDeficit`，不再按 Party 工资占比分派真实 Clan 缺口。修改 `BuildContext`：可以继续捕获 binding、真实来源批次、军事保护、当前队 W0/W7/L、相关全局/局部压力和明确本轮缺口；仅有 daily coordinator 授权选中该队时允许产生**新财政任务**。已有 task 恢复/到达/继续的只读重验可以访问当前真实缺口，不视为新授权。删除 `WarRestPolicyModel` 中平均工资、战时限定、ApproximateWage 等实际决策；复用其结果合同和任务选择机制，但审批使用当前局部预演。
- `AiForcePlanningBehavior.EvaluateParty` 删除 `TryDismissOrdinary` 调用和每队无操作日志；仅保留原生策略相关普通规划（如当前真实已批准 WarRest 的 continuation）。`PartyForceCandidateService` 不在正常 recruit context 新创建财政审批；`AiForcePlanningModel.BuildDailyPlan` 不根据全局压力自发生成新 WarRest，只保留已获授权 task 的延续/暂停/取消。禁止普通 recruit 重规划覆盖仍有效的 fiscal task，也不能让财政任务覆盖原生军团/逃避/高优先级。
- `PartyForceTaskCoordinator` 已有 `_tasks` owner、`FindTask`/`FindLatestTask`/`ApplyLivePlan`/`CancelTask`/`ReleaseOwnedMovementOrder`。为日结协调器提供明确的小型注册入口，例如 `TryRegisterApprovedFinancialTask(...)`（建议名，不声称已存在），由真实 owner 创建或复用 `PartyForceTask`，按实际 `CreateTask`/version/TaskId/Status` 语义使用现有流程。不要在每日协调器直接修改任务列表、写 AI route、复制一套 task owner。注册前确认同一 source 当前任务、目的地、批次、count、授权及安全；相同仍有效任务复用，失败不生成重复新ID。已有普通任务的替换按原 owner 合法规则释放自己的移动指令，不抢军团/原生 order。
- 保留 `PartyForceIntent.WarRest`、`PartyForceSourceKind.Fief/Professional` 的 enum 数值、`PartyForceTaskPersistence` 9/12/13旧格式及 `RequestedCount/Progress`，不新增复杂跨队 manifest、reservation ledger。现有真实任务带 source BatchId 或目的地/请求数量，已足以做到达时现选合法兵种。为精确返乡任务记录 `RequestedCount` 可复用13字段；旧9/12格式没有请求数时按真实当前批次和现有任务事实重验，不把历史 progress 当剩余。核实 `requestedCount==0&&progress>0` 的旧兼容分支，不重放已提交 progress 或擅自扩充批准数。若无法可靠恢复旧任务，不清资源，只取消该旧任务并等待下个每日入口重新评估。
- 任务新建由每日决策发起；实际到达执行按原生 movement/owner 生命周期执行，允许发生在同日/后续任意合法时间。到达必须重新检查 `RecoveryReady`、task.Status/Version、实际 `CurrentSettlement`、真实归属和压力（全局或明确本队局部）、来源/目的地容量、75、现有军事保护及最新 W0/W7/目标。已经压力解除或任务无收益就安全取消未完成部分；不会为了完成历史 count 硬扣士兵。仅由每日入口决定新的路线；arrival 不新开 Clan 全局裁员，也不立即新建后续财政任务。恢复逻辑中对 WarRest 的 `BuildContext` 仅做重验，不成为每日第二入口。

### 6.2 封建兵返乡（既有真实服役批次）

`WarRestPlanningService.BuildBatchCandidate`/`BuildReturnExchangeContext` 已建立真实 `SourceFief/SourceVillage/BatchId`；当前交互绑定基地可能不同于真实来源，必须区分。优先复用现有合法绑定交互点、真实服役账本、合法返乡事务 `FiefPartyManager`、`PartyExchangeService`，不直接扣 roster、伪造源封邑或调整 Hearth。不要改变现有征召、免费服役天数、升级树、供养、最小征召批量25、冷却及过期行为。

具体审批：

1. 选安全现役野战和真实可返乡批次；已付薪优先于未到期（有预测缺口时也可处理1–7天内到期），若当前与七日均免薪不参与。遵守同薪水保留封建优先的普通裁员策略，不把已付薪返乡一律优先于明显更有收益的普通裁员：返乡属于用户授权的预测缓解选项，采用可合法性和相关缺口判断，不建立全局优先级求解器。
2. 精确批次候选只在当前源队 roster 副本调整相应兵种与 W0/W7 免薪映射。批次中多个兵种按4.1排序，批准当前小批；最大可返数受真实在册、该批次可用量、实际伤员和75限制，不把整个批次自动返乡当必需。使用已有 Fief approval/plan 合同在本轮临时构造精确兵种数，不持久化全 Clan 清单。
3. 若可当前合法地点立即提交，使用现有事务入口；否则用现有 WarRest task 带真实 `SourceBatchId`、destination、`RequestedCount`，批准人数只作为上限。到达重新从真实批次读取并在剩余请求范围内选择，若归属/批次变化不再合法则取消或按既有权威失效处理；禁止改成其它批次冒充原审批。有效 task 的在途人员仍实际计薪。
4. `PartyVisitExecutionService.ExecuteWarRest` Fief 分支目前在到达时重新 `WarRestPolicy.Evaluate` 再按 batchId 找 approval；改为对应 task 的真实剩余数量/当前压力、源批次、安全与75的重验。`PartyExchangeRunner.PrepareContext` 与现有执行/journal 顺序保留。实际 transferred count、返乡账本、来源 Hearth/冷却结果只由现有权威执行写入；不重复 `FiefPartyManager` 调用。不能因为后续可选驻军安置失败就补偿撤销已经合法返乡。
5. 成功后实际 W0/W7 重新核算；任务进度只以 observed committed count，真实已返回但 `Status` partial 时记录真实部分。实际工资未变化但预测下降是合理成功；不能把未到期兵返乡当实际工资节省。无收益/失效普通原因 Debug 或状态变更，不能每小时 Warn。

### 6.3 普通兵财政调入驻军（支持预测与和平，局部净节省）

仅同 Clan 野战→其现有合法绑定 Fortification 驻军（`WarRestPlanningService` 已有 binding 选择）；本轮不扫描所有驻军找最优、不新增驻军之间运输、不主动更改兵源地绑定、不创造特殊 garrison。若现有合法基地无驻军实体/无可用容量，则没有该财政调拨方案，不为省钱生成虚拟目标或专门建立驻军；正常本体/Mod 创建驻军保持。

准入条件全部满足：

- 源队安全、未解散、真实可调普通兵（除去所有 serving count 和 Hero），野战操作后≥75；目标真实驻军与 source 当前同 Clan、合法绑定、未围攻、既有 transport/军事保护。普通士兵包括职业/雇佣普通在册，封建兵仅按返乡流程。
- 目的地现有真实 `GarrisonRecruitmentCapacity.GetHardFreeSlots`，以及现有合法保护/容量/返程约束；不以字段 `NumberOfAllMembers` 代替权威容量，不创建“财政预留虚拟空位”。批准/到达前再次检查真实当前人数。目标驻军 W0/W7 经现有减免模型后均不得超过实际 `Settlement.GarrisonWagePaymentLimit` 与3000硬上限；不得借日内转兵偷偷增加额度。遵循正常高优先级保护，财政专用 branch 不误用普通购买现金成本（转移非购买、不扣金币/购兵承诺两次）。
- 计算两队净工资：`S0=(src0before-src0after)-(dst0after-dst0before)`，`S7` 同理。每个候选兵种使用源/目的两份 detached roster，明确普通兵不减少 source exemption、不增加 destination fief exemption；复用同一 W0/W7 helper，计目标建筑/总督等及 source war。实际与预测净工资不能恶化相关已达标维度，必须有相关有效正收益；局部压力的 source 即使减少工资但 Clan 总工资变高也不批准。和平有建筑减免同样可省，不依赖 `IsAtFormalWar && actualNeed>0`。以实际计数限制而非 `destination.AvailableCount` 单独决定。
- `PartyExchangeModel.BuildPlan` 既有 `FinancialOptimization` purpose 路径需用真实普通兵清单、准确数量、目的地当前额度、75与净节省约束；通用 `RecruitmentModel.BuildPlan` 如果会选择不同兵种/按普通招募软容量/购买预算拦截或重选，则在已有 financial branch 内复用真实候选和 roster transfer plan 构造准确**当前**小批，保留普通非财政分支，不新建资源执行器。`PartyExchangeService` 的执行前 validation 必须对同一具体 plan 做真实源/目的核验；不允许普通合法性检查成功却财务收益不匹配。不要在旧 `GetProjectedWage` 用 `RoundedResultNumber` 近似冒充真实 pay，统一 W0/W7。可使用已有 `PartyTroopSource`/`PartyExchangePlan.SourceToDestination`/`TroopExchangeAmount`；只在到达时生成，不保存独立 manifest。
- Task 创建只保存现有 intent/source/destination/requested 上限；不增加全局财政预留及跨队最优匹配。当多个任务指向同一个驻军，不假定都能成功。到达时只按剩余合法容量、真实工资和剩余相关缺口缩量；已满则取消/部分提交，不丢兵不预先扣工资。现有任务 owner 可避免同一个源队的重复任务；**不重复承诺同一批士兵**。每日允许不同安全队伍的独立操作，不能因一个正在执行的任务堵住实际超支的全部其他操作，也不需要精准预留全部目的地未来容量。
- `PartyVisitExecutionService.ExecuteWarRest` Professional 分支已经 `RequestedCount-Progress`；保留该上界并增加全局/局部实时压力、当前 75、合法绑定、精确净节省复验。已无财政压力则取消而非为了完成任务强制调拨。`ApplyResult` 以真实 transfer count 更新；Partial、Committed、Rejected、RecoveryRequired 维持已有合同，任何回调异常观察真实源/目的变化，不重复执行已经提交的 operationId。任务失败后下一日重新决策，不不断生成同条件的新任务。

**回归算例**：50职业+50封建（含在册付薪批次），欲送60普通兵；可用普通≤50，75规则进一步限定总减少≤25，目标容量/额度可能更小；最终批准不超过所有约束。莉莲14普通兵申请26/斯瓦尔纳58申请190 的旧错误必须消失（若整队总数≤75则不批准财政普通调拨）。源减少500目标增加300，真实 Clan 只节省200。和平城堡有减免仍可批准；目标新增工资超过其实际 L（即便≤3000）或净工资不降应拒绝。预测性任务到达时预算恢复，必须取消未执行部分。多源到同驻军最后容量不足应安全缩量，不能重复使用余额。

### 6.4 旧档和在途任务

- `CampaignRecoveryCoordinator` 恢复顺序：现有 fief ledger/reconciliation、binding、task/journal，最后 ready。继续保留现有清理创建预留 token 的边界。不要在 OnLoaded 直接真实执行新的优化；恢复 `WarRest` 只重验、延续或安全取消，不替换为新的日内决策。
- `PartyForceTaskPersistence` 保留 9/12/13 旧格式解析与现有 key；旧任务若没有可确认请求数/批次ID/目标，按真实任务事实最小兼容或取消；已提交 `Progress` 不重置。若现有 format 无法表达必要的最小 count，应先复用13已有字段，不能为简化重构新增全局 manifest/schema。旧档中的已启动 native disband 继续按原生完成，不能由于新规则禁止预测性解散而尝试撤销本体已有生命周期。
- 读取旧档后 `last_optimization_day` 若缺失，初始化为空并等待下一个原生日事件；本方案部署后生成的新档同日 reload 保持已运行 marker。旧版尚无 daily marker，无法证明旧当日是否已裁员，不在加载回调推断补跑。用户数据中的既有 owner/任务/绑定若合法继续有效；不要重建所有野战/驻军、清空预算或旧 serve detachment。

## 7. 阶段 III：废弃旧逻辑、日志及回归

### 7.1 必须退出的旧代码与保留列表

| 必须退出活跃路径 | 保留或替代方式 |
|---|---|
| `MilitaryPersonnelOptimizationModel.SearchLayer`、Layer/DFS/组合候选、旧 `Solve` 的实际调用及专用过时常量 | 删除旧搜索实现/仅保留与新简单比较有关的纯结构；真实生产测试链接更新，不能保留无用 fallback |
| `WarRestPlanningService.AllocateClanDeficit` | 每日全 Clan 真实剩余缺口，局部任务明确自己L；不分摊 |
| `TryDismissOrdinary(party)` 自动入口 + `LosslessRouteAvailable` 一刀切跳过 | daily coordinator 唯一小批提交；安全任务仅影响相关对象 |
| `WarRestPolicyModel.ApproximateWage` 和平均工资×战争差、仅战时调拨 | 局部实际/预测精算，现有 task owner，预测/和平支持 |
| `CanSettleWithoutLoss` 强制当前同Clan绑定基地且所有兵可塞驻军；旧“裁员后立刻自行解散” | 日结比较后只调用原生 StartDisband；移除重复选择 |
| 旧 growth 10%、ZeroLimitStartup=300、Weight=3/2、主队与驻军同级、GarrisonHardWageLimit=4000 | 新500/3000/严格三档/比例分配，保持同一工资 writer |
| `PartyForceCandidateService` 常规 BuildContext 直接新建全局 fiscal decision | 只读 continuation/重验，新的财政 task 只能由日结选中对象授权 |
| `PartyForceCandidateService.GetFinance` 财政任务日志节省目标为0/0的错误快照 | 从真实本轮目标或到达时当前真实缺口构建日志，不另写账本 |
| 普通反复创建拒绝、UnsafeImmediateMutation/NoApprovedCapacity 每队每次刷屏 | 状态变更、成功提交、可行动异常和一日摘要 |

保留：`NewPartyWageModel`、`WageResultComposition`、显式免薪及现有招募 simulation、FiefPartyManager真实服役、正常补员/和平复员、军团创建防重/诊断、攻占驻军供给兵粮独立、来源招募结果终态、binding分类/恢复、建军3000 token及已修好的 Harmony IL。保留原本体 wage settlement 和所有非管理 Clan 的原生执行。不要回退 V4 A/D/E/F commit，不扩大跨模块依赖。搜索所有实际引用（`rg` 或 `git grep`），以调用链无重复而不是只看文件被删除为准。旧 enum/存档 key 仍用于兼容时保留，不因名称历史而破坏旧档。

### 7.2 日志合同（仅玩家所在王国，汉化，关键位置）

继续 `ClanMilitaryFinanceDiagnostics`、`RecruitmentLogFilter.ShouldLog(clan)`、`DiagnosticState.Changed`、`PartyLogFormatter`、existing ModLogger；正常全图经营不向全图打印。主名字必须本地化显示，ID 次要。base `ModuleData/submodule_strings.xml` 与 `ModuleData/Languages/CNs/modifiedarmy-zho-CN.xml` placeholder parity；C#不硬编码中文。类别建议保持 `[军事财政]`、`[工资分配]`、`[财政优化]`、`[建军预留]`，避免超过5汉字。保留原有关键财政数据观察，不恢复兵源周报；默认一Clan一日一条财政摘要，状态转换/实际操作另打；非日常 refresh 不再重复“每日摘要”。

| 位置 | 级别与应记录字段 |
|---|---|
| 每日 fiscal 入口最终摘要 | FileInfo/Info：Clan名、day、B、W0/W7 before→after、已分配L合计、建军预留、active类型、实际/预测剩余缺口、回收/增长总额、裁员/返乡/调拨真实人数、disband started/active状态、未解决原因；非日常不重复该摘要 |
| 压力状态转换 | Info/Notice：Global/Local、Actual/Forecast、W0/W7、B/L、90%目标、from→to；相同状态不重复 Notice |
| 额度分配 | Info：仅有变化的命名队/驻军、old→new、原因 Init/HardCap/Reclaim/Repair/Growth500、合计及省略数；无变化不打 |
| 即时裁员真实提交 | Info：Clan/部队名、day、scope、兵种名、普通/封建身份、实际人数及伤员、W0/W7 before/after、预计/实际节省、剩余缺口；0人普通拒绝不打成功 |
| 财政任务批准/到达 | Info：源/目的显示名、batchId(若有)、taskId/version、requested/approved/committed、预测/实际净工资、实际剩余；无合法容量/压力解除仅一次状态日志；真实事务异常 Warn/Error |
| 解散前局部比较 | Debug 仅在实际比较时：候选部队名、cut人数或整体disband、质量损失、E、分数、已知/未知净节省、选择原因；不打印全Clan所有兵种每次试算 |
| 正式解散 | Notice/Info：启动与完成分开，实际/预测、预算、选中队质量/人数、在途marker、原因、真实完成后的工资；未完成不说已节省 |
| 每日无操作/受保护/低于75/零收益 | 摘要 reason counters 或一次 Debug，不逐兵种每次失败刷屏；持续相同阻塞可按 state-change去重 |
| 建军拒绝 | 正常预算/优化/解散中直接安静返回；必要 Debug 去重；实际 reservation/convert 不一致才 Warn/Error |
| 无效数据/真实不变量异常 | Warn/Error：具体 owner、实际对象、操作ID、before/after、原因/exception；遵守 shared filter，系统级配置失败保持可见 |

示例（中文为翻译目标，实际 C# 用 TextObject）：

```text
[军事财政] 瓦兰迪亚—戴·佛尔坎 日92459：预算3895，实际/预测4352/4352→3505/3505，额度回收...，当前驻军2、野战0，本日裁减...；结果=Recovered。
[财政优化] 胡尔德—莉莲：财政调拨到...，申请25、批准12、实际12；源/目标工资变化...，Clan实际/预测净节省...；任务...。
[财政优化] ...：保留75人低工资封建队，选择主队裁25人；质量损失...，有效节省...。
[财政优化] ...：启动本体财政解散，实际工资...，预测...，预算...；尚未完成，不计节省。
```

不要编写日志时重新执行计算/兵员操作；日志使用已得到的结果。原 `LogOptimizationPlan`/`LogOptimizationExecution` 0/0 问题以真实 active pressure 和当前计划补齐，若旧签名不再适用改调用及静态检查。避免同时保留旧 `LogImmediateOptimization` 无条件高频调用和新摘要。

## 8. 测试矩阵（直接测试生产代码，不复制公式伪测试）

### 8.1 测试建设与运行要求

已有 `ModifiedArmy/tests/ModifiedArmy.BehaviorTests/ModifiedArmy.BehaviorTests.csproj` 链接生产纯模型、FiscalSmoothing、旧 solver，原17项是 V3；将旧搜索断言替换为新合同，同时保留未改变的财政公式/其他行为测试。对于新额度分配、滞回、cut vs disband 比较、每日一次授权、75边界，尽量测试实际生产纯方法或明确接口；不需要真实 Party 的纯逻辑可拆成小型 helper，但不为测试引入第二套实现。`ModifiedArmy/tests/ModifiedArmy.WageTests` 现有 `NativeContractTests`/Program 继续跑，补独立 roster/两维/真实取整、可验证 native APIs；需要实游戏上下文的场景用现有 harness 或用户部署后收集证据。不要写假的 MobileParty/Perk 后标记真实验证通过。

| ID | 验证项目 / 输入 | 必须结果 |
|---|---|---|
| S01 | 新档 field W=4500, garrison W=2500 | 初始4950/2750；超过硬上限分别6000/3000；0工资初始0 |
| S02 | schema2旧档合法 L=2500/W=1000；旧garrison L=4000 | 读档保留2500，超新硬上限钳3000；无全档重置、EMA不变；再次同日读档无新裁员 |
| S03 | 正常新建3000、预留、转换 | 最终初始3000，不变110%；reservation转为live owner，一次且仅一次；同一尝试失败只释放自己 |
| S04 | L=1000,W0=801，未满编，余额充足 | 正常增长500（不是100），当天不重复；W0=800不增长；硬上限截断；空编L=0正常最多500 |
| S05 | 两驻军、主队、次队分别需求500；余额500 | 驻军各250，其它0；比例余数确定、无超分；反向回收先低档；非日常事件不启动新的增长 |
| S06 | 修复超限需要800，足额可用 | 合法修复800不受日常500限制；无第二次普通增长；不能超过hard |
| S07 | L3000,W0=1000,W7=1500 | keep1650，可回收1350；低实际高预测不可误回收；有正常余额无高档需求不回收 |
| S08 | sum L>B，但 W0/W7均≤B，inactive | 仅闲置回收/报告未分配差额；不触发实际裁员 |
| S09 | B=10000，依次 W0/W7=9500/9500, 10100/10500, 9500/9800, 8900/9100, 8900/9000 | inactive→active→active→active→inactive；等100%不新触发；等90%两维解除；持久化同样结果 |
| S10 | B=0 valid 与 invalid fiscal | valid正工资有压力；0/0可解除；invalid保留active事实、无破坏执行，不假预算0 |
| S11 | Clan W0=8000/8001；Party W0=80/90/100%L边界 | 严格>阈值；付薪 gate独立，免薪已有豁免不改变；局部100触发、90解除 |
| S12 | 每日入口连续调用两次；roster callback、战斗、宣战、易主、同日reload | 当天只启动一次，回调只更新数据；无递归、无第二次预算样本或增长；下日可运行 |
| S13 | 当前恢复 not-ready、fief索引未可信 | 不裁员/解散/新建 fiscal task；ready 后仅下一原生日事件执行；旧任务安全恢复/取消 |
| S14 | 有效分配余额≥3000但 global active/financial disband active | CanSpawn和正式 reserve 拒绝；正常财政3000可建；7500→4500→1500 停第3次；已修复 Harmony probe 通过 |
| S15 | T1–T6、Hero、伤兵、封建/普通混合 | 现有质量及 RegularCount；75含封建和伤员，排除Hero/俘虏；普通裁员不碰任何真实服役身份 |
| S16 | 80人野战，50免薪、30付薪，目标需裁20 | 最多先合法裁5保留75；75及以下不直接再裁；若实际压力消失不解散 |
| S17 | 同薪水普通与封建，免薪>7、=7、已到期 | 无收益免薪优先保留；同薪优先保留封建；=7只预测收益、已付薪按真实两维；返乡按真实batch |
| S18 | 城堡建筑减免60%、100 T5、目标节省480 | 局部精确预计50（隔离算例），不是按基础24裁20；真实 native rounding/Perk 变化单独测试；禁改 live roster 作预演 |
| S19 | 每批真实提交后工资回到目标 | 立即停止；不重算B追着裁；真实变化与预演不符记录；无进展不重试相同候选 |
| S20 | 用户的主队6000、次队75中50免薪+25付薪750 | 需要750时选择主队小裁（示例25），保留低工资次队；无全局最优 solver；只在拟解散时比较 |
| S21 | 仅W7>B；W0=B；或W0在90–100滞回带 | 不启动任何新财政解散；可以合法预测缓解/必要裁员；已有 native 解散不中断 |
| S22 | W0>B，弱队可解散、无合理其它裁员 | 使用真实 `StartDisband`；一天最多1个且每Clan同时最多1个；原生目标/移动保留；尚未完成继续计工资/额度 |
| S23 | 解散目标同Clan接收导致目标工资增加、或目的地未知 | 不把gross当净收益；未知优先已知小裁，必要兜底显式未知；实际完成后真实重读，不提前释放额度 |
| S24 | 最后一队无法维持、实际仍超B | 允许原生正式解散，不绝对保护Clan首领；不新增20%/30%条件；正常财政75以下不解散 |
| S25 | 无野战，戴·佛尔坎 B3895 W4352 | 驻军层级可执行，目标3505；安全驻军质量/边境排序，禁围城；非局部不提前裁驻军 |
| S26 | 仍有野战但都受保护或纯免薪零收益 | 不为形式全解散裁零收益；记录未解决；独立局部驻军按自身L处理；不擅自越级 |
| S27 | Clan健康，单驻军 W3500 L3000 | 合法额度修复不超硬上限，局部裁至2700目标（含预测）；不裁其他队、不局部主动解散 |
| S28 | 同队源普通14，旧任务请求26；另一队58请求190 | 审批/实际≤普通、75、真实目标容量/额度、剩余缺口；原有保护批次不被调动 |
| S29 | 和平有城堡减免、源减少500目标增加300 | 可批准有益调拨，净节省200；净节省≤0/目标L不足/硬3000/外Clan/失去绑定/围城均拒绝 |
| S30 | 到达时预算恢复/被军团占用/批次失效/容量消失 | 安全取消/暂停/缩量，仅现有任务 owner控制其移动；不触发新全局日结，不提前扣工资 |
| S31 | 旧9/12/13字段任务、部分提交保存重载 | 真Progress不重置、不重复提交、taskId/version/journal正确，旧任务无可信身份安全取消 |
| S32 | 回调异常或本体解散同步/异步 | 记录实际已提交差额，保持权威 owner，不补偿/伪成功；marker、资源、Hero/绑定正确；下一日才另启解散 |
| S33 | 玩家、非管理势力、原生和平复员/正常调兵/招募 | 本轮不改变；本体每日金币结算正常执行；无新增非法 Harmony 跳过 |
| S34 | 原生兵源招募、攻占驻军、Army guard、binding恢复 | 已完成 V4 外围功能回归，保持日志与兵粮/来源真实结算，无重复创建/贡献 |
| S35 | 本轮日志、汉化、局部阻塞、同日调用 | 无0/0假计划、无每小时反复Warn，中文placeholder一致，仅玩家王国相关日志，不恢复兵源周报 |

测试中的 `Sxx` 是本方案新增验收编号，不替换官方 T01–T24 矩阵；必须标明每项是 pure test/native harness/实际游戏观测。S20/21/22/31/32等核心路径应有足够真实执行证据，不能把静态扫描代替所有行为。无法实测的保持 BLOCKED。

### 8.2 实际构建和验证命令（先核查本地脚本参数/项目路径）

在仓库根运行适用命令（若有本地构建环境变化，按实际项目文件修正路径，不伪造结果）：

```powershell
# 预检
git rev-parse --show-toplevel
git branch --show-current
git rev-parse HEAD
git status --short

# 构建实际项目；以现有 csproj 为准
dotnet build .\ModifiedArmy\ModifiedArmy\ModifiedArmy.csproj -c Release
# 新行为测试：脚本会 --no-build，先真实构建 Debug 二进制
dotnet build .\ModifiedArmy\tests\ModifiedArmy.BehaviorTests\ModifiedArmy.BehaviorTests.csproj -c Debug
dotnet run --no-build -c Debug --project .\ModifiedArmy\tests\ModifiedArmy.BehaviorTests\ModifiedArmy.BehaviorTests.csproj
dotnet run -c Release --project .\ModifiedArmy\tests\ModifiedArmy.WageTests\ModifiedArmy.WageTests.csproj

# 保留现有有效检查，检查 param 后再调用
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\ModifiedArmy\tools\Test-ClanMilitaryManagement.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\ModifiedArmy\tools\Test-NativeSpawnPatch.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\ModifiedArmy\tools\Test-LocalizationPlaceholders.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\ModifiedArmy\tools\Test-ArchitectureReleaseGate.ps1 -ProtectionBase c4c45aab9d06f89fc490959056b915ca8d077404
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\ModifiedArmy\tools\Test-RuntimeAcceptanceEvidence.ps1 -RequireGo
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\ModifiedArmy\tools\Invoke-ReleaseValidation.ps1 -RequireGo
git diff --check
git status --short
```

注意：`Test-ArchitectureReleaseGate.ps1` 还检查 ModifiedPolitics 集成编译、依赖方向、SaveId8/9、保护文件、退役 helper 等；必须保留真实检查。原默认 ProtectionBase `72ef039` 已因历史 `ARCHITECTURE.md` 改动导致默认 release gate FAIL（本次未导致）；额外用本次基线验证本轮无保护文件变动，**不得掩盖默认 gate 的结果**。`Test-ClanMilitaryManagement.ps1` 旧断言可能绑定旧 solver/日志方法名，按真实新合同更新测试或扫描，不仅删断言让脚本变绿。`Test-RuntimeAcceptanceEvidence.ps1 -RequireGo` 需要真实 T01–T24 证据，缺少环境正确标 BLOCKED/NO-GO，不伪造。当前只提供施工方案，本轮尚未执行任何构建/测试；上述命令必须由 Codex 在本地真实运行。项目路径和脚本参数按本地实际读取确认，若缺 SDK/DLL、NuGet 或游戏环境如实报告具体阻塞。不要将旧 V4 的17测试结果当作本方案 PASS。

### 8.3 用户部署后建议的针对性日志验证（不是自动部署要求）

先留存当前旧档副本，用户自行决定是否部署。使用现有根 `tools\Deploy-Mods.ps1`，若用户明确要求部署，选择与构建一致的配置：`powershell.exe -NoProfile -ExecutionPolicy Bypass -File D:\workspace\bannerlord\tools\Deploy-Mods.ps1 -Build -Configuration Release -Modules ModifiedArmy`。未授权不要执行部署；提交/推送也由用户另行要求。

运行至少覆盖若干完整游戏日、旧档加载+同日保存重载、正式解散开始和完成、仅预测压力、同 Clan 调拨/返乡、驻军独立超3000及无野战场景。建议从最新日志中核对：

- 每个受管理且玩家王国可见的 Clan/day 至多一轮 daily optimization，非每日事件只有状态刷新，实际解散当日最多一个、在途同Clan最多一个；无旧每队即时裁员刷屏。
- 戴·科尔坦/戴·佛尔坎等压力氏族真实 W0/W7 向目标收敛，而不是只因 B 上涨恢复；若没有可安全操作对象，明确原因，不报告虚假达标。旧戴佛尔坎无野战超支要有实际安全驻军减员证据；莉莲/斯瓦尔纳无足够普通兵时不出现非法请求/重复Warn。
- 同一 Clan 真实 W0/W7≤90%B 才解除；>100%启动；实际≤B不启动新财政解散；新创建固定3000，active优化期间无创建，建军 reservation不泄漏。每日增长最多500（排除修复已有超限），驻军L≤3000/field≤6000；实际可能超过硬上限，必须有处理/安全阻塞的真实解释。
- 封建免薪>7的兵未被单纯财政删除、同薪保留封建、7日到期预测正确；75含真实封建/伤员/普通不含Hero；实际裁员保留至少75，整体解散走 native。
- 财政任务失败能被安全取消/重评，真实已执行部分不会重复。返乡真实 SourceFief/BatchId/Hearth/冷却及普通兵 roster 一致；调拨目的地工资额度/容量和源、目的净工资真实。解散完成后实际工资和额度才重新核算，原生资源结算无重复/丢失。实际建筑、总督、Perk、免薪组合工资对照证据要标明 context、native actual/forecast 读数。
- 保留原有军团、攻占驻军、旧档绑定等有效 V4 修复。日志没有 Error 不等于所有场景通过；未触发的测试保留未验证状态。

## 9. 交付要求（Codex 最终报告模板）

新增或更新一份与现有 `ModifiedArmy/baseline/V4_Implementation_Status.md` 区分的状态文件，建议 `ModifiedArmy/baseline/Simplified_Military_Finance_Implementation_Status.md`。不要用旧状态文件宣称六阶段已实现；明确旧 V4 B/C 方案被本次简化方案替代，原 A/D/E/F 已实现部分保留。最终报告包含：

1. 起始/结束 HEAD、branch、工作区状态、实际修改文件和方法、按 I/II/III 完成状态。说明唯一每日入口、旧每Party入口已退出、所有真实写入 owner、实际原生解散调用链、保存键及旧格式兼容。
2. 逐项列出 S01–S35 已执行的生产测试结果 PASS/FAIL/BLOCKED、原官方 T01–T24 实际证据状态。提供真实命令、退出码、关键输出和日志文件位置；注明本地缺失环境/待用户游戏验证，不把只编译当作发布验收。
3. 说明本方案中的保守工程默认及其实际实现：合法旧档额度不全重置、零收益野战不强制全解散/不越过驻军顺序、仅预测/滞回带不启动解散、未知原生解散净节省如何处理、修复额度与正常增长优先顺序、原 Mod 解散钩子保留。若实际代码需要改变这些用户已讨论的业务边界，报告具体差异而非默默新增复杂算法。
4. 证明未修改军事工资预算公式、无新全局虚拟Roster/独立账本、无旧solver活跃路径、无每Party重复破坏性优化入口、无未经授权的军团/玩家/其他模块改变。所有实际资源操作前置、owner、mutation sequence、部分成功/异常处理与日志可追溯。
5. `git diff --check`、实际编译和适用静态/架构/本体测试结果；若 runtime gate 仍BLOCKED，则明确写 `CODE IMPLEMENTED / RUNTIME ACCEPTANCE PENDING (NO-GO)` 而不是“全部验收完成”。若有真正未实现的代码也逐项写明，不得将缺游戏证据当作停止已授权施工的理由。不要自动提交、推送或部署。

**最终完成判定**：现有三阶段真实业务调用链全部接通，单日授权、严格三档额度、500/3000/6000、90%滞回、75、免薪保护、局部工资精算、解散前有限比较、本体解散、预测不解散、驻军最后/局部优先规则及任务到达安全重验均有可验证代码和测试；旧复杂优化实际退出。无需恢复 V4 六阶段中的全局求解或复杂财政清单。
