# ModifiedPolitics 封地分配第三阶段：氏族合作模型 Codex 详细施工任务书

- 版本：V1.0（第三阶段最终讨论稿的施工基线）
- 仓库：`GuihuaZhou/bannerlord`，远端 `main`
- 已核对 HEAD：`64a4b51de4e7bd1aa99501ad477eb8a00ef17366`，`feat(ModifiedPolitics): model settlement claim value and applications`
- 工作区：`D:\workspace\bannerlord`；目标模块 `ModifiedPolitics/ModifiedPolitics`
- 任务性质：实现第三阶段，不是重新接管本体封地决议；不得实现第四、五阶段，不修改已验收的第一、二阶段。
- 前置设计参考：`ModifiedPolitics_Settlement_Allocation_Phase1_2_Codex_Plan_V2.md`（已实现）；本任务以当前源码及本文所列最新确认规则为准。
- 方案编写时读取了远端上述 SHA 的目标源码、原生反编译文件和根 `AGENTS.md`。未访问本地游戏 DLL、工作区状态或存档；所有代码片段是施工参考而非已编译实现。文末期望值不是已通过的测试结果。

## 0. 施工原则与用户确认记录

### 0.1 玩法目标

王国内部氏族政治合作以自身利益为先，至少不能让竞争对手受益。氏族对强大候选人扩张产生抵触，私人关系仅能有限地缓解或加剧抵触，不是独立的正向投票理由。强大氏族仍然可以主动申请封地并支持自己；其他氏族是否愿意支持它，由第三阶段政治收益决定，不是本体式直接降低强者申请分数或自动向弱者分配封地。

本阶段回答：未申请封地的 AI 氏族是否合作、支持哪个合法候选人、投入多少影响力。申请人自身的支持已经在第二阶段决定，不再计算。玩家自由操作，君主裁决与实际扣费仍由现有后续流程负责。

### 0.2 已确认的规则（后续消息优先，禁止恢复旧方案）

| 事项 | 实施规则 |
|---|---|
| 综合实力 | 封地客观经济实力60%、当前影响力30%、成年Hero数量10%；相对王国总量归一化 |
| 不纳入 | 军事实力、金币、氏族等级、每日净影响力收入；不引入独立政治资源/预算 |
| 实力基准 | 相对王国内有效氏族平均实力；使用连续值，等级只用于理解/诊断 |
| 政治威胁 | 候选人获得目标封地后的预期实力；相对自身差距70%、高于平均的集中程度30%，缩放20 |
| 私人关系 | 原生氏族关系 [-100,100]；中立区间 [-20,20]；平滑插值，最大缓解20%、最大放大40% |
| 统治氏族 | 取消独立统治氏族折扣；只通过观察者政治倾向决定容忍度 |
| 政治倾向 | Authoritarian 对统治氏族0.6、普通1；Oligarchic 对统治氏族1.2、普通1；Egalitarian 对所有候选人1.2；中立1 |
| 制衡收益 | 最高政治威胁减该候选人政治威胁，不给私人关系额外奖励 |
| 已有支持 | 候选人自身票数和此前其他氏族支持票数一起影响竞争力；外部票数边际收益递减 |
| 选举顺序 | 每场选举随机排序未申请AI氏族，单轮逐个决策；前面的结果即时供后面的氏族观察 |
| 禁止机制 | 不做两轮、多轮、战术重投、预测胜率、预测未来投票、领先/落后边际胜率修正 |
| 合作投入 | `min(100,S,I*min(0.15,S/500)*M)`，性格 `M=1+0.1*Generosity-0.1*Calculating`；0/20/60/100名义档位，不保证最低20 |
| 扩展 | 共同利益、共同敌人不单独重复建模；预留未来派系/共同利益扩展点，不实现派系与历史债务 |
| 结算 | 只记录承诺票与实际报价，不扣影响力，不修改关系/归属，保持阶段4/5现状 |

特别注意：用户取消的是“两轮策略性投票”，**不是取消已有外部支持**。必须实现随机顺序的一次性合作投票，而非恢复旧版独立 LINQ Select，也不是先算所有票再进行第二次修正。

### 0.3 工程实施默认（明确区分用户规则和工程选择）

以下细节为使实施无歧义而给出的工程默认，不代表用户逐项指定；Codex 按此施工，若本地事实冲突则报告，不擅自更改玩法：

1. 成年成员使用 `Clan.AliveLords` 去重，`Age >= AgeModel.HeroComesOfAge`，存活、属于当前 clan；男女、被俘、未率队均计入；不把雇佣同伴计入贵族家族规模。不硬编码18岁。若本地 API 的族属语义不同，先核实而不是直接换用 `Clan.Heroes`。
2. 综合实力的统计集合统一使用现有 `GetEligibleVoters(decision).Distinct()`，含同王国的合格统治氏族、玩家、因 `ClanToExclude` 无候选资格的合法投票者。这里排除雇佣兵、已消亡、无活领袖及已离国氏族；不只统计申请者。不在合法选举之外变更王国成员过滤。该集合同时作为平均值分母和威胁评估的数据域。
3. 目标封地从所有当前持有者的经济统计排除；每个假设分配场景中只增加一次。观察者与候选人必须采用同一假设的王国总量和平均值。政治影响力及成年成员冻结在本次准备时，不预测扣费或将来成长。
4. 分母为0的实力维度贡献为0，不重新分配权重。平均实力为0则相对指数统一0，政治威胁0；所有比较用未舍入浮点值。
5. 政治倾向用 `GetTraitLevel(...) > 0` 判定是否存在；不是把政治倾向当成 -2～2 的普通性格，也不假定互斥。多个倾向同时为正时乘各自适用因子（原讨论建议）；0或负值不激活。不增加按政治倾向等级叠加的乘方。`DefaultTraits.cs` 远端不存在，实际定义/取值范围由本地 DLL 或反编译进一步核实，记录结果。
6. 外部支持者数量和每个支持者的实际承诺力度都应记录；最终已确认竞争力公式仅使用外部票数之和，不再为支持者数量额外加分（避免重复权重）。自身票数和外部票数分开。
7. 玩家尚未正式投票时没有自身票数，也没有外部票数：玩家主动申请仅建立候选资格，AI 按玩家自身0票计算竞争力。绝不估算玩家将投入的档位，也不替玩家投票；玩家最后确认的票不导致 AI 重投。玩家君主不参与普通 AI 合作投票。
8. 无候选者或仅一个候选者时，制衡模型不会产生正收益（后者 `maxThreat==candidateThreat`）；未申请AI弃权。现有无申请/全0票裁决兜底不变，不新增虚拟票或强行分配给唯一候选。
9. 分数完全相同，沿用既有 ordinal StringId 规则选择较小 ID，随机仅用于未申请AI投票先后，不再为平分消耗随机数；若所有收益不正，弃权。不对浮点分数先格式化、不以展示等级决定胜负。
10. `S`、威胁及相对指数不硬截断到100；最终名义投入已经有100上限。性格乘在资源意愿项上，因而积极性格可能让有效投入比例超过15%（最多21%），这是最终已接受公式的数学含义，不再额外截成15%。
11. 采用现有 Campaign 随机数 `MBRandom.RandomInt` 做 Fisher-Yates；先用 StringId 稳定化输入再洗牌，避免底层容器次序本身成为隐式随机来源。每次正式构建快照最多一次洗牌；有效快照复用不洗牌，真实失效重建和读档后的重建依旧遵循现有生命周期，不新增存档字段。
12. 直接复用阶段2的价格语义：名义档位决定意愿上限，实际 native 报价用于支付能力校验，报价<=0的正档位按异常跳过并记录原因。技能折扣不提升已由名义上限禁止的档位。避免新增统一预算账本或实际资源预留。

## 1. 本地施工前检查（必做）

在仓库根执行并记录：

```powershell
Set-Location D:\workspace\bannerlord
git rev-parse --show-toplevel
git branch --show-current
git rev-parse HEAD
git status --short
git log -1 --oneline
Get-Content AGENTS.md
rg --files -g AGENTS.md -g '!**/bin/**' -g '!**/obj/**' ModifiedPolitics
rg --files ModifiedPolitics | rg -i 'test|validation|clancooperation|settlementallocation|\.csproj$'
rg -n 'CalculateCooperationScore|DetermineSupport\(|MatchTier\(|new SettlementElectionResult|new ClanVote|CooperationScore|MP_ElectionCooperation' ModifiedPolitics
```

根 AGENTS 的强制要求：域优先组织代码，Model 不做资源写入，Coordinator 保留工作流职责，日志只在玩家王国输出、需汉化、业务不因日志重算，保存格式不变，不引入跨模块静态缓存，不擅自 commit/push/deploy。远端两个 `ModifiedPolitics/AGENTS.md` 路径在该 SHA 不存在；本地如有更深层 AGENTS 必须遵守。发现本地有后续提交时，以实际源码复核本方案集成点；不可覆盖无关工作区改动。

