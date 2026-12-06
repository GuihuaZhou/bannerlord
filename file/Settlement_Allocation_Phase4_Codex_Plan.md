# ModifiedPolitics 封地分配系统第四批施工方案 V1.0

## 一、施工目标

在前三批已经实现的封地分配系统基础上，完成正式选举后的国王裁决及最终业务结算。

本批次实现：

- AI国王裁决。
- 国王推翻议会结果的影响力费用计算。
- 普通投票影响力费用结算。
- 氏族关系结算。
- 封地所有权转移。
- 决议完成事件及相关状态清理。
- 为第五批玩家正式投票及国王裁决UI提供业务接口。

设计原则：

1. 优先复用本体公开计算API及Action。
2. 保留本体影响力及关系结算公式。
3. 国王可以从全部合法获封氏族中选择最终获封对象。
4. 不限制申领候选氏族数量。
5. 保留对所有其他申领候选人的关系惩罚。
6. 玩家与AI氏族均适用关系结算。
7. 所有王国使用相同的Mod执行流程。
8. 不重新引入本体完整KingdomElection执行流程。
9. 不新增业务存档结构。
10. 遵循AGENTS.md规定的代码职责分工。

本批次不实现正式投票UI，不替玩家自动完成尚未确认的投票或国王裁决。

## 二、施工依据

仓库：`GuihuaZhou/bannerlord`

方案制定时HEAD：`a1e5afce065780cab2d25f106b8df9be7f154fd0`

施工前检查最新HEAD、工作区状态及适用的AGENTS.md。

### 2.1 本体参考源码

| 文件 | 方法或参考内容 |
|---|---|
| `code/KingdomElection.cs` | GetAiChoice |
| `code/KingdomElection.cs` | HandleInfluenceCosts |
| `code/KingdomElection.cs` | GetRelationChangeWithSponsor |
| `code/KingdomElection.cs` | ApplyChosenOutcome |
| `code/KingdomElection.cs` | DetermineOfficialSupport |
| `code/KingdomElection.cs` | GetSupportStatusOfDecisionOutcome |
| `code/SettlementClaimantDecision.cs` | CalculateMeritOfOutcome |
| `code/SettlementClaimantDecision.cs` | DetermineSupport |
| `code/SettlementClaimantDecision.cs` | ApplyChosenOutcome |
| `code/DefaultClanPoliticsModel.cs` | GetInfluenceRequiredToOverrideKingdomDecision |
| `code/KingdomDecision.cs` | GetInfluenceCost、GetInfluenceCostOfSupport |
| `code/DecisionOutcome.cs` | 原生决议结果数据结构 |
| `code/Supporter.cs` | 原生支持者及支持档位 |
| `code/Kingdom.cs` | 决议移除及完成时间 |
| `code/ChangeOwnerOfSettlementAction.cs` | 封地所有权转移 |
| `code/CampaignEventDispatcher.cs` | 决议完成事件 |

### 2.2 现有Mod参考源码

重点参考：

```text
SettlementAllocation/
├── Coordinators/SettlementAllocationCoordinator.cs
├── Models/SettlementAllocationModel.cs
├── Services/SettlementAllocationService.cs
├── Domain/ClanVote.cs
├── Domain/SettlementElectionResult.cs
├── Behaviors/SettlementAllocationBehavior.cs
└── Diagnostics/SettlementAllocationDiagnostics.cs
```

同时参考：

```text
ClanRelations/Patches/KingdomElectionRelationPatch.cs
ClanRelations/Diagnostics/ElectionRelationDiagnostics.cs
```

现有氏族关系Patch已经移除本体决议关系结算中的玩家身份限制。新封地分配系统应保持这一普适化规则。

不得修改本体反编译源码，不修改其他类型决议的关系结算逻辑。

## 三、代码组织及职责

在现有业务域基础上扩展：

