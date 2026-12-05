# ModifiedArmy 日志优化实施记录

日期：2026-12-05（北京时间）。依据：file/ModifiedArmy_Logging_Optimization_Codex_Plan.md V1.1。

## 范围和状态

仅修改 ModifiedArmy 的日志及必要的诊断辅助逻辑。未部署、未提交、未推送。

起始 HEAD：8ddc0c09828780cf8472dd1041d23a1b4a98cc29。
交付时 HEAD：572976888c55743093401f0e404f927af22951fa。
工作期间仓库出现独立的 ModifiedPolitics 提交，本次未修改该模块源文件。

## 各类别处理

| 类别 | 实现 |
| --- | --- |
| 军团资格 | 常规入口、候选、门槛和结果输出注释；围城战力不足在既有计算值处逐次输出 Debug，无每日缓存、限频或新增王国过滤。线程内结果传递继续保留。 |
| 军团决策 | 常规阶段和评分输出注释；实际创建意图 Debug，实际 ArmyCreated 事件 Info。 |
| DryRun | 原常规输出整段注释；资源快照、生产预演及一致性判定保留；资源变化或预演异常由独立 Error 输出。 |
| 领主部队创建 | 准备、拒绝、成功、异常使用不同模板。每次尝试保留 AttemptId；候选预留和预演拒绝在同次尝试内汇总。成功使用实际封邑兵、职业驻军、雇佣兵及最终人数。 |
| 兵力规划和任务 | 合并日常规划输出；随机拒绝、达标、继续原任务等静默；持续规划按原因/目标变化记录。任务创建/类型变化 Info；路线专项诊断默认关闭。 |
| 统一调兵 | 每次事务一个主要最终结果；正常拒绝 Debug，实际转移 Info，异常部分执行 Warn，恢复或守恒错误 Error。不再把计划最终人数写成实际人数。 |
| 封建供养和裁减 | 分支配额及生产明细为默认关闭的专项诊断；周结算输出供养快照；NoEligibleTroops/RemainingOverQuota 为正常 Info，真实裁减不一致 Error。 |
| 兵源 | 按最新要求取消兵源周报及其专用累计、基线采集和中文模板；保留每日 Debug 结算，区分计划量与实际量。 |
| 驻军后勤 | 本地产出入仓 Debug；粮食消耗接入周报；开始缺粮 Notice、解除缺粮 Info，持续缺粮不逐日输出。 |
| 外部增援 | 评估按需求/原因变化记录；关闭自动增援或没有需求时静默；创建日志补充名称；无实际派遣不输出日常 Info 扫描。 |
| 财政和损耗 | 工资首次超限 Notice、恢复 Info；普通原版逃兵事件按部队和游戏日汇总 Info，不引入重大损耗阈值。 |
| MA.Diag | 移除两处活动通用标签；按功能输出。审批后提交为零使用实际失败阶段/原因；区分正常容量或候选变化和未解释的执行失败。兵源消费新增诊断原因输出，保留原 bool 结果和原提交顺序。 |
| 绑定及初始化 | 常规绑定探针默认关闭；实际绑定/解绑和恢复摘要保留；真实冲突全局可见；模板注册明细关闭、初始化汇总使用实际模板/成功/失败数。配置、Provider、AI补给启动保留精简日志。 |
| 汉化和生命周期 | 新增英文基础模板、中文短标签及翻译；诊断状态采用战役弱键缓存，并在现有 SessionLaunched 边界清理，不写入存档。 |

专项开关：ModLogger.DetailedDiagnosticsEnabled，默认 false。它不控制围城战力不足、部队创建最终拒绝或真实异常。原屏幕/文件等级仍独立生效。

## 观察口径和限制

- 兵源周报已按后续要求移除；驻军后勤周结算仍标明本会话观测区间，不回填读档前历史。封建供养周结算是当前快照，不伪装成一周累计流量。
- 粮仓收支统计目前采集本地产出和原版驻军实际消耗；购买、运输等其他移动不归入这两个累计值。库存前后值仍是真实快照，模板明确说明范围。
- 普通逃兵日汇总只统计本会话已收到的原版事件；当日尚未跨日的记录以及尚未到周结算的累计值保存在内存，会话结束后不恢复。最后不足周期不构成完整全天/全周证据。
- 原版逃兵原因沿用当前可观察状态的优先级判定，不声称能精确拆分同一次事件的多种并存原因。其他业务域的兵役到期等结果保持其原有业务处理，不补造未采集的日累计。
- 当前交易服务已有前向保留部分结果的实现；本次没有新增补偿、回滚或冻结机制，也不会打印未实际发生的补偿成功。

