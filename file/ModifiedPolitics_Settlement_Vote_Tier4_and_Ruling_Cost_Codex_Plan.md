# ModifiedPolitics 封地分配：四票档位与独立政治阻力裁决费用施工方案

> 版本 V1.0 | 2026-12-10 | 供 Codex 直接在 `D:\workspace\bannerlord` 施工
>
> 目标模块：ModifiedPolitics；业务域：SettlementAllocation。本文为设计及施工规格，不是已实施报告。
>
> 远端核查基准：`GuihuaZhou/bannerlord`，默认分支最新 HEAD `c4c45aab9d06f89fc490959056b915ca8d077404`（2026-12-10 15:31:02 UTC，fix(ModifiedArmy): correct clan finances and military management）。最近一次 ModifiedPolitics 相关提交 `093b995094ff398de959449f165828886a0d0ebf`（fix(ModifiedPolitics): rebalance settlement cooperation investment）。已通过 GitHub 读取基准代码及根 AGENTS.md；未访问本地工作树、游戏 DLL 或运行游戏，未修改仓库，未执行编译或测试。施工以本地最新实际代码、当前 Git 状态和用户要求为准，不强制 checkout 上述 SHA。

## 0. 施工指令、需求授权与未决取舍

### 0.1 用户已确认的行为

1. 扩展封地分配投票档位至 4 票，4 票标准政治投入 150 影响力；原 0/20/60/100 档位保持不变。
2. 保留 **100 × 合资格投票氏族数** 作为整体政治投入率的分母。新增四票档位后投入率可以超过 100%，最高 150%。不把分母改成 150N，不 clamp 到 1，不因新增四票削弱旧档位。
3. 君主选定受封氏族后，对每个落选候选人的支持投入占比分别应用原有 SmoothStep，再累加；不合并成一个反对阵营，不减去议会推荐基准阻力。最高票与最高票并列者不再自动免费。
4. 裁决费基础系数由 2000 降为 1000。常规 0～3 票时原始费用最高 1000；四票超额投入场景允许突破 1000，理论最高 1500。不是总支出硬上限。
5. 关键环节打印可追踪、结构化、汉化日志，便于后续 Debug。继续保留目前封地分配全王国文件日志及仅玩家王国的屏幕通知。
6. 原设计的 AI 扩张意愿、君主维稳与贵族制衡逻辑保持；本次不限制申请人数，不重写封地估值、申请门槛、政治实力、政治收益和原有关系结算规则。

### 0.2 为保证完整可施工而提出的具体设计取舍（非用户逐条明确确认）

以下默认方案应作为本次设计的明确可审查选择，不得在施工中偷偷换成另一种规则。若用户在 Codex 会话给出相反要求，以新要求为准。特别是低库存减免会改变游戏平衡，应在施工报告中单独列出。

| 未明确的细节 | 本方案建议的施工默认值 |
|---|---|
| 四票适用对象 | AI 自行申请、AI 政治合作、普通玩家投票；玩家君主仍只裁决、不额外生成普通投票 |
| AI 投入上限 | 申请与合作预算公式仅将上限 100 改为 150；无地氏族仍无条件申请并最高尝试四票；其他系数保持 |
| 四票实际报价 | MOD 内部模拟本体 FlexibleEthics 技能折扣，对 150 按本体 float 乘法并截断取整；三票及以下仍用本体 API |
| 君主本身投票 | 按现有票据正常计入总投入与候选人投入，若支持的候选人落选，同样按候选人阵营计入阻力；不排除君主本人，不另外加一项自身费用 |
| AI 决策约束 | 1200 与 25% 继续用于相对议会代表的增量裁决费，而非不可避免的基础裁决费；总费用仍检查支付能力 |
| AI 主观成本 | 沿用现有主观成本函数，输入非负增量费；真实扣费仍是全额裁决费。暂不重写主观估值 |
| 低库存兜底 | 仅当无任何全额可选的合法裁决对象时，允许按确定性议会结果结算；不允许利用兜底推翻议会。按余额有多少付多少，普通费优先，明确记录减免；不制造负债，不回滚，不凭空增加影响力。玩家须显式确认该兜底 |
| 四票关系变化 | 延续整数 `standard / 20`，四票基础关系值为 7；原 0/1/3/5 不改，单决议关系累计限幅 ±10 不改 |
| 本体事件兼容 | 4 票只在 MOD 快照、计票、报价、UI 及结算中是真实 4；给 Native SupporterList 的兼容表示仅用 FullyPush（3 票枚举），每氏族一条；Native TotalSupportPoints/WinChance 保持按 MOD 真正票数计算 |

低库存方案并非用户已确认的既定规则；它是为避免新费用造成全局封地分配永久阻塞而设计的明确默认。若用户要求所有实际费用必须足额支付，则不能再承诺自动裁决永不阻塞，需要另行选择等待、欠费或取消等生命周期政策。不要以实现困难为由静默采用负影响力或免费任意裁决。

### 0.3 非目标与硬约束

- 不修改 ModifiedArmy、ModifiedDiplomacy、ModifiedFamily、ModifiedTroops，不修改 `code/` 反编译参考文件，不 patch 本体通用投票费用或 SupportWeights 枚举，不替换其他王国决议 UI/规则。
- 保留现有申请资格、原领主排除、雇佣兵排除、玩家申请阶段、截止时间、原生决议队列、政治实力快照、AI 随机顺序、一次合作投票、无地氏族的零票申请资格、关系计划、所有 SaveId 和持久化字段。
- 不创建影响力新账本，不预扣普通投票费，不创建额外持久化投票记录，不自动部署、不 commit、不 push，除非用户明确请求。
- 不以单元测试通过替代真实 Gauntlet 控件、Campaign Action、Native 结算事件或存档兼容测试。

## 1. 施工前检查（必须）

从实际仓库根目录运行：

```powershell
Set-Location D:\workspace\bannerlord
git rev-parse --show-toplevel
git branch --show-current
git rev-parse HEAD
git status --short
Get-Content -Raw .\AGENTS.md
Get-ChildItem .\ModifiedPolitics -Recurse -Filter AGENTS.md | Select-Object FullName
Get-ChildItem .\ModifiedPolitics\tests -File | Select-Object Name
```

读取适用的 AGENTS.md。远端基准中 `ModifiedPolitics/AGENTS.md`、`ModifiedPolitics/ModifiedPolitics/AGENTS.md`、`SettlementAllocation/AGENTS.md` 未找到，不能据此断言本地没有其他更深层约束；按实际目录检查。历史 `file/ModifiedPolitics_Settlement_Relations_and_Global_Logging_Codex_Plan.md` 记录了全王国封地分配文件日志例外，当前源码也已实现，继续维持该窄范围行为。

建议使用 `rg` 定向找全调用点，不扫无关业务：

```powershell
rg -n 'VoteWeight|NominalWeight|SupportWeights|FullyPush|GetInfluenceCostOfSupport|GetInfluenceCost\(|InvestmentLimit|PayableTier|Investment\(|SubjectiveCost|OverrideCost|IsOverride|HighestVoteClans|MatchesQuote|RulingNotAllowed|failedAutomaticResolution' ModifiedPolitics
rg -n 'SupportOption3|SelectedFull|ExecuteFull|StrengthButton2|StrengthWidget|voter_strength|MP_ElectionRulingCost|MP_Resolution' ModifiedPolitics
rg -n 'OnKingdomDecisionConcluded|SupporterList|TotalSupportPoints|WinChance|\.SupportWeight' code ModifiedPolitics
```

核实本地 HEAD 与远端基准差异；若用户存在未提交修改，只做增量修改，不覆盖、不 reset。记录实际源码与本方案所列方法是否一致；不因旧设计文档断言实现已经存在。若本体 DLL 与 `code/` 反编译签名不同，按实际 DLL 验证并记录。

## 2. 已核对的代码地图和问题定位

下文 `M/` 指 `ModifiedPolitics/ModifiedPolitics/`，`SA/` 指 `M/SettlementAllocation/`。

