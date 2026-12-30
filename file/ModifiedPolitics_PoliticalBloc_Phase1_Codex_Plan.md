# ModifiedPolitics 动态政治集团（Political Bloc）施工方案

## Phase 1：持久化组织、创建、加入与双向接纳

-   **目标仓库**：`GuihuaZhou/bannerlord`
-   **方案基准分支**：`main`
-   **方案基准 HEAD**：`45417239c3930565c38dc4ee2bb78d22643becd8`
-   **基准提交**：`fix(ModifiedPolitics): log worldwide siege hearth losses with natural language messages`
-   **基准提交时间**：2026-12-13 05:03:33 UTC
-   **目标模块**：`ModifiedPolitics`
-   **目标项目**：`ModifiedPolitics/ModifiedPolitics/ModifiedPolitics.csproj`
-   **施工工作目录**：`D:\workspace\bannerlord`
-   **文档用途**：直接交给 Codex 执行。本文只授权 Phase 1，不授权
    UI、封地投票改造、官职投票改造或后续政治功能。

------------------------------------------------------------------------

# 0. 给 Codex 的最高优先级执行要求

本方案必须与仓库根目录 `AGENTS.md`
一起执行。`AGENTS.md`、当前本地源码、当前 Git
状态和用户在本轮对话中明确确认的规则具有最高优先级。

## 0.1 施工前必须完成的 Preflight

1.  进入 `D:\workspace\bannerlord`。

2.  执行并记录：

    ``` powershell
    git status --short
    git branch --show-current
    git rev-parse HEAD
    git log -1 --oneline
    ```

3.  远端方案基准 HEAD 是
    `45417239c3930565c38dc4ee2bb78d22643becd8`。本地若比它更新，以本地当前代码为准；若本地落后或有分叉，先报告差异，不要强行回退或覆盖。

4.  重新读取根目录 `AGENTS.md`。本次远端审查没有发现
    `ModifiedPolitics/AGENTS.md`、`ModifiedPolitics/ModifiedPolitics/AGENTS.md`
    或目标业务子目录的额外 `AGENTS.md`；但 Codex
    必须以本地文件系统重新确认。

5.  检查 `ModifiedPolitics/ModifiedPolitics/`
    中当前实际目录、类名和引用点。不要依据旧方案、旧提交标题或本文件中的示例路径推断实现已存在。

6.  检查所有 `SaveableTypeDefiner` 的 base ID、class ID、container
    registration，以及所有 `SyncData`
    key。检查范围必须覆盖整个仓库，而不只是 ModifiedPolitics。

7.  检查 `Main.cs`
    当前注册顺序、`SubModule.xml`、csproj、现有日志和本地化资源。

8.  先汇报 Preflight
    结果、将要新增/修改的文件、存档方案和验证方案，再开始编辑。

9.  不覆盖、不清理、不格式化与本任务无关的用户未提交文件。

## 0.2 明确禁止事项

-   不得修改
    `ModifiedArmy`、`ModifiedDiplomacy`、`ModifiedFamily`、`ModifiedTroops`
    的运行时代码。
-   不得新增或修改跨模块依赖。
-   不得自动 commit、push、部署或重写 Git 历史。
-   不得修改现有 SaveableTypeDefiner 的 base ID、class ID、字段 ID、现有
    `SyncData` key。
-   不得修改封地分配的投票、申请、计费、结算、关系变化流程。
-   不得修改 HeroOffices 的任命、解任、元帅决议或 AI 申请流程。
-   不得修改本体 KingdomDecision、KingdomElection 或 Harmony 拦截。
-   不得引入
    WarTendency、WarPotential、WarDisposition、战争倾向、战争潜力或
    PoliticalDistance。
-   不得创建固定类型的王党、大贵族派、小贵族派、地域派、文化派；派系类型只允许由成员实际构成自然呈现，不在数据模型中预设。
-   不得将 Clan Influence 合并为一个可由 Leader 任意支配的派系资源池。
-   不得用一个综合总分决定加入/接纳。必须使用**链式硬判断 +
    独立局部评分/收益判断**。
-   不得因成员 Tier、Influence 或 Fiefs
    不足而拒绝普通成员加入；这些限制只适用于新建派系的 Leader。
-   不得因为 Leader 当前 Influence 低于 1000
    或暂时失去封地，就自动剥夺已经建立的派系领导权。
-   不得复制 `code/PoliticalBloc/` 中的 UI 原型、硬编码 50/30
    影响力成本或 TODO 逻辑。
-   不得声称游戏运行、存档往返或长期平衡测试通过，除非实际执行并留下证据。

------------------------------------------------------------------------

# 1. 当前 Git 基线审查结论

以下结论基于远端 `main` 的 HEAD
`45417239c3930565c38dc4ee2bb78d22643becd8`。Codex
仍须对本地最新代码复核。

## 1.1 目前生产模块中尚无 Political Bloc 实现

当前 `ModifiedPolitics/ModifiedPolitics/` 下未发现已投入生产的 Political
Bloc 数据模型、Behavior、Service、AI Coordinator 或存档记录。

仓库中存在以下历史材料，但它们不是当前可直接执行的生产实现：

  --------------------------------------------------------------------------------------------------------------------------
  路径                                                    性质                    施工要求
  ------------------------------------------------------- ----------------------- ------------------------------------------
  `file/Bannerlord_Bloc_Design_Consensus_最新修订版.md`   早期设计共识文档        仅供追溯历史，不得覆盖本轮明确确认的规则

  `code/Political_Bloc.log`                               早期讨论记录            仅供参考，不作为当前实现规范

  `code/PoliticalBloc/KingdomPoliticalBlocVM.cs`          旧 UI 原型              不复制到生产模块

  `code/PoliticalBloc/KingdomClanVMMixin.cs`              旧 UI 原型              不复制到生产模块
  --------------------------------------------------------------------------------------------------------------------------

旧设计材料中存在与当前决定冲突的
`WarTendency`、`WarPotential`、`PoliticalDistance`、开局自动王党等内容。**这些内容已被本轮用户明确否定或替换，禁止实现。**

旧 UI 原型中的 `InviteCost = 50`、`SupportCost = 30`
是未完成实验值，不是当前成本设计。Phase 1 不扣除 Clan Influence。

## 1.2 当前模块入口

生产入口：

-   `ModifiedPolitics/ModifiedPolitics/Main.cs`
-   `ModifiedPolitics/SubModule.xml`
-   `ModifiedPolitics/ModifiedPolitics/ModifiedPolitics.csproj`

当前 `Main.OnGameStart()` 在 Campaign 下注册多个 Behavior，包括：

-   `SettlementPopulationBehavior`
-   `SettlementAllocationBehavior`
-   `HeroOfficeBehavior`
-   `ClanDevelopmentBehavior`
-   `WarDispositionManager`
-   其他现有 Behavior

Phase 1 只需在当前 Campaign Behavior 注册流程中新增一个
`PoliticalBlocBehavior`。不要改变其他 Behavior 的注册顺序或行为，除非
Codex 证明存在必要依赖并在报告中说明。

当前 `SubModule.xml` 的必需依赖是
`ModifiedArmy`。本任务不新增依赖、不修改依赖版本。

当前 csproj 已使用 SDK 默认 C# 文件包含方式，并复制
`ModuleData/**/*`。新增 C# 文件通常无需显式加入 Compile
项；新增本地化资源直接修改现有中文 XML 即可。仍需检查本地 csproj
实际内容。

## 1.3 现有政治合作模型

关键文件：

-   `ModifiedPolitics/ModifiedPolitics/ClanCooperation/Models/ClanPoliticalPowerSnapshot.cs`
-   `ModifiedPolitics/ModifiedPolitics/ClanCooperation/Models/ClanCooperationModel.cs`
-   `ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Models/SettlementAllocationModel.cs`
-   `ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Models/SettlementCooperationVoteModel.cs`
-   `ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Behaviors/SettlementAllocationBehavior.cs`
-   `ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Coordinators/SettlementAllocationCoordinator.cs`

`ClanPoliticalPowerSnapshot` 当前已有： - 经济价值权重 60%； - Clan
Influence 权重 30%； - 成年贵族人数权重 10%； - `Capture(...)`； -
`Share(clan, recipient)`； - `Mean(projected)`； -
`Relative(clan, recipient)`； - `GetInputs(clan)`。

**必须复用这套政治实力口径，不得复制另一套 60/30/10 公式。**

但当前 `Capture(...)`
是封地分配场景快照：它会排除目标封地，并允许将目标封地价值投影给某个
recipient。派系系统评估的是当前王国政治实力，不能伪造一个目标封地来调用。

因此需要在保持旧方法语义不变的前提下，为 `ClanPoliticalPowerSnapshot`
增加一个清晰的当前状态入口，例如：

``` csharp
CaptureCurrent(
    IEnumerable<Clan> clans,
    Func<Settlement, float> evaluateEconomy)
```

该入口捕获当前所有合法封地，不排除目标、不投影新封地。可在内部复用原有行构造逻辑，但不得改变现有
`Capture(...)`、`Share(...)`、`Relative(...)` 的既有封地分配语义。

### Share 与 Relative 的重要区别

-   `Share(clan)` 是该 Clan 在快照内的加权政治实力份额，适合累加成 Bloc
    的总份额。