本项目是 SDK `netstandard2.0`，LangVersion latest，引用本地游戏 DLL；不使用仅新 .NET 运行时才有的 API（例如 `Random.Shared`、`Math.Clamp`，除非实际目标验证支持；用 Math.Min/Max 实现 Clamp）。不为了测试而改游戏目标框架或模块依赖。用户未要求部署或提交。

## 2. 当前源码事实与差距

以下路径基于 `ModifiedPolitics/ModifiedPolitics/`，简称模块根 M；下文 SA=`SettlementAllocation/`，CC=`ClanCooperation/`。行号基于已核对的远端 SHA，后续本地变更可能移动。

| 文件与入口 | 当前事实 | 本次改造 |
|---|---|---|
| `SA/Models/SettlementAllocationModel.cs:25-49` | `GetEligibleVoters` 过滤王国非雇佣兵等；先评估所有合法AI申请，确定 claimantSet；现用单次 LINQ Select 同时生成自身票与合作票 | 保留资格和阶段1/2计算；先初始化全部AI自身票，再随机排列非申请AI，逐个评分并更新外部支持 |
| 同文件 `:52-86` | `DetermineSupport` 用关系最高者且>0；40/70关系映射60/100档；`MatchTier` 根据实际报价降档 | 移除旧关系阈值业务；新模型直接输出合作收益及名义档位，用原生报价确认；禁止保留旧路径作为隐式 fallback |
| `CC/Models/ClanCooperationModel.cs:11-16` | public `CalculateCooperationScore(Clan initiator,Clan target,ClanCooperationType cooperationType)` 返回原生氏族关系，只有 SettlementAllocation 场景 | 改为基于明确场景上下文的政治威胁/收益计算，不再使用旧关系评分；复核公开 API 调用方 |
| `CC/Domain/ClanCooperationType.cs` | enum 仅 SettlementAllocation | 保留；不要新增未实现的场景 |
| `SA/Models/SettlementClaimValueModel.cs:50-62` | `CalculateSettlementEconomicValue` 提供客观封地经济值（城镇/城堡、附村、港口等） | 直接复用，禁止复制公式；无需修改该模型玩法 |
| `SA/Models/SettlementClaimApplicationModel.cs:13-44` | 一次决定 ShouldApply/Weight/Cost，Landless 可0票，有地必须非零，原生报价<=0视异常 | 原样保留；`SettlementClaimEvaluation.ToSelfVote()` 直接生成申请票 |
| `SA/Domain/ClanVote.cs` | Voter、Target、Influence（承诺）、VoteWeight、nullable CooperationScore；内部类型 | 保持四个票字段契约；CooperationScore 改为第三阶段最终收益，附加诊断不改变票的含义 |
| `SA/Domain/SettlementElectionResult.cs:12-49` | immutable snapshot 保存候选人/资格/票、AI申请评估；WithPlayerVote 复制原 AI 票，汇总正票 | 增加第三阶段只读诊断结果；复制时保留；不改变 tally 与 HighestVoteClans |
| `SA/Coordinators/SettlementAllocationCoordinator.cs:216-239` | PrepareElection 在真实 UI 进入或自动裁决时计算一次；`_elections` 缓存；`_preparing` 防重入；异常已有诊断 | 无需改变生命周期；不从提示通知/UI预览调用新模型 |
| 同文件 `:257-271,307-344,362-372` | ForgetElection 清理、玩家选票由原生报价生成、CheckSnapshot 比对资格集合 | 保持；玩家追加票不重新评估/洗牌；资格变化导致已有快照失效不属于重投机制 |
| `SA/Diagnostics/SettlementAllocationDiagnostics.cs:65-109` | ElectionPrepared 按玩家王国过滤；记录申请评估、VoteWeight/CooperationScore 及汇总 | 增补按顺序的合作评估记录，避免重新计算；更新中文汉化 |
| `SA/Models/SettlementResolutionModel.cs` | 用正权重票构造 supporters，`Weight(1/2/3)` 映射原生支持枚举，后续君主评分、费用及关系由该模型处理 | 只读使用 Weight API；不改裁决/成本计算 |
| `SA/Services/SettlementResolutionService.cs` | 实际调用 ChangeClanInfluenceAction、归属与关系结算 | 禁止修改 |
| `SA/Presentation/SettlementElectionVM.cs` | 玩家票预览/确认、普通候选列表或君主全部合法候选列表 | 保持；不新增 UI 功能，不为显示重算 |
| `ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml` | `MP_ElectionCooperation` 现有“合作分 {VALUE}” | 更新语义为制衡/合作收益，新增结构化日志汉化 |

仓库搜索结果显示旧 `CalculateCooperationScore` 的实际引用位于上述两个文件。远端搜索索引可能滞后；必须用本地 rg 复核。若发现其他已存在业务消费者，必须明确 API 迁移路径；不能让封地分配继续调用旧纯关系函数，也不能用无场景上下文的旧 API 伪造正确收益。若无其他调用，允许替换旧签名，不保留废弃双轨逻辑；公开签名变化及引用审计写入报告。

### 2.1 原生 API 已有依据

| 原生反编译文件 | 已核对用途 |
|---|---|
| `code/Clan.cs:454-480` | Fiefs 为 Town 列表，Settlements 为定居点缓存，含附村；只选实际拥有的城镇/城堡 |
| `code/Clan.cs:496-531,1618-1694` | AliveLords 与 Heroes/Companions 分离；死亡迁出 AliveLords；同伴被加到 Heroes 而不是 AliveLords |
| `code/Hero.cs` | 儿童判断使用 `Age < HeroComesOfAge`；成年按 >=，使用本体 AgeModel |
| `code/FactionManager.cs:228+` | `GetRelationBetweenClans` 基于双方存活成年领主的加权关系，特别加权领袖/配偶/双方领袖；返回 int，不自行维护关系 |
| `code/DefaultClanPoliticsModel.cs:164-168` | `DefaultTraits.Authoritarian/Egalitarian/Oligarchic` 均通过 `Leader.GetTraitLevel` 读取 |
| `code/HeroHelper.cs:355-364` | 独立检查三种政治属性是否 >0，不能预设互斥 |
| `code/KingdomPolicyDecision.cs` | 三种政治倾向参与原生政策决议；本文政治威胁系数是新 mod 设计，不是本体公式 |
| `code/SettlementClaimantDecision.cs:254+` | 原生封地支持档位0/20/60/100 |
| `code/KingdomDecision.cs:452+` | `GetInfluenceCostOfSupport` 使用 native 技能折扣，现有 Weight 映射可复用 |
| `code/RecruitPrisonersCampaignBehavior.cs` / `code/TroopRoster.cs` | 本体 `MBRandom.RandomInt(count)` / `RandomInt(0,count)` 用于列表下标；本地确认上界排除 |

注意：`code/DefaultTraits.cs` 在远端基线查询为404；不能声称已核实政治倾向的全部底层定义。已有原生调用已确认属性名称及 >0 判断，施工时用本地 DLL 验证并记录。不要为了本任务顺手提交反编译文件；若本地需要补充，在单独报告列出。

## 3. 架构、类型与数据所有权

### 3.1 推荐文件组织（允许按真实命名适度调整，不做无关迁移）

```text
ModifiedPolitics/ModifiedPolitics/
  ClanCooperation/
    Domain/
      ClanCooperationType.cs             [保留]
      ClanPoliticalPower.cs              [新增：原始量、当前份额及相对指数]
      ClanPoliticalPowerSnapshot.cs      [新增：本轮统计域、总量、假设分配计算]
      ClanPoliticalThreatEvaluation.cs   [新增：相对差距、集中度、修正因子、威胁]
      ClanCooperationEvaluation.cs       [新增：威胁、制衡收益、已知票、最终收益]
    Models/
      ClanPoliticalPowerModel.cs         [新增：实力计算纯函数/本体数据适配]
      ClanPoliticalThreatModel.cs        [新增：关系/政治倾向与威胁评估]
      ClanCooperationModel.cs            [修改：基于当前场景计算合作收益]
  SettlementAllocation/
    Domain/
      ClanVote.cs                        [必要时仅扩展诊断/语义注释]
      SettlementCooperationVoteEvaluation.cs [新增：单个非申请AI决策的只读结果]
      SettlementElectionResult.cs        [修改：保留阶段3快照数据]
    Models/
      SettlementCooperationVoteModel.cs  [新增：顺序上下文下选目标、确定档位]
      SettlementAllocationModel.cs       [修改：正式选举编排]
    Diagnostics/SettlementAllocationDiagnostics.cs [修改]
  ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml [修改]
```

`ClanCooperation` 通用领域应不依赖 SA 的 `ClanVote`、`SettlementClaimantDecision` 或 `SettlementResolutionModel` 类型。通过数值输入、`Func<Settlement,float>` 经济估值代理或由 SA 构造的 raw rows 注入，不使通用领域反向引用特定封地选举领域。票数与费用选择、随机编排属于 SA。现有阶段1的客观封地估值服务只在 SA 侧使用和传入数据，不复制它、不建立第二套封地价值系统。`ClanCooperationType` 保留场景标识，未知值应明确拒绝而非使用旧关系计算。

