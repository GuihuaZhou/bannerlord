# ModifiedPolitics 封地分配第四阶段：君主裁决 — Codex 实施方案

> 施工基线：`GuihuaZhou/bannerlord`，远端 `main` HEAD `7318d469d723ca5c0b1e1dd75395e9fdf634416b`（`feat(ModifiedPolitics): model clan cooperation in settlement elections`）。
> 核查日期：2026-12-06。工作区目标：`D:\workspace\bannerlord`。
> 范围：仅第四阶段及其必要的现有 UI、协调、诊断衔接；第五阶段的结算公式与执行顺序留待后续任务。
> 本文件是施工规范，不是已实现报告。作者读取了上述 SHA 的 GitHub 源码，但没有访问本地 Windows 游戏 DLL、工作树或存档，没有编译或运行游戏。文末有实际执行的独立公式模拟，不能代替 C# 测试或运行验收。

## 0. 给 Codex 的执行指令

1. 先执行 `git rev-parse --show-toplevel`、`git branch --show-current`、`git rev-parse HEAD`、`git status --short`；必要时只读 `git log -5 --oneline`。不得擅自切换分支、拉取覆盖、重置、stash 或改动其他未提交内容。若 HEAD 不同，逐项核查本文引用接口和调用链，以当前源码及用户明确需求为准，报告差异。
2. 阅读根 `AGENTS.md` 及目标目录所有适用的 `AGENTS.md`。基线远端 `ModifiedPolitics/AGENTS.md` 和 `ModifiedPolitics/ModifiedPolitics/AGENTS.md` 查询返回不存在；本地仍须核查。遵守 domain-first、原生资源权威、Campaign 生命周期、注释、日志、汉化和构建规则。
3. 阅读本方案指定文件、相关测试和真正的本地游戏 DLL。先补足原生类型/成员证据，再分段实施。不得仅根据旧报告推定前三阶段已实现；当前基线源码已确认第三阶段存在。
4. 设计已确认，不需要为普通实施反复询问。若发现与原生合法性、存档兼容或不可恢复写入有关的具体冲突，按 AGENTS.md 报告阻塞及备选方案，不私自扩大范围。
5. 不创建额外的持久化政治资源、氏族关系、忠诚度或影响力台账。保持阶段1–3的公式、单轮投票、AI 随机顺序和实际承诺费用；本次不改原生其他决议。
6. 实施后执行本模块编译和已有/新增相关测试，检查 `git diff --check`、所有路径和资源引用，报告 PASS/FAIL/BLOCKED 与证据。未经明确要求不部署、不提交、不推送。本文所列测试并非已通过的测试。

## 1. 用户最终共识（行为契约）

- 最高政治目标：扩张统治氏族、维护王权。优先占有优质封地；其次扶持支持王权且能制衡大贵族的小贵族；必要时接受大贵族获封。使用政治收益减主观成本的净值选择，而非硬编码“自身总是获胜”。小贵族若与大贵族亲近，扶持收益应很低；小贵族成长后扶持减少、威胁增加。
- 统治氏族像普通氏族一样参加第二阶段申请。只要存在至少一个申请者，合法裁决对象只能是申请者（包括零票申请者）；统治氏族未申请就不能授予自身。没有任何申请者时，唯一兜底是直接授予合法统治氏族，费用为零。存在申请者但无人投入影响力时，仅从申请者中选，费用为零。玩家与 AI 均受候选资格规则约束。
- 议会推荐仍由有效加权票数决定（0/1/2/3），UI 支持率仍按票数。推翻费用仅用标准政治投入 0/20/60/100，不能使用技能折扣后的承诺值或落败后的退款值。氏族实际普通投票费用仍按本体接口结算。
- 推翻成本：所有未获选候选人的总政治投入形成阻力，相对接受议会推荐的阻力计算非线性增量，线性乘以总投入率。采用系数 2000、SmoothStep、向下取整到 5 的倍数、王室特权减免和本体投票技能折扣。1200 不是计算上限。
- AI：实际额外推翻费用 >1200 或正费用达到当前影响力的 25% 时，直接排除此选项；等于 1200 且比例严格小于 25% 可以。费用与普通投票预计结算合计必须能支付。零额外费用不受比例阈值限制。玩家君主不受两项 AI 阈值和主观成本限制，只受候选资格、制度权限、实际可支付限制。
- 最高票数并列者均属于议会结果，互选免费；选择非并列者时以并列者中政治投入最大者为费用基准；非推荐对象投入大于或等于基准时费用可以为零，但仍属于推翻行为，必须检查 `IsKingsVoteAllowed`。没有有效投票则无议会推荐，不当作推翻。
- 君主政治倾向修正和性格修正按本文公式；不用虚构的“软弱”“野心”等属性。不再使用固定 300 门槛及随机概率。净收益相同优先议会推荐、其次票数、最后 ordinal StringId。
- 关系修正作用于大贵族威胁：关系好最多减 20%，关系差最多增 40%。未来派系系统替换支持指数/联盟推断，不在本任务实现派系。

## 2. 当前源码与改造点（已读取固定 SHA）

以下相对路径除 `code/`、`ModifiedPolitics/tests/` 外均以 `ModifiedPolitics/ModifiedPolitics/` 为前缀（下文简称 `M/`）；`SA/` 表示 `M/SettlementAllocation/`。