-   `Relative(clan)` 是 `Share / kingdom mean`，表示相对王国平均 Clan
    的倍数。
-   **不能把多个 Clan 的 Relative 相加后称为"王国百分比"。**
-   `BlocPoliticalPowerShare` 应使用所有成员 `Share` 的总和。
-   `Relative` 只用于比较单个 Clan 相对王国平均实力的倍数。
-   快照必须以目标 Kingdom 的全部合格贵族 Clan
    构造，不能只传入派系成员，否则分母失去意义。

经济估值必须复用现有实现，不得复制公式。当前封地分配估值入口位于：

`ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Models/SettlementClaimValueModel.cs`

当前 `CalculateSettlementEconomicValue(Settlement)`
会根据城镇/城堡、繁荣度、附属村庄等计算经济价值。新模型可通过委托调用该现有方法；如果
Codex 认为依赖方向不合适，先提出最小重构建议，不得复制一份估值公式。

## 1.4 当前封地分配不能等同于长期派系

`SettlementCooperationVoteModel`
的合作是一次封地分配决议中的计算过程。它使用每个 Clan 自己的 Influence
计算自己的投票承诺，最终结算才扣除各自资源。

它不是长期联盟，也不保存派系关系。

Phase 1
不得把当前一次封地合作意向直接持久化为派系成员关系；也不得因为两个 Clan
在某次封地投票中互相支持就自动加入派系。

后续阶段再把 Bloc 成员关系接入封地投票协调。

## 1.5 Clan 与 Hero 关系 API 的真实情况

本体确实同时存在 Hero↔Hero 关系和 Clan↔Clan 聚合关系。

相关反编译文件： - `code/Hero.cs` - `code/CharacterRelationManager.cs` -
`code/FactionManager.cs` - `code/HeroHelper.cs`

本体的 Hero 关系底层包括
`CharacterRelationManager.GetHeroRelation(...)`、`Hero.GetBaseHeroRelation(...)`
等接口。

本体还提供：

``` csharp
FactionManager.GetRelationBetweenClans(clan1, clan2)
```

当前反编译实现会： 1. 遍历双方 `AliveLords`； 2. 只纳入达到成年年龄的
Hero； 3. 读取 Hero 之间的基础关系； 4. 对双方 Clan Leader
关系额外加权，Leader-Leader 组合还会进一步提高权重； 5.
返回加权平均整数关系。

**Bloc 的关系判断统一使用 `FactionManager.GetRelationBetweenClans()`。**
不得自行取两个 Clan Leader 的 Hero relation 替代 Clan
relation，也不得重新实现一个 Clan 关系聚合算法。

## 1.6 Native Trait Helper 的实际语义

`code/HeroHelper.cs` 当前存在：

``` csharp
HeroHelper.NPCPoliticalDifferencesWithNPC(Hero firstNPC, Hero secondNPC)
HeroHelper.NPCPersonalityClashWithNPC(Hero firstNPC, Hero secondNPC)
```

实际语义：

-   `NPCPoliticalDifferencesWithNPC` 返回 bool。它比较双方
    `Egalitarian`、`Oligarchic`、`Authoritarian` 三项 Trait
    是否处于正向（`> 0`）状态；它不是连续差值，也不比较 Trait
    的具体数值差。
-   `NPCPersonalityClashWithNPC` 返回 int 原始冲突值。它遍历本体
    `DefaultTraits.Personality` 的部分 Trait，并额外处理
    `Generosity`、`Honor`，最后乘以 5。
-   不得假设该 int 是 0--60 百分制，不得将其当作现成的 0--100 分数。
-   Bloc 兼容性只比较 Clan Leader 的 Hero Trait；关系仍然使用 Clan
    聚合关系。
-   本轮不使用 `TraitHarmony` 作为替代的 Clan relation，也不把 Trait
    差异升级成 PoliticalDistance。

## 1.7 当前 HeroOffices 的权限边界

关键文件： -
`ModifiedPolitics/ModifiedPolitics/HeroOffices/Behaviors/HeroOfficeBehavior.cs` -
`ModifiedPolitics/ModifiedPolitics/HeroOffices/Services/OfficeAppointmentService.cs` -
`ModifiedPolitics/ModifiedPolitics/HeroOffices/Models/OfficeRules.cs` -
`ModifiedPolitics/ModifiedPolitics/HeroOffices/Domain/OfficeType.cs` -
`ModifiedPolitics/ModifiedPolitics/HeroOffices/Domain/OfficeAssignment.cs` -
`ModifiedPolitics/ModifiedPolitics/HeroOffices/Decisions/MarshalOfficeDecision.cs`

当前接口包括： - `HeroOfficeBehavior.Current.GetOfficeCount(clan)` -
`HeroOfficeBehavior.Current.GetAssignments(kingdom, officeType)` -
`HeroOfficeBehavior.Current.GetAssignment(hero)` -
`OfficeRules.GetOfficeLimit(kingdom, officeType)` -
`OfficeRules.IsEligible(hero, kingdom, officeType)`

权限边界： - `OfficeAppointmentService.TryAppoint(...)` 明确要求
`appointer == kingdom.Leader`。 -
普通官职不能由普通大贵族/小贵族派系领袖直接任命。 - Marshal
通过王国决议，不得把它伪装成普通直接任命。 - `OfficeRules.IsEligible`
已包含不同官职的资格条件；新模型必须调用它，不得复制其资格规则。

Phase 1 只把官职空缺作为**潜在机会**评估，不修改任命权，不保证官职兑现。

## 1.8 当前日志基础设施

使用：

`ModifiedPolitics/ModifiedPolitics/Utils/ModLogger.cs`

命名空间：`ModifiedPolitics.Tool`

现有等级： - `Debug` / `FileDebug` - `Info` / `FileInfo` - `Notice` -
`Warn` / `FileWarn` - `Error` / `FileError`

不得新造 Logger，不得改全局日志等级。详细评分使用
`FileDebug`；实际创建、加入、退出等状态变化使用合适等级。按照根目录
`AGENTS.md` 的规则，只对玩家当前 Kingdom 输出逐 Clan 的诊断；玩家没有
Kingdom 时抑制逐实体日志。日志必须使用可读 Clan/Kingdom 名称，内部
StringId 只能作为辅助诊断字段。

------------------------------------------------------------------------

# 2. Phase 1 目标、边界与交付定义

## 2.1 本阶段目标

实现一个真实、可持久化、由 AI 双向决策驱动的 Kingdom 内部 Political Bloc
组织系统，完成：

1.  Bloc 数据模型和唯一状态所有者；
2.  存档与旧档兼容；
3.  Leader 创建资格；
4.  真实创始成员邀请/接受机制；
5.  独立 Clan 的加入意愿；
6.  Leader 的接纳意愿；
7.  AI 每周创建、邀请、加入评估；
8.  基本无效成员清理；
9.  可解释的链式诊断；
10. 纯模型测试、编译和静态验收。

## 2.2 本阶段不做

-   玩家 UI、派系页面、邀请弹窗、手动加入/退出按钮；
-   派系投票协调、封地投票协调；
-   派系对王国政策、外交、战争决策的实际投票影响；
-   官职任命、元帅投票改造；
-   自愿退出、AI 驱逐、派系分裂、完整领袖继任机制；
-   内战、政变、派系任务、派系声望；
-   持久化政治倾向、PoliticalAffinity、PoliticalDistance、ClanPoliticalDemand、BlocSatisfaction；
-   战争倾向、战争潜力；
-   预先指定派系类型或自动王党。

本阶段的"封地/官职/反制敌对派系"只用于评估加入动机，不改变本体和 Mod
实际政治流程。真实兑现机制属于后续阶段。

## 2.3 交付验收定义

只有同时满足以下条件，Phase 1 才能报告完成： - Debug build 通过； -
新增纯模型测试通过； - `git diff --check` 通过； - 存档字段/类型
ID/SyncData key 静态检查通过； - 旧存档初始化路径已检查； -
组织不变量测试通过； - 游戏内创建/加入与存档往返若无法执行，必须标记
`BLOCKED`，不得声称完整验收。

------------------------------------------------------------------------

# 3. 当前已确定的规则与暂定参数

## 3.1 用户明确确认的规则

  -----------------------------------------------------------------------------------------
  规则                                确定内容
  ----------------------------------- -----------------------------------------------------
  组织单位                            Clan

  作用范围                            单个 Kingdom

  Clan 归属                           每个 Clan 同时最多属于一个 Bloc

  独立状态                            允许 Independent Clan

  派系类型                            不预设固定类型

  Leader 创建 Tier                    `Clan.Tier >= 4`

  Leader 创建 Influence               `Clan.Influence > 1000`

  Leader 封地                         至少拥有一座有效城镇或城堡

  Influence 所属                      Clan 级别，使用 `Clan.Influence`，不是 Hero

  普通成员限制                        不要求 Tier、Influence 或 Fief 门槛

  最小创建规模                        至少两个 Clan：Leader + 至少一个创始成员

  追随者判断                          不预计算"愿意追随者"属性；通过真实邀请/接受流程确定

  加入流程                            `JoinWillingness` 与 `AdmissionWillingness`
                                      两个独立决策，双方都通过才加入

  决策方式                            链式硬判断 +
                                      独立局部评分/收益判断；不使用一个综合总分

  第一关                              Clan 与目标 Leader 的 Clan relation

  Clan 关系 API                       `FactionManager.GetRelationBetweenClans()`

  政治实力                            复用 `ClanPoliticalPowerSnapshot`

  敌对阵营                            Clan 可因与某 Bloc 敌对，而考虑加入该 Bloc 的敌对
                                      Bloc

  战争模型                            不使用 WarTendency / WarPotential

  PoliticalDistance                   不使用，可视为废弃方向
  -----------------------------------------------------------------------------------------

