# ModifiedPolitics 王国派系第二阶段平衡与动态演化 Codex 施工方案

> 文档性质：面向 Codex 的实施任务书，不是已实施报告。  
> 目标模块：`ModifiedPolitics`  
> 本方案指导代码修改、编译和测试；不授权部署、提交或推送。

## 0. 代码基准、指令与执行边界

### 0.1 远端代码基准

本方案依据 GitHub 仓库 `GuihuaZhou/bannerlord` 默认分支 `main` 核查：

- 核查时最新 HEAD：`c57a24d9eca62a0580847cceb2533aefdc4c4faa`
- 最新提交：`fix(ModifiedFamily): restore native clan members UI`
- 王国派系第一阶段实现提交：`5822d9dbd476af08d5fabe4cb4df347f6e9b487f`
- 项目：`ModifiedPolitics/ModifiedPolitics/ModifiedPolitics.csproj`
- 测试：`ModifiedPolitics/tests/Test-PoliticalBloc.ps1`

**Codex 开始工作时必须重新确认本地仓库 HEAD、分支和工作区状态。** 如果本地代码已前进，以本地最新代码为准重新核对本方案涉及的类和调用链；不得机械覆盖。若本地 HEAD 与本方案基准不同，必须在实施记录中注明差异。

### 0.2 必须遵守的仓库指令

1. 首先读取仓库根目录 `AGENTS.md`。
2. 检查目标目录是否新增 `AGENTS.md`；本方案核查时未找到 `ModifiedPolitics/AGENTS.md`、`ModifiedPolitics/ModifiedPolitics/AGENTS.md`、`ModifiedPolitics/tests/AGENTS.md`，若本地存在则必须遵守。
3. 执行 `git status --short`，保护已有未提交修改，不得清理或覆盖无关工作。
4. 检查实际调用链、存档结构、测试和项目依赖后再修改。
5. 分阶段检查 `git diff`，执行适用测试和编译。
6. **不得部署、提交、推送、创建 PR 或重写 Git 历史。**

### 0.3 本任务范围

只调整现有 AI 王国派系机制：

- 派系整体政治收益的边际收益递减。
- 封地和官职的成员内部竞争。
- 申请家族的个人净收益与派系选择。
- 派系领袖的接纳收益和成本。
- 共同制衡的目标和收益方向。
- 独立家族组建竞争派系的机会。
- 已有成员的留存、退出和冷却机制。

明确不做：

- 不增加派系 UI。
- 不开放玩家家族自动加入、创建或退出派系。
- 不修改封地实际分配、投票、君主裁决或关系结算公式。
- 不修改官职实际任命、解任和候选人选择逻辑。
- 不修改 `ModifiedArmy`、`ModifiedFamily` 或其他模块。
- 不添加 MCM/XML 新配置项，除非证明现有内部常量无法满足要求并在报告中说明。
- 不设置派系成员人数上限或派系实力上限。
- 不强制每个王国至少有两个派系。
- 不随机踢出成员，不为了满足派系数量目标强行创建派系。

### 0.4 玩家身份和 AI 范围

当前测试存档：

- 玩家家族：**戴·科万**。
- 瓦兰迪亚国王家族：**戴·梅罗克**。

不得把戴·梅罗克误认为玩家家族。玩家家族继续保持独立，不参与 AI 派系的创建、加入、退出和接纳决策。

当前 `_clans` 快照包含王国内所有有效家族，`Clan.PlayerClan` 被排除在 AI 操作对象之外，但仍参与 `ClanPoliticalPowerSnapshot` 的王国实力分母。**保持这一口径，不要为了让 AI 派系份额达到 100% 而把玩家家族从实力分母中移除。**

---

# 1. 当前实现：必须先理解的事实

以下是本方案核查时的真实代码行为。Codex 必须在本地再次核对，不得把旧设计文档或日志推断当作代码事实。

## 1.1 核心文件和职责

| 文件 | 当前职责 | 本次处理方向 |
|---|---|---|
| `PoliticalBloc/Behaviors/PoliticalBlocBehavior.cs` | Campaign 生命周期、每周 Tick、存档同步、无效记录清理 | 扩展留存/退出评估及必要持久化 |
| `PoliticalBloc/Coordinators/PoliticalBlocAiCoordinator.cs` | 每个王国的 AI 创建、加入评估和执行顺序 | 重构候选选择、双边评估、反制创建和留存流程 |
| `PoliticalBloc/Services/PoliticalBlocService.cs` | 派系及成员记录的唯一写入者 | 增加安全退出/冷却写入 |
| `PoliticalBloc/Models/PoliticalBlocRules.cs` | 当前规则阈值和资格判断 | 增加边际收益、创建和退出规则 |
| `PoliticalBloc/Models/BlocBenefitModel.cs` | 封地、官职和共同制衡机会计算 | 重点调整 |
| `PoliticalBloc/Models/BlocJoinWillingnessModel.cs` | 申请者关系、理念、机会和加入意愿 | 拆清申请者收益和共同准入 |
| `PoliticalBloc/Domain/BlocDecisionResult.cs` | 每周决策临时 DTO，不存档 | 增加决策证据 |
| `PoliticalBloc/Domain/PoliticalBlocRecord.cs` | 派系持久化记录 | 保持已有字段 ID |
| `PoliticalBloc/Persistence/PoliticalBlocSaveDefiner.cs` | 派系存档类型注册 | 只允许向后兼容地追加 |
| `PoliticalBloc/Diagnostics/PoliticalBlocDiagnostics.cs` | 派系日志、去重、汇总 | 增加收益/成本/退出日志 |
| `ClanCooperation/Models/ClanPoliticalPowerSnapshot.cs` | 王国内家族政治实力快照 | 复用，不复制实力计算 |
| `HeroOffices/Models/OfficeRules.cs` | 官职数量、资格和候选人规则 | 只读复用 |
| `HeroOffices/Behaviors/HeroOfficeBehavior.cs` | 官职分配持久化及查询 | 只读查询，不写入任命 |
| `Main.cs` | 注册 `PoliticalBlocBehavior` | 保持只注册一次 |
| `tests/Test-PoliticalBloc.ps1` | 生产 Debug DLL 反射测试和静态检查 | 扩展模型、服务、存档、回归测试 |