不要为了展示架构而过度拆分：如果多个只读 DTO 很小，可以在同域组织在合理的文件中；不创建 Service/Behavior/Harmony Patch/Manager/DI 框架去包装纯计算。新增类尽量 internal，现有 public API 需检查外部调用后决定；公开入口不得暴露可变集合或 internal 类型造成编译错误。

### 3.2 单轮快照分层

1. **当前实力输入快照**（不变）：有效氏族、每个 E/I/H、原生关系与领袖属性可按决策采样，不在正式准备以外缓存；当前封地经济值目标一次求值，其他封地每次选举至多一次。
2. **假设分配实力**（不变）：每个候选人获得目标后各氏族的投影实力和平均实力；无需物理改变归属；每个候选人可复用投影总量和自身/观察者计算。
3. **政治威胁**（不变）：观察者→每个候选人，一次得到各候选人 T 和 maxT。政治威胁不读取动态票数、不随顺序改变。
4. **投票暂态**（唯一可变的本地数据）：本场的已生成票列表及候选人自票数/外部支持者/外部票数；每个未申请AI一次决策后立即更新。它是选票列表的派生统计，不是第二个资源账本；不跨场、不入存档。
5. **最终选举结果**（只读）：所有AI自票、合作票及必要诊断记录。WithPlayerVote 保留原顺序与原AI决策，不再次计算。

建议最小只读合同：

```csharp
// 示意签名，不要求照抄；可用适当的内部 DTO。
ClanPoliticalPowerSnapshot BuildPowerSnapshot(...);
ClanPoliticalThreatEvaluation EvaluateThreat(Clan voter, Clan candidate, ...);
ClanCooperationEvaluation EvaluateCooperation(ClanPoliticalThreatEvaluation threat,
    double maxThreat, int selfWeight, int externalWeight, int externalSupporterCount,
    ClanCooperationType type);
SettlementCooperationVoteEvaluation EvaluateVote(..., Func<int,int> quote);
```

所有纯函数应能用数值 fixture 独立验证；仅本体对象读取、引用身份与原生报价需真实 Campaign 环境。任何临时 `Dictionary<Clan,...>` 不得是 static mutable；对外 snapshot 采用数组复制/ReadOnlyCollection，内部暂态仅本场局部变量。

## 4. 氏族综合实力（阶段3.1）

### 4.1 有效氏族集合及数据采集

使用本次选举的 `voters` 数组（见0.3），固定 N；不把 mercenary、消亡氏族、已离国氏族、无活领袖氏族纳入王国分母；不因是否申请或是否有封地而改变统计集合。玩家无论是否申请都参与实力统计；`ClanToExclude` 仅不能成为候选，合法时仍统计和投票。若 N=0，走现有无有效候选/投票者路径，不构造虚假平均值，不随机抽取。

对每个 clan A：

- `E_A`：遍历 `clan.Settlements`，只计 `s != target && s.OwnerClan == clan && (s.IsTown || s.IsCastle)`；去重，使用现有 `CalculateSettlementEconomicValue(s)`，附属村庄已在其价值内部计算，不能再求和。不要使用 `CalculateSettlementValueForClan`（含文化/距离主观偏好）。也可遍历 `clan.Fiefs` 并取得 `Town.Settlement`，但必须保证同样的所有权与排除规则。目标哪怕暂时归某个氏族，也从所有当前统计中排除。
- `I_A = max(0, clan.Influence)`；非有限数值不默默吞掉。使用准备时的快照储备，不先减去自票的承诺成本，不在合作票生成后递减，也不预测最终退费。
- `H_A = clan.AliveLords` 中 distinct、`hero.Clan == clan && !hero.IsDead && hero.Age >= HeroComesOfAge` 的数量；使用游戏当前 AgeModel。若某些 native Hero 年龄非有限，显式处理错误而非当作成年。不要按性别、是否被俘或领军过滤。未成年人/已死亡/其他氏族/普通同伴不计。

应确保一个城堡/城镇只属于一个有效氏族，目标排除后当前总量 E_K；所有值非负，使用 double 做求和及比例以避免 float 溢出。阶段1 `CalculateSettlementEconomicValue` 的非有限异常照旧传播，不能悄悄把坏数据当0。缓存 E 值最多单次准备有效，避免每评估一个候选人遍历全部地图/封地。

### 4.2 当前实力公式

```
E_K = sum(E_i), I_K = sum(I_i), H_K = sum(H_i)
share(x,total) = total > 0 ? x / total : 0
P_A = 100 * (0.60*share(E_A,E_K) + 0.30*share(I_A,I_K) + 0.10*share(H_A,H_K))
P_mean = sum(P_i) / N, N > 0; otherwise 0
Q_A = P_mean > 0 ? P_A / P_mean : 0
```

`P_A` 以百分数数值表示，例如 12.5 代表12.5%，不是0.125；`Q_A` 无量纲，例如1.5代表王国平均实力的1.5倍。正常各维度总量正时 `sum(P)=100`，否则缺失维度权重按0贡献，总和可能小于100；因此不要无条件用100/N。平均值为0则所有 Q=0，避免 0/0。

### 4.3 实力等级（仅用于诊断，不分档计算）

| Q 范围 | 技术码 | 中文 |
|---|---|---|
| 0 <= Q < 0.5 | VeryWeak | 非常弱小 |
| 0.5 <= Q < 0.75 | Weak | 弱小 |
| 0.75 <= Q < 1.5 | Average | 一般 |
| 1.5 <= Q < 2.5 | Strong | 强大 |
| Q >= 2.5 | VeryStrong | 非常强大 |

这只为日志、人类分析提供标签，不用这些等级映射离散威胁系数。比较始终使用实际 Q。不要额外设“有地数量超过X直接敌对”。

### 4.4 假设分配后的实力（核心）

设目标封地客观经济价值 `V = economicValue`（直接复用 `CalculateElection` 已计算的结果）。假设候选氏族 B 获得该封地：

```
E'_K = E_K + V
E'_i = E_i + (i == B ? V : 0)
I'_i = I_i, H'_i = H_i
P'_i(B) = 100 * (0.60*share(E'_i,E'_K) + 0.30*share(I_i,I_K) + 0.10*share(H_i,H_K))
P'_mean(B) = sum_i P'_i(B) / N
Q'_i(B) = P'_mean(B)>0 ? P'_i(B)/P'_mean(B) : 0
```

对于观察者 A 评估 B，务必使用同一假设下 `Q'_A(B)` 与 `Q'_B(B)`。禁止用 A 的当前 Q 和 B 的投影 Q 混合比较，禁止把 V 加入多个候选人后再统一分母。由于每个候选人假设只授予同一目标一次，投影总量/平均可在本场一次算出并复用；每个候选人的经济分子独立。若观察者恰是目标原临时所有者，已经从当前 E 排除目标；其失去临时占有不另算惩罚（此阶段只评估候选人取得目标）。

所有候选人共享同一个目标 V，不用主观 V_clan。不要依据自票/合作票承诺金额改变 I，政治威胁在本轮保持固定，变化的只有后面的竞争力加成。

## 5. 政治威胁（阶段3.2）

### 5.1 基础威胁

```
D_relative = max(0, Q'_B - Q'_A)
D_concentration = max(0, Q'_B - 1)
T_base = 20 * (0.70*D_relative + 0.30*D_concentration)
```

第一项是候选人与观察者相对实力差；第二项是候选人的王国内实力集中程度，即使观察者更强，仍可能抵触另一个高于平均实力的候选人继续扩张。两项不得允许负值抵消；无须 cap 到100。若双方均不强且候选不强于观察者，威胁可以为0。威胁是方向性的，A 对 B 不必等于 B 对 A。

### 5.2 氏族关系及连续平滑修正

使用 `FactionManager.GetRelationBetweenClans(A,B)` 并 clamp [-100,100]。这不是直接领袖关系，也不是自建好感表。关系显示等级：[-100,-61]敌对，[-60,-21]不友好，[-20,20]一般，[21,60]友好，[61,100]非常友好。若将来数据改成浮点，边界可用 `R<-60` / `R<-20` / `R<=20` / `R<=60` / else；等级只用于诊断。

```
SmoothStep(x) = 3*x*x - 2*x*x*x       // x clamp [0,1]
if R < -20:  M_relation = 1 + 0.4*SmoothStep((-R-20)/80)
else if R > 20: M_relation = 1 - 0.2*SmoothStep((R-20)/80)
else: M_relation = 1
```