## 验证

| 检查 | 结果 |
| --- | --- |
| ModifiedArmy Release 构建 | PASS，0 errors；仍有现存架构/过时API警告。 |
| ModifiedPolitics Release 兼容构建 | PASS，0 errors；没有修改其源码。 |
| 静态架构门禁（ProtectionBase=起始 HEAD） | PASS；依赖方向、SaveId 8/9、写入归属等检查通过。 |
| 默认 Invoke-ReleaseValidation | FAIL：默认旧基线 72ef039 将已有 ARCHITECTURE.md 历史改动列为保护文件变化。本次未改该文档，也未修改门禁脚本。 |
| 现有 Test-LocalizationPlaceholders.ps1 | PASS。 |
| 新增内联日志翻译及占位符检查 | PASS。 |
| 连续五次相同部队创建拒绝 | PASS：隔离环境链接生产 PartyCreationDiagnostics，得到五条 Debug 和不同 AttemptId。 |
| 连续五次相同围城战力不足 | PASS：抽取生产 SiegeStrengthRejected 方法、使用模拟游戏上下文，得到五条 Debug。非实机证明。 |
| 已创建但零招募的结果等级 | PASS：隔离测试为 Info。 |
| 资源写入/随机数/存档静态对比 | PASS：受改文件中 AddToCounts、金钱、工资、生成/销毁、入城、MBRandom、Saveable 注解及 SyncData 键的调用点/标识对比未变。此检查不能证明完整运行行为。 |
| 诊断开关所属方法语法树检查 | PASS：提前返回只位于日志辅助方法及仅观察状态的移动诊断 Prefix。复核发现的两处错误位置已修正。 |
| git diff --check | PASS。 |
| T01–T24 运行证据门禁 | BLOCKED，现有矩阵全部缺少实机证据，NO-GO。 |
| 旧存档加载、真实五次触发、日志数量/体积对比 | BLOCKED，尚未部署或在游戏内执行。 |

复核命令：

```powershell
& .\ModifiedArmy\tools\Test-ArchitectureReleaseGate.ps1 -ProtectionBase 8ddc0c09828780cf8472dd1041d23a1b4a98cc29
& .\ModifiedArmy\tools\Test-LocalizationPlaceholders.ps1
& .\ModifiedArmy\tools\Test-RuntimeAcceptanceEvidence.ps1 -RequireGo
```

## 修改文件

