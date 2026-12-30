# ModifiedPolitics 王国派系第二阶段 V2：收益模型重构与平衡修复施工方案

> 文档类型：Codex 可执行施工任务书（不是代码已实施或游戏验收报告）  
> 目标仓库：`GuihuaZhou/bannerlord`  
> 目标模块：`ModifiedPolitics` / `PoliticalBloc`  
> 基准提交：`037300bb3dca7dad775344a3aced7c1f8858cfe9`  
> 基准日志：`ModifiedPolitics(20261215-155659).log`  
> 版本：Phase2 V2，替代旧 Phase2 方案中冲突的收益、接纳、制衡、留存及候选排序设计。  
> 授权范围：修改目标模块源码、测试及对应本地化，执行本地编译和测试；不授权部署、提交、推送、创建 PR 或修改其他模块。

---

## 0. 执行摘要与施工纪律

### 0.1 本次修复的目标

第一阶段的问题是所有家族倾向加入最强派系；第二阶段的问题是收益公式、接纳成本和留存判断不自洽，导致九个王国的十五个派系在同一周全部解散，后续又很难重新创建。

本次应从根源修复政治收益模型，而非对退出、解散等现象进行补偿。最终使得：

1. 家族原有政治实力与加入派系带来的额外收益分离。
2. 派系额外合作收益取决于实际政治实力、成员之间关系与理念、成员贡献和组织内部竞争。
3. 封地需求在独立与派系状态均有效；家族不能因加入派系而丧失原有基础封地与官职机会。
4. 创建、加入、领袖接纳与成员留存使用同一份效用计算，不再分别发明互相矛盾的评分。
5. 正常派系可以稳定存续；大派系的扩张受到个人收益稀释与合作成本的自然约束。
6. 共同制衡只奖励真实存在的共同政治对手，不以形成多个派系为强制目标。
7. 原有存档中的垄断派系通过正常评估自然调整，不强制清除派系或重置存档。
8. 保留领袖主动退出后派系解散的现有规则，不引入继任、派系合并、直接转派等新机制。

### 0.2 给 Codex 的执行要求

本任务为完整 V2 修复，不是只修改几个阈值。按本文阶段逐项实施，所有非游戏内阻塞的工作应在同一任务内完成。不要只写分析、伪代码或未来工作清单。阶段是独立的验证门槛，不是需要用户反复授权的流程。

严格遵守根目录 `AGENTS.md`，以及本地实际存在的目标目录下 `AGENTS.md`。根目录规则要求先确认 Git 状态、保留无关修改、按领域组织代码、明确状态所有权、保留存档契约、真实报告测试结果。

从仓库根目录执行前置核查：

```powershell
git rev-parse --show-toplevel
git branch --show-current
git rev-parse HEAD
git status --short
Get-Content .\AGENTS.md
```

核查本地分支、HEAD 和未提交修改。本文编写时 GitHub 最近提交为 `037300bb3dca7dad775344a3aced7c1f8858cfe9`（`feat(ModifiedPolitics): rebalance political blocs and optimize clan splitting`），未发现 `ModifiedPolitics/AGENTS.md`、`ModifiedPolitics/ModifiedPolitics/AGENTS.md`、`ModifiedPolitics/ModifiedPolitics/PoliticalBloc/AGENTS.md`、`ModifiedPolitics/tests/AGENTS.md`；如果本地存在上述或其他更深层的规则，以实际规则为准。

若本地 HEAD 已前进，先对照受影响文件和本方案进行差异核查；不得机械覆盖更新。若当前代码与本文确认的接口不同，应调整具体接线方式并在交付报告中列明，不改变本文的业务公式。不要执行 `git reset --hard`、清理工作区、覆盖无关修改、自动提交或推送。

### 0.3 明确不做的事项

- 不修改 `ClanDevelopment` 氏族分家、婚姻、收养、生育、工资、征募、经济及宗藩外交机制。
- 不修改 `ModifiedArmy` 或其他模块；不改变现有项目依赖方向。
- 不修改政治实力模型的 60/30/10 权重，也不新增第二套实力模型。
- 不修改 Native 封地分配、投票、君主裁决、实际官职任命及解任行为。
- 不新增 UI、玩家派系交互、实际影响力消耗、实际金钱消耗或关系变化。
- 不新增 MCM/XML 游戏参数；本次参数集中为内部常量。
- 不增加成员人数硬上限、派系实力硬上限、最低派系数量、随机踢人、强制反对派。
- 不加入领袖继任、直接转派或派系分裂/合并新业务；自愿退出及现有冷却仍为成员转换的唯一路径。
- 不修改已有存档字段、类 ID、SyncData key，不新增存档模型，不对旧存档做批量重置。
- 不因旧模型运行结果异常而手工修正现有派系成员。

### 0.4 证据等级

本文区分三类证据：

- **源码事实**：从上述 Git 提交读取的当前实现。
- **日志事实**：从完整日志重新统计或精确行段提取的结果。
- **设计参数/离线近似**：本次给定的拟实现机制与测试约定，不是游戏运行验收结论。

前几轮设计讨论包含50周离线模拟结果；它们只能用于提出测试假设，不能代替本次生产代码测试。本文生成时实际重新执行了第133周122组创始候选的封地收益复算，详见第14节及附录。完整官职、全体两两关系、确切普通创建资格和未来真实政治事件在现有日志中不全，不能声称已完成真实全图长期回放。不得以缺失数据为理由让 Codex 任意选择核心公式或跳过验收；使用明确的合成数据和标明假设的情景测试。

---

## 1. 当前源码和日志审计（必须先理解）

### 1.1 关键源码目录及实际类

下列相对路径以 `ModifiedPolitics/ModifiedPolitics/PoliticalBloc/` 为根，另有明确说明的除外。

| 文件 | 当前类或方法 | V2 施工范围 |
|---|---|---|
| `Models/BlocBenefitModel.cs` | `BlocBenefitModel.Demand/Support/Diminishing/Fief/Office/Overlap`；同文件 `CounterBlocAlignmentModel` | 替换收益模型及制衡纯函数 |
| `Models/BlocJoinWillingnessModel.cs` | `BlocJoinWillingnessModel.Evaluate/Score`；同文件 `BlocAdmissionWillingnessModel`、`BlocRetentionModel` | 保留资格硬门槛和理念评分；重构统一效用决策 |
| `Models/PoliticalBlocRules.cs` | 常量、`PoliticalBlocEligibilityModel`、`BlocPoliticalPowerModel` | 固定新常量，保留资格与实力校验 |
| `Coordinators/PoliticalBlocAiCoordinator.cs` | `Refresh/Counter/Vacancies/Opportunities/Decide/ReviewMembers/Candidates/Rank/Commit/Run` | 状态快照、完整前后场景、统一候选与留存流程 |
| `Domain/BlocDecisionResult.cs` | 非持久化证据 DTO，`Accepted` 当前为 `Reason == "AdmissionPassed"` | 新证据字段及稳定结果码 |
| `Services/PoliticalBlocService.cs` | `_blocs/_members/_cooldowns`、`BeginWeek/Review/TryCreateBloc/TryJoinBloc/TryRemoveMember/TryDissolveBloc` | 保留唯一写入者；为留存预览增加无写入接口 |
| `Behaviors/PoliticalBlocBehavior.cs` | `RegisterEvents/SyncData/Validate/OnWeeklyTick` | 保留生命周期及存档结构，必要时仅修正接线 |
| `Domain/PoliticalBlocRecord.cs` | 现有三个持久化类型 | 不改 schema |
| `Persistence/PoliticalBlocSaveDefiner.cs` | 注册三个类型、三个容器 | 不改 |
| `Diagnostics/PoliticalBlocDiagnostics.cs` | `Decision/Change/Retention/Summary/Skip/Cooldown/Failure` | 替换证据、增加可回放输入与精确生命周期日志 |
| `../ClanCooperation/Models/ClanPoliticalPowerSnapshot.cs` | 王国实力快照（路径实际在项目根 `ClanCooperation/` 下） | 只读复用 |
| 项目根 `HeroOffices/Models/OfficeRules.cs`、`HeroOffices/Behaviors/HeroOfficeBehavior.cs`、`HeroOffices/Config/` | 官职规则、任职查询 | 只读复用 |
| 项目根 `ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml` | 中文本地化 | 更新派系相关模板；以本地实际路径为准 |
| 仓库 `ModifiedPolitics/tests/Test-PoliticalBloc.ps1` | 生产 Debug DLL 反射、服务和静态断言 | 扩展为完整 V2 验收 |

当前多个 Model 类位于同一个 `.cs` 文件中，不要假设存在同名独立文件。可以在同一领域内拆出有明确职责的纯模型，不为了文件名或目录美观大范围移动源码。

### 1.2 日志的确定事实

原始日志共18,371行，615条 `[王国派系]` 日志，时间范围2026-12-15 23:04:40.056至23:54:24.744。

| 时间点 | 观察 |
|---|---|
| 第128周 | 九个王国合计15个既有派系 |
| 第129周 | 15条领袖退出且派系随之解散的实际事件；九国无活跃派系 |
| 第133周 | 冷却结束后四国各恢复一个两家族派系，其余五国仍为零 |
| 反制创建 | 211条 `path=CounterFounding` 日志，无成功创建 |
| 第133周普通创建 | 144条候选日志，其中141条 `scored=True`；按王国/申请者/领袖去重为122个有向组合 |

第133周详细记录位于原日志第16929～17311行。第128周留存记录从约2078行起；第129周解散及汇总集中在5260～5338行附近。上述行号以 `utf-8-sig` 解码后的 `splitlines()` 从1开始计算。不得将候选 `Accepted` 等同于实际创建事件。

### 1.3 根因 A：独立封地需求消失、联盟总收益错误

旧 `BlocBenefitModel.Fief`：

```text
Fief = 100 * g((own + support)/100) * demand/(demand + others)
g(x) = 2x - x²
IndependentFief = Fief(own, 0, demand, 0)
```

独立时 `demand/(demand+0)=1`，因此三块封地以上的家族独立收益被严重高估。对两个实力均25%、关系完美、需求相等的家族，独立各43.75，联合各37.5；合计从87.5变为75。这来自 `g(a+b)-g(a)-g(b)=-2ab`，不是修改阈值能修复的缺陷。旧测试第48～49行还固化了这些结果。

V2 必须删除该计算路径及对应错误断言。禁止保留旧公式作为兼容回退分支，因为该公式不是存档兼容契约。

### 1.4 根因 B：领袖接纳与留存不一致

旧 `BlocAdmissionWillingnessModel.Evaluate` 用边际集体收益、稳定性和多个成本估算进行接纳。`PoliticalBlocAiCoordinator.Decide` 在 `retaining=true` 时直接返回，不执行接纳模型。`BlocRetentionModel.Unprofitable` 又用 `counter < Benefit && max(fief,office) < max(soloFief,soloOffice)` 判断亏损。

因此接纳前后不使用同一效用；在条件不变时也可能得出相反结论。旧日志中西帝国科穆诺斯封地收益1.86、独立75.22、净值-73.36；领袖退出只是该错误收益模型的结果。

V2 用统一 `G`、`L` 和场景差值取代上述决策。留存不再使用加入门槛，也不以 `Max` 或 Counter 零基线掩盖负值。

### 1.5 根因 C：竞争成本不是实际损失

旧领袖模型的 `FiefCost` 按派系整体当前政治能力乘申请者需求份额计算，未计算领袖自身前后收益差。旧 `OfficeOverlap` 又对原本已包含所有王国家族的候选池额外施加竞争成本。

V2 删除独立加权的 `Marginal`、`AlignmentGain`、`Stability`、`FiefCost`、`OfficeCost`、`ConflictCost`、`RiskCost` 算法；风险硬门槛保留。关系与理念进入实际合作模型及资格判断，需求竞争直接进入收益分配。不得再叠加相同含义的惩罚。

### 1.6 根因 D：官职与共同制衡场景错误

旧 `Opportunities` 中非统治家族领袖的派系直接 `Score(false,...)`，导致家族原有官职机会被归零。V2 保留基础机会，仅对国王派系增加合作收益。