| 路径 | 当前事实 | 本次动作 |
|---|---|---|
| `SA/Models/SettlementAllocationModel.cs` | `GetEligibleVoters` 包括统治氏族及被排除的旧所有者，排除佣兵、灭亡、死领袖；`GetEligibleClans` 排除 `decision.ClanToExclude`；`CalculateElection` 已构造申请、自投、随机单轮合作、Power 快照 | 保持算法，必要时仅扩充快照输入；不能重投 |
| `SA/Models/SettlementClaimValueModel.cs` | `CalculateSettlementEconomicValue`；`CalculateSettlementValueForClan(settlement, clan, economicValue)` 返回 `SettlementClaimValue`；有 finite guard | 复用，玩家君主没有 AI evaluation 时补取一次相同估值 |
| `SA/Models/SettlementClaimApplicationModel.cs` | `Evaluate` 读取 native quote，封地申请按旧阶段规则，landless 可零票 | 不修改 |
| `M/ClanCooperation/Models/ClanPoliticalPowerSnapshot.cs` | `Capture(voters, target, targetEconomy, evaluateEconomy)`；`GetInputs`、`TargetEconomy`、`Share(clan, recipient=null)`、`Mean(projected)`、`Relative(clan, recipient=null)`；已有目标排除和统一分母 | 直接复用，必要时提供只读可查询性，不复制实力公式 |
| `M/ClanCooperation/Models/ClanCooperationModel.cs` | `BaseThreat`、`RelationFactor(int)`、`IdeologyFactor`、`Competition` | 复用 RelationFactor；第4阶段威胁不同，不改第3阶段函数 |
| `SA/Models/SettlementCooperationVoteModel.cs` | 单轮合作投票；阶段3 已落地 | 不改 |
| `SA/Domain/ClanVote.cs` | `Voter, Target, Influence, VoteWeight, CooperationScore`；Influence 是未扣除的真实报价 | 从 VoteWeight 映射标准政治投入，不能改写 Influence |
| `SA/Domain/SettlementElectionResult.cs` | `Power`、`Cooperation`、`AiClaimEvaluations`、`EligibleClans`、`EligibleVoters`、`ClaimantClans`、`Votes`、`TotalVotes`、`HighestVoteClans`、`RecommendedClan`、`RequiresPlayerVote`；`WithPlayerVote` 保留 Power | 加共享候选解析入口；可加只读估值快照数据，WithPlayerVote 原样传递；不要改变票数逻辑 |
| `SA/Models/SettlementResolutionModel.cs` | `Calculate` 当前构造全部 EligibleClans；旧 `ScoreCandidateMerit` 与 `ScoreRulerSupport`；只尝试 preferred；固定 300+cost 和随机；`OverrideCost` 调本体；`CreateOutcome` 写归一化 TotalSupportPoints；`GetOrdinaryCost` 和 `CalculateRelations` 仍在使用 | 核心重构；移除旧评分与本体费用依赖、随机，按全部合法候选分别计算；保留 outcome 兼容/普通费用/关系 |
| `SA/Domain/SettlementResolutionResult.cs` | Election、Ruler、Recommended、Recipient、OverrideCost、Outcomes、Chosen、Scores、Costs、Relations | 保留现有消费者合同，可增只读逐候选明细、裁决类型、投入汇总；确保 Scores 含义明确 |
| `SA/Coordinators/SettlementAllocationCoordinator.cs` | `PrepareElection` 缓存；`CheckSnapshot` 重新核对资格；`PreviewPlayerRuling` 当前用 EligibleClans；`TryResolveElection` 预检、当前仅玩家费用二次检查、执行守卫 | 与模型统一候选集合、无申请兜底和支付规则；确认前重新计算；守卫不变 |
| `SA/Presentation/SettlementElectionVM.cs` | `Bind` 普通投票用 ClaimantClans，君主卡片用 EligibleClans；缓存 `_rulingPreviews`；`CanSelect` 检查 PlayerCost；`FormatCost` 票/推翻/总价；`GetSelection` 用推荐与最高票集合 | 君主卡片改共享裁决集合；预览与最终支付一致，确认前新报价；无申请显示唯一统治氏族；不展示 AI 硬限制 |
| `SA/Presentation/SettlementElectionOptionVM.cs` | `Tally`、`WinPercentage` 和支持者使用票数、真实 Influence | 保持票数显示和现有支持档位；可加只读政治投入说明，不改投票行为 |
| `SA/Diagnostics/SettlementAllocationDiagnostics.cs` | `ElectionPrepared`、`ResolutionPlanned`、`ResolutionCompleted`、`ResolutionRejected`、`ResolutionFailed`，均有 IsPlayerKingdom 过滤 | 基于结果明细新增有界日志，保留已有结算诊断，不在 UI preview 输出 |
| `SA/Services/SettlementResolutionService.cs` | `Execute` 调 OnShowDecision、beginWrites、Transfer、Influence、Relations、RemoveDecision、KingdomConclusion、CampaignConclusion | 不改写入顺序、事件或关系结算；只消费新计划 |
| `ModifiedPolitics/tests/Test-SettlementCooperation.ps1` | 已有 PS7 + Debug DLL 反射 fixture，构造 ClanPoliticalPowerSnapshot；测试旧阶段函数 | 原测试继续通过，新增第四阶段专项脚本 |
| `M/ModifiedPolitics.csproj` | netstandard2.0、LangVersion latest；本地 D:\Steam 游戏 DLL；依赖 ModifiedArmy；模块资源复制 | 不加外部依赖、不改框架、部署配置 |

原生基线：`code/KingdomElection.cs` L374–400（AI 随机）；L426–443（归一化）；`code/DefaultClanPoliticsModel.cs` L230–268（费用公式/玩家分支/AI 0.8/政策）；`code/KingdomDecision.cs` L452–461（FlexibleEthics quote）；`code/SettlementClaimantDecision.cs` L254–269（0/20/60/100）；`code/Supporter.cs` L104–116（枚举）；`code/DecisionOutcome.cs`（InitialMerit / Support / TotalSupportPoints / WinChance）；`code/DefaultPerks.cs`。根 AGENTS.md 已读取。

原生 `DetermineOfficialSupport` 将 `TotalSupportPoints` 变为票数比例（分母 +0.001），而费用公式按差值/3 * 最高档费用 * 1.4，并有基于原始 1/2/3 点的玩家分支。因此现有自定义封地流程调用原生费用会产生低费用和不一致。**仅在本域替换费用，不 Harmony patch 原生通用模型。**

## 3. 原生 API 核验与阻塞项

实施者用本地最新 DLL（与 csproj 引用相同）及 ILSpy 检查 `TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultTraits`、`TraitObject`、`DefaultPerks.Charm` 相关成员，必要时按仓库反编译惯例补 `code/DefaultTraits.cs`、`code/TraitObject.cs`；基线 `code/DefaultTraits.cs` 不存在。验证 `Honor/Valor/Calculating/Authoritarian/Oligarchic/Egalitarian`、等级范围和政治倾向是否互斥；前三阶段已编译用到政治属性，不重定义。验证 `FlexibleEthics` quote 是否只影响普通档位以及 `RoyalPrivilege` 政策判断；以实际本地成员为准。确认 `DecisionOutcome.InitialMerit` 下游消费者，不能把新政治收益强行塞入原生 merit 属性而造成 UI 或事件语义变化。搜索 `InitialMerit`、`SettlementResolutionResult.Scores`、`ResolutionPlanned` 和 `ElectionResolved` 的调用者并记录处理。确认 `IsKingsVoteAllowed`、`ClanToExclude`、`IsAllowed`、`ApplyByKingDecision` 及 native 事件对兜底的限制。不得猜 DLL API 或硬编码特长折扣值。

## 4. 推荐代码组织与职责

新增文件名为建议，沿用当前命名风格；如果现有同职责结构可复用，不机械复制。

```text
ModifiedPolitics/ModifiedPolitics/SettlementAllocation/
  Domain/
    SettlementElectionResult.cs                 # 共享合法裁决集合/估值输入
    SettlementResolutionResult.cs               # 保留合同 + 明细
    RulerPoliticalInterest.cs                   # 只读评分分解（建议）
    SettlementRulingEvaluation.cs               # 只读逐候选成本/限制/净收益（建议）
  Models/
    RulerPoliticalInterestModel.cs              # 政治收益，纯公式 + native 输入适配
    SettlementOverrideCostModel.cs              # 标准政治投入及实际费用
    SettlementResolutionModel.cs                # 合法集合、逐项评估、计划组装
  Coordinators/SettlementAllocationCoordinator.cs
  Presentation/SettlementElectionVM.cs
  Diagnostics/SettlementAllocationDiagnostics.cs
```

政治模型可拆成只读输入 capture 与静态 pure math 方法。费用模型最好提供传入数值/quote/政策的可测 overload。没有必要新增 service 或全局 cache。优先使用 `double` 中间结果，边界防止 NaN/Infinity；最终费用 int；不要使用 netstandard2.1 才有的 `Math.Clamp`/`double.IsFinite`。保持 internal sealed、已有 namespace 和只读集合惯例。每个新/重构运行文件按 AGENTS.md 写文件级注释，关键方法 XML summary。原则：模型不写资源、不发事件、不进行随机调用。

## 5. 裁决集合与快照（先实施）

### 5.1 共享解析

实现例如 `SettlementResolutionModel.GetLegalRecipients(election, ruler)` 或单独纯 helper，供 Model、Coordinator、VM 使用同一集合。不能各自复制 `EligibleClans` 判断。

```text
前置：decision 未取消，ruler 存在且仍属于 eligible voters、领袖健在、非佣兵且王国未灭亡；
如 ClaimantClans 非空：仅 ClaimantClans（已在 EligibleClans 中，去重）；
如 ClaimantClans 为空：只返回 ruler（NoApplicants fallback）；
如 ruler 不合法：现有异常/拒绝，不寻找其他氏族；
普通候选保持原生 ClanToExclude；无申请例外只针对 ruler。
```

