# ModifiedPolitics 封地分配：关系再平衡与全王国日志施工方案

- 基准仓库：`GuihuaZhou/bannerlord`，`main`，`e7302418d7a111fdc93fd45b541a8f2191fe40e2`（`fix(ModifiedDiplomacy): protect and realign exiled clans`）。
- 范围：ModifiedPolitics 自定义 SettlementAllocation 第五阶段及其诊断；不修改第一至第四阶段公式。
- 目标：降低普通封地竞争关系损耗，使君主承担正常裁决的政治代价，开放全王国封地事件文件日志，并补齐实际结算证据。
- 本文为施工规范，不代表已实现、编译或游戏验收。

## 1. 开工检查与边界

在 `D:\workspace\bannerlord` 执行 `git status --short`、`git branch --show-current`、`git rev-parse HEAD`。读取根目录及目标目录适用的 AGENTS.md（基准提交中 ModifiedPolitics 根及项目目录没有独立 AGENTS.md，仍须检查当前工作树和更深层目录）。如果 HEAD 已变化，以当前源码为准重新核对下列调用点；不可覆盖无关修改。

用户明确授权本次封地分配日志突破根 AGENTS.md 第7节的玩家王国限制；例外只适用于本模块 SettlementAllocation，不推广到其他 AI 诊断。保留屏幕通知的玩家王国范围，其他王国完整输出到文件。建议在适用的模块级说明中记录此窄范围例外；不重写全仓库日志规则。

不得变更：

- 封地估值、申请门槛（含领地数量系数）、申请预算、无地无条件申请、报价降档、合作收益及投票顺序；
- 君主政治利益、推翻费用、主观成本、支付限制、最高票并列规则、候选资格、无人申请/无有效票规则；特别是此前讨论的君主影响力主观估值仍未确定，本次不实施；
- 影响力支付算法（获胜全额、落选半额、GoodNatured 落选豁免、单一合资格投票氏族费用为零、推翻费合并），不得取消本体技能折扣；
- Native 通用王国决议关系补丁、战争倾向、ModifiedDiplomacy、ModifiedArmy、其他模块的日志过滤；
- UI/玩家参与规则、原生事件顺序、存档类型/字段/SyncData、原生行动及资源所有权。

不新增持久账本，不新增配置选项，不自动提交、推送、部署。施工后报告实际 build/test 结果和未覆盖的游戏场景。

## 2. 当前源码定位

以下路径以 `ModifiedPolitics/ModifiedPolitics/` 为根：

| 文件 | 当前责任及需修改点 |
|---|---|
| `SettlementAllocation/Models/SettlementRelationModel.cs` | `VoteDelta` 当前 +2B/-3B；`ClampDelta` 当前 [-15,10]；`Calculate` 聚合普通投票、君主裁决和受封感激，本次核心修改。 |
| `SettlementAllocation/Models/SettlementResolutionModel.cs` | `Evaluate` 验证投票并过滤零权重；`Calculate` 构造 `Costs` 与关系计划；`GetOrdinaryCost` 调用原生 `GetInfluenceCost`，落选半额/豁免。保持费用行为，只携带计算证据。 |
| `SettlementAllocation/Domain/SettlementResolutionResult.cs` | 当前 `Costs` 为按 Clan 的金额字典，`Relations` 为只读计划列表；允许附带运行时费用明细，但不能新增第二个可独立写资源的账本。 |
| `SettlementAllocation/Domain/SettlementRelationChange.cs` | Ordinary/Royal/Grant/RawDelta/Delta，继续沿用。 |
| `SettlementAllocation/Services/SettlementResolutionService.cs` | 唯一执行者：Transfer→Influence→Relations→RemoveDecision→KingdomConclusion→CampaignConclusion；当前零费直接跳过、关系边界零变化直接跳过；实际关系日志使用目标值而不是写后回读。 |
| `SettlementAllocation/Diagnostics/SettlementAllocationDiagnostics.cs` | `ElectionPrepared`、`ResolutionPlanned`、`RelationApplied`、`ResolutionCompleted`、`ResolutionRejected`、`ResolutionFailed`、`PlayerElectionAction`、`Write` 使用玩家王国限制。`ResolutionCompleted` 目前调用 Notice（同时写文件和屏幕）；无申请已跳过逐项合作及投票日志。 |
| `SettlementAllocation/Coordinators/SettlementAllocationCoordinator.cs` | 已有快照缓存、`_resolutionAttempts`、`_resolving`、`CheckSnapshot`、`PrepareElection`、`TryResolveElection` 等；保留防重复和失效检查。 |
| `Utils/ModLogger.cs` | 现有 FileDebug/FileInfo/FileWarn/FileError，Notice 同时写文件与显示；无 FileNotice；文件门槛与屏幕门槛独立。 |
| `ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml` | 保持原有 ID，新增或修改本次日志模板，检查参数一致性。 |