```text
SettlementAllocation/
├── Behaviors/
│   └── SettlementAllocationBehavior.cs
├── Coordinators/
│   └── SettlementAllocationCoordinator.cs
├── Models/
│   ├── SettlementAllocationModel.cs
│   └── SettlementResolutionModel.cs
├── Services/
│   ├── SettlementAllocationService.cs
│   └── SettlementResolutionService.cs
├── Domain/
│   ├── ClanVote.cs
│   ├── SettlementElectionResult.cs
│   └── SettlementResolutionResult.cs
├── Diagnostics/
├── Persistence/
├── Notifications/
├── Presentation/
└── Patches/
```

具体文件划分可以根据实际代码调整，不要求为简单函数建立独立类。

### 3.1 Coordinator

负责组织完整业务流程：

- 获取第三批已经计算完成的选举结果。
- 判断是否仍需玩家操作。
- 调用国王裁决计算。
- 调用结算模型。
- 调用Service执行结算。
- 管理决议执行生命周期。

Coordinator不直接扣除影响力，不直接修改氏族关系及封地所有权。

### 3.2 Model

负责获封合理性评分、国王支持意愿评分、国王裁决计算、国王推翻费用计算、普通投票费用计算及氏族关系变化计算。

优先调用本体已有计算API。Model不得直接执行游戏状态变更。

### 3.3 Service

负责实际结算操作：封地转移、影响力扣除、氏族关系变更、原生决议移除及原生决议完成事件发布。

### 3.4 Behavior

继续负责Campaign事件、玩家申领状态及已有存档入口。复用第三批已经实现的决议完成、取消及运行时缓存清理机制。不新增独立存档管理器。

## 四、完整业务流程

```text
PrepareElection()
    ↓
SettlementElectionResult
    ↓
判断是否仍需玩家操作
    ├─ 是：等待第五批玩家交互
    └─ 否：继续
         ↓
    国王裁决
         ↓
    确定最终获封氏族
         ↓
    计算影响力费用
         ↓
    计算氏族关系变化
         ↓
    最终合法性检查
         ↓
    Service执行结算
         ↓
    移除原生决议
         ↓
    发布决议完成事件
         ↓
    清理申领状态及选举缓存
```

所有王国共用上述执行链。纯AI王国在正式选举计算完成后，同步完成国王裁决及结算。仍需玩家操作的决议，不提前进行结算。

## 五、国王裁决模型

### 5.1 国王裁决接口

建议提供：

```csharp
Clan DetermineRecipient(SettlementElectionResult election);
```

实际返回值可以包含裁决对象、议会推荐对象、推翻费用及裁决原因。

### 5.2 国王身份

直接复用本体 `decision.DetermineChooser()`，即当前王国的统治氏族。

国王裁决权与普通氏族投票权相互独立。第三批已经实现王族普通投票，不在本批次取消该机制。

### 5.3 候选范围

国王可以从 `election.EligibleClans` 中选择，而不是仅从 `election.ClaimantClans` 中选择。主动申领并非最终获封的必要条件。国王可以将封地分配给未主动申领的合法氏族。

### 5.4 复用本体获封评分

为每个合法获封氏族构造原生结果对象：

```csharp
var outcome = new SettlementClaimantDecision.ClanAsDecisionOutcome(clan);
outcome.InitialMerit = decision.CalculateMeritOfOutcome(outcome);
outcome.SetSponsor(clan);
```

注意必须为每个候选对象初始化InitialMerit，不能直接使用默认值。

保留本体现有评分因素：氏族等级、氏族军事实力、已有封地总价值、无封地氏族加成、王族加成、攻占封地贡献、贫困氏族加成、地理距离及本体玩家氏族加成。

本批次暂不修改本体评分公式，包括玩家额外30分的基础加成。不得调用NarrowDownCandidates()，不得限制候选人数。

### 5.5 复用本体国王支持意愿

直接调用 `decision.DetermineSupport(rulingClan, outcome)`，计算国王对全部合法获封氏族的支持意愿，按照评分确定国王最倾向的获封对象。未主动申领的合法氏族同样参与国王评分。

### 5.6 议会推荐