必须使用连续 SmoothStep，不使用五档跳变、不能恢复纯关系加分。关系100只能把非零基础威胁乘0.8，不能把威胁变0/负；关系-100乘1.4。若基础威胁为0，关系差本身不能制造负向政治利益（这一版不单独实现共同敌人/私仇）。函数在 -20 和20处连续且一阶导数为0；只在名义投入档位处允许行为离散。注意 R 是整数时观测步进属于原生数据粒度，不是模型人为跳变。

### 5.3 观察者领袖政治倾向

读取观察者 A 的 Leader：

```csharp
bool authoritarian = leader.GetTraitLevel(DefaultTraits.Authoritarian) > 0;
bool oligarchic = leader.GetTraitLevel(DefaultTraits.Oligarchic) > 0;
bool egalitarian = leader.GetTraitLevel(DefaultTraits.Egalitarian) > 0;
bool targetRuler = candidate == decision.Kingdom.RulingClan;
double m = 1.0;
if (targetRuler && authoritarian) m *= 0.6;
if (targetRuler && oligarchic) m *= 1.2;
if (egalitarian) m *= 1.2;
```

| 倾向（单项） | 统治氏族候选人 | 普通氏族候选人 |
|---|---:|---:|
| 无 | 1 | 1 |
| Authoritarian | 0.6 | 1 |
| Oligarchic | 1.2 | 1 |
| Egalitarian | 1.2 | 1.2 |

绝对禁止再乘原讨论中独立 `M_K=0.7`。中立者对君主没有身份特权；候选人自身的政治倾向不决定观察者的容忍度；玩家身份与 AI 身份完全平等。多个激活时乘法（例如威权+平等对君主0.72；威权+寡头+平等0.864），无倾向时1。此为工程默认，实机属性分布需核实。以后派系可能影响政治利益，但不要现在添加伪造的派系关系或代码读不存在的字段。

### 5.4 最终威胁

```
T(A,B) = T_base * M_relation * M_ideology
```

结果非负有限，不强制100上限；不要以 T 直接作为支持评分（T高代表不希望其受益）。建议 immutable DTO 保存观察者、候选人、投影 P/Q/mean、两项差距、基础威胁、原生关系值/关系标签、三个政治属性原始值、是否统治氏族、两个修正系数、最终 T。日志读取 DTO 不重算。

## 6. 合作收益（阶段3.3）

### 6.1 制衡收益

针对同一观察者 A 的实际候选人集合 C（包含零票无地/玩家候选、不得加入未申请者）：

```
T_max = max_{j in C} T(A,j)   // 空集合单独返回弃权
B_j = T_max - T(A,j)
```

`B_j >= 0`。如仅一个候选或所有威胁相同，则全部0；没有可供制衡的差异，不应花费影响力。最高威胁候选的制衡收益为0，即使已有大量支持，仍不会因乘法变成正收益。

制衡收益是相对于最不利候选人获益的潜在政治收益，不是胜率、不是选举实际收益保证。这个简化允许暂时忽略最威胁候选人的实际竞争力，不另设投票边际收益或预测。

### 6.2 候选人已有支持（随机单轮顺序）

对每个候选 j，时刻 t（当前观察者尚未提交其合作票）：

- `SelfWeight_j`：阶段2自身支持票权重，0..3；不等于影响力金额，玩家未投票时为0。
- `ExternalSupporterCount_j(t)`：此前已实际生成的非申请AI正票支持者数；不包括候选人自己、弃权者、未来AI、尚未投票玩家。
- `ExternalWeight_j(t)`：此前这些非申请AI给 j 的 `VoteWeight` 之和，0及以上。轻/强/全力=1/2/3，不是20/60/100，也不是技能折扣后报价。
- `TotalWeight_j(t) = SelfWeight_j + ExternalWeight_j(t)`，只用于解释/现有汇总；不得将 total 当 external 再重复加自身票。
- 保留每个支持者和力度的实际 `ClanVote` 记录；可由已生成投票列表派生支持人数和票数，或使用本轮局部增量统计。不得重复记录同一 voter；弃权为 target null, weight0, cost0，不是外部支持。

### 6.3 竞争力系数（最终确认）

```
M_competition_j(t) = 0.7 + 0.1*SelfWeight_j
                  + 0.3*ExternalWeight_j(t)/(ExternalWeight_j(t)+6.0)
S_j(t) = B_j * M_competition_j(t)
```

外部修正0~趋近0.3；基准0.7确保零自身票候选仍具竞争机会。自票权重应合法0..3；外部权重使用 double 或足够宽的整数累加，除法不可使用整数除法。禁止把 externalSupporterCount 当权重或再乘额外的人数奖励；例如三个轻度支持和一个全力支持均 externalWeight=3，公式结果一致，只是日志人数不同。外部支持是有限的强化，而非胜率预测；可能产生一定的从众聚集，随机顺序只避免固定顺序偏置，不保证每场结果平衡。

例：selfWeight=0 且 externalWeight=0,1,2,3,6,12 时系数分别为0.7,0.742857,0.775,0.8,0.85,0.9。已获其他支持随本轮实际票更新，不能缓存早期 M/S 给后面的AI。

### 6.4 共同利益、共同敌人和派系扩展

本期共同利益通过制衡强者体现，负面关系通过威胁放大体现；无独立同文化、联姻、共同敌人计数、派系关系、历史政治债务加成。不能重新把 `Relation` 添加到 S，也不使用以前的40/70关系档位。

将阶段3.2威胁 DTO 和阶段3.3收益计算分开，`ClanCooperationType` 和明确的场景输入可为以后扩展保留入口。若需要显式扩展参数，默认/现阶段应为0且无任何数据存储；不要新增虚假实现、配置或接口框架。未来设计可选择加入 faction alignment/utility，再独立验证。这版 S 严格等于 B*M，不加其他项。

## 7. 合作目标与影响力档位（阶段3.4）

### 7.1 选择对象

每个未申请AI：

1. 若没有候选人，直接弃权 (`NoClaimants`)；无需原生关系和报价。
2. 对全部合法候选人计算/读取本场该观察者的威胁，得到 T_max。然后用当前已知投票状态计算所有候选的 B、M、S。
3. 选择 S 最大且严格大于0的候选；完全相同分值按 `string.CompareOrdinal` 的最小 StringId。不要只挑有票候选，不要按等级筛掉弱者，不要忽略最高威胁候选在 maxT 中的贡献。
4. 若所有 S<=0，弃权 (`NoPositivePoliticalBenefit`)。
5. 只对最终最佳候选计算意愿与报价。若不能达到有效正档位，弃权；不转而投给次优候选（投入函数对 S 单调且费用只依赖 voter/weight）。

### 7.2 性格修正

```
G = clamp(voter.Leader.GetTraitLevel(DefaultTraits.Generosity), -2, 2)
C = clamp(voter.Leader.GetTraitLevel(DefaultTraits.Calculating), -2, 2)
M_personality = 1 + 0.1*G - 0.1*C
```

G/C 来源是投票者领袖；结果0.6~1.4。Generosity 越高越愿意帮助他人、Calculating 越高越谨慎投入。只修正资源意愿，不修正 T、S 或候选人排序。不要再次使用威权/寡头/平等属性来乘投入；Honor、Valor、Mercy 不参与本次模型。

### 7.3 直接选档公式（无独立预算机制）

```
I = nonnegative influence snapshot of voter
S = best candidate cooperation score
L = min(100, S, I * min(0.15, S/500.0) * M_personality)
```

`L` 是瞬时名义档位上限，不是预算、持久化字段或资源预留。三项各自含义：100名义最高档、合作收益本身上限、影响力储备与性格形成的资源意愿。与阶段2不同，**不使用 max(20,...) 保底**。收益不足20时无论有多少影响力均弃权。性格仅乘第三项；S 上限和100上限始终生效。

```
if L>=100: desiredWeight=3
else if L>=60: desiredWeight=2
else if L>=20: desiredWeight=1
else desiredWeight=0
```

名义档位按未舍入 L 比较，等于20/60/100时允许（不要用旧关系阈值，也不要把影响力报价折扣直接带入 S/L）。实际费用使用 `decision.GetInfluenceCostOfSupport(voter, SettlementResolutionModel.Weight(weight))`，从 desired 向下尝试到1，要求 actualCost>0 && actualCost<=I。实际费用由本体定价，原生 perk 兼容；不可因为报价折扣让 L<20 时选1档，也不可当 L=60 时因100档折扣低于60就越级选3。实际报价<=0属于异常报价：记录 `InvalidQuote=true`，继续尝试更低合法档；异常抛出走现有 ElectionFailed 路径，不伪造报价。全部不可支付则弃权。

正票：`new ClanVote(voter, target, actualCost, weight, (float)S)`。弃权：`new ClanVote(voter, null, 0, 0, score)`，详细原因及尝试对象保存于第三阶段评估记录；`CooperationScore` 语义更新为最终收益，不是关系值，也不是实际费用。若分值超出 float 可表达范围，明确异常或保留 double 诊断，不默默产生 Infinity。自票继续 `ToSelfVote()`，不填合作分。