旧 `Refresh` 只统计派系，不统计独立家族；旧 `Counter` 按当前派系目标计算候选制衡，未完整考虑候选执行后的政治格局。V2 将所有有效独立家族作为政治单位参与排序，在假设场景上统一重算；玩家家族参与实力分母和独立政治单位比较，但不进入 AI 操作对象。

### 1.7 根因 E：流程与测试不足

旧 `Candidates` 先按普通创建领袖实力枚举，随后反制创建，再加入现有派系；`Run` 采用首个可提交候选，导致同一申请家族可能尚未比较其他机会。旧 `ReviewMembers` 从 `Members` 的领袖首位开始评估，导致普通成员本可退出并恢复收益时，整个派系已被先解散。

V2 必须统一可行候选集合、确定性排序与逐次重算；留存普通成员优先，只有实际变化后仍然亏损的领袖才依规则退出。测试必须覆盖完整生命周期，而不只是公式的孤立数值。

---

## 2. 固定参数、单位、数学约定

本节参数是施工基线。未经用户授权，不得因为某个测试世界的派系数看起来不理想而调整生产参数，不能为特定王国或家族写例外。

### 2.1 保留的参数

| 参数 | 值 | 说明 |
|---|---:|---|
| `MaxBlocCount` | 4 | 现有每王国派系数量上限，非成员人数/实力上限 |
| `Tier` | 4 | 普通创始领袖最小家族等级 |
| `Influence` | 1000 | 普通创始领袖影响力必须严格大于此值 |
| `LeaderFloor` | -60 | 保留当前关系拒绝边界 `<=` |
| `MemberFloor` | -80 | 保留当前关系拒绝边界 `<=` |
| `Enemy` | -40 | 共同敌意关系阈值 |
| `Majority` | 0.5 | 现有敌意对数比例门槛 |
| `DifferencePenalty` | 15 | 现有政治理念差异扣分 |
| `LeaderCompatibility` | 50 | 低于此值拒绝 |
| `MemberCompatibility` | 20 | 低于此值拒绝 |
| `Risk` | 1.5 | 现有领袖实力挑战风险倍率 |
| `Trusted` | 40 | 现有风险关系例外边界，低于此值触发拒绝 |
| `MinimumPairPower` | 10 | 反制共同创建的联合实力最小百分数；内部计算转换成0.10 |
| `MinimumPressure` | 0.25 | 反制共同创建的事前支配压力资格，不是普通创建或加入门槛 |
| `MinimumMembershipWeeks` | 4 | 按真实 CampaignTime 已服役周数 |
| `UnprofitableWeeksBeforeExit` | 2 | 连续已观测亏损周数 |
| `RejoinCooldownWeeks` | 4 | 自愿退出后的既有冷却 |
| 封地需求 | 1/0.6/0.3/0.1 | 0/1/2/≥3座城镇或城堡 |

普通创始领袖还必须拥有至少一块城镇/城堡，保持现有 AI 有效家族资格与独立、冷却检查。继续使用现有 `Score(raw,different)`：`clamp(100 - min(100,raw) - (different ? 15 : 0),0,100)`；不改变 Native raw 可能为负的处理。

### 2.2 V2 新参数

建议使用语义清楚的常量名，值必须一致：

| 新常量 | 值 | 用途 |
|---|---:|---|
| `JoinUtilityThreshold` | 4.0 | 创始伙伴及加入申请者的净收益门槛 |
| `FounderLeaderUtilityThreshold` | 0.25 | 创始领袖综合效用最小值 |
| `CooperationHalfSaturation` | 0.10 | 合作有效度半饱和参数 K |
| `MembershipCoordinationCost` | 0.50 | 每位派系成员的固定效用成本，不扣游戏资源 |
| `LeaderGroupWeight` | 0.20 | 领袖考虑其他成员净效用的权重 |
| `UtilityEpsilon` | 1e-9 | 纯计算除零、浮点误差处理；不得作为游戏收益阈值 |

删除旧 `Benefit=20` 的生产准入、留存与反制单项收益门槛，删除旧六项成本权重。若保留旧 `Diminishing` 名称仅用于测试参考，必须确认生产路径没有调用；优先清理无用代码，不能保留两套并行政策。

### 2.3 数值和校验规则

- `ClanPoliticalPowerSnapshot.Share` 现有返回百分数（如26.26代表26.26%）。进入纯计算模型时只转换一次：`s = sharePct / 100d`；场景计算中的 `s` 和 `S` 使用0～1。
- `D、c、H、Q、R、Pressure、Viability、OfficeFactor` 均在0～1；政治收益和效用单位为“评分点”，不是实际概率、票数或影响力。
- `B、Fbase、Fbonus、Obase、Obonus、Counter` 以评分点表达；综合 `G`、`L` 可以为负，也不强制限制在100以内。不能先截断负值或最后随意归一化。
- 非有限值、负实力、超过允许误差的实力总和、缺失必要关系/理念、错误官职快照，应返回 `Unavailable` 并记录具体字段。不得默认兼容、把未知状态伪装成零收益或据此退出。
- 对合法的微小浮点越界可使用 clamp（例如总实力1+1e-12），但不对真实错误进行静默截断。
- 若王国完整快照的实力总和不足100%是现有零分母处理的结果，以实际 `ClanPoliticalPowerSnapshot` 契约为准；不擅自重新分配或对派系成员单独归一化。记录实际分母覆盖并验证不能大于1。
- 所有比较使用未四舍五入的 `double`；阈值可使用 `x + UtilityEpsilon >= limit`，亏损使用 `x < -UtilityEpsilon`。日志显示值不得用于实际分支判断。
- 为避免平台浮点差异造成不稳定排序，遍历使用 `StringComparer.Ordinal`，数值排序使用原值并定义一致的近似同分规则（推荐先以1e-9量化排序键，再按稳定 ID；不要写非传递的 epsilon comparator）。

---

## 3. 统一快照与纯场景模型（Phase A）

### 3.1 设计目标

所有创建、加入、领袖接纳、留存必须基于**同一时刻、同一王国分母、同一套公式**计算。一个假设场景不能单独改变家族封地数量、实力、关系、官职空缺或候选人。

建议新增纯 DTO（名称可按本地组织调整，不持久化）：

```text
BlocKingdomSnapshot
  KingdomId, Week, RulingClanId, PlayerClanId
  ClanInputs[id]: SharePct, Share01, Holdings, Demand,
                  IsAiEligible, IsRegularFounder, CooldownRemaining
  PairInputs[(idA,idB)]: RelationAB, RelationBA,
                        NativeRawAB, NativeRawBA, DifferentAB, DifferentBA,
                        CompatibilityAB, CompatibilityBA, Cooperation
  OfficeInputs[type]: Limit, Occupied, EligibleByClan, EligibleTotal
  Partition: ActiveBlocViews, IndependentIds, OpaqueReservedIds

BlocRosterView
  Key, LeaderId, MemberIds (leader first; distinct)

BlocScenarioResult
  Valid/UnavailableReason
  PerClan[id]: FiefBase, FiefBonus, OfficeBase, OfficeTotal, OfficeBonus,
               CounterBonus, Cost, NetUtility G, IsLeader, LeaderUtility L,
               Cooperation Q, RelativeCooperation R, DemandWeight W
  PerBloc[key]: S, H, B, P, TotalDemandWeight,
                DominantId, Pressure, Viability, Opposition, CounterPool
  PoliticalUnits: key, kind, share, members
```

DTO 可以使用内部普通类和只读数组、只读字典，以符合 netstandard2.0。不得使用需要额外包或超出目标框架的 API。不将任何 DTO 写入 SaveSystem。不要使用全局静态可变缓存或长期保存 Native 对象引用。

### 3.2 唯一实力来源和有效家族

继续在 Coordinator 构造期间通过现有 `ClanPoliticalPowerSnapshot.CaptureCurrent` 和 `SettlementClaimValueModel.CalculateSettlementEconomicValue` 捕获王国实力。现有统一口径为封地经济价值60%、影响力30%、成年领主数量10%；只有城镇/城堡算封地。不得改变此类及权重。

保留 `PoliticalBlocEligibilityModel.Valid`、现有 AI Eligibility、Founder 条件、玩家排除及雇佣兵限制。

- 玩家家族参与整个王国的实力分母，且作为独立政治单位参与竞争实力排序；不得作为创始、加入、退出、接纳对象。
- 瓦兰迪亚测试存档玩家家族是戴·科万，国王是戴·梅罗克；生产代码只用 `Clan.PlayerClan`、`Kingdom.RulingClan`，不能硬编码显示名。
- 冷却中家族不能参与招募决策，但仍属于独立政治单位并参与压力统计。
- 被隔离的存档记录继续由 Service 保留占用；不得因为 `Targets` 未显示该派系就把其成员认作真正独立。对存在无法解析的有效家族保留 `OpaqueReservedIds`，普通收益不假设它们为候选；若不能得到可靠政治单位分区，制衡部分标记 unavailable，受影响的完整决策不提交、不累计亏损。不能把不可知的政治力量当成0。

### 3.3 两两关系和理念

复用现有 `FactionManager.GetRelationBetweenClans`、`HeroHelper.NPCPersonalityClashWithNPC`、`HeroHelper.NPCPoliticalDifferencesWithNPC` 及 `BlocJoinWillingnessModel.Score`，不修改本体 API。

先检查本地 `code` 下相关 Native 类型及当前实现，验证关系和理念接口是否对称。纯模型所用的合作系数定义为无向值：

```text
Support(r) = clamp((r + 100)/200, 0, 1)
Fit = Compatibility/100
DirectionalC(i,j) = Support(Relation(i,j)) * Fit(i,j)
c_ij = min(DirectionalC(i,j), DirectionalC(j,i))
c_ii = 0
```

确认 Native 两个方向恒等时，可以只读取一次再复用；否则必须分别读取。使用较低方向代表合作需要双方都愿意。**这是为明确原讨论未定义的对称规则而确定的施工约定。** 原日志仅提供单向关系和兼容度时，离线重放显式假设反向相同，不把该假设用于生产。

现有准入硬门槛仍使用申请者对目标领袖和每个成员的有向观察。对共同创建还须检查拟任领袖对另一位创始者的最低合作资格，确保双方同意。对已有成员留存不重新套用加入硬门槛；关系恶化通过实际合作收益下降导致退出，不自动踢人。

### 3.4 官职快照

复用当前 `Vacancies()` 的配置校验、`OfficeRules.GetOfficeLimit`、`HeroOfficeBehavior.GetAssignments/GetAssignment`、`OfficeRules.IsEligible` 及排除 `OfficeType.Marshal` 的逻辑。

每种普通官职按王国全部实际合资格且未任职英雄统计分母；确保原有资格、开关、职位空缺、英雄去重及已任职过滤语义不变。按家族聚合候选数，仅纯计算使用计数，不保存 Hero 对象。

没有启用官职、没有空缺、没有合资格候选时，真实官职收益为0。配置对象缺失、官职 Behavior 不可用或必要数据异常时，不得把两场景的官职差值静默设为0；按当前 strict unavailable 语义返回并保留成员状态。

### 3.5 场景构造

纯场景评价器至少支持：

```text
Evaluate(snapshot, partition)
Before = 当前真实分区
AfterFound = 将两个独立家族移入一个假设新派系
AfterJoin = 将独立申请者移入目标派系
AfterExit = 移除指定普通成员；剩余不足两家则解散
AfterLeaderExit = 解散该派系，全部成员恢复独立
```

每个假设分区中，每个已知有效家族最多属于一个派系，其他家族独立。`AfterFound/AfterJoin/AfterExit` 仅构造内存视图，绝不调用 Service 的真实写入方法。新派系临时 key 不能消耗 `NextBlocSequence`。创建时领袖与伙伴都进入同一场景，不能将领袖当成已存在的单成员派系。

所有场景使用相同的 `ClanInputs/PairInputs/OfficeInputs`，只改变政治组织分区。每次真实变动后重新构造当前分区、更新各派系效用及最强政治力量；不得继续使用过期 `Before`。

实际编排可缓存本轮共用纯结果，避免为每个候选重复所有 Native 查询，但不能以缓存代替 Service 提交时重新验证。

---

## 4. 派系整体政治收益（Phase B）

### 4.1 实力与有效合作程度

对某派系成员集合 M：