| 文件 / 方法 | 当前行为（基准代码） | 本次改造 |
|---|---|---|
| SA/Models/SettlementAllocationModel.cs `CalculateElection` | AI 申请者自行投票，其余 AI 洗牌后合作投票；玩家君主不投普通票 | 规则及顺序不动，消费新档位 |
| SA/Models/SettlementClaimApplicationModel.cs `Evaluate` | 无地预算100；有地预算上限100；desired 最大3，向下降档 | 上限150，新增 desired 4，统一报价服务 |
| SA/Models/SettlementCooperationVoteModel.cs `Run`, `InvestmentLimit`, `PayableTier` | 上限100，收益/250，投入率最多0.15；desired 最大3；顺序记录 prior weight | 上限150，新增4档，保留收益、顺序、折扣降档 |
| M/ClanCooperation/Models/ClanCooperationModel.cs `Competition` | `(7+selfWeight)/10 + .3*externalWeight/(externalWeight+6)` | 不改数学，确保接受4票输入，保留真实权重 |
| SA/Domain/ClanVote.cs | 权重 int、Influence 为承诺报价，不实际扣款 | 扩展合法域 0..4，保持数据身份 |
| SA/Domain/SettlementElectionResult.cs | `TotalVotes`、`HighestVoteClans` 按 VoteWeight 汇总；WithPlayerVote 复制 | 继续使用真实4票；避免降格为3参与计票 |
| SA/Models/SettlementOverrideCostModel.cs | Investment 0..3；Raw=2000*T*max(0,Smooth(Rj)-Smooth(Rb))；Price；Blocked；SubjectiveCost | 单一档位表、独立阻力求和、实际费/增量费分离、限制与低余额处理 |
| SA/Models/SettlementResolutionModel.cs `Evaluate` / `Calculate` / `GetOrdinaryCost` / `CheckPayment` / `SelectAi` | 校验快照、统计投入、仅非最高票收推翻费、按3档 native API、费用合并及排序 | 所有候选报价，计算完整/增量/实际裁决费，新增4票 native adapter、确定性兜底和同一付款预检 |
| SA/Domain/SettlementRulingEvaluation.cs | Raw/OverrideCost/OrdinaryCost/Stock/Blocked/Interest/Subjective；MatchesQuote | 明确区分原始、标价、减免、实付、增量、许可、兜底及快照报价比较 |
| SA/Domain/SettlementResolutionResult.cs | OverrideCost、selected、Costs、OrdinaryCharges、Relations | 用一个最终计划传递裁决真实费用和证据 |
| SA/Models/SettlementRelationModel.cs | Basis = Investment/20；IsOverride 用于额外关系处罚 | 4票 basis=7；保持原 IsOverride 语义及关系限幅 |
| SA/Coordinators/SettlementAllocationCoordinator.cs | `GetPlayerVoteCost` 最大3；`TryResolveElection` 计算/预检/执行；Tick 自动失败后加入 `_failedAutomaticResolution` 并丢快照 | 扩展报价，完整兜底在写前计算；明确失败类型及日志；保持不重放资源写入 |
| SA/Services/SettlementResolutionService.cs | OnShowDecision→关系预检→beginWrites→Transfer→Influence→Relations→RemoveDecision→KingdomConclusion→CampaignConclusion | 保持唯一执行者及顺序，费用字段改用最终实际计划，补齐裁决减免证据 |
| SA/Presentation/SettlementElectionVM.cs | VoteCost、CanSelect、TierLabel、FormatCost、确认比价等 | 4票展示、共享报价、真实裁决费用/减免/余额、确认重新比较 |
| SA/Presentation/SettlementElectionOptionVM.cs | 3档属性及命令，CanBeChosen/Selected/通知 | 新增第4档绑定及按钮状态 |
| SA/Presentation/SettlementElectionSupporterVM.cs | `WeightImage` 仅1..3；tooltip 仅影响力 | 4票必须显示真实数字及实际报价，不引用不存在的 sprite |
| SA/UI/SettlementElectionOptionItem.xml | `DecisionSupportStrengthListPanel` 只有三个固定按钮及索引 | 修改实际自定义投票区域，避免原生三档索引越界 |
| SA/UI/SettlementElectionPrefabExtension.cs | 内联 XML、验证绑定及回退到 Native prefab | 验证第4档及自定义控件契约，保持旧原生决议正常 |
| SA/Diagnostics/SettlementAllocationDiagnostics.cs | Application/Cooperation/Tally/Ruling/Influence/Relation/Player action 全王国文件日志 | 新档位、独立阻力明细、标价/实付、增量限制、兜底、计划实际差额 |
| M/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml | CN 资源 | 新增/修改本次键，保持占位符一致 |
| ModifiedPolitics/tests/Test-SettlementClaimApplication.ps1 | 申请阈值/档位/降档及历史样本 | 更新合理变化、补边界测试 |
| ModifiedPolitics/tests/Test-SettlementCooperation.ps1 | 合作预算/降档/诺戈拉斯 replay | 更新上限，确认历史 bug 不回归 |
| ModifiedPolitics/tests/Test-SettlementRuling.ps1 | Raw/Price/Blocked/Subjective/合法对象/报价匹配 | 重写费用数学测试及限制/兜底/结算计划 |
| ModifiedPolitics/tests/Test-SettlementRelations.ps1 | 关系档位、聚合、历史场景 | 新增 4 档，旧回归不变 |

本体参考：`code/Supporter.cs` 的 SupportWeights 仅 Choose、StayNeutral、SlightlyFavor、StronglyFavor、FullyPush；`code/SettlementClaimantDecision.cs.GetInfluenceCostOfSupportInternal` 仅 0/20/60/100，非法值抛异常；`code/KingdomDecision.cs.GetInfluenceCostOfSupport` 实际按 `float` 基础值×技能系数后截断为 int；`GetInfluenceCost` 对未知枚举有 FailedAssert，可能回传 0。`code/DefaultPerks.cs` 当前 FlexibleEthics.PrimaryBonus=-0.3f。`code/DecisionOutcome.cs` 的 Native Support 仅识别三档；`SettlementResolutionModel.CreateOutcome` 已用 MOD 真票数写入归一化 TotalSupportPoints 与 WinChance。`code/ChangeClanInfluenceAction.cs` 先加减 Clan.Influence，再触发 OnClanInfluenceChanged，无自动下限保护。

**最重要的兼容结论：不得把 4 票直接映射到 `(Supporter.SupportWeights)5` 并传入 Native。** 也不能让现有 `Weight(4)` 落入 StayNeutral，造成免费四票、承诺费用与结算不一致或关系计划失真。

## 3. 第一阶段：统一投票档位及 Native 报价边界

### 3.1 单一权威档位表

建议新增 `SA/Models/SettlementVoteTierModel.cs`，保持 internal static、纯函数和窄范围职责。若选择复用现有类也可，但必须只有一个权威档位映射，不允许申请、合作、关系、费用与 UI 各维护一套 0/20/60/100/150。

```csharp
internal const int MaxWeight = 4;
internal const int NormalInvestment = 100;
internal const int MaxInvestment = 150;
internal static int Investment(int weight) => weight switch
{
    0 => 0, 1 => 20, 2 => 60, 3 => 100, 4 => 150,
    _ => throw new ArgumentOutOfRangeException(nameof(weight))
};
internal static int TierForLimit(double limit) =>
    limit >= 150 ? 4 : limit >= 100 ? 3 :
    limit >= 60 ? 2 : limit >= 20 ? 1 : 0;
```

`TierForLimit` 输入非有限值须明确拒绝，不能让 NaN 默默走弃权；正常负值按调用方既有资源/收益规范归零或拒绝。保留 `SettlementOverrideCostModel.Investment` 可作为短期兼容转发以便现有测试迁移，但不得另存映射。通过 `rg` 查所有调用后删除不再需要的旧方法或保留清晰转发，不能改变两个表导致不同权重。

### 3.2 报价接口（只读，不花费资源）

建议新增 `SA/Models/SettlementVoteQuoteModel.cs` 或等价本域适配器：

- `QuoteForCommitment(SettlementClaimantDecision decision, Clan voter, int weight)`：用于 AI 自投、合作、普通玩家报价。
- `QuoteForSettlement(SettlementClaimantDecision decision, DecisionOutcome outcome, Clan voter, int weight)`：用于最终普通费用基价，允许真实报价因技能变化不同于承诺值。
- `QuoteRoyalFactor(SettlementClaimantDecision decision, Clan ruler)`：**仍使用原生三票 FullyPush 报价/100**；绝对不能改成四票报价/100，导致错误把 1.5 当技能加价。保留现有 royalty 报价合法范围检查 (0,100]。
- `ToNativeCompatibilityWeight(int weight)`：只用于组装 Native `SupporterList`。0→StayNeutral、1/2/3 原样映射、4→FullyPush；非法权重显式抛错。禁止用此方法计算四票的实际费用。

0～3档承诺及结算分别沿用当前 `GetInfluenceCostOfSupport` 和 `GetInfluenceCost`。四票没有本体接口，按已核对的本体算法，在本域适配器内实现：

```csharp
float multiplier = 1f;
if (voter.Leader.GetPerkValue(DefaultPerks.Charm.FlexibleEthics))
    multiplier += DefaultPerks.Charm.FlexibleEthics.PrimaryBonus;
float raw = SettlementVoteTierModel.Investment(4) * multiplier;
// Validate finite, positive and int range before conversion.
int price = (int)raw;
```

当前原生 30% 技能减免时：4票=105，3票=70。勿写死 0.7，不用 `150 * (native3Rounded / 100.0)` 作为四票权威报价（任意 perk 值时会引入双重取整）。若其他 MOD patch 原生报价接口，1～3档及裁决因子仍跟随原生 API；4档只保证和本体当前 FlexibleEthics 等价，不承诺兼容第三方未公开折扣。发现额外报价插件时列为兼容风险，不全局 patch Native 以解决本域问题。

正档实际报价 <=0、非有限或超过 int 范围不得当作免费投票；AI 承诺阶段依原有非法报价处理向下尝试，玩家禁止选中，四票正式结算的异常报价必须在写入前报告，不得变成 0 费。三票以下保持既有正常语义，若发现原来就有异常处理缺陷，单独说明，不静默全局修正。

### 3.3 Native outcome 兼容约束