已有 `ModifiedPolitics/tests/Test-SettlementRelations.ps1`（PS7、反射运行 Debug DLL）断言旧关系数值；须更新。`Test-SettlementRuling.ps1`、`Test-SettlementCooperation.ps1` 等现有脚本需回归；开工时枚举实际测试路径及适用参数。检查 `SettlementResolutionResult` 构造函数和 `Costs` 所有调用者，不破坏 UI 预览、Coordinator 预检等消费者。

## 3. 关系结算业务规范（已确认）

### 3.1 普通投票关系

令 `B = SettlementOverrideCostModel.Investment(weight) / 20`。weight 0/1/2/3 对应 B=0/1/3/5。

| 名义投入 | 权重 | 支持目标 | 其他候选人 |
|---:|---:|---:|---:|
| 0 | 0 | 0 | 0 |
| 20 | 1 | +1 | -1 |
| 60 | 2 | +3 | -3 |
| 100 | 3 | +5 | -5 |

`VoteDelta(weight, supports) => (supports ? 1 : -1) * Basis(weight)`。

继续对每个有效正权重投票者遍历全部申请候选氏族。支持对象得到正向变化，其他候选者得到负向变化，自己与自己跳过。普通关系由投票方向决定，与最终受封者无关。零票者不主动产生投票关系，但如其仍为候选人，仍可被其他投票者影响（明确保留当前行为）。不增加投给同一候选人的两个非候选支持者之间的直接奖励。名义档位不被实际报价和最终费用替代；玩家、AI 一致。

双向自投竞争示例：20/20→-2；20/60→-4；20/100→-6；60/60→-6；60/100→-8；100/100→-10。双方各有一次单向贡献，按无序领袖对合计。

### 3.2 君主与获封者、获封者支持者（不变）

- 获封者不是君主：城镇+10、城堡+5 的受封感激；君主自己获封不与自己结算。
- 获封者的其他正权重投票支持者（不包括获封者本人、君主本人）：城镇 +2B，城堡 +B。无论是否推翻议会均适用。君主自己获封时，其他支持者仍获此奖励。
- 获封者本人只得到受封感激，不再额外叠加同一票的君主支持者奖励；普通投票关系独立计算。

### 3.3 君主与落选者（正常裁决新增）

| 条件 | 正常裁决（非 override） | 实际推翻议会（override） |
|---|---:|---:|
| 落选候选人投给自己，20/60/100 | -1/-2/-3 | -1/-3/-5 |
| 投给落选候选人的其他正权重投票者 | 0 | -1/-3/-5 |
| 零票、弃权 | 0 | 0 |

正常裁决惩罚只针对落选且确实投给自己的候选人，按实际正权重档位 1/2/3，不能仅因申请而惩罚。候选人投给别人时按其实际投票目标处理：支持最终获封者则按支持者奖励；支持其他落选者，正常裁决为0、推翻按现有规则 -B。若投票者自身已获封，维持原有受封者只计感激的例外，不新增裁决惩罚。君主自己与自己始终跳过。以上边界是基于现有规则的最小变更解释，不额外扩展关系对象。