## 3.2 本阶段暂定、必须集中管理的参数

以下数值是可执行的初始建议，不是 Native 固定规则。全部放在一个
`PoliticalBlocRules` 或配置常量类中，不得散落在模型和 Behavior 内。Codex
不得自行扩展参数。

  ----------------------------------------------------------------------------------------------------------------------
  参数                                              Phase 1 初始值 说明
  ------------------------ --------------------------------------- -----------------------------------------------------
  `MaxBlocCount`                                                 4 依据较新的 Bloc 共识文档；旧讨论记录曾出现
                                                                   3，存在历史冲突，因此只允许集中定义，不能散落硬编码

  AI 评估周期                                             每周一次 使用 Native `WeeklyTickEvent`

  Leader relation 拒绝门槛                                `<= -60` 第一关硬拒绝

  与任意普通成员 relation                                 `<= -80` 避免加入后出现严重内部敌对
  拒绝门槛                                                         

  敌对关系识别门槛                                        `<= -40` 用于 Counter-Bloc Alignment，不等于战争状态

  政治兼容性局部评分门槛                                   `>= 50` 初始值，可后续平衡

  单个成员严重 Trait                             局部兼容分 `< 20` 不允许严重冲突被其他指标抵消
  冲突门槛                                                         

  Fief opportunity                                         `>= 20` 只是潜在机会，不是获得封地概率
  局部评分门槛                                                     

  Counter-Bloc alignment                                   `>= 20` 只是结盟动机，不是战争联盟
  局部评分门槛                                                     

  Leader 权力风险比          `ApplicantShare / LeaderShare >= 1.5` 只有同时与 Leader relation `< 40` 时才拒绝

  创建影响力成本                                                 0 本阶段不扣 Influence；\>1000 是资格门槛，不是花费

  普通成员人数上限                                              无 不新增人为人数上限
  ----------------------------------------------------------------------------------------------------------------------

如果本地最新代码或后续明确用户指令与以上暂定值冲突，以用户指令为准；但必须记录参数变化。

------------------------------------------------------------------------

# 4. 核心架构与文件布局

按当前 ModifiedPolitics
的业务域优先、职责其次组织，不建立一个与现有模块无关的"大而全政治管理器"。

建议新增：

``` text
ModifiedPolitics/ModifiedPolitics/PoliticalBloc/
├── Domain/
│   ├── PoliticalBlocRecord.cs
│   ├── PoliticalBlocMembershipRecord.cs
│   ├── BlocDecisionResult.cs
│   └── BlocDecisionReason.cs
├── Models/
│   ├── PoliticalBlocRules.cs
│   ├── PoliticalBlocEligibilityModel.cs
│   ├── BlocJoinWillingnessModel.cs
│   ├── BlocAdmissionWillingnessModel.cs
│   ├── BlocPoliticalPowerModel.cs
│   ├── BlocBenefitModel.cs
│   └── CounterBlocAlignmentModel.cs
├── Services/
│   └── PoliticalBlocService.cs
├── Coordinators/
│   └── PoliticalBlocAiCoordinator.cs
├── Behaviors/
│   └── PoliticalBlocBehavior.cs
├── Persistence/
│   └── PoliticalBlocSaveDefiner.cs
└── Diagnostics/
    └── PoliticalBlocDiagnostics.cs
```

如果 Codex
发现现有代码组织更适合少量合并文件，可以减少文件数量，但不得合并职责： -
Model：只读计算与决策，不修改存档或世界状态； -
Service：执行创建、加入、移除等状态变更； - Coordinator：组织每周 AI
工作流； - Behavior：Campaign 事件、SyncData、唯一持久化状态所有者； -
Diagnostics：只记录，不参与决策，不写业务状态。

## 4.1 唯一状态所有者

`PoliticalBlocBehavior` 是 Bloc 持久化状态的唯一所有者。

其他类不能另存一份 Clan→Bloc 权威映射，也不能在静态字段中保存
Campaign/Clan/Kingdom 引用。

允许 Behavior 在 Campaign
生命周期内维护只读/可重建的运行时索引，例如： -
`blocId -> PoliticalBlocRecord` -
`clanId -> PoliticalBlocMembershipRecord` - `kingdomId -> bloc ids`

这些索引必须由持久化记录重建；不得作为第二份独立权威状态。`OnGameLoadFinished`
或 Campaign 生命周期切换时清空并重建。

`Current` 如有需要，使用当前仓库的访问模式：

``` csharp
public static PoliticalBlocBehavior Current =>
    Campaign.Current?.GetCampaignBehavior<PoliticalBlocBehavior>();
```

不得引入进程级静态 Campaign 引用。

------------------------------------------------------------------------

# 5. 存档数据模型与兼容性

## 5.1 持久化数据

建议使用两个简单记录类型，不保存 Native Clan/Kingdom 对象引用。

### `PoliticalBlocRecord`

建议字段：

  字段             类型           含义
  ---------------- -------------- -----------------------
  `BlocId`         string         派系稳定 ID
  `KingdomId`      string         所属 Kingdom StringId
  `LeaderClanId`   string         Leader Clan StringId
  `CreatedAt`      CampaignTime   创建时间

### `PoliticalBlocMembershipRecord`

建议字段：

  字段         类型           含义
  ------------ -------------- -----------
  `BlocId`     string         所属 Bloc
  `ClanId`     string         成员 Clan
  `JoinedAt`   CampaignTime   加入时间

Leader 也必须有一条 MembershipRecord。这样每个 Clan
的唯一归属可以统一校验，不要只把 Leader 隐式放在 BlocRecord 中。

### Behavior 持久化状态

建议保存： - `List<PoliticalBlocRecord> _blocs` -
`List<PoliticalBlocMembershipRecord> _memberships` -
`int _nextBlocSequence` - `int _lastProcessedWeek`

不要持久化计算分数、关系缓存、政治实力快照、候选人列表、Hero/Clan
对象引用或敌对关系缓存。

## 5.2 稳定 ID

建议使用 Campaign 内递增序列生成 ID：

``` text
bloc:{KingdomStringId}:{sequence}
```

`_nextBlocSequence` 必须持久化；生成时检查碰撞并使用 checked
递增。不得依赖随机 GUID 作为逻辑顺序，也不得把 Leader Clan StringId
直接当 BlocId，因为 Leader 将来可能更替。

## 5.3 SaveableTypeDefiner

当前可见的 ModifiedPolitics SaveDefiner 包括： -
`SettlementAllocationSaveDefiner`：base ID `2026120501` -
`SettlementPopulationSaveDefiner`：base ID `2026110701` -
`HeroOfficeSaveDefiner`：base ID `2026100701` -
`ClanDevelopmentSaveDefiner`：base ID `2026121202`

远端搜索未发现 `2026121301` 或
`2026121302`。这不是本地全仓无冲突的证明。

施工时： 1. 使用 `rg` 搜索整个仓库所有 `SaveableTypeDefiner` base ID；
2. 检查其他模块和容器注册； 3. 如果 `2026121301` 未占用，可作为
`PoliticalBlocSaveDefiner` base ID； 4. 如果已占用，选一个未使用的新
ID，并在验收报告记录； 5. 不得改动任何已有 ID。

建议： - `PoliticalBlocRecord` local class ID = 1； -
`PoliticalBlocMembershipRecord` local class ID = 2； - 字段 ID 从 1
开始，固定后不得重排； - 注册 `List<PoliticalBlocRecord>`； - 注册
`List<PoliticalBlocMembershipRecord>`； - 容器注册前检查本仓和 Native
的既有注册策略，不做重复或冲突注册。

## 5.4 SyncData keys

建议使用全新版本化 key：

``` text
ModifiedPolitics.PoliticalBloc.Blocs.v1
ModifiedPolitics.PoliticalBloc.Memberships.v1
ModifiedPolitics.PoliticalBloc.NextBlocSequence.v1
ModifiedPolitics.PoliticalBloc.LastProcessedWeek.v1
```

旧存档没有这些 key 时，初始化为空列表、序列从 1 开始、周标记为
-1。不得回溯推断旧存档中的政治关系并自动分派 Clan。

`SyncData` 只做数据加载和空值初始化，不访问 Campaign
世界对象，不在这里执行成员修复或政治决策。

## 5.5 加载后的数据验证

在 `OnSessionLaunched` 或合适的加载完成边界执行验证： - BlocId
非空且唯一； - LeaderClanId 非空； - KingdomId 非空； - 每个 Bloc
必须有且仅有一个 Leader Clan membership； - 每个 ClanId 最多出现一次； -
每条 membership 必须引用存在的 Bloc； - Leader Clan 必须是该 Bloc
的成员； - 所有成员必须属于 Bloc 的 Kingdom； - 不允许成员属于另一个
Kingdom； - 所有字符串 ID 必须可解析，或明确记录为历史/无效数据。