这里必须特别处理当前 `TryResolveElection` L400 的 `EligibleClans.Count == 0`、L408 的玩家 EligibleClans 检查、L417 最终 live candidate 检查、`OpenElection` 附近 L300 的空集合拦截、`PreviewPlayerRuling` L352、VM Bind L241；否则即使模型增加兜底，入口也会把它拦掉。正常申请不得绕过旧所有者排除。**实现默认解释**：当仅因 `ClanToExclude` 导致 ruler 被排除且无任何申请，用户明确的无人申请归君主例外优先于本 mod 普通候选排除；但若本体存在独立不可授予限制/事件安全风险，停止并说明，不强行绕过 native 合法性。无合法统治氏族时不乱改封地归属。

玩家无申请：保留现有玩家裁决界面并提供唯一统治氏族、0 费用确认，提交后必然授予自身（不新增自动跳过 UI 的路径，避免改变玩家通知生命周期）。这是“直接授予”在现有交互下的实施解释；如用户要求即时自动结算再另行修改。AI 无申请直接生成唯一合法结果，不需要政治评分选择。

### 5.2 时点和输入一致性

- 选举准备时已有 `Power` 快照，应直接使用，不在 UI 每张候选卡上重新 Capture 或重新运行阶段2/3。`Power.TargetEconomy` 即目标经济价值；`Power.Relative(j)` 是当前实力，`Power.Relative(j,j)` 是授予 j 后的实力，`Power.Share(ruler,j)` 是同一授予 j 情景的君主实力。
- 统治氏族为 AI 且是申请者时从 `AiClaimEvaluations` 取对应 `Value.ClanValue`。玩家君主不在该列表中；若需用于诊断或展示，用现有 `CalculateSettlementValueForClan` 在同一准备时点算一次，存 runtime 快照或只读裁决上下文。不可用 native GetSettlementValueForFaction 替代。兜底不要求编造申请记录或自投。
- `WithPlayerVote` 保持原 Power 和既有评估、只附加真实玩家 vote；若增新估值字段亦原样传递。当前玩家君主不参与普通自投记录（`CalculateElection` 排除 player，RequiresPlayerVote 排除 ruler）；保留这条既有交互语义，不能为玩家君主凭空制造 100 投入或票数。
- 当前政治关系、领袖属性、政策、技能、实际支付储备由合法裁决上下文读取一次。建议在正式裁决/一次预览批次中统一捕获政治关系及政治倾向，避免跨候选实时混用；实力和票保持已准备快照。正式提交重新确认当前 ruler、可用权限、政策与支付能力。即使储备变化，也不重算前三阶段。若预览成本可能变化，刷新并要求用户重新确认已显示的价格，而非偷偷扣不同费用。若当前缓存失效，走既有 `CheckSnapshot`，不得重复写资源。关系查询复用 native FactionManager，按王国 eligible voters 取，不包括候选自身/统治氏族的大贵族评估。
- `Power == null` 在现有代码仅当无 voters；若仍有合法 ruler 却缺 Power，属于不一致，应拒绝并走准备错误路径，不能用虚拟实力替代；无申请兜底不依赖 Power。检查 `GetInputs`/Share 字典成员，缺失不静默插入。

## 6. 政治利益公式（完整）

记 V = `Power.TargetEconomy`，V_clan = 阶段1领土价值。P、Q 来自已有 snapshot；不计算军事/金钱/家族等级、捕获者奖励或旧 InitialMerit。分母不为正时已有 Share/Mean 处理活动维度；所有维度为零时相对实力为 0。预期情景只在领土分量添加目标一次，影响力和成年家族成员仍为快照值。不得把授予 j 情景的 j 与授予 ruler 情景的 ruler 比较。

### 6.1 通用函数

```text
clamp01(x) = max(0, min(1, x))
f(x) = x*x*(3 - 2*x)             # x 先约束在 [0,1]
r(R) = sign(R)*f(clamp01((abs(R)-20)/80))
M_R(R) = 1 + (R<0 ? 0.4 : -0.2)*f(clamp01((abs(R)-20)/80))
```

关系原生范围 -100..100；复用 `ClanCooperationModel.RelationFactor`，可以提取共享 smooth / signed relation helper 但不能改变原阶段3测试结果。

### 6.2 自身收益

`U_self = V_clan`（只有合法 ruler 申请或无人申请兜底可选，兜底强制无需比较）。政治倾向、私人关系不改变自身收益。不附加固定优待、乘2、族等级或原生贫困奖励。

### 6.3 小贵族扶持

```text
B_base = 0.5 * V * max(0, 1-Q_j)
L_j = 0.75*r(R_jruler) + 0.25*T_j
```

T_j：威权 +1，中立 0，寡头 -0.5，平等 -0.5。所有政治 trait 激活条件与第三阶段一致 `>0`。用户接受系数，未明确多种政治倾向并存的合成细节：推荐将活跃项相加并 clamp 到 [-1,1]（例如威权+寡头 = 0.5，寡头+平等=-1，三种=0），若 native 定义确证互斥则自然退化为表值；不得自行新增持久属性，报告实现选择。L 在 [-1,1]。

```text
对每个 k in EligibleVoters，排除 ruler 与 j：
  W_k = clamp01((Q_k-1)/1.5)
  A_j = max(W_k * max(0,r(R_jk)))  # 对大贵族亲近
  O_j = max(W_k * max(0,-r(R_jk))) # 对大贵族敌对
无可用 k => A_j=O_j=0
M_p = (0.35 + 0.45*max(0,L_j) + 0.2*O_j)
      * (1-0.8*A_j) * (1-0.8*max(0,-L_j))
B_support = B_base*M_p
```

`Q_k>1` 即有连续权重，1.5 并非硬切点（实力等级仅描述）；Q>=2.5 权重1。分别取最大值而非平均；亲近与敌对可同时存在。没有大贵族时依旧保留支持君主的权重。M_p 范围 0.014..1（若实际 trait 组合限制可能达不到边界）。政治友好不是永久优待：Q>=1 扶持为0。

### 6.4 王权威胁

```text
Qp = Power.Relative(j, j)
Pp_j = Power.Share(j, j)
Pp_r = Power.Share(ruler, j)
D1 = max(0,Qp-1)
C1 = 0.5*D1/(1+D1)
X = Pp_j/Pp_r
C2 = 0.8*f(clamp01(X-0.5))
C_threat = V*(C1+C2)*M_R(R_jruler)
```

若 Pp_r=0 且 Pp_j>0，直接 C2=0.8；若双方为0，C2=0。不使用 Infinity 继续运算。C1 上限渐近0.5，C2 上限0.8，M_R=[0.8,1.4]。Qp 和 X 同一授予情景。授予大贵族成本即使关系100也不会降到零。扶持使用当前 Q；威胁使用授予后 Qp，防止小贵族瞬间成为大贵族仍获不合理高分。

### 6.5 君主政治倾向

| 激活 trait | 自身 | M_support | M_threat |
|---|---:|---:|---:|
| 中立 | 1 | 1 | 1 |
| 威权主义 | 1 | 1 | 1.3 |
| 寡头主义 | 1 | 0.9 | 0.8 |
| 平等主义 | 1 | 1.2 | 1.1 |

多 trait 同时激活：建议乘法（与第三阶段 `IdeologyFactor` 已有做法一致），例如三项时 support=1.08、threat=1.144；native 若互斥无需特殊路径。自身系数始终1。

```text
U(j) = j == ruler ? V_clan : B_support*M_support - C_threat*M_threat
```

输出不可变明细：currentQ, projectedQ, projectedRulerQ/share, ratio 或 zeroRuler 标记, V, V_clan（自身）, relation, ideology, loyalty, affinity, opposition, supportBase, supportFactor, supportBenefit, concentration, directThreat, relationFactor, threatCost, rulerIdeologyFactors, U。不要为日志重算。

## 7. 推翻费用（最终采用线性投入率）

### 7.1 汇总标准政治投入