```text
S = sum(s_i for i in M)
H = 2 * sum(s_i * s_j * c_ij for each unordered pair i<j) / (S*S)
```

若 `S <= UtilityEpsilon`、实际有正实力贡献的家族不足两家或合作分子为零，`H=0`。使用无序家族对，每对只算一次，不按领袖和成员关系简单取平均。

合作收益：

```text
B = 100 * S * (1-S) * H / (H + CooperationHalfSaturation)
P = 100*S + B
```

`B` 为派系额外合作收益池，`P` 为派系有效整体政治能力，仅用于模型与诊断，不直接修改王国原生政治实力。

### 4.2 数学不变量

- `0 <= H <= 1`，实际有限成员通常低于1。
- `0 <= B <= 100*S*(1-S) <= 25`。
- `100*S <= P <= 100*(2*S-S²) <= 100`。
- 单家族、全零实力、完全无合作关系、S=1 时 B=0。
- 在成员构成/合作程度 H 固定时，`P` 对 S 单调不减且边际收益递减。实际增减成员会改变 H，因此不保证每次扩张的有效政治能力一定增加；低质量合作可能削弱整体组织。
- 极小实力的新成员对 H 的额外贡献趋近0，不能仅增加人数就获得大额合作总收益。
- 不将 B 随 S 的先升后降误写成 P 随 S 下降。
- 不使用旧 `Diminishing` 独立评分或人为最小合作收益保底。

### 4.3 个人实际合作程度

为修复“与所有成员不合却分享其他成员收益”的问题，先计算：

```text
Q_i = sum(s_j*c_ij for j != i) / (S - s_i)
```

如果 `s_i <= UtilityEpsilon`、`S-s_i <= UtilityEpsilon`，令 `Q_i=0`；否则按实际关系求值，范围0～1。

```text
Qmax = max(Q_i)
R_i = Q_i / Qmax        if Qmax > UtilityEpsilon
R_i = 0                 otherwise
```

`R_i` 为个人相对合作权重。特别注意：不把 `Q_i` 再乘本家族实力，否则会对弱势家族重复降低其分享封地的能力。已经有两道约束：H 按实际实力贡献计算；完全零实力或零合作的家族不能获得合作份额。对于极弱但非零实力的家族，仍允许其在真正参与现有联盟合作时分享一部分收益，是否接纳由统一效用决定。

所有家族两两关系恶化到完全不合作时，H=0、B=0；某个成员与其他人全部不合时 Q=R=0，即使派系剩余成员的 B 仍为正，该成员也不能分享其他成员产生的封地和官职合作收益。

---

## 5. 封地机会（Phase C）

### 5.1 基础机会

继续用现有 `Holdings` 统计家族拥有的不同城镇和城堡；村庄、其他家族的封地、重复条目不计。

```text
D_i = 1.0  if Holdings <= 0
      0.6  if Holdings == 1
      0.3  if Holdings == 2
      0.1  otherwise
Fbase_i = 100 * s_i * D_i
```

基础机会无论独立还是加入派系均相同。不得使用 g(s)、不把 D 除以 D 自身。实力30%的家族，需求1/0.6/0.3/0.1分别产生30/18/9/3分，而非旧公式全部51分。

### 5.2 个人合作份额

```text
W_i = D_i * R_i
Wtotal = sum(W_i for i in M)
Fbonus_i = B * W_i / max(1, Wtotal)
Ftotal_i = Fbase_i + Fbonus_i
```

独立家族 `Fbonus=0`。不得将派系成员自己的基础实力纳入共享池，不得再次乘以旧 SupportScale、成员数量或封地成本。

`max(1,Wtotal)` 的含义：当派系总体未满足封地需求很低时，不强行分配全部合作能力；当需求大于1时，成员按实际需求权重竞争。

验证 `sum(Fbonus_i) <= B`；Wtotal=0 时所有 Fbonus=0；Q=0 成员的 Fbonus=0。固定 B 和其他成员权重时，提高某个其他成员权重不得增加本人的额外封地收益。

### 5.3 示例：两个关系完美的家族

两家实力均25%，需求均0.6，c=1：

```text
S=0.5
H=0.5
B=25*0.5/(0.5+0.1)=20.8333333333
P=70.8333333333
Q_A=Q_B=1, R_A=R_B=1
W_A=W_B=0.6, Wtotal=1.2
Fbase=15 (each)
Fbonus=10.4166666667 (each)
G=9.9166666667 (each, fief-only and cost=0.5)
Leader L=11.9
```

旧模型两家联合后总封地机会低于独立；新模型保留两家基础机会并产生正合作收益。上述例子应直接进入生产 DLL 自动化测试。

---

## 6. 官职机会（Phase D）

### 6.1 每一种普通官职的基础机会

对官职类型 t：

```text
VacancyRatio_t = clamp((Limit_t - Occupied_t)/Limit_t, 0, 1)
CandidateShare_i,t = Eligible_i,t / EligibleTotal_t
OfficeFactor_i,t = CandidateShare_i,t * VacancyRatio_t * Support(Relation(i,Ruler))
Obase_i,t = 100 * s_i * OfficeFactor_i,t
```

Limit<=0、无空缺或无合资格候选时相应类型为0；对国王家族自身与国王关系使用100，沿用当前 Coordinator 处理。分母必须为王国全部符合条件未任职英雄，不只计算派系内部。

### 6.2 合作额外机会

```text
Obonus_i,t = B * OfficeFactor_i,t * R_i
             if bloc.LeaderId == RulingClanId
           = 0 otherwise
Ototal_i,t = Obase_i,t + Obonus_i,t
```

独立家族和非国王派系都有基础官职机会；只有国王领导的派系能获得额外合作官职机会。不得将 Marshal 加入计算，不得改变实际任命权。

多个官职类型的聚合保持当前“取最佳机会”的设计，但必须先逐类型算总值，再取最大值：

```text
OfficeBase_i = max_t(Obase_i,t), default 0
OfficeTotal_i = max_t(Ototal_i,t), default 0
OfficeBonus_i = OfficeTotal_i - OfficeBase_i
```

不能分别取 `max(Obase)` 与 `max(Obonus)` 后相加，因为最佳类型可能不同。禁止将所有官职评分累加。OfficeBonus 应非负；非国王派系严格等于0。

`B` 是合作政治能力指标，同一 B 可分别影响封地和官职机会，并不是实际共用金钱池；两类机会均有自身上限。无需把同一个 B 先扣封地再扣官职。禁止为王国候选池再次计算 `OfficeOverlap`、旧 OfficeWeight 成本或按派系人数额外除一次。

### 6.3 数值测试

家族实力0.2，B=10，R=0.5，某官职上限4、已任2、合资格候选2/10，与国王关系60：

```text
OfficeFactor = (2/10) * (2/4) * 0.8 = 0.08
OfficeBase = 1.6
Royal OfficeBonus = 0.4
Royal OfficeTotal = 2.0
NonRoyal OfficeTotal = 1.6
```

测试无空缺、无候选、禁用类型、Marshal 排除、两种类型最大值不同、国王转换、R=0、配置 unavailable。必须复用真实生产模型中的计算函数，而不是在测试内复制一套 C# 实现。

---

## 7. 共同制衡收益（Phase E）

### 7.1 政治单位统计

在每个假设分区中构建政治单位：

- 每个有效派系为一个单位，实力为所有成员 s 之和。
- 每个不属于派系的有效家族为独立单位，实力为自身 s；玩家、冷却中家族均参与。
- 不把同一派系领袖再次作为独立家族计入排序。
- 被隔离但未能可靠解释的成员，遵守第3节的 unavailable 规则，不伪造独立单位。

按原始实力排序，不使用 P（避免额外合作收益反过来决定自己的制衡奖励）。若最强单位不是派系，或其与次强单位平手，当前没有符合本机制定义的支配派系，制衡收益为0。独立强者参与压力比较，但本轮不新增“针对独立家族的反制机制”。

若最强单位为派系 D：

```text
S1 = raw share of D
S2 = max(raw share of all other units), default 0
Pressure = sqrt(S1 * max(0,S1-S2))
```

例如派系30%、独立家族40%、另两家20%和10%，Pressure=0。派系50%、次强政治单位20%时 Pressure=sqrt(0.5*0.3)=0.3872983346。

对每个候选的 After 场景都重新计算最强单位及压力，不能一直使用 Before 的 `_dominant`、`_first`、`_second`。否则创建后立即可能因自己成为最强派系而失去刚才的制衡收益，重现创建和留存矛盾。

### 7.2 同一个真实政治对手

复用现有 `Hostility` 的敌意定义（对每个家族 i 指向支配派系 D）：

```text
leaderRelation = Relation(i, D.Leader)
enemyFraction = count(Relation(i,j) <= -40 for j in D) / |D|
if leaderRelation > -40 and enemyFraction < 0.5:
    hostility_i = 0
else:
    hostility_i = max(enemyFraction, clamp((-40-leaderRelation)/60,0,1))
```

需要至少两个有正实力、正合作程度、敌意 `hostility_i > 0` 的成员，才能形成对同一支配派系的共同反对。定义参与者集合 E；不属于 E 的成员制衡收益为0。对手就是本派系时，CounterPool=0，不能把加入最强派系算作制衡。

**明确共同反对程度的聚合（补充原讨论没有写死的公式）：**

```text
Opposition = sum(s_i * hostility_i for i in E) / S_coalition
```

分母是本联盟全部成员实力，非反对者不会贡献共同敌意，也不会分享收益；其加入会自然降低共同反对程度。不要对任意多个敌对对象累计收益。若 E 不足两人或分母为0，收益为0。

### 7.3 制衡可行性

```text
r = S_coalition / S_dominant
Viability = 4*r*(1-r)  when 0 < r < 1
          = 0         otherwise
CounterPool = 100 * Opposition * Pressure * Viability
```

在实力比0.5时达到最高制衡动机，在接近平手时下降，达到或超过对手时消失。这里衡量额外联合动机，不代表实际战斗胜率；普通封地和官职合作收益仍然存在。不能因为联盟太强而扣其基础政治能力。

### 7.4 制衡收益分配

```text
CounterWeight_i = s_i * hostility_i  if i in E else 0
Counter_i = CounterPool * CounterWeight_i / sum(CounterWeight)
```

若总权重为0，则所有收益为0。一个成员不能只因为派系其他人敌视支配者就分享制衡收益。`sum(Counter_i)=CounterPool`（容许浮点误差）。制衡收益只分配一次，不再给领袖叠加旧 `AlignmentGain`。

### 7.5 普通创建与反制共同创建的区别

普通创建无共同敌人要求；符合普通 Founder 的家族可正常寻找伙伴。

反制共同创建作为现有普通 Founder 条件的例外路径，保留：

1. 两家不同、独立、有效 AI 家族，均非冷却。
2. 拟任领袖不满足普通 Founder 条件（若满足，应使用普通路径，避免重复候选）；不新增另一套等级/影响力门槛。
3. Before 存在支配派系，Before.Pressure >= 0.25。
4. 两家联合实力 >= 10%。
5. 两家对 Before 支配派系都具有真实敌意，且存在实际相互合作。
6. After 场景仍存在同一个支配派系且两家在该场景获得正制衡份额；否则不能以反制名义绕过普通 Founder 资格。
7. 必须通过第8节的统一双方收益及硬门槛。不再要求单项 Counter>=20，不新增纯友好关系绕过 Founder 的新路径。
8. 派系数量仍受现有 `HasRoom` 限制，不能强制产生竞争派系。

补充说明：将 `MinimumPressure=.25` 保留为反制创建路径资格，并非把它设成一般政治收益的截断阈值。普通加入/留存场景只按连续函数计算实际制衡收益。若真实数据重放发现该路径仍然稀少，应报告敌意、压力、实力及效用各环节分布，不得自行降低敌意门槛或增加强制创建规则。

---
## 8. 统一家族政治效用与决策（Phase F）

### 8.1 家族个人效用

独立基线：

```text
IndependentUtility = Fbase + OfficeBase
```

派系状态：

```text
MemberUtility = Fbase + Fbonus + OfficeBase + OfficeBonus + Counter - Cost
Cost = 0.50  if member of a valid bloc
       0     if independent
G_i = MemberUtility - IndependentUtility
    = Fbonus_i + OfficeBonus_i + Counter_i - Cost
```