对可确定无效的成员（Clan 已灭亡、已离开
Kingdom、变成雇佣兵）执行安全清理。对重复归属、多个 Leader
等结构冲突，不得随意挑一条静默覆盖；记录错误并隔离受影响
Bloc，保留可恢复信息。

不要在加载阶段因为一条坏记录让整个 Campaign
崩溃；也不得把数据损坏静默报告为正常成功。

------------------------------------------------------------------------

# 6. Clan 与 Bloc 资格

## 6.1 普通政治 Clan 的基本资格

普通成员候选必须： - `Clan` 非 null； - 属于目标 `Kingdom`； - Kingdom
未灭亡； - Clan 未灭亡； - Clan 有有效且存活的 Leader； -
`!Clan.IsClanTypeMercenary`； - `!Clan.IsUnderMercenaryService`。

不要求普通成员： - Tier ≥ 4； - Influence \> 1000； - 拥有封地。

玩家 Clan 在 Phase 1 不参与 AI
自动创建、自动申请、自动接受或自动拒绝，保持 Independent。后续 UI
阶段再增加玩家显式操作。

## 6.2 Leader 创建资格

创建资格只用于**创建新 Bloc 的那一刻**：

``` text
Clan.Tier >= 4
Clan.Influence > 1000
Clan 至少拥有一座有效城镇或城堡
```

封地判断必须使用 `Clan.Fiefs` 或经核实等价的 Native 城镇/城堡列表： -
只计算当前实际归属该 Clan 的 Town/Castle； - 不把附属村庄计入； -
不把其他 Clan 所有的定居点计入； - 去重； - 判空。

影响力使用 `Clan.Influence`，不是 `Clan.Leader` 或 `Hero.Influence`。

## 6.3 创建资格与持续领导资格必须分开

以下情况不得仅因不再满足创建门槛就剥夺已有领导权： - Leader Clan
Influence 从 1500 降至 900； - Leader Clan 在政治活动中花费
Influence； - Leader Clan 暂时失去封地； - Clan Tier 变化。

创建门槛是创建时的组织能力门槛，不是每日/每周持续资格检查。

------------------------------------------------------------------------

# 7. 政治关系与兼容性模型

## 7.1 第一关：Clan relation 硬判断

所有 Bloc 关系检查使用：

``` csharp
FactionManager.GetRelationBetweenClans(clanA, clanB)
```

不创建新关系字段，不修改本体关系，不自己聚合 Hero relation。

### JoinWillingness 第一关

``` text
Applicant -> Bloc Leader relation <= -60
    => 直接拒绝，停止后续判断
```

之后检查申请者与每个现有普通成员的关系：

``` text
Applicant -> 任意普通成员 relation <= -80
    => 直接拒绝
```

与 Leader
的关系是首要门槛；普通成员门槛更严格，用来避免加入后存在无法接受的内部敌对。

`-60` 和 `-80` 是 Phase 1 初始参数，集中放入 `PoliticalBlocRules`。

### AdmissionWillingness 第一关

Leader 对申请者执行相同的关系硬门槛： - Applicant 与 Leader relation
`<= -60`：拒绝； - Applicant 与任意现有成员 relation `<= -80`：拒绝。

关系硬门槛失败后不得继续用政治实力或反制敌对派系收益抵消。

## 7.2 第二关：政治理念与性格兼容性

比较双方当前 `Clan.Leader` 的 Hero Trait：

``` csharp
bool politicalDifference =
    HeroHelper.NPCPoliticalDifferencesWithNPC(
        applicantClan.Leader,
        blocLeaderClan.Leader);

int personalityClash =
    HeroHelper.NPCPersonalityClashWithNPC(
        applicantClan.Leader,
        blocLeaderClan.Leader);
```

建议将本地评分明确写为独立兼容性评分，不与政治实力或利益分数相加：

``` text
PoliticalCompatibilityScore =
    Clamp(
        100
        - Min(100, RawPersonalityClash)
        - (PoliticalDifference ? 15 : 0),
        0,
        100)
```

初始规则： - 与 Leader 的 `PoliticalCompatibilityScore >= 50` 才通过； -
与任意普通成员的兼容性评分 `< 20`，视为严重内部冲突并拒绝； - 不因为
`NPCPoliticalDifferencesWithNPC == true` 就单独拒绝； - 不把 Trait
比较做成 PoliticalDistance； - 不新增 Trait 存档。

对现有成员的 Trait 比较可以逐个执行；关系判断仍必须使用 Clan
聚合关系。成员数量有限，且不允许只看 Leader 而完全忽略内部严重冲突。

注意：上述 15 分、50 分和 20 分是本阶段初始参数，不是 Native
的内置政治评分。

------------------------------------------------------------------------

# 8. 政治实力：复用 ClanPoliticalPowerSnapshot

## 8.1 Snapshot 输入范围

每个 Kingdom 每周评估时最多构造一个当前政治实力 Snapshot，并供该 Kingdom
本周所有创建、加入和接纳评估复用。

输入 Clan 集合： - 来自该 Kingdom 的正式贵族 Clan； - 非灭亡； -
非雇佣兵； - 非 mercenary service； - 有存活 Leader； - 不因是否已属于
Bloc 而排除。

分母必须包含 Kingdom 内所有合格 Clan，而不是仅包含 Bloc 成员。

经济估值复用现有
`SettlementClaimValueModel.CalculateSettlementEconomicValue`。Influence
读取 `Clan.Influence`。成年贵族数量沿用 Snapshot
当前年龄模型和去重规则。

## 8.2 BlocPoliticalPowerShare

``` text
BlocPoliticalPowerShare =
    Sum(snapshot.Share(memberClan))
```

``` text
ApplicantPoliticalPowerShare =
    snapshot.Share(applicantClan)
```

不把它解释为 Leader 可以花费的影响力。

不要求小贵族有最低政治实力。`BlocPoliticalPowerShare`
只表示当前政治力量的组织规模。

## 8.3 Relative 使用边界

`Relative(clan)` 可以用于判断一个 Clan
相对王国平均政治实力的倍数，但不能取代 `Share` 计算 Bloc 的加总份额。

Leader 权力风险可以使用相同 Snapshot 中的 Share 比值：

``` text
LeadershipRiskRatio =
    ApplicantShare / max(Epsilon, LeaderShare)
```

初始拒绝条件：

``` text
LeadershipRiskRatio >= 1.5
AND
Relation(Applicant, Leader) < 40
    => Leader 可以拒绝接纳
```

这不是"强者一律不能加入"。Applicant 实力超过 Leader
但关系很好时仍可加入。该规则只作为领导权风险门槛。

------------------------------------------------------------------------

# 9. 预期利益：独立局部判断，不合成总分

JoinWillingness 需要判断"加入这个 Bloc
是否能让我得到想要的东西"。只使用当前游戏/Mod
已有状态，不新增持久化政治需求属性。

本阶段实现三个相互独立的利益判断： 1. Fief Opportunity； 2. Office
Opportunity； 3. Counter-Bloc Alignment。

任意一项达到各自门槛，才表示存在明确的预期利益。三项不得相加为总分。

## 9.1 Fief Opportunity

本体没有 `Clan.FiefDemand` 或"期望封地数量"属性。Phase 1
不得声称这些字段存在，也不新增持久化需求。

第一版只用当前真实数据形成粗粒度需求：

    `Clan.Fiefs.Count` Fief demand band
  -------------------- ------------------
                     0 High
                     1 Medium
                     2 Low
                  \>=3 VeryLow

`Clan.Fiefs` 只统计城镇/城堡，不统计村庄。

建议初始需求因子：

    Fief count   DemandFactor
  ------------ --------------
             0           1.00
             1           0.60
             2           0.30
          \>=3           0.10

计算 Bloc 能提供的潜在关系支持：

``` text
PositiveRelationFactor(relation) =
    Clamp((relation + 100) / 200, 0, 1)

FiefSupportShare =
    Sum(
        snapshot.Share(member)
        * PositiveRelationFactor(
            FactionManager.GetRelationBetweenClans(applicant, member))
    )
```

计算局部机会评分：

``` text
FiefOpportunityScore =
    100
    * DemandFactor
    * Min(1, FiefSupportShare / 40)
```

初始通过门槛：

``` text
FiefOpportunityScore >= 20
```

说明： - 40 是用于把王国政治实力份额折算为 0--1
支持能力的初始归一化参数，必须集中定义。 -
此分数不是"未来获得一座城镇的概率"。 - 不承诺 Bloc 成员必然支持
Applicant。 - 不修改 `SettlementAllocationModel` 或
`SettlementCooperationVoteModel`。 - 不用 `Clan.Tier - 2`
推导法定封地额度。 - 不新增 `FiefDemand` 存档字段。 -
内部封地竞争压力可以记录为诊断数据，但在尚未接管实际封地投票之前，不得凭空使用一个虚构的竞争概率拒绝小贵族。

## 9.2 Office Opportunity

官职机会只在 Bloc Leader 是当前 `Kingdom.RulingClan` 时，才可作为 Leader
能直接推动的机会：

``` text
bloc.LeaderClan == kingdom.RulingClan
```

否则： - 普通大贵族/小贵族 Leader 没有普通官职直接任命权； - Office
Opportunity 不得计为 Leader 可兑现的直接收益； -
不得声称加入非王党即可由 Leader 任命官职。