| VoteWeight | 标准投入 | 实际承诺 `ClanVote.Influence` |
|---:|---:|---|
| 0 | 0 | 0 |
| 1 | 20 | native quote，可能折扣 |
| 2 | 60 | 同上 |
| 3 | 100 | 同上 |

纯方法建议 `NominalInvestment(int weight)`，严格处理 0..3，未知档位视快照不合法；不能通过原生费用查报价替代标准映射。只统计有效 positive vote，目标必须属于申请者，voter 必须属于 EligibleVoters，且每 voter 最多一条（含零票记录也检查重复）。不使用 `CooperationScore` 或原生 `DecisionOutcome.TotalSupportPoints` 作费用输入。不计尚未确认玩家票。实际 `Influence` 字段保留供现有支持者 UI 及其他消费使用，不替换为标准政治投入。

```text
N = EligibleVoters.Distinct.Count  # 含弃权、统治氏族、只排除候选但有投票资格的旧所有者
I_j = sum(NominalInvestment(v.VoteWeight) where v.Target==j)
I_total = sum_j I_j
T = I_total / (100.0*N)
```

若 I_total=0，推翻费用0；N=0 但总投入>0、重复票、非法目标或 I_total>100N 属于不一致，走现有拒绝路径，不靠 clamp 隐藏错误。合法 T in [0,1]。可用一个汇总 dictionary / read-only tally 一次构建，避免逐候选扫描全票。

### 7.2 推荐集合与费用基准

使用 `HighestVoteClans`，不是最大影响力投入者。若最高票为0，该集合应为空；无申请、无投票不产生推翻。最高票并列时，从最高票集合中找政治投入最大者 `b` 作为统一费用基准；若投入相同，以 ordinal StringId 固定。`Recommended` 单值建议使用此基准作为日志/结果中的代表，集合仍是权威；如果最终选另一个并列者，不能称为推翻。

对每个合法 j：

```text
isOverride = highest.Count>0 && !highest.Contains(j)
如果 !isOverride => rawCost=0
如果 isOverride：
    R_j = 1-I_j/I_total
    R_b = 1-I_b/I_total
    D = max(0, f(R_j)-f(R_b))
    rawCost = 2000*T*D
```

这是所有未获选者政治投入形成的非线性阻力增量，而不是 `f((I_b-I_j)/I_total)`，也不是 `f(R_j)` 全额收费。因为同一 I_total 下其他候选投入也反映在 R_j、R_b 及 T，不要再附加一项重复惩罚。无选举时 R_j/R_b 建议返回0或 nullable，避免除零。选非最高票但政治投入不低于 b 时 D=0；仍需检查制度权限。公式在合法域理论最大2000，但不设置 1200 cap；玩家可支付实际高于1200的费用。系数2000由用户接受，不能擅自调参。

### 7.3 实际费用折扣与取整

用 `decision.GetInfluenceCostOfSupport(ruler, FullyPush)` 获得最高普通档位实际报价（native FlexibleEthics）。对原生封地决议标准最高档100，建议 `skillFactor = quote/100.0`。这样沿用已商定技能折扣，不重新硬编码 FlexibleEthics 数值；两类君主共用相同规则。若本地核查发现 quote 有其他动态因素，明确记录；对负数/零等异常 quote 按 native 契约判断、拒绝非法输入，不能让异常导致无成本推翻。正常使用 `0 < quote <= 100`；若合法 native 规则出现 >100，先说明与当前“折扣”合同差异，不擅自夹断。王室特权：`decision.Kingdom.ActivePolicies.Contains(DefaultPolicies.RoyalPrivilege)`（核查 namespace）。

```text
rawAfterSkill = rawCost * skillFactor
rounded = 5 * floor(rawAfterSkill/5)
actual = hasRoyalPrivilege ? floor(rounded*0.8) : rounded
```

沿用本体先五倍数向下取整、后 RoyalPrivilege 乘0.8 并转 int，因此政策后费用可以为4的倍数而非5。为避免 `double` 边界误差（如理论 1000 算成 999.9999999999999），在纯公式实现约定绝对极小 epsilon（例如 floor(value/5+1e-9)；只用于浮点误差，不改变实际费用档位）；测试精确边界上下。政策折扣可用整数 `rounded*4/5`，无浮点误差。实际费用不为负；不额外套用原生 AI 的0.8特权或玩家分档。不要在已扣 `quote` 技能的基础上再乘一遍 FlexibleEthics。预览、正式计划、日志、扣费使用同一个 actual。

## 8. 实际可支付与 AI 主观成本

### 8.1 普通费用（保留当前阶段5前置合同）

当前 `GetOrdinaryCost`：若 EligibleVoters.Count==1 则0；调用 `decision.GetInfluenceCost(outcome,vote.Voter,Weight(vote.VoteWeight))`；获胜全额；落败拥有 `DefaultPerks.Charm.GoodNatured` 则0，否则整数除2。普通投票费用按最终授予者计算，不能使用相同固定值扣给所有候选。每个候选的君主普通投票费用只从真实 ruler vote 推导（若没有则0）。保留普通成本以及现有关系结算语义，不另加对 B/C/D/E 的影响力扣款。

### 8.2 硬性门槛

I 是正式裁决当时、扣款前的 ruler.Influence（有限、非负，或负储备按0供判断，按现有模型保护，不修改存量）。C 是完成所有折扣取整后的额外推翻费用，O 是该候选下君主普通投票费用。

```text
所有君主：合法候选 + (!isOverride || IsKingsVoteAllowed) + (C+O <= I)
AI 再加：C <= 1200 && (C == 0 || C < I*0.25)
玩家：不应用上述 AI 两项，任何费用只要给得起即可。
```

零成本零储备允许；C=750、I=3000 正好25%拒绝；C=1200、I=4800 同样拒绝；C=1200、I=4801 且普通费用可支付则允许；C=1201、I=100000 AI 仍拒绝；玩家可支付则允许。不要将 25% 分母改为 I-O 或把 O 混入 25% 分子，O 仅用于总额可支付。不要将 1200/25% 放到通用费用模型或 UI 禁用条件。

### 8.3 性格与主观政治成本

```text
H = clamp(Honor,-2,2)
V_a = clamp(Valor,-2,2)
A_c = clamp(Calculating,-2,2)
M_personality = 1 + 0.1*H - 0.05*V_a + 0.05*A_c
C_subjective = C==0 ? 0 : C*(1+2*C/I)*M_personality
U_net = U-C_subjective
```

M_personality=[0.6,1.4]。合法 AI 正费用时 I>0 且 C/I<0.25，所以储备修正<1.5。性格不修改实际费用、不放宽硬门槛。不参与 Mercy/Generosity，不把性格叠加进自身价值。玩家手选不调用主观分数决定合法性；可选诊断只展示实际费用，不能根据 U_net 阻止玩家。净收益评分只扣额外推翻费用的主观成本，不重复扣普通投票费用（普通费用仅约束支付，沿用用户确认模型）。

## 9. 最终裁决算法与结果数据

建议逐候选构造不可变 evaluation：clan、vote count/rate、nominal investment/share、isCouncilChoice/isOverride、base/target resistance、total investment/N/T、D、raw、skill factor、round、policy、actual、ordinary、total、stock、ratio、blockedReason、U、C_subjective、U_net。被排除选项保留日志明细但不参与排序，避免用 NaN/Infinity 伪装有效分数。结果添加 `RulingKind` 如 `NoApplicantsFallback / NoEffectiveVotes / CouncilChoice / Override`，包括零费用的 Override。建议 `RejectReason` enum/稳定字符串：`IneligibleRecipient`, `KingOverrideDisallowed`, `AiAbsoluteLimit`, `AiRelativeLimit`, `InsufficientInfluence`, `InvalidSnapshot`, `InvalidRuler`, `NoPayableRecipient`。可附多个失败原因，主原因排序稳定，正常 AI 放弃仅 Debug 明细而非 Warn。