必须使用 `selected.IsOverride` 语义而非 `OverrideCost>0`。并列最高票任取均非推翻；零报价的实际推翻仍执行推翻规则；无人申请兜底和无有效票不应凭空生成负向裁决关系。

建议在现有 `Calculate` 的 foreach vote 内（已排除权重0，普通关系完成、`vote.Voter == recipient` 跳过后）调整裁决分支：

```csharp
int basis = Basis(vote.VoteWeight);
int royal = vote.Target == recipient
    ? (town ? 2 : 1) * basis
    : overriding
        ? -basis
        : vote.Voter == vote.Target && claimants.Contains(vote.Voter)
            ? -vote.VoteWeight
            : 0;
Add(ruler, vote.Voter, 0, royal, 0);
```

这是与现有局部变量匹配的示意，实施时可抽取纯函数以便测试；不要另开第二轮惩罚。正常与推翻负面规则互斥，不叠加。

### 3.4 单对关系聚合与上下限

- 继续以唯一无序领袖对象对为 key，稳定 StringId 排序，保留重复 ID 防护、领袖身份预检、自身跳过。
- 分别累计 Ordinary/Royal/Grant（long），`RawDelta = Ordinary + Royal + Grant`。
- `ClampDelta(long delta) => (int)Math.Max(-10, Math.Min(10, delta))`；所有来源累加后仅限幅一次，而不是先限每个来源。
- `ClampTarget` 保留基线合法性检查，实际目标 `Clamp(before + planned, -100,100)`。
- 不使用 `ApplyRelationChangeBetweenHeroes`，继续调用 `ChangeRelationAction.SetRelationBetweenHeroes(first, second, target, true)`，保持原生事件、不施加魅力/性格/文化/技能修正。
- 净计划为0的 pair 继续从计划中过滤，不新增零净计划的海量日志；计划非0但触及实际关系边界导致实际变化0的 pair 则必须有一条实际结算日志，不调用原生 setter。

## 4. 影响力结算日志：计划与实际分离

### 4.1 术语与现有行为

- 名义投入：weight 对应 20/60/100，决定票权、君主推翻费用基数、投票关系。
- 实际报价（投票承诺）：`ClanVote.Influence`，创建/确认投票时实际可支付报价，可能有原生技能折扣。
- 结算基础费用：现有 `GetOrdinaryCost` 内 `Math.Max(0, decision.GetInfluenceCost(outcome, voter, Weight(weight)))`；该值是结算时原生计算值，不能假设与承诺报价总是相等。单合资格投票者直接免费，不额外调用原生报价函数。
- 普通最终费用：赢者全额，输者半额向下取整，GoodNatured 落选免费；君主普通票同样遵循现有行为。
- 推翻费用：`selected.OverrideCost`，仅君主承担，与普通费用合并为一次支付。
- 实际扣除：执行前原生 `Clan.Influence` 减去行动完成后实际余额。不能把计划费用直接冒充实际扣除；原生回调可能影响余额，应如实记录差异，不重新扣费或补偿。

### 4.2 费用原因证据：在原计算分支捕获

检查当前 `SettlementResolutionModel.Calculate/Evaluate/GetOrdinaryCost` 的调用链，特别是君主普通费用来自 `selected.OrdinaryCost`，而非普通投票循环重新计算。建议引入最小运行时不可变费用明细对象（例如 `SettlementInfluenceCharge`），字段：

`Clan, Target, VoteWeight, NominalInvestment, CommittedQuote, SettlementBaseCost? , OrdinaryCost, OverrideCost, TotalCost, OrdinaryReason, HasVote`。

理由枚举或稳定英文 reason code：`WinnerFull`、`LoserHalf`、`LoserGoodNaturedExempt`、`SingleEligibleVoter`、`NoOrdinaryVote`。费用为0但原因为 winner/loser native quote zero 仍保留真实分支（可补充 base cost=0）；不能一律标成技能豁免。

优先采用单一计划数据源：普通费用函数返回金额及理由、结算基价，既有 `Costs` 从这份明细投影；或者保留 `Costs` 为执行唯一金额来源，明细只携带原因/投票信息并在构造时校验金额一致。禁止两个互相独立的费用计算或扣费路径。