`Calculate` 中现有 `outcomes[vote.Target].AddSupport(new Supporter(vote.Voter){SupportWeight=Weight(vote.VoteWeight)})` 改为兼容映射。每个真实投票氏族只添加一个 Native Supporter，不构造第二条记录模拟 +1 票，避免重复领袖关系、Native 事件消费或保存集合问题。

MOD `ClanVote.VoteWeight`、`TotalVotes`、`HighestVoteClans`、`GetVoteCount`、`GetSupportRate`、标准投入、政治合作 prior weight、关系变化、普通费用全部用真实4票。Native `TotalSupportPoints`、`WinChance` 仍由真实 MOD 票数写入，不重新让 Native DetermineOfficialSupport 计算。Native `SupporterList`/`Support`/`Merit` 无法完整表现第4档，这是明确的兼容性折衷。审计 `DispatchConclusion` 及本体实际订阅者（当前 `CampaignEventDispatcher.Instance.OnKingdomDecisionConcluded`），确保没有通过 Native 3档权重反过来决定 MOD 的扣费或关系。禁止重开 Native KingdomElection。

若实际 Native 订阅者要求精确四票且无法安全适配，记录 `BLOCKED` 及调用链，不用未定义 enum、伪造多张同氏族投票或全局 Harmony 改写掩盖问题。运行时结果 UI 使用 MOD 快照，不让兼容映射的3票图标成为真实4票的唯一表示。

## 4. 第二阶段：申请与政治合作扩展至四票

### 4.1 申请阶段（阶段2）

`SettlementClaimApplicationModel.Evaluate` 只改预算上限和名义档位。

原：

```csharp
double limit = landless ? 100 : Math.Min(100, Math.Max(20, influence * Math.Min(0.5, value.ClanValue / 2000.0)));
int desired = limit >= 100 ? 3 : limit >= 60 ? 2 : 1;
```

新：

```csharp
double limit = landless ? 150 : Math.Min(150, Math.Max(20, influence * Math.Min(0.5, value.ClanValue / 2000.0)));
int desired = SettlementVoteTierModel.TierForLimit(limit);
```

- 有地氏族申请门槛 `CalculateThreshold`、领地数量系数、经济值、影响力因子、性格因子全部保持。门槛不满足仍直接不申请，不获取任何报价。
- 无地氏族不受门槛限制，优先尝试4档，支付不足依次尝试3/2/1，全部不足仍保留零票申请资格。
- 有地氏族名义预算可能达到150；没有可支付正档，仍不申请。折扣不能让 AI 尝试名义预算以上档位。
- 保持 `QuoteAttempts` 每档结果，确保 `InvalidQuote`/`Unaffordable`/`Accepted` 记录顺序正确。
- 申请阶段只是承诺，禁止扣费。玩家申请仍用当前显式选择状态，无自动代投。

### 4.2 合作阶段（阶段3）

保留最近一次修复 `093b995...` 的关键逻辑：

```csharp
// 原来的 score 直接限制不得恢复；分母250不得改回500。
Math.Min(150, influence * Math.Min(0.15, score / 250) * personality);
```

使用统一 `TierForLimit(limit)`，`PayableTier` 从名义档位降至1。报价调用共享适配器。保留每个非申请 AI 只在一轮随机顺序中决策一次、候选人最大威胁判断、平局 StringId 排序、实际已承诺的 earlier vote 更新、零票不累计 prior。`Competition` 不改：自投4票时代入 `(7+4)/10=1.1`，允许比原来的1.0更有竞争力；外部支持每张4票完整累加，保留边际递减项。不得擅自 clamp selfWeight 到3或改变合作分数/威胁模型。

注意：若贵族库存充足，旧满档100场景将升至150，这会提高争夺成本、加强联盟，属于本次设计预期；不是只增加一个 UI 按钮而让 AI 永远不使用4档。

### 4.3 快照校验

继续使用现有 `SettlementElectionResult`（不可变快照）及 `ClanVote`，不新增持久化状态。构造/消费处明确检查：

- 每个投票氏族最多一张票；投票资格、目标合法，0档承诺费用为0，4档必须正报价。
- 1..4档映射有效；未知权重拒绝，不静默降级。
- 最高票按加权票数，而非名义影响力或实际报价；并列集合完整。
- `totalVotes <= 4N`、`totalInvestment <= 150N`，允许 `totalInvestment > 100N`。采用 long 汇总并对关键整数加法 checked，避免错把旧上限当合法性检查。
- 玩家未投时继续保留在 EligibleVoters 分母中；玩家君主当前不参与普通投票，不能凭空为其产生150或4票。
- 仅因玩家确认投票增加该玩家的一张记录；UI 刷新不重新随机，存档加载沿用现有重新准备规则。

## 5. 第三阶段：逐候选人政治阻力裁决费（阶段4）

### 5.1 数学定义

设 N 为快照中合资格投票氏族数（包括弃权、前领主等有投票资格但不能申请的氏族），I_i 为候选人 i 收到的**标准政治投入**（所有支持者权重换算之和），I = Σ I_i。

```text
N = distinct eligible voters count
I_i = sum(Investment(vote.VoteWeight)) for vote.Target == i
I = sum(I_i)
T = I / (100.0 * N)                     # 0..1.5，不截断
P_i = I_i / I                           # I > 0 时，各候选占比之和=1
F(p) = p*p*(3-2*p)                      # 原 SmoothStep
raw_i = 1000 * T * F(P_i)                # 每个落选候选人的独立阻力
RawCost(j) = sum(raw_i for i != j)       # 获封者不计费用
```

**必须逐个候选人算 SmoothStep 后相加。** 禁止下列替代：

- `F(1-P_j)`（所有反对者合并）；
- `F(1-P_j)-F(1-P_b)`（旧相对阻力）；
- `F(P_i-P_j)`（每个候选人和获封者作差）；
- `sum(F(voterShare))`（按每名支持者而非候选人阵营算）；
- 用票数占比、实际技能折扣后的报价、落败半额实际扣费替代 I_i；
- 最高票时跳过费用，或对 T/费用硬 clamp 到 1/1000。

用原始标准投入计算政治诉求强度，与最终普通投票实际成本解耦。候选人内部的支持者先合并，再独立计算该阵营的阻力。君主自己投给落选阵营的记录同样计入该阵营，不另外重复计费。无票候选人 raw_i=0。I=0 时所有 raw=0；若 N=0 且 I>0 为非法快照，不允许除零或隐瞒输入错误。

### 5.2 上限与边界证明

对 0≤a,b 且 a+b≤1，`F(a+b)-F(a)-F(b)=6ab(1-a-b)≥0`。因此多个落选阵营的 `ΣF(P_i)≤F(ΣP_i)≤1`。I≤150N，所以 T≤1.5，raw≤1500；未使用4档时 I≤100N，raw≤1000。无需再设置费用硬封顶。实际可达上界还取决于合法票据组合。

### 5.3 推荐实现结构

保留 `SettlementOverrideCostModel` 或窄范围重命名为 `SettlementRulingCostModel`（建议保留现有文件名减少反射测试/调用者扰动）。将旧 `Raw(int voters,long total,long baseline,long candidate)` 替换为能够接收完整候选投入分布和被选索引/对象的纯方法；不再保留旧四参数数学实现当生产替代路径。

建议引入一个纯 `RulingResistanceSnapshot`（名称仅建议，非持久类型）：从已验证票据构造按确定性候选顺序排列的只读投入明细，逐项计算 `share`、`smooth`、`rawContribution`，汇总 `allRaw`，每个候选人的报价为 `allRaw - selectedContribution` 或直接遍历落选项求和。若用减法，处理浮点极小误差，不因 epsilon 掩盖明显负值或错误输入；单候选直接精确返回0。候选排序沿用 StringId ordinal；日志主身份用显示名。不要每个候选重新扫描所有投票，复杂度优先 O(V+C)，不必生成 C×C 明细日志。

`double` 计算中间值，长整型累计标准投入。验证投入非负、总和匹配、N 合法、I≤150N，必要时检查 `double.IsNaN/IsInfinity`（项目目标 netstandard2.0，不引入更高框架的 `double.IsFinite`/`Math.Clamp`）。禁止通过修正总投入来隐藏重复票、未知目标等数据错误。

伪代码：

```csharp
// validated investments already include every legal candidate, zero entries included
var total = investments.Values.Sum();
var participation = total == 0 ? 0d : total / (100d * voters.Count);
var resistance = investments.ToDictionary(
    item => item.Key,
    item => total == 0 ? 0d : 1000d * participation * Smooth(item.Value / (double)total));
// for each legal recipient, regardless of whether it is highest vote
var raw = resistance.Where(x => x.Key != candidate).Sum(x => x.Value);
var listedFee = Price(raw, royalQuote, privilege);
```

### 5.4 技能、政策与取整

保持原 `Price` 逻辑：所有落选阵营的原始费用先汇总，**统一**乘以 `GetInfluenceCostOfSupport(ruler, FullyPush)/100.0`，向下取整为5的倍数（保留当前极小 `+1e-9`），随后 RoyalPrivilege 再乘 4/5 并整数取整。不得对单个阵营先取整或先折扣再累加；不得给 AI 额外0.8 或给玩家额外固定票价。零 raw 不获取 native royalty 报价；本体技能费率必须与四票真实报价分离。