以下相对路径包含本次运行代码和资源修改；未包含用户原有施工方案。
- `ModifiedArmy/ModifiedArmy/Army/Behaviors/MarshalArmyAiBehavior.cs`
- `ModifiedArmy/ModifiedArmy/Army/Diagnostics/MarshalArmyDebugTrace.cs`
- `ModifiedArmy/ModifiedArmy/Army/Diagnostics/MarshalArmyEligibilityTrace.cs`
- `ModifiedArmy/ModifiedArmy/Army/Models/DiagnosticArmyManagementCalculationModel.cs`
- `ModifiedArmy/ModifiedArmy/Army/Patches/MarshalArmyPatches.cs`
- `ModifiedArmy/ModifiedArmy/Army/Services/ArmyAuthorityProviderRegistry.cs`
- `ModifiedArmy/ModifiedArmy/common/MilitaryConfig.cs`
- `ModifiedArmy/ModifiedArmy/Fief/Models/FiefPartyManager.cs`
- `ModifiedArmy/ModifiedArmy/Fief/Models/FiefPartyTemplate.cs`
- `ModifiedArmy/ModifiedArmy/Fief/Models/PartyData/FiefPartyReinforcement.cs`
- `ModifiedArmy/ModifiedArmy/Fief/Models/VillageFiefData.cs`
- `ModifiedArmy/ModifiedArmy/ForceManagement/Behaviors/AiForcePlanningBehavior.cs`
- `ModifiedArmy/ModifiedArmy/ForceManagement/Behaviors/ForceManagementBehavior.cs`
- `ModifiedArmy/ModifiedArmy/ForceManagement/Diagnostics/ForceRecruitmentDiagnostics.cs`
- `ModifiedArmy/ModifiedArmy/ForceManagement/Diagnostics/PartyMovementTracePatch.cs`
- `ModifiedArmy/ModifiedArmy/ForceManagement/Models/PartyExchangeModel.cs`
- `ModifiedArmy/ModifiedArmy/ForceManagement/Services/ForceEntryPatchAudit.cs`
- `ModifiedArmy/ModifiedArmy/ForceManagement/Services/PartyExchangeService.cs`
- `ModifiedArmy/ModifiedArmy/ForceManagement/Services/TroopTransferService.cs`
- `ModifiedArmy/ModifiedArmy/ForceManagement/Services/WarDispositionProviderRegistry.cs`
- `ModifiedArmy/ModifiedArmy/ForceManagement/Transport/ReinforcementTransferService.cs`
- `ModifiedArmy/ModifiedArmy/ForceManagement/Transport/ReinforcementTransportBehavior.cs`
- `ModifiedArmy/ModifiedArmy/Garrison/Behaviors/GarrisonLocalProductionSupplyBehavior.cs`
- `ModifiedArmy/ModifiedArmy/Garrison/Patches/GarrisonFoodConsumptionPatch.cs`
- `ModifiedArmy/ModifiedArmy/Main.cs`
- `ModifiedArmy/ModifiedArmy/ModuleData/Languages/CNs/modifiedarmy-zho-CN.xml`
- `ModifiedArmy/ModifiedArmy/ModuleData/submodule_strings.xml`
- `ModifiedArmy/ModifiedArmy/PartyManagement/Behaviors/PartyPersonnelLossLogBehavior.cs`
- `ModifiedArmy/ModifiedArmy/PartyManagement/Bindings/Diagnostics/PartyBindingDiagnostics.cs`
- `ModifiedArmy/ModifiedArmy/PartyManagement/Diagnostics/PartyCreationDiagnostics.cs`
- `ModifiedArmy/ModifiedArmy/PartyManagement/Diagnostics/PartyCreationDryRunDiagnostics.cs`
- `ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Services/ClanFinancialEvaluationService.cs`
- `ModifiedArmy/ModifiedArmy/PartyManagement/Services/PartyCreationCoordinator.cs`
- `ModifiedArmy/ModifiedArmy/Recruitment/Behaviors/GarrisonRecruitFromPrisonersBehavior.cs`
- `ModifiedArmy/ModifiedArmy/Recruitment/Diagnostics/SettlementCycleDiagnostics.cs`
- `ModifiedArmy/ModifiedArmy/Recruitment/Patches/GarrisonRecruitmentPatch.cs`
- `ModifiedArmy/ModifiedArmy/Recruitment/Pools/Behaviors/SettlementManpowerProductionBehavior.cs`
- `ModifiedArmy/ModifiedArmy/Recruitment/Services/GarrisonRecruitmentExecutionService.cs`
- `ModifiedArmy/ModifiedArmy/Recruitment/Services/ProfessionalRecruitmentService.cs`
- `ModifiedArmy/ModifiedArmy/Utils/DiagnosticState.cs`
- `ModifiedArmy/ModifiedArmy/Utils/ModLogger.cs`


## 后续覆盖：关闭刷屏拒绝日志

按用户实际日志反馈，注释军团围城战力不足 Debug，以及部队创建正常拒绝 Debug；创建正常拒绝在构造文本前返回，围城诊断钩子保留为空操作。此要求覆盖本文及原方案关于两类日志逐次输出的旧要求，旧五次输出测试结果只代表调整前版本。创建成功、真实异常以及业务判断均保持；未部署、未提交。


基地预留拒绝补充：PartyBindingDiagnostics.LogReservation 在 rejected=true 时直接返回，即使开启专项诊断也不打印正常预留拒绝。已有部队创建最终正常拒绝输出仍保持注释。重复尝试来源为本体 HeroSpawnCampaignBehavior.ConsiderSpawningLordParties 的空缺名额循环：失败返回 null 后下一轮仍可能选中同一空闲领队。此次未改变该循环或新增重试去重。