君主候选评估中已计算普通费用，保留其金额、原因及基价证据到所选 evaluation（必要时给 `SettlementRulingEvaluation` 增加非持久字段，检查全部构造调用）。不要为日志再次执行原生报价/技能判断，更不能重复计算改变选举结果。预览仍为无副作用，不打印结算日志。

`Costs` 保留原语义、顺序、非负金额、checked 合并以及 Coordinator 支付验证；君主未投普通票但有推翻费时，新增一条只含推翻费的计划（HasVote=false，名义档位及承诺报价0，普通理由 NoOrdinaryVote）。君主零费、无普通票且无推翻费时不新增无意义付款条目；零权重候选人/弃权者也不新增支付记录。零费但有效投票者必须记录其免费原因。

### 4.3 服务执行阶段

`ResolutionPlanned` 内旧 `MP_ResolutionCost` 文本“支付”应改为“计划支付”，可在同一条 Debug 中加入名义投入、承诺报价、普通/推翻金额、原因及计划总额。计划不是实际完成。

在 `SettlementResolutionService.Execute` 的 `Influence` 阶段，为每个 `plan.Costs` entry：

1. 对正费用保留原先付款人王国/存活等校验。零费只读日志，不新增会阻止流程的业务校验。
2. 紧邻原生调用前读取 `before = clan.Influence`，正费用仍且仅调用一次 `ChangeClanInfluenceAction.Apply(clan, -cost.Value)`；零费用不调用。
3. 正常返回后读取 `after = clan.Influence`；输出 `actual = before - after`（正数代表净扣除）。记录实际前后值、计划普通/推翻/合计、名义投入、承诺报价、结算基价、理由。零费 after=before，actual=0，标记 NoCharge。
4. 若净余额差和计划不一致，日志明确标记 `BalanceDeltaMismatch`，记录事实而不是声称原生行为错误；浮点比较用合理容差（建议绝对误差与 float 精度相关，至少0.01；显示足够小数）。不可补扣、回滚、重试、强制限制余额不低于0。原有回调导致余额不足的行为不变。
5. 原生调用抛异常不打印成功记录，保留外层 `ResolutionFailed` 和最后执行阶段；如补充单条失败诊断，必须注明该付款人的身份、计划金额及实际状态不确定，不得掩盖原异常或重复原生行动。

推荐每个支付计划一条计划记录、一条实际记录，而非分别为普通费和推翻费调用 native。费用汇总可在成功结算时附带计划总额/实际余额净差/零费人数，但非必需，不新增周报或持续扫描。

示意（本地化模板中提供字段占位符，不硬编码中文）：

```text
[封地分配] 瓦兰迪亚 / 哈卡许斯堡：芬·登吉尔，支持=芬·登吉尔，票数=3，名义投入=100，承诺报价=70，结算基价=70，普通费用=70，推翻费用=0，计划扣费=70，原因=WinnerFull，扣费前=73.4001，实际扣除=70，扣费后=3.4001，结果=Applied。
```

## 5. 关系实际结算日志补齐

当前 service 的 `if (after == before) continue` 造成计划非零但已达边界时缺少日志；`RelationApplied` 参数 after 目前为目标值，并非实际回读。

在每个关系计划执行时：

- 保留 `ReadRelationship` 预检及执行前合法性检查，不绕开领袖身份验证；计算 `target = ClampTarget(before, change.Delta)`。
- `target == before`：不调用 setter，不发伪造 native 关系变化事件；记录 before、raw、planned、target、actualAfter=before、actualDelta=0、`AtUpperBound` / `AtLowerBound`。必须有实际日志。
- `target != before`：调用一次现有 setter；正常返回后读取同一原生关系对实际值，区分 target 与 observedAfter。建议以当前已验证的 hero pair 直接读取原生 `CharacterRelationManager.GetHeroRelation`，不因新增日志对已完成写入再引入业务 preflight 或第二次变更。
- 日志 reason 区分 `Applied`、`ClippedAtUpperBound`、`ClippedAtLowerBound`、`AtUpperBound`、`AtLowerBound`、`ObservedMismatch`；如果观察值与 target 不同，记录实际值/原因，不修复或重放。读后状态不可用时记录 unavailable，不使用目标冒充实际值，不因为诊断读取失败而重放业务。
- 每个原有非零计划 pair 恰好一条正常结果日志；若原生抛异常则仍使用现有失败阶段机制。不得把未执行的后续计划写为已结算。