```text
Q = Native 3-tier quote / 100
listed_j = 5 * floor(RawCost(j) * Q / 5 + 1e-9)
if RoyalPrivilege: listed_j = listed_j * 4 / 5 (integer)
```

基础公式与实际裁决费（不含低库存减免）在同一决议中不依赖君主剩余影响力；库存只影响选择及是否足额支付。四票的影响力上限不是改变 Q 的理由。

### 5.5 议会推荐与权限判定保持独立

保留 `HighestVoteClans` 和 `recommended` 原语义：最高票集合中标准投入最大者为代表，标准投入再同值时按 StringId ordinal 固定；没有正票则无代表。`IsOverride = recommended != null && !HighestVoteClans.Contains(candidate)`。

- `IsOverride=false` 仍可能产生很高的裁决费，这是新设计的正常行为。
- `IsOverride=true` 的裁决即使费用为0，也必须检查 `decision.IsKingsVoteAllowed`。
- 君主只可选合法申请者；无人申请仍仅合法君主兜底，零裁决费。
- 有申请无正票：所有合法候选零裁决费，仍不允许将封地授予非申请者。
- 最高票并列选择任一者不构成推翻，但不再免费；仍根据其余阵营标准投入收费。
- 政策是否允许推翻只约束 `IsOverride`，不能因为收费正数就拒绝正常议会结果，也不能因为费用低就绕过政治权限。

## 6. 第四阶段：AI 裁决、支付能力和低库存兜底

### 6.1 明确区分四类数值

当前 `SettlementRulingEvaluation.OverrideCost` 同时负责实际扣费、AI 限制、主观成本、UI 和日志，直接改 Raw 会导致这些概念混淆。因此在运行时 evaluation/result 中分别保存（命名建议）：

| 字段 | 含义 |
|---|---|
| `RawRulingCost` | 未折扣未取整的总独立阻力费用 |
| `ListedRulingCost` | 经过技能、政策、取整的完整裁决标价 |
| `BaselineRulingCost` | 同一快照议会代表的完整标价，若无代表则0 |
| `IncrementalOverrideCost` | `max(0, ListedRulingCost - BaselineRulingCost)`，只供 AI 额外约束与主观成本 |
| `PayableRulingCost` | 实际应扣裁决费用，正常等于标价，兜底可能降低 |
| `RulingRelief` | `ListedRulingCost - PayableRulingCost`，正常0 |
| `ListedOrdinaryCost` | 君主正常普通投票结算费用 |
| `PayableOrdinaryCost` | 实付普通费，正常不变，低库存兜底例外时可能少于标价 |
| `OrdinaryRelief` | 普通费差额，仅兜底例外允许非0 |
| `TotalCost` | 实付裁决费+实付普通费，用 long 表达比较 |
| `Stock` | 本次预检前原始影响力库存 |
| `IsOverride` | 是否选择非最高票候选人，不由费用决定 |
| `IsLowInfluenceFallback` | 是否因没有任何正常可选对象而使用限额议会结算 |
| `Blocked` / `BlockReason` | 正常候选限制的首个稳定原因 |
| `FallbackReason` | 明确兜底的依据，正常无值 |
| `Interest` / `Subjective` / `Net` | 保持现有政治收益和主观成本分离 |

可保留旧 `OverrideCost` 属性作为 `PayableRulingCost` 的短期兼容别名，但所有业务调用必须迁移到语义明确的字段；禁止在一处表示增量、另一处表示实付。优先统一重命名并更新全部调用、日志和反射测试。费用均是非负 int，汇总使用 long/checked，不新增可写账本。

注意 `IncrementalOverrideCost` 的计算是**新独立阻力公式的标价差**，不是调用旧的相对阻力公式。若议会代表标准投入最高，它通常也是最高票集合中最便宜的对象；任一候选人的增量费可能为0，不等同于 `IsOverride=false`。基准使用完整标价、统一折扣后再相减，便于 UI 及日志一致复算。

### 6.2 两段式计算与正常 AI 选择

1. `Evaluate` 先完整构造同一快照的候选投入分布、政治阻力、所有候选标价、普通费用及当前君主库存。所有候选共用 royalty quote/policy 的本次读值。
2. 找到原有议会代表并计算基准标价；对每个候选计算增量费、权限、实际支付限制、政治收益、AI 主观成本。无正票时基准0。
3. 正常路径中 `PayableRulingCost = ListedRulingCost`，`PayableOrdinaryCost = ListedOrdinaryCost`。
4. 对 AI 使用以下限制：

```text
if IsOverride && !IsKingsVoteAllowed: KingOverrideDisallowed
else if increment > 1200: AiAbsoluteLimit
else if increment > 0 && increment >= stock*0.25: AiRelativeLimit
else if full ordinary + full ruling > stock: InsufficientInfluence
else: selectable
```

1200 等号允许；25% 正费用等号不允许。用户曾确认基础系数1000，但接受四票超额投入，故 1200 仍为 AI 增量硬门槛，不是裁决标价或玩家总费用上限。正常玩家君主只检查政治权限、候选合法性和总支付能力，不应用 AI 两条限制。

沿用 `RulerPoliticalInterestModel.Evaluate` 的实际政治收益，不改自身封地价值、扶持小贵族、亲近大贵族、忠诚、威胁成本等。主观成本继续使用现有公式：

```text
D = IncrementalOverrideCost
subjective = 0 if D == 0 else D*(1+2*D/stock)*personality
Net = politicalBenefit - subjective
```

`personality = 1+.1*Honor-.05*Valor+.05*Calculating`（每个 trait clamp -2..2）；实际裁决费独立于性格。不可避免的议会基准费不重复参与 AI 的主观评分，也不另扣；若非推荐对象标价低于基准，不产生负主观成本奖励。这是本方案的明确取舍，后续平衡可单独讨论。

`SelectAi` 保留正常可选候选按 Net 降序→议会最高票优先→实际票数降序→StringId ordinal 的稳定排序。绝不能让成本为正的全部议会选项都因 AI 25% 规则被排除。不要对玩家显示政治净收益作为硬限制。

### 6.3 低库存兜底（本次必须解决的阻塞风险）

当前 `Tick()` 对自动裁决失败会 `_failedAutomaticResolution.Add(decision)` 并移除 `_elections`；`TryResolveElection` 在 `plan==null` 返回 RulingNotAllowed。新公式使正常议会结果也收费，直接套用旧约束可能使所有候选均无法支付并长期遗留未决封地。**必须在正常计划计算阶段解决合法、无足额支付选项的场景；不得靠删除失败标记并每 tick 随机重投来规避。**

推荐默认（待用户覆盖时调整）：

- 先尝试所有正常合法且可全额支付的选项；只要存在一个，就不启用任何减免路径。AI 仍正常排序；玩家仍可自行选任何正常可选对象。
- 仅当不存在任何正常可选对象，且确认至少一个合法议会最高票候选人只是受支付限制时，允许低库存兜底。正常候选集合有其他结构性错误（非法君主、无合法受封者、非法报价/快照、Native 接口失败、已开始写入）时不得兜底。
- 兜底只允许议会最高票集合中的一个确定性对象。按完整标价总费用（普通+裁决）最低→标准投入降序→StringId ordinal 选择。不是自封国王，不重新选举，不违反 Native `IsKingsVoteAllowed`。若 I=0，保留无有效票规则；正常应零裁决费，不生成伪造议会推荐。若无正票却有非零费用/不可支付，应报告输入异常，不凭空构造兜底。
- `Available = max(0, floor(currentStock))`；为了避免高额 float→int 溢出，只在与有限的应付总额比较后转换，必要时使用 long，正常场景无需转库存整数。
- 先付君主普通费 `min(ordinaryListed, Available)`；再付裁决费 `min(rulingListed, Available-ordinaryPaid)`。完整费用不变，差额分别记作普通费减免与裁决费减免。余额为0也可按议会推荐完成，不制造负影响力。普通投票者的收费规则保持，不为他们自动减免。这个例外会使君主在穷困时少付不可避免的费用，明确记录，不可用减免选择非最高票者。
- AI 的兜底对象不是从受限任意候选中挑政治得分最高，而是确定性合法议会对象；明确 `FallbackReason=NoAffordableCouncilRuling`。本身 `IsOverride=false`，关系计算仍按正常议会裁决，不加虚假推翻惩罚。
- 玩家君主若没有任何正常可选对象，显示唯一兜底议会对象及完整标价、实付、减免和原因，必须由玩家确认；不自动提交、不把所有候选解禁。玩家确认前重新验证正常选项、库存、技能、政策；若出现正常可选对象，取消兜底并刷新要求重新确认。
- 若正常候选存在但玩家想选不可支付的非最高票对象，明确禁止，不允许以退出界面、反复进入、调整选项获得减免。

兜底报价必须在纯模型产生，协调器只消费/重核。不能在 Service 内按余额重新偷改某笔已展示/已计划费用；不能为日志再次算新费用。

### 6.4 支付预检与并发/回调边界

`SettlementResolutionModel.CheckPayment` 当前直接调用旧 `Blocked`，必须改为理解正常/兜底字段和实际总费用。正常路径校验权限、增量限制、余额；兜底路径还需确认它在当前整批合法候选中仍为唯一允许的确定性兜底（使用相同冻结投票、重算本次报价，不重跑申请与合作），余额与实付一致。任何费用或模式变化都重新生成报价而非沿用旧减免。