```text
Calculate(election, ruler, explicitRecipient=null):
  拒绝 RequiresPlayerVote=true 的未完成选举（UI 暂态不可用于正式结算）。
  recipients = shared legal candidates
  positiveVotes = validated election.Votes
  build outcomes for recipients (包含无申请 fallback ruler)
  add supporters to relevant outcomes once
  tally = nominal investments once; recommended representative once
  capture common valuation, relations, ruler traits/policy/influence
  for each recipient:
      price = override cost from same tally
      ordinary = ruler vote ordinary cost in that scenario
      eligibility / rights / payability; for AI check 1200 & 25%
      if AI & legal: political benefit - subjective cost
      retain diagnostics of legal and rejected rows
  if explicitRecipient != null: use exactly that option if legally payable (player rules)
  else if no claimants: choose legal ruler at zero extra fee
  else: choose AI allowed candidate with max net; tie council, votes, ordinal id
  if no allowed: return failure through existing reject flow; don't relax AI limits or debit anyway
  costs = current ordinary settlement map for selected recipient
  add selected actual override exactly once to ruler's ordinary cost
  relations = existing CalculateRelations(election,positiveVotes)
  return immutable plan with selected native outcome
```

模型的玩家分支由显式选择且 ruler == Clan.PlayerClan 确认；协调器已检查二者一致，不能让任意 AI explicitRecipient 参数绕过阈值。若测试需要区分模式，使用显式纯策略参数而不是 mock 全局玩家。自动裁决时只有一个候选仍然执行支付/原生资格守卫；无人申请时无普通 vote，费用应为0。若所有候选因当前普通投票支付不足被排除，不擅自创造替代授予者；报告现有失败路径（游戏中需验证是否可能）。不改其他 voter 在计划准备后影响力减少的现行结算政策；这是第五阶段议题。

排序使用 `OrderByDescending(Net)` 再 `ThenByDescending(IsCouncilChoice)` 再 `ThenByDescending(Votes)` 再 StringComparer.Ordinal；同分为确定性精确数值比较，不使用违反传递性的 epsilon comparer；若需要近似并列需明确统一舍入规格，不擅自改变。删除 `MBRandom.RandomFloat`、旧 `difference>10`、`300+cost`、仅尝试 preferred 的分支。

## 10. 原生 Outcome 与结算边界

- 保留 `SettlementResolutionModel.IsReady` 及原有 `SupportSetter/WinChanceSetter` 兼容性保护；`CreateOutcome` 仍构造 `SettlementClaimantDecision.ClanAsDecisionOutcome`、SetSponsor、TotalSupportPoints 按现有 `votes/(TotalVotes+0.001f)`、WinChance 按 UI rate/100；它们仅用于 native event/UI，不参与新推翻费用。`InitialMerit` 必须核查 native 消费者：旧 `ScoreCandidateMerit` 不再用于政治裁决。如果确实需要该值供原生兼容，可保留独立 legacy outcome merit 构建并注明仅兼容用途；若无消费则删除，不默认改成负的政治分数。不要为了“清理”影响 native 消费者。
- 只构造合法裁决集合及其有效 supporter；零票 applicant outcome 保留。无申请 outcome 只含合法 ruler、零票。保持 `Outcomes`、`Chosen`、`Recommended`、`Recipient` 等现有合同；对 `Scores` 可保留 `float` 的基础政治收益投影并让日志明确其含义，另加 double 明细供排序与诊断，禁止通过 float 截断选择 winner。
- `GetOrdinaryCost`、`CalculateRelations`、`Weight` 保持旧公式（`Weight` 还供阶段2/3及 UI 调用）。`CalculateRelations` 对每个 claimant 和每条 positive vote（排除本人），支持基础实际 quote/20 乘候选数>2?4:2，反对 -basis，Sturgian feat 维持。用户关于“得罪其他候选”的第四阶段费用由增量阻力体现，第五阶段关系变化还未重新设计，不在此加君主额外关系惩罚。
- `SettlementResolutionService.Execute` 仍是唯一写入所有者：OnShowDecision -> beginWrites -> Transfer (`ChangeOwnerOfSettlementAction.ApplyByKingDecision`) -> 支持状态 -> Influence (`ChangeClanInfluenceAction.Apply`) -> Relations -> RemoveDecision -> KingdomConclusion -> CampaignConclusion。没有有效票时 SupportStatus.Equal 保持。成本合计只扣一次，未选项不收费，预览不写。守卫 `_resolving`、`_resolutionAttempts` 以及异常日志保持；不加自动重放、补偿、rollback 或新存档机制。对结算回调可能抛异常的问题沿用 AGENTS.md 明确记录，不在本任务偷偷修复。

## 11. Coordinator、UI 与现有生命周期的施工细节

### 11.1 协调器

逐个核对而非全局替换 `EligibleClans`（普通申请/投票仍需要它）。

- `PrepareElection`：仍只在真实 UI 入口或自动到期准备选举，不在 notice、preview 触发计算；`_elections` cache 生命周期不变；如增加只读估值数据，在准备时生成，避免多次估值。若 `RequiresPlayerVote` 则不能先裁决。
- `OpenElection`：对于玩家君主，使用共享 legal recipients 而不是 `EligibleClans.Count>0` 判断可打开；无申请也能返回包含 ruler fallback 的选举快照；普通玩家有申请者才出现投票流程。
- `GetPlayerVoteCost` / `SubmitPlayerVote`：保留普通投票条件（玩家 claimant 只能自投或弃权等）、实际报价检查、`WithPlayerVote` 一次追加。不要把玩家普通票改为标准报价。
- `PreviewPlayerRuling`：确认当前 player 是 ruler、decision 可打开、快照是当前缓存、无需待确认普通票、当前合法集合包含 recipient；共享费用模型生成显式选项的结果，玩家不得受 1200/25% 检查。若报价有效但暂时付不起，可通过只读 evaluation 提供成本供 UI 显示，禁用确认；不能因 `Calculate` 返回 null 让所有不可支付卡丢失成本。可将 `EvaluateRuling` 与 `BuildPlan` 分离：前者总返回合法性/费用，后者仅对允许选择生成 plan；避免把不可支付 preview 当成可执行计划。预览不得调用结算 service。
- `TryResolveElection`：保留现有 unresolved、pending、ReferenceEquals、ruler 身份、_resolving/_resolutionAttempts、取消/资格检查。以共享 legal recipients 替换针对玩家与 final recipient 的旧 `EligibleClans.Contains`；普通候选仍与 live eligible 核对，兜底核对 live ruler 资格及无 claimant 快照条件。构建计划后，AI 和玩家均重新验证当前 ruler 的总支付能力，AI 再验证额外费用硬限制。确认路径必须拒绝不合法 explicit recipient，且不能改为系统代选。若发生有效费用变动且玩家已看过旧报价，重新显示并要求确认；使用现有 UI 状态更新，不重投。无合法可支付对象时走一次既有 reject/失败流程，不反复每 tick 打日志。
- 不修改 `CheckSnapshot` 对 voters/eligible 集合的匹配机制；若变更 ruler 而两集合未变，必须仍能确认当前 ruler 与准备/显示上下文一致；核查现有通知、claim 状态、取消分支。不可在玩家 UI 打开时自动用 AI 结算。
- 执行前不引入任何实际写入；服务 beginWrites 仍标记唯一执行尝试，最终 `ElectionResolved` 只在成功后发生。结果事件、移除 decision 和 UI 关闭逻辑保持。

### 11.2 VM/UI