示例：

```text
[封地分配] 瓦兰迪亚 / 涅维扬斯克堡：埃卡朗与费恩哈尔，原关系=98，原始累计=5，计划变化=5，目标关系=100，实际关系=100，实际变化=2，原因=ClippedAtUpperBound。
[封地分配] 瓦兰迪亚 / 涅维扬斯克堡：埃卡朗与阿尔蒙德，原关系=100，原始累计=5，计划变化=5，目标关系=100，实际关系=100，实际变化=0，原因=AtUpperBound。
```

日志构造集中在 `SettlementAllocationDiagnostics`，不要在 service 中拼接大量文本。新增日志不得将异常诊断变成新的业务阻断；原生写操作及其原本错误处理仍保持。不要吞掉原生行动异常。

## 6. 全王国封地分配日志

### 6.1 范围及日志目的地

删除 `SettlementAllocationDiagnostics` 对文件日志的玩家王国限制（包括 `Write`、`ElectionPrepared`、`ResolutionPlanned`、`RelationApplied`、`ResolutionRejected`、`ResolutionFailed`、`PlayerElectionAction`；新增方法不得再引入该限制）。仍保留对象合法性所需的空值防护，不因此接受非法决议。

- 任意王国的封地选举，包括完全 AI 参与、玩家未入国，均在 ModifiedPolitics.log 输出同等详细内容。
- 保持 MCM 的 `EnableFileLogging`、`FileMinLogLevel`、屏幕 `MinLogLevel` 原有含义；Debug 详情需文件门槛设 Debug，不强制开启文件日志、不绕过门槛。
- `ResolutionCompleted` 原先使用 `ModLogger.Notice`（写文件 + 屏幕）。保留 `IsPlayerKingdom` 仅用于屏幕路由：玩家王国继续 Notice；其他王国使用文件专用 Notice。`Utils/ModLogger.cs` 可添加 `public static void FileNotice(string message) => WriteToFile(LogLevel.Notice, message);`，仅添加此窄方法，不改共享 logger 阈值/显示逻辑；不能先 FileNotice 再 Notice 造成重复文件行。
- 不新增非玩家王国屏幕通知或原生 UI 新闻；不改 `ModifiedDiplomacy`、`ModifiedArmy`、普通选举及战争倾向日志。

### 6.2 生命周期和防刷屏

保留当前 Coordinator 实际调用点和所有 cache/reentrancy 保护。不得因为放开文件日志而添加轮询、每帧扫描、每 tick 打印或重新运行 AI 模型。

- Queue/ClaimStage/Cancel：按原有效生命周期变化打印；仅玩家操作的事件按真实发生情况打印，不制造 AI 玩家操作。核查 `PrepareElection` 的 `PlayerElectionAction` 调用：AI 到期路径若复用该方法，应保证文本表示实际自动到期而非虚构玩家操作。
- ElectionPrepared：一次成功快照打印申请、合作、选票和暂定/最终摘要。已存在快照的重复打开/刷新不重复完整评估；合法失效后新快照允许重新输出并标明失效原因。保持现有无人申请 summary，跳过逐项合作/弃权明细；不改计算以追求少日志。
- ResolutionPlanned：每个实际裁决尝试一次；UI hover/Preview 不打印。失败允许按原有合法重试策略打印新尝试，不能错误宣称全生命周期只允许一条日志，更不能为日志加入永久去重导致真实失败丢失。
- Influence/Relation：只在真实执行点打印实际结果；保留 `_resolutionAttempts`、`_resolving` 及 beginWrites 边界，不新建持久 ID 或独立资源状态。
- `ResolutionCompleted` 只在现有完整成功路径发出；失败/取消分别记录原 reason/stage。按当前实际日志生命周期检查重复拒绝是否来自每 tick，若有，只做窄范围诊断节流，不改变重试业务；优先沿用现有去重，未经确认不引入新缓存。
- 王国、定居点、氏族/领袖显示名称为主，必要时附稳定 ID 为次要字段；计划与实际记录可按同一王国/定居点/时间窗口关联，不另建持久流水。
- 保留 `Debug` 逐项、`Info` 生命周期、`Notice` 完成、`Warn` 拒绝、`Error` 异常的现有等级。不降级或提升全局其它日志。