协调器 `TryResolveElection` 必须保留现有 `Handles`、UnresolvedDecisions、缓存引用、PreparedRuler、EligibleClans/EligibleVoters 集合、`_resolving`、`_resolutionAttempts`、`CheckSnapshot` 与 `beginWrites` 边界。普通玩家 `SubmitPlayerVote` 仍只追加一次真实票；写入开始前失败允许恢复原快照，写入后禁止重新播放。玩家 `MatchesQuote` 至少比较 Candidate、IsOverride、完整/实付普通费、完整/实付裁决费、增量费、减免/兜底模式、可用状态；库存变化但全部实际条款不变可继续，条款变化需重新确认。

`SettlementResolutionService.Execute` 原生顺序不得变更。`ChangeOwnerOfSettlementAction` 及 `ChangeClanInfluenceAction` 会触发回调；当前原生扣费直接改变 Clan.Influence，不保证非负。对本次兜底正常预检状态必须保证实付≤库存，但若写入开始后外部回调改变库存，沿用既有非重放、不可回滚机制，记录 `BalanceChangedAfterPreflight`、预检库存、实际扣款前库存、计划、观测差额。不得擅自补扣、自动改计划、回滚授封或重放结算。此极端回调风险单列为运行时待验证，不声称本方案彻底消除所有负库存来源。

若自动裁决仍失败：在现有一次失败保护中输出所有候选的主要限制汇总与具体 reason（例如 InvalidSnapshot、InvalidQuote、NoLegalRecipient、NativeWriteFailure），区分正常无法支付与真实异常。不要只留下笼统 `RulingNotAllowed`；也不要为了输出错误而重新计算模型或引入永久重试。修复前置输入问题可按现有合法生命周期重新准备，不扩大自动重试范围。

## 7. 第五阶段：实际费用、普通投票与关系结算（阶段5）

### 7.1 普通投票结算

`GetOrdinaryCost` 应通过统一报价适配器计算真实基价。保留现有合同：

- 单一合资格投票氏族：普通费为0，不获取实际报价。
- 投给最终受封者：结算基价全额。
- 投给落选者：结算基价整数除2；拥有 `DefaultPerks.Charm.GoodNatured` 的落选者仍全免。
- 4票无折扣：胜方150，落选75；有30%技能折扣：胜方105，落选52；GoodNatured 落选0。承诺报价与结算基价不同（例如技能变化）时日志保留双方数值，不把它们当作相同字段。
- 普通票费用仍只在最终结算时扣一次；4票不得误用 FullyPush 的100/70进行结算。

### 7.2 君主费用合并及计划

`Calculate` 当前只在 `selected.OverrideCost>0` 时添加额外费用。改为使用所选 evaluation 的 **PayableRulingCost**，无论是不是最高票；君主普通费使用 PayableOrdinaryCost。正常情况下仍将君主普通费+裁决费合成一次 `ChangeClanInfluenceAction.Apply`，不得先扣基准费再扣全部裁决费、再扣增量费。

```text
costs[voter] = ordinary actual cost
costs[ruler] = ruler payable ordinary + ruler payable ruling
```

没有君主普通投票时也可有正裁决费，按 `NoOrdinaryVote` 记录；若裁决/普通都为0，保持现有零费无写入规则，必要时输出一次君主零费证据而不是生成额外原生行动。完整标价、基准、增量和减免是诊断/AI输入，不是第二次付款。`OrdinaryCharges`（现有 Amount/BaseCost/Reason）若需扩充，以只读结构承载标价、实付、减免并更新所有调用方，仍以 `Costs` 为唯一执行计划，不创建新资源账本。

结算计划应满足以下恒等式：

```text
RulingListed = RulingPayable + RulingRelief
OrdinaryListed = OrdinaryPayable + OrdinaryRelief
ruler planned payment = RulingPayable + OrdinaryPayable
sum(planned costs) = sum(other ordinary costs) + ruler planned payment
```

`ResolutionService` 继续一次执行：`OnShowDecision` → 关系预检 → beginWrites → `ChangeOwnerOfSettlementAction.ApplyByKingDecision` → Influence → Relations → RemoveDecision → KingdomConclusion → `SettlementAllocationPatches.DispatchConclusion`。保留 SupportStatusOfFinalDecision 按真实票数百分比及现有55/45判定。

### 7.3 关系结算规则（不随费用正数改变）

`SettlementRelationModel.Basis(weight)` 当前 `Investment(weight)/20` 为整数除法，延伸为 `0,1,3,5,7`；四票标准150除20截断7，不是8，不改原档位。普通投票关系基值±7；现有君主关系、受封感激、城堡/城镇区别及合并对称领袖对后 ±10 限制保持。原 `vote.VoteWeight` 用于普通议会裁决的落选自投惩罚时自然延伸为4。`IsOverride` 唯一决定是否属于推翻引发的额外关系惩罚，收费的正常议会决议不能被认定为推翻。

关系计划与写入仍由现有模型/Service 负责；不得为新增费用再添加一套“裁决费影响关系”规则，不改原生关系模型或全局通用决议补丁。

## 8. 第六阶段：普通玩家四票 UI 与君主裁决界面

### 8.1 投票界面

`SettlementAllocationCoordinator.GetPlayerVoteCost` 将合法上限 3 改为统一 MaxWeight=4，保留所有资格和目标验证：普通玩家有投票资格、申请者只能支持自身、弃权 weight=0 仅允许 target=null、非申请者可以支持合法申请者。君主玩家不参与该入口。正档报价必须正数，否则返回不可用（现有 -1 合同），不能把错误报价显示为0。`SubmitPlayerVote` 在确认时重新核对报价与可用余额。

`SettlementElectionVM.VoteCost` 不再直接走旧 Weight 映射，调用共享报价/资格入口。`CanSelect`、`TierLabel`、`Select`、`SelectCard`、`_chosenWeights`、`ApplySelection`、`PreviewVotes`、`PreviewRate`、`RelationChangeText`、确认/提示都支持4。选择候选卡不自动承诺或扣费，预览4票时分母与分子增加4；切换候选人和档位不累加旧票。关系预览应展示四票的±7，而非±5。若确认时技能/价格变化，刷新显示并要求重新确认；不能显示105而扣150。正常余额检查仍按承诺报价而非落选预计半额。

`SettlementElectionOptionVM` 新增与前三档对称的绑定（具体命名保持现有风格）：

- `Exceptional` / `CanExceptional` / `ExecuteExceptional()`（指向 weight=4）。
- `IsSupportOption4Enabled` / `SupportOption4Text` / `SelectedExceptional`。
- `CanBeChosen` 纳入第四档；`RefreshTally` 与 `OnPropertyChanged` 覆盖新增属性以及原有真实计票、百分比、状态等受影响绑定。当前代码中 `RefreshTally` 没有显式刷新 `Tally`，如 XML 实际绑定该字段，补齐本次受影响的刷新，不扩展到无关 VM。
- 显示明确的“4票 / 150影响力（技能后105）”语义；中英文统一，禁止直接硬编码中文。不可选按钮说明当前余额不足或资格不符，不能点击后默默失败。

### 8.2 原生三档控件风险（不可只加第四个 XML 按钮）

当前 `SettlementElectionOptionItem.xml` 使用原生 `DecisionSupportStrengthListPanel`，显式引用 StrengthButton0/1/2 和对应 Text；其 `CurrentIndex` 绑定 `CurrentSupportWeightIndex=SelectedWeight-1`。若选择4票，索引变为3，原生控件可能越界。施工须检查实际游戏 DLL/反编译 UI 类型 `DecisionSupportStrengthListPanel`、`KingdomDecisionOptionWidget` 的属性类型、初始化、选中切换、手柄导航和 `StrengthWidget` 引用契约；本次远端核查未读取该 DLL 的完整类型实现。

推荐实现：在 MOD 片段中将四档区域改为可安全绑定的普通 `ListPanel`/`ButtonWidget` 组合，四个按钮各自使用 VM 的独立 `Selected*`、`Can*` 状态及命令。如果外层 Native `KingdomDecisionOptionWidget.StrengthWidget` 要求特定三档控件类型，不把普通控件强塞进该属性；保留一个经验证的原生三档兼容容器（只显示/更新合法 0..2 索引），或局部替换外层 widget 以保持卡片、封印、导航和动画功能。在现有外层可兼容的情况下，也可在三档区域旁独立放第四按钮，但必须保证选择4时原生索引不会是3、原三档没有错误选中状态、第四档可见且正确高亮。禁止全局 patch `DecisionSupportStrengthListPanel` 来改变所有本体选举。

不假设 `Kingdom.VoteStrength4.Button` 或 `SPKingdom\voter_strength4` 资源存在。优先复用已验证存在的按钮 brush，并用明确数字/文本徽标区别四档；必要时调整按钮尺寸或横向布局，避免遮挡、裁切、点击穿透。实际验证鼠标点击、键盘、手柄、不同分辨率、横向滚动、多候选卡、选项 hover、确认/退出/结果页。确认非 MOD 王国政策/议和等原生三档 UI 完全不受影响。