建议原因码（技术英文，可本地化展示）：`NoClaimants`、`NoPositivePoliticalBenefit`、`BelowMinimumTier`、`NoPayablePositiveTier`、`SupportCommitted`；`InvalidQuote` 单独 bool；不要用“关系太低”描述弃权。弃权不会增加外部支持者数量或票数，不影响后续数据。只有正票进入实际现有后续费用/关系计算。

## 8. 单轮随机顺序选举：接入现有代码（阶段3.5）

### 8.1 现有 CalculateElection 接入改造（必须做）

保留前半段 `eligible`, `voters`, `player`, `economicValue`, `evaluations`, `claimants`, `claimantSet` 现有行为。不要重新随机申请，不改变候选资格、不加最大候选人数。完成所有阶段2计算后才开始阶段3。

建议伪代码：

```csharp
var eligible = GetEligibleClans(decision).Distinct().ToArray();
var voters = GetEligibleVoters(decision).Distinct().ToArray();
var player = Clan.PlayerClan;
float economicValue = _claimValue.CalculateSettlementEconomicValue(decision.Settlement);
// 原阶段1/2实现保持不变
var evaluations = ...; // existing
var claimants = ...;   // existing
var claimantSet = new HashSet<Clan>(claimants);

var votes = new List<ClanVote>();
var prior = new CandidateVoteState(claimants); // 本场局部，初始所有计数0
foreach (var clan in claimants.Where(c => c != player)) {
    var self = evaluations[clan].ToSelfVote();
    votes.Add(self); // 即使 weight=0 仍保留自身票/申请身份
    prior.RecordSelf(self); // 不增 external
}
// 不能以 election.NonClaimantClans 为投票集合，它不包括 ClanToExclude 的合法投票者
var remaining = voters.Where(c => c != player && !claimantSet.Contains(c))
    .OrderBy(c => c.StringId, StringComparer.Ordinal).ToArray();
ShuffleOnce(remaining, n => MBRandom.RandomInt(n));
var power = BuildPowerSnapshot(voters, decision.Settlement, economicValue);
var coopEvaluations = new List<SettlementCooperationVoteEvaluation>();
foreach (var voter in remaining) {
    // 当前 prior 只含所有自票 + 之前投票者的合作票
    var ev = _cooperationVoteModel.Evaluate(decision, voter, claimants, power, prior);
    votes.Add(ev.Vote);
    coopEvaluations.Add(ev);  // 保留 1-based 顺序及当时 prior 的副本
    if (ev.Vote.Target != null && ev.Vote.VoteWeight > 0)
        prior.RecordExternal(ev.Vote); // 立刻更新，不延迟到循环结束
}
return new SettlementElectionResult(decision, eligible, voters, claimants,
    votes.ToArray(), existingRequiresPlayerVote, existingOrderedEvaluations,
    /* immutable phase3 evaluations / snapshot diagnostic fields */);
```

如无候选人，可以省去昂贵的实力统计和关系调用，但仍给每个非申请 AI 生成原有契约的弃权记录，建议也保留随机顺序记录（不强制额外消费随机数用于0/1人）；不提前结束为无票结果而跳过合法 voter 记录。若没有任何非申请AI，可跳过威胁计算；自票完整保留。若仅一候选可快速确定所有合作收益0，但若日志要求评估则计算完整威胁一次，不能制造正收益。

所有 AI 合法 voter 恰好一条 `ClanVote`；未申请AI每人恰好一条合作决策记录（包括弃权）；候选人的 zero self vote 必须保留；玩家完全不进入该循环。所有合法候选包括玩家主动申请时的玩家，玩家不被过滤出候选集合。当前 ruling AI clan 如合法，按申请者/非申请者一样处理，不赋予额外普通票。

### 8.2 随机洗牌

Fisher-Yates 伪代码（注入 `Func<int,int>` 便于测试）：

```csharp
for (int i = items.Length - 1; i > 0; --i) {
    int j = nextExclusive(i + 1); // 0..i
    if (j < 0 || j > i) throw new InvalidOperationException("Invalid shuffle index");
    var tmp = items[i]; items[i] = items[j]; items[j] = tmp;
}
```

正式 nextExclusive 用本体 `MBRandom.RandomInt(i+1)`（已见原生下标用法；本地编译核对 namespace `TaleWorlds.Library`/现有 import）。不以系统时间种子、`new Random()`、GUID排序、Clan等级/实力排序取代；不使用 `OrderBy(_ => MBRandom.RandomFloat)`。n<=1时不消费随机数，n>1恰 n-1 次。随机的是 `remaining` 复制数组，不修改本体 clan 列表，不改变候选排列或玩家 UI 排列。测试固定注入序列可验证可重现的洗牌，不要求实际两次选举必然不同（随机可能重合）。

### 8.3 动态投票状态不重复计数

可选择以已生成 `votes` 每次查询派生（王国规模小，最直接），或维护 `Dictionary<Clan,CandidateVoteState>` 局部索引以 O(1) 更新。两者必须共享同一组票来源；若做索引，在测试里重算验证与 `votes` 一致。推荐每候选存 `SelfWeight`, `ExternalWeight`, `ExternalSupporters`（前序正票引用），仅 RecordExternal 时改变。每次评价传值或只读副本，不将可变 state 引用存入诊断，否则最后所有记录都会错误显示最终票数。

关键不变量：

- 初始已有自身票（包含零票），externalCount/Weight=0。
- 第 k 个非申请AI只能看到前 k-1 个非申请AI的正支持；不能看到自己、后序AI、未来玩家票。
- 对同一观察者的全部候选评分都基于其决策前同一份暂态状态；计算某个候选不更新任何票。
- 决策最终落定才更新一个目标的 externalWeight 和 count；弃权不更新。
- 不因候选人票多就增加其客观 P 或降低政治威胁；仅修改竞争力 M。
- 先前票不得修改/撤回，即使后续结果使其选择看起来不优。
- 不遍历多轮，不估计胜率，不读取其他正在准备的选举票，跨场独立。
- 原 `TotalVotes` 与 `GetVoteCount` 从最终 VoteWeight 求和，不能把局部计数当额外票加入，任何票只计一次。

### 8.4 玩家、快照、生命周期

`PrepareElection` 仍是唯一实际构建入口。正式 UI 打开或自动裁决创建 `_elections`；现有缓存 guard 负责重复访问。同场打开/关闭/重新进入 UI、刷新投票候选、预览君主裁决、日志、`WithPlayerVote` 都不得触发重新洗牌或合作重算。是否需要玩家普通投票仍使用原 `interactive && player != RulingClan && claimants.Length != 0 && voters.Contains(player)`。

玩家未申请可投任何合法申请者或弃权；玩家申请按原逻辑选自己或弃权；玩家君主亲自裁决。玩家不纳入AI随机投票者数组，不使用 `EvaluateVote` 替代玩家决定；已确认玩家票由 `WithPlayerVote` 追加，之前的 AI 不会观察到未来玩家票。其外部支持记录仍可影响现有总票和最终裁决。

扩展 `SettlementElectionResult`：可增加 `CooperationEvaluations`、`PoliticalPowerSnapshot`（诊断仅需 rows）、`CooperationOrder`（可由评估数组顺序派生）。构造时真正复制 collection；`WithPlayerVote` 保留原有阶段3数据不重算；所有旧构造调用通过 rg 核对。若 `ClanVote` 已足够表达承诺票，避免改签名或额外加 fields。诊断评价的 `BeforeExternalWeight/Count` 等必须是值快照，而不是最终 state 引用。

当前 `CheckSnapshot` 仅比较 eligibility 集合；准备后财富/关系/封地动态变化不触发重算，本任务保持。资格确实变化、原有缓存清理或读档重建可能产生新顺序，这是现有运行时快照生命周期，不是同一次有效快照内的重投；不引入 save seed、持久化票、回滚、补偿、重新投票机制。若游戏读档重建前的旧结果与新结果不同，报告现有行为，不声称跨存档永久固定；用户未要求改变存档兼容。

### 8.5 第四、五阶段严格隔离

`SettlementResolutionModel.Calculate` 仍根据现有所有合法候选、正票与君主 merit 评分决定；`HighestVoteClans` 不变，最高票不等同实际封地归属。统治氏族能否授予未申请者、无候选兜底、推翻费用、关系奖励等均是现有阶段4/5逻辑，本次不调整。现阶段王权裁决仍可能含原生平均主义，是已知后续任务，不得偷偷修改。

所有 `ChangeClanInfluenceAction.Apply`、`ChangeRelationAction`、`ChangeOwnerOfSettlementAction` 保持原有所有者；阶段3模型中禁止任何写入、收费、影响力预留、修改 relation、owner、native decision、原始 clan 集合。承诺费用只是报价，现有结算可能重新计算成功/失败的实际费用，不承诺投票价格等于最终扣费，不改结算。不得给新模型挂 Harmony Patch 或全局替换本体 DetermineSupport/DetermineSupportOption。