使用现有： -
`HeroOfficeBehavior.Current.GetAssignments(kingdom, officeType)` -
`HeroOfficeBehavior.Current.GetAssignment(hero)` -
`OfficeRules.GetOfficeLimit(kingdom, officeType)` -
`OfficeRules.IsEligible(hero, kingdom, officeType)`

只考虑非 Marshal 的普通官职直接任命机会。Marshal 通过 Kingdom
Decision，留待后续派系投票接入阶段。

对于每个普通 OfficeType： 1. 检查 OfficeConfig
已启用（`GetOfficeLimit > 0`）； 2. 计算现有任职数量； 3. 计算空缺数；
4. 遍历 Applicant Clan 的有效 `AliveLords`； 5. 排除已持有其他官职的
Hero； 6. 用 `OfficeRules.IsEligible` 验证资格； 7. 统计 Applicant Clan
合格 Hero 数量； 8. 与 Kingdom 全体合格候选数比较。

可采用独立局部评分：

``` text
CandidateShare =
    ApplicantEligibleHeroCount / max(1, KingdomEligibleHeroCount)

VacancyRate =
    Min(1, VacantSlots / max(1, OfficeLimit))

RulerRelationFactor =
    PositiveRelationFactor(
        FactionManager.GetRelationBetweenClans(
            applicantClan, kingdom.RulingClan))

OfficeOpportunityScore =
    100 * CandidateShare * VacancyRate * RulerRelationFactor
```

对所有普通官职分别计算，取最高的单项评分；不得把多个官职空缺累加成一个综合政治分。

初始通过门槛：`OfficeOpportunityScore >= 20`。

这是潜在任命机会，不代表君主一定任命，也不得修改
`OfficeAppointmentService`。

如果 OfficeConfig/Behavior 尚未初始化、接口不可用或输入不完整，应返回
`Unavailable`，不能把异常当作"没有官职机会"后继续作出错误结论。

## 9.3 Counter-Bloc Alignment（敌对派系结盟）

该机制必须独立存在，不能只依赖 Fief/Office。

基本逻辑：

> 如果 Applicant Clan 与 Bloc X 敌对，而目标 Bloc Y 也与 Bloc X
> 敌对，Applicant 可能因为共同的政治对手而愿意加入 Y。

只使用 Clan relation 和 Bloc 当前成员关系，不保存永久
`BlocHostility`，不读取战争倾向或战争潜力，不要求双方处于战争状态。

### 单个 Clan 对 Bloc 的敌对强度

对敌对 Bloc X： - `Relation(applicant, X.Leader) <= -40`
是强烈敌对信号； - 或 Applicant 与 X 至少一半成员 relation `<= -40`； -
`HostilityIntensity` 归一化到 0--1：
`text   HostilityFromRelation(relation) =       Clamp((-relation - 40) / 60, 0, 1)` -
使用 Leader 敌对强度与成员敌对比例中较强者作为 Applicant 对 X
的敌对强度。

### 两个 Bloc 之间的敌对强度

对 Bloc A 与 Bloc B： - 若双方 Leader Clan relation
`<= -40`，视为明确敌对； - 否则统计所有跨 Bloc Clan pair； -
`ClanRelation <= -40` 的 pair 占全部 pair 至少
50%，则视为成员层面的派系敌对； - 使用 Leader 敌对强度与跨派系敌对 pair
比例中较强者作为 Bloc 对 Bloc 的敌对强度。

### Counter-Bloc Alignment Score

当 Applicant 对敌对 Bloc X 有敌对强度，且目标 Bloc Y 对同一个 X
也有敌对强度时：

``` text
SharedHostility =
    Min(ApplicantHostilityToX, TargetBlocHostilityToX)

PowerBalance =
    Min(1, TargetBlocPoliticalPowerShare
           / Max(1, EnemyBlocPoliticalPowerShare))

CounterBlocAlignmentScore =
    100 * SharedHostility * PowerBalance
```

初始通过门槛：

``` text
CounterBlocAlignmentScore >= 20
```

注意： - 目标 Bloc 必须与 Applicant 反对同一个敌对 Bloc。 - 不能因为目标
Bloc 与任意其他 Clan 关系差，就自动给 Applicant 结盟收益。 -
如果敌对方已经属于一个 Bloc，优先按 Counter-Bloc Alignment
计算，不再把同一敌对方重复计算成未组织的 CommonThreat。 - 不创建跨
Kingdom Bloc 敌对关系。 - 不调用 Kingdom war
stance、DeclareWar、WarDisposition 或 WarPotential。 -
该评分是加入动机，不代表加入后自动宣战或必然共同投票。

------------------------------------------------------------------------

# 10. JoinWillingnessModel：申请者加入意愿

类名建议：

`BlocJoinWillingnessModel`

输入： - Applicant Clan； - Target Bloc； - 当前 Kingdom； -
当前政治实力 Snapshot； - 其他 Bloc 的只读视图。

输出 `BlocDecisionResult`，至少包括： - `Accepted` / `Rejected` /
`Unavailable`； - `Stage`； - 稳定英文 `ReasonCode`； - Leader
relation； - 最差普通成员 relation； - PoliticalDifference； -
RawPersonalityClash； - CompatibilityScore； - ApplicantShare； -
BlocShare； - FiefOpportunityScore； - OfficeOpportunityScore； -
CounterBlocAlignmentScore； - 最终通过的利益类别。

**不能只返回 bool，也不能只返回一个总分。**
结果必须能解释哪一关拒绝、哪些局部利益通过。

## 10.1 判断顺序

### Stage 0：Applicant 资格

-   Clan 正常；
-   同一 Kingdom；
-   非 mercenary；
-   非 under mercenary service；
-   未加入任何 Bloc；
-   玩家 Clan 不参与 AI 自动决策；
-   没有尚未结束的加入/退出冷却（Phase 1
    若尚未实现冷却，不要虚构字段）。

失败即结束。

### Stage 1：Leader relation gate（第一道政治判断）

-   调用 `FactionManager.GetRelationBetweenClans(Applicant, Leader)`；
-   `<= -60` 直接拒绝；
-   记录 `LeaderClanRelationTooLow`。

### Stage 2：Existing member relation gate

-   对每个现有成员调用 Clan relation；
-   任意普通成员 `<= -80` 直接拒绝；
-   记录成员名称及 relation；
-   不允许后续政治实力或 Counter-Bloc 收益抵消该硬拒绝。

### Stage 3：Political compatibility

-   比较 Applicant Leader 与 Bloc Leader；
-   计算独立 `CompatibilityScore`；
-   `< 50` 拒绝；
-   逐个检查普通成员；
-   任意成员兼容分 `< 20` 拒绝；
-   记录 Native 原始值，不伪造百分制 Native 输出。

### Stage 4：Political power snapshot

-   读取 Applicant Share；
-   计算目标 Bloc Share；
-   只做政治能力评估，不设普通成员最低 Share；
-   不允许把成员 Influence 汇总后写入 Leader Clan；
-   如果 Snapshot 缺失、数值非 finite、Clan 不在快照中，返回
    Unavailable，不继续用默认 0 做决定。

### Stage 5：独立预期利益判断

分别计算： - FiefOpportunity； - OfficeOpportunity； -
CounterBlocAlignment。

至少一个局部利益通过自己的门槛，才继续。

不相加、不平均、不产生 `JoinTotalScore`。

### Stage 6：通过

输出 `JoinWillingness = true`，并携带通过的利益类别及诊断数据。

------------------------------------------------------------------------

# 11. AdmissionWillingnessModel：Leader 接纳意愿

类名建议：

`BlocAdmissionWillingnessModel`

Leader 的问题不是"Applicant 能得到什么"，而是：

> 接纳 Applicant
> 是否会提高派系的政治组织能力，同时不会引入无法接受的内部冲突或领导权风险？

输入与 JoinWillingness 类似，输出同样使用 `BlocDecisionResult`。

## 11.1 判断顺序

### Stage 0：Applicant 与 Bloc 状态

-   Applicant 仍为独立 Clan；
-   Applicant 与 Bloc 属于同一 Kingdom；
-   Bloc Leader 有效；
-   Bloc 未达到 `MaxBlocCount`
    以外的其他成员数限制（本阶段不设成员数上限）；
-   Applicant 没有已存在的其他 Bloc membership。

### Stage 1：Clan relation gate

复用第 10 节关系规则： - Applicant 与 Leader `<= -60`：拒绝； -
Applicant 与任意现有成员 `<= -80`：拒绝。

### Stage 2：Political compatibility

复用第 10 节兼容性模型： - Leader 兼容分至少 50； -
与任意现有成员兼容分不能低于 20。

### Stage 3：新增政治实力

读取： - ApplicantShare； - LeaderShare； - CurrentBlocShare； -
ProjectedBlocShare = CurrentBlocShare + ApplicantShare。

不得创建可支配 Influence 资源池。

### Stage 4：Leadership risk

``` text
LeadershipRiskRatio =
    ApplicantShare / max(Epsilon, LeaderShare)
```

只有同时满足：

``` text
LeadershipRiskRatio >= 1.5
AND
LeaderRelation < 40
```

才因领导权风险拒绝。

不得仅因为 Applicant 实力强就拒绝；强大 Clan 可能成为重要创始伙伴。

### Stage 5：Bloc 内部兼容性与竞争风险