使用第三批选举结果 `election.HighestVoteClans`、`election.RecommendedClan`。

| 场景 | 处理方式 |
|---|---|
| 存在唯一最高票氏族 | 作为议会推荐对象 |
| 多个氏族最高票相同 | 国王在并列氏族中选择最倾向者作为默认对象 |
| 无人申领 | 国王直接从全部合法氏族中选择 |
| 总票数为0 | 国王直接从全部合法氏族中选择 |
| 仅一个合法获封氏族 | 直接选择该氏族 |
| 无合法获封氏族 | 不进行结算，报告明确原因 |

同票情况下可以使用稳定的氏族StringId作为最终评分相同的排序依据，避免每次查询产生不同结果。

### 5.7 AI国王裁决

参考本体 `KingdomElection.GetAiChoice()`。不直接调用该private方法，不创建原生KingdomElection对象。

基本逻辑：

1. 确定议会默认推荐对象。
2. 确定国王最倾向的合法获封对象。
3. 如果两者相同，直接通过议会结果。
4. 如果不同，判断国王是否可以推翻议会结果。
5. 计算国王支持意愿差值。
6. 计算推翻议会结果的费用。
7. 参考本体随机裁决公式确定最终结果。

```text
意愿差值 = 国王对最倾向氏族的评分 - 国王对议会推荐氏族的评分
有效意愿差值 = Min(意愿差值, 国王可用影响力)
推翻门槛 = 300 + 推翻影响力费用
```

当有效意愿差值大于10，且大于推翻门槛时：

```text
推翻概率 = 1 - 推翻门槛 / 有效意愿差值
```

保留本体IsKingsVoteAllowed判断。当存在明确议会推荐且不允许国王推翻时，直接采用议会推荐对象。

国王应具备支付推翻费用的能力，并考虑其普通投票产生的实际费用。国王裁决的随机计算只执行一次，不得因UI刷新、费用预览或周期检查而重新随机。

## 六、原生决议结果适配

为复用本体计算API和完成事件，需要将第三批选举数据转换为本体DecisionOutcome和Supporter对象。

### 6.1 投票档位转换

| 第三批票数 | 本体SupportWeights |
|---:|---|
| 0 | StayNeutral |
| 1 | SlightlyFavor |
| 2 | StronglyFavor |
| 3 | FullyPush |

注意本体枚举值本身并不等于票数，不得直接进行整数强制转换。

### 6.2 支持者转换

通过原生 `new Supporter(clan)` 设置对应支持档位，并调用 `outcome.AddSupport(supporter)`。

每个有效投票者只能对应一条普通投票记录。弃权和0票记录不产生有效支持者。

### 6.3 支持点数

第三批已有原始票数及百分比支持率。本体AI选举中的TotalSupportPoints为归一化后的值：

```text
TotalSupportPoints = 候选人票数 / (全部票数 + 0.001)
```

本批次优先保持本体AI国王裁决的支持点数语义，使用归一化值调用原生推翻费用Model。原始票数继续用于Mod选举结果及UI展示。

注意 `DecisionOutcome.TotalSupportPoints`、`DecisionOutcome.WinChance` 均为internal setter。如需设置，统一通过必要的缓存访问器完成，并核实实际游戏DLL的访问方式。

不得为了获得这些对象而调用原生KingdomElection构造函数，因为构造函数会自动执行Setup()及前三候选人筛选。

## 七、国王推翻费用

直接复用本体Model：

```csharp
Campaign.Current.Models.ClanPoliticsModel
    .GetInfluenceRequiredToOverrideKingdomDecision(
        popularOption, overridingOption, decision);
```

保留原生支持点数差距计算、王室特权政策修正、影响力费用取整、玩家及AI国王对应的本体计算分支。

当最终获封对象与议会推荐一致时，推翻费用为0。最高票并列且选择其中一个氏族时，不产生推翻费用。无有效投票结果时，不产生推翻费用。

注意原生AI调用使用归一化支持点数，因此推翻费用可能偏低，属于本体当前公式的实际特征。本批次不擅自提高推翻费用或改用原始票数。