## 7. 本地化与兼容

复用现有 `MP_ResolutionCost`、`MP_ResolutionRelationApplied` ID（修改中英文模板），新增如 `MP_ResolutionInfluenceApplied`（实际影响力日志）及必要理由文本 ID。保留已使用的原有 ID，删除仅本次明确不再使用且经全局引用检查确认的本次新增/废弃模板，不清理其他模块历史文案。

所有英文基准模板用 `TextObject`，简中资源在 `ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml`；使用现有格式器并统一数值精度。技术 reason code 保持稳定英文便于 grep，可同时提供汉化说明；不能硬编码中文到 C#。所有新模板占位符与汉化一致且全部赋值。日志类别延续 `[封地分配]`、`[封地裁决]`。

新运行时明细不进入 SaveableTypeDefiner/SyncData。不要更改 Harmony 入口、事件订阅、资源文件外的构建结构。新增文件如确需，按域/职责归类，添加文件注释及重要 API XML 注释。

## 8. 可复算验收基准：哈卡许斯堡（2026-12-06 21:22）

源：用户本轮提供的游戏日志，12候选、19合资格投票者、10正权重投票者、13票。6个已有封地氏族均投20；无地氏族中芬·登吉尔投100、芬·潘拉克投60、芬·乌万及芬·吉尔投20、另外两族投0；玩家弃权、君主弃权。无外部合作票。获封芬·登吉尔（城堡），CouncilChoice，推翻费0。

| 指标 | 旧方案 | 新方案预期（同快照、不考虑实时状态变化） |
|---|---:|---:|
| 普通投票负面关系对数 | 65 | 65 |
| 普通投票负面关系累计 | -495 | -176 |
| 君主正常裁决惩罚对象 | 0 | 9（8个一档、1个二档） |
| 君主正常裁决负面累计 | 0 | -10 |
| 君主受封感激 | +5 | +5 |
| 关系净计划总变化 | -490 | -181 |
| 关系计划 pair 数 | 66 | 75 |
| 名义投入 | 320 | 320 |
| 承诺报价总计 | 266 | 266 |
| 普通费用计划总计 | 161 | 161 |

推导：8个一档 B=1、1个二档 B=3、1个三档 B=5、2个零档 B=0；每个正权重候选者影响其他11人，新普通累计=-11*(8+3+5)=-176。无零/零 pair，因此 12*11/2-1=65 负向普通 pair；正常裁决新增8*(-1)+1*(-2)=-10。新计划负面总量186，对比495下降62.4%。上述是计划模拟；实际因±100边界或回调而不同。不要改变裁决、投票或费用以满足关系测试。

芬·登吉尔自身与8个一档候选者各-6、与芬·潘拉克-8、与两个零票者各-5，普通关系累计-66（旧方案-165）。与君主+5；君主与零票落选者仍无裁决惩罚。其计划费用70，若无其他变化，73.4001→3.4001。

另外两次涅维扬斯克堡日志作为回归场景：

- 玩家不申请、20支持戴·佛尔坎：玩家与获封者普通+1，与另外3候选各-1；君主与玩家+1（城堡支持者奖励）；君主与3落选自投候选各-1；玩家支付20不变。
- 玩家申请并100自投、与戴·佛尔坎并列最高票且落选：与4个一档自投候选者各-6，和两名一档合作支持者各-1；君主与玩家-3（正常裁决），不是 -5，不构成推翻；其他落选自投一档各-1。原日志玩家费用0应继续为0（如原有技能豁免分支），并记录真实理由。获封者和支持者的君主关系不改。