-   关系硬门槛和 Trait 严重冲突门槛已经覆盖最危险的内部冲突。
-   记录 Applicant 的 FiefNeedBand、当前成员 FiefNeedBand、Office
    Opportunity 等，作为内部利益竞争诊断。
-   Phase 1
    不得凭空模拟未来封地投票或官职投票，也不得把未验证的"成员满意度下降"公式作为硬拒绝。
-   Applicant 对某敌对 Bloc
    的对抗价值可增加接纳理由，但不能覆盖关系硬拒绝。

### Stage 6：至少存在一项组织贡献

满足任一即可： - ApplicantShare \> 0； - Applicant 与目标 Bloc
共享有效敌对 Bloc，且 CounterBlocAlignmentScore 达到门槛。

不设置普通成员最低政治实力门槛。

### Stage 7：通过

输出 `AdmissionWillingness = true`。

------------------------------------------------------------------------

# 12. 创建 Bloc：真实创始成员邀请/接受

## 12.1 不允许单 Clan Bloc

创建完成后至少有： - 一个 Leader Clan； - 一个 Founder Member Clan。

不创建只有 Leader 的正式 Bloc。

## 12.2 "有愿意追随者"的实现方式

不新增 `WillingToFollow` 属性，不提前猜测潜在追随者名单。

采用真实双向判断：

``` text
Founder Clan 满足创建资格
        |
        v
筛选同 Kingdom 的独立候选 Clan
        |
        v
构造仅包含 Founder 的临时候选 Bloc
        |
        v
对候选 Clan 执行 JoinWillingness
        |
        v
对候选 Clan 执行 AdmissionWillingness
        |
        +-- 任一失败：不创建，继续检查其他候选
        |
        +-- 双方都通过
                |
                v
        创建 Bloc + 两条 Membership
```

临时候选 Bloc 只用于纯计算，不写入存档、不产生临时正式成员、不对外可见。

只有至少一个创始成员双向同意，才一次性创建 Bloc。

## 12.3 Leader 候选排序

每周评估符合创建资格的独立 AI
Clan。为保证结果可重复，采用确定性排序： 1.
`ClanPoliticalPowerSnapshot.Share` 降序； 2. `Clan.Influence` 降序； 3.
`Clan.Tier` 降序； 4. `Clan.StringId` ordinal 升序。

排序只决定先评估谁，不生成综合政治分。

如果某候选 Leader 没有任何 Clan
双向接受邀请，则不创建，继续评估下一候选。

## 12.4 创始成员候选排序

对候选成员使用确定性顺序： 1. 与 Founder Leader 的 Clan relation 降序；
2. Counter-Bloc Alignment 局部评分降序； 3. Applicant Share 降序； 4.
Clan StringId ordinal 升序。

逐个运行双向模型。找到第一个双向通过的候选后即可创建；不必一次邀请所有候选。

创建完成后： - Founder 成为 Leader； - 通过判断的候选成为 Founder
Member； - 两个 Clan 都有 MembershipRecord； - 创建时间为当前
CampaignTime； - 不扣 Influence； - 不自动把其他候选 Clan 加入。

## 12.5 MaxBlocCount

本阶段使用集中常量 `MaxBlocCount = 4` 作为暂定值。旧讨论记录曾出现
3，较新的共识文档写 4；由于存在历史冲突，必须集中管理，禁止散落硬编码。

达到上限时： - 不再创建新 Bloc； - 已有 Bloc 仍可邀请/接纳成员； -
不自动合并或解散已有 Bloc； - 旧存档若实际 Bloc 数量超过上限，不删除已有
Bloc，只停止创建新 Bloc。

------------------------------------------------------------------------

# 13. AI 加入与接纳流程

## 13.1 每周运行

使用 Native：

``` csharp
CampaignEvents.WeeklyTickEvent.AddNonSerializedListener(this, OnWeeklyTick);
```

参考当前 `ClanDevelopmentBehavior` 的周事件防重模式： - 使用
CampaignStartTime 与 `CampaignTime.DaysInWeek` 计算周序号； - 持久化
`_lastProcessedWeek`； - 同一周重复回调不得重复创建/加入； -
先获取必要快照，再标记已消费周，避免重入； - 跳过的周不补跑历史决策； -
每个 Kingdom 的异常不能让其他 Kingdom 的处理全部中断。

不要使用 DailyTick 每天遍历全部
Clan，也不要使用系统时间或随机数作为评估周期。

## 13.2 每个 Kingdom 的处理顺序

建议顺序：

1.  验证并清理无效 Bloc/member；
2.  构造该 Kingdom 全部合格 Clan 的政治实力 Snapshot；
3.  评估符合创建资格的独立 Clan，尝试创建新 Bloc；
4.  刷新本周 Bloc 和 membership 视图；
5.  对剩余独立 AI Clan 评估加入现有 Bloc；
6.  对每一个候选 pair 先算申请者 JoinWillingness，再算 Leader
    AdmissionWillingness；
7.  双方都通过后调用唯一 Service 写入；
8.  每次成功加入后立即更新运行时索引，确保该 Clan 本周不能再加入另一个
    Bloc；
9.  输出必要状态变化日志。

## 13.3 多 Bloc 选择

不使用所有因素加权成总分。

对独立 Clan： 1. 先根据自身状态确定最有意义的利益类别： -
`Fiefs.Count == 0`：优先比较 Fief Opportunity； -
存在可由王权直接任命的官职空缺及合格 Hero：可比较 Office Opportunity； -
存在共同敌对 Bloc：比较 Counter-Bloc Alignment。 2.
只比较同一利益类别的局部评分； 3. 局部评分相同，按与 Leader 的 Clan
relation； 4. 再相同，按 BlocPoliticalPowerShare； 5. 最后按 BlocId
ordinal。

不得跨利益类别相加，也不得因为某 Bloc 的综合总分最高就自动加入。

如果某个目标 Bloc 的 AdmissionWillingness 拒绝，可以继续检查下一个候选
Bloc；但同一周同一个 Clan 最多成功加入一个 Bloc。

## 13.4 玩家 Clan

Phase 1 不允许 AI 自动将玩家 Clan 加入 Bloc，也不允许 AI
自动替玩家创建或接受派系邀请。玩家 Clan 始终保持独立，直到后续 UI
阶段提供显式操作。

------------------------------------------------------------------------

# 14. Counter-Bloc 与接纳决策的双向性

必须同时计算 Applicant 和 Target Bloc 对同一个敌对 Bloc 的态度。

示例：

  ------------------------------------------------------------------------
  Applicant 对 X          Target Bloc 对 X         结论
  ----------------------- ------------------------ -----------------------
  敌对                    敌对                     可产生 Counter-Bloc
                                                   Alignment

  敌对                    中立/友好                不产生

  中立/友好               敌对                     不产生

  双方敌对，但 Target     评分可能低于门槛         
  Bloc 实力远低于 X                                

  Applicant 与 Target     第一关直接拒绝，不计算   
  Leader relation \<= -60 Counter-Bloc             
  ------------------------------------------------------------------------

Leader 的 AdmissionWillingness 也要确认： - 新成员是否增强对同一敌对
Bloc 的政治制衡能力； - 新成员是否与目标 Bloc 当前成员存在严重冲突； -
新成员是否可能威胁 Leader 地位。

敌对 Bloc 关系是动态派生结果，不持久化 `IsEnemy`
标志，不记录战争状态，不自动修改 Clan relation。

------------------------------------------------------------------------

# 15. Phase 1 生命周期与安全清理边界

完整自愿退出、AI 驱逐、Leader
继任和分裂规则尚未最终确认，因此本阶段不得自行发明完整 Leave/Expel
算法。

Phase 1 只实现以下客观无效状态清理：

  -----------------------------------------------------------------------
  事件/状态                           Phase 1 处理
  ----------------------------------- -----------------------------------
  普通成员 Clan 被灭亡                移除 membership

  普通成员 Clan 离开当前 Kingdom      从旧 Bloc 移除；加入新 Kingdom
                                      后保持独立

  普通成员转为 mercenary/under        移除 membership
  mercenary service                   

  Leader Clan 被灭亡                  解散 Bloc，释放所有成员为
                                      Independent

  Leader Clan 离开 Kingdom            解散旧 Kingdom 的
                                      Bloc，释放其他成员

  Kingdom 被灭亡                      解散该 Kingdom 所有 Bloc

  Leader 当前 Hero 死亡但 Clan 仍存在 不更换 Bloc Leader Clan；使用该
                                      Clan 当前 Native Leader

  Leader Influence 降到 1000 以下     保留现有领导权

  Leader 失去全部封地                 保留现有领导权

  Leader Tier 变化                    不自动取消现有领导权

  Bloc 清理后只剩一个 Clan            解散 Bloc，释放该 Clan 为
                                      Independent
  -----------------------------------------------------------------------

本阶段不做： - 自愿离开； - Leader 主动驱逐； - 成员自动跳转敌对
Bloc； - Leader Clan 内部继任选择； - Bloc Split； - 30 天/60
天成员冷却； - 连续三次评估失败才退出等迟滞规则。

这些必须在后续设计阶段确定，不得由 Codex 自行填充。

------------------------------------------------------------------------

# 16. Service 与事务不变量

建议 `PoliticalBlocService` 是所有持久化成员变更的唯一入口。

建议接口：