## 9. 日志与中文本地化

仅在 `SettlementAllocationDiagnostics.ElectionPrepared(result)` 的 `IsPlayerKingdom` 过滤后从只读结果打印。保持现有 Info 准备/汇总、已有阶段2日志；新增 FileDebug，默认不在屏幕滚动。禁止在模型内直接 ModLogger 调用；若异常，沿用 `ElectionFailed` 与现有过滤。非玩家王国照样计算，零相关详细日志；玩家无王国不打印。不要因为多个模型读取同一个候选人就每 tick 重复打印。

建议具体模板（英文 C# TextObject，CNs XML 对等翻译；原因稳定英文技术码；不要在 C# 硬编码中文）。按本次结果输出：

1. **实力快照**：每个有效 clan 每场一次 Debug，显示王国、目标、氏族名、当前 E/I/H、当前 P/Q 与等级、总量/平均可单行汇总。目标封地 V、N、投影平均值一条汇总即可。
2. **投票顺序**：一条 Debug 显示未申请AI随机顺序的本地化名称；若列表过长，以合理分段或每条投票记录顺序号重建，不重复全量串。不要把 ID 当主要名称。
3. **合作决策**：每个未申请AI一条 Debug，必须记录决策时的最佳候选（或不适用）、其政治威胁、最大威胁及其来源（平分可列一个稳定候选）、关系及修正、政治倾向及修正、投影 Q_A/Q_B、B、selfWeight、priorExternalSupportersCount、priorExternalWeight、M_competition、S、I、G/C、M_personality、L、所选名义档位、实际报价、是否支持和原因码、异常报价标志。弃权若已有最佳候选仍记录该最佳候选而非只记录 null；无候选/全零时用 N/A 而非虚构候选。可合并到既有 Vote 日志或避免重复同样字段，保持可诊断。
4. **候选详细评分**：必要时 FileDebug 每个观察者一个紧凑候选列表，含候选名称、T/B/self/external/M/S，帮助说明为何未选其他候选；不默认 O(N*C) 各自额外多行刷屏。可将列表限制为合理长度但必须完整保留获选者、最高威胁者及候选总数，报告省略数量。不通过重新运行模型构造日志。模型本身可保留完整评价数组，用于验证；日志是否开启不影响随机数消费和结果。
5. 既有 `MP_ElectionCooperation` 的 `{VALUE}` 改为清楚的“政治合作收益 {VALUE}”；原自票/弃权/票数日志继续有效。不要恢复 `MP_ElectionBudget` 或出现“申请预算”。

推荐新增 localization ID（可按实际命名适配，必须检查重复 ID 与占位符 parity）：`MP_ClanPoliticalPower`、`MP_CooperationOrder`、`MP_CooperationEvaluation`、`MP_CooperationCandidateScores`、`MP_CooperationNotApplicable`、`MP_PoliticalPowerVeryWeak` 等。等级及政治倾向可用现有本地化名称或明确 TextObject。技术原因码以结构化字段保留，英文模板不能混入中文。分类 `[Settlement Allocation]` CN 为 `[封地分配]`。示例中文仅供期望检查：

```text
[封地分配] 瓦兰迪亚 / 肖农：合作顺序=2/6，决策者=某氏族，最佳候选=某氏族，预期自身实力=0.92，候选实力=1.15，基础威胁=4.12，氏族关系=60，关系系数=0.9，政治倾向系数=1，政治威胁=3.708，最高威胁=85，制衡收益=81.292，自身票=0，已有外部支持氏族=1，外部票=1，竞争力=0.742857，合作收益=60.388，影响力=600，性格系数=1，投入上限=60.388，档位=2，报价=60，原因=SupportCommitted。
```

上例为说明字段而非精确 fixture（以第10节期望值为测试依据），不要把已格式化的小数用于实际计算。可按需保留3~4位小数以辨识边界。避免输出重复原因、内部原始 ID 或硬编码中文。

## 10. 独立验证用例和数值基准

以下是设计期望值，必须在施工时实际执行测试验证。近似比较可采用 1e-6（double）或 1e-3（原生 float 输入）；档位决策依赖未舍入值，测试边界使用精确输入。不要仅复述表格就宣布 PASS。

### 10.1 综合实力与目标投影

固定样例：王国内6个合法氏族，其中 A 是统治氏族（身份不影响客观实力）。目标经济价值 V=1000，目标原临时持有者如 B，其当前 E 已排除目标。

| 氏族 | E | I | H |
|---|---:|---:|---:|
| A | 4000 | 2000 | 6 |
| B | 5000 | 3000 | 8 |
| C | 2000 | 1000 | 4 |
| D | 1000 | 500 | 3 |
| E | 500 | 300 | 2 |
| F | 0 | 200 | 1 |
| 合计 | 12500 | 7000 | 24 |

| 氏族 | 当前 P | 当前 Q | 假设B获得目标 P | 同一假设 Q |
|---|---:|---:|---:|---:|
| A | 30.271429 | 1.816286 | 28.849206 | 1.730952 |
| B | 40.190476 | 2.411429 | 42.857143 | 2.571429 |
| C | 15.552381 | 0.933143 | 14.841270 | 0.890476 |
| D | 8.192857 | 0.491571 | 7.837302 | 0.470238 |
| E | 4.519048 | 0.271143 | 4.341270 | 0.260476 |
| F | 1.273810 | 0.076429 | 1.273810 | 0.076429 |

当前与投影各自 sum(P)=100，平均=16.666667，投影经济总量13500。对观察者 A，假设 B 获得目标时的基础威胁：
`Q_A=1.730952, Q_B=2.571429, D1=0.840476, D2=1.571429, T_base=21.195238`。

补充边界：

- 两氏族 E=0,I=0,H=1/3，P=2.5/7.5，平均5，Q=0.5/1.5；不是用100/2作为平均。若目标 V>0，投影 E 分母转正，按公式重算投影均值。
- 两氏族 E=0,I=0,H=0，当前 P=0/Q=0；目标 V=0 时投影也0，T=0；实际活领袖统计通常使 H>0，此为纯函数边界测试。
- N=1 时平均为该唯一 P（非零则 Q=1），无外部合作对象；N=0 直接无投票者。
- V=0 投影与当前相等；同一目标被暂时持有时，从原持有 E 排除后只加一次；不同候选的假设互不累计。
- 所有 E/I/H 按同一比例增大时，各 P/Q 不变；改变单一 H 会改变 H 比例但总权重仍仅10%。
- E 不含文化或距离；城市/城堡/附村经济价值以阶段1输出为准。候选人数量变化不改变统计 N。
- 统计有效氏族包含玩家、合法前任所有者，排除佣兵、消亡、离国；同伴/未成年/死亡不计，成年女性、被俘、未带队计。恰好成年年龄应计入；重复 Hero/Settlement 不重复计数。

### 10.2 政治威胁纯数值

| Q_A（投影） | Q_B（投影） | D1 | D2 | T_base |
|---:|---:|---:|---:|---:|
| 1 | 0.5 | 0 | 0 | 0 |
| 1 | 1 | 0 | 0 | 0 |
| 1 | 1.5 | 0.5 | 0.5 | 10 |
| 1 | 2 | 1 | 1 | 20 |
| 1 | 3 | 2 | 2 | 40 |
| 1 | 5 | 4 | 4 | 80 |
| 3 | 2 | 0 | 1 | 6 |
| 0.25 | 0.75 | 0.5 | 0 | 7 |
| 2 | 2 | 0 | 1 | 6 |
| 0 | 10 | 10 | 9 | 194 |

最后一行证明 T 不截断100（用于纯数值函数测试）。高实力观察者仍对高于平均候选产生集中度抵触。

关系系数期望：

| R | M_relation |
|---:|---:|
| -100 | 1.4 |
| -80 | 1.3375 |
| -60 | 1.2 |
| -40 | 1.0625 |
| -21 | 1.0001859375 |
| -20 / 0 / 20 | 1 |
| 21 | 0.99990703125 |
| 40 | 0.96875 |
| 60 | 0.9 |
| 80 | 0.83125 |
| 100 | 0.8 |

上表 -21/21 可用独立公式复核（x=1/80）；验证 [-100,100] 单调非增，中立区间恒1，边界无离散跳变。检查输入超过范围正确 clamp。关系分级在 -61/-60、-21/-20、20/21、60/61 处只变标签；计算值仍连续。

T_base=40 场景：

| 候选身份 | 观察者倾向 | R=-100 | R=0 | R=100 |
|---|---|---:|---:|---:|
| 普通 | 中立/威权/寡头（单项） | 56 | 40 | 32 |
| 普通 | 平等 | 67.2 | 48 | 38.4 |
| 统治 | 中立 | 56 | 40 | 32 |
| 统治 | 威权 | 33.6 | 24 | 19.2 |
| 统治 | 寡头/平等（单项） | 67.2 | 48 | 38.4 |
| 统治 | 威权+平等 | 40.32 | 28.8 | 23.04 |
| 统治 | 威权+寡头+平等 | 48.384 | 34.56 | 27.648 |

