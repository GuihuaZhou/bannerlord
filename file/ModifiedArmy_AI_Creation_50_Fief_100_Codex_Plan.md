# ModifiedArmy ｜ AI 建军门槛与村庄封建供养调整

## 给 Codex 的执行指令

在 D:\workspace\bannerlord 中读取本方案，按当前工作树完整实施两项需求，完成可执行的编译、自动化测试和差异审查。仅改 ModifiedArmy 及其直接相关测试、汉化和规则说明。未经明确授权不得部署、提交、推送、开 PR 或覆盖用户修改。无需先应用任何补丁。

本文参考 GuihuaZhou/bannerlord main 的 907719fc3ea1e342c3e5f8b63a317af3ad33cd7b。先检查 git rev-parse --show-toplevel、git branch --show-current、git rev-parse HEAD、git status --short，读取根目录和目标目录适用的 AGENTS.md、ModifiedArmy/CODE_ORGANIZATION_RULES.md。检查本地是否已有部分修改，不要重复打补丁。按最新源码及实际游戏 DLL 核对调用链，记录与本文的差异。先简述范围、资源写入顺序和验证计划，再直接实施。

## 1. 目标与边界

1. 普通受管 AI 每次尝试建军按以下顺序检查。氏族部队上限 → 建军军费预留资格 → 合适的 Hero → 单个合法绑定定居点可实际批准调遣至少 50 名普通士兵。无合格基地不得调用生成 Party 的 API。取消独立综合评分门槛，保留 Hero 选择排序。
2. 所有文化村庄使用 100% 有效 Hearth 作为封建供养总预算。适用于玩家与 AI，包含读档后的既有村庄。
3. 保留受管范围。玩家氏族、小势力、叛军、关闭统一规划及其他原本不受管的路径维持原行为。不得给已有小部队强制解散或补兵。此次不改日常补员、普通访问捐兵、攻占驻守、军团、财政公式及其他模块。
4. 实施口径为创建前可批准调遣 50 人，不含领队和雇佣兵。50 是最低资格，不是征召上限。生成后实时状态改变的处理见第 4 节。

## 2. 当前流程与源码入口

以下运行时代码相对 ModifiedArmy/ModifiedArmy。仓库根目录 code/HeroSpawnCampaignBehavior.cs、code/MobilePartyHelper.cs 仅作本体参考，禁止修改。核对当前 DLL 的方法签名、静态或实例调用、分支与所有直接生成入口。

- 本体每日从 OnNonBanditClanDailyTick 经 TrySpawnHeroesAndParties 进入 ConsiderSpawningLordParties。当前 Recruitment/Patches/HeroSpawnSettlementPatch.cs 对该方法有入口军费预检，循环内选将前也做军费检查。
- PartyManagement/Models/NewClanTierModel.cs 对普通 AI 取本体上限和氏族封邑数量的较小值。遍历空缺时，本体 GetBestAvailableCommander 选择 Hero，随后将英雄统兵分与 CalculateScoreToCreateParty 的氏族分相加，要求大于 100。氏族分包含金币乘 0.01、封邑与现有部队数量差乘 100、无部队及小势力加分。删除的是最后这道综合评分判断。选将仍需使用本体选择和资格逻辑，包括现有候选回退行为。
- 本体 SpawnLordParty 由 Prefix 对受管 Hero 接管。PartyManagement/Services/PartyCreationCoordinator.cs 正式预留工资，枚举基地、临时预留绑定、执行只读预演并择优。生成后正式绑定、转换工资额度、进城、实时征召。成功返回后本体发放初始物品。
- PartyManagement/Models/PartyCreationSettlementModel.cs 的 BindingEligible 仅表明可绑定。InitialPartyMobilizationPlanner.DryRun 计算批准数。ForceManagement/Contracts/InitialMobilizationContracts.cs 的 Approved 原先只检查 RejectReason，因而仅批准 1 人也可能通过。
- Fief/Models/VillageFiefData.cs 的 GetFeudalBudgetHearth 原先按有效户数乘 FiefWeight / (FiefWeight + ProfessionalWeight) 向下取整。分支配额、生产准入和超额检查都需追踪到同一预算来源。

## 3. 建军检查与改动顺序

### 3.1 上限、军费与选将