`SettlementElectionSupporterVM` 新增真实 `VoteWeight` 只读绑定和本地化 tooltip（姓名、真实票数、承诺报价），4票可复用3档现有 sprite 作为装饰，但必须叠加显眼的4或四票文字，不能只显示3档或空图标。`SettlementElectionOptionVM` 的候选人自投（SponsorWeightImagePath）同样需要真实4票文本/标识；支持者与候选人本人要区分。不能用 Native 兼容权重读取这些字段。

`SettlementElectionPrefabExtension.ValidateBindings` 增加对四档属性、命令、实际 XML 控件和安全索引契约的检查。保持 `ComposeConstants`、资源路径、native fallback 和初始化可用性保护。若片段加载失败，明确记录原生回退；不声称 MOD 四票 UI 已通过。若回退会导致本域自动规则仍执行而玩家 UI 不可用，按现有 IsReady/IsEnabled guard 验证全链路安全，禁止只绕过校验让损坏 UI 上线。

### 8.3 玩家君主裁决 UI

`SettlementElectionVM.FormatCost` 当前模板 `MP_ElectionRulingCost` 为 Vote/Override/Total。新行为下普通议会结果也收费，建议修改为“普通投票 {VOTE} · 裁决费 {RULING} · 合计 {TOTAL}”，并在必要处单独展示议会推荐标价、额外推翻增量（只作参考，不重复扣款）。所有候选卡明确区分：议会最高票/并列、非最高票推翻、裁决标价、实际应付、不可用理由。不要将 `payable>0` 等价成 `Overrides council`。

正常玩家显示与实际扣费保持一致；兜底显示完整标价、实付和减免（包括普通费极端减免）、影响力不足且只能接受议会的说明。只有合法确定性兜底卡可选。`CanConfirm`、`GetConfirmHint`、`InfluenceCostText`、`CardStatus`、`ExecuteConfirm`、`MatchesQuote`、结果页 `PlayerCost` 统一消费同一 evaluation/result，不另算 SmoothStep 或折扣。预览为无副作用；二次核查有变化，要求重新确认。结果页显示实际扣款，不能把标价作为实付。

## 9. 日志专项设计（必做）

### 9.1 范围、等级及通用约束

集中在 `SA/Diagnostics/SettlementAllocationDiagnostics.cs`。维持当前全王国文件日志；`ModLogger.FileDebug/FileInfo/FileWarn/FileError/FileNotice` 按现有 MCM 文件开关与阈值输出。`ResolutionCompleted` 保持 `IsPlayerKingdom` 分流：玩家王国 Notice（文件+屏幕），其他王国 FileNotice；玩家无王国时 AI 王国仍有文件日志，不额外刷屏。此窄范围例外源于既有设计与当前实现，不推广其他模块。

根 AGENTS.md 要求英文模板、TextObject、简中资源、稳定英文 reason code、主要身份为本地化显示名、类别中文不超过5字（现有 `[封地分配]`、`[封地裁决]` 足够）。不要硬编码中文或以内部 StringId 为主要身份。必要时决议/定居点 ID 仅作为次要关联字段；优先用现有王国/封地/氏族、触发时间、阶段及生命周期作为关联键。

所有新增日志从本次冻结快照和已计算 evaluation/plan 读取数据。严禁在日志内重新调用报价、AI 随机、政治收益或写入。保持现有 `FormatPoliticalValue`，对比例/原始费用至少4位小数，对实际余额保留足以核对浮点差额的精度；确认实际观察值与计划的精度容差。英文和中文模板占位符完全一致，字段均赋值，不打印一串 `N/A` 或无意义空值掩盖异常。

日志不在 `Preview`、UI hover、每帧绑定、每 tick 探测中输出；只在快照准备、玩家真实确认、正式裁决尝试、实际写入、完成/失败边界输出。一个候选阻力项只打印一次，不为每个获封对象重复打印整套候选明细。已有快照重复打开不重评；合法失效后新快照重新打印并带 reason。无申请/零投票仅打印必要摘要，避免弃权刷屏。

### 9.2 日志点与字段

| 位置/现有方法或新增建议 | 等级 | 必备字段和行为 |
|---|---|---|
| `LogApplication` / `ElectionPrepared` | Debug | 氏族、封地估值、申请门槛、库存、预算上限、名义档位、真实承诺档位、标准投入、实际报价、尝试列表（4→3→2→1）、降档原因、非法报价标志；复用已有明细，不另打一条重复日志 |
| `LogApplicationSummary` | Info | 合资格/申请/无地/门槛拒绝/不可支付数、0～4档实际数量；四档申请数和承诺数明确区分 |
| `LogCooperation` | Debug | 最高威胁、支持目标、政治收益、性格、库存、预算、名义档位、真实档位、标准投入、承诺费用、已有自投及外援票、降档尝试/原因；保留最近一次修复的政治制衡证据 |
| 普通玩家确认 `PlayerElectionAction` | Info | 玩家氏族、目标、真实档位4、标准投入150、实际报价、库存、确认成功；取消/弃权分别记录，不记录每次 UI 试选 |
| `ElectionPrepared` / `MP_ElectionTally` | Info | N、总票数、0..4档分布、实际正票氏族数、弃权数、标准总投入 I、投入率 T、总承诺报价、最高票集合、各候选真实票数/占比及标准投入；注明是否仍等待玩家票 |
| 新增 `RulingResistanceSummary`（建议在 `ResolutionPlanned` 一次输出） | Info | 公式版本 `IndependentSmoothStepV1`、K=1000、投入率分母=100N、最大档150、N、I、T、各候选投入汇总、全阵营原始阻力总和、native royalty quote、Q、RoyalPrivilege、议会代表及基准裁决标价 |
| 新增 `RulingResistanceCandidate` | Debug | 每个阵营一次：候选显示名、支持氏族数、真实票数、标准投入 I_i、标准投入占比 P_i、SmoothStep(P_i)、原始独立阻力贡献 raw_i、是否本次受封者；不逐个获封对象重复打印 |
| `ResolutionCandidate` | Debug | 每个合法裁决对象的真实票数、I_j、原始裁决费、完整裁决标价、基准标价、增量、普通标价、总标价、实付费用/减免、君主库存、IsOverride、政治权限、AI 绝对/相对限制、政治收益、主观成本、净收益、Blocked；保留原政治收益详细字段 |
| 新增 `RulingLowInfluenceFallback` | Warn（一次） | 君主、库存、正常选项数=0、拒绝原因汇总、合法议会集合、确定性兜底对象、完整普通/裁决标价、实际普通/裁决、两项减免、FallbackReason；区分玩家已确认与 AI 自动 |
| `ResolutionPlanned` | Info | 王国、封地、君主、受封者、议会代表、裁决类型、N、实际票数/投入率、完整费用、增量、实付普通/裁决/合计、减免、库存；允许 CouncilChoice 且实付>0 |
| `Influence` plan / actual | Debug | 每氏族目标、权重、标准投入、承诺报价、实际结算基价、普通标价/实付、裁决标价/实付、减免、计划合计、理由；执行后 before/actual/after/result。仅君主包含裁决费用，且实际合并扣一次 |
| `Influence` 异常观测 | Warn | `BalanceDeltaMismatch`、`BalanceChangedAfterPreflight`，保留计划、预检/扣费前/后库存、实际差值及容差；每笔一次，不补扣、不回滚 |
| 关系计划与实际 `RelationApplied` | Debug | 延续现有关系来源与累计、限幅、观察值、边界 reason；真实4档基础±7；不因裁决收费额外打推翻关系 |
| `ResolutionCompleted` | Notice/FileNotice | 受封者、CouncilChoice/Override/NoApplicantsFallback/NoEffectiveVotes、完整标价与实付、必要减免、实际君主支付；只在原生完成回调正常返回后发出 |
| `ResolutionRejected` / `ResolutionFailed` | Warn/Error | 真实稳定 reason、阶段、候选限制汇总、是否已经进入写入边界、原始异常堆栈（现有行为）；不声称已回滚，不重复每 tick 打印 |

对于 `ResolutionPlanned` 之前没有可生成 plan 的错误，使用纯计算阶段返回的诊断对象/失败结果，而不是抛掉候选明细后重新调用 `Evaluate`。不要把正常候选 `AiRelativeLimit` 等逐个提升到 Warn；只在整体失败/实际减免等可行动事件打 Warn。

### 9.3 中文日志示例（实际实现使用英文模板及 CN XML）

以下是格式示意，不是声称已经执行得到的游戏日志；数值为第10节合成案例。

```text
[Info] [封地分配] 瓦兰迪亚 / 某城：投票完成，合资格氏族=10，正票氏族=10，总票数=39，档位分布=3票:1,4票:9，标准投入=1450，投入率=1.4500，最高票=候选B。
[Debug] [封地裁决] 瓦兰迪亚 / 某城：独立阻力，候选B，票数=36，支持氏族=9，标准投入=1350，占比=0.931034，Smooth=0.986387，原始贡献=1430.2616，是否获封=否。
[Info] [封地裁决] 瓦兰迪亚 / 某城：裁决报价，公式=IndependentSmoothStepV1，君主=候选A，受封=候选A，基准系数=1000，投入率=1.4500，技能系数=1.0000，王室特权=否，裁决标价=1430，普通标价=100，合计标价=1530。
[Debug] [封地裁决] 瓦兰迪亚 / 某城：候选A，是否推翻=是，增量费=1415，限制=AiAbsoluteLimit。
[Warn] [封地裁决] 某王国 / 某城：君主库存=80，无全额可付对象，采用议会兜底，普通标价=100，普通实付=80，普通减免=20，裁决标价=235，裁决实付=0，裁决减免=235，原因=NoAffordableCouncilRuling。
[Debug] [封地分配] 某王国 / 某城：君主，计划扣费=80，扣费前=80，实际扣除=80，扣费后=0，结果=Applied。
```