## 1.2 当前存档和生命周期

`PoliticalBlocBehavior` 当前：

- 注册一次 `WeeklyTickEvent` 和一次 `OnSessionLaunchedEvent`。
- 通过 `_lastProcessedWeek` 防止同一游戏周重复处理。
- 使用 `_running` 防止重入。
- 每周先构建 `PoliticalBlocService`、验证存档记录，再为各王国构建 `PoliticalBlocAiCoordinator`。
- 先把 `_lastProcessedWeek` 更新为本周，再执行各王国工作。

当前 SyncData keys：

- `ModifiedPolitics.PoliticalBloc.Blocs.v1`
- `ModifiedPolitics.PoliticalBloc.Memberships.v1`
- `ModifiedPolitics.PoliticalBloc.NextBlocSequence.v1`
- `ModifiedPolitics.PoliticalBloc.LastProcessedWeek.v1`

`PoliticalBlocSaveDefiner` 当前：

- SaveableTypeDefiner ID：`2026121301`
- `PoliticalBlocRecord` class ID：`1`
- `PoliticalBlocMembershipRecord` class ID：`2`
- 容器：`List<PoliticalBlocRecord>`、`List<PoliticalBlocMembershipRecord>`

这些 ID、已有字段 ID 和已有 SyncData key 都是兼容性契约，不得重编号、删除或改名。

## 1.3 当前政治实力口径

`ClanPoliticalPowerSnapshot.CaptureCurrent` 提供统一快照：

- 封地经济价值：60%
- 影响力：30%
- 成年领主数量：10%
- 所有有效家族使用同一个王国分母。
- 封地价值只包括家族拥有的城镇和城堡，不包括村庄。
- 玩家家族仍在王国分母中。
- `Share(clan)` 返回统一快照中的家族实力份额。

**不得在派系代码中重新实现实力算法，也不得改变 60/30/10 权重。** 派系总实力由快照中成员 `Share` 求和得到。

## 1.4 当前派系创建资格

`PoliticalBlocRules` 当前主要常量：

```text
MaxBlocCount = 4
Tier = 4
Influence = 1000
Benefit = 20
SupportScale = 40
LeaderFloor = -60
MemberFloor = -80
Enemy = -40
DifferencePenalty = 15
LeaderCompatibility = 50
MemberCompatibility = 20
Risk = 1.5
Trusted = 40
```

普通创建者当前必须同时满足：

- 家族等级至少 4。
- 影响力严格大于 1000。
- 至少拥有一个城镇或城堡。

`PoliticalBlocAiCoordinator` 只把满足条件的独立家族放入 `founders`，按政治实力、影响力、家族等级排序。创建时另一家族作为共同创始成员，不要求其满足完整 Founder 条件。

`MaxBlocCount=4` 是每个王国的**派系数量上限**，不是成员数量或派系实力上限。本次先保留该现有上限，不用它解决单一派系垄断问题。

## 1.5 当前封地机会公式及缺陷

当前 `BlocBenefitModel`：

```text
Demand(ownHoldings):
    0 个封地 -> 1.0
    1 个封地 -> 0.6
    2 个封地 -> 0.3
    3 个及以上 -> 0.1

Support(relation):
    clamp((relation + 100) / 200, 0, 1)

Fief(count, support):
    100 * Demand(count) * min(1, support / SupportScale)
```

当前 `PoliticalBlocAiCoordinator.Decide`：

- `support` 是派系已有成员的政治实力份额乘以申请者与该成员关系支持度后的合计。
- 申请者自己的实力份额单独存放在 `d.Applicant`，没有加入上述 `support`。
- `d.DemandBands` 会记录申请者和派系成员的需求档位，但目前只用于日志，没有进入封地机会公式。
- 当 `support >= 40` 时，封地机会直接达到上限；继续增加派系实力不会再提高该分数。
- 当前公式只根据申请者自己的封地数量判断需求，没有扣除派系已有成员的封地竞争。

因此当前并未真正实现“派系整体收益递增但边际递减，同时成员之间竞争有限封地”的模型。

## 1.6 当前官职机会公式及边界

当前 `PoliticalBlocAiCoordinator.Office`：

- 只有当目标派系领袖是 `Kingdom.RulingClan` 时才计算官职机会。
- 只计算普通官职，明确排除 `OfficeType.Marshal`。
- 只计算启用、存在空缺且有合资格候选人的官职。
- 使用未任职且符合 `OfficeRules.IsEligible` 的英雄数量。
- 当前公式大致为：

```text
100
* 申请家族合资格英雄数 / 王国全部合资格未任职英雄数
* 官职空缺比例
* 申请家族与派系领袖的关系支持度
```

分母是王国范围的合资格候选人总数，已经包含其他派系成员和非派系家族的候选人，**不能再简单按派系成员数量重复除一次**。

当前官职公式没有显式使用派系整体实力的边际收益曲线。非统治家族领袖的派系当前官职机会为 0；本次不擅自改变官职任命权归属，也不把 Marshal 纳入本模型。

## 1.7 当前申请者和领袖准入逻辑

`BlocJoinWillingnessModel.Evaluate` 当前按顺序检查：

1. 申请者与派系领袖关系不得低于 `LeaderFloor`。
2. 申请者与每个现有成员关系不得低于 `MemberFloor`。
3. 检查与领袖及现有成员的性格冲突/政治理念差异。
4. 计算政治实力、封地机会、官职机会、共同制衡机会。
5. 任意一种机会达到 `Benefit=20` 即可通过收益门槛。

