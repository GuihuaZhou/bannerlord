# ModifiedPolitics 封地分配：多轮氏族政治合作、最终阵营关系与君主关系成本施工方案

- 目标仓库：`GuihuaZhou/bannerlord`
- 目标分支：`main`
- 核查基线：[`fb054e5d9e8d274d5f1d89304cf81183077c6872`](https://github.com/GuihuaZhou/bannerlord/commit/fb054e5d9e8d274d5f1d89304cf81183077c6872)（`fix(ModifiedPolitics): restore native kingdom election visibility bindings`）
- 核查日期：2026-12-12
- 本地工作目录：`D:\workspace\bannerlord`
- 目标模块：`ModifiedPolitics`
- 文档性质：施工指令与验收规范，不代表已实现。本文作者只读取远端源码，未修改仓库、未编译、未部署。
- 执行方式：在同一任务内完成本文所有已授权阶段；阶段之间执行必要检查，不要求用户反复确认常规实现细节。若硬性安全或测试门禁阻断，按 `AGENTS.md` 如实报告，不擅自跳过。

## 0. 优先级与最新纠正（必须先读）

以用户明确要求、当前实际源码、仓库 `AGENTS.md` 为实施依据。本方案取代此前关于单轮合作、候选人关系结算的相冲突设计，以及关于「等待玩家正式确认之后才启动 AI 多轮投票」的早期设想。

**最新用户纠正：只有玩家实际打开投票 UI 界面，或玩家不参加、到期自动处理时，才允许 AI 执行多轮投票。当前 MOD 本身已经禁止提前投票，这个时间约束必须保留。**

具体而言：

1. 封地申请通知的创建、展示、关闭、选择申请/不申请、申请窗口到期、正式选举时间设置、地图/王国界面的候选检查均不得提前运行投票模拟。
2. 实际接受进入投票 UI（现有 `OpenElection` → `PrepareElection(..., true)`）时，运行且只运行一次 AI 多轮合作，之后 UI 展示结果。**不等玩家点击最终确认才启动，也不在玩家点击卡片、选择档位、刷新界面时重跑。**
3. 未进入投票 UI 的决议，达到现有正式选举截止时间时，由现有自动处理路径 `PrepareElection(..., false)` 运行一次合作后进行裁决。
4. 玩家担任君主且需要强制裁决的决议，继续沿用已有强制 UI 流程，不通过自动结算绕过玩家裁决。
5. 已准备的决议继续使用 Coordinator 的 Campaign 内存快照缓存，正常重开、重绘、预览和确认均不得随机重抽。仅在现有明确失效情形（如资格集合、君主发生变化）后，允许按原有正式入口重新准备；不得把失败当作刷新抽签机会。
6. 多轮合作中的每张选票仅为投票意向；所有影响力和关系变化只能在最终裁决执行阶段发生一次。

## 1. 范围与最终规则

### 1.1 已确认的行为

| 项目 | 施工目标 |
| --- | --- |
| AI 合作参与者 | 所有合资格的普通 AI 氏族，包括已申请和未申请者，排除玩家与君主 |
| 候选资格 | 现有申请阶段决定；合作期间不改变，不因转投/弃权取消 |
| 君主普通选票 | AI 君主申请则以原申请档位支持自己，否则弃权；不参与合作调整 |
| 玩家普通选票 | 玩家申请时按实际库存、实际报价选择最高可支付档位支持自己，不受 AI 名义预算限制；不参与合作调整 |
| 多轮算法 | 每轮每普通 AI 氏族一次决策，最多 3 轮，每轮洗牌，立即更新票数 |
| 可选策略 | 保持原意向、支持自己（限已申请）、支持其他候选人、调整投入、撤回至弃权 |
| 自身基础收益 | `0.5 * ClanValue`，不按已有封地数量额外修正 |
| 合作基础收益 | `maxThreat - threat(candidate)`，不新增独立好友系数 |
| 竞争力 | 排除自身旧票后，按新票加入的相对竞争力平方 |
| 合作威胁关系修正 | 0.5～1.5，保留 ±20 中立区和 SmoothStep |
| 主观投票成本 | `20 * 实际承诺报价 / 影响力库存` |
| 合作最低预算 | 基础收益 ≥ 30 时名义预算至少 20，仍须实际可支付 |
| 切换阈值 | 收益增量至少 1；无正收益时允许弃权 |
| 随机性 | 仅每轮决策顺序的 Fisher-Yates 洗牌；不新增收益噪声、概率裁决等 |
| 关系结算 | 最终政治阵营，双方最终有效票决定普通关系；中间过程无后果 |
| 君主政治净收益 | 增加按氏族相对实力加权的关系机会成本 |
| 实际裁决费用 | 保持 `IndependentSmoothStepV1` 计算、减免、舍入与实际扣费不变 |
| 君主自身扩张收益 | 保留完整 `ClanValue`，不引入边际收益衰减 |
| 其他君主成本 | 不新增固定成本、合法性成本、军事因素、普通投票费用主观增量或随机性 |
| 存档 | 不新增存档字段/类型/SaveId，不增加跨决议联盟状态 |

### 1.2 未逐项确认的实施默认值与边界裁定

用户表示总体讨论已足够并要求施工方案，以下为使实现可执行的明确默认值，而非声称用户单独确认过：

- 君主关系成本基础转换系数 `5.0`；实力权重 `clamp(S, 0.5, 2.0)`。将二者定义为业务模型内集中常量，便于下一次平衡调整；不新增 MCM、XML 或存档配置。
- 普通关系双方投入基数相加，同阵营为正，不同阵营为负；沿用现有每次 ±10 和实际 ±100 边界。
- 关系成本采用带符号的机会成本，关系改善可降低成本；同一议会基准比较所有合法候选人（包括并列最高票），不将并列视为推翻。无有效议会基准时关系机会成本为 0，保留现有无票裁决。
- 自身初始意向使用原申请结果的档位及预算；合作候选人每个只评估一个最高可支付档位，不穷举所有四档；额外评估合法原策略作为滞回比较基准。
- 玩家已申请且实际打开 UI：按当前库存确定固定的最高可支付自投意向，**在 AI 多轮前作为种子**；保留原有玩家明确确认的提交/结算入口，不把打开 UI 变成实际扣费或自动分封。玩家无可支付档位时固定弃权。
- 玩家未申请：保持现有手动投票/弃权；AI 在实际打开 UI 时先完成多轮，未确定的玩家意向不作为种子。玩家确认时只合并其一次手动选票，不再运行 AI 合作。这样满足最新的启动时机约束，且不预测玩家选择。
- 普通玩家未打开 UI 而到期：保留当前 `interactive=false` 未参加普通投票的语义，不替玩家自动扣除影响力；即便此前申请，其候选资格仍保留，缺席普通票按 0 处理。玩家明确进入 UI 后的待确认快照沿用原有交互生命周期，不擅自新增强制超时处理或自动扣费。此边界是对「不参加超时处理」与「申请后最高档位」的保守兼容裁定，若本地源码已有明确相反的用户规则，报告冲突而不是暗自改写。
- 玩家君主：保留明确裁决 UI，不自动替其选择获封者。若其明确申请，在实际打开强制/手动裁决 UI 时按最高可支付档位形成固定普通自投意向，普通票与裁决费用在现有最终确认时统一展示及扣除；不申请则无普通票。此处为统一君主/玩家规则的实施默认值，应有专门测试。
- 不新增收益模型的随机项；既有申请窗口、正式选举日期随机延迟不是多轮算法的一部分，保持现状。

### 1.3 明确不做

不改封地估值、申请阈值、AI 自投预算、政治实力 60/30/10、君主扶持收益/忠诚/权力集中/直接威胁公式、君主旧威胁关系修正、投票技能和政策减免、低影响力兜底、普通扣费规则、本体其它王国决议的关系规则。不得修改其它模块、重构无关 UI、替换 Harmony 接管入口、调整 SaveableTypeDefiner、创建长期政治联盟、预扣影响力或提前更新关系。禁止通过提高实际裁决费用倍数来实现此次政治约束。

## 2. 实施前检查与源码地图

在 PowerShell 中执行：

```powershell
Set-Location D:\workspace\bannerlord
git rev-parse --show-toplevel
git branch --show-current
git rev-parse HEAD
git status --short
Get-Content .\AGENTS.md
Get-ChildItem .\ModifiedPolitics -Recurse -Filter AGENTS.md | Select-Object FullName
```

读取适用于实际修改目录的所有 `AGENTS.md`。远端核查时 `ModifiedPolitics/AGENTS.md`、`ModifiedPolitics/ModifiedPolitics/AGENTS.md`、`ModifiedPolitics/ModifiedPolitics/SettlementAllocation/AGENTS.md`、`ModifiedPolitics/tests/AGENTS.md` 未找到（404），本地可能更新，必须重新核对。若 HEAD 不同，使用实际源码适配，不回退到本文基线、不覆盖未提交内容；如果行为规则冲突须明示。当前构建目标 `netstandard2.0`，有现存 ModifiedArmy 项目引用，不新增依赖，不改其它模块源码。

以下路径均以 `ModifiedPolitics/ModifiedPolitics/` 为前缀，测试以 `ModifiedPolitics/tests/` 为前缀：

| 文件 | 已核查的职责/关键方法 | 施工重点 |
| --- | --- | --- |
| `SettlementAllocation/Models/SettlementAllocationModel.cs` | `CalculateElection` 申请→初始自投→仅未申请 AI 单次合作 | 全部普通 AI、固定种子、只在既有正式入口运行 |
| `SettlementAllocation/Models/SettlementClaimApplicationModel.cs` | `Evaluate`、`CalculateThreshold` | 保持申请与预算，只复用结果 |
| `SettlementAllocation/Models/SettlementCooperationVoteModel.cs` | `Run` 两个重载、`Shuffle`、`InvestmentLimit`、`PayableTier` | 多轮局部意向替换、纯算法测试入口 |
| `SettlementAllocation/Domain/SettlementCooperationVote.cs` | `CooperationThreat`、`CooperationVoter`、旧单轮诊断 | 拓展为轮次、策略、收益和原因诊断；不入存档 |
| `ClanCooperation/Models/ClanCooperationModel.cs` | `BaseThreat`、`RelationFactor`、`IdeologyFactor`、旧 `Competition` | 仅合作威胁关系修正独立入口；不影响君主旧修正 |
| `ClanCooperation/Models/ClanPoliticalPowerSnapshot.cs` | `Capture`、`Share`、`Relative`、`GetInputs` | 只读复用 |
| `SettlementAllocation/Domain/ClanVote.cs` | 不可变承诺记录 | 最终一人一票；必要时保留可选净收益诊断字段 |
| `SettlementAllocation/Domain/SettlementElectionResult.cs` | 不可变选举快照、`WithPlayerVote`、最高票/支持率 | 固定玩家种子和待确认语义，避免重复合并 |
| `SettlementAllocation/Coordinators/SettlementAllocationCoordinator.cs` | `Tick`、`PrepareElection`、`OpenElection`、`SubmitPlayerVote`、`CheckSnapshot`、`TryResolveElection` | 触发时序、缓存与提交校验，现有入口不变 |
| `SettlementAllocation/Behaviors/SettlementAllocationBehavior.cs` | `SyncData` 保存 `_modifiedPoliticsSettlementClaimStates` | 不改保存 |
| `SettlementAllocation/Presentation/SettlementElectionVM.cs` | `Open`/`Bind`/`PreviewVotes`/`PreviewRate`/`CanConfirm`/`RelationChangeText` | 固定档位、票数去重、关系提示新语义 |
| `SettlementAllocation/Presentation/SettlementElectionOptionVM.cs` | 四档投票 UI、`Tally` | 必要绑定调整，保持原布局 |
| `SettlementAllocation/Models/SettlementRelationModel.cs` | `Calculate`、`VoteDelta`、`ClampDelta`、`ClampTarget` | 最终阵营两两结算，共享只读关系预测 |
| `SettlementAllocation/Domain/SettlementRelationChange.cs` | 关系变更计划 | 保持领袖/氏族身份验证及结构语义 |
| `SettlementAllocation/Models/SettlementResolutionModel.cs` | `Evaluate`、`SelectAi`、`Calculate`、`ValidateVotes`、`CheckPayment`、`ApplyLowInfluenceFallback` | 加权关系成本计算、最终计划复用，不改费用 |
| `SettlementAllocation/Domain/SettlementRulingEvaluation.cs` | `Subjective`、`Net`、`MatchesQuote` | 独立 `RelationCost` 及诊断；费用接口不混用 |
| `SettlementAllocation/Models/RulerPoliticalInterestModel.cs` | 现有 `Evaluate` | 保留全部政治收益公式 |
| `SettlementAllocation/Models/SettlementOverrideCostModel.cs` | 实际报价、限制、影响力主观成本 | 不改数学公式 |
| `SettlementAllocation/Services/SettlementResolutionService.cs` | `Execute`、`ReadRelationship` | 保持唯一写入口，复用原生关系读取/身份校验 |
| `SettlementAllocation/Diagnostics/SettlementAllocationDiagnostics.cs` | 申请/合作/裁决/执行日志 | 轮次及关系成本分解、汉化、避免重复 |
| `ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml` | 中文资源 | 仅新增/更新必要本地化键 |
| `SettlementAllocation/Patches/SettlementAllocationPatches.cs` | 本体接管、屏幕及事件 | 原则上不改；确认接管路径不受影响 |

核查本体反编译：`code/KingdomElection.cs`、`code/KingdomDecision.cs`、`code/SettlementClaimantDecision.cs`、`code/DefaultClanPoliticsModel.cs`、`code/FactionManager.cs`、`code/CharacterRelationManager.cs`、`code/ChangeRelationAction.cs`、`code/DefaultDiplomacyModel.cs`。特别注意 `FactionManager.GetRelationBetweenClans` 的政治评分输入与实际英雄关系结算 API 并不等价。不要用前者代替后者计算实际关系变化边界。

## 3. 阶段一：正式投票触发和固定种子

### 3.1 现有调用链（已核查）

- `EndAddition` 设置申请截止时间并创建申请通知，或 `ScheduleElection` 设置正式选举时间。
- `Respond`/`ScheduleElection` 仅保存玩家申请决定与正式时间；不调用 `CalculateElection`。
- `SettlementElectionVM.AskToOpen` 在确认进入 UI 前只展示询问。
- `SettlementElectionVM.Open` → `Coordinator.OpenElection` → `PrepareElection(decision, true)`。
- `Tick` 在正式时间到期且不需要玩家君主裁决、没有已准备缓存和失败标记时调用 `PrepareElection(decision, false)`，随后 `TryResolveElection`。
- `PrepareElection` 使用 `_preparing` 防重入、`_elections` 缓存、`_failedPreparation` 失败去重。
- 当前 `CalculateElection` 先评估申请，初始化所有 AI 申请者自投，然后只让未申请 AI（含未申请君主）合作一次；玩家不参加此轮计算。
- 当前 `SubmitPlayerVote` 通过 `WithPlayerVote` 追加玩家普通票，之后裁决，正常不重算 AI。
- 现有 `SettlementElectionResult` 仅运行期数据，`WithPlayerVote` 重建只读集合，`HighestVoteClans` 由真实票数推导。

### 3.2 新流程（禁止新提前投票入口）

```text
封地加入现有决议队列
  └─ 申请通知/申请窗口/登记玩家申请状态/安排正式时间（禁止 AI 投票）
      ├─ 玩家实际进入投票 UI（interactive=true）
      └─ 未参加 UI，正式选举到期（interactive=false）
          ↓ 既有 PrepareElection，仅一次
          计算现有申请结果、冻结候选人与政治实力
          初始化 AI 自投/弃权、君主固定票、符合条件的玩家固定意向
          执行最多三轮 AI 普通氏族合作（纯计算）
          形成并缓存不可变 AI 最终意向
          ├─ 普通玩家申请者：展示固定最高可支付自投、等待明确确认
          ├─ 普通玩家未申请：展示 AI 票，允许现有手动投票或弃权
          ├─ 自动到期：缺席玩家普通票为零，直接 AI 裁决
          └─ 玩家君主：展示最终议会票、合法裁决选项及实际费用
          ↓
          正式选票锁定（不重新洗牌或再跑合作）
          计算君主合法候选人费用、政治净收益与关系机会成本
          现有服务正式执行一次
```

### 3.3 玩家固定意向的实现契约

新增纯函数/共享报价辅助入口（可放现有 `SettlementVoteQuoteModel` 或 `SettlementCooperationVoteModel.PayableTier` 的可复用部分）：

```text
HighestPayablePlayerVote(decision, player, stock):
    for w in [4,3,2,1]:
        q = QuoteForCommitment(decision, player, w)
        if q > 0 and q <= stock: return (player, player, q, w)
    return (player, null, 0, 0)
```

- 玩家预算使用实际报价而非名义金额。例：有 FlexibleEthics 时库存 105 足以支付 150 名义档的实际 105；库存 104 则下降到可支付档。
- 仅在实际正式入口、合法申请者且具备参加该次投票的条件时计算。禁止申请对话或通知提前生成固定票。
- 普通玩家已申请：将该固定意向作为 AI 多轮输入，但 `RequiresPlayerVote` 仍为 true，不能在 UI 打开时进入实际结算。推荐在快照中使用独立只读 `PreparedPlayerVote` 表示待确认固定种子，`Votes` 包含最终 AI 票而不重复包含未确认普通玩家票；模型内部的 tally 包含种子，UI 预览统一包含该种子一次。亦可采用快照中统一存放种子并在提交时替换而非追加，但必须保证所有计票、日志和原生桥接只有一条票记录且明确待确认。不要同时建立两个可变票本。
- `GetPlayerVoteCost`、`SubmitPlayerVote` 服务层校验：固定申请者仅允许该目标和档位（0 档时仅允许弃权）；检查当前合法性、库存、实际原生报价及快照身份。不能只靠 UI 隐藏低档按钮。未申请玩家仍用原有可选择档位/弃权路径。
- 若待确认固定意向与当前最高可支付档或实际报价不再一致，不能悄悄变票使已完成的合作失去依据，更不能未经同意扣费。提示报价/条件变化，沿原有快照失效/显式重新进入机制处理；仅真实条件变化允许一次新的准备，普通 UI 刷新与失败重试禁止重抽。实现时避免引入全局重试缓存或任意回滚。
- 玩家君主的固定普通票直接进入已准备普通票集合（无 `RequiresPlayerVote`），最终仍须其明确选择裁决对象；`PreviewPlayerRuling` 的费用必须包含该普通票可能的胜负费用，`MatchesQuote` 保持有效。
- 无候选人、仅一个候选人、玩家被排除为候选但仍合资格投票、无实际可支付票、玩家不在该王国均须覆盖。

### 3.4 UI 修改边界

保持最新 `fb054e5d` 的本体决议可见性绑定、选票档位 20/60/100/150 和现有两行两列样式。不要把本体 `SupportWeights` 扩展为非法枚举。

- 已申请普通玩家打开 UI 后默认高档自投为已选择意向（或无可支付档的弃权），不再允许选择低档/其他候选人/任意弃权来改变已用于合作的固定意向；仅保留明确确认。
- 未申请玩家按原有手动 UI 操作。`PreviewVotes`/`PreviewRate` 对玩家票只计算一次，不因 `_selected`/`_weight` 与固定种子重复累加。
- `RelationChangeText` 当前遍历 `ClaimantClans`，必须改成最终 AI 阵营与当前拟提交玩家普通票的两两关系。展示普通投票预计关系变化（单次 ±10 和可知边界）；如未裁决，不宣称最终关系已经确定，说明君主裁决/授予奖励另计。仅只读计算，不跑合作、不实际改关系。
- 不因改模型而改其它王国决议 UI；检查现有 `IsVoting`/`IsRuling`、`CanConfirm`、`CanAbstain`、`CanEndDecision`、`CurrentStageIndex` 和 `RefreshBindings` 一致性。仅需新增/调整与固定票、关系提示相关的本地化键。
- 关闭重开、重复点击卡片、hover tooltip、Gauntlet 帧刷新、支付预览和实际结算前复核均不得执行多轮投票。已准备的 AI 票不能随玩家手动预览变动。

## 4. 阶段二：多轮氏族政治合作模型

### 4.1 数据与不变量

定义 `N` 为全部合资格投票氏族数（包含君主、玩家、弃权者、被排除申请但有投票权的氏族），`M` 为固定合法申请者数。`R<=3`。

- 冻结 `EligibleVoters`、`ClaimantClans`、AI 申请评估、`ClanPoliticalPowerSnapshot`。各氏族综合实力仍按现有经济60、影响力30、成年领主10计算；不把意向承诺从影响力库存中减去。
- 初始意向：AI 申请者使用 `ToSelfVote()`（零票统一规范为弃权；原申请评估仍保留原始信息），普通未申请者弃权；AI 君主仅按申请结果固定自投，否则弃权；玩家按第3章规则加入固定种子或缺席。
- 所有 AI 普通合资格氏族均有决策机会，包括无地零票申请者、原申请被拒的氏族；未申请者不得自投但可支持其他合法候选人。
- 一个投票者最多一个 `(target, weight, commitment)`，无票为 `(null,0,0)`；正票目标必须是候选人，`weight` ∈ 1..4，`commitment` 为正的实际可支付报价。当前旧 `ValidateVotes` 允许零票自目标，若为兼容旧快照保留接受能力，新模型只输出规范弃权。
- `votesByVoter` 为此次局部计算唯一可变意向；`totalsByCandidate` 是其衍生计票，更新要保证一致。最终从字典导出稳定顺序的一份只读列表，而不是每轮向原列表追加。
- 对每个普通 AI 缓存一次 `I_i`、性格、政治倾向、关系矩阵的只读结果、各候选人威胁、各档原生报价、各候选人的最高可支付档位。所有迭代使用相同数据；不新建存档、Campaign 外静态对象或持久阵营记录。

### 4.2 政治威胁

对投票者 i、候选人 j，使用「j 获封」同一假设情景下双方相对实力：

```text
S_observer = power.Relative(i, j)
S_candidate = power.Relative(j, j)
baseThreat = 20 * (0.7 * max(0, S_candidate - S_observer)
                  + 0.3 * max(0, S_candidate - 1))
x = clamp((abs(relation(i,j)) - 20) / 80, 0, 1)
smooth = x*x*(3-2*x)
relationFactor = 1 - 0.5*sign(relation)*smooth
threat(i,j) = baseThreat * relationFactor * ideologyFactor
```

`ideologyFactor` 完全沿用 `ClanCooperationModel.IdeologyFactor`：候选人是君主且观察者威权主义为正乘0.6；寡头主义为正且候选人为君主乘1.2；平等主义为正乘1.2；组合按乘法。没有针对玩家的特殊项。

`Tmax(i) = max(threat(i,j))`，遍历所有固定候选人，包括自身（如有资格）；无候选人时为0。自身威胁仅参与最大威胁参考，不替代自投收益。

| 原始关系 | 合作威胁系数（新） |
| ---: | ---: |
| -100 | 1.5 |
| -80 | 1.421875 |
| -60 | 1.25 |
| -20～20 | 1.0 |
| +60 | 0.75 |
| +80 | 0.578125 |
| +100 | 0.5 |

**关键隔离：** 当前 `ClanCooperationModel.RelationFactor` 被 `RulerPoliticalInterestModel` 共用，旧范围0.8～1.4。不要全局替换旧函数。推荐新增明确的 `SettlementCooperationRelationFactor`（可共用 SmoothStep 算法），或向 `CooperationThreat` 显式传入关系因子；只在本次封地普通贵族合作计算使用新范围。旧君主公式及其他调用仍保持原关系因子。避免将关系再次乘到合作收益上。基础威胁为0时仍为0，是本次接受的特性。

### 4.3 自投、合作、弃权的收益与预算

基础收益：

```text
B_self(i) = 0.5 * AiClaimEvaluation[i].Value.ClanValue
B_coop(i,j) = max(0, Tmax(i) - threat(i,j))      # j != i
B_abstain = 0
```

不按已持有封地数量再修正0.5；原申请阈值、自投预算的无地规则保留。候选人转投后仍可在后续轮重新自投。

自投预算：复用原申请 `Weight`、`Cost` 或相同报价快照下 `InvestmentLimit` 和 `PayableTier`，不得用合作预算提高自己的档位。原自投名义预算（无地150；有地 `min(150, max(20, I*min(0.5,V/2000)))`）原样保留。对原零票申请者无额外免费票。

合作预算：

```text
P_i = 1 + 0.1*clamp(Generosity,-2,2) - 0.1*clamp(Calculating,-2,2)
L_raw = I_i * min(0.15, B_coop / 250) * P_i
L = min(150, max(L_raw,20))   if B_coop >= 30
L = min(150, L_raw)           otherwise
```

预算基于基础收益，不能用竞争力修正后收益、净收益或已有票数反向计算预算。档位的名义上限仍为0/20/60/100/150；用 `SettlementVoteTierModel.TierForLimit` 转换，并用 `PayableTier` 从目标档向下检查原生实际报价。最低20不是赠送影响力：库存不足实际报价仍为0票。`B_coop <= 0` 时不生成正票合作选项。

### 4.4 竞争力与净收益

轮到投票者 i 时，先临时从当前总票数中移除 i 原意向的票（若原来有票）。令移除后的各候选人票数 `W_j`，`Wmax=max_j W_j`。候选策略档位 `w` 对候选人 j 的竞争力：

```text
C(i,j,w) = min(1, (W_j + w) / max(1, Wmax)) ^ 2
D(i,w) = 20 * actualQuote(i,w) / I_i
U_self = B_self * C - D
U_coop = B_coop * C - D
U_abstain = 0
```

- 仅使用真实票数，不使用名义影响力总投入或折扣后的金额作为 `W_j`。`Wmax` 使用移除旧票后、加入任何待评估新票前的统一快照。所有候选策略共享这一分母。
- 无有效票时 `Wmax=0`，任何合法正票候选策略竞争力1；弃权直接收益0，无除零。
- `I<=0` 不存在正票策略；禁止 NaN/Infinity、负预算、非法报价、负 tally。
- 此竞争力是启发式收益权重，不是获封概率，不预测君主行为。旧 `ClanCooperationModel.Competition`/`CalculateCooperationScore` 的单轮公式不得叠加；核查是否有其它使用方后再决定保留或删除旧死代码和旧诊断，不能改变无关业务。

### 4.5 每轮策略选择、停止条件与随机源

每个候选人只评估最高可支付合法档位；保留原合法意向作为额外比较项，不要求枚举所有档位。原意向收益同样用已移除旧票的当前票数重新算，不能复用上一轮旧收益。

```text
current = initial intentions (fixed + adjustable)
seen = { canonicalState(current) }
for round = 1..3:
    order = stableIdOrdered(ordinaryAI)
    Shuffle(order, nextExclusive)          # 现有 Fisher-Yates/MBRandom.RandomInt
    changed = 0
    for voter in order:
        old = current[voter]
        remove old weight from totals
        Wmax = max(totals)                 # 只求一次
        evaluate all eligible positive strategies + abstain + valid incumbent
        if all positive strategies U <= 0:
            chosen = abstain              # 即使差值不足1，也能退出无收益票
        else if old invalid or (old.weight > 0 and old.U <= 0):
            chosen = best positive strategy
        else if best.U - old.U >= 1:
            chosen = best
        else:
            chosen = old
        # 正收益完全相同优先保留 incumbent；否则按稳定候选 StringId 排序
        current[voter] = chosen
        add chosen weight to totals
        record one diagnostic result; changed += changedStrategy(old, chosen)
    state = canonicalState(current)
    if changed == 0: stop(NoChanges)
    if state in seen: stop(RepeatedState)
    add state to seen
stop if round == 3 (RoundLimit)
return final immutable intentions
```

对弃权原策略而言，收益0仍执行最小切换增量1，避免微小收益使其反复参选。对非法/无收益的正票不保留滞回保护。若新旧目标相同但权重不同，计为一次策略变化；不允许同一投票者每轮反复改变。平分时优先原策略，不以随机选择破坏可复现性。状态签名按稳定氏族 ID、目标 ID、权重、承诺报价构成，不能使用字典迭代顺序或仅比较票数（不同氏族互换目标可能票数不变）。重复状态保留当前轮结果，不择优回滚。状态签名仅本次计算存在。

`Shuffle` 使用注入的 exclusive upper bound 随机源以便测试；生产使用现有 `MBRandom.RandomInt(count)`。不增加 `Random`、收益扰动、随机 tie-break、随机轮数或持久化随机 seed。每轮只洗牌普通 AI。记录每轮实际顺序以便按顺序重放。存读档后未结算决议的运行期快照可按既有行为重建；本次不承诺跨加载完全相同，也不为了复现新增存档字段。

### 4.6 性能与实现方式

目标复杂度 `O(R*N*M)`，含四档常数报价检查、`O(M)` 的 Wmax 与候选评估；局部矩阵 `O(N*M)`。避免每评估一个候选人重新遍历全部票、重新获取全部政治实力或重复调用本体报价。诊断也不得对每个候选人在每轮无条件输出一行。只保留每轮每氏族的最终选择、关键分数和必要候选摘要。

建议保留已有 `Run` 的纯输入测试 seam 并调整其参数为申请数据、固定种子、普通 AI 顺序及可注入报价/随机源；生产重载构造相同输入后调用同一算法，不另写一套测试专用模型。`SettlementCooperationVote` 旧的 `Self/PriorWeight/Competition` 语义已过时，重构实际使用处和日志，避免伪装成旧单轮结果。最终选票必须来自同一局部计算，不能同时保留旧 `votes.Add` 循环再加多轮结果。

## 5. 阶段三：最终政治阵营关系结算

### 5.1 原因及修正边界

基线 `SettlementRelationModel.Calculate` 当前对于每张有效票，遍历所有 `ClaimantClans`，向支持目标加关系、向其它申请者减关系。多轮政治合作引入后，申请名单与最终政治立场不再等价：已转投他人的申请者或弃权者仍可能受到「不支持其申请」的额外负面关系；普通非申请者之间的合作又可能无法产生对应关系。

因此仅重写普通投票关系（`Ordinary`/`Vote`）来源，**不重写君主裁决 `Royal` 和授予封地 `Grant` 的规则**。最终实际投票阵营而非候选资格决定普通投票关系。中间轮次不得传给关系结算模型，也不得累积曾经支持/曾经反对的次数。

### 5.2 普通投票两两关系

使用 `SettlementResolutionModel.ValidateVotes` 校验过的最终有效正票集合。规范化弃权票后，遍历无序投票者对 `(i,j)`，每对只遍历一次。`B(w) = SettlementVoteTierModel.Investment(w) / 20`，沿用整数除法：

| 最终票重 | 名义投入 | B(w) |
| ---: | ---: | ---: |
| 0 | 0 | 0 |
| 1 | 20 | 1 |
| 2 | 60 | 3 |
| 3 | 100 | 5 |
| 4 | 150 | 7 |

```text
if i == j or weight_i == 0 or weight_j == 0: Ordinary(i,j)=0
else if target_i == target_j: Ordinary(i,j)= B(weight_i)+B(weight_j)
else: Ordinary(i,j)= -(B(weight_i)+B(weight_j))
```

- 双方都是最终正票投票者才进入普通关系结算，不论是否申请。
- 同一目标包括一方支持自己、另一方支持该人。目标不投票时，目标本人不因被支持自动获得普通关系奖励；其余支持者彼此仍属于同一阵营。这是用户确认的最终阵营规则，不使用申请者身份替代实际投票。
- 一方弃权、双方弃权、未参选且缺席均不产生普通关系变更。君主自己弃权不产生普通阵营关系，但仍可能因裁决和授予产生 `Royal`/`Grant`。
- 普通关系按双方最终票重累加，不按折扣后的承诺金额、实际结算费用、败选退费或 GoodNatured 免扣改变。不要把两个方向各计算一次后再重复相加。
- 关系为对称无序 Hero pair；不能写自己对自己的关系。保留现有稳定 Hero ID 排序与重复身份校验。
- `VoteDelta` 可保留单方基数辅助方法（若其它现有测试调用），新两两模型使用统一 `OrdinaryPairDelta` 或等价入口；更新所有调用方，禁止旧 `foreach (candidate in claimants)` 同时生效。

示例：A 最终4票自投，B 最终1票支持A，C 最终2票支持另一人，D 弃权（仍可保留候选资格）。

| 关系对 | 原始普通关系变化 |
| --- | ---: |
| A-B | +8 |
| A-C | -10 |
| B-C | -4 |
| A-D / B-D / C-D | 0 |

### 5.3 原君主裁决与封地授予规则（严格保留）

对最终合法获封者 `recipient` 和君主 `ruler`：

```text
Grant(ruler,recipient) = town ? 10 : 5   # ruler==recipient 时不产生自关系
for vote in finalPositiveVotes:
    if vote.Voter == recipient: continue
    if vote.Target == recipient:
        Royal(ruler,vote.Voter) = (town ? 2 : 1) * B(vote.Weight)
    else if isOverride:
        Royal(ruler,vote.Voter) = -B(vote.Weight)
    else if vote.Voter == vote.Target && claimants.Contains(vote.Voter):
        Royal(ruler,vote.Voter) = -vote.Weight
    else:
        Royal(ruler,vote.Voter) = 0
```

同一氏族自身关系跳过。`isOverride` 使用现有 `HighestVoteClans` 判定，不取决于增量费用是否为正。并列最高票任选均不是推翻；无票/无申请 fallback 不擅自扩大惩罚。获封者跳过 Royal 是现有规则，防止授予奖励和普通支持奖励重复给本人。普通关系与 Royal/Grant 可以叠加，但实际仍按单次限制计算。

对任意有效关系对：

```text
raw = Ordinary + Royal + Grant
planned = clamp(raw, -10, 10)
actualDelta = clamp(before + planned, -100, 100) - before
```

先累计再截断；绝不能分别对 Ordinary、Royal、Grant 截断后再求和。保留 `SettlementRelationChange` 的组成字段用于日志和计划。实际关系写入由 `SettlementResolutionService` 一次执行；计划为0或实际受边界截断为0则不调用写 API。

**本次不是保证君主服从议会后所有关系都增加。** 若君主投4票支持自己、另一方4票支持自己，双方普通阵营竞争仍为-14；君主授予城镇+10后净-4。用户要求的是忽略多轮历史并按最终阵营结算，不是取消最终反对造成的负面关系。是否提高授予奖励是独立平衡任务，本次不做。

### 5.4 单一关系规则来源与复杂度

将普通投票部分和 `Royal`/`Grant` 分解为可复用的纯计算辅助方法。最终结算仍使用 `SettlementRelationModel.Calculate` 产生原有关系计划；君主预测只需君主与其他氏族的关系对，使用相同辅助方法计算，不需要为每个候选人构造一份完整 N×N 关系计划。

推荐实现：

- 对最终正票一次建立 `voter -> ballot` lookup；普通阵营关系可直接查两张票计算。
- 对候选人 j、其他投票氏族 i，使用同一个 `OrdinaryPairDelta(rulerVote, iVote)`、`RoyalDelta(iVote,recipient,isOverride,town,claimants)`、`GrantDelta(ruler,i,recipient,town)` 得到该对原始变化；若 i 是获封者，则 Royal 为0；如果 i 弃权，仅可能有 Grant。跳过君主自己。
- `Calculate` 先 O(N²) 普通关系对，再 O(N) Royal/Grant 聚合到无序 pair；对照阶段四中 O(MN) 预测。总量 `O(N² + R*N*M)`，而非每个候选人 O(N²)。
- 允许新增一个职责清晰的纯关系评估 helper，但不允许两套互相偏离的关系规则。单元测试逐候选比较「纯君主 pair 预测」与完整 `Calculate` 计划；计划没有该 pair 等同变化0。

## 6. 阶段四：君主政治净收益中的加权关系成本

### 6.1 现有公式和不可修改的边界

当前 `SettlementResolutionModel.Evaluate` 对合法获封者分别计算费用、政治收益、主观成本。`SettlementRulingEvaluation.Net = (Interest?.Benefit ?? 0) - Subjective`；`SelectAi` 在未阻断候选中按 Net 降序、最高票身份、票数、稳定 StringId 选择。

保持：

```text
rulerSelfBenefit = 原申请评估.Value.ClanValue
otherBenefit = 原 RulerPoliticalInterestModel.Support - 原 Threat
influenceSubjective = increment * (1 + 2 * increment / rulerStock) * K_trait
K_trait = 1 + 0.1*Honor - 0.05*Valor + 0.05*Calculating   # trait [-2,2]
increment = max(0, listedRulingCost(candidate) - baselineRulingCost)
```

实际裁决标价仍由：

```text
I_j = sum(nominalInvestment of final votes for j)
I_total = sum(I_j)
T = I_total / (100*N)      # 包含所有合资格弃权者，最大1.5
p_j = I_j / I_total       # total=0 时阻力0
F(p)=p*p*(3-2*p)
R_j = 1000*T*F(p_j)
rawRulingCost(j) = sum(R_k for k != j)
listed = 5*floor(raw * native100TierQuote / 100 / 5)  # 保留原浮点处理
if RoyalPrivilege: listed = listed*4/5
```

权限、实际扣费、原本 1200 上限与 25% 库存限制、低库存兜底、普通投票胜负结算全部不变。关系政治成本是 AI 评价量，不是真实影响力、不是额外裁决费用、不是实际关系扣分，不得加入 `Costs` 字典、支付报价、`Blocked` 条件或 UI 影响力费用字段。

### 6.2 议会基准、实际关系输入和氏族实力

- 使用现有 `recommended = HighestVoteClans.OrderByDescending(investments).ThenBy(StringId).FirstOrDefault()` 作为唯一基准 b；不要为了关系成本另选议会基准。最高票集合按票数确定，名义投入仅用于基准排序。
- 合资格非君主氏族 i 的固定实力 `S_i = election.Power.Relative(i)`，取获封前快照，既不采用该候选人获封后的不同实力，也不以最终票数、关系值或承诺影响力改写实力。
- 权重 `W_i = clamp(S_i,0.5,2.0)`；平均实力1，弱小氏族不被忽略，强大氏族最多权重2。`S_i=0` 时权重0.5，不除以氏族数，不增加归一化或指数。允许随王国实际反对氏族人数增加总关系政治影响。
- 对每个可能发生关系变化的君主/氏族领导人对，按现有执行 API 的实际关系定义读取原始关系 `r_i`。**不要用 FactionManager.GetRelationBetweenClans 取代此数值**，它仍用于威胁和忠诚评分，而实际 `ChangeRelationAction.SetRelationBetweenHeroes` 使用有效 Hero pair。
- 基线 `SettlementResolutionService.ReadRelationship` 验证领袖身份、氏族身份、王国归属、原生 `DiplomacyModel.GetHeroesForEffectiveRelation` 返回的 pair、`CharacterRelationManager.GetHeroRelation` 值域。抽取必要的只读共享 helper，保留原执行服务校验（不能绕过或放宽）。评分前读取每对一次，使用同一原始 `r_i` 比较所有获封者，不允许每个候选人用不同关系快照。
- 对未变化 pair，`actualDelta=0`；对触及±100的 pair，使用截断后的真实增量，不以原始计划代替真实损失。`r_i=98` 加10实际+2；`r_i=-98` 减10实际-2。
- 空候选/无议会基准时关系成本为0，保持已有 fallback 行为，不调用无意义的政治成本计算。玩家君主不执行 AI 排名，关系实际结算仍使用新阵营规则。

### 6.3 关系机会成本数学定义

对于候选人 j：

```text
raw_i(j) = Ordinary(ruler,i) + Royal_i(j) + Grant_i(j)
plan_i(j) = clamp(raw_i(j), -10, 10)
DeltaR_i(j) = clamp(r_i + plan_i(j), -100, 100) - r_i
loss_i(j) = DeltaR_i(b) - DeltaR_i(j)
W_i = clamp(power.Relative(i), 0.5, 2.0)
RelationCost(j) = 5.0 * sum_{i != ruler}( W_i * loss_i(j) )
Net(j) = existingPoliticalBenefit(j) - existingInfluenceSubjective(j) - RelationCost(j)
```

`loss_i` 和 `RelationCost` **有符号**：相对议会基准改善关系可抵消其它损失，不 `abs()`、不单独将每个负值截断为0。基准 b 的成本严格为0；其它并列最高票候选的关系后果可不同，仍按同一基准比较，但不会被错误标记为 Override。实际关系结算中 `Royal` 是否施加负面推翻惩罚只取决于现有 `IsOverride`。

例如基准预计与某氏族变化+2，另一个裁决预计-1，该氏族相对实力1.5，则额外关系损失为3、成本 `5*1.5*3 = 22.5`。如果关系已到+100或-100导致实际变化不同，必须先计算有效差再乘权重。不能简单使用「反对阵营所有票数 ×5」或只计算 Royal 的额外损失，因为 Grant、普通投票和单次关系上限的组合会影响实际结果。

### 6.4 代码集成建议

在 `SettlementAllocation/Models` 中新增或在合适现有文件内定义 `SettlementRulerRelationCostModel`（名字建议，不要求新增冗余转发类）：

1. `Prepare` 使用最终有效选票、固定实力、合法候选、现有 recommended、实际 Hero 关系读取 seam 建立只读评估上下文。不能自行改动 Campaign 或重复计算选举。
2. 预计算基准的 `DeltaR_i(b)`，每候选人仅迭代君主 pair 计算有效变化、差值、权重和成本。返回独立 `RelationCost` 和诊断需要的只读分解；不持有跨决议状态。
3. 在 `SettlementResolutionModel.Evaluate` 完成票校验、费用基准、候选合法性后接入；AI 正常比较路径使用真实关系成本。阻断候选可计算用于诊断，或明确标为 NotEvaluated；不可因未评估而参与排名。
4. `SettlementRulingEvaluation` 新增关系政治成本字段，保留 `Subjective` 仅指影响力主观成本；`Net` 改为减去二者。不要重用 `Subjective` 混合成本导致旧日志/测试含义改变。新增字段可采用尾部可选参数维持内部 fixture 调用兼容；更新所有构造调用及 `ApplyLowInfluenceFallback` 对应新行的复制，保留已计算的关系成本/分解；低库存 relief 仍仅由现有规则决定，不重新选择任意 override。
5. `SelectAi` 保留原排序规则。`MatchesQuote` 仍只比较付款与资格信息，不能把 AI 关系成本变成玩家确认费用变化；`CheckPayment` 目前调用完整 `Evaluate`，注意避免为单纯支付复核重复输出政治诊断。可抽出纯费用复核 seam（仅确有必要时），但不能改变费用、限制及 fallback 逻辑。
6. `Calculate` 生成实际选中获封者的完整 `SettlementRelationModel.Calculate` 计划一次；`plan.Relations` 仍是服务唯一写依据。评分、预览均无关系写入。若分配/支付回调改变了实时关系，原服务在真正写关系时重新读 `before` 并应用同一计划，不篡改为旧预测的绝对目标，不因评分差异补写或回滚；日志区分评估期预测与真实结算值。
7. `RulerPoliticalInterestModel` 和 `SettlementOverrideCostModel` 原公式保持不变。本次不调整君主关系因子0.8～1.4，也不将新的关系机会成本加入其威胁关系乘数。

## 7. 阶段五：运行时安全、日志及本地化

### 7.1 写入所有权与存读档

现有 `SettlementAllocationCoordinator.TryResolveElection` 在进入写入前检查决议仍在队列、当前君主、快照资格、候选合法性、当前费用、玩家确认报价等，再调用 `SettlementResolutionService.Execute`。该服务按现有顺序执行：

```text
OnShowDecision → RelationPreflight → PaymentPreflight
→ beginWrites（现有防重放边界）
→ Transfer（ChangeOwnerOfSettlementAction.ApplyByKingDecision）
→ Influence（每氏族一次 ChangeClanInfluenceAction.Apply）
→ Relations（每无序 Hero pair 最多一次 SetRelationBetweenHeroes）
→ RemoveDecision → KingdomConclusion → CampaignConclusion
```

要求：

- 保留该唯一写入路径及顺序。模型、UI、日志、Harmony adapter 均不得新增这些写调用。
- `ValidateVotes` 正票过滤及合法目标检查、`BuildCosts` 合并君主实际普通票和裁决费用、`ToNativeCompatibilityWeight(4)` 现有本体桥接全部保留；实际票数4和名义150不能误降为本体3/100。
- 多轮计算完成后无论多少轮，最终只产生一份投票快照、一次费用计划、一次关系计划。不能因关 UI、重新预览、重复点击、原生事件回调触发重复写。
- 原有 `_resolutionAttempts`、`_resolving`、`_failedPreparation`、`_failedAutomaticResolution` 等处理保持边界。不得为了掩盖异常新增自动回滚、补偿、强制冻结、静默重试或自动 fallback 到本体双重结算。
- 保留 `SettlementAllocationBehavior.SyncData` 中 `_modifiedPoliticsSettlementClaimStates` 和所有 Save IDs；仅允许新增不可变运行时结果字段。老存档尚未完成的决议按原有生命周期在正式入口重新准备，既有已结算封地不追溯计算。
- 未知/无效输入（NaN/Infinity、非法报价、重复票、领袖身份变化、候选失效）在写入前拒绝、按已有错误路径记录。不能让新增关系预测或不合法票跳过原有 preflight。

### 7.2 诊断设计

遵循根目录 `AGENTS.md` 的英文技术原因码、中文本地化、共享玩家王国过滤、文件与屏幕严重级别、避免刷屏要求。当前封地诊断实现已有文件日志覆盖其它王国的旧路径；不要擅自全面重构/扩大既有全局日志，**新增高频逐氏族/逐关系细节按最新版 AGENTS 的玩家王国过滤执行**。如本地已有更具体的用户批准例外，则以实际指令核对并记录，不把旧实现当作扩大日志范围的授权。无玩家王国时不输出新增逐实体日志。全局配置错误按现有系统诊断；不在屏幕展示 Debug 技术信息。

保持所有日志集中于 `SettlementAllocationDiagnostics`，使用现有 `ElectionText`、`ModLogger`、本地化 `TextObject` 等风格；实际名称作主标识，内部 ID 仅必要时用于辅助定位。

| 事件/建议技术原因码 | 级别 | 最低必要信息 |
| --- | --- | --- |
| `ElectionPrepared` / `MultiRoundCooperationV1` | Info（原入口） | 王国、封地、实际触发 Opened/AutomaticDeadline/ForcedEntry、候选数、参与普通AI数、固定君主/玩家票、是否待确认 |
| `CooperationRound` | Debug | 轮次、实际氏族顺序、开始与结束计票、策略变化数 |
| `CooperationDecision` | Debug | 轮次/序号、氏族、旧目标/票/报价、最佳可行策略及基础收益/威胁/竞争力/成本/净收益、旧策略当前净收益、预算、实际采用的新票、切换/保留/弃权原因 |
| `CooperationFinished` | Info | 实际轮数、终止原因 NoChanges/RepeatedState/RoundLimit/NoClaimants/NoAdjustableVoters、最终正票和弃权数、最终各候选票数、最终名义投入 |
| `FixedPlayerIntent` | Debug | 实际打开时玩家库存、最高可支付档位与报价、待确认/君主固定种子、未参加到期不扣费 |
| `PlayerVoteConfirmed` | 现有级别 | 仅正式提交一次、固定或手动、目标/票/报价 |
| `RulerRelationCost` | Debug | 议会基准、候选人、关系成本、有符号差值汇总、实力权重及边界限制、影响力主观成本、最终净收益 |
| `RulerRelationDetail`（选中方案与基准，必要时启用 Debug） | Debug | 君主与对方氏族/领袖、当前实际关系、双方最终阵营与票重、基准/选择的 Ordinary/Royal/Grant、planned、有效变化、权重、成本贡献 |
| `RelationApplied` | 原有级别 | 实际 before、原始/计划变化、截断后目标、observed、实际变化；区分预估与执行 |
| `ResolutionPlanned/Completed/Rejected/Failed` | 原有合适级别 | 保持已有执行/失败原因、真实支付信息、一次分配的上下文 |

原因码示例：`KeepIncumbent`、`BelowSwitchThreshold`、`SelfSupport`、`CooperationSupport`、`WithdrawNoPositiveUtility`、`NoPayablePositiveTier`、`NoClaimants`、`InvalidQuote`、`FixedIntentChanged`。原因码须对应真实逻辑，不堆叠无法定位的重复日志。可将不发生变化的普通 AI 详情聚合；需要重放时记录轮顺序与实际最终动作，不能每 tick 输出所有候选 N×M×R 行。对玩家未申请且在 UI 后手动追加票，日志明确 AI 合作是基于待玩家投票快照而非谎称已考虑该最终玩家选择。

必须维护本地化：

- 英文源码模板、`ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml` 翻译一一对应；不要硬编码中文到 C#。更新旧 `MP_CooperationEvaluation`、`MP_ElectionCooperation` 等已不适合单轮语义的模板及调用者，或新增唯一键。
- 区分「政治合作净收益」与「实际承诺影响力」，区分「影响力主观成本」与「关系主观成本」。屏幕不显示逐轮技术日志。
- UI tooltip 不再按申请者宣称关系恶化；用最终阵营解释，注明是普通投票估计。
- 新增键唯一、参数占位符集合一致、XML 可解析，原有键若其他用途仍在使用不要删除。

## 8. 数学验收样例：萨哥特（合成重放，不伪称真实存档）

来源为此前用户提供的萨哥特日志及本次设计讨论。日志中的政治实力、影响力和实际裁决参数作为 fixture 数值；普通氏族之间完整的政治关系评分、Generosity、意识形态等缺失，**以下联盟是假定的最终阵营，不是保证多轮模拟一定产生的游戏结果**。测试必须可复现，不以玩家是否拿到萨哥特作为唯一正确性标准。

### 8.1 选举与费用数据

| 氏族 | 初始影响力 | 现有封地经济价值 | 成年领主 | 当前相对实力（日志约值） | 初始票 | 假定最终票 |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| 戴·科万（玩家） | 1176.1091 | 0 | 1 | 1.1739 | 4 | 自投4 |
| 戴·梅罗克（君主） | 1468.1534 | 738.789 | 13 | 3.0234 | 4 | 自投4 |
| 戴·提哈 | 121.8353 | 792.5224 | 2 | 1.5851 | 1 | 弃权 |
| 戴·阿罗曼克 | 197.5868 | 682.9882 | 8 | 1.5787 | 1 | 玩家1 |
| 戴·科尔坦 | 24.6964 | 0 | 6 | 0.1407 | 1 | 玩家1 |
| 戴·贡里克 | 165.2796 | 103.388 | 4 | 0.4260 | 1 | 玩家1 |
| 戴·瓦朗 | 238.2447 | 576.0485 | 4 | 1.3485 | 1 | 玩家1 |
| 戴·佛特斯 | 165.2338 | 701.7486 | 3 | 1.4837 | 1 | 玩家1 |
| 戴·莫拉恩 | 88.3073 | 530.0824 | 5 | 1.1380 | 1 | 玩家1 |
| 戴·热兰 | 253.6887 | 92.0931 | 4 | 0.4924 | 1 | 玩家1 |
| 戴·佛尔坎 | 43.3008 | 53.0462 | 5 | 0.2350 | 1 | 弃权 |
| 戴·洛塔德 | 28.6216 | 62.0331 | 7 | 0.2756 | 1 | 玩家1 |
| 阿泰加尔的家族 | 1.9896 | 0 | 5 | 0.0990 | 0 | 弃权 |

目标城镇经济价值234.8913，君主自投4实际承诺105；玩家自投4实际承诺150；所有13氏族合资格。初始18票（玩家4、君主4、10名AI各1）；假定最终16票（玩家阵营12、君主阵营4）。名义投入玩家阵营310、君主阵营150、总460，投入率460/1300=0.3538461538。

用不变的实际费用公式，国王技能报价70/100，未采用 RoyalPrivilege：

- 选择玩家裁决标价60；选择君主裁决标价185；增量125。
- 君主自获封普通票105，选择玩家时普通票52（不考虑额外免扣变化）；实际合计分别290与112。普通票差额仍不纳入主观增量。
- 君主自获封原政治收益286.9846；玩家获封原政治收益-40.5723。使用日志推导的性格系数1.1，推翻影响力主观成本 `125*(1+250/1468.1534)*1.1 = 160.9137659`。自获封原净收益126.0708341。

### 8.2 新阵营规则及关系成本

设关系 fixture 原始关系均为0（仅用于精确数值断言，非日志实际关系）：

| 君主与对方 | 普通阵营原始值 | 尊重议会 Royal/Grant | 尊重议会有效变化 | 君主自己获封 Royal/Grant | 自己获封有效变化 | 额外损失 |
| --- | ---: | --- | ---: | --- | ---: | ---: |
| 玩家4票 | -14 | 0/+10 | -4 | -7/0 | -10 | 6 |
| 每位支持玩家的普通贵族1票（8名） | -8 | +2/0 | -6 | -1/0 | -9 | 3 |
| 弃权贵族（3名） | 0 | 0/0 | 0 | 0/0 | 0 | 0 |

玩家权重1.1739；8名支持者权重（按上表）：1.5787、0.5、0.5、1.3485、1.4837、1.1380、0.5、0.5。

```text
weightedLoss = 6*1.1739 + 3*(1.5787+0.5+0.5+1.3485+1.4837+1.1380+0.5+0.5)
             = 29.6901
RelationCost = 5*29.6901 = 148.4505
Net(king) = 286.9846 - 160.9137659 - 148.4505 = -22.3796659
Net(player) = -40.5723
```

在这个只比较玩家与君主的、无关系边界截断的合成例中，系数5仍使君主净收益略高。系数6则会改变两者相对顺序，但本次不针对玩家调参。其他合法候选也须正常评分，不能根据上述两行断言最终分封者。

实际游戏关系可能触及±100，完整候选关系、性格、轮序不同也会改变阵营及净收益。此次设计目标是如实考虑政治后果而非保证玩家获封；禁止用玩家身份特判或将参数改为只在萨哥特有效的阈值。

## 9. 测试和回归清单（必须实测、不得假报）

仓库已存在 `ModifiedPolitics/tests/Test-SettlementCooperation.ps1`、`Test-SettlementRelations.ps1`、`Test-SettlementRuling.ps1`、`Test-SettlementVoteTiers.ps1`，使用 PowerShell 7、Debug 输出及反射测试真实程序集。扩展现有 fixtures；基线测试中的单轮合作和旧申请人关系预期属于本次明确行为变更，应更新为新行为。不得删除其它原本有效的预算、费用、支付、身份、边界、UI 和本地化回归断言。

### 9.1 多轮合作（C01–C18）

| ID | 场景与断言 |
| --- | --- |
| C01 | 0候选、0普通AI、唯一候选：不抛异常、不重复票、不虚构候选 |
| C02 | 合资格普通AI含已申请、未申请、排除申请但可投票者；只有申请者可自投 |
| C03 | AI君主申请固定原档、未申请固定弃权；玩家固定种子不被洗牌或转投 |
| C04 | 0.5自身收益对有地/无地一致；原申请预算不同仍保留，不改变申请阈值 |
| C05 | 关系系数-100/±80/±60/±20/0/+100准确；原君主 RelationFactor 仍旧范围 |
| C06 | 政治倾向仍按原函数，基础威胁为0仍为0、相同情景实力分母 |
| C07 | 基础合作收益29.999与30的名义预算分界；最低20不保证实际支付 |
| C08 | 真实报价14且库存14可以名义20，库存13.999不可；玩家105可名义150，边界降档 |
| C09 | 各档预算20/60/100/150分界、无效报价降档、零/负/非有限输入拒绝或按现有规范处理 |
| C10 | 竞争力正确移除自身旧票，分母统一；全0票不除零；领先候选饱和为1 |
| C11 | 模拟旧票转投后立刻更新 tally，后续投票者看到新的票数；不等轮末批量更新 |
| C12 | 可以自投→他投→自投、调整档位、撤回→恢复；候选名单不变 |
| C13 | 原策略合法且收益差0.999保持，差1切换；完全同收益保留；无正收益必弃权 |
| C14 | 弃权0收益，对最佳正收益不足1保留弃权；非法/无收益正票不受滞回保护 |
| C15 | 相同输入和注入洗牌顺序得同结果；不同轮次只洗普通AI，不抽其它随机数 |
| C16 | 无变化停止、重复状态停止、最多3轮；状态签名区分票数相同但投票者不同的情景 |
| C17 | 最终每合资格氏族至多一条票，票重和名义投入聚合正确；不累加历史承诺 |
| C18 | 生产入口与纯算法 seam 同实现，预估时间复杂度无额外每候选全量重算；较大N/M fixture |

### 9.2 正式入口及 UI（U01–U12）

| ID | 场景与断言 |
| --- | --- |
| U01 | 决议入队、申请通知出现/关闭、申请响应及安排日期：合作调用计数0，影响力/关系写入0 |
| U02 | 申请窗口超时只是排期，不等同正式投票超时；合作调用计数仍0 |
| U03 | 仅提出进入UI询问但取消：合作调用计数0；真正 `OpenElection`：计数1 |
| U04 | 玩家申请后实际打开UI，固定最高可付自投在 AI 多轮前进入 tally；仍须确认，不能直接分封或扣费 |
| U05 | 固定档位 UI 不能修改，服务端拒绝绕过；预览计票不重复玩家种子；确认恰一票，不重跑 AI |
| U06 | 未申请玩家打开UI，AI只跑一次；之后手动选目标/档位或弃权只合并票，不重抽 |
| U07 | 从未进入UI且正式截止到期，自动运行一次多轮；缺席玩家0票、不自动扣其影响力 |
| U08 | 玩家君主强制/手动进入裁决UI，保留合法裁决确认与显示实际普通票/裁决费用；不得自动裁决 |
| U09 | 重绘、卡片hover、选择、报价预览、重复点击、正常重开缓存：AI运行计数不变 |
| U10 | 当前报价/资格/君主真实变化走原有失效处理；不偷偷提交旧固定票、不因普通错误随机重抽 |
| U11 | 普通关系提示只基于最终阵营且为普通关系估算；弃权对象不列为普通损失 |
| U12 | 现有本体其它王国决议可见性、四档按钮两行两列、正常关闭/结果页不回归 |

U01–U10 若现有反射测试难以构造原生 Campaign/UI，应增加可注入的轻量入口计数测试（不增加生产副作用）并保留游戏运行时验证。不得仅用字符串搜索断言实际调用链正确。任何无法在本地运行的游戏测试明确 BLOCKED。

### 9.3 关系模型（R01–R13）

| ID | 场景与断言 |
| --- | --- |
| R01 | 同阵营1+1=+2，4+1=+8，4+4=+14原始值；不同阵营符号相反 |
| R02 | 两个非申请者同阵营照样正关系；申请者最终转投按阵营，弃权者不普通结算 |
| R03 | 同一票目标但目标本人弃权：支持者之间加关系，目标本人不普通结算 |
| R04 | 弃权君主仍有 Royal/Grant；任何自己对自己 pair 均不存在 |
| R05 | 城镇/城堡、获封者跳过Royal、正常议会败选自投、真正Override负面规则与旧公式一致 |
| R06 | 并列最高票非Override，无票/无申请 fallback 不误施推翻惩罚 |
| R07 | 普通+Royal+Grant 原始累计后单次±10；实际关系±100，再截断准确 |
| R08 | 多轮历史不同但最终票相同：完整关系计划完全相同 |
| R09 | 最终票数组顺序改变：无序pair及各组成、实际变化一致 |
| R10 | 原生 Hero pair 有效身份、领袖变更、非法 baseline 值走现有拒绝/错误路径 |
| R11 | 名义票重决定关系基数，不受实际优惠、半费、GoodNatured影响 |
| R12 | 完整 `Calculate` 与君主 pair 预测对每个合法候选、每个相关氏族一致（包括缺失pair=0） |
| R13 | 实际执行每无序 Hero pair 最多写一次；关系变化0不写，预览/评分不写 |

### 9.4 君主评分与原费用（K01–K12）

| ID | 场景与断言 |
| --- | --- |
| K01 | 基准关系成本严格0；无基准、无申请/无票时0，不影响原 fallback |
| K02 | 权重边界0、0.5、1、1.5、2、>2；取分配前相对实力，不使用获封后值 |
| K03 | 比较相同原始关系、有效变化（98+10、-98-10 等），无效关系读入拒绝 |
| K04 | 关系改善产生负成本并抵消其它损失；不截断每个贡献或总值 |
| K05 | 关系成本增大可改变 SelectAi 的净收益排序；同收益仍沿用现有 tie-break |
| K06 | 并列最高票保持 IsOverride=false；关系分解可不同，不新增固定惩罚 |
| K07 | 萨哥特合成 fixture：148.4505、-22.3796659及原费用不变（允许数值误差） |
| K08 | 实际费用模型、技能折扣、政策折扣、舍入、T最大1.5、AI 1200/25%边界全通过 |
| K09 | 普通费用胜者全付、败者半费或GoodNatured、单有效资格规则按旧代码，真实 Costs 不含关系成本 |
| K10 | 低影响力 fallback 仍按原规则选可支付议会候选，复制新增关系字段，不改变实际 relief |
| K11 | 玩家君主不被AI成本限制，实际报价及 MatchesQuote/CheckPayment 不混入关系政治成本 |
| K12 | 支付预检/所有关系预测仅只读；回调后实际关系变化按服务实时读值，不重复执行或补偿 |

### 9.5 命令、运行环境和报告

先核实本地 SDK、游戏 DLL、NuGet restore 和实际路径；从仓库根目录执行（以真实环境调整命令，不擅自改变项目引用）：

```powershell
Set-Location D:\workspace\bannerlord
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj -c Debug --no-restore
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementCooperation.ps1
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementRelations.ps1
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementRuling.ps1
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementVoteTiers.ps1
git diff --check
git status --short
git diff --stat
```

运行前检查脚本参数和实际构建输出；若缺少 restore，按仓库现有方式补齐依赖后重新构建，不能虚构成功。检查相关其它封地申请、UI、关系测试脚本（列出 `ModifiedPolitics/tests` 中实际存在脚本，运行受影响者），不要用新脚本掩盖旧回归。

运行时验收应使用本地游戏：旧存档加载、已有未结算封地、玩家申请/不申请、到期未参与、玩家君主强制UI、多轮转投、正常议会决议/Override、结算前退出重开等。观察日志逐条核对轮数、正式触发原因、唯一票、最终关系差与实际扣费；没有游戏运行证据则 Runtime/Save compatibility 标记 `BLOCKED`，不能用编译 PASS 代替。

本任务授权的是方案内代码实施与验证，不自动授权部署、commit、push、PR 或覆盖远端。部署命令仅供用户另行决定：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File D:\workspace\bannerlord\tools\Deploy-Mods.ps1 -Modules ModifiedPolitics
```

以上命令使用已构建 Debug 输出；如果另行明确请求编译并部署，使用仓库部署脚本的 `-Build` 参数。实际部署前检查根目录规则和用户授权。

## 10. 最终交付标准

Codex 在完成工作后应逐条报告以下内容，而不是仅输出「已实现」：

1. 本地开始/结束 HEAD、分支、工作区原有变更是否保留、实际修改文件及理由。
2. 现有正式入口是否保持：申请阶段调用数0、UI实际进入/正式到期分别1、普通确认与刷新不重复计算；关键截图/测试/日志依据。
3. 最终 AI 选票生成算法、固定君主和玩家票处理、正式提交语义；说明是否遇到与旧UI行为冲突的情况。
4. 新普通关系阵营规则、君主关系成本的真实关系读取和边界、如何保证预测与实际计划共用规则。
5. 现有封地估值、申请、君主政治收益、实际费用、支付限制、存档、Harmony 和其它决议保持不变的证据。
6. 实际测试结果矩阵（PASS/FAIL/BLOCKED）、失败原因、未验证运行时/存档风险，禁止声称尚未执行的测试通过。
7. 建议关注的平衡现象：平方竞争力可能造成选票快速向初始强势候选人集中；同阵营正关系可能使后续合作更稳定；新增关系成本随反对氏族实力和人数增加。先收集真实日志，不擅自按个案调整确认参数。
8. 保证没有自动部署、commit、push；如用户后续明确要求提交，可建议英文提交信息 `feat(ModifiedPolitics): add multi-round fief cooperation and ruler relation costs`，实际 `git add` 仅覆盖本任务文件。

### 10.1 总体完成门禁

- [ ] 适用 AGENTS 已读、当前 Git 状态确认。
- [ ] 正式投票时机和原有缓存语义保留，未提前运行。
- [ ] 所有普通AI最多3轮，一人一最终票，玩家/君主固定，随机性仅轮序。
- [ ] 新合作关系因子未泄漏到君主旧威胁模型。
- [ ] 普通关系只基于最终正票阵营；中间过程无任何关系或影响力写入。
- [ ] 君主关系成本基于最终实际关系预测、实力权重、带符号的基准差值；实际费用不变。
- [ ] 原有合法性、支付、低库存兜底、一次执行、存档和 native UI 接管无回归。
- [ ] 本地化及结构化日志符合要求，无高频屏幕刷屏。
- [ ] 实际构建、适用脚本、diff 检查结果已记录。
- [ ] 运行时/存档验收如未执行，明确 BLOCKED，不宣布完整运行时验收。

---

## 附录：本方案的核查与限制

本文核查的是上述远端 main 提交，而不是用户 Windows 本地尚未提交的工作区。关键调用链、合作/关系/裁决模型、四个现存测试脚本及根 AGENTS 均通过仓库内容确认。未运行本地游戏/编译，未读取真实存档，也没有完整的萨哥特普通氏族政治关系/性格矩阵。示例使用明确假设；关系系数5、权重范围0.5～2、缺席玩家及玩家君主的具体兼容处理、滞回边界、并列基准处理等是本文为完成可实施设计而明确采用的默认裁定，应由用户审阅。若执行时发现远端基线和本地实际代码不同，优先核对最新用户要求与实际行为，禁止覆盖用户已有修改。
