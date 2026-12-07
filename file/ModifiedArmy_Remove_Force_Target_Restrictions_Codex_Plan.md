# ModifiedArmy：移除固定补员目标及部队创建人数限制

> 独立先行实施任务（阶段 02 之前） | 2026-12-07
> 工作区：`D:\workspace\bannerlord`；模块：`ModifiedArmy/ModifiedArmy`。
> 本文仅为实施计划。参考仓库快照 `967c204a66e5b8e5c5e36622731bdff35fa225e5`，施工时以本地最新代码为准，禁止覆盖用户已有修改。

## 1. 目标及范围

解决战败王国因战争倾向低而降低野战目标人数、又因创建部队至少要求 50 人而长期不能重建部队的问题。先解除不必要的固定人数限制，继续使用现有财政、招募、真实兵源及硬编制约束。不要提前实现 ClanFiscalModel、ClanMilitaryManagementModel、战斗力评估或 6000/4000/3000 新工资额度方案。

| 项目 | 本批处理 |
|---|---|
| 战争倾向决定野战补员目标 | 删除此用途 |
| 和平/战时固定野战补员比例及最低人数 | 删除 |
| 新建野战部队至少 50 人（通常至少新增 49 人） | 删除 |
| 内陆/边境驻军常规补员上限 75%/85% | 删除，使用当前硬编制及护卫预留 |
| 基于固定和平人数的自动复员 | 停用 |
| 文化/建筑/技能驻军硬编制 | 保留 |
| 驻军最低常驻 75 人保护 | 保留，不作为强制补员目标 |
| 现有驻军防御下限、外部增援 | 本批保留，后续另行重构 |
| 本体 PartySizeLimit / PaymentLimit、现有工资模型 | 保留 |
| 招募工资使用率 90%、现有财政预算、兵源、身份、事务、最小封建兵批次 | 保留 |
| 外交战争倾向及战争决策 | 不修改 |

## 2. 野战补员准入：取消战略目标人数

重点文件（均相对于 `ModifiedArmy/ModifiedArmy`）：

- `ForceManagement/Models/ForceManagementModels.cs`：`PartyForceTargetModel`、`RecruitmentAdmissionModel`。
- `ForceManagement/Services/ForceManagementFacade.cs`。
- `Recruitment/Models/DefaultAIRecruitmentModel.cs`。
- `ForceManagement/Services/PartyForceCandidateService.cs`。
- `PartyManagement/Services/PlannedLordPartySubjectFactory.cs`。

1. 野战招募与接收兵员的最大准入人数由当前有效硬编制决定；不再根据战争倾向、和平比例、和平最低人数、自有封邑防守比例推导另一个补员上限。现存 `TargetCount` 若需兼容合同或保存结构，可暂时等于硬编制，但必须明确它只是容量边界，不是必须达到的人数目标。
2. 计划创建部队与现有部队使用相同的容量语义；英雄计入人数一次。预览继续使用现有预计硬编制，不应虚构额外容量。
3. 招募缺口用于筛选/排序时，可使用真实剩余容量，但不能绕过现有招募优先级、预算、任务优先级、兵源或招募资格。不得以填满编制为理由强制招募低阶兵；本批不设计新的兵员价值算法。
4. 保留正式战争、任务保护、合法性、外交等必要判断；不得为了删除补员目标而全局删除战争倾向提供者或外交模块接口。
5. 搜索所有 `TargetCount`、`GapCount`、`GetPartyTarget`、`GetWarTargetRatio`、`GetSafeFieldSurplus` 的调用方，按用途区分准入容量、任务评分、复员、返乡、捐兵。不要机械替换所有引用。

## 3. 创建部队：移除最低 50 人门槛

重点文件：

- `PartyManagement/Services/PartyCreationCoordinator.cs`
- `PartyManagement/Models/PartyCreationSettlementModel.cs`
- `PartyManagement/Services/InitialPartyMobilizationPlanner.cs`
- `PartyManagement/Services/PlannedLordPartySubjectFactory.cs`
- `ForceManagement/Contracts/InitialMobilizationContracts.cs`
- `PartyManagement/Diagnostics/PartyCreationDiagnostics.cs`
- `PartyManagement/Diagnostics/PartyCreationDryRunDiagnostics.cs`

### 3.1 创建条件