第一个案例 100+1350 投入时，接受B的原始费用为 `1450*F(100/1450)=19.738407`，向下取整15；选择A标价1430，增量应为1415。生产日志必须使用精确模型值（不得硬编码）。实施者应使用同一 `ListedRulingCost`/`BaselineRulingCost` 计算字段，并在测试中校验真实数值。

建议本次将 `MP_ResolutionPlanned`、`MP_ResolutionCandidate`、`MP_ResolutionCost`、`MP_ResolutionInfluenceApplied`、`MP_ElectionRulingCost` 等现有模板语义更新为 ruling/裁决，不继续把实际全额裁决费称为“额外推翻费”；新增独立阻力/兜底/报价变化模板时采用唯一 ID（例如 `MP_RulingResistanceSummary`、`MP_RulingResistanceCandidate`、`MP_RulingLowInfluenceFallback`、`MP_ElectionRulingRelief`）。中英文同改、XML 转义正确，保留未修改业务的已有 ID。

## 10. 自动化测试与验收数值

### 10.1 数学回归（纯模型）

以下均以 K=1000、分母100N、无折扣、汇总后向下取5倍数。数组为各候选人收到的标准投入，并非逐氏族列表；测试输入必须另行构造合法投票快照（合成纯数学输入不一定与指定 N、票档组合一一对应）。

| N | 候选人投入（选第一项） | T | 原始费（约） | 标价 |
|---:|---|---:|---:|---:|
| 10 | [0,0] | 0 | 0 | 0 |
| 10 | [1000] | 1 | 0 | 0 |
| 10 | [500,200,200,100] | 1 | 236 | 235 |
| 10 | [600,200,200] | 1 | 208 | 205 |
| 10 | [100,900] | 1 | 972 | 970 |
| 10 | [100,1350] | 1.45 | 1430.261593 | 1430 |
| 10 | [150,1350] | 1.5 | 1458 | 1455 |
| 10 | [0,1350]（玩家君主不投普通票） | 1.35 | 1350 | 1350 |
| 10 | [0,900]（玩家君主，旧满档） | 0.9 | 900 | 900 |
| 10 | 10个候选均100 | 1 | 252 | 250 |
| 10 | 10个候选均150 | 1.5 | 378 | 375 |
| 10 | [100,300,300,300] | 1 | 648 | 645 |
| 10 | [0,1500]（合法纯模型极限） | 1.5 | 1500 | 1500 |
| 19 | [20,20,20,20,20,0,0,0,0] | 0.0526316 | 21.894737 | 20 |
| 11 | [100×10,20] | 0.9272727 | 225.969033 | 225 |

备注：最后两项为历史日志同类分布复算，19氏族5个一票阵营是哈卡许斯堡典型场景；11氏族场景的 1020 标准投入来自古亚兹，实际测试若用日志完整票据应按其真实分布逐项重建，不把示意数组称为新日志实测。纯模型极限中所有氏族支持另一个候选，选零票合法申请者；玩家君主不投普通票时实际最大通常低于1500。对于不同候选排列，结果必须随候选对应变换而保持相同费用。

`Test-SettlementRuling.ps1` 必须添加：

1. 新旧公式辨别用例：50/20/20/10 选择50得到236 raw，而不是500；10个100各自支持选择一人得到252 raw而不是0或972。
2. 相同投入率和相同反对总投入下，反对阵营分散 vs 联合，独立公式费用有明确差异；增加零票候选人不影响其他候选报价。
3. 权重与标准投入分离：真实4票、实际报价105仍按150进入阻力；候选的票数排序与标准投入可能不同，议会权限判断保持按票数。例如3个一票氏族总3票/60 vs 1个三票氏族3票/100 并列，代表按100选；不得按标准投入改写最高票集合。
4. 负投入、非法权重、重复票、非法目标、N=0正投入、超过150N拒绝；150%正常；无正票费用0；原始费用有限；排列/边界确定性。
5. `Price` 统一汇总后折扣/取整：raw236 无折扣235，30%技能165，技能+政策132；raw1430.261593 无折扣1430，30%技能1000，同时政策800；零费用不调用 royalty quote。
6. `IncrementalOverrideCost` 从标价差推导；若接受B标价15、选择A标价1430，增量1415；AI绝对门槛拒绝，玩家有余额且权限允许仍可选择。最高票候选标价可正，增量为0，不得被误判为推翻。
7. 随机/枚举小规模合法投入分布做性质检验：`0 <= raw <= 1000*T <= 1500`，旧档 `<=1000`；落选阵营合并的费用不低于独立计算；单阵营两种一致；不以 clamp 隐藏超过上限错误。

### 10.2 申请、合作与四票报价

`Test-SettlementClaimApplication.ps1`：

- 旧申请门槛、领地数、历史候选是否申请的语义保持；更新无地初始名义档位、原来因上限100只尝试3档的用例，保留不具备支付能力时降档/不申请。
- 149.999→3，150→4；99.999→2，100→3；60/20边界保留。4档150/105报价分别在可付等号与不足时测试。名义预算不足150但技能后能付105时仍不自动提升4档；从4档不足或非法报价按3、2、1降档，直到0。
- 无地零影响力：仍申请、权重0，尝试顺序4/3/2/1；有地门槛不达：无报价调用；达到门槛但无正档：仍不申请。

`Test-SettlementCooperation.ps1`：

- `InvestmentLimit(1000,5,1)=20`；`(1000,25,1)=100`；`(1000,37.499,1)=149.996`；`(1000,37.5,1)=150`；高库存高收益封顶150。旧 093b995 修复的低分高库存案例仍应实际投票，不恢复 score 直接上限。
- 更新 Nogoras-equivalent replay：原测试数据 `[3339.7534,7.3836,1.1]`、`[7725.3765,4.0814,0.9]`、`[5264.0566,6.2812,0.9]` 分别产生约108.5、113.5、119.0 的名义预算（保持公式，不默认都升4），仍至少3档；新增提高库存/收益后的4档 fixture。顺序执行外部 prior 0/4/8，计数0/1/2，确保4票原样累加；零票不改变 prior；随机顺序与稳定 tie-break 旧测试保留。
- `PayableTier` 不调用名义上限之上的报价；四票无折扣150与折扣105、非法报价、资金不足、全降档以及禁止调用未知枚举。
- `Competition` 原有测试仍通过，补 selfWeight=4 时基础1.1，外援4票正确提高竞争力但边际递减。

建议新增 `Test-SettlementVoteTiers.ps1`（或并入现有脚本）测试统一档位表、真实报价计算的纯 seam、0..4 Native 兼容映射、未知权重异常、四票不使用三票结算报价。能在纯模型测试的 FlexibleEthics 输入应覆盖无折扣/30%/不同倍率，真实 Hero.GetPerkValue 与 Native API 的调用必须另作游戏验收。

### 10.3 支付、兜底与写入计划

更新 `Test-SettlementRuling.ps1` 的旧 Raw/Blocked/构造函数反射合同，保留政策、主观成本和资格测试。新增如下矩阵：

| 用例 | 预期 |
|---|---|
| 正常议会费用正，库存足 | 可选，完整扣款，IsOverride=false |
| 最高票并列，均有费用 | 两者按各自真实阻力报价，可选性分别判断 |
| 非最高票增量=0但权限禁止 | 拒绝 KingOverrideDisallowed |
| AI 增量1200、库存足且低于25% | 允许；1201拒绝 |
| AI 增量正且刚好库存25% | 拒绝；低于25%且总可付允许 |
| AI议会基准标价500、库存600、普通0 | 允许，不能因500≥600×25%拒绝 |
| 玩家标价1430、普通0、库存1430、权限允许 | 允许，不受AI限制 |
| 正常可付候选存在，另一个费用过高 | 不开放任何减免兜底 |
| 所有全额选项不可付、最高票合法 | 仅确定性议会兜底，不重新投票 |
| 兜底标价普通100、裁决235、库存80.9 | 普通实付80，裁决0，普通减免20、裁决减免235，保留0.9库存（预检状态不变时） |
| 兜底标价普通100、裁决235、库存180 | 普通实付100，裁决80，裁决减免155 |
| 兜底库存0 | 两类实际费用0，仍合法完成议会结果 |
| 兜底候选并列 | 按完整费用、标准投入、StringId确定；不依赖随机顺序 |
| 非法快照/Native异常/无合法受封者 | 不触发减免，明确失败原因 |
| 玩家兜底预览后库存增加 | 正常选项重新出现时废弃兜底报价，重新确认 |
| 玩家确认前政策/技能/费用发生变化 | MatchesQuote不成立，不偷扣旧价 |
| 无君主普通票但裁决费>0 | 君主进入唯一 Costs 计划，单次扣费 |
| 君主普通费+裁决费 | 一次合并扣费，增量不另扣 |
| 决议已经进入 native 写入后抛异常 | 不重试写入、不回滚、不虚报完成 |