独立家族的 G 严格为0。不需要把独立基线再次扣除或把基础收益计入集团效用。G 为加入派系相对于独立的净效用，保留正负号。

这里的 Cost 只是评分点，不修改 Influence、Gold、Relation 或游戏资源。所有成员（包括领袖）都承担一次同样的成本；不能再乘成员人数、规模或政治实力，也不另设 leader bonus 常量。

### 8.2 领袖效用

```text
L = G_leader + LeaderGroupWeight * sum(G_i for i != leader)
LeaderGroupWeight = 0.20
```

领袖关注自身利益和组织中其他成员的利益。成员净效用可为负，必须按真实值求和；不截断负贡献，不使用平均值替代求和，也不把其他成员基础政治能力计入组织利益。

- 独立家族拟任领袖的 L_before=0。
- 既有派系领袖 L_before 由当前完整 roster 计算。
- 拟接纳后 L_after 由加入后完整 roster 计算。
- 领袖退出导致解散，L_after=0，其他成员 G_after=0（不考虑同周后续可能的招募）。

只有创建、接纳、留存均复用这一 L，才能避免旧模型中领袖接纳为正、留存为负的逻辑矛盾。

### 8.3 资格硬门槛（在收益判断前执行）

复用现有 `BlocJoinWillingnessModel.Evaluate` 的硬门槛部分，拆分为纯资格/关系/理念校验与效用计算，避免重复调用或把门槛散落在 Coordinator。

1. 检查有效家族、是否玩家、雇佣兵、已加入、冷却、不同家族、王国一致性及必要数据可用性。
2. 创建时检查普通 Founder 或第7.5节反制创建路径、`HasRoom`；加入现有派系不检查普通 Founder 资格。
3. 申请者对目标领袖关系 `<= -60` 拒绝，对其他成员 `<= -80` 拒绝。
4. 申请者对领袖理念兼容度 `< 50` 拒绝，对普通成员 `<20` 拒绝；共同创建时两人都需通过领袖级合作硬门槛。既有成员不因违反新加入门槛而直接退出。
5. 领导权风险维持现有硬判断：申请者实力/领袖实力 `>= 1.5` 且申请者与领袖关系 `<40` 拒绝。分母<=epsilon 时须显式处理（正实力挑战零实力为高风险；双方零实力不能产生可行创建）。不要再加旧 `RiskCost`。
6. 纯收益模型使用完整 before/after，不让无效候选越过硬门槛进入写入。

申请者、创始领袖、当前成员和既有领袖的身份必须明确，不能将 `roster[0]` 当作留存领袖的替代品。现有 `Decide` 通过排除被评估者后把第一名普通成员当成关系检查领袖的做法应删除。评价领袖时仍使用真正 `LeaderClanId`。

### 8.4 创建派系的统一条件

Before：两个独立家族；After：它们成为两成员派系。

```text
applicantGain = G_applicant_after - G_applicant_before = G_applicant_after
leaderPersonalAfter = G_leader_after
leaderUtilityAfter = L_after

accept if all eligibility gates pass
       and applicantGain >= 4.0
       and leaderPersonalAfter >= 0
       and leaderUtilityAfter >= 0.25
```

普通路径和反制路径均使用上述效用判断，只在创始资格上不同。通过创建条件意味着在同一输入、同一分区下，创始伙伴、领袖个人和领袖综合效用均不亏损，留存不会立即反向判定。不能以申请者 `FiefBonus` 很高为由忽略领袖亏损，也不能给领袖虚假的“创立组织奖励”。

### 8.5 加入现有派系的统一条件

Before：申请者独立，目标派系有真实成员；After：在该派系末尾加入申请者并完整重算。

```text
applicantGain = G_applicant_after - G_applicant_before
leaderDelta = L_after - L_before
minIncumbentAfter = min(G_i_after for all existing members)

accept if all eligibility gates pass
       and applicantGain >= 4.0
       and G_leader_after >= 0
       and L_after >= 0
       and leaderDelta >= 0
       and minIncumbentAfter >= 0
```

其中 `L_after>=0` 是统一领袖留存条件的一部分；即使原组织已在亏损，也不允许执行仍使领袖下一周必然亏损的招募。由于要求所有现有成员 G_after>=0、申请者 G>=4，理论上 L_after>=0 已自然满足，保留显式断言便于诊断。

允许已有成员的正收益降低，只要仍非负；不要要求每个现有成员都获得比接纳前更高的收益，否则正常扩张会被锁死。禁止通过新成员加入使原组织任一成员进入亏损状态。对原本已亏损的成员，新招募若不能恢复其效用为非负，应拒绝。

`leaderDelta` 计算的是实际效用变化，而非旧边际收益与成本估算。对于申请者 G>=4、领袖个人收益下降但综合效用增加且全部成员仍非负的候选，允许接纳。此设计解决“只保护领袖个人份额导致无法扩张”的问题。

### 8.6 留存与自愿退出

普通成员：

```text
loss = G_current < -UtilityEpsilon
```

领袖：

```text
loss = G_leader_current < -UtilityEpsilon
       OR L_current < -UtilityEpsilon
```

不使用 `JoinUtilityThreshold` 判断留存，不用 `Max(FiefNet,OfficeNet,Counter)`。已经加入的成员不需要每周达到4分；低于4但非负仍有继续合作的收益。这样形成加入阈值4与退出阈值0的滞回，避免加入后因为小幅波动立即退出。

同一状态下：

- 创建成功 -> 领袖与伙伴均不亏损；
- 接纳成功 -> 申请者及所有原成员不亏损、领袖综合效用非负；
- 下一周输入和分区不变 -> 同一模型不得判上述成员亏损。

成员的收益可能因之后其他派系创建、独立家族实力变化等真实政治格局变化而降低，特别是制衡目标变化。那属于正常重新评估，不属于上述不变量被破坏。日志和测试要区分“相同场景产生矛盾”与“外部状态发生变化”。

### 8.7 不新增成员转换机制

保留现有 `MinimumMembershipWeeks=4`、连续亏损2周、冷却4周。不得因为另一个派系的评分更高直接将成员转入另一个派系。成员只能在实际亏损且满足退出条件后退出，冷却结束再参与独立创建/加入竞争。直接转派、额外忠诚锁定、随机离开不属于本任务。

### 8.8 决策 DTO 和原因码

建议将 `BlocDecisionResult` 调整为包含明确的 `Scored`、`Accepted`、`Stage`、`Reason`、`Path`、前后场景及最小现有成员净值。`Accepted` 可沿用 `Reason=="AdmissionPassed"`，但拒绝、unavailable、留存状态不得被解释成候选接纳。新增/复用以下 reason code（命名可按现有约定但语义需一致）：

| Reason | 语义 |
|---|---|
| `AdmissionPassed` | 所有资格和双方收益条件通过 |
| `NoExpectedBenefit` | 申请者净收益低于4 |
| `FounderLeaderPersonalLoss` | 创始领袖个人净效用为负 |
| `FounderLeaderUtilityInsufficient` | 创始领袖综合效用低于0.25 |
| `LeaderPersonalLoss` | 接纳后领袖个人净效用为负 |
| `LeaderUtilityDecreased` | 接纳后领袖综合效用降低 |
| `IncumbentUtilityLoss` | 至少一位已有成员接纳后 G<0 |
| `LeadershipRiskTooHigh` | 领导权风险硬门槛失败 |
| `CounterFoundingInsufficient` | 反制创建路径资格失败；需记录具体 subreason |
| `PoliticalPowerSnapshotUnavailable` | 政治实力数据异常 |
| `PairDataUnavailable` / `TraitUnavailable` | 必要关系或理念无法取得 |
| `OfficeUnavailable` | 官职快照缺失/异常 |
| `PoliticalPartitionUnavailable` | 隔离状态无法可靠构建政治分区 |
| `RetentionStable` / `RetentionLoss` | 留存评估已完成 |
| `VoluntaryExit` | Service 确认退出已生效 |
| `RejoinCooldown` | 冷却仍有效 |

旧通用 `AdmissionRejected` 如需保留外部测试接口，必须提供具体子原因；不得只打印一个总分。保留其他现有资格 reason code 及本地化。不要将 `Unavailable` 伪装成拒绝或0分。

---

## 9. 每周留存、退出与解散（Phase G）

### 9.1 保留真实状态所有权

`PoliticalBlocService` 继续为 `_blocs`、`_members`、`_cooldowns` 唯一写入者。`PoliticalBlocBehavior` 继续拥有存档列表和 Campaign 生命周期。Coordinator 不得直接修改保存字段、绕过 Service 移除成员或自行写入冷却。

当前 `Members(b)` 领袖首位排序用于组织识别和准入门槛。不要为了留存处理顺序改变此接口契约；应在 `ReviewMembers` 内明确拆分普通成员和领袖。

### 9.2 当前 Review 的限制

现有 `PoliticalBlocService.Review(b,id,ageWeeks,loss,out streak)`：

- 同一周已评估记录拒绝重复写入。
- 只累积上一周连续观察的亏损；隔周或 unavailable 不应冒充连续亏损。
- streak 最大2；最低任期4周。
- 满足退出条件时调用 `TryRemoveMember`，随后记录自愿退出冷却。

如果简单调整遍历顺序，一名成员先被写入亏损状态，另一名成员后来退出并改善组织收益时，第一名成员本周不能再清除 streak。必须避免在确定最终 roster 前提前写入仍存留成员的 streak。

### 9.3 增加只读留存预览

建议在 Service 内新增只读 `PreviewReview`，或者抽出共享的纯 `ReviewDecision` 函数，再由 Preview 和现有 Review 复用。输入真实成员记录、当前周、ageWeeks、loss；输出：

```text
ReviewPreview:
  CanReview, Reason
  PreviousConsecutiveLosses
  NextConsecutiveLosses
  TenureWeeks
  ShouldExit
```

预览不能修改任何 record、reserved index、sequence、cooldown 或 LastReviewedWeek。Preview 与 Review 必须共享周判断及 `ShouldExit`，不在 Coordinator 重新实现另一套连续周算法。

保持现有连续周、任期和冷却语义。对 `d.Scored=false` 不调用 Review，不增加、不清除该周亏损 streak；下一次观察是否连续按保存的 LastReviewedWeek 判断。不要在缺失数据时退出。

### 9.4 普通成员优先的留存算法

对本周开始时已有的派系，按稳定 BlocId 排序。每个派系使用如下流程：

```text
while bloc remains active:
    read current roster and scenario result
    if unavailable: log and stop reviewing affected bloc
    preview review for all ordinary members (not leader)
    select ordinary member with ShouldExit == true,
        by lowest G then ordinal ClanId
    if such member exists:
        call Service.Review once for that member
        if actual exit succeeded:
            emit exit/dissolution log
            refresh entire kingdom partition and scenario
            if dissolved: stop reviewing this bloc
            else: continue loop
        else:
            report service rejection/mismatch, stop this bloc's review
    else:
        preview leader using latest roster and L/G
        if leader ShouldExit:
            call Service.Review once for leader
            emit actual exit/dissolution only on success
            refresh entire kingdom partition; stop this bloc
        else:
            apply Review once for each surviving ordinary member and leader
            with the final roster's loss/stable result
            (no expected exit in this branch)
            log retention for final observations
            stop this bloc
```

说明：只有实际退出候选先写入；所有仍留存的记录在该派系最终 roster 确定后才更新一次本周状态。每次退出后重新计算剩余成员效用，允许收益恢复者清零连续亏损计数。若预览与真实 Review 不一致，不能循环重试直到成功或宣称退出；记录错误并安全结束当前派系的处理。

跨派系外部影响可能在本周后续操作改变制衡目标；已完成本周 Review 的其他派系不再次写入 streak，下一周根据新状态评估。这是现有每周一次语义，不是重复补算机制。

### 9.5 解散和冷却语义保持不变

继续使用当前 `TryRemoveMember`：

```text
if id == leader OR roster.Length <= 2:
    TryDissolveBloc
else:
    remove the specified membership
```

不增加继任。普通成员退出使原两成员派系只剩一人时，照旧解散；领袖退出时无条件解散。不人工维护无伙伴的空壳派系。