T_base=0 所有关系/倾向都必须 T=0。改变候选领袖倾向而观察者不变，不应改变政治修正；将候选从统治身份切换为普通时，只有适用的威权/寡头系数改变；中立与平等主义不额外享有君主身份折扣。

### 10.3 制衡收益和初始候选竞争力

| 候选 | T | B=maxT-T | 自票 | 外票 | M | S |
|---|---:|---:|---:|---:|---:|---:|
| B | 85 | 0 | 3 | 0 | 1 | 0 |
| C | 60 | 25 | 3 | 0 | 1 | 25 |
| D | 35 | 50 | 2 | 0 | 0.9 | 45 |
| E | 15 | 70 | 1 | 0 | 0.8 | 56 |
| F | 5 | 80 | 0 | 0 | 0.7 | 56 |

E/F 完全平分时按 ordinal ID，不随机选；F 获得此前1票后 M≈0.742857，S≈59.428571，可超过 E。最高威胁候选 B 即使有30外部票，S仍0。

其他场景：T=[5,3,0] 最大收益5，即使 I=50000 仍低于20；T=[85,80,75] 最大收益10（若外部修正很高仍低于20）；T=[0,0,0] 全部0；单候选 T=100 仍0；空候选直接弃权。不同候选数不得改变同一投影场景的 P/Q。关系最友好但 T 最高的氏族不能仅凭好感获得正合作收益。

### 10.4 影响力投入公式基准（G=C=0、无折扣）

| I | S=10 | S=20 | S=40 | S=60 | S=100 | S=150 |
|---:|---:|---:|---:|---:|---:|---:|
| 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| 20 | 0 | 0 | 0 | 0 | 0 | 0 |
| 50 | 0 | 0 | 0 | 0 | 0 | 0 |
| 100 | 0 | 0 | 0 | 0 | 0 | 0 |
| 200 | 0 | 0 | 0 | 20 | 20 | 20 |
| 500 | 0 | 20 | 20 | 60 | 60 | 60 |
| 1000 | 0 | 20 | 20 | 60 | 100 | 100 |
| 2000 | 0 | 20 | 20 | 60 | 100 | 100 |
| 5000 | 0 | 20 | 20 | 60 | 100 | 100 |
| 50000 | 0 | 20 | 20 | 60 | 100 | 100 |

档位边界独立测试：`I=1000,S=19.999` =>0；S=20 =>20；S=59.999=>20；S=60=>60；S=99.999=>60；S=100=>100。I=100、S=150、G=C=0 => L=15 =>0；G=+2,C=-2 => L=21 =>20；G=-2,C=+2 => L=9=>0。I=500,S=100,G=C=0=>L=75=>60；G=+2,C=-2=>L=100（第三项105）=>100；G=-2,C=+2=>L=45=>20。性格改变档位不改变目标排名。

原生报价测试（fixture，不断言固定技能折扣）：

- L=60，I>=60，quote(2)=48，quote(1)=16 =>2档，实际48；不可因 quote(3)=50 低于 L 而升3。
- L<20，即使 quote(1)=16 且 I 足够，仍0档。
- 给定名义 desired=3 的报价 seam：quote(3)>I、quote(2)<=I且>0，则降2；quote(2)<=0 标异常并继续尝试1；所有正档报价<=0或不可支付则弃权。可直接测试选档 helper，以免真实公式的意愿上限通常已经远低于 I。
- I 为负按0，G/C 超出[-2,2] clamp，输入 NaN/Infinity 不生成无效票（走准备异常或明确拒绝）。
- 费用实际报价为0的正档不得生成正票，普通 AI 不能零成本支持别人。阶段2无地0自身票不受影响。

### 10.5 关键顺序验收（用户明确要求）

使用固定测试顺序 X、Y、Z；两个候选 B（T=80，self=3）和 D（T=0，self=0）；三个非申请AI对两候选的 T 相同，I=1000，G=C=0，普通报价。此 fixture 用于隔离顺序机制，不要求真实世界三个氏族完全同构。

| 当前投票者 | 决策前 D外部支持氏族数 | 决策前 D外部票 | D竞争力 | D收益 | L | 本次档位/票 | 决策后 D外部票 |
|---|---:|---:|---:|---:|---:|---:|---|---:|
| X | 0 | 0 | 0.7 | 56 | 56 | 20 / 1 | 1 |
| Y | 1 | 1 | 0.742857 | 59.428571 | 59.428571 | 20 / 1 | 2 |
| Z | 2 | 2 | 0.775 | 62 | 62 | 60 / 2 | 4 |

最终 B=3票，D=4票（D自票仍0），总票7。这个测试必须在真实生产顺序编排或等价可注入的同一代码路径中实现，而不是分别调用公式的三次孤立测试。验证第一条诊断仍保存 prior=0，第二条 prior=1，第三条 prior=2；不能全部被最后暂态4覆盖。将 Y 的 I 降为0 时，Y弃权，Z应看到 priorExternalCount=1, Weight=1（而非2），Z仍仅1票。将 X 改为全力正票则后续应看到 weight=3/count=1，不把人数当票权。将其他候选获支持时 D计数不变。

顺序不同允许最终支持对象或投入不同；同样测试输入与同一固定洗牌序列必须完全相同。随机顺序在真实每场准备重新抽样而非每个候选重新抽样；所有AI voter 恰好一次，申请者自身不参加洗牌，玩家不参加。测试0/1/2/多名未申请者、两个候选同分、无候选、唯一候选、4+候选、零票玩家候选、零票无地候选、合法前所有者仍投票、全部AI申请（无合作票）等。

### 10.6 回归、玩家、结算与存档

- 阶段1/2回归：原经济公式、文化/距离偏好、已地申请门槛、无地0申请、技能报价、候选不限3，保持 V2 原样；不要为方便引入随机申请。
- 普通玩家申请/不申请：保留自选，AI 看到玩家尚未投票为0自票；玩家投票之后 tally 增加一次，不产生新增AI日志或随机调用；预览 UI 不改变结果。
- 玩家君主：正常强制裁决入口、AI 已完成票但玩家未参与 AI 循环；仍可按现有规则授予合法未申请者；不自动执行君主决定。
- 其他王国：正常自动选举和结算，玩家无关；输出过滤正常。AI 候选包含统治氏族且按观察者倾向处理。
- 同一快照打开/关闭/预览/提交：记录顺序与分值一致，不重复计算。资格变化触发现有失效；取消决议清理。存档读档保持既有运行时重建，不改变任何 save IDs/SyncData/持久化。
- 结算前 compare 原生 Influence/关系/OwnerClan 均无改变；最终由现有执行器处理且不重复扣费，不对阶段3进行额外扣费；验证已有结算异常处理不被改变。
- 原生 quote 抛异常：保持既有准备失败路径；不把半成品投票列表加入 `_elections`，不静默回退旧关系算法。日志异常策略沿用现有代码，不擅自改协调器错误恢复。

## 11. 工程实施步骤（逐步构建、可独立验证）

### Step 0 — 检查真实工作区

执行第1节命令，检查当前项目构建规则、native DLL、`DefaultTraits` 属性、`MBRandom.RandomInt` 上界、年龄 API、`GetInfluenceCostOfSupport`、现有测试工具。读取实际源文件，复核所有调用方。记录未能核实的事实。禁止把不存在的类名/方法直接写入生产代码；如果 API 名与远端反编译不一致，以本地 DLL 为准且报告差异。不要改无关文件。

### Step 1 — 实力模型

实现原始输入采集、统一统计集合、当前/投影公式、分类标签、数值保护；通过第10.1节 fixture，检查目标排除且只加一次。复用阶段1经济函数并使用一次准备局部缓存。阶段1/2本身不修改。Model 不引用特定 SA 票对象，经济输入经参数传入。

### Step 2 — 政治威胁和合作收益

实现纯函数与 DTO，验证第10.2/10.3。旧关系评分入口迁移为明确的新场景接口，删除旧40/70关系阈值和仅关系最大选择。等级、关系和政治倾向使用正确数据域；不加入额外正向关系/君主减免/共同敌人项。测试 multiple traits 和无 native traits 定义时的本地编译验证。

### Step 3 — 决策与档位

实现最佳目标选择、性格及名义投入、实际报价降档、弃权原因码；提供纯数值与 quote seam。复用 Weight mapping；不得使用 `ChangeClanInfluenceAction` 或 native mutate。验证第10.4节。

### Step 4 — 单轮随机编排与快照

修改现有 `CalculateElection`，严格先全部自票，再随机排列非申请AI，逐个读写局部 prior。保存完整只读阶段3评价与投票顺序；`WithPlayerVote` 复制；验证10.5/10.6。不得修改 Coordinator 的正常缓存时机；若必须适配构造签名，仅最小修改，不改变生命周期。禁止两轮、多轮、后验改票。