对新纯计划/限制 seam 做反射测试，不用假的 CampaignAction 声称覆盖真实扣费。验证 `ResolutionService` 仍唯一执行写入，`Costs` 明细与实际合计一致。玩家普通投票确认与 AI 无余额兜底联动时，快照不得重复追加玩家票或重复恢复。

### 10.4 关系、UI、日志与存档

- `Test-SettlementRelations.ps1` 扩展 VoteDelta 到4档（±7），城镇/城堡君主关系和既有组合限幅，普通议会收费正仍不是 override；保留所有旧关系历史 fixtures（无4档时结果不应因为本次费用算法改变）。
- 搜索本域及相关 `ModifiedPolitics/tests` 其余脚本，对生命周期/原生 UI 接管/资格/本地化进行回归；不能只运行新增脚本。若已有脚本反射旧签名需同步更新正确期望，不删断言掩盖问题。
- XML 解析、预制件资源路径、VM 属性/命令反射验证、四档绑定和索引安全检查、CN 资源唯一 ID 与英文占位符逐项一致。保证旧原生决议UI不变。
- 所有王国文件日志、仅玩家王国屏幕通知、玩家无王国仍有文件日志、Debug/Info/Notice门槛和文件关闭行为；同一快照反复打开不重打，低库存兜底 Warn 一次，实际扣费一次。拒绝不得因日志再次触发模型或 Native 写入。
- 存档加载：旧存档未持久化的新4票快照按现有规则重新生成；确认没有 SaveId/SyncData 变化。未决玩家申请与正式选举日期保持；已结算决议不复活、不二次扣费。检查玩家君主和普通玩家两种入口。

## 11. 真游戏运行验收矩阵（施工后必须清楚标记是否执行）

| 编号 | 运行场景 | 必须观察到的证据 |
|---|---|---|
| R01 | 普通玩家申请城镇、4票选择 | UI 显示150或技能实际105；票数增加4；关系预览正确；确认后只一次投票 |
| R02 | 普通玩家为别的候选人合作投票 | 真实4票、支持目标、合法性、投票后结果正确 |
| R03 | AI 有地氏族库存足 | 名义预算达到150、4票报价，日志完整；申请门槛未被改动 |
| R04 | AI 非申请者对抗强君主或大贵族 | 真实4票或合理降档，政治合作 prior 正确；不恢复 score 直接上限 |
| R05 | 玩家君主选最高票或并列 | 实际裁决费非零可成立；UI标价与扣费一致；不触发虚假推翻关系惩罚 |
| R06 | 玩家君主推翻强联合议会 | 按实际4票投入逐阵营复算，可能>1000，余额够则可选；政策限制仍有效 |
| R07 | AI 君主选有费的议会结果 | 依据增量而非全额应用1200/25%，合理完成决议；余额按真实费下降 |
| R08 | AI 君主无足额可付候选 | 唯一合法议会兜底，完整标价/减免/实付日志，决议从原生队列移除，不重复授封 |
| R09 | 玩家君主余额低 | UI明确兜底/减免、仅允许合法议会对象，需玩家确认；不允许免费自封 |
| R10 | 0票/无人申请/单一合资格氏族 | 保留合法兜底与零裁决费、单一普通投票费用0 |
| R11 | UI 反复打开、刷新、切换候选、结果页 | 不重跑 AI、不重复日志、4档按钮选中正确、无三档索引越界、支持者正确显示4票 |
| R12 | 其他王国政策/宣战/议和等 Native 决议 | 旧3档与原生计费/关系保持正常；本域不污染其他决议 |
| R13 | 保存、重载、切换王国/君主、取消非法决议 | 现有生命周期与存档兼容；写入保护、重建、取消不重复扣费 |
| R14 | 其他 AI 王国连续多个城镇/城堡分配 | 日志可复算逐阵营费用、档位分布；没有正常低库存导致永久未决封地 |
| R15 | 画面分辨率、滚动、鼠标/手柄 | 4档无布局溢出、文字不遮挡、可点击、原生其他UI不受影响 |

若无法启动游戏或缺合适存档，用 `BLOCKED (game/runtime fixture unavailable)` 标记，不能称全量验收通过。运行时长期平衡仍需用户游戏日志：观察每种档位频率、AI 君主影响力库存、正常裁决费分布、兜底发生频率、长期未决数量，以及普通贵族实际合作投票频率。不能为收集这些统计新增每 tick 日志或持久化账本，优先离线分析已有日志。

## 12. 实施次序、构建与交付

建议按可验证阶段施工，但一次任务完成所有相关变更，不留下可被游戏调用的半成品。尤其禁止先开放4票而未更新费用/Native映射/UI，或先取消最高票免费而未落实支付兜底。

1. 前置核查与范围确认（HEAD/AGENTS/本体 API/测试和 UI widget 类型）。建立档位表与报价适配器，先跑纯档位/报价测试。
2. 申请/合作预算及玩家投票资格入口，更新相关测试与快照合法性；此时不对外宣布功能可用。
3. 独立阻力纯模型、两段报价、增量限制、主观成本、确定性兜底，完成数学与支付边界测试。
4. 接入 Calculate/CheckPayment/Coordinator/ResolutionService/关系，验证唯一费用计划与失败边界、Native兼容；全链路不重复写入。
5. 完成四档 UI、费用展示、本地化、日志及静态/运行验收。补齐所有旧反射测试和资源验证。
6. 检查完整 diff、编译、执行所有适用测试，记录实际结果。无需自动部署、提交或推送。

本地参考命令（先读取实际 csproj/solution 和测试脚本参数，环境路径以本地为准）：

```powershell
Set-Location D:\workspace\bannerlord
# 仓库使用 netstandard2.0，测试脚本通常从 Debug 输出加载 DLL。
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj -c Debug --no-restore
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementClaimApplication.ps1
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementCooperation.ps1
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementRuling.ps1
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementRelations.ps1
# 若新增 Test-SettlementVoteTiers.ps1 或发现其他相关回归脚本，一并运行。
git diff --check
git diff --stat
git status --short
```

`--no-restore` 因缺 assets 失败时，根据本地仓库约定核查合法依赖恢复路径；不得自动下载/替换游戏 DLL。对每个测试记录实际 PASS/FAIL/BLOCKED 和失败原因。检查生成资源是否包含实际加载的 SettlementElection 三片段 XML 及 CN 文件，必要时查看 csproj CopyToOutputDirectory；不改变其他资源的部署方式。手工部署另需用户授权，命令参考 `powershell.exe -NoProfile -ExecutionPolicy Bypass -File D:\workspace\bannerlord\tools\Deploy-Mods.ps1 -Modules ModifiedPolitics`（已有正确编译输出；需重新编译则明确 `-Build`）。

最终交付报告要求：实际 HEAD、变更文件与方法、设计差异、四票 Native 兼容取舍、AI 兜底减免规则、所有测试结果、游戏实测与未验证风险、实际日志示例（如未运行则仅示例模板，不伪造日志）、未修改的边界。根 AGENTS.md 要求重大运行文件文件头注释、关键方法 XML summary 及明确写入/错误行为。若用户随后请求提交，建议英文消息 `feat(ModifiedPolitics): add fourth fief vote tier and rebalance ruling costs`；按实际 git diff 给出精确 git add 命令，未授权不执行 commit/push。

## 13. 最终不可违反的验收条件

- 4票=150标准投入，AI 和普通玩家均可真实产生，原生三档枚举不被非法扩展。
- 投入率仍是 I/(100N)，150% 是合法值，费用基础系数1000；逐候选独立 SmoothStep 先计算后求和，不合并反对者，不扣议会推荐基准。
- 最高票也可能付费，IsOverride 独立于费用；真实裁决费全额进入唯一扣费计划，增量只参与 AI 约束/主观评分，不重复扣。
- 无可支付合法选项的明确兜底或用户确认的替代机制必须存在，不能因旧 `_failedAutomaticResolution` 让正常封地永久未决；不制造额外影响力，不无授权回滚，不跳过资格。
- 四票关系基值、真实计票、Native事件兼容、UI、折扣、普通结算、实际费用和日志一致。
- 关键日志可复算每个阵营的阻力贡献、完整标价、增量、减免与真实余额变化，且保留既有日志范围、汉化、门槛和去重。
- 不改无关模块/原生通用决议/存档契约。所有无法验证的运行时风险明示，不虚报通过。

---

参考源码（GitHub 基准 SHA `c4c45aab9d06f89fc490959056b915ca8d077404`）：

- https://github.com/GuihuaZhou/bannerlord/tree/c4c45aab9d06f89fc490959056b915ca8d077404/ModifiedPolitics/ModifiedPolitics/SettlementAllocation
- https://github.com/GuihuaZhou/bannerlord/tree/c4c45aab9d06f89fc490959056b915ca8d077404/code
- https://github.com/GuihuaZhou/bannerlord/blob/c4c45aab9d06f89fc490959056b915ca8d077404/AGENTS.md
- https://github.com/GuihuaZhou/bannerlord/commit/093b995094ff398de959449f165828886a0d0ebf