自愿退出的发起家族由 Service 写入 `UntilWeek = currentWeek + 4`。在 week+1、+2、+3 不可参与；到 week+4 恢复资格。其他因解散被动释放的家族仍按现有 Service 语义处理，不额外给所有成员施加自愿退出冷却。客观失效清理同样不新增冷却。

不得在 V2 升级时自动抹掉旧存档 cooldown、LastReviewedWeek、UnprofitableWeeks。由于保留旧 schema，紧邻升级周的旧亏损 streak 可能作为连续观察的前一周；但当前周必须再次用 V2 模型判定亏损才可能退出，稳定则清零。若用户需要按模型版本重置 streak，必须另行明确迁移授权，不在本次擅自增加版本字段或重置整个派系。

### 9.6 复杂度和终止性

一个派系每次成功退出减少成员或解散，因此留存循环至多实际成员数次。周内只评估开始时已有派系的留存，不评估同周新创建者。对异常失败停止该派系当前流程，不引入后台重试、补偿写入或冻结整个 Campaign。其他王国继续沿用 Behavior 的既有异常边界。

---

## 10. 每周候选、全局选择与提交（Phase H）

### 10.1 当前流程调整

保留 `PoliticalBlocBehavior.OnWeeklyTick` 的既有生命周期：先 `Validate` 客观清理、为王国准备快照、消耗 `_lastProcessedWeek`、`BeginWeek` 清理过期冷却，然后运行每王国 Coordinator。保持 `_running` 防重入、每周只处理一次、读档不补跑错过的周。

王国 Coordinator 流程：

1. 获取本周当前分区；构建有效数据快照。
2. 按第9节执行留存和可能退出。
3. 读取剩余独立且非冷却的 AI 家族。
4. 同时生成普通创建、反制共同创建、加入现有派系三类候选。
5. 对每个候选在统一 Before/After 场景上计算并过滤硬门槛及效用条件。
6. 对可行候选进行确定性选择；不得固定普通创建优先于加入，不得让第一个枚举的强势领袖直接消费所有伙伴。
7. 提交前重新验证；成功后刷新分区与当前政治格局，再生成下一轮候选。
8. 无可行候选、达到独立家族数量的有限操作上界或出现不可恢复的数据异常时结束。
9. 打印真实汇总。

### 10.2 候选集生成

每次决策轮的 `Free` 必须基于 Service 当前 `Independent`、`Remaining`、AI `Eligible`，不能仅依靠 `_clans` 或 `Targets` 推测空闲。

普通创建：枚举符合普通 Founder 的领袖与其他 Free 伙伴。反制创建：枚举符合第7.5节例外路径的有向创始组合。若普通资格满足，只生成普通路径。加入：枚举 Free 家族与所有当前有效派系。每个候选唯一键为 `(path, applicantId, leaderId, existingBlocIdOrTempKey)`。

有向组合不是重复：A 领袖/B 伙伴和 B 领袖/A 伙伴的领袖效用和官职权利可能不同，须分别评估。在同一路径、同一轮下禁止重复候选。派系成员名单、候选快照和排序统一使用稳定 ID，显示名只用于日志。

### 10.3 明确候选比较策略

前几轮设计确定的是“申请家族同时比较加入现有派系、创建新派系和保持独立”，尚未明确多个家族的首选发生冲突时如何决定。为避免 Codex 任意恢复旧 first-fit，此处给出确定性施工约定：

- 对每个 Free 家族，收集其所有**已通过双边条件**的角色选项；作为伙伴/申请者使用 `applicantGain=G_after`，作为新创始领袖使用 `founderGain=L_after`。独立选项为0。
- 对每个 Free 家族按对应收益降序、双方关系、理念兼容度、稳定候选键排序。只在该角色实际可行时纳入排序，不能用领袖已经拒绝的高分候选阻塞其他可行方案。
- 既有派系领袖的参与收益是 `leaderDelta`，它不是 Free 家族，不参与其独立选项排名；已通过接纳门槛即可参与方案竞争。
- 先优先选择所有被消耗 Free 家族均列该候选为第一选择的方案。创建消耗两个 Free 家族，加入消耗一个；不存在共同首选时，选使被消耗家族最差名次最小的方案，以避免相互偏好循环造成死锁。
- 进一步同分比较：申请者净收益降序、领袖增量（创建使用 L_after）降序、关系降序、理念兼容度降序、候选稳定键升序。不得按原始派系实力、原始领袖实力作为额外偏好。
- 选中后才提交，其他候选不得占位或修改任何状态；成功后所有选择重新计算。若最优候选提交前已不再有效，丢弃该轮旧候选，按新快照重新评估；对完全相同的状态与候选失败，禁止无限重试。

此规则不承诺在所有偏好冲突下每个家族同时获得全局最高效用（这在互斥创建方案中一般不可满足），而是优先满足共同首选，并采用明确可重复的冲突解决策略。不得暗中改变为按领袖实力先创建。若出现候选选择重构前后数量差异，应由测试解释，而不是为特定家族定制排名。

### 10.4 提交前重新计算

保留 `TryCreateBloc` / `TryJoinBloc` 的业务写入入口及其 `approve` 回调。在回调内部必须：

- 重新验证 Native 家族有效性、独立性、冷却和 Founder/反制路径。
- 重新获取当前关系、理念及真实官职空缺；使用与本周一致的统一实力快照（不得只给个别家族重新计算分母）。如果捕获的王国实力快照已因结构变化失效，终止当前王国本轮决策或安全重建整个统一快照，绝不能混用分母。
- 重新读取 Service 当前 roster 和所有必要政治单位，构造完整 Before、After，重新执行双边条件。
- 提交依据只能是本次 fresh decision，不得直接复用旧 DTO 的 Accepted。
- 实际写入开始后至成员/派系记录全部完成前不得穿插 Native 查询、日志、事件或回调；维持现有 Service 原子发布语义。
- 成功后打印与 fresh decision 一致的证据；失败时不得记录创建/加入成功、不得消耗序列或留下半成品记录。

每轮成功至少消耗一个 Free 家族。以留存后 Free 数作为成功操作上界；同一不变状态下的失败候选只尝试一次，必要时用状态版本+候选键去重。失败且状态发生变化时允许重新构建，但应设有限尝试边界；优先保持正确性，不得盲重试。

### 10.5 缓存和性能

纯场景计算每个派系最多 O(n²) 家族对，n 为王国有效家族数量。每次成功操作后重评估候选是正确性要求。允许：

- 周内不可变输入快照及 PairInputs 缓存；按实际需要懒加载并最终验证完整性。
- 当前 Before 结果缓存、未受成员变化影响的合作收益子结果缓存。
- 每轮分区版本及稳定候选键缓存。
- 对同一关系及官职快照不做 per-candidate Native 重复查询。

禁止：跨 Campaign 复用 Clan/Hero 引用；跨真实写入继续使用旧分区排名；以性能优化为由取消双边重算；把日志格式化变成收益计算；按每帧或每日新增 Tick。测试需记录典型9～15家族王国与合成30家族压力场景的候选数量及耗时，不设未经测量的硬性能承诺。

---

## 11. 持久化、兼容性及业务边界（Phase I）

### 11.1 现有 schema（实码核查）

`PoliticalBlocSaveDefiner` 使用 `base(2026121301)`；三个类型及容器必须保持完全不变：

| 类 ID | 类型 | 字段 ID -> 名称 / 类型 |
|---:|---|---|
| 1 | `PoliticalBlocRecord` | 1 `BlocId:string`; 2 `KingdomId:string`; 3 `LeaderClanId:string`; 4 `CreatedAt:CampaignTime` |
| 2 | `PoliticalBlocMembershipRecord` | 1 `BlocId:string`; 2 `ClanId:string`; 3 `JoinedAt:CampaignTime`; 4 `UnprofitableWeeks:int`; 5 `LastReviewedWeek:int` |
| 3 | `PoliticalBlocCooldownRecord` | 1 `ClanId:string`; 2 `UntilWeek:int` |

容器：`List<PoliticalBlocRecord>`、`List<PoliticalBlocMembershipRecord>`、`List<PoliticalBlocCooldownRecord>`。命名空间、类型名、字段名、字段 ID 和字段类型均不可变更。

当前 `PoliticalBlocBehavior.SyncData` keys：

```text
ModifiedPolitics.PoliticalBloc.Blocs.v1
ModifiedPolitics.PoliticalBloc.Memberships.v1
ModifiedPolitics.PoliticalBloc.NextBlocSequence.v1
ModifiedPolitics.PoliticalBloc.LastProcessedWeek.v1
ModifiedPolitics.PoliticalBloc.Cooldowns.v1
```

保留 loading 初始化、缺失 key 的默认值和 next sequence 的约束。不得把 V2 收益参数、临时场景、缓存、每周候选、关系矩阵加入存档。预览留存不新增字段。

### 11.2 旧存档行为

- 不重置旧派系名单，不因新参数启用批量解散。
- 从下一次合法 WeeklyTick 开始用 V2 评估。
- 旧成员保留实际加入时间，旧 cooldown 正常计时。
- 已解散的派系不因 V2 自动恢复，独立家族按正常候选逻辑重新创建。
- 保留旧 `Validate()` 对客观失效和结构冲突的隔离处理，不因收益模型改动去修复无关冲突记录。
- 保留 player 排除、同王国、家族灭亡、雇佣兵、领袖 Native 继任尚未完成等现有保护。
- 同周读档后不得再次累计亏损、重新创建、重新加入或重复发送成功日志。

### 11.3 不能越界修改的真实游戏状态

本次只读 Native 的封地、影响力、家族成员、关系和官职候选信息，真实业务写入限于既有派系存档记录及其冷却/留存计数。不能更改家族原生 faction、Kingdom、Hero.Clan、Settlement.OwnerClan、官职 Assignment、Election 或其他模块状态。

---

## 12. 代码结构与实施清单

### 12.1 建议文件结构

以下是职责建议，不要求机械创建所有同名文件。若同一个纯模型文件已经合适，可保留；但必须有清晰的状态/计算边界。

```text
PoliticalBloc/
  Models/
    PoliticalBlocRules.cs                # 固定常量、既有资格和实力校验
    BlocBenefitModel.cs                  # H/B/P/Q/R、封地、官职纯计算
    BlocJoinWillingnessModel.cs          # 关系/理念准入硬门槛
    CounterBlocAlignmentModel.cs         # 可从现有同文件抽出：政治单位及制衡
    BlocUtilityModel.cs                   # 统一 G/L、创建/接纳/留存条件
    BlocScenarioEvaluator.cs             # 纯分区场景、每成员效用及完整证据
  Domain/
    BlocDecisionResult.cs                # 新非持久化决策结果
    BlocScenarioSnapshot.cs               # 建议：只读输入及 roster/partition DTO
    PoliticalBlocRecord.cs               # 不改变存档定义
  Coordinators/
    PoliticalBlocAiCoordinator.cs        # 真实数据捕获、留存、候选、重算、提交
  Services/
    PoliticalBlocService.cs              # 现有唯一写入者，增加只读 Review preview
  Behaviors/
    PoliticalBlocBehavior.cs             # 保持原生命周期与 SyncData
  Diagnostics/
    PoliticalBlocDiagnostics.cs          # 新证据及可回放快照
  Persistence/
    PoliticalBlocSaveDefiner.cs           # 不改
```

不要重命名或移动持久化类型。现有 `BlocAdmissionWillingnessModel`、`BlocRetentionModel` 可以保留类名作为新统一模型的薄入口，或在迁移所有调用及测试后移除；不得保留任何旧生产评分路径。新或实质性改动文件要有文件级注释，公共/internal API 和复杂私有工作流按 `AGENTS.md` 添加 XML 文档，说明边界、状态所有权、数学不变量及失败策略。

### 12.2 逐步完成的验收门槛