第五批接入玩家国王时，需要核实原生费用分支是否会重复计算玩家国王已经产生的普通投票费用。

## 八、普通投票影响力结算

### 8.1 本体参考

`KingdomElection.HandleInfluenceCosts()` 为private，依赖原生选举内部状态。第四批复用其费用规则，不直接调用该方法。

### 8.2 基础影响力费用

优先调用：

```csharp
decision.GetInfluenceCost(outcome, voter, supportWeight);
// 或对应公开API：
decision.GetInfluenceCostOfSupport(voter, supportWeight);
```

保留本体FlexibleEthics特长等费用修正。第三批的ClanVote.Influence为20、60、100基础承诺额度。实际费用以本体费用API计算结果为准，不重复应用特长修正。

### 8.3 结算规则

| 场景 | 实际费用 |
|---|---:|
| 支持最终获封氏族 | 本体计算费用的100% |
| 支持未获封氏族 | 本体计算费用的50% |
| 支持未获封氏族且拥有GoodNatured特长 | 0 |
| 弃权 | 0 |
| 0票 | 0 |
| 只有一个合法投票氏族 | 普通投票费用为0 |

未获封费用保持本体整数除法规则。

以没有特长修正的情况为例：

| 投票投入 | 支持对象获封 | 支持对象未获封 |
|---:|---:|---:|
| 20 | 20 | 10 |
| 60 | 60 | 30 |
| 100 | 100 | 50 |

这里的获封对象是国王最终裁决结果，而不是议会最高票对象。

### 8.4 国王额外费用

国王所属氏族可能同时承担普通投票费用及推翻议会结果费用。两项费用分别计算，最终统一结算。不得重复扣除同一项费用。

### 8.5 实际影响力扣除

统一通过本体：

```csharp
ChangeClanInfluenceAction.Apply(clan, -cost);
```

禁止直接修改Clan.Influence字段。执行前检查可用影响力及相关氏族有效性。

如果快照中的投入已经无法支付，不得直接扣成负数，也不得静默修改投票结果后继续使用原有国王裁决结果。应停止当前结算并报告原因，后续结合第五批玩家交互确定是否需要重新确认投票。

## 九、氏族关系结算

### 9.1 本体参考

```text
KingdomElection.GetRelationChangeWithSponsor()
KingdomElection.ApplyChosenOutcome()
KingdomElectionRelationPatch.cs
```

保留现有关系普适化规则，不再限制只有玩家氏族产生关系变化。

### 9.2 基础关系值

沿用本体计算公式：

```text
基础关系值 = int(本体对应档位影响力费用 / 20)
正向关系变化 = 基础关系值 × 2
如果申领候选人数超过2人：正向关系变化 = 正向关系变化 × 2
负向关系变化 = -基础关系值
```

保留本体斯特吉亚文化相关决议惩罚修正。使用投票档位的本体影响力费用计算关系变化，而不是最终实际扣除的影响力。

例如，某氏族全力支持的对象没有获封，即使最终只扣除50影响力，关系变化仍依据全力支持档位计算。

### 9.3 关系变化参考值

没有特长及文化修正时：

| 投票力度 | 候选人数≤2的支持关系 | 候选人数>2的支持关系 | 反对关系 |
|---|---:|---:|---:|
| 轻度支持 | +2 | +4 | -1 |
| 强烈支持 | +6 | +12 | -3 |
| 全力支持 | +10 | +20 | -5 |

### 9.4 关系结算范围

普通投票的关系结算以第三批主动申领氏族集合 `election.ClaimantClans` 为候选范围。

对于每一个实际投出有效支持票的氏族：

1. 与其支持的候选氏族增加关系。
2. 与所有其他主动申领候选氏族降低关系。
3. 排除与自身领袖的关系计算。
4. 弃权及0票不产生关系变化。

不限制其他候选氏族数量。不限制单次投票引起的负向关系变化总量。不因为候选人数较多而降低单个候选人的关系惩罚。