### Step 5 — 诊断与清理

新增 English TextObject/Chinese XML，检查 placeholder、重复 key、未使用旧关系阈值/日志。保留现有阶段2申请评估及第五阶段日志。PlayerKingdom filter，按正式快照一次打印。对已有支持计数/力度可通过日志重新构建；避免每轮大量冗余候选明细。新/实质修改文件头部注释及公共/内部业务 API XML 注释依根 AGENTS。所有关键系数使用集中具名常量（不加 MCM 或 XML 参数）；注释说明语义/不变量，不给简单属性堆砌注释。

### Step 6 — 构建、测试与审查

在本地 repo 根（实际路径按工作区调整）：

```powershell
git diff --check
git status --short
git diff --stat
rg -n 'CalculateCooperationScore|DetermineSupport\(|MatchTier\(|CooperationScore|new SettlementElectionResult|new ClanVote' ModifiedPolitics/ModifiedPolitics
rg -n 'MP_ElectionCooperation|MP_Cooperation|MP_ClanPoliticalPower' ModifiedPolitics/ModifiedPolitics
# 执行目标项目编译；先检查本地 DLL 和已恢复包
 dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj --no-restore -c Debug
```

如未 restore，根据仓库已有流程恢复依赖；不要为了当前机器改变 csproj、更新包或加跨模块依赖。若存在测试工程按实际方式运行；若无，至少建立可重复运行的纯计算/编排测试 fixture（优先复用仓库测试规范，可在同域测试项目、独立脚本或现有测试 seam 验证），保留真实运行命令和输出。数值复算脚本只能证明数学，不能替代 C# 生产路径测试；测试要覆盖实际函数/顺序注入及实际编译。不要增加运行时测试开关或日志刷屏。

用 XML parser 解析 CNs XML，检查新增 ID 唯一、英语模板和汉化 placeholder 一致，旧 `MP_ElectionCooperation` 显示语义更新，确认无无关翻译删除。`git diff` 必须确认第一、二阶段核心计算及第四、五阶段文件没有被改写。部署仅在用户明确授权时使用现有 `tools\Deploy-Mods.ps1`，本任务不授权部署、提交或推送。

## 12. 验收门禁与最终报告

| ID | 必须满足的验收标准 |
|---|---|
| SCOPE-01 | 仅第三阶段及接入/诊断变更，阶段1/2核心公式及资格不变，阶段4/5不变 |
| POWER-01 | E/I/H 60/30/10，复用客观价值，正确排除目标、去重，成员统计正确 |
| POWER-02 | 有效集合完整、分母0保护、当前/投影 Q 同一场景；等级不参与离散算法 |
| THREAT-01 | 70/30差距/集中，20缩放；强者仍可抵触另一个强者；T非负有限 |
| THREAT-02 | SmoothStep [-20,20]中立，关系最高缓解20%/放大40%；无独立关系奖励 |
| THREAT-03 | 观察者政治倾向，威权君主0.6、寡头君主1.2、平等1.2；无独立君主减免 |
| BENEFIT-01 | `maxThreat - T`，候选全集；无/唯一/全同威胁弃权，无虚拟票 |
| BENEFIT-02 | `0.7+0.1*self+0.3*external/(external+6)`；人数不重复加分；原始票权而非影响力 |
| VOTE-01 | S最大正候选，平分 ordinal，性格只影响资源项，公式无最低20保底 |
| VOTE-02 | 名义档位0/20/60/100，native quote 正值且可支付、降档、异常明确 |
| ORDER-01 | 所有自票先完成；未申请AI Fisher-Yates 随机排列、每人一次、即刻更新外票 |
| ORDER-02 | 第1/2/3人观察0/1/2个前序支持者的顺序 fixture通过；弃权不计，诊断保存时点 |
| ORDER-03 | 无多轮、无预测、无重投，随机只用于正式准备；同一有效快照重复访问稳定 |
| PLAYER-01 | 玩家不进AI投票，候选资格/自由选择/君主流程不变，玩家晚投不触发重算 |
| SNAPSHOT-01 | 每合法 AI voter 恰一票，零自票保留，票/评价不可变，WithPlayerVote 保留 |
| WRITE-01 | 计算不扣影响力/改变关系/归属，原结算/资源所有权不变 |
| SAVE-01 | 无 save schema/SyncData 改动，无全局状态；既有重建行为不被误称跨存档固定 |
| LOG-01 | 只玩家王国，英文模板+中文汉化，记录 prior 支持数及力度、性格、收益与报价；不重算 |
| BUILD-01 | `git diff --check`、实际目标项目编译、适用自动化测试命令及证据 |
| GAME-01 | 实机观察含玩家普通/君主/其他王国、无地0申请、外部支持累计、存档与结算；日志过滤 |

最终汇报必须按 PASS / FAIL / BLOCKED，列出证据而不是根据代码看起来正确就说通过。建议格式：

```text
HEAD / branch / working tree:
实际变更路径及职责：
确认未改动的边界：
关键算法、顺序及实际测试输出：
原生 API/政治倾向定义本地核查结果：
编译命令与结果：
验收门禁表：
未验证项目 / 已知局限 / 工程默认或偏离方案：
```

重点风险与局限必须披露：随机单轮可能产生路径依赖和从众聚集，这是用户选择的机制，不是需要自动消除的缺陷；强弱制衡模型可能趋向扶持较弱候选，但没有强制均分机制；单一候选不产生制衡合作动机；当前阶段4裁决仍含旧 merit；未独立实现共同利益/共同敌人/派系；`DefaultTraits` 具体底层等级在本地核实；未运行游戏/部署则 GAME-01 BLOCKED。任何本地发现的无关缺陷单独列出，不顺手改第五阶段或引入资源回滚/补偿/冻结。未要求 commit/push，保留用户手动控制。

## 13. 快速源码导航（远端核对基线）

- [本次基线提交](https://github.com/GuihuaZhou/bannerlord/commit/64a4b51de4e7bd1aa99501ad477eb8a00ef17366)
- [现有 SettlementAllocationModel](https://github.com/GuihuaZhou/bannerlord/blob/64a4b51de4e7bd1aa99501ad477eb8a00ef17366/ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Models/SettlementAllocationModel.cs)
- [现有 ClanCooperationModel](https://github.com/GuihuaZhou/bannerlord/blob/64a4b51de4e7bd1aa99501ad477eb8a00ef17366/ModifiedPolitics/ModifiedPolitics/ClanCooperation/Models/ClanCooperationModel.cs)
- [SettlementClaimValueModel](https://github.com/GuihuaZhou/bannerlord/blob/64a4b51de4e7bd1aa99501ad477eb8a00ef17366/ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Models/SettlementClaimValueModel.cs)
- [SettlementClaimApplicationModel](https://github.com/GuihuaZhou/bannerlord/blob/64a4b51de4e7bd1aa99501ad477eb8a00ef17366/ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Models/SettlementClaimApplicationModel.cs)
- [SettlementElectionResult](https://github.com/GuihuaZhou/bannerlord/blob/64a4b51de4e7bd1aa99501ad477eb8a00ef17366/ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Domain/SettlementElectionResult.cs)
- [SettlementAllocationCoordinator](https://github.com/GuihuaZhou/bannerlord/blob/64a4b51de4e7bd1aa99501ad477eb8a00ef17366/ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Coordinators/SettlementAllocationCoordinator.cs)
- [原生 Clan](https://github.com/GuihuaZhou/bannerlord/blob/64a4b51de4e7bd1aa99501ad477eb8a00ef17366/code/Clan.cs)
- [原生 FactionManager](https://github.com/GuihuaZhou/bannerlord/blob/64a4b51de4e7bd1aa99501ad477eb8a00ef17366/code/FactionManager.cs)
- [原生 DefaultClanPoliticsModel](https://github.com/GuihuaZhou/bannerlord/blob/64a4b51de4e7bd1aa99501ad477eb8a00ef17366/code/DefaultClanPoliticsModel.cs)
- [原生 HeroHelper](https://github.com/GuihuaZhou/bannerlord/blob/64a4b51de4e7bd1aa99501ad477eb8a00ef17366/code/HeroHelper.cs)
- [原生 SettlementClaimantDecision](https://github.com/GuihuaZhou/bannerlord/blob/64a4b51de4e7bd1aa99501ad477eb8a00ef17366/code/SettlementClaimantDecision.cs)
- [原生 KingdomDecision](https://github.com/GuihuaZhou/bannerlord/blob/64a4b51de4e7bd1aa99501ad477eb8a00ef17366/code/KingdomDecision.cs)

**施工完成条件：** 用户确认的第三阶段逻辑进入唯一活跃选举路径，随机顺序下的每次已知支持增量可复现，保留阶段1/2及后续裁决/结算边界，具备实际编译及测试证据；未实测部分如实报告，不做超范围修改。