``` csharp
bool TryCreateBloc(
    Kingdom kingdom,
    Clan leader,
    Clan foundingMember,
    out BlocMutationResult result);

bool TryJoinBloc(
    PoliticalBlocRecord bloc,
    Clan applicant,
    out BlocMutationResult result);

bool TryRemoveMember(
    PoliticalBlocRecord bloc,
    Clan member,
    BlocRemovalReason reason,
    out BlocMutationResult result);

bool TryDissolveBloc(
    PoliticalBlocRecord bloc,
    BlocDissolveReason reason,
    out BlocMutationResult result);
```

具体签名可以按项目风格调整，但必须保持单一写入口。

## 16.1 创建前置条件

`TryCreateBloc` 必须在写入前重新验证： - Kingdom 仍有效； - Leader
仍属于 Kingdom； - Leader 仍满足 Tier/Influence/Fief 创建资格； -
founding member 仍是同 Kingdom 独立 Clan； - 双方 Join/Admission
结果仍有效； - 还没有同 Clan 的 membership； - Kingdom Bloc
数量未达到上限； - 新 BlocId 未占用。

创建变更顺序： 1. 生成唯一 BlocId； 2. 构造 BlocRecord； 3. 构造 Leader
MembershipRecord； 4. 构造 founding member MembershipRecord； 5.
一次性提交记录； 6. 更新运行时索引； 7. 记录成功日志。

不得先创建单成员 Bloc 再尝试招募；创建失败不得留下半个 Bloc。

## 16.2 加入前置条件

`TryJoinBloc` 必须在写入前重新检查： - Bloc/Kingdom 仍有效； - Applicant
仍独立； - Applicant 仍属于同一 Kingdom； - 关系门槛仍通过； -
JoinWillingness 仍通过； - AdmissionWillingness 仍通过； - Applicant
未同时被其他 Bloc 加入； - Bloc 未被解散。

加入时只增加一条 MembershipRecord。Clan Influence、Hero
relation、Fiefs、OfficeAssignment 均不在此处修改。

## 16.3 幂等性

-   同一 Clan 重复加入同一个 Bloc，不得重复创建 membership；
-   已属于其他 Bloc 时不得覆盖旧归属；
-   重复解散不得重复释放或删除；
-   同一周重复 AI 回调不得重复执行；
-   任何失败都不得留下重复 membership 或 Leader 不在成员列表的状态。

------------------------------------------------------------------------

# 17. Diagnostics 与本地化

新增 `PoliticalBlocDiagnostics`，复用
`ModifiedPolitics.Tool.ModLogger`。

## 17.1 日志级别

  事件                     建议等级
  ------------------------ ----------------------------
  每周候选评分细节         FileDebug
  创建成功                 Info
  成员加入成功             Info
  无效成员清理/Bloc 解散   Info 或 Notice，按影响范围
  关系门槛拒绝             FileDebug
  兼容性拒绝               FileDebug
  政治实力输入不可用       Warn
  存档结构损坏/重复成员    Warn
  未预期异常               Error

不得每周对所有 Clan 输出大量 Info。常规评分仅
FileDebug，并且只针对玩家当前 Kingdom；状态不变时不要重复输出。

## 17.2 诊断字段

每个评估结果至少能够定位： - Kingdom 显示名； - Applicant Clan
显示名； - Target Bloc Leader Clan 显示名； - Bloc 成员数量； -
Stage； - Result； - ReasonCode； - Clan relation； - CompatibilityScore
/ RawPersonalityClash； - ApplicantShare / BlocShare； -
各项独立利益分数。

使用稳定英文 reason code，例如：

``` text
ApplicantNotEligible
AlreadyMember
DifferentKingdom
LeaderClanRelationTooLow
ExistingMemberRelationTooLow
PoliticalCompatibilityTooLow
SevereMemberCompatibilityConflict
PoliticalPowerSnapshotUnavailable
NoExpectedBenefit
FiefOpportunityPassed
OfficeOpportunityPassed
CounterBlocAlignmentPassed
LeadershipRiskTooHigh
AdmissionRejected
BlocLimitReached
FoundingMemberNotFound
BlocCreated
ClanJoinedBloc
ClanMembershipRemoved
BlocDissolved
```

日志中必须有本地化可读名称，不要只输出 `StringId`。

## 17.3 Localization

修改：

`ModifiedPolitics/ModifiedPolitics/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml`

只新增本任务所需的日志字符串，不改动其他现有文本。

英文基文本使用 `TextObject` `{=KEY}...` 形式，中文 key
唯一；所有占位符必须英文/中文完全一致。执行 XML 格式与 placeholder
parity 检查。

本阶段没有 UI，因此不新增用户界面按钮文案。

------------------------------------------------------------------------

# 18. 测试方案

新增：

`ModifiedPolitics/tests/Test-PoliticalBloc.ps1`

参考现有：

`ModifiedPolitics/tests/Test-SettlementCooperation.ps1`

测试应反射调用生产程序集中的真实 Model/Service
纯逻辑，不要在测试里复制另一套公式。

## 18.1 Leader 创建资格测试

  用例                                  预期
  ------------------------------------- ----------
  Tier 3、Influence 2000、有城堡        拒绝
  Tier 4、Influence 1000、有城堡        拒绝
  Tier 4、Influence 1000.01、有城堡     通过资格
  Tier 4、Influence 2000、无城镇/城堡   拒绝
  Tier 4、Influence 2000、只有村庄      拒绝
  Tier 4、Influence 2000、有一座城镇    通过资格
  Tier 4、Influence 2000、有一座城堡    通过资格
  Mercenary / UnderMercenaryService     拒绝

## 18.2 普通成员无门槛测试

以下 Clan 应能进入 JoinWillingness 的政治判断，而不是被创建门槛拒绝： -
Tier 2； - Influence 低于 1000； - 无封地； - 小 Clan； -
只有少量成年贵族。

只要其普通 Clan 资格有效、关系/兼容性/利益判断通过，就允许加入。

## 18.3 Clan relation gate 测试

使用注入关系读取器或纯函数测试： - Leader relation -61：拒绝； - Leader
relation -60：拒绝； - Leader relation -59：进入下一关； - 普通成员
relation -81：拒绝； - 普通成员 relation -80：拒绝； - 普通成员 relation
-79：进入下一关； -
关系门槛失败时，后续兼容性/政治实力/利益模型不得被调用（短路断言）。

不要在单元测试中伪造 `FactionManager` 静态 Native
行为；模型应允许注入只读 relation provider，以便验证短路顺序。

## 18.4 Trait 兼容性测试

覆盖： - `NPCPoliticalDifferencesWithNPC` true/false； - Raw
`NPCPersonalityClashWithNPC` 0、40、超过 40； - 评分边界 20、50； - 与
Leader 兼容但与某普通成员严重冲突； - Trait helper 输入缺失时
Unavailable，不误判为 0 冲突。

## 18.5 Power Snapshot 测试

覆盖： - 60/30/10 权重不变； - `CaptureCurrent`
包含所有当前城镇/城堡； - `CaptureCurrent` 不排除任何 target； - 旧
`Capture` 的目标排除/recipient 投影语义完全不变； - Share 与 Relative
的区别； - BlocShare 使用 Share 累加； - Snapshot 包含 Kingdom 全部合格
Clan； - 不会只传 Bloc 成员导致分母失真； - NaN/Infinity 输入走
Unavailable/异常路径，不变成默认 0。

## 18.6 Fief/Office/Counter-Bloc 独立利益测试

Fief： - 0/1/2/3+ fief demand band； - 关系支持因子边界； -
FiefOpportunityScore 阈值； - 不把村庄计为 Fief； -
不声称评分是获得封地概率。

Office： - 非 RulingClan Leader：OfficeOpportunity 不可用/不通过； -
RulingClan Leader + 空缺 + 合格 Hero：可产生机会； - 没有空缺：0； -
OfficeConfig 禁用：0； - 已持有其他官职的 Hero 排除； - Marshal
不进入普通直接任命机会； - 不调用 TryAppoint，不实际任命。

Counter-Bloc： - Applicant 与 X 敌对，Target Bloc 也与 X
敌对：可产生； - Applicant 与 X 敌对但 Target Bloc 不敌对：0； - Target
Bloc 与 X 敌对但 Applicant 不敌对：0； - 关系未达到 -40：不视为敌对； -
Leader relation 敌对和跨成员 pair 敌对路径； - PowerBalance
低时评分降低； - 不读取战争状态/WarDisposition/WarPotential； -
同一个敌对 Bloc 不重复计分。

## 18.7 创建/加入/接纳流程测试

-   只有一个 Clan：不创建 Bloc；
-   两个 Clan 双向通过：创建两个成员 Bloc；
-   Join 通过、Admission 失败：不创建/不加入；
-   Admission 通过、Join 失败：不创建/不加入；
-   Founder 无任何接受者：不创建单人 Bloc；
-   同一 Clan 不能加入两个 Bloc；
-   同一周同一个 Clan 不能加入多个 Bloc；
-   一个 Kingdom 的 Clan 不能加入另一个 Kingdom 的 Bloc；
-   达到 MaxBlocCount 时不创建新 Bloc；
-   小贵族可以成为普通成员；
-   Leader Influence 降低后已有 Bloc 仍保留；
-   创建失败没有半成品记录。

## 18.8 存档测试