- 先按当前 ClanTierModel 和 WarPartyComponents.Count 判断空缺。满额直接结束，不做昂贵财政计算或选将。每次连续建军前重新核实空缺及可用额度。一次候选失败不得无限循环或同轮反复尝试同一领队和相同基地。
- 移除或后移早于上限检查的重复军费预检。选将前调用现有 ClanFinancialEvaluationService.CanCreateManagedParty 做只读预留资格检查。保留财政快照、恢复就绪、财政解散、全局和局部压力、未分配工资额度等检查。使用现有 NewPartyInitialWageLimit，参考值 3000，禁止另设金额或直接扣金币。
- 按本体 GetBestAvailableCommander 选将，无合适 Hero 结束。保留英雄统兵评分、年龄、身份、在队及俘虏等原有判断。确认当前版本的后备选将路径。不要全局修改 Hero 评分函数。
- 将选将前资格检查与选将后正式占用额度分开。沿用 MilitaryWageAllocationService.TryReserveCreation，在首次评估基地前取得唯一令牌。直接创建入口也要检查上限、领队合法性和正式预留，不得绕过基地预演或重复占用额度。
- 对受管 AI 跳过综合分大于 100 的条件。优先在现有 Harmony 适配器中精确定位本体条件分支，受管路径直接进入原创建调用，其他路径仍走原评分。禁止通过伪造高分或负无穷阈值实现。保留本体循环、返回值、初始物品发放和新游戏语义。清理失效的综合评分通过日志，避免仍声称通过 100 分检查。
- 保证 IL 栈平衡、跳转标签及异常块正确。先完整验证匹配再改写，无法唯一匹配时保留原 IL 并记录明确错误，报告功能降级。保留独立的正式军费及 50 人检查。验证受管创建失败返回 null 时不会重新走原版生成逻辑。

### 3.2 基地与 50 人门槛

沿用 PartyManagement/Bindings/PartySettlementBindingBehavior.GetCreationBaseRejection。仅允许本氏族城镇或城堡，排除围城、所有权不符、无有效 ID、已有绑定、其他创建预留及现任所有者已有服役部队占用等情况。一个基地不合格应继续评估其他候选。

1. 保留原有可用兵源估算与排序。估算只用于筛选或排序，不能以库存、驻军总人数或估算直接放行。
2. 每个可绑定基地使用现有临时预留和 RunSingleDryRun。沿用 PlannedLordPartySubjectFactory，初始成员包含领队 1 人。封邑兵与职业兵共享同一 RecruitmentSimulationState，先检查原有封邑兵批次及准入，再按剩余容量模拟安全调拨驻军。核实现有 PreviewPlannedFiefRecruitment 在限制后仍执行最低批次。保留原配置 MinimumFiefRecruitBatch，当前 25。
3. 在 InitialPartyMobilizationPlanner.DryRun 生成最终清单后检查 ApprovedTotal = ApprovedFiefCount + ApprovedGarrisonCount。设置唯一常量 MinimumInitialRegulars = 50。小于 50 返回 Reject(result, "InsufficientInitialRegulars")，等于 50 即可通过人数检查。保留更早发生的拒绝原因。检查全部成功出口，确保未完成的预演不会被视为通过。
4. 只统计该基地所属村庄可依法征召的封邑兵和该基地安全可调拨的职业兵。不得计入英雄、雇佣兵、未来产能、已服役或冷却兵、受保护驻军及其他基地兵源。伤兵沿用现有合法准入规则。不得重复计算同一兵员。工资、目标编制、容量及驻军安全底线均生效。
5. 不合格立即释放该基地临时预留。合格候选按批准人数降序、距离升序、定居点 StringId 序数升序择优。释放未选候选。无候选时释放工资及绑定预留并返回 null，不撤总督、不创建部队、不写入兵员或户数。
6. 仅合格预演可进入 RemoveGovernor 和 MobilePartyHelper.SpawnLordParty。避免在多处复制阈值。确认成功后只有一次绑定、工资转换、初始征召与本体初始物品发放。

## 4. 实际征召与失败处理

预演不锁定兵员。InitialPartyMobilizationCommitter 在生成后重建实时候选并按现有评分执行，可能与预演不同。核查生成前可识别的容量、兵种、批次和工资限制，避免已知条件导致稳定少招。不得把预演清单直接写入真实名册。

若生成后因回调或实时状态变化导致实际封邑兵加职业兵少于 50，沿用既有部分成功语义，保留已生效资源变化并单独记录差额及原因。不得凭空补兵、回滚、反向调拨或删除已经征兵的部队。明确区分预演不足而禁止生成和生成后实时不足。后者须作为独立测试和交付风险报告，不能宣称最终人数绝对保底。

所有返回及异常分支核查工资与绑定令牌生命周期。不得遗留预留、重复转换或误释放正式绑定。保存字段、类型 ID、SyncData 键和服役批次保持兼容。

## 5. 村庄封建供养统一为 100%