## 9. 自动化测试与回归

用户目前难以手动制造君主推翻、玩家君主等场景。优先使用现有纯模型反射测试和可在本机执行的合成用例，不把特殊游戏场景作为用户必须手动完成的施工阻塞条件。运行时证据不足的项目诚实标注 BLOCKED/未验证。

### 9.1 更新 `ModifiedPolitics/tests/Test-SettlementRelations.ps1`

现有脚本使用 PS7 反射 `VoteDelta/ClampTarget/Calculate`，fixture A君主，B/C/D候选，E支持B、F支持C、G支持D、H弃权。保持 fixture 并扩展：

| 用例 | 预期 |
|---|---|
| weight=0/1/2/3 支持 | 0/1/3/5 |
| weight=0/1/2/3 反对 | 0/-1/-3/-5 |
| ClampDelta(-100,-15,-10,-9,0,9,10,15,100) | -10,-10,-10,-9,0,9,10,10,10 |
| ClampTarget(98,10) / (-96,-10) | 100 / -100 |
| ClampTarget(100,10) / (-100,-10) | 100 / -100 |
| ClampTarget(0,6) | 6 |
| ClampTarget 非法基线101/-101 | 拒绝，保留异常 |
| 城镇选C且Override，AC Grant | 10 |
| 城镇选C且Override，AF Royal | 6 |
| 城镇选C且Override，AB Royal | -5（无另加正常惩罚） |
| 城镇选C且Override，AD/AE/AG Royal | -1/-5/-1 |
| BC Ordinary / Delta | -8 / -8（旧 -24/-15） |
| BE 普通支持 Delta | +5（旧 +10） |
| 正常选B，AB Grant / AE Royal | +10 / +10 |
| 正常选B，AC / AD Royal | -2 / -1（旧 AC 不存在） |
| 正常选B，AF / AG | 无额外裁决变化 |
| 城堡选C且Override，AC Grant / AF Royal / AB Royal | +5/+3/-5 |
| 城堡正常选C，AB/AD Royal | -3/-1 |
| H 弃权且非候选 | 不生成任何 H pair |

新增：

- 全部普通竞争档位组合（含 0、20、60、100）；候选零票仅受他人单向惩罚；两个零票候选互不影响。
- 正常/推翻、城镇/城堡、玩家/AI 相同输入同结果；同时覆盖候选投他人、候选弃权、受封者投别人、君主自身投票、君主自己获封、非申请支持者同投无额外直接奖励。
- 使用纯模型参数 `overriding=true` 模拟零费用推翻；用现有 ruling 测试验证布尔值不由费用决定。最高票并列选另一方依旧 normal。
- 正负来源合并、抵消到0不输出、同 pair 只生成一次、排序稳定、重复领袖 ID 拒绝；正向累计大于10与负向累计小于-10均限幅一次。可用直接 ClampDelta 测试覆盖极端合计，不需要伪造业务不可达票权。
- 无申请兜底、全零票、零票候选在获封时仍获感激。
- 按第8节构造12候选 fixture，断言65负向普通 pair、9个正常裁决负向 pair、1个感激 pair、总75，净计划 -181。再对原始票数组置换验证无序 pair 聚合结果不受遍历顺序影响。

### 9.2 影响力计划与执行诊断测试

尽可能沿用纯函数/反射现有测试模式；真实 Campaign Action 需要游戏对象时，不用假的测试声称验证原生执行。可对费用明细构造与日志格式化建立纯测试 seam，不新增生产环境替代执行器。