- `SettlementElectionVM.Bind`：普通投票继续 `snapshot.ClaimantClans` + 弃权卡；玩家君主的裁决卡来自共享合法裁决集合，非申请者不再展示为可授予对象。无申请仅一张 ruler 卡，0 推翻费用，可正常确认。无投票但有申请展示所有申请者（含零票）。结果页 `ShowResult` 现有补入 winner 卡的行为保持。
- `_rulingPreviews` / `CanSelect` / `CanConfirm` / `InfluenceCostText` / `ExecuteConfirm` / `FormatCost` 一致消费同一报价/合法性。预览不能重复调用阶段2/3、Capture power 或触发 RNG，优先一次批量 context 生成明细缓存；确认时使用现时政策/技能和影响力复核，变价刷新旧预览/绑定。如果费用超1200或占比>=25%，玩家卡片仍可选择，只要支付得起。制度禁止 override 时即使费用0也禁止该选项。普通投票的已有报价和玩家支出能力保持。
- `GetSelection` / `CardStatus`：继续展示加权支持率；最高并列者不显示推翻，零成本非推荐仍显示推翻；无申请/无有效票不显示误导性的推翻状态，可复用现有文本或新增对应本地化字符串。若展示名义投入必须明确“政治投入（标准档位）”，不能与“实际支付影响力”混淆。
- `SettlementElectionOptionVM` 支持者图标、名义票数、真实承诺 quote、百分比均保持；不把 ClanVote.Influence 改成政治投入。无需重做 UI 布局。确认 Gauntlet prefab bindings 可编译、可加载、滚动适用多候选；只有必要时改 `SettlementAllocation/UI/SettlementElection*.xml`，不得破坏其他选举界面。

## 12. 日志与本地化（必须）

沿用 `SettlementAllocationDiagnostics` 和 `IsPlayerKingdom`。玩家无王国时不输出 AI 封地决策日志；其他王国的 Debug/Info/Warn/Error 均抑制，全球配置/启动错误按 AGENTS.md。不要按 UI 刷新或每个 tick 重复打印。

建议修改 `ResolutionPlanned`：一次摘要记录王国、目标封地、君主、裁决类型、候选数、N、有效票、总标准投入、T、议会推荐集合及代表、最终授予对象、实际推翻费、君主普通费、合计费用、影响力库存。每个申请者最多一条 Debug 分解，按候选 StringId 稳定排序；所有必要数据来自 plan 中已计算明细，不再次评估。字段示例：

```text
kingdom=<localized> settlement=<localized> ruler=<localized>
candidate=<localized> votes=6 voteShare=20% politicalInvestment=200 investmentShare=20%
currentQ=0.35 projectedQ=1.01 projectedRulerQ=2.70 relation=100
loyalty=0.75 affinity=0 opposition=1 support=... threat=... benefit=...
baseResistance=0.5 resistance=0.8 delta=0.396 participation=1
rawCost=792 skillFactor=1 royalPrivilege=false overrideCost=790 ordinaryCost=50
stock=3000 ratio=0.263333 blocked=AiRelativeLimit
```

例中数字只是字段示意，不当作单一真实计算记录。裁决摘要 Info/现有 appropriate level，候选被 AI 正常阈值排除仅 Debug；真正非法输入/失败才 Warn/Error。完成消息 `ResolutionCompleted` 应区别 fallback、无有效票、议会推荐、Override（含零费用）；保留已有费用/关系诊断但避免重复打印同一评分两次。建议新增/复用 key 前缀 `MP_Resolution...`、`MP_Election...`，实际定位 `ModuleData` 下 English base/简体中文资源（搜索现有 `MP_ResolutionPlanned`、`MP_ElectionRulingCost` 精确定位，不猜文件名）。英文模板+汉化，所有 `{VARIABLE}` 占位符一一对应，主身份用本地化名称，StringId 仅作必要附加字段。中文日志类别尽量五字以内，如“封地裁决”。删除废弃 key 前查全仓库引用，只删确认无消费者者；本次不无关清理。

## 13. 施工顺序与每步验收

A. **预检与基线**：记录 HEAD/status、DLL 版本、当前 native signatures、相关调用图；先读测试实际参数；可先构建当前基线并跑阶段3测试。若当前基线不通过，报告现有失败，不把失败归因第四阶段。

B. **候选集合与 immutable inputs**：单一合法对象入口，扩充必要输入（如果现有已足够就不新增），先写资格和无申请/无票测试。保持 `WithPlayerVote` 及申请/合作阶段不变。同步检查 coordinator/VM，否则不要认为该子步骤已可用。

C. **纯政治模型**：实现关系/亲近/敌对/威胁/政治倾向及详细结果，先运行纯数值测试和已存在的实力快照测试。模型仅计算，不触碰 state。保留阶段3原实现。

D. **纯费用模型**：标准投入统计、最高票代表、增量阻力、折扣和取整，添加合法 vote 组合 fixture；单独测 1200 以上仍返回真实费、AI/玩家不混。独立公式输入允许注入 quote，不能 mock 成永远100掩盖真实 native quote。

E. **决策整合**：逐候选评估、限制、净收益排序、显式玩家选择、生成现有 plan；确保旧固定门槛和随机删除。测试无申请、无票、最高并列、零费用 override、制度限制、王室特权、能力阈值、普通投票费用。

F. **协调器/UI**：合法集合贯穿 preview、submit、preflight；验证缓存、待玩家确认、确认价格变化、无申请唯一卡、玩家高费用可选择。复查 service 保持原单次结算。诊断/汉化完成。

G. **整体回归**：编译，运行全部相关已有测试及专项脚本、静态 diff/资源检查，视本地授权进行游戏验收；未执行游戏则明确 BLOCKED。不要提前部署，不提交。

## 14. 测试矩阵（Codex 必须补测试并报告实际结果）

沿用 `ModifiedPolitics/tests/Test-SettlementCooperation.ps1` 的 PS7 反射 fixture 风格（已读，Debug DLL、RuntimeHelpers.GetUninitializedObject、internal static/private flags、Assert-Near）。新增建议 `ModifiedPolitics/tests/Test-SettlementRuling.ps1`。尽量用纯输入函数和现有 snapshot 构造，避免未经初始化的 native Clan 上读取 Leader/Name/Kingdom。纯策略测试传 string ID 或 fixture ordinal key；不要为测试引入运行时写入 API。以下编号可组合，但都需有断言或说明 BLOCKED；纯公式容差约 1e-6，实际费用严格整数。