随后 `BlocAdmissionWillingnessModel.Evaluate` 的领袖侧判断很弱：

- 申请者实力至少为领袖的 `Risk` 倍，且与领袖关系低于 `Trusted` 时拒绝。
- 除此之外，只要申请者政治实力大于 0，通常就会通过领袖接纳判断。
- 没有计算新增成员带来的集体边际收益，也没有计算封地/官职内部竞争成本。

申请者选择目标派系时，当前先按是否存在封地/官职/制衡机会决定优先类别，再按机会分数、关系、派系实力等排序。它没有统一比较“加入 A、加入 B、保持独立、与他人共同创建”的个人净收益；同分时派系实力更大还可能成为排序优势。

## 1.8 当前共同制衡逻辑

`CounterBlocAlignmentModel` 当前：

- 检查申请者与目标派系是否共同敌视另一个现存派系。
- 以领袖关系和成员两两关系判断敌意。
- 以申请者/目标派系对同一敌对派系的敌意，以及双方实力比例计算 Alignment。
- 遍历其他派系，但不保证目标一定是王国最强势的派系。
- 可能把“加入一个已经强大的派系、共同对抗另一个派系”也算成制衡收益。

本次要把制衡目标明确为**王国中形成支配压力的最强派系**，并确保收益给到真正与该强势派系对抗的竞争联盟，而不是奖励加入最强派系本身。

## 1.9 当前退出逻辑

当前没有基于政治利益的自愿退出或分裂：

- `Validate()` 只处理客观失效：王国灭亡、家族灭亡、家族离开王国、转为雇佣兵/接受雇佣兵服务、玩家家族等。
- `PoliticalBlocService.TryRemoveMember` 只服务于上述清理。
- 领袖离开或派系成员剩余不足两家时，当前服务会解散整个派系。
- 当前没有持续不满计数、最低成员期限或退出后重新加入冷却。

因此本次需要新增基于政治利益的自然退出机制，而不是改变客观失效清理的语义。

---

# 2. 设计原则与最终行为

必须遵守：

1. **派系整体实力越大，争取封地和官职的能力越强；但边际收益逐渐递减。** 不得把“大派系收益”设计成随着实力增加而下降。
2. 派系资源有限。成员越多、未满足的封地/官职需求越大，单个成员能够分享的预期收益越少。
3. 申请者比较个人净收益，而不是只比较派系绝对实力或单项原始分数。
4. 领袖独立评估接纳：新增成员带来的政治收益，必须与内部利益稀释、矛盾和领导权风险比较。
5. 共同制衡针对真正的强势派系，不能反过来强化最强派系的吸纳能力。
6. 允许有实力和共同利益的独立家族组成新派系；但不强制每个王国都有多个派系。
7. 成员可以因长期利益恶化而退出；退出必须有滞回和冷却，避免每周加入/退出振荡。
8. 不限制派系成员数量或实力上限。单一派系在真实政治条件下仍可以是唯一派系，但不能因为评分饱和或缺少竞争成本而自动吸纳所有家族。
9. 派系模块只做预测和成员关系管理，不直接授予封地、不任命官职、不修改影响力或关系。

---

# 3. 具体施工内容

## Phase A：统一边际收益曲线和个人机会模型

### A1. 增加共享边际收益曲线

在 `BlocBenefitModel` 或独立纯模型类中增加无副作用函数：

```csharp
Diminishing(double x)
{
    x = Clamp(x, 0, 1);
    return 2 * x - x * x;
}
```

数学性质：

- `g(0)=0`，`g(1)=1`。
- 在 `[0,1]` 单调递增。
- 导数 `g'(x)=2-2x` 随实力增加而递减。
- 不出现实力越强、整体收益反而下降。
- 100% 是归一化收益上限，不是派系实力硬上限。

所有输入必须检查 NaN、Infinity 和负数，不能让异常值进入排序或存档。

### A2. 封地机会：集体能力 × 个人需求份额

保留现有 `Demand(holdings)` 档位，不重新发明家族封地需求算法。

对申请家族 `a` 和目标派系成员集合 `M`：

```text
ApplicantShare = PowerSnapshot.Share(a)

MemberSupport =
    Σ [ PowerSnapshot.Share(m) * Support(Relation(a, m)) ]
    for each m in M

EffectiveBlocPower = ApplicantShare + MemberSupport
x = Clamp(EffectiveBlocPower / 100, 0, 1)

CollectiveFiefLeverage = Diminishing(x)

ApplicantDemand = Demand(Holdings(a))
ExistingMemberDemand = Σ Demand(Holdings(m)) for m in M

PersonalDemandShare =
    ApplicantDemand / (ApplicantDemand + ExistingMemberDemand)

FiefOpportunity =
    100 * CollectiveFiefLeverage * PersonalDemandShare
```

要求：

- `EffectiveBlocPower` 使用本周统一的 `ClanPoliticalPowerSnapshot`。
- 申请者自己的实力份额必须计入拟加入后的联盟实力。
- 申请者与现有成员的关系支持度继续影响联盟有效实力。
- 已有成员的封地需求进入竞争分母；不能只计算申请者自己的需求。
- 需求档位使用现有 `Demand`：1.0、0.6、0.3、0.1。
- 结果限制在 0～100。
- 旧 `SupportScale=40` 硬饱和逻辑不能继续导致 40% 左右就完全饱和。
- `Benefit=20` 先作为兼容基线保留；不要同时随意调整所有阈值。如新公式使 20 不再合理，必须提供测试表和日志样本再调整。

该公式表达两个事实：

- 派系实力增加，集体争取封地的能力按凹函数增长。
- 派系内其他成员的未满足封地需求，会稀释申请者自己的预期收益。