例如10个氏族主动申领封地，一个非申领氏族全力支持氏族A：

```text
氏族A：+20
氏族B：-5
氏族C：-5
氏族D：-5
氏族E：-5
氏族F：-5
氏族G：-5
氏族H：-5
氏族I：-5
氏族J：-5
```

如果投票氏族本身也是候选氏族，则排除与自身的关系修改，但仍对其他候选氏族执行反对关系惩罚。

### 9.5 国王选择未申领氏族

国王可以选择未申领氏族作为最终获封对象。该氏族不因此自动成为普通投票候选人。普通投票关系结算仍按照原有主动申领氏族集合执行。

不额外增加国王授予封地的关系奖励、国王推翻结果的关系惩罚等本体选举中没有明确规定的新规则。

### 9.6 关系执行

统一调用：

```csharp
ChangeRelationAction.ApplyRelationChangeBetweenHeroes(
    voter.Leader, candidate.Leader, relationChange, true);
```

保留原生Action处理的关系上限、事件及其他Mod兼容机制。不能直接修改原生关系存档。

同一对氏族可能因为双方各自的投票行为产生多次关系变化。应保持本体逐项结算语义，不擅自合并或去重有效的独立关系变化。

## 十、最终结算结果

新增运行时结算结果对象 `SettlementResolutionResult`，用于向Service传递已经计算完成的业务数据。

建议包含：

| 字段 | 含义 |
|---|---|
| Decision | 原生封地分配决议 |
| Election | 第三批选举结果 |
| RecommendedClan | 议会推荐氏族 |
| RecipientClan | 最终获封氏族 |
| RulingClan | 裁决王族 |
| OverrideInfluenceCost | 国王推翻费用 |
| InfluenceChanges | 各氏族实际影响力费用 |
| RelationChanges | 关系变化记录 |
| ResolutionReason | 裁决原因 |

上述结果仅用于当前运行时。不新增SaveableTypeDefiner注册，不新增业务存档字段。Model先计算完整结算结果，Service再根据结果执行实际操作。

## 十一、最终业务执行

### 11.1 接入第三批现有流程

当前第三批已经实现 `SettlementAllocationCoordinator.PrepareElection()`，并将计算结果保存到：

```csharp
Dictionary<SettlementClaimantDecision, SettlementElectionResult> _elections;
```

第四批在计算成功后，调用统一结算流程。

```text
PrepareElection()
    ↓
TryResolveElection()
    ↓
ResolutionModel
    ↓
ResolutionService
```

不得每次调用TryGetElection()时重新计算投票及国王裁决。

### 11.2 最终合法性检查

实际执行前确认：

- 原生决议仍然处于待处理列表中。
- 决议由Mod接管。
- 决议尚未完成或取消。
- 不存在尚未确认的玩家投票或国王裁决。
- 当前国王仍具有裁决资格。
- 最终获封氏族仍具有合法获封资格。
- 影响力费用可以正常支付。

不重复建立复杂的异常管理系统。

### 11.3 封地转移

直接复用原生公开方法：

```csharp
decision.ApplyChosenOutcome(chosenOutcome);
```

本体内部已经调用：

```csharp
ChangeOwnerOfSettlementAction.ApplyByKingDecision(
    recipientClan.Leader, decision.Settlement);
```

两种方式不得同时调用，避免重复触发封地易主。优先调用decision.ApplyChosenOutcome()。该方法会触发本体封地所有权变更事件。保持其他模块对封地易主事件的监听机制正常运行。

### 11.4 设置决议支持状态

参考本体 `GetSupportStatusOfDecisionOutcome()`，根据最终获封对象的支持率计算：

| 支持率 | 状态 |
|---|---|
| >55% | Majority |
| 45%～55% | Equal |
| <45% | Minority |

将结果写入 `decision.SupportStatusOfFinalDecision`。

使用Mod正式选举的实际支持率，不重新执行本体候选人胜率计算。没有有效投票时，暂使用Equal，避免将无人投票错误描述为议会反对。