| ID | 类型 | 场景与断言 |
|---|---|---|
| P01 | 政治 | Power.Share/Relative 复用，授予 j 时相同分母、原持有目标排除一次 |
| P02 | 政治 | 无经济/影响力/成人分量，活动维度均值；全零相对0 |
| P03 | 政治 | 自身 U 精确等于阶段1 ClanValue；君主政治倾向不改变 |
| P04 | 政治 | Q=0/0.5/1/1.5，基础扶持 V*0.5/V*0.25/0/0 |
| P05 | 政治 | 同 Q、支持君主与敌对大贵族优于单独支持；亲近大贵族严重减分 |
| P06 | 政治 | r(-100)=-1，-20..20=0，r(100)=1；连续边界 |
| P07 | 政治 | 支持指数中立、威权、寡头、平等及组合的范围与值 |
| P08 | 政治 | Q_k=1/1.5/2.5，W=0/1/3/1；排除自己和 ruler |
| P09 | 政治 | 分别 max 亲近/敌对，不因与不同贵族关系相反被平均抵消 |
| P10 | 政治 | 无其他大贵族时 A=O=0；M_p 合法；全部极值 |
| P11 | 政治 | Qp=1/1.5/2/3，C1=0/1/6/0.25/1/3 |
| P12 | 政治 | X=0.5/0.75/1/1.25/1.5/2，C2=0/0.125/0.4/0.675/0.8/0.8 |
| P13 | 政治 | Pp_r=0 且 Pp_j>0 -> C2=.8，双方0 -> 0；无 NaN |
| P14 | 政治 | 关系-100/-60/0/60/100，威胁因子1.4/1.2/1/.9/.8 |
| P15 | 政治 | 小贵族获巨额封地变强，当前扶持仍计算，但 projected threat 抵消 |
| P16 | 政治 | 三种君主政治倾向及组合修正；不影响自身 |
| P17 | 政治 | 同 V、Q 时亲王小贵族优于亲大贵族；强大盟友仍有威胁 |
| F01 | 费用 | 0/1/2/3 -> 0/20/60/100；实际 quote 16/48/80 不改变政治投入 |
| F02 | 费用 | 单 voter 只能一条，非法 weight、目标、非 voter、重复、NaN 等拒绝 |
| F03 | 费用 | N=10 一人20/60/100且选择零票人，费用40/120/200（无折扣） |
| F04 | 费用 | N=10 总投入0 无推荐，费用0；N=0 且有效投票非法 |
| F05 | 费用 | N=10 全部100且支持一人，选择零票人理论2000（不得截断） |
| F06 | 费用 | A100,B300,C200,D200,E200，N=10、B为最高票：A费用375、C/D/E各220；逐项验证增量 SmoothStep，不用错误旧表 |
| F07 | 费用 | 票数最高与投入最高不一致：A七轻=7票/140、B两全=6票/200，B推翻费0、仍 isOverride |
| F08 | 费用 | 最高票并列但名义投入不同，两个并列均0；第三方费用基准取并列投入最大 |
| F09 | 费用 | 推荐者本人0；选择高政治投入非推荐仍可零费；制度禁止时拒绝 |
| F10 | 费用 | T=0、0.02、0.1、0.5、1；非线性 D；费用非负、同条件支持投入增加时成本不增 |
| F11 | 费用 | 技能 quote=80，raw=128 -> round=100；王室特权 ->80（非玩家专属） |
| F12 | 费用 | raw 4.99/5/9.99/10 与浮点边界，向下取整；政策后可为4的倍数 |
| F13 | 费用 | 1200/1201/2000 实际费用保留，阈值由裁决层执行 |
| F14 | 费用 | 当前玩家票未确认不计入；确认 WithPlayerVote 后只追加一次并保留 power |
| F15 | 费用 | N 包含弃权、非申请、有投票权旧所有者，排除佣兵等 |
| D01 | 裁决 | AI 1200、库存5000且 O 可支付允许；1201 拒绝 |
| D02 | 裁决 | C=750、I=3000 拒绝；745 允许（O 合法）；C=1200,I=4800 拒绝 |
| D03 | 裁决 | C=0,I=0,O=0 可选；C=0,O>0,I=0 禁止 |
| D04 | 裁决 | 玩家 C=1500,I=2000 可选（O 合计可支付）；AI 不可选 |
| D05 | 裁决 | 玩家 C=400,I=500,O=100 允许；O=101 禁止；比例阈值不参与 |
| D06 | 裁决 | AI 普通费按候选胜负分别检查，使用扣前 I 作比例分母 |
| D07 | 裁决 | H/V/Ca=-2..2，personality 范围 .6..1.4，正荣誉+10%/级，正勇敢-5%/级 |
| D08 | 裁决 | subject cost 仅额外推翻费，C=0 时为0，I=0无除零 |
| D09 | 裁决 | 最高政治收益选项不合格，继续扫描次优，不直接退回议会 |
| D10 | 裁决 | 同净收益优先最高票集合、再票数、再 ordinal ID；重复计算相同结果，无 RNG |
| D11 | 裁决 | 统治氏族申请可选；未申请但有他人申请时拒绝显式 self；非申请其他氏族拒绝 |
| D12 | 裁决 | 无申请仅 ruler、0票/0费；AI 直接选；玩家唯一确认；合法性例外按 §5 核对 |
| D13 | 裁决 | 有申请无有效投入只从申请者选择，费用0；ruler 未申请不可选 |
| D14 | 裁决 | IsKingsVoteAllowed=false：只能选最高票集合；非推荐零费仍拒绝 |
| D15 | 裁决 | 无投票时无 override，不因 IsKingsVoteAllowed=false 禁止所有候选 |
| D16 | 裁决 | 无合法 ruler、待玩家 vote、无可支付候选，明确失败无资源写入 |
| D17 | 裁决 | 固定合法 vote 组合三场景：自身、亲王小贵族、议会大贵族（附录） |
| D18 | 裁决 | 极高 I，费用>1200 仍拒绝；玩家能支付同报价 |
| I01 | 集成 | 现有 claim value/application/cooperation 全测试不变；玩家普通投票不重投 |
| I02 | 集成 | `CalculateElection` 未完成结果拒绝正式执行；WithPlayerVote 不改变 AI票/Power |
| I03 | 集成 | Preview 多次、打开/关闭/重开无写入、无随机重新计票、无重复日志 |
| I04 | 集成 | 玩家 UI 候选仅申请者，未申请的 ruler 不显示；兜底唯一卡/零费用 |
| I05 | 集成 | UI 成本/按钮与模型一致，玩家高价可选，支付不足不可选，制度限制也生效 |
| I06 | 集成 | 预览后影响力、政策、特长、ruler、资格改变，确认前重新验证，变价重新确认 |
| I07 | 集成 | 胜败普通费用、GoodNatured、单一 voter 保持；关系公式保持 |
| I08 | 集成 | 计划 Costs 选中 ruler 普通费+推翻费只累加一次；未选项无扣款 |
| I09 | 集成 | ownership、influence、relation、decision remove、events 原顺序，成功一次；OnShowDecision=false 无写入 |
| I10 | 集成 | 结算异常路径不重复执行写入，现有 _resolutionAttempts 守卫保持 |
| I11 | 集成 | 无申请或无票结果 SupportStatus.Equal、事件 native outcome 正确 |
| I12 | 集成 | 最高票并列者不显示推翻；非推荐零费显示推翻；结果页名称/票率正确 |
| I13 | 集成 | 不改变其他王国决议 native 模型/Harmony，全模块可编译、UI资源能加载 |
| I14 | 集成 | 所有新日志汉化与变量对应；仅玩家当前王国；preview 不刷日志；无 raw ID 主体 |
| I15 | 集成 | 旧存档可载入、待处理选举生命周期保持；不新增 SaveId/SyncData |

补充属性测试：对合法 0..3 权重组合随机枚举（测试中可固定 seed，运行逻辑不得新增 RNG），断言 I_total<=100N、T∈[0,1]、最高票集合费用0、实际费用非负且未被1200截断、每候选净收益选择合法。对 R=-100..100、Q>=0 样本检查关系函数单调和端点；数值 finite 检查。对用户未明确的复合政治 trait 处理执行 §6 推荐并记录。禁止把抽象手算验证声称为游戏验收。

## 15. 构建和交付门槛

在本地仓库根目录运行（实际以当前环境为准）：

```powershell
git status --short
git diff --check
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj -c Debug --no-restore
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementCooperation.ps1
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementRuling.ps1
```

先枚举 `ModifiedPolitics/tests` 实际已有文件名，并执行所有与阶段1–3及封地分配 UI/流程相关的脚本，不能凭空宣称脚本存在。若 `--no-restore` 因依赖未还原失败，按仓库指示处理后重试；本地 TaleWorlds DLL 不存在时真实标记 BLOCKED。检查 `git diff --stat` 和完整 diff：仅允许目标域、必要现有本地化及测试/明确授权反编译文件；不得修改其他 module、项目引用、存档 ID、阶段1–3算法或 native 全局决议。游戏中手工验证 AI 和玩家君主上述场景（若没有部署授权/游戏不能运行，记录 BLOCKED；不自行部署）。

最终报告：起始与结束 HEAD、实际修改文件、调用链、参数/边界、测试命令和逐项 PASS/FAIL/BLOCKED、游戏/存档未验证事项、剩余风险。不要提交/推送/部署，除非用户另行明确要求。用户需要第五阶段时，以实际新代码为准继续，不提前改结算。