### A3. 官职机会：集体政治影响力 × 候选人机会

官职模型必须继续遵守当前边界：

- 只评估已启用的普通官职。
- 不计算 Marshal。
- 必须存在真实空缺。
- 使用 `OfficeRules.GetOfficeLimit`、`HeroOfficeBehavior.GetAssignments` 和 `OfficeRules.IsEligible`。
- 只有统治家族领导的派系，才沿用当前官职政治影响力入口。
- 不调用任命/解任服务，不实际分配官职。

建议公式：

```text
ProjectedBlocPower = ExistingBlocPower + ApplicantShare
BlocOfficeLeverage = Diminishing(Clamp(ProjectedBlocPower / 100, 0, 1))

ApplicantCandidateShare =
    ApplicantEligibleUnassignedHeroes / KingdomEligibleUnassignedHeroes

VacancyRatio = AvailableSlots / OfficeLimit

OfficeOpportunity =
    100
    * BlocOfficeLeverage
    * ApplicantCandidateShare
    * VacancyRatio
    * Support(Relation(applicant, rulingLeader))
```

说明：

- `ApplicantCandidateShare` 的分母已经包含王国中其他家族（包括派系成员）的合资格未任职英雄，已经反映候选人竞争；不得再按派系人数重复除一次。
- 派系实力通过 `BlocOfficeLeverage` 影响争取官职的能力，且边际收益递减。
- 保留当前对 Marshal 的排除和统治家族限制，不得借本次平衡修改官职任命权。
- 区分“官职配置不可用”和“确实没有空缺/候选人”；不能把配置异常伪装成 0 收益。

### A4. 个人净收益与独立状态基线

当前只比较绝对机会分数，必须增加“保持独立”的基线。

对每个申请家族，使用同一份政治实力快照、同一份官职空缺快照和同一组本体资格规则，计算：

- `IndependentFiefOpportunity`：申请者作为独立政治单位的个人封地机会；不包含其他派系成员支持，也没有派系内部需求稀释。
- `IndependentOfficeOpportunity`：按申请者自身政治实力、当前空缺、合资格候选人和其与统治家族的关系，计算独立状态基线；不得假设独立家族完全没有官职机会。
- `IndependentCounterBenefit = 0`：没有联盟时不能凭空获得共同制衡收益。

```text
FiefNet = JoinedFiefOpportunity - IndependentFiefOpportunity
OfficeNet = JoinedOfficeOpportunity - IndependentOfficeOpportunity
CounterNet = CounterBlocOpportunity

JoinNetUtility = Max(FiefNet, OfficeNet, CounterNet)
```

要求：

- 各项使用同一归一化范围 0～100。
- 负净收益保留负值，不能提前截成 0。
- 沿用当前 `Benefit=20` 作为初始加入门槛：`JoinNetUtility >= Benefit` 才具备申请者收益资格。
- 同一申请者评估多个派系时，选择 `JoinNetUtility` 最高的派系，不再先按“封地/官职/制衡”切换全局类别。
- 分数相同时按净收益、关系、理念兼容度和确定性 ID 排序；**不得再以派系原始实力更大作为无条件优势**。
- 所有派系净收益均不足 20 时保持独立；若满足共同创建条件则进入创建候选流程。

### A5. 防止重复计算

- `ClanPoliticalPowerSnapshot` 是唯一实力来源。
- `Demand` 是封地需求来源。
- 官职候选人总数已经包含派系成员，不重复计算成员数惩罚。
- 封地竞争通过 `PersonalDemandShare` 计算，不再额外乘含义相同的成员数系数。
- 不把“机会分数”描述成实际获得封地/官职的概率；它只是加入派系时使用的相对机会评分。

## Phase B：申请者与派系领袖的双边决策

### B1. 申请者意愿

保留现有硬性关系和理念门槛：

- 与领袖关系过低时拒绝。
- 与任何现有成员关系过低时拒绝。
- 与领袖理念兼容度不足时拒绝。
- 与成员存在严重性格冲突时拒绝。
- 性格/政治数据不可用时明确返回 `Unavailable`，不能默认为兼容。

通过硬门槛后，使用 Phase A 的 `JoinNetUtility` 决定是否愿意加入。

### B2. 派系领袖接纳模型

替换当前过于宽松的 `BlocAdmissionWillingnessModel` 逻辑。

当前“申请者实力大于 0 就基本接受”的规则不得保留为最终准入规则。

新增独立纯模型，例如 `BlocLeaderAcceptanceModel`，至少评估：

**新增收益**

- 新成员带来的派系有效政治实力增量。
- 通过边际收益曲线计算的集体收益增量。
- 新成员与派系在共同制衡上的新增价值。
- 新成员与现有成员理念兼容、关系良好所带来的组织稳定价值。

**新增成本**

- 新成员增加的未满足封地需求，对现有成员封地机会的稀释。
- 新成员增加的合资格英雄，对现有成员官职候选机会的稀释。
- 新成员与领袖/成员关系不佳带来的冲突成本。
- 新成员对领袖权威的挑战风险。

```text
LeaderNetUtility =
    MarginalCollectiveBenefit
    + CounterAlignmentGain
    + CompatibilityValue
    - FiefCompetitionCost
    - OfficeCompetitionCost
    - ConflictCost
    - LeadershipRiskCost
```

准入规则：

- 先执行现有关系、理念和资格硬门槛。
- 再计算领袖侧 `LeaderNetUtility`。
- 只有 `LeaderNetUtility >= 0` 才算领袖愿意接纳。
- 申请者愿意且领袖愿意，双方才可以加入。
- 创建派系时，创始领袖和共同创始成员也必须通过双方评估。
- 保留当前 `Risk` / `Trusted` 所表达的领导权风险，但把它作为成本或明确硬门槛，不允许它成为唯一的领袖接纳逻辑。