### 11.5 执行顺序

参考本体KingdomElection.ApplyChosenOutcome()的实际顺序：

```text
执行前完成全部计算及检查
    ↓
封地所有权转移
    ↓
设置SupportStatusOfFinalDecision
    ↓
实际扣除影响力
    ↓
执行ApplySecondaryEffects
    ↓
修改氏族关系
    ↓
Kingdom.RemoveDecision()
    ↓
Kingdom.OnKingdomDecisionConcluded()
    ↓
CampaignEventDispatcher.OnKingdomDecisionConcluded()
    ↓
清理Mod申领状态及选举缓存
```

当前本体SettlementClaimantDecision.ApplySecondaryEffects()为空实现，可以通过原生API保留其调用语义。调用OnShowDecision()时保留本体允许执行的判断语义。

不得调用完整原生KingdomElection.ApplyChosenOutcome()，否则可能重复执行影响力及关系结算。

### 11.6 决议完成事件

复用本体：

```csharp
CampaignEventDispatcher.Instance.OnKingdomDecisionConcluded(
    decision, chosenOutcome, isPlayerInvolved);
```

chosenOutcome使用本体ClanAsDecisionOutcome对象，并正确设置获封氏族、Sponsor及有效支持者。

纯AI决议的isPlayerInvolved为false。后续玩家投票或玩家国王裁决时，根据实际参与情况设置。本体决议完成事件只能发布一次。

## 十二、运行时状态及重复执行防护

继续复用第三批选举结果缓存。新增必要的Campaign范围内执行保护，避免本体封地易主事件及其他回调导致同一决议重入。

要求：

- 国王裁决只执行一次。
- 每个决议只转移一次封地。
- 每项影响力费用只扣除一次。
- 每项预定关系变更只执行一次。
- 决议完成事件只触发一次。
- 决议完成或取消后清除运行时缓存。
- 不使用跨Campaign的全局可变状态。

必须考虑原生Action及事件监听器可能抛出异常。实际状态变更开始后，如果发生异常，不得在下一次Tick中自动重新执行整个结算流程。记录执行阶段及具体错误，避免重复扣费及重复易主。

按照AGENTS.md要求，不擅自实现自动回滚、补偿或全局业务冻结机制。本批次不新增持久化事务日志。

## 十三、玩家决议及接管控制

第三批已经提供 `election.RequiresPlayerVote`，第四批继续保留该机制。

如果玩家仍需正式投票，则只计算和保存当前运行时选举结果，不执行最终结算。如果国王为玩家，即使不存在普通投票等待，也不能自动替玩家完成国王裁决。

第五批再通过正式UI接入统一业务接口。

本批次仍然保持 `SETTLEMENT_ALLOCATION_PHASE_ONE_TEST` 控制正式接管，默认关闭。

可以通过受控测试验证纯AI王国的完整封地分配闭环。完整玩家交互及兼容性验证通过前，不默认开启正式接管。不建立独立的纯AI结算系统。

## 十四、日志及汉化

扩展现有SettlementAllocationDiagnostics。

| 场景 | 建议等级 |
|---|---|
| 国王裁决评分 | Debug |
| 议会推荐结果 | Info |
| 国王接受议会结果 | Info |
| 国王推翻议会结果 | Notice |
| 影响力费用明细 | Debug |
| 氏族关系变化 | Debug |
| 封地分配完成 | Notice |
| 结算条件不满足 | Warn |
| 结算执行失败 | Error |

中文日志示例：

```text
[封地分配] 瓦兰迪亚：肖农的议会推荐氏族为戴·科万，支持率62.5%。
[封地分配] 瓦兰迪亚：国王接受议会推荐，将肖农授予戴·科万。
[封地分配] 瓦兰迪亚：国王推翻议会推荐，将肖农授予戴·莫拉恩，额外支付影响力25。
[封地分配] 肖农分配完成，最终获封氏族为戴·莫拉恩。
```

上述为日志模板示例，不代表实际运行结果。