| 阶段 | 施工任务 | 通过条件 |
|---|---|---|
| A | 快照、分区、纯输入 DTO | 单位转换一次；前后场景不修改真实状态；缺失数据有明确结果 |
| B | H/B/P/Q/R | 数学不变量、零实力及不合作测试通过 |
| C | 封地基础与额外收益 | 需求有效、总额外池约束、两家联合收益为正 |
| D | 官职机会 | 非国王保留基础、真实空缺和候选分母正确 |
| E | 共同制衡 | 独立强者参与、假设场景重新排序、奖励只给真实共同反对者 |
| F | G/L、统一准入 | 创建/接纳/留存一致，删除旧成本与旧收益阈值 |
| G | 留存预览、普通成员优先 | 同周只写一次；实际退出后复算；领袖退出仍解散 |
| H | 候选与提交 | 三类候选统一比较；可重复排序；fresh recheck |
| I | 存档和行为兼容 | 原 schema/keys 不变，旧存档及冷却测试 |
| J | 日志、本地化、诊断 | 能复算决策；结构化输出与中文占位符一致 |
| K | 回放、动态模拟、编译和交付 | 第14～17节所有可执行 gate 实际通过或如实标记 |

阶段顺序允许为编译依赖调整，但不能在前置数学测试失败时继续基于错误公式完成下游平衡。原 AGENTS 要求被阻塞的必经门槛不得伪装为通过；不要求在无游戏环境情况下伪造真实游戏验收。

---
## 13. 日志、诊断与本地化（Phase J）

### 13.1 范围与等级

延续本功能此前明确要求的全图派系分析范围：九国的候选、留存和收益明细使用 file-only Debug，实际创建/加入/退出/解散用 Info（非玩家王国 file-only）；玩家王国屏幕消息仍服从现有 `OnScreen(k)`。该范围仅限 PoliticalBloc，不修改共享日志过滤器，也不扩大其他功能日志范围。异常按现有 Failure 边界分级；不能把普通收益拒绝当成 Error 或频繁输出到屏幕。保留中文分类 `[王国派系]`。

当前 Diagnostics 的 `Changed` 机制按候选状态去重；V2 保留其目的，但候选接受与实际操作成功是不同事件。不得因同一个候选被计算多次而打印多次成功；真正的变动只在 Service 完成写入后记录。

### 13.2 每周汇总

每王国每周至多输出一条最终汇总（即使没有变动也应可辨认本周已处理；如果保留状态变化去重，则必须补充一次全图简短周完成标记与每国处理状态，避免误把缺失汇总当成零派系）。包括：

- `week`、`model=Phase2V2`、王国显示名与可选辅助 ID；有效家族数、AI 家族数、玩家是否参与分母、政治实力总和。
- 期初/期末派系数、成员数、独立 AI 家族数；冷却人数、隔离记录数量；普通 Founder 数。
- 每个有效派系领袖、成员数、成员显示名称、S、H、B、P、领袖 G、L、最小成员 G、平均成员 G。
- 创建/加入/退出/解散实际成功次数（退出发起者与因解散释放人数分别统计）；拒绝原因计数；unavailable 次数及原因。
- 候选计数明确区分唯一候选、计算调用次数、最终选中数、提交失败数。不要将 `Accepted` 的候选计数写作实际创建数。

### 13.3 候选评估证据

在 `PoliticalBlocDiagnostics.Decision` 及新的证据格式化入口中记录以下字段。名称可沿用旧日志兼容字段，但必须明确前后状态，不再输出已经删除的成本字段作为有效决策依据。

| 字段组 | 内容 |
|---|---|
| 身份与版本 | `model`, `week`, `round`, `path`, `kingdom`, `applicant`, `leader`, `blocKey`, `candidateKey`, `stage`, `reason`, `subreason` |
| 硬门槛 | `relation`, `compatibility`, `worstMember`, `conflictingMember`, `founderEligible`, `riskRatio`, `riskVeto`, `cooldownRemaining` |
| 政治能力 | `applicantSharePct`, `leaderSharePct`, `beforeS`, `afterS`, `beforeH`, `afterH`, `beforeB`, `afterB`, `beforeP`, `afterP`；注明 S 使用0～1 |
| 需求与个人贡献 | `holdings`, `D`, `Q`, `R`, `W`, `Wtotal`；现有成员前后最小 G 对应家族 |
| 申请者收益 | `fiefBase`, `fiefBonus`, `officeBase`, `officeBonus`, `counterBonus`, `coordinationCost`, `applicantBeforeG`, `applicantAfterG`, `applicantGain` |
| 领袖收益 | `leaderBeforeG`, `leaderAfterG`, `leaderBeforeL`, `leaderAfterL`, `leaderDelta`, `incumbentMinG` |
| 共同制衡 | Before/After 支配单位名称/类型、实力、次强单位名称/类型、实力、`pressure`, `opposition`, `ratio`, `viability`, `counterPool`, `counterShare` |
| 选择证据 | 两个 Free 家族的角色名次、共同首选状态、选中/落选、fresh recheck 结果 |

未执行评分的字段标记未计算或省略，不填有误导性的0。所有诊断取自本次生产决策 DTO；禁止 Diagnostics 为了输出额外调用收益模型、读取新 Native 数据或重新修改状态。显示分值可保留两至四位小数，可回放快照用 invariant culture 和可往返解析精度（double 使用 R 或 G17）；CSV/JSON 格式注意转义，不能依赖当前系统小数点语言设置。

### 13.4 留存证据

每个实际评估对象输出明确 `role=Leader/Member`、`week`、`tenureWeeks`、`joinedWeek`（基于现有 CampaignStartTime 和 JoinedAt，不能把原生绝对日误称相对游戏日）、`previousStreak`、`nextStreak`、`G`、领袖 `L`、收益分项、`loss`、`shouldExit`、`actualExit`、`dissolved`、`cooldownUntilWeek`。对于 `Unavailable` 说明缺失输入以及没有写入 streak。

留存预览过程中不要把每次临时计算都输出为最终留存；输出最终已提交观察及真正的退出记录即可。普通成员退出后重算使另一个成员恢复时，应明确记录恢复及连续亏损清零。退出导致解散时，列出被动释放的成员数量和自愿退出发起者，不误称所有成员都主动退出或进入冷却。

### 13.5 可回放的数据采集

旧日志缺少完整关系矩阵、真实 Founder 资格和官职候选计数，本次必须修复诊断证据不足的问题。利用现有 file Debug 开关/等级（不要新建 MCM 配置）在每个王国每周首次完整快照时输出一组可机器解析、带版本和周标识的记录：

```text
SnapshotStart: model/week/kingdom/valid/clanCount/rulerId/playerId
Clan: id/name/sharePct/holdings/demand/tier/influence/regularFounder/eligible/cooldownUntil/opaqueReserved
Pair: aId/bId/relationAB/relationBA/rawAB/rawBA/differentAB/differentBA/fitAB/fitBA/cooperation
Office: type/limit/occupied/eligibleTotal/eligibleByClan
Partition: blocId/leaderId/memberIds/joinedWeeks/lossStreaks/lastReviewedWeeks
SnapshotEnd: clanRecords/pairRecords/officeRecords/blocRecords/complete/reason
```

这是格式约定而非要求使用具体日志序列化库。只记录政治模型必要数据，不输出整个 Native 对象。完整关系数据可在 Debug 可用时从周快照的已捕获数据获取；如果补齐未参与计算的关系读取失败，只标记回放快照不完整，不让纯诊断采集失败改变真实业务结论。每个无序对最多输出一条含双向值的记录。每轮提交只输出分区变化、必要的 fresh 数据变化及决策证据，不重复倾倒完整矩阵。确保捕获/序列化开销可控，并用 30 家族压力测试验证。

### 13.6 本地化与日志回归

搜索现有 `MP_PB_` ID 的所有模板，保持有效旧 ID，新增明确子原因的英文基文及中文翻译。旧 `Evidence()` 技术字段可以替换，不要保留含义已经失效的字段。所有玩家可见/可上屏消息使用 `TextObject`，中文在实际语言 XML 中，不能硬编码进 C#。自动测试 XML 可解析、ID 唯一、英文与中文占位符一致、所有新增稳定 reason code 有对应翻译或明确仅技术用途。不要修改无关翻译。

---

## 14. 真实日志候选回放（Phase K，第一部分）

### 14.1 随文回放文件

配套 `PoliticalBloc_Phase2_V2_FoundingReplay.csv` 包含第133周从原日志第16929～17311行提取的 122 个去重有向普通创建候选。原始 144 条普通创建评估中有 141 条完成评分。CSV 保留原始行号、王国、双方显示名、实力百分数、封地需求、关系、兼容度，以及根据 V2 公式独立计算的数值参考。

建议将本 CSV 复制到本地仓库 `ModifiedPolitics/tests/fixtures/PoliticalBloc_Phase2_V2_FoundingReplay.csv`（也可按现有测试 fixture 约定命名），不将整份真实游戏日志复制进 Git。若用户未把 CSV 放入仓库，Codex 不得以合成数据声称已完成真实日志回放：先从本地提供的同名 CSV 或原始日志构建 fixture；二者都不可读则将真实数据回放标记 BLOCKED，其他合成模型、编译及流程测试仍应完成。

### 14.2 数据假设与参考公式

这份 fixture 是**封地收益、两成员合作及领导权风险硬门槛的回放**，不是实际 Campaign 完整决策重放。明确假设：

- 两个方向的关系与兼容度相同（旧日志没有反向值）；两家族正实力且实际参与合作。
- 两家族均独立，拟任领袖符合原候选的普通 Founder 路径，已观测到的关系/理念评分通过原评分前置阶段；其余游戏资格不从日志伪造。
- 不计官职和共同制衡，使用明确的纯测试空缺列表和无支配派系环境，不在生产中绕过官职配置检查。
- 不重新归一化两家族实力，两者占王国的原始百分数仍保留；剩余实力代表未参与该合作的其他政治单位。
- 两成员且双向 c 一致、双方实力正数时，Q_A=Q_B=c、R_A=R_B=1（若 c=0，则 R=0）。
- 使用最终参数：K=.10、Cost=.50、LeaderGroupWeight=.20、JoinUtilityThreshold=4、FounderLeaderUtilityThreshold=.25。

测试对每一行调用**生产 DLL 中实际 V2 纯模型和创建准入函数**，将结果与 `expected_applicant_net`、`expected_leader_personal_net`、`expected_leader_utility`、`expected_bonus`、`leadership_risk`、`expected_pass_fief_only` 比较。数值容差1e-6；CSV 显示八位小数，不能为了接近某个整数结果修改阈值。

### 14.3 本次已独立复算的验收参考

| 王国 | 满足 V2 封地收益和风险条件的有向候选数 |
|---|---:|
| 阿塞莱 | 20 |
| 巴旦尼亚 | 12 |
| 北帝国 | 10 |
| 南帝国 | 7 |
| 西帝国 | 3 |
| 库赛特 | 1 |
| 诺德 | 5 |
| 斯特吉亚 | 1 |
| 瓦兰迪亚 | 8 |
| **总计** | **67** |

122 组中 67 组通过，55 组不通过，九国均存在至少一组符合这些有限条件的候选。此前讨论的74组使用0.25成本；最终成本0.50下应以67为准。这不是要求实际游戏中必须创建67个派系；同一家族不能同时参与多组候选，且真实状态、双向关系和官职可能不同。

四个原日志实际创建派系的对应候选复算（仅封地，最终成本0.50）：

| 领袖 / 伙伴 | B | 伙伴 G | 领袖 G | 领袖 L | 预期 |
|---|---:|---:|---:|---:|---|
| 巴努·萨兰 / 巴努·哈巴卜 | 9.913204 | 5.447922 | 0.491320 | 1.580905 | 通过 |
| 芬·登吉尔 / 芬·埃因加尔 | 12.166653 | 6.799992 | 3.149996 | 4.509994 | 通过 |
| 涅雷采斯 / 多伦托斯 | 14.570384 | 8.242230 | 0.957038 | 2.605484 | 通过 |
| 戴·梅罗克 / 戴·塔利维尔 | 7.826437 | 4.195862 | 0.282644 | 1.121816 | 通过 |

以上复算显示四组在相同政治条件下领袖与伙伴均为正收益。它不证明加入其他成员、政治实力变化或真实官职系统接入后必然稳定。测试应在完全相同场景下重新评价留存50周，确保新模型本身不使四组创始者退出。

### 14.4 参数纪律