权重要求：

- 所有收益和成本归一化到 0～100。
- 权重集中定义在 `PoliticalBlocRules` 或专用纯模型常量中，不散落在 Coordinator。
- 不增加 XML/MCM 配置。
- 必须用第 7 节测试矩阵校准权重，证明弱势派系不是永远无法招募、强势派系也不会无成本无限招募。
- 日志必须输出收益、成本和最终净值，不能只输出 Accepted/Rejected。

### B3. 服务边界再次验证

`PoliticalBlocService.TryCreateBloc` 和 `TryJoinBloc` 仍然是唯一成员写入入口。

- 预评估结果不能作为永久授权。
- 写入前必须重新读取当前关系、性格、官职空缺和必要候选输入。
- 写入前重新执行申请者和领袖双方评估。
- 保留现有“无原生调用、日志或事件分发穿插在派系/成员记录写入之间”的写入边界。
- 同一周内已被其他操作吸收的家族不得重复加入。
- 所有拒绝都必须返回稳定 reason code。

---

## Phase C：共同制衡必须针对最强派系

### C1. 现有问题

当前 `CounterBlocAlignmentModel` 遍历所有其他派系，可能奖励加入一个已经很强的派系，只因为它与申请者共同反对另一个较弱派系。

本次共同制衡的目标必须改为：

**王国中形成支配压力的最强派系。**

### C2. 新制衡计算要求

对申请者 `a` 和目标派系 `B`：

1. 找到当前王国实力最高的派系 `DominantBloc`。
2. 如果 `B` 本身就是 `DominantBloc`，则 `CounterNet=0`；不得把加入最强派系记为“制衡最强派系”。
3. 评估申请者与最强派系是否存在实际敌意。
4. 评估目标派系现有成员与最强派系是否存在实际敌意。
5. 只有双方对同一个最强派系具有共同反对关系，才产生制衡收益。
6. 制衡收益随最强派系的支配压力提高而增加。
7. 制衡收益同时考虑目标联盟的可行实力：太弱而无法形成实际制衡的联盟不能获得满额收益。
8. 目标联盟接近或超过最强派系后，额外制衡收益应逐渐降低；不能把制衡分数变成新的无限扩张来源。

可采用以下可测试结构：

```text
SharedOpposition =
    Min(ApplicantHostilityToDominant, TargetBlocHostilityToDominant)

DominancePressure =
    根据最强派系实力和它与次强政治力量的差距计算，范围 0..1

CoalitionViability =
    根据申请者 + 目标派系的拟加入实力相对于 DominantBloc 的比例计算，范围 0..1

CounterOpportunity =
    100 * SharedOpposition * DominancePressure * CoalitionViability
```

`DominancePressure` 和 `CoalitionViability` 必须是独立纯函数并覆盖边界测试。不得遍历任意敌对派系累计多份制衡收益；同一申请者对同一目标派系每轮只取针对最强派系的一份制衡结果。

### C3. 必须覆盖的方向性测试

- 申请者和目标派系共同反对最强派系：可以获得制衡收益。
- 申请者和目标派系共同反对一个弱小派系，但目标本身是最强派系：制衡收益为 0。
- 目标派系就是最强派系：制衡收益为 0。
- 申请者反对最强派系、目标派系不反对：制衡收益为 0。
- 目标派系反对最强派系、申请者不反对：制衡收益为 0。
- 目标联盟太弱，不能形成有效制衡：收益受到限制。
- 目标联盟已经成为新的最强派系：不再继续获得针对旧最强派系的无限制制衡收益。

---

## Phase D：独立家族组建竞争派系的机会

### D1. 保留普通创建路径

现有普通 Founder 条件仍作为常规创建路径：

- Tier >= 4
- Influence > 1000
- 至少拥有一个城镇或城堡

不要直接删除现有条件，也不要把每个独立家族都变成 Founder。

### D2. 增加“反制强势派系的共同创建”路径

解决当前瓦兰迪亚、斯特吉亚等王国只有一个 Founder，导致所有 AI 家族最终被同一个派系吸纳的问题。

新增 pair-based counter-founding：

- 两个不同的独立 AI 家族可以组成候选创始联盟。
- 两者都必须符合基本派系成员资格。
- 必须通过相互关系和理念兼容硬门槛。
- 必须有足够的合计政治实力，不能创建毫无政治影响力的空壳派系。
- 当王国已有明显强势派系时，候选创始联盟必须共同反对该最强派系，并通过 Phase C 的制衡可行性评估。
- 双方都必须通过申请者/创始领袖的双边意愿评估。
- 继续受 `MaxBlocCount=4` 约束。
- 新派系创建后，成员记录仍由 `PoliticalBlocService.TryCreateBloc` 原子写入。

普通创建与反制共同创建应当是两条明确路径，日志中能区分原因。

不得只把 `Tier` 或 `Influence` 阈值随意降低到很小的数字。新路径的核心是“两家族联合后的实力、关系、理念和共同政治目标”，而不是单一家族等级。

### D3. 防止同一周的顺序偏差

当前 `Run` 先处理 Founder，再按家族 ID 顺序让独立家族加入派系；可能在一个周评估中由第一个派系连续吸纳所有成员。

修改为有限、确定性的迭代决策：

1. 保留本周统一政治实力快照。
2. 处理已有成员的留存/退出评估。
3. 运行普通 Founder 创建。
4. 对剩余独立家族评估反制共同创建。
5. 评估独立家族加入现有派系的个人净收益和领袖接纳意愿。
6. 每次成功创建或加入后，更新派系成员视图，并重新检查是否出现新的强势派系及可行反制联盟。
7. 在没有可执行的创建/加入操作时结束本周评估。
8. 循环必须有明确上界：每次成功操作至少减少一个独立家族，派系数量又受 `MaxBlocCount` 限制；不得出现无限循环。