## 16. 公式模拟：合法投票组合及可复算基准

以下为独立 Python 数值模拟，不依赖游戏 DLL。不是阶段2/3自动产生投票的实测；固定投票用于压力测试。所有投票组合严格遵循每氏族最多一次、申请者先自投、非申请者支持或弃权、标准20/60/100。默认无技能和王室政策、性格/政治倾向中立，AI 自投3票（100），其他情况按实际投票。目标经济价值800、对君主价值900；10个氏族的既有封地/影响力/成年家族如下，封地已排除本次目标。

| 氏族 | 封地价值 | 影响力 | 成年成员 |
|---|---:|---:|---:|
| A 君主 | 1800 | 3000 | 9 |
| B 大贵族 | 1600 | 2400 | 8 |
| C 亲王小贵族 | 120 | 450 | 3 |
| D 亲大贵族 | 180 | 450 | 3 |
| E 普通 | 500 | 800 | 5 |
| F | 400 | 600 | 4 |
| G | 350 | 500 | 4 |
| H | 300 | 400 | 3 |
| J | 250 | 300 | 3 |
| K | 200 | 250 | 2 |

关系 B-A=-60，C-A=100，C-B=-100，D-A=0，D-B=100，其余中立。模拟将君主库存变化同时反馈到重新准备的实力快照（不同选举），实际游戏同一选举不重新准备。普通投票费用 A 获选100，否则50；无 GoodNatured。下列结果由独立 Python 公式脚本计算，不采用前次聊天手填数值。

### 16.1 基础政治收益复算（I=3000）

| 氏族 | 当前Q | 授予后Q | 扶持收益 | 威胁成本 | U |
|---|---:|---:|---:|---:|---:|
| A | 3.0829 | 3.5882 | 0.0000 | 0.0000 | 900.0000 |
| B | 2.6529 | 3.1841 | 0.0000 | 845.9502 | -845.9502 |
| C | 0.3420 | 1.0650 | 233.5763 | 19.5174 | 214.0589 |
| D | 0.4052 | 1.1203 | 16.6545 | 42.9650 | -26.3105 |
| E | 0.9022 | 1.5759 | 13.6854 | 151.3881 | -137.7027 |

### 16.2 分散议会（君主影响力 3000）

实际投票记录（氏族:对象/权重）：A:A/3、B:B/3、C:C/3、D:D/3、E:E/3、F:B/1、G:B/1、H:C/1、J:弃权/0、K:弃权/0。
议会推荐 B；总投入 560；最终 AI 选择 **A**。

| 候选 | 票数 | 标准投入 | U | 未取整费用 | 实际推翻 | 普通费 | 净收益/限制 |
|---|---:|---:|---:|---:|---:|---:|---:|
| A | 3 | 100 | 900.000 | 80.612 | 80 | 100 | 815.733 |
| B | 5 | 140 | -845.950 | 0.000 | 0 | 50 | -845.950 |
| C | 4 | 120 | 214.059 | 42.755 | 40 | 50 | 172.992 |
| D | 3 | 100 | -26.310 | 80.612 | 80 | 50 | -110.577 |
| E | 3 | 100 | -137.703 | 80.612 | 80 | 50 | -221.969 |

### 16.3 小贵族替代（君主影响力 2500）

实际投票记录（氏族:对象/权重）：A:A/3、B:B/3、C:C/3、D:D/3、E:E/3、F:B/3、G:B/3、H:B/3、J:C/3、K:C/3。
议会推荐 B；总投入 1000；最终 AI 选择 **C**。

| 候选 | 票数 | 标准投入 | U | 未取整费用 | 实际推翻 | 普通费 | 净收益/限制 |
|---|---:|---:|---:|---:|---:|---:|---:|
| A | 3 | 100 | 900.000 | 648.000 | 645 | 100 | 比例限制 |
| B | 12 | 400 | -915.414 | 0.000 | 0 | 50 | -915.414 |
| C | 9 | 300 | 208.644 | 272.000 | 270 | 50 | -119.676 |
| D | 3 | 100 | -29.247 | 648.000 | 645 | 50 | 比例限制 |
| E | 3 | 100 | -149.285 | 648.000 | 645 | 50 | 比例限制 |

### 16.4 议会阻力过大（君主影响力 3000）

实际投票记录（氏族:对象/权重）：A:A/3、B:B/3、C:C/3、D:D/3、E:E/3、F:B/3、G:B/3、H:B/3、J:B/3、K:C/3。
议会推荐 B；总投入 1000；最终 AI 选择 **B**。

| 候选 | 票数 | 标准投入 | U | 未取整费用 | 实际推翻 | 普通费 | 净收益/限制 |
|---|---:|---:|---:|---:|---:|---:|---:|
| A | 3 | 100 | 900.000 | 944.000 | 940 | 100 | 比例限制 |
| B | 15 | 500 | -845.950 | 0.000 | 0 | 50 | -845.950 |
| C | 6 | 200 | 214.059 | 792.000 | 790 | 50 | 比例限制 |
| D | 3 | 100 | -26.310 | 944.000 | 940 | 50 | 比例限制 |
| E | 3 | 100 | -137.703 | 944.000 | 940 | 50 | 比例限制 |

### 16.5 绝对费用阈值（君主影响力 10000）

实际投票记录（氏族:对象/权重）：A:A/3、B:B/3、C:C/3、D:B/3、E:B/3、F:B/3、G:B/3、H:B/3、J:B/3、K:B/3。
议会推荐 B；总投入 1000；最终 AI 选择 **B**。

| 候选 | 票数 | 标准投入 | U | 未取整费用 | 实际推翻 | 普通费 | 净收益/限制 |
|---|---:|---:|---:|---:|---:|---:|---:|
| A | 3 | 100 | 900.000 | 1736.000 | 1735 | 100 | 绝对限制 |
| B | 24 | 800 | -443.036 | 0.000 | 0 | 50 | -443.036 |
| C | 3 | 100 | 248.713 | 1736.000 | 1735 | 50 | 绝对限制 |

### 16.6 特殊费用验证

N=10、A100/B300/C200/D200/E200，全部由10个氏族各投入100组成，B 9票最高；T=1。实际费用：A=375、B=0、C=220、D=220、E=220。这是最终公式复算值。
- 仅有一个候选人获得总投入 20，选择零票申请者，费用 40。
- 仅有一个候选人获得总投入 60，选择零票申请者，费用 120。
- 仅有一个候选人获得总投入 100，选择零票申请者，费用 200。
- 仅有一个候选人获得总投入 1000，选择零票申请者，费用 2000。

独立脚本断言：四组裁决选择、五候选费用、四个低/满投入案例及四条阈值边界均 PASS。仅公式级验证，未执行 C# 或 native 调用。

### 16.7 平衡观察

- 线性 T 会使第三阶段常见的低投入选举费用明显低于满参与压力测试；不预先调高系数，后续按游戏日志评估。
- 标准投入与实际 quote 脱钩有意设计，制度权限仍有效。
- 极端大封地不放宽 AI 硬门槛；不将固定投票模拟当成前三阶段实测。

## 17. 最终检查表

- [ ] 核查最新工作树、DLL 及原生属性定义。
- [ ] 无申请归合法君主；有申请者只允许申请者；无有效票不收费。
- [ ] 标准投入计算增量 SmoothStep × 线性 T × 2000；AI 阈值独立，玩家只需支付及制度权限。
- [ ] 所有合法候选逐项评估，确定性排序，无新增 RNG。
- [ ] UI、preview、正式提交一致；普通投票、结算、资源所有权、存档合同不变。
- [ ] 日志、汉化、测试、构建、diff 证据完整，未验收项标记 BLOCKED。
- [ ] 不部署、不提交、不推送。