- GetFeudalBudgetHearth 直接返回 GetEffectiveSupplyHearth()。保留原参数契约和有效性检查。沿用 max(0, floor(村庄当前 Hearth + MobilizedHearth))，不得再次加回动员户数。
- GetFeudalBudgetRemainingHearth 仍为总预算减实际占用。待命、在役、冷却按现有文化和等级成本计入，保留负余额表达超额。保持兵种分支 XML 权重、最大余数分摊、零权重限制及在役保护。各有效分支配额合计等于村庄有效户数。
- 清理仅用于旧供养比例的缓存字段与判断，保留日期、模板、有效户数及必要的失效机制。读档后重建派生配额，不改真实 Hearth、动员记录或士兵数量。
- 搜索 GetFeudalBudgetHearth、GetEffectiveSupplyHearth、FiefWeight、ProfessionalWeight 和相关界面、周快照、诊断、测试，排除仍独立套用旧比例的路径。只改封建供养用途。不要把 MilitaryDoctrine 权重改成 100/0，不改职业训练、封建生产速率、各等级供养成本、招募偏好、免薪或返乡冷却。
- 100% 只改变供养容量。已有村庄按原生产机制逐步补充，不立即填满，不将 1000 户解释为 1000 名士兵。

## 6. 诊断与汉化

沿用共享玩家王国过滤器和现有日志等级，按同次尝试汇总或去重。英文基础模板与中文语言资源占位符一致。检查 PartyCreationDiagnostics.PreviewRejected、Commit 以及 NoApprovedBase 的空值安全，避免仅显示英文原因码。成功日志不能将领队计入士兵数。

拒绝示例 ｜ 巴旦尼亚芬·埃因加尔的卡费德在德鲁伊莫尔堡未能建军。封邑兵库存 6，最低批次 25，批准封邑兵 0、职业兵 1，合计 1，最低要求 50。原因 InsufficientInitialRegulars。

实时不足示例 ｜ 预演批准 53 人，实际调入封邑兵 25、职业兵 21，合计 46，差额 4。另列雇佣兵、总人数、限制原因和尝试编号。正常满额和无领队无需反复刷屏。

## 7. 必测矩阵

在现有测试工程或脚本中加入可重复执行的断言，优先调用实际生产方法。单纯文本搜索不能替代行为测试。下表默认其他条件合法，职业兵列为有效批准数。

|封邑兵库存|职业兵|预期|
|---:|---:|---|
|0|49|拒绝，领队不能补足第 50 人|
|0|50|通过，初始目标至少允许 51 名成员|
|24|30|封邑兵未达批次，拒绝|
|25|25|通过|
|40|10|通过|
|50|0|通过|
|100|50|按实际批准量征召，不截断到 50|

另测以下路径。

- 满额、额度 2999、额度恰好 3000、无领队、综合分不足或恰好 100、非受管氏族、同日连续创建、直接创建、新游戏及旧档。核实检查顺序和正式预留释放。
- A、B 各 30 不得拼凑。A 不合格 B 合格时选 B。已绑定、被围城、仅靠雇佣兵达标、库存充足但工资或容量只允许 49 人均拒绝。相同批准数验证距离和 ID 排序。
- 用历史日志案例回归。卡费德库存 6、职业兵 1，加汶 8 和 6，明瑟 22 和 9，里谢尔达 23 和 9，温坎提俄斯 16 和 23，在原库存条件下均拒绝对应基地。以固定输入测试，不假设新供养规则下库存仍相同。
- 预演不改变兵员、伤兵、金币、Hearth、冷却及服役记录。测试全部候选拒绝、绑定冲突、预演异常及生成后实时不足。检查令牌无残留，真实兵员来源与目标守恒。
- 帝国、瓦兰迪亚、阿塞莱、斯特吉亚、巴旦尼亚、库赛特、诺德各用有效户数 1000，预期预算均为 1000。另测当前 800.75 加动员 200 得 1000，零户、超额、零权重分支、同日户数变化、读档重算。确认职业兵和文化成本配置未变化。

## 8. 构建与交付

检查 ModifiedArmy/tools 下 Invoke-ReleaseValidation.ps1、Test-ArchitectureReleaseGate.ps1、Test-RuntimeAcceptanceEvidence.ps1、Test-NativeSpawnPatch.ps1、Test-ClanMilitaryManagement.ps1、Test-LocalizationPlaceholders.ps1 的实际存在性、参数及副作用。运行适用检查和相关测试，按工程实际路径分别构建 Debug、Release。不得为通过检查而删除有效断言。旧规则断言随需求更新并说明原因。

运行 git diff --check、git diff --stat、git status --short 并审阅完整差异。最后报告基准及最终 HEAD、修改文件、当前与修改后流程、测试命令和各项 PASS / FAIL / BLOCKED、未验证的本体回调及存档风险。没有游戏实测证据就标记对应项目 BLOCKED。不得部署、提交或推送。