顺序必须确定性，不能依赖 Dictionary/HashSet 的偶然枚举顺序。

**不强制创建第二个派系。** 如果没有两个家族愿意合作、没有足够实力或没有共同政治目标，一个派系仍然可以是合理结果。

---

## Phase E：成员留存、退出与冷却

### E1. 当前逻辑的缺口

当前派系成员只会因客观失效而被清理，不会因为长期利益恶化而主动退出。

增加每周留存评估，使用与加入相同的收益模型，避免“加入时按一套公式、留下时按另一套公式”。

### E2. 留存评估

对现有成员：

- 计算该成员继续留在当前派系的个人收益。
- 计算其退出后保持独立的收益。
- 如果留存收益长期低于独立收益，并且没有足够的共同制衡价值，则累计不满周数。
- 如果留存收益恢复，清零连续不满计数。
- 达到最低成员期限前，不因普通短期利益波动退出。
- 只有连续多个周评估都不利时才退出。

初始内部参数建议：

```text
MinimumMembershipWeeks = 4
UnprofitableWeeksBeforeExit = 2
RejoinCooldownWeeks = 4
```

这些是本阶段初始测试值，必须集中定义并通过运行样本校准，不得散落在业务代码中。

### E3. 退出行为

- 普通成员自愿退出：只移除该成员的 membership row。
- 如果移除后派系不足两个成员：沿用现有规则解散派系。
- 领袖主动退出：沿用当前 `TryRemoveMember` 的安全语义解散派系；本阶段不新增领袖继承/选举机制。
- 因家族灭亡、王国变化、雇佣兵身份等客观原因退出：继续沿用现有 `Validate` 清理，不计入自愿退出冷却。
- 自愿退出的家族进入冷却期，冷却期间不得重新加入或立即创建新派系。
- 冷却结束后重新参加正常评估。
- 同一周退出的家族不得在同一周重新加入另一个派系。
- 不随机踢出成员，不为制造多个派系而强制退出。

### E4. 存档兼容方案

如实现连续不满周数和退出冷却，必须向后兼容：

1. `SaveableTypeDefiner` ID `2026121301` 保持不变。
2. `PoliticalBlocRecord` class ID `1` 保持不变。
3. `PoliticalBlocMembershipRecord` class ID `2` 保持不变。
4. `PoliticalBlocMembershipRecord` 现有字段 `[SaveableField(1..3)]` 保持不变；如需计数器，只能追加新字段 ID `4`、`5`。
5. 如需独立冷却记录，新增 `PoliticalBlocCooldownRecord`，使用新的 class ID `3`；字段只存稳定字符串 ID 和周数，不保存 `Clan`/`Kingdom` 对象引用。
6. 在 `PoliticalBlocSaveDefiner` 中追加 `List<PoliticalBlocCooldownRecord>` 容器定义。
7. 新增 SyncData key，例如 `ModifiedPolitics.PoliticalBloc.Cooldowns.v1`；旧存档没有该 key 时必须初始化为空列表。
8. 现有四个 SyncData key 原样保留。
9. 不更改 `LastProcessedWeek` 的一次/周语义。
10. 更新反射测试，验证旧存档缺少新 key 时可以正常加载，且旧 class ID/field ID 不变。

如果发现不需要持久化冷却记录即可实现同等防振荡效果，应先说明替代方案；不能为了减少代码而让读档后冷却失效。

---

# 4. 推荐代码组织

保持现有领域优先目录，不要为了命名美观移动现有文件。

```text
ModifiedPolitics/ModifiedPolitics/PoliticalBloc/
  Models/
    BlocBenefitModel.cs                 # 边际曲线、封地/官职机会
    BlocJoinWillingnessModel.cs         # 申请者个人收益/加入意愿
    BlocLeaderAcceptanceModel.cs        # 新增：领袖接纳收益/成本
    CounterBlocAlignmentModel.cs        # 可独立文件，也可保留在 BlocBenefitModel
    BlocFounderWillingnessModel.cs      # 新增：共同创建评估
    BlocMembershipStabilityModel.cs     # 新增：留存/退出评估
  Domain/
    BlocDecisionResult.cs               # 临时决策证据
    PoliticalBlocRecord.cs              # 只追加兼容字段
    PoliticalBlocCooldownRecord.cs      # 如确需冷却存档
  Services/
    PoliticalBlocService.cs             # 唯一持久状态写入者
  Coordinators/
    PoliticalBlocAiCoordinator.cs       # 只编排，不堆叠公式
  Behaviors/
    PoliticalBlocBehavior.cs            # Campaign 生命周期与周评估入口
  Diagnostics/
    PoliticalBlocDiagnostics.cs         # 决策/成本/退出诊断
  Persistence/
    PoliticalBlocSaveDefiner.cs         # 追加兼容类型
```

职责边界：

- `Model`：纯计算，不改游戏状态。
- `Coordinator`：收集快照、调用模型、决定工作顺序。
- `Service`：唯一写入派系和成员记录。
- `Behavior`：Campaign 事件和存档入口。
- `Diagnostics`：只观察和记录，不执行重试、不改变业务结果。

不要把公式全部塞进 `PoliticalBlocAiCoordinator`，也不要在 Diagnostics 中重新计算业务分数。

---

# 5. 日志与本地化要求

保留第一阶段已实现的 `[王国派系]` 日志分类、全图评估诊断和状态变化去重。不得为了本次平衡调整把日志退回仅玩家王国。

新增/调整日志至少覆盖：