将上述 CSV 视为独立计算的黄金参考，不得让测试脚本调用生产模型生成新的 expected 值再与自身比较，不得根据最终游戏派系数量改写 fixture。仅允许因确认原始提取或参考计算错误而修正对应行，必须记录原始日志行号、错误原因和修正依据。不得为戴·梅罗克或任何特定王国加数值补丁。

---

## 15. 自动化测试与50周动态模拟（Phase K，第二部分）

### 15.1 测试组织

保留 `ModifiedPolitics/tests/Test-PoliticalBloc.ps1` 作为入口。现有脚本通过 PowerShell 反射测试生产 Debug DLL，并包含服务、schema、生命周期和源码静态断言。旧公式断言（独立43.75、联合37.5）、旧 `AdmissionRejected` 权重测试、旧 Counter≥20 测试必须按新政策更新，而非简单删除整批测试。

可新增同目录的 `Test-PoliticalBlocSimulation.ps1` 和 fixture 文件用于动态场景；建议由主入口调用，或在交付命令中明确两者都必须运行。保持测试输出包括具体场景、实际值、预期值及失败原因；不允许仅打印“所有测试通过”而不检查断言。纯模拟通过生产纯模型/候选排序及真实 Service 的可测试入口执行；如需要分离 Native 适配器，增加输入 provider seam，不复制生产政策。测试自身可独立计算少量黄金数值，但不能用平行实现替代生产路径测试。

### 15.2 数学和输入验证矩阵

| ID | 场景 | 验收断言 |
|---|---|---|
| M01 | 30%实力、四档封地需求 | 独立 Fbase=30/18/9/3，G=0 |
| M02 | 两家各25%、D=.6、c=1 | H=.5、B=20.8333333、P=70.8333333、各 G=9.9166667、L=11.9 |
| M03 | 单家族、全零实力、无合作 | B=0；独立 G=0；无空壳派系创建 |
| M04 | 100%实力联盟 | B=0、P=100、无支配对手时所有 G=-.5（不计不存在的额外官职） |
| M05 | 固定 H，S=0～1 等步长 | P 单调不减、边际增量不增加；B 有界 |
| M06 | 小实力趋近0的第二家族 | H、B 趋近0，不产生虚假大额收益 |
| M07 | 第三家族与其余所有成员 c=0 | 该成员 Q=R=W=0；Fbonus、Obonus、Counter 均0；G=-.5 |
| M08 | 固定 B，成员需求权重增加 | 其他成员的份额不增加，合计 Fbonus≤B |
| M09 | Wtotal<1、Wtotal=0 | 未满足需求小不强行分满合作池；全零权重结果0 |
| M10 | 非对称关系/理念 | 按 min(directionAB,directionBA) 算 c；交换家族顺序不改变 B |
| M11 | NaN、±Infinity、负实力、超额总实力、缺失输入 | 明确 unavailable；无正常收益、无真实状态写入 |
| M12 | 接近阈值及相等值 | 使用规定 epsilon；排序稳定且可传递；日志舍入不影响结果 |
| M13 | 输入族序随机排列 | S/H/B/P/G/L 及候选最终排序保持同一结果（容许浮点误差） |

等实力示例可作为额外黄金参考：每家实力10%、D=.6、所有 c=.8，忽略官职及制衡。2/3/4/5/6/7/8/9/10 家的 B 约为12.80/17.68421/20.57143/21.62162/20.86957/18.32727/14/7.89041/0。每家 G 等于 B/n-.5（n≥2 且需求总和≥1）。注意这是对固定名单的评分测试，不是声称所有扩张都通过领袖接纳门槛。

### 15.3 官职测试

| ID | 场景 | 验收断言 |
|---|---|---|
| O01 | 第6.3节示例 | 基础1.6、王室额外.4、总计2.0；非王室1.6 |
| O02 | 满员/关闭/零候选 | 真实零机会，不影响其他收益 |
| O03 | 配置缺失或 Behavior 不一致 | unavailable，不误计0或触发退出 |
| O04 | 两类型分别拥有最佳基础与最佳额外机会 | 必须 max(total)-max(base)，不得独立最大值相加 |
| O05 | 王国全部候选分母中含独立和其他派系 | 加入不改变分母；无旧 OfficeOverlap 惩罚 |
| O06 | 国王变化 | 保留新旧基础机会，只有新统治家族领导的派系享有额外机会 |
| O07 | Marshal、重复英雄、已任职英雄 | Marshal 排除，去重、已任职过滤和 Native 资格保持 |
| O08 | 个人 R=0 | 无额外官职收益，基础官职机会不丢失 |

### 15.4 共同制衡测试

| ID | 场景 | 验收断言 |
|---|---|---|
| C01 | 派系30%、独立40%、20%、10% | 无支配派系，Pressure=0 |
| C02 | 派系50%、次强20% | Pressure≈.3872983346 |
| C03 | 最强平手、目标即最强、没有支配派系 | CounterPool=0 |
| C04 | 只有一位成员真实敌视对手 | 无共同制衡收益 |
| C05 | 两位以上真实敌对且可合作 | 正制衡收益，按 s×hostility 分配，合计等于池 |
| C06 | 无敌意或无实际合作的成员 | 不分享 CounterPool |
| C07 | r=0/.25/.5/.75/1/1.25 | V=0/.75/1/.75/0/0 |
| C08 | 加入后联盟反超当前最强 | After 重新排序，不能保留旧支配目标的奖励 |
| C09 | 反制资格 Before 压力不足.25 | 不得绕过普通 Founder；一般收益不人为截断 |
| C10 | 联合实力不足10%、不同对手、After不再制衡同一目标 | 反制创建不通过，记录子原因 |
| C11 | 普通 Founder 无共同敌人但双方正收益 | 正常可创建，不依赖 Counter |
| C12 | 反制联合≥10%、压力≥.25、两家有敌意和真实合作，综合收益通过 | 允许反制创建；不要求旧单项20分 |
| C13 | 玩家/冷却家族强于派系 | 参与政治单位比较但无 AI 操作资格 |

### 15.5 决策与生命周期测试

| ID | 场景 | 验收断言 |
|---|---|---|
| D01 | 申请者 G=4、领袖 G=0、L=.25 | 数值边界按规定接受；略低于任一门槛拒绝 |
| D02 | 申请者高收益、领袖个人或综合效用亏损 | 拒绝创建，不能仅因申请者通过而写入 |
| D03 | 已有成员 G 降低但仍≥0，领袖 L 增加 | 可以接纳；不要求全部成员边际收益正 |
| D04 | 领袖 L 降低或已有成员加入后 G<0 | 拒绝，输出对应具体原因 |
| D05 | 新招募将已有负收益者恢复至非负，其他门槛均通过 | 可以接纳；不把当前亏损视为永久拒绝 |
| D06 | 领导权挑战倍率≥1.5、关系<40 | 即使高收益也拒绝；关系40时不触发该硬门槛 |
| D07 | 同一状态创建/接纳后连续50周 | 不因使用不同模型而出现亏损；不重置任期 |
| D08 | 既有成员 G=1（低于加入门槛4） | 仍稳定留存；不把加入阈值用作退出阈值 |
| D09 | 既有领袖个人/综合效用之一持续负 | 任期与连续亏损均满足后可以退出，并解散派系 |
| D10 | 普通成员关系变为-100且兼容度0，其他成员仍合作 | 连续两次不利观察后退出（假定已满足任期） |
| D11 | 普通成员退出后另一成员恢复非负 | 本周幸存成员只写一次最终稳定状态，streak 清零 |
| D12 | 领袖退出、两成员派系普通成员退出 | 依旧解散，不引入继任；被动释放与主动退出区分 |
| D13 | 冷却 week+3 和 week+4 | 前者不能加入/创建，后者恢复；玩家始终排除 |
| D14 | 读档同周、重复调用、隔周、unavailable | 同周不重复写入；隔周不伪造连续亏损；异常不退出 |
| D15 | 不满任期4周 | 不因收益亏损提前自愿退出，达到条件后正常评估 |
| D16 | 客观失效、重复记录、Native 继任待定 | 原 Validate 清理/隔离语义不变，无新增冷却 |
| D17 | 已通过候选在 fresh recheck 中失效 | 无写入、无 ID 序列消耗、无成功日志 |
| D18 | 创建与加入互相竞争、两个家族角色不同 | 按第10.3节共同首选及名次规则；不固定创建优先 |
| D19 | 偏好循环、同分、HashSet/Dictionary 随机遍历 | 有界终止，稳定结果，不死锁、不依赖枚举顺序 |
| D20 | 同一周多个成功操作 | 每次重算政治分区与制衡，成功操作数≤期初可用独立家族数 |
| D21 | 已达现有4派系上限或含隔离槽位 | 不创建第五个；无派系实力/成员硬上限 |
| D22 | 第14节122组 fixture | 每行预期数值匹配，67通过55拒绝，四组典型案例留存一致 |
| D23 | 多个普通成员亏损但仅退出一人即可恢复 | 先选最低 G，刷新后不继续执行已经失效的退出提案 |
| D24 | 领袖评估所用真实 leaderId | 不能用排除自身后的 roster[0] 替代；国王官职额外收益不丢失 |

### 15.6 可复现的动态模拟设计

建立固定随机种子、纯输入、真实决策策略的模拟器。每个世界用模拟 game week 驱动真实周策略和 Service 可测试入口；不依赖机器当前日期，不每周重新初始化派系，不绕过保存的任期/streak/cooldown。模拟可以在纯环境执行；它不启动 Bannerlord，也不冒充真实存档验收。

使用如下合成世界作为最低覆盖（分享百分数之和100；所有未特别指出的家族均有效 AI、具备年龄资格，普通 Founder 只给指定角色；官职先设为有效且无空缺）：

| 世界 | 实力百分数（按 A、B、C…） | 需求（同顺序） | 普通 Founder | 额外设定 |
|---|---|---|---|---|
| W01 均衡 | 10×10家 | 全部 .6 | A,C,E,G | 非指定关系用40，兼容度100 |
| W02 强势领袖 | 65,15,5,4,3,3,2,1,1,1 | .1,.3,.6,1,.6,1,.6,1,1,.6 | A | 关系50、兼容度95；验证可保持强势但不必吸纳全部 |
| W03 多强家族 | 35,25,20,5,5,4,3,2,1 | .1,.1,.3,.6,1,.6,1,.6,1 | A,B,C | 三组内部友好，组间关系0或-40；明确建立固定矩阵 |
| W04 竞争反制 | 30,20,15,10,8,7,5,3,2 | .1,.3,.6,.6,1,.6,1,.6,1 | A | 初始 A+B 派系，C/D 对其各成员关系-70，C-D关系70，其他关系0，兼容度95 |
| W05 玩家分母 | 40,25,10,8,6,5,3,2,1 | .1,.1,.6,.6,.3,1,.6,1,1 | B | A为玩家，关系50、兼容度95；A不能入派系，支配力比较计入A |
| W06 旧垄断 | 同 W01 | 同 W01 | A,C,E,G | 初始10家同一派系，已服役10周；观察普通成员退出和重算 |
| W07 不可合作 | 同 W01 | 同 W01 | A,C | 全部相互关系-100、兼容度0；允许全图零派系 |
| W08 极端微弱贡献 | 40,0.001,30,20,9.999 | .1,1,.1,.3,.6 | A | 双向关系100、兼容度100；不能凭 B 的0.001%实力产生不合理创始收益 |

W03 的组别固定为 {A,D,E}、{B,F,G}、{C,H,I}；组内关系60、兼容度100，组间关系0、兼容度85，另跑组间-40的版本。W02 的实力合计100；W08 的0.001是百分数，不是0～1份额。所有合成世界的王国 ID/家族 ID 应稳定且不与 Native 名称绑定。W04 如需确定的反制成功正例，在 D12/C12 单测中调整输入构造明确满足各门槛，不要求 W04 整体演化最终必须有反制派系。

#### 固定环境（50周）

- 从空派系开始和既有派系开始分别运行；成员状态初始与指定场景一致。
- 全程不改变实力、需求、关系、官职。仍执行每周规则、候选评估及真实分区更新。
- 验收：每次创建/接纳后当前场景的所有相关成员符合准入；相同场景的下一次留存不出现相反结论；不重复成员、不非法派系、不无限循环；不存在没有真实场景变化而周期性退出重建的现象。
- W06 不要求保留10家垄断派系，也不要求解散；必须由实际普通成员退出、收益恢复和领袖判断自然决定，不能强制从100%下降到指定比例。
- W07 允许且应保持无派系，证明没有引入最低派系数量补偿。