1. 20名义、14承诺、14结算基价：获胜14、落选7、GoodNatured落选0，三种 reason 不同。
2. 100名义、70承诺、70基价：获胜70、落选35；承诺和基价不同时保持现有 `GetInfluenceCost` 结果，不用承诺替代。
3. 单合资格投票者免费，不调用额外报价；零基价不能误标 GoodNatured；奇数半额整数向下取整。
4. 君主有普通费+推翻费，保持一次合并付款、普通/推翻明细正确；仅推翻费时名义0；零费用有效投票者仍日志一条实际结果。
5. 检查 `Costs` 键/金额与明细一致、原生付款次数等于正费用 entry 数；不可引入第二次报价、第二次付款或预览写入。
6. 前后余额：73.4001→3.4001（实际70）、100→100（实际0）、真实净差不同于计划时记录 mismatch；浮点容差测试；原生调用失败时没有该条 Applied 成功记录。
7. 关系计划+5，before98→100，实际+2；before100→100，实际0且 setter 不调用；负边界同理；目标与观察不同，打印真实观察而非目标；诊断失败不重放资源操作。
8. 结算失败后的 `stage` 与原有失败边界不变，已执行行动不重复，后续未执行行动不打印成功。

### 9.3 全王国日志测试

- 玩家王国：文件日志完整，完成通知一次文件+一次屏幕。
- 非玩家王国：文件同等覆盖五阶段及失败/取消，完成 Notice 文件一条，屏幕无新增消息。
- 玩家无王国：任意 AI 王国完整文件日志，屏幕无新增消息。
- Debug 门槛显示细节，Info 门槛不显示 Debug，Notice 门槛仍有所有王国完成日志；文件关闭则不输出。屏幕配置独立。
- 同一快照 UI 反复打开/刷新、同一结算重复入口、无人申请、合法失效重算：保持原有日志次数规则；不重复关系/影响力写入。
- 其他模块、Native 一般王国决议及战争倾向的玩家王国过滤不变。
- 模板英文/CN 占位符相同、ID唯一、全部赋值、无新增硬编码中文 C#；原测试正则若针对模板字面量需同步调整。

如没有合适的 logger capture seam，可用静态检查证明所有文件日志入口已取消过滤及完成日志目的地正确，并用实际游戏日志补充运行时证据；不要添加全局可变的测试 logger。明确区分静态检查和运行验收。

## 10. 编译与交付步骤

从仓库根目录执行（先核实实际测试路径及 DLL 依赖）：

```powershell
git status --short
git diff --check
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj -c Debug --no-restore
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementRelations.ps1
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementRuling.ps1
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementCooperation.ps1
```

执行其他现存封地申请、生命周期及定位到的相关回归测试，新增测试脚本亦运行。若缺 DLL/SDK/PS7，报告 BLOCKED 和具体原因，不伪造 PASS，不自动下载替换 DLL。检查 `git diff --stat` 和 `git diff`：只涉及目标业务域、必要 logger FileNotice、CN 资源、测试及窄范围说明；不得混入主观成本修改、投票预算变更、其他模块修改。若发现额外问题单独报告，不自动修复无关逻辑。

验收重点：

- 关系普通 +1/+3/+5、-1/-3/-5，单 pair 累计 [-10,+10]，最终原生 [-100,+100]，无修正；正常君主落选自投惩罚 -1/-2/-3 与推翻 -1/-3/-5 互斥。
- 原有受封/支持者奖励、投票、裁决、影响力费用及写操作顺序完全保持；没有新存档状态。
- 所有王国五阶段文件日志，其他王国不刷屏；计划和实际费用区分，零费理由、余额、关系边界0变化完整可追踪。
- 既有自动化用例更新后通过，新增边界和历史日志复算通过；原生执行和游戏长期平衡未实测的项目列出待验收。

交付报告给出 HEAD、实际变更文件、构建/测试结果 PASS/FAIL/BLOCKED、剩余风险；不自动部署或提交推送。若用户之后明确要求部署，使用仓库 `tools/Deploy-Mods.ps1 -Modules ModifiedPolitics`；若之后要求提交，建议英文信息 `fix(ModifiedPolitics): rebalance fief relations and expand allocation diagnostics`，根据实际 git diff 给出精确命令。