| 场景 | 必须记录 |
|---|---|
| 候选加入评估 | 王国、申请家族、目标领袖、申请者净收益、独立基线、收益分项 |
| 领袖接纳评估 | 当前/加入后派系实力、边际集体收益、封地成本、官职成本、冲突成本、领导权风险、净值、结果 |
| 共同制衡 | 最强派系、目标派系、共同敌意、支配压力、联盟可行性、最终制衡分 |
| 共同创建 | 两个创始家族、双方意愿、合计实力、制衡目标、创建/拒绝原因 |
| 留存评估 | 当前成员、加入时间、留存收益、独立收益、连续不利周数 |
| 自愿退出 | 退出家族、原派系领袖、退出原因、冷却截止周 |
| 冷却拒绝 | 家族、剩余冷却周数 |

要求：

- 高频候选详细数据使用 Debug；成功创建/加入/退出使用适当的 Info。
- 对同一王国、家族、派系和相同决策状态去重；不要按每次函数调用重复打印。
- 保留稳定英文 reason code，方便自动化测试。
- 所有新玩家可见/可筛选消息必须使用 `TextObject` 和本地化 ID。
- 同步更新 `ModifiedPolitics/ModifiedPolitics/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml`。
- 检查每个本地化模板的占位符与 C# 完全一致。
- 日志中使用家族、王国显示名称；不要把内部 StringId 当作主要身份。
- 不要记录每帧、每日或每次重复评分的完整日志。

---

# 6. 不得破坏的兼容性与业务边界

1. 不修改 `ClanPoliticalPowerSnapshot` 的 60/30/10 权重和统一分母。
2. 玩家家族仍参与政治实力分母，但不参与 AI 派系成员操作。
3. 不改变本体封地分配、投票和君主裁决的真实执行。
4. 不改变 `HeroOfficeBehavior` 的任命、解任、官职上限和实际候选资格。
5. 不把 Marshal 加入派系官职机会模型。
6. 不直接修改家族关系、影响力、封地所有权或官职记录。
7. 不改变 `PoliticalBlocBehavior` 一次/周处理保护。
8. 不改变现有 SaveableTypeDefiner ID、已存在 class ID、已存在 field ID 和 SyncData key。
9. 不删除或重建有冲突/无法解析的存档记录；继续保留当前隔离策略。
10. 不引入跨模块循环依赖、静态 Campaign 状态或全局可变 Clan/Kingdom 引用。
11. 不因为派系成员变动而重建或重复注册 CampaignBehavior。
12. 不将当前 `MaxBlocCount=4` 改成成员数量/实力上限；本次保留派系数量上限。

---

# 7. 测试与验收

## 7.1 纯模型测试

扩展 `ModifiedPolitics/tests/Test-PoliticalBloc.ps1`，继续使用 PowerShell 7 对生产 Debug DLL 做反射测试。

### 边际收益曲线

对 `g(x)=2x-x²` 至少验证：

| x | 预期 g(x) |
|---:|---:|
| 0.00 | 0.0000 |
| 0.25 | 0.4375 |
| 0.50 | 0.7500 |
| 0.75 | 0.9375 |
| 1.00 | 1.0000 |

并验证：

- 单调不减。
- 每个等宽区间的增量递减。
- 负值、NaN、Infinity 被安全拒绝或按明确规则处理。
- 结果永远在 0～1。

### 封地收益

必须覆盖：

1. 固定成员、固定关系和需求时，派系有效实力越高，集体封地能力越高。
2. 相同实力下，其他成员未满足封地需求越高，申请者个人封地净收益越低。
3. 其他成员已有更多封地、需求较低时，申请者个人需求份额相应提高。
4. 申请者与成员关系恶化时，有效实力和收益降低。
5. 申请者自己的政治实力计入拟加入后的派系实力。
6. 派系实力达到高位后，新增实力的收益增量明显小于低实力区间。
7. 公式没有 40% 之类的过早硬饱和。
8. 所有输出在 0～100。

### 官职收益

必须覆盖：

- 派系实力增加，官职政治影响力提高但边际增量递减。
- 无空缺时为 0。
- 没有合资格未任职英雄时为 0。
- 非统治家族领袖仍按当前规则没有该类官职机会。
- Marshal 不参与计算。
- 候选人总数包含王国所有家族，不能再重复施加成员人数惩罚。
- Office 配置不可用与真实零机会必须区分。

### 申请者净收益

必须覆盖：

- 加入派系 A 的净收益高于 B 时选择 A，即使 B 原始实力更强。
- 加入 B 的净收益高于 A 时选择 B。
- 所有派系净收益均不足 20 时保持独立。
- 独立基线不能被默认为 0。
- 不再因同分而无条件偏向原始实力更大的派系。
- 冷却中的家族不能加入或创建派系。

### 领袖接纳

必须覆盖：

- 新成员带来的边际政治收益高、竞争成本低时，领袖可接纳。
- 大派系的边际收益很小、内部需求竞争成本很高时，领袖拒绝。
- 新成员与多个现有成员存在关系/理念冲突时，不能只看与领袖的关系。
- 申请者通过不代表领袖必然通过。
- 双方都通过才允许服务写入。
- 保留领导权风险测试。

### 共同制衡

覆盖 Phase C 的全部方向性案例，尤其是：

- 不能奖励加入最强派系去对抗较弱派系。
- 必须共同反对同一个最强派系。
- 共同敌意缺失时制衡分为 0。
- 目标联盟过弱或已成为最强派系时不能获得不合理的制衡奖励。

### 创建、退出和冷却

覆盖：

- 普通 Founder 路径继续工作。
- 两个不满足单体 Founder 条件的家族，在共同政治利益和联合实力满足条件时可以共同创建。
- 不满足共同意愿/实力/敌意要求时不创建。
- 派系数量达到 4 时不创建第五个。
- 不强制每个王国创建两个派系。
- 最低成员期限内不因普通短期波动退出。
- 连续不利达到门槛后成员可退出。
- 留存收益恢复后不再累计不利周数。
- 自愿退出后冷却生效。
- 客观失效清理不误记为自愿退出。
- 领袖退出继续沿用当前安全解散行为。
- 每次成功操作减少独立家族或派系成员，迭代过程有界。