关系结算日志可以汇总每次选举的关系变化，并在Debug级别提供详细评分及变更明细。避免候选氏族较多时在屏幕上产生大量日志。

正常业务诊断仅在玩家所在王国内打印。使用英文基础文本、本地化Key及中文翻译，不在C#中直接硬编码中文。遵循AGENTS.md规定的文件级及函数级注释要求。

## 十五、验收标准

| 编号 | 验收内容 |
|---|---|
| T01 | ModifiedPolitics编译通过 |
| T02 | Model、Coordinator、Service职责清晰 |
| T03 | 复用本体获封合理性及国王支持意愿计算 |
| T04 | 国王可以从全部合法氏族中选择 |
| T05 | 不限制候选氏族数量 |
| T06 | 国王可以授予未主动申领氏族 |
| T07 | 唯一最高票推荐正确处理 |
| T08 | 最高票并列正确处理 |
| T09 | 无人申领及零票正确处理 |
| T10 | 国王推翻费用复用本体Model |
| T11 | 正确应用国王普通投票与推翻费用 |
| T12 | 支持获封氏族支付全部费用 |
| T13 | 支持未获封氏族支付一半费用 |
| T14 | GoodNatured特长免除未获封费用 |
| T15 | FlexibleEthics费用修正正常 |
| T16 | 弃权及0票不扣除影响力 |
| T17 | 支持候选人正确增加关系 |
| T18 | 对全部其他申领候选人正确降低关系 |
| T19 | 候选人数超过2时正向关系倍率正确 |
| T20 | 斯特吉亚文化关系惩罚修正正常 |
| T21 | AI与玩家适用相同关系结算规则 |
| T22 | 不修改氏族与自身的关系 |
| T23 | 封地所有权正确转移 |
| T24 | 原生封地易主事件正常触发 |
| T25 | 原生决议完成事件正确触发且仅一次 |
| T26 | 结算后清理申领状态及选举缓存 |
| T27 | 不重复转移封地、扣费及结算关系 |
| T28 | 等待玩家操作的决议不会提前结算 |
| T29 | 不影响其他类型王国决议 |
| T30 | 不新增业务存档结构 |
| T31 | 接管默认关闭时保持本体行为 |
| T32 | 日志、汉化及注释符合AGENTS.md |

验收结果必须根据实际情况标记PASS、FAIL或BLOCKED。编译成功不能替代游戏运行及存档兼容性验证。

## 十六、施工交付要求

完成后：

1. 给出实际新增及修改文件列表。
2. 说明本体公式及API的具体复用情况。
3. 说明国王裁决、影响力费用及关系计算方式。
4. 说明完整结算调用链及执行顺序。
5. 检查git diff。
6. 汇报实际编译及测试结果。
7. 报告未验证事项、兼容性风险及方案差异。
8. 不自动部署，不自动提交Commit。

第四批完成后，纯AI王国应当能够在Mod接管模式下完成从封地分配决议创建、申领、投票、国王裁决到最终结算的完整流程。第五批只负责接入玩家正式投票及国王裁决界面，并完成整体联调。

---

## 附：第四批本体复用情况汇总

| 功能 | 实现方式 |
|---|---|
| 获封合理性 | 直接调用本体API |
| 国王支持意愿 | 直接调用本体API |
| AI国王裁决 | 沿用本体公式，扩大候选范围 |
| 国王推翻费用 | 直接调用本体Model |
| 普通投票费用 | 沿用本体规则及费用API |
| 关系计算 | 沿用本体公式，取消玩家身份限制 |
| 反对关系惩罚 | 保留全部其他候选人 |
| 封地转移 | 直接调用本体API |
| 影响力扣除 | 直接调用本体Action |
| 关系修改 | 直接调用本体Action |
| 存档机制 | 保持不变 |

本版未主动修改任何已有本体政治计算公式。尚未明确的规则暂按保留本体玩家评分加成、归一化推翻费用处理。同票、零票和结算异常处理属于补充设计，需要Codex施工时重点验证。