#### 环境波动（50周，每组至少6个固定种子）

建议种子 `11,23,37,53,71,97`，记录 .NET/PowerShell 运行时版本及所用确定性 PRNG。跨运行时需精确可复现时采用显式简单固定算法，而非假设 `System.Random` 的不同版本序列恒定。使用原始0～1实力份额：

1. 每周从两个不同家族中选择 donor/recipient，转移 `min(donorShare, rngUniform(0,.02))`；总实力不变且非负。玩家也可参与实力变化，但不参与 AI 成员操作。
2. 每4周选择一个家族，将其封地数量映射到相邻合法需求档位（0/1/2/≥3）；不得直接生成超出四档的随机需求。该操作是人工情景输入，不声称模拟真实封地继承。
3. 每4周随机选择两个不同的无序家族对，双向关系同时±20并 clamp[-100,100]；兼容度默认固定。另跑兼容度变化及严重冲突定向测试。
4. 独立跑官职有效空缺情景：例如两种普通官职、固定上限和候选池，每5周调整 occupied，确保计数合法；另设国王变化场景。
5. 共同制衡按真实公式，从每周实际分区计算。记录每个种子最终派系数量、平均成员数、独立比例、最大派系实力、创建/接纳/退出/解散数、同一组织重复创建、退出冷却违规数及不可用数。

这些是人工压力输入，不代表真实游戏变化概率。生产参数固定为第2节，不能根据模拟某国结果自动调参。可在单独敏感性报告中比较 JoinThreshold=3/4/5、Cost=.25/.5/.75、LeaderWeight=.1/.2/.3，但不得将实验参数覆盖生产默认值，也不将“9国都至少一个派系”当作硬验收。

### 15.7 动态测试的硬门槛与观察指标

硬门槛：零重复 membership、零玩家参与、零冷却违规、零非法 Founder、零空壳派系、零未验证写入、零同周重复 streak、所有纯评分有限且一致；固定场景准入与留存一致；严重关系恶化定向案例可退出；不可合作场景不强制创建。动态模拟结果不得违反这些条件。

观察指标：派系数量分布、总成员数、独立比例、最大派系实力、平均任期、退出/解散频率、冷却后反复创建次数、领袖接纳拒绝原因、共同制衡实际贡献。不得预设所有世界最终必须某个派系数。若出现新一轮全图同时解散、明显循环创建、长期没有任何候选通过、极弱成员大规模搭便车，应输出失败世界及完整分项，定位数学/施工缺陷；不能临时添加领袖保底、成员上限、强制创建等补偿。

---

## 16. 存档、构建、集成及实际游戏验收

### 16.1 schema 和服务回归

继续使用现有测试中的 SaveableTypeDefiner 反射、模拟 IDataStore、结构冲突测试。必须验证第11节全部类ID、字段ID及类型、容器、SyncData key 不变。原有列表、加入时间、序列、lastProcessedWeek 和 cooldown 读档后不变；缺少 Phase2 cooldown key 的旧存档可使用原有默认空列表逻辑。测试 PreviewReview 不修改任何字段；只有真实 Review 能提交状态，预览与提交对相同输入一致。

对真实写入边界，验证创建失败不留派系行/成员行、不消耗 sequence；加入失败不留 membership；客观清理和自愿退出保持原语义；隔离记录不能被候选当作空闲。复用现有 Service 反射测试，不能为了测试方便将保存列表公开为可变对象。

### 16.2 代码、构建和测试命令

在仓库根目录执行（先检查本地脚本实际参数及其编译依赖；不要修改项目引用来回避本地环境）：

```powershell
git diff --check
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj --no-restore -c Debug
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-PoliticalBloc.ps1
# 若新增独立模拟入口且主测试没有调用，则执行：
# pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-PoliticalBlocSimulation.ps1
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj --no-restore -c Release
git diff --stat
git status --short
```

当前项目 `netstandard2.0`、`LangVersion=latest`、现有 `ModifiedArmy` 项目引用和 TaleWorlds DLL 路径保持不变。Debug 必须先成功生成且测试使用本次构建的生产 DLL；报告实际 DLL 路径及必要的 build 时间/哈希，防止误测历史输出。若 --no-restore 缺少依赖，按仓库规则执行合理的 restore/build；若本机原生 DLL、工具链或依赖仍缺失，明确 BLOCKED，不伪造 PASS。检查所有旧收益函数引用、旧常量及失效本地化，确认没有旧评分旁路。执行任何新增测试入口，不只创建脚本。

检查完整 `git diff`：修改范围只能是 PoliticalBloc 域、相应测试/fixture、必要本地化资源。即使编译间接构建 ModifiedArmy，也不允许修改其源码或项目文件。不得因测试需要改 Main.cs 的无关启动注册、Native 投票、官职写入、经济和其他功能。不得部署或推送。

### 16.3 游戏内验证计划（需用户授权部署与真实游戏环境）

使用旧派系仍存在的第128周附近存档和旧派系已解散的第133周附近存档（若用户提供），另外新开独立测试存档。无法取得的具体存档不杜撰，记录实际游戏场景和起始周。至少采样10、25、50游戏周；保存后退出、重新加载同一周，检查真实序列化和重复周保护。测试不要求游戏内强制控制每个家族，只依据实际条件和日志解释。

| 游戏场景 | 观察目标 |
|---|---|
| 阿塞莱、北帝国 | 多个强势家族能否维持合作竞争；不再领袖同步无理由退出 |
| 巴旦尼亚 | 共同制衡收益方向及支配目标改变是否正确，普通创建不依赖敌人 |
| 南帝国、西帝国 | 检查旧大量成员派系的个人 G 与领袖 L；客观政治条件改变才导致不稳定 |
| 库赛特、诺德 | 检查真实 Founder 数、两两关系和候选效用，不强制创建 |
| 斯特吉亚 | 区分贡达罗夫原始高实力与派系过度扩张；不以强行拆分为验收 |
| 瓦兰迪亚 | 玩家戴·科万不加入AI派系；戴·梅罗克为国王家族；检查国王官职增益和其他家族独立收益 |
| 国王更替/氏族分家 | 原生状态变化后重新捕获快照，旧成员正确留存/清理；不修改分家业务 |
| 敌对关系恶化 | G/L 和连续不利周的实际演化；允许退出；无额外补偿性继任 |
| 保存/加载 | 真实存档保存正常，重新加载不重置派系、cooldown 或连续亏损；同周不重跑 |

实际游戏验收需要对应 mod 部署、可用游戏和用户授权。本任务未授权部署，Codex 不得运行 `Deploy-Mods.ps1`。如果不能进行游戏验收，最终报告明确其 BLOCKED（尚未授权部署/缺少游戏或存档），编译和单元测试的 PASS 不得代替游戏验收。

---

## 17. Codex 交付格式与最终验收清单

完成全部施工后按以下结构交付，不能只给“已处理”一句话：

1. **代码基准**：实施前后 HEAD、当前分支、初始工作区状态、适用 AGENTS、是否存在已知基准差异。
2. **根因闭环**：分别列出封地需求约掉、独立凹函数、旧领袖成本、接纳/留存不一致、非王室官职丢失、制衡次强力量、搭便车问题在新代码中的确切修正位置。
3. **文件清单**：实际修改/新增文件、函数、关键职责及状态写入所有者。明确未修改 SaveDefiner 和已有存档字段、未修改其他模块。
4. **参数表**：列出所有生产常量及值，与第2节逐一比较；说明未进行未经授权的调参。
5. **真实候选回放**：122组逐行检查结果、67/55通过/拒绝计数、四个示例的 G/L；如缺少 fixture 则明确 BLOCKED，不替换为合成数据后宣称完成。
6. **动态模拟**：世界/随机种子、50周统计、固定场景一致性、严重关系恶化、旧垄断和失败场景。清楚区分合成、日志局部回放、真实游戏三种证据。
7. **测试报告**：每个 M/O/C/D 测试组及 schema/service/本地化检查 PASS/FAIL/BLOCKED，提供失败详情与实际值；Debug/Release 构建命令、返回结果。
8. **安全审查**：实际写入边界、fresh recheck、一次/周、退出/解散与 cooldown、无重复 membership、玩家排除、结构隔离、有限循环。
9. **剩余风险**：未运行的 Bannerlord 游戏内测试、实际官职候选矩阵、真实双向关系或性能证据等限制。不能将未执行项视作通过。
10. **Git 状态**：`git diff --check`、`git diff --stat`、最终 HEAD；明确没有部署、提交或推送。

状态定义：`PASS`＝实际执行并通过；`FAIL`＝实际执行且失败；`BLOCKED`＝因已说明的环境/数据/授权条件未能执行。必需模型或编译门槛失败时不得宣称代码完成验收；应完成有针对性的修复并重新运行可执行测试，若存在无法消除的阻塞则明确说明。真实游戏门槛不可用时可以报告代码和离线测试完成，但不得报告完整运行验收通过。

### 最终业务判据

本次不是把派系数量调整到某个预设范围，而是保证每个政治操作都遵循自洽效用：基础政治能力不被合作竞争吞掉；额外收益由真实贡献产生并根据实际参与与需求分配；成员在相同政治条件下不会一边同意创建一边因同一公式退出；组织的政治收益能够自然限制过度扩张。领袖真的不再愿意维持派系时，仍然允许其退出并解散组织。**不允许通过继任、保底、硬上限或强制创建掩盖收益模型的错误。**

---

## 附录 A：建议给 Codex 的执行指令

将本文及配套 CSV 放在本地仓库可读取位置，例如 `D:\workspace\bannerlord\file\`。下列指令可以直接使用：

```text
1. 读取并完整实现 D:\workspace\bannerlord\file\ModifiedPolitics_PoliticalBloc_Phase2_V2_Codex_Plan.md。
2. 读取同目录 PoliticalBloc_Phase2_V2_FoundingReplay.csv，作为施工方案第14节真实日志回放 fixture，按仓库实际测试目录组织。
3. 严格遵守根目录 AGENTS.md 及实际适用的子目录约定；以当前 Git 最新代码为准核对调用链，不覆盖无关修改。
4. 一次完成所有可执行的源码修改、Debug/Release 构建、生产 DLL 自动化测试、122组真实候选回放和50周合成动态模拟，报告实际结果。
5. 不得修改核心设计公式或默认参数，不得恢复旧收益模型，不得加入领袖继任、强制派系创建或成员/实力硬上限。
6. 保持旧存档 schema、领袖退出导致解散、现有冷却、玩家排除及其他模块逻辑不变。
7. 在关键位置提供可复算的全图派系日志，遵守本地化和去重要求。
8. 未经授权不得部署、提交、推送或创建 PR。游戏内验收未执行时明确标记 BLOCKED。
```

## 附录 B：源码及证据定位

- Git 基准：`https://github.com/GuihuaZhou/bannerlord/commit/037300bb3dca7dad775344a3aced7c1f8858cfe9`。
- 源码审计对象：该提交的根 `AGENTS.md`；PoliticalBloc 域的 Models、Coordinator、Service、Behavior、Domain、Diagnostics、Persistence；`ModifiedPolitics/tests/Test-PoliticalBloc.ps1`；项目 `.csproj`。
- 最新日志：`ModifiedPolitics(20261215-155659).log`；第128周留存、第129周解散、第133周候选与实际创建证据，详细行号见第1节、第14节及 CSV。
- 伴随文件：`PoliticalBloc_Phase2_V2_FoundingReplay.csv`，为原日志候选局部重放提供确定的输入和黄金参考。
- 本文中的双向合作取较小值、共同反对程度聚合、制衡参与者定义、候选偏好冲突解决、普通成员先预览后提交及日志格式，是为了补齐此前讨论中未明确的施工细节而给出的设计约定。它们不是旧源码中已实现的行为，也没有宣称已完成真实游戏验证。50周合成模拟在本次交付中是 Codex 的明确施工验收任务，不能把前几轮近似模拟当作新的生产代码测试结果。