- 删除 `MinimumPartyMembers = 50` 及其派生的至少新增 49 名普通士兵的限制。不得改成另一个固定普通士兵数量门槛。
- `InitialMemberCount`（英雄）是计数事实，不是新增兵源要求。保留硬编制容纳初始成员的检查。
- `FindEligibleBase` / `Evaluate` / 创建候选选择 / 预览审批必须同步清理固定人数门槛；不能只修改 coordinator 而让预留或 dry run 继续因 49/50 人拒绝。
- 不再产生源于固定 50 人门槛的 `TargetBelowMinimum`、`InsufficientCombinedTroops`、`InsufficientApprovedRegulars` 等拒绝。真正的硬编制不足、绑定不合法、基地不可用、预算/兵源资格不合法、事务失败等原因仍应正确区分。
- 如没有任何新增普通士兵，不凭空生成士兵。仅当本体允许、管理对象资格及合法基地/绑定/事务等条件均满足时，允许英雄初始部队；不强行绕过本体创建前置条件。封建兵单次合法批量限制仍保留，不能将批量限制变成创建总人数门槛。

### 3.2 保留现有创建事务

保持只读基地评估 → 基地预留 → dry run → 选择合法候选 → 创建一次 → 绑定及实际征召/调拨 → 回滚或完成的流程。预览不扣减兵源、金币或预算；执行时重新核验实际可用容量及兵源；取消未选择候选的预留。保留对已经创建成功但补员比预览少的部队的安全处理，不因未达到旧 50 人目标回滚或解散。

现有 `Approved`、`RequiredNewTroops`、`MinimumPartyMembers` 等合同字段若已无用途，连同入参及调用方删除；如为存档或兼容接口必须保留，明确标记兼容用途，不能参与旧人数审批。

## 4. 驻军：仅移除常规补员上限

重点文件：`Garrison/Models/GarrisonRecruitmentCapacity.cs`、`Recruitment/Models/DefaultAIRecruitmentModel.cs`、`Recruitment/Behaviors/ClanGarrisonRecruitmentCoordinator.cs`。

- `GetUpperTarget`、`GetAutomaticRecruitmentTarget`、`GetSoftRecruitmentFreeSlots`、`GetTransferFreeSlots` 等原来使用 75%/85% 的准入路径统一到硬编制。
- 实际可用驻军人数空间 = `max(0, hardLimit - effectiveCount)`，其中 effectiveCount 包含现有驻军和已预留返营的外出补给护卫；继续调用已有统一容量方法，不能漏算或重复扣除护卫。
- 保留 `NewPartySizeLimitModel.CalculateGarrisonPartySizeLimit`、`CulturalGarrisonCapacityModel` 及文化 XML。不增加旧固定战略人数 100/250/200/400 以外的新上限，也不修改旧工资计算器中的参考战略需求（该工资算法将在阶段 02 替换）。
- 驻军招募排序仍可根据实际编制缺口、边境及最低常驻兵力进行；`GapRatio` 应与统一容量口径一致。
- 本批保留 `GetLowerTarget` 的内陆/边境防御比例及其增援用途。`ExternalReinforcementNeedModel` 继续正常判断，不能因为上限移除而无条件请求增援，也不能将增援目标改为必须填满硬编制。核对增援装载、到达及回营容量的所有调用方，保留真实安全检查。
- `MinimumResidentGarrisonCount = 75` 继续作为现有调出保护与招募排序条件；不增加最低财政保障要求。

## 5. 避免旧目标人数的旁路回归

### 5.1 普通捐兵、调拨与攻城贡献

`GetSafeFieldSurplus` 当前返回 `CurrentCount - TargetCount`。如果直接把目标改为硬编制，绝大多数正常野战部队的捐兵余量会变成 0。

- 核对 `GarrisonTransferPolicyModel.GetAllowedDonationCount`、`PartyExchangeModel`、`PartyExchangeService`、`TroopTransferService`、`PartyVisitExecutionService` 等全部规划、预览和执行入口。
- 普通野战向驻军捐兵暂时使用既有 `GarrisonTransferPolicyModel` 的 operational surplus（基于实际编制、工资、粮食及既有最低安全人数），将其抽取为独立安全余量计算，供所有普通捐兵调用方共享；不再和旧战略目标人数取 min。避免 facade 与 policy 相互递归。保留已有请求量、目的地容量、军队/军事任务、身份及事务检查。
- 新占领定居点的特殊贡献继续使用其独立保护规则，不应被普通捐兵余量误拦截。驻军向野战抽调仍受最低常驻 75 人及现有资格保护。

### 5.2 旧封建兵战时休整

`WarRestPolicyModel` 目前使用旧 `ForceTarget.TargetCount` 作为 MilitarySafeFloor，并读取 disposition/aggressive 字段计算紧迫度。直接将硬编制当作休整下限会使大部分休整失效。