至少完成静态检查： - 新 SaveableTypeDefiner ID 全仓唯一； - class/field
ID 不冲突； - container definitions 正确； - 所有新 SyncData keys
唯一； - 旧存档缺少新 key 时初始化为空； - 保存数据不包含 Native
Campaign/Clan/Kingdom 引用； - 运行时索引可由持久化记录重建。

如果没有真实 SaveSystem round-trip harness，必须将真实存档往返标记
`BLOCKED`，不能用反射构造对象冒充存档测试。

## 18.9 Build 与静态检查

从仓库根目录执行：

``` powershell
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj --no-restore -c Debug

powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\ModifiedPolitics\tests\Test-PoliticalBloc.ps1

git diff --check
```

如果测试脚本或构建参数与当前本地项目不一致，先检查现有脚本与
csproj，不要猜测路径。

------------------------------------------------------------------------

# 19. 验收矩阵

Codex 最终报告必须包含以下表格，逐项填写 `PASS / FAIL / BLOCKED`。

  ID     验收项                   预期证据
  ------ ------------------------ ---------------------------------------
  PB01   Preflight                本地 branch、HEAD、git status、AGENTS
  PB02   Leader 创建资格          边界测试
  PB03   普通成员资格             小贵族无门槛测试
  PB04   Clan relation 第一关     边界与短路测试
  PB05   Trait 兼容性             Native Helper 语义与边界测试
  PB06   Snapshot 复用            Share/Relative 与 CaptureCurrent 测试
  PB07   Fief Opportunity         独立局部评分测试
  PB08   Office Opportunity       权限与资格测试
  PB09   Counter-Bloc Alignment   共同敌对 Bloc 测试
  PB10   JoinWillingness          完整链式决策测试
  PB11   AdmissionWillingness     完整链式决策测试
  PB12   双向创建                 至少两个 Clan，双方通过
  PB13   双向加入                 双方同意才写 membership
  PB14   唯一成员归属             一 Clan 最多一个 Bloc
  PB15   周评估幂等               同周重复事件不重复变更
  PB16   生命周期清理             Clan/Kingdom 无效状态清理
  PB17   SaveDefiner              全仓 ID 检查
  PB18   SyncData                 新旧存档初始化与 key 检查
  PB19   Localization             XML + placeholder parity
  PB20   Debug Build              实际构建输出
  PB21   Unit tests               实际测试输出
  PB22   Game runtime             实际游戏测试；未运行则 BLOCKED
  PB23   Save round-trip          实际存档往返；无 harness 则 BLOCKED
  PB24   Scope                    `git diff` 仅限本任务授权文件

最终交付还必须提供： - Base HEAD / New HEAD； - 新增/修改文件清单； -
每个 Model 的职责； - 每个拒绝原因及日志样例； -
实际运行的命令与结果； - 未执行的测试及原因； - 发现的既有风险； -
`NEXT_PHASE_ALLOWED: YES/NO`。

------------------------------------------------------------------------

# 20. 推荐施工顺序与停止点

Codex 应分成可独立验证的步骤，不要一次性生成大量未经验证的代码。

## Step 1：现有 API 与存档审计

-   完成本地 Preflight；
-   确认 Native API 签名；
-   确认 SaveDefiner IDs；
-   确认 Snapshot 的当前状态入口；
-   确认本地化与日志路径。
-   输出审计结果，确认没有阻塞后继续。

## Step 2：纯 Model 与测试

先实现： - `PoliticalBlocRules` - `PoliticalBlocEligibilityModel` -
`BlocJoinWillingnessModel` - `BlocAdmissionWillingnessModel` -
`BlocPoliticalPowerModel` - `BlocBenefitModel` -
`CounterBlocAlignmentModel` - `BlocDecisionResult`

此步骤不写存档、不注册 Behavior、不修改 Main。

先完成关系短路、Trait 评分、Power
Snapshot、三种利益局部评分的纯模型测试。

## Step 3：Domain 与 Persistence

实现： - `PoliticalBlocRecord` - `PoliticalBlocMembershipRecord` -
`PoliticalBlocSaveDefiner` - SyncData keys - 加载后结构验证和索引重建。

检查 SaveableTypeDefiner 全仓 ID 唯一、字段编号固定、容器注册正确。

## Step 4：Service

实现唯一写入口： - TryCreateBloc； - TryJoinBloc； - TryRemoveMember； -
TryDissolveBloc。

完成事务前置条件、重复调用幂等、唯一归属和最小两人不变量测试。

## Step 5：AI Coordinator 与 Behavior

实现： - WeeklyTickEvent； - 周序号防重； - Kingdom 分组； - 当前 Power
Snapshot 每 Kingdom 每周只构建一次； - 创建候选排序； -
创始成员双向判断； - 独立 Clan 加入现有 Bloc； - 双向 Join/Admission； -
玩家 Clan 排除； - 无效成员清理； - Main.cs 注册一次。

## Step 6：Diagnostics 与 Localization

增加： - 阶段拒绝日志； - 创建/加入/清理/解散状态变化日志； -
诊断去重； - 玩家 Kingdom 日志过滤； - 中文翻译与 placeholder parity。

## Step 7：Build、测试与审查

-   Debug build；
-   Test-PoliticalBloc.ps1；
-   XML 检查；
-   SaveDefiner/SyncData key 全仓检查；
-   `git diff --check`；
-   完整 `git diff` 审查；
-   逐项填写验收矩阵。

任何必需步骤失败，必须报告 `FAIL` 或 `BLOCKED`，不得伪报 PASS。

------------------------------------------------------------------------

# 21. Phase 1 完成后的预期行为示例

## 示例 A：小贵族创始派系

-   Clan A：Tier 4、Influence 1200、有一座城堡；
-   Clan B：Tier 2、Influence 250、没有封地；
-   A 满足 Leader 创建资格；
-   B 不需要满足 Leader 资格；
-   B 与 A 关系通过第一关；
-   Trait 兼容性通过；
-   A 的政治实力及 B 的预期利益通过局部判断；
-   A 的 AdmissionWillingness 通过；
-   B 的 JoinWillingness 通过；
-   最终创建 A Leader + B Member 的两人 Bloc。

这验证小贵族可以加入/组成政治集团，而不需要小贵族自己达到 Tier
4、Influence 1000 或拥有封地。

## 示例 B：关系差不能被政治实力抵消

-   Applicant 与目标 Leader relation = -75；
-   目标 Bloc 政治实力占比 70%；
-   Applicant 与该 Bloc 的敌对派系共同反对第三方。

仍然必须在 Stage 1 拒绝。不得因为 Bloc 很强或共同敌对收益高而加入。

## 示例 C：敌对派系结盟

-   Applicant 与 Bloc X 敌对；
-   Target Bloc Y 与 X 敌对；
-   Applicant 与 Y Leader relation 通过；
-   Trait 兼容性通过；
-   Y 的政治实力足以产生有效制衡；
-   CounterBlocAlignmentScore 达到独立门槛。

Applicant 可以因为共同政治对手而加入 Y，即使其主要封地需求不高。

## 示例 D：非王党不能承诺官职

-   Bloc Y 的 Leader 不是 RulingClan；
-   Y 成员中有多个 Hero 符合官职资格；
-   王国存在空缺。

Y 不能把普通官职任命当成自己能直接兑现的利益。OfficeOpportunity
不通过；Applicant 仍可因为封地或 Counter-Bloc Alignment 加入 Y。

## 示例 E：Leader 花费 Influence 后不失去派系

-   A 创建 Bloc 时 Influence = 1400；
-   后续因政治活动降至 800；
-   A 仍有有效 Clan 和 Kingdom；
-   Bloc 不因 Influence 低于 1000 自动解散，A 继续担任 Leader。

------------------------------------------------------------------------

# 22. 最终施工约束总结

Phase 1 的核心不是创建一个派系名单，而是建立一套可解释的双向组织决策：

``` text
Leader 创建资格
    Tier >= 4
    Clan.Influence > 1000
    至少一座真实城镇/城堡
            |
            v
寻找创始成员
            |
            v
JoinWillingness（申请者）
    1. Clan relation 硬门槛
    2. Trait 兼容性局部评分
    3. PoliticalPowerSnapshot
    4. Fief Opportunity
    5. Office Opportunity
    6. Counter-Bloc Alignment
            |
            v
AdmissionWillingness（Leader）
    1. Clan relation 硬门槛
    2. Trait 兼容性局部评分
    3. 新增政治实力
    4. 领导权风险
    5. 内部冲突
            |
            v
双方均通过
            |
            v
创建 / 加入 Bloc
```

必须始终保持： - 没有一个综合总分； - 硬门槛失败立即短路； -
每种利益独立评分、独立过门槛； - 关系与政治实力来源于真实 Native/Mod
数据； - 普通小 Clan 可以成为成员； - Leader
的创建门槛不变成成员门槛； - 派系不能支配成员的 Clan Influence； -
不使用 WarTendency、WarPotential 或 PoliticalDistance； -
不修改封地投票、官职任命和本体决议； - 旧存档无 Bloc 时所有 Clan 保持
Independent； - 只报告实际验证过的结果。

**Codex 只实施本文 Phase 1。Phase 1
完成并验收后，再单独设计自愿退出、驱逐、Leader 继任、Bloc Split、UI
以及封地/官职政治协调。**