## 7.2 存档兼容测试

更新现有测试中的 schema 断言：

- SaveableTypeDefiner ID 仍为 `2026121301`。
- `PoliticalBlocRecord` class ID 仍为 1。
- `PoliticalBlocMembershipRecord` class ID 仍为 2。
- 旧 field ID 1～3 不变。
- 新字段只能追加。
- 如新增 cooldown 类型，其 class ID 为 3。
- 旧存档缺少新 SyncData key 时，加载为空冷却列表。
- 旧派系和成员记录仍能读取。
- 重复成员、重复领袖和隔离记录仍保持当前防冲突语义。

反射测试只能证明结构和模拟 IDataStore 行为，不能声称替代 Bannerlord 原生真实存档读写。必须在游戏中另做真实保存/加载验证。

## 7.3 服务和流程测试

- `TryCreateBloc` 仍是创建唯一写入入口。
- `TryJoinBloc` 仍是加入唯一写入入口。
- 新增退出/冷却也必须经过 `PoliticalBlocService`。
- 不得出现 Coordinator 直接修改 `_blocs`、`_memberships` 或 cooldown list。
- 写入前重新评估，不能使用陈旧决策 DTO 授权。
- 一次成功加入不能产生重复 membership row。
- 服务拒绝不能留下半成品派系或成员记录。

## 7.4 编译和静态检查

至少执行：

```powershell
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj --no-restore -c Debug
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj --no-restore -c Release
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-PoliticalBloc.ps1
```

如果测试脚本自动加载 Debug DLL，必须先成功生成 Debug 输出。

编译若因本机 Bannerlord DLL 路径、依赖缺失或环境问题阻塞，必须报告 `BLOCKED` 和具体原因，不能写成 PASS。

## 7.5 游戏内回归场景

使用当前真实存档和新建测试存档分别观察：

| 场景 | 必须验证 |
|---|---|
| 瓦兰迪亚 | 玩家戴·科万始终不加入 AI 派系；戴·梅罗克作为国王家族正确识别；国王派系不能仅凭高实力无成本吸纳全部 AI 家族 |
| 斯特吉亚 | 只有一个普通 Founder 时，其他独立家族仍可在满足共同利益时组成反制联盟；不满足条件时允许单一派系保留 |
| 阿塞莱 | 已有多个派系能够根据个人净收益竞争成员，不因统一排序而被强制合并 |
| 北帝国 | 多个实力接近的强势家族能够维持各自组织，成员选择考虑内部竞争 |
| 南帝国 | 大派系扩张时，领袖接纳成本和成员个人收益都能产生约束 |
| 巴旦尼亚 | 共同制衡不再把加入最强派系错误记为制衡收益 |
| 读档 | 派系、成员、退出计数和冷却状态正确恢复 |
| 长期运行 | 至少观察 10、25、50 个游戏周，检查派系扩张、成员退出、重新加入和分裂是否振荡 |

长期测试不要求每个王国必须产生两个或三个派系。验收重点是：

- 大派系有更强整体政治能力，但边际收益递减。
- 成员个人收益受到内部资源竞争影响。
- 领袖可以基于成本拒绝新成员。
- 小派系在合理条件下有竞争机会。
- 共同制衡方向正确。
- 成员可以在长期利益恶化时退出。
- 不存在所有家族仅因派系规模大就自动加入的系统性正反馈。
- 单一派系仍可在确有共同利益、没有有效竞争联盟时自然存在。

---

# 8. 交付要求

Codex 必须一次完成本方案所有已列阶段；Phase A～E 是实施和验证分段，不是只做其中一部分的授权。

完成后输出：

1. 修改文件清单及每个文件的职责变化。
2. 新增/修改的公式、变量定义、归一化范围和阈值。
3. 对当前日志中瓦兰迪亚、斯特吉亚、阿塞莱、北帝国、南帝国、巴旦尼亚现象的回归解释。
4. Debug 编译结果。
5. Release 编译结果。
6. `Test-PoliticalBloc.ps1` 结果。
7. 存档 schema 兼容检查结果。
8. 仍需真实游戏验证的项目，明确标记 `BLOCKED`，不能用单元测试冒充。
9. `git diff --check` 和完整 diff 审查结果。
10. 最终 HEAD SHA。

状态只能使用：

- `PASS`：实际执行并通过。
- `FAIL`：实际执行且失败。
- `BLOCKED`：因环境或缺少游戏内证据无法执行，并说明原因。

不得声称没有运行的测试已经通过。不得部署、提交或推送。

---

# 9. 最终设计验收标准

本次不是要把每个国家固定成多个派系，而是让派系竞争由真实政治利益决定：

- 派系越强，整体争取封地和官职的能力越强，但收益增量越小。
- 派系成员越多、内部未满足需求越高，单个家族的个人预期收益越容易被稀释。
- 申请者会比较加入不同派系和保持独立的净收益。
- 领袖会比较新增成员带来的边际集体收益和内部成本。
- 共同制衡奖励真正联合对抗强势派系的联盟。
- 两个有共同利益的独立家族有机会创建新派系，不再完全依赖单个高等级、高影响力家族。
- 成员长期得不到合理利益时可以退出，但有最低期限、持续不利判断和重新加入冷却。
- 不使用固定成员数/实力上限，不强制最低派系数量，不随机踢人。
- 所有机制在旧存档上向后兼容。

**最重要的判断：派系整体利益最大化与家族个人利益最大化并不相同。** 只有把这种差异真实地纳入申请者、领袖和成员留存决策，才能自然限制单一派系的无条件扩张。