本批不重新设计休整。必要时把现有旧休整所需的安全下限和紧迫度输入隔离到仅供旧休整使用的兼容计算，不得继续作为招募、创建、普通调拨的准入条件。旧休整专用规则和配置仍有引用时保留，待阶段 04 删除/替换。不要修改封建兵服役、免薪、返乡批次、冷却或事务。验收要求旧休整不会因硬编制替换而被意外全面停用。若本地已有不同休整实现，优先保留原语义并报告差异。

### 5.3 停用基于固定和平目标的自动复员

- 检查 `PeaceDemobilizationModel`、`DemobilizationBehavior`、`DemobilizationService`、`AiForcePlanningModel`、`AiForcePlanningBehavior`、`PartyForceCandidateService`、`PartyVisitExecutionService`。
- 停止新建基于固定和平人数的复员计划；模型评估及访问执行入口均应拒绝该用途，避免自然访问绕过停用。
- 对旧存档中的未完成 `PeaceDemobilize` 任务安全取消/重新规划，释放相关预留；不得中断已经提交的事务或破坏恢复中的任务。保留存档所需类型、枚举值及读取兼容。
- 不影响本体正式解散、其他返乡路径、普通调兵或战时休整。不引入新的财政复员算法。

## 6. 配置、日志及兼容性

- 搜索 `common/MilitaryConfig.cs`、`ModuleData/militaryConfig.xml` 和所有消费者；清理不再被任何运行时或兼容用途使用的 `PeaceTargetRatio`、`PeaceMinimumCount`、`AggressiveWarDispositionThreshold`、`OwnFiefDefenseTargetRatio`、`InteriorGarrisonUpperRatio`、`BorderGarrisonUpperRatio` 等配置及解析。若旧休整仍用某项，明确保留理由及后续清理阶段。不移除本批保留的防御下限、最小封建兵批量、增援或休整配置。
- 清理失效的固定 50 人拒绝原因、旧目标人数日志及相应英文模板、`ModuleData/submodule_strings.xml`、`ModuleData/Languages/CNs/modifiedarmy-zho-CN.xml` 中无引用的汉化。保留兼容/其他业务仍需使用的文本。
- 不新增兵源周报、游戏日字段或重复拒绝日志；沿用现有日志范围（玩家所在王国及其敌对王国）、去重和汉化机制。合法基地预留拒绝按现有已确定策略处理，不恢复刷屏。
- 只修改 ModifiedArmy 必要文件，不修改反编译 `code` 目录，不变更其他 MOD 的战争倾向行为。不改变已有玩家手动控制和本体非管理对象行为。

## 7. 验收清单

| 场景 | 预期 |
|---|---|
| 同等硬编制/财政，战争倾向 -100、-50、0、100 | 野战招募及创建的容量准入一致 |
| 旧和平目标低于硬编制 | 招募不再被旧和平目标拦截 |
| 可合法动员 1、20、49、50 名新增士兵 | 不因旧 50 人门槛拒绝；封建兵批次规则独立有效 |
| 合法英雄初始部队、无新增普通兵 | 按本体及合法基地等真实条件处理，不虚构兵源 |
| 非法基地/绑定、真实预算或兵源不足 | 仍拒绝相应不合法操作；无事务副作用 |
| 多个候选基地及并发预留 | 仍只创建一次，无预留泄漏或重复兵源扣减 |
| 内陆驻军达 75%、边境驻军达 85% | 如财政/兵源允许，可继续补员到有效硬编制 |
| 驻军有外出补给护卫 | 预留编制正确，回营不因本批引入超编 |
| 驻军向野战调兵 | 最低常驻 75 人保护仍有效 |
| 普通野战未满硬编制但有旧 operational surplus | 不因兼容 TargetCount=HardLimit 而一律无法捐兵 |
| 新占领定居点、外部增援、旧战时休整 | 各自原有特殊机制仍有效 |
| 和平及旧存档复员任务 | 不再因固定人数目标自动复员；取消旧任务不损坏数据 |
| 招募预算、工资使用率、兵种资格 | 与本批修改前一致；90%工资约束不变 |

构建前全仓检索旧人数限制与相关日志，列出残留引用及理由。使用本地既有工程/构建脚本执行 ModifiedArmy 编译；检查 XML 合法性、相关汉化键及存档兼容。如果无法运行游戏，明确区分已通过编译、静态检查和待实机验证的项目，不得声称已完成实机验证。

## 8. 实施交付

施工完成后报告修改文件、旧限制清理情况、保留的临时兼容机制、编译结果及待实机测试项。部署沿用现有脚本：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File D:\workspace\bannerlord\tools\Deploy-Mods.ps1 -Modules ModifiedArmy
```

不自动提交或推送；由用户决定提交。建议 commit message：`fix(modifiedarmy): 移除固定补员目标及部队创建人数限制`。
