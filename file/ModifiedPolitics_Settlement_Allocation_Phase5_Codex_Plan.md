# ModifiedPolitics 封地分配第五阶段：关系结算与最终执行

> Codex 施工方案（最终设计，含最新补充：禁止魅力、性格等关系修正）
>
> 仓库：`GuihuaZhou/bannerlord`；基线分支 `main`；已读取的最新提交 `57dac3ed7c6ac327f1966257580ef74e8f971dca`（`feat(ModifiedPolitics): implement royal rulings for settlement allocation`）。本方案不是代码补丁，不表示已经编译或运行游戏。

## 0. 任务与范围

在已完成的前三阶段与第四阶段基础上，调整第五阶段封地分配的关系结算：

1. 普通投票产生固定档位的关系变化，降低正向收益、提高负面惩罚，取消候选人数正向翻倍。
2. 增加君主授予封地的感激收益、受封氏族支持者的收益、推翻议会时落选者支持者的惩罚。
3. 同一决议中，对同一无序领袖对的全部贡献先相加，再限制在 `[-15,+10]`，只执行一次关系修改。
4. 禁止本体魅力、性格、技能、文化等额外关系修正；实际基础关系值始终在 `[-100,+100]`。关系档位采用标准承诺影响力，而非折扣报价或结算扣费，以保证固定数值不被魅力技能间接改变。
5. 保留现有影响力扣除、封地归属、决议事件、玩家裁决界面及阶段1–4的政策模型。此次不重新设计影响力结算。

用户最后补充优先于此前保留技能折扣和斯特吉亚文化关系修正的建议。这里将“等修正”解释为本阶段关系公式不叠加任何技能、性格或文化修正；包括不使用 FlexibleEthics 折扣计算关系基数、不使用 SturgianDecisionPenaltyFeat。影响力费用中的全部现有技能及政策折扣保持不变；也不修改本体的关系显示、其他王国决议及其他全局关系计算。

**不允许**：新建存档字段/SaveId、维护持久关系账本、修改全局 `DefaultDiplomacyModel`、新增全局 Harmony 补丁、修改已有非封地决议关系普适化补丁、改变 AI 决策或收费规则、直接写原始关系容器绕过本体事件、提交/推送/部署（未得到授权）。

## 1. 施工前检查

在 Windows 本地仓库 `D:\workspace\bannerlord` 执行：

```powershell
Set-Location D:\workspace\bannerlord
git rev-parse --show-toplevel
git branch --show-current
git rev-parse HEAD
git status --short
git log -1 --oneline
Get-Content AGENTS.md
```

读取目标目录实际存在的其他 `AGENTS.md`。本方案核查时仓库根 AGENTS.md 存在，之前查询的 `ModifiedPolitics/AGENTS.md` 与内层 AGENTS.md 未找到；施工时重新确认。当前代码、实际 DLL、用户最终指示优先于旧方案和提交标题。若 HEAD 已推进，比较目标代码，按真实接口适配，不能重置或覆盖用户的变更。

```powershell
rg -n 'CalculateRelations|SettlementResolutionResult|plan\.Relations|MP_ResolutionRelation|IsOverride' ModifiedPolitics
rg -n 'GetEffectiveRelationChange|GetHeroesForEffectiveRelation|SetRelationBetweenHeroes|GetHeroRelation|ApplyInternalBySet|SetPersonalRelation' code
rg -n 'OnHeroRelationChanged|OnSettlementOwnerChanged|OnKingdomDecisionConcluded' ModifiedPolitics ModifiedArmy ModifiedDiplomacy
Get-ChildItem ModifiedPolitics/tests
```

本地反编译核查：`ChangeRelationAction`、`CharacterRelationManager`、`DefaultDiplomacyModel`、`DiplomacyModel`、`Hero.SetPersonalRelation`、底层关系容器、`CampaignEventDispatcher.OnHeroRelationChanged`。若本地 DLL 与仓库反编译不同，以实际 DLL 为准，重点证明绝对值 setter 不再通过 `GetEffectiveRelationChange`，仍触发关系事件，原始关系读取不包含性格显示修正。不要仅凭 API 名称推断。禁止为规避本体差异直接写私有字段。

## 2. 当前代码事实与变更位置

以下路径相对于 `ModifiedPolitics/ModifiedPolitics/`，行号基于上面已核查的提交；新 HEAD 下重新定位。

| 路径/成员 | 当前行为 | 本阶段工作 |
|---|---|---|
| `SettlementAllocation/Models/SettlementResolutionModel.cs` L49–82 `Calculate` | 选择第四阶段合法授予对象，构建普通扣费及推翻费用，最后调用 `CalculateRelations(election,evaluation.Votes)` | 在确定最终对象之后调用新关系模型，传入君主、最终对象、选定 `IsOverride`；保持扣费等逻辑 |
| 同文件 L91–155 `Evaluate` | 验证投票唯一性与合法性；只保留有效正权重票；计算标准投入、最高票、费用 | 原样保留；复用其验证后的 `Votes` |
| 同文件 L228–238 `GetOrdinaryCost` | 单投票资格者0；最终受封者支持票全额；其他票半额，GoodNatured 可免 | 不改 |
| 同文件 L240–263 `CalculateRelations` | 每张票针对每位申请者，正面2或4倍，负面1倍，使用实际支持报价、文化修正；不合并对称领袖对 | 删除旧逻辑，替换为新计算 |
| `SettlementAllocation/Models/SettlementOverrideCostModel.cs` | 标准投入、推翻费用、AI1200与25%等约束 | 仅复用 `Investment(int)` 或固定档位映射，不改模型 |
| `SettlementAllocation/Domain/SettlementRulingEvaluation.cs` | `Selected.IsOverride` 表示非最高票的实际推翻，和收费是否为0无关 | 作为君主惩罚的唯一裁决依据 |
| `SettlementAllocation/Domain/SettlementElectionResult.cs` | `ClaimantClans`、`EligibleVoters`、`HighestVoteClans`、`Votes`、`PreparedRuler` 等只读快照 | 不改存档，不再计算投票 |
| `SettlementAllocation/Domain/SettlementResolutionResult.cs` L14,28,43 | `Relations` 为 `(Hero Voter, Hero Candidate,int Delta)` 列表 | 建议替换成语义清晰的只读领袖对结果类型（或保留兼容接口并更新调用者）；不得保留两套关系计划 |
| `SettlementAllocation/Services/SettlementResolutionService.cs` L50–52 | 遍历 `plan.Relations`，调用 `ApplyRelationChangeBetweenHeroes` | 换成明确无额外修正的本体绝对值 setter，按实时基础关系裁剪 |
| `SettlementAllocation/Diagnostics/SettlementAllocationDiagnostics.cs` L251–258 | 记录计划关系变化，限定玩家王国 | 修改为合并后的关系对、来源分项、请求变化与实际变化 |
| `ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml` | 现有 `MP_ResolutionRelation` 等翻译 | 按新增日志更新汉化，校验占位符 |
| `SettlementAllocation/Coordinators/SettlementAllocationCoordinator.cs` | 已有快照、确认、执行前检查及防重入/防重复写入 | 不改变第四阶段 UI 与状态机，仅必要时加关系写入前校验 |
| `ClanRelations/Patches/KingdomElectionRelationPatch.cs` | 对原生其他王国决议解除玩家专属限制 | 不修改；验证自定义封地分配未同时走原生关系结算 |

主要新增文件建议：

```text
ModifiedPolitics/
  ModifiedPolitics/
    SettlementAllocation/
      Models/SettlementRelationModel.cs
      Domain/SettlementRelationChange.cs        # 若使用明确的不可变 DTO
      Models/SettlementResolutionModel.cs      # 接入
      Domain/SettlementResolutionResult.cs     # 计划契约
      Services/SettlementResolutionService.cs  # 执行（可提取私有 helper）
      Diagnostics/SettlementAllocationDiagnostics.cs
    ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml
  tests/Test-SettlementRelations.ps1            # 新增
```

只在确有必要时调整其他文件。模型只计算，不修改游戏状态；Service 是实际写入者；Diagnostics 不重复进行计算或写入。

## 3. 普通投票关系公式（最终）

### 3.1 固定档位

对于已经验证的有效票（`VoteWeight` 1、2、3），标准政治投入 `N(w)` 为：

| VoteWeight | 标准投入 | B=N/20 | 支持对象关系 | 每个其他申请者关系 |
|---:|---:|---:|---:|---:|
| 0 | 0 | 0 | 0 | 0 |
| 1 | 20 | 1 | +2 | -3 |
| 2 | 60 | 3 | +6 | -9 |
| 3 | 100 | 5 | +10 | -15 |

```text
B = N(w) / 20                  // 整数，标准投入映射为 0/20/60/100
ordinary(voter, candidate) = candidate == vote.Target ? 2*B : -3*B
```

- 只对有效正权重票计算，弃权/零权重申请不产生普通投票关系。
- 候选对象范围严格使用 `election.ClaimantClans`，包括零权重申请者；不是 `EligibleClans`、所有投票者或者所有王国氏族。
- 遍历每个有效投票者和所有实际申请者。跳过同一领袖（包括自投）。
- 申请人投给自己时，不会给自己增加关系；对每个其他申请人仍计算负面贡献。
- 不区分玩家、AI、君主或其他氏族，使用同一公式。
- 普通关系与最终受封结果、实际扣费、是否推翻议会无关。
- 取消旧 `ClaimantClans.Count > 2 ? 4 : 2`。
- 不调用 `GetInfluenceCostOfSupport` 获取关系基数；它仅在原有收费逻辑中继续使用。不读取魅力、荣誉、勇敢、仁慈、算计等特质；不加 SturgianDecisionPenaltyFeat。
- 不把弃权者当作其他候选人的反对者。

两申请人均全力支持自己时，独立贡献为 -15 与 -15，合并 -30，再限制为 -15；不得只取一次投票、平均或者覆盖其中一次贡献。

## 4. 君主裁决关系公式（最终）

### 4.1 受封氏族感激

```text
G = 城镇 ? 10 : 城堡 ? 5 : 非法输入
if recipient != ruler:
    add(ruler.Leader, recipient.Leader, grant=G)
```

城镇 +10，城堡 +5。不看受封者是否投票、是否获议会多数、封地价值、推翻费用、原有关系或政治倾向。授予统治氏族自身无自身收益，无人申请的自动归君主场景无感激收益。不对绑定村庄分别结算。

### 4.2 支持最终受封氏族的其他氏族

任何合法裁决（遵从议会、推翻议会）均执行，对投给最终受封者的每个其他有效投票氏族：

```text
if voter != ruler && voter != recipient && vote.Target == recipient:
    add(ruler.Leader, voter.Leader, royal = (城镇 ? 2 : 1) * B)
```

| 标准投票投入 | 城镇 | 城堡 |
|---:|---:|---:|
| 20 | +2 | +1 |
| 60 | +6 | +3 |
| 100 | +10 | +5 |

君主自身跳过；受封者只享受固定受封感激，不额外再加支持者收益。此规则并不消除该氏族在普通投票中与君主产生的其他独立贡献。

若统治氏族自己获封，支持统治氏族的其他氏族仍获得上述君主支持者收益：其投票立场得到君主认可，普通投票收益与此项合并并受总上限约束，不为君主自身生成关系。此为对用户“支持这个氏族的其他氏族也要增加”的直接实现解释。

### 4.3 推翻议会的落选方惩罚

只在 `selected.IsOverride == true` 时执行。对每个投给其他申请者的有效投票氏族（包括落选候选人自己的票）：

```text
if isOverride && voter != ruler && vote.Target != recipient:
    add(ruler.Leader, voter.Leader, royal = -B)
```

| 标准投票投入 | 遵从议会 | 推翻议会 |
|---:|---:|---:|
| 20 | 0 | -1 |
| 60 | 0 | -3 |
| 100 | 0 | -5 |

不按封地类型改变负向系数。不因推翻费用减免或为0取消惩罚。国王未申请且弃权时仍有裁决关系；不能把国王是否投票作为裁决关系的前置条件。

当前阶段2–3保证申请者自投或零票，非申请者才对外投票。因此合法受封者不会给落选者投有效票。建议在新模型中统一跳过 `voter == recipient` 的君主支持/惩罚贡献（受封者只领感激），不为非法票据额外定义奖励。任何异常票由现有投票验证路径拒绝，不默默补票。

### 4.4 何为推翻议会

直接使用第四阶段选定行 `SettlementRulingEvaluation.IsOverride`，不要二次选择推荐对象。

| 场景 | IsOverride | 额外惩罚 |
|---|---|---|
| 最高票唯一，选其 | false | 无 |
| 最高票并列，选任一最高票 | false | 无 |
| 有有效票，选择非最高票（含零票者） | true | 有 |
| 非最高票投入更多，实际推翻费为0 | true | 有 |
| 有申请但无人有效投票 | false | 无；非君主受封有感激 |
| 无任何申请，统治氏族兜底 | false | 无 |

`RecommendedClan` 在并列时可能为空，不用它单独判断。禁止以 `OverrideCost > 0`、票率过半、`recipient != Recommended` 或 AI 是否有能力支付代替 `IsOverride`。

## 5. 合并及双重范围限制

### 5.1 同一对领袖的关系贡献

以无序的真实领袖对象对为键，而非有序 `(voter,candidate)`，也不是氏族名称。对每一对领袖分别累计三种贡献：

```text
ordinarySum = 所有普通投票贡献之和
royalSum    = 君主对支持者的奖励与对落选方的惩罚之和
grantSum    = 受封感激
rawDelta    = ordinarySum + royalSum + grantSum
plannedDelta = clamp(rawDelta,-15,+10)
```

用 `long` 累积（或 checked 整数），最后安全转 int。不得逐条提前截断：例如 -30 + 10 应得到 -15，而非先截断 -15 再加10 得到 -5；+20-15 应得到 +5，而非先截断10得到 -5。合计为0时不调用本体关系接口。可保留零项用于诊断，但不进入实际执行列表。

应使用统一的稳定对规范化方法（Hero 对象身份，排序使用可验证的唯一 StringId/本体 ID，使用 ordinal；若发生 ID 冲突应显式拒绝或采用正确的身份键，不能按名称合并）。或者使用支持交换等价的自定义比较器并在输出阶段排序。无序键 `(A,B)` 与 `(B,A)` 必须相同。领袖相同不生成关系，禁止 `(hero,hero)`。输出稳定顺序用于测试及日志，但不改变投票顺序。

建议数据结构：

```csharp
// 仅示意，按实际项目习惯命名。不可序列化，不设静态 mutable 容器。
internal sealed class SettlementRelationChange
{
    internal Hero First { get; }
    internal Hero Second { get; }
    internal long Ordinary { get; }
    internal long Royal { get; }
    internal long Grant { get; }
    internal long RawDelta { get; }
    internal int Delta { get; } // 限制为 [-15,10]
}
```

`SettlementResolutionResult.Relations` 只保存一次合并结果的只读快照（`Array.AsReadOnly` 等，按现有代码风格），不暴露可变集合。该快照与原投票、扣费、选定对象一起只用于当前决议，不写存档。

### 5.2 关系值范围

执行时（不是模型评分/预览时）读取本体当前原始关系值 `R_before`：

```text
R_after = clamp(R_before + plannedDelta,-100,+100)
actualDelta = R_after - R_before
```

例如原关系98、计划+10：最终100，实际+2；原关系-96、计划-15：最终-100，实际-4。达到上限或下限且无实际变化时，不调用 setter，不产生额外关系事件。不得为了制造完整 +10 或 -15 而越过 ±100，也不得把计划变化量当成实际变化量。单次限制针对本功能对每一对领袖的结算贡献，不篡改其他系统之前或之后发生的独立关系事件。

## 6. 禁止本体额外关系修正：执行实现

### 6.1 已确认的本体调用路径

仓库反编译 `code/ChangeRelationAction.cs`：

- L8–19 `ApplyInternal`：首先调用 `Campaign.Current.Models.DiplomacyModel.GetEffectiveRelationChange`，随后规范化关系主体、读取原始关系、累加并限制 [-100,100]、写入并分发 `OnHeroRelationChanged`。
- L47–49 `ApplyRelationChangeBetweenHeroes`：走 `ApplyInternal`，不适合本阶段的固定变化量。
- L21–33 `ApplyInternalBySet`：先 `GetHeroesForEffectiveRelation`，再读 `CharacterRelationManager.GetHeroRelation`，按指定绝对值计算变化、`hero.SetPersonalRelation`、发出 `OnHeroRelationChanged`；没有调用 `GetEffectiveRelationChange`，也没有自身范围裁剪，因此调用方必须裁剪。
- L59–61 `SetRelationBetweenHeroes(hero,other,newRelation,showQuickNotification)`：走 `ApplyInternalBySet`。

`code/DefaultDiplomacyModel.cs` L199–246 `GetEffectiveRelationChange` 对正向变化存在魅力技能、异性/同性 perk、仁慈、荣誉等修正；AI/AI 甚至随机选择用哪位英雄的魅力。该路径可能把 +10 放大，违反最终规则。不能调用该函数做预测再补偿，亦不能先 Apply 再 Set（两次写入、两次事件、先超限后纠正）。

`DefaultDiplomacyModel.GetHeroesForEffectiveRelation` L1070–1079 会将一般氏族成员映射至领袖，当前输入已为领袖，通常映射仍为原领袖对；施工时须核实本地 DLL 和当前激活的 DiplomacyModel。`CharacterRelationManager.GetHeroRelation` 读取存储的基础关系；不要用 `Hero.GetRelation`、`FactionManager.GetRelationBetweenClans` 或 `DefaultDiplomacyModel.GetRelation` 作绝对值基准，这些可能包含显示或计算修正。

### 6.2 推荐执行方式

保持 `SettlementResolutionService.Execute()` 既有写入顺序和 `beginWrites` 防重放契约。关系阶段替换为一次绝对值 setter；以下为伪代码（施工时核对 namespace 与真实 API）。

```csharp
foreach (var change in plan.Relations)
{
    // 读取本体原始值，必须与 setter 最终实际写入的对象一致。
    var first = change.First;
    var second = change.Second;
    // 校验对象仍然合法，并确认有效关系对没有改变；见 6.3。
    Campaign.Current.Models.DiplomacyModel.GetHeroesForEffectiveRelation(
        first, second, out var effectiveFirst, out var effectiveSecond);
    EnsureExpectedEffectivePair(first, second, effectiveFirst, effectiveSecond);
    int before = CharacterRelationManager.GetHeroRelation(effectiveFirst, effectiveSecond);
    int after = Math.Max(-100, Math.Min(100, before + change.Delta));
    int actual = after - before;
    if (actual == 0)
        continue;
    ChangeRelationAction.SetRelationBetweenHeroes(first, second, after, true);
    // 可记录实际请求及只读核对；不再调用 ApplyRelationChangeBetweenHeroes。
}
```

`EnsureExpectedEffectivePair` 是拟实现的局部校验，不是声称本体存在的 API。不要直接写 `CharacterRelationManager.SetHeroRelation`，不要改变 `Hero.SetPersonalRelation` 或发出自造事件。原生 Set 已负责关系通知和事件；禁止手工重复触发。

本体绝对值 setter 的参数是目标绝对关系值，绝不是 delta。对于变化前基础值已经越界等异常数据，先进入明确的现有错误路径，禁止借本功能隐式修复全局关系账本。

### 6.3 写入时对象有效性与失败行为

- 模型准备时验证需要的领袖引用、氏族归属及非自身关系；使用现有资格与快照机制，不自行重算选举。
- 在现有 `beginWrites` 之前核实计划中的关系对仍合法、有效映射是期望的无序对（两边非空且不同）；没有映射异常时不增加多余的查询或状态。若有效映射指向其他人，必须明确记录/拒绝，不可静默把关系加给别人或产生重复有效对。
- 封地转移和影响力扣除可能触发外部事件，故每次实际写入前读取实时原始关系、再次核对关系对象/映射。如领袖在执行中死亡/更换或本体回调抛异常，保持现有 Service `stage=Relations` 的错误路径及防重复执行机制，不重放已完成的转移/扣费/关系；不发明回滚、补偿、重试或强制补写。对于确实存在的特殊回调风险，记录可复现证据并单独报告。
- 在真实 DLL 上验证 Set 的 `OnHeroRelationChanged` delta 是实际变化量而不是计划变化量；允许监听者之后独立产生其他变化，但不能用第二次 Set 强制覆盖它们。发现兼容性问题则报告，不偷偷使用全局 patch。
- 由于固定范围要求，所有此功能的关系写入必须通过同一个明确的 setter 路径；检查 `rg` 结果避免仍有旧调用造成双写。

## 7. 接入模型的施工步骤

1. 新建 `SettlementRelationModel`，用 `SettlementOverrideCostModel.Investment(weight)` 得到标准档位（先确认其非法输入行为）。可以提供 `Basis(int weight)`、`VoteDelta(int weight, bool supports)`、`RoyalSupportDelta(int weight, bool town)`、`RoyalOppositionDelta(int weight)`、`ClampDelta(long)`、`ClampTarget(int current,int delta)` 等可纯函数测试的方法，不必把每个算术操作过度拆分。
2. 实现无序领袖对累加器，保留普通/裁决/感激三项与最终合并变化；严禁读写游戏关系。优先采用能测试的纯逻辑接口和薄游戏对象适配器，而不是在测试中启动整个 Campaign。
3. 实现建议入口：

```csharp
internal static IReadOnlyList<SettlementRelationChange> Calculate(
    SettlementElectionResult election,
    IReadOnlyList<ClanVote> validVotes,
    Clan ruler,
    Clan recipient,
    bool isOverride)
```

实际方法签名可调整，但语义一致。`election.Decision.Settlement.IsTown/IsCastle` 获取类型；不以经济价值判断。`validVotes` 必须来自现有 `Evaluate` 的返回值，不把 `election.Votes` 未验证记录重新加入。不得额外收费、抽随机数、触发 UI 或调用王国行动。

4. `SettlementResolutionModel.Calculate` 只在已选定合法行后创建关系计划：

```csharp
var relations = SettlementRelationModel.Calculate(election, evaluation.Votes,
    ruler, selected.Candidate, selected.IsOverride);
// 其他参数原样传递给 SettlementResolutionResult。
```

删除旧 `CalculateRelations`，或只保留必要的无逻辑兼容适配器（通常无必要）；不得继续并行使用旧公式。清理不再使用的 `using`，但不要删除 `GetOrdinaryCost` 使用的 `DefaultPerks` 等引用。

5. `SettlementResolutionResult` 只读保存新结果；同步所有消费者，包括诊断和 Service。`Preview` 仍只返回费用/裁决行，不生成、执行或显示未经要求的额外关系效果；玩家确认和自动裁决进入同一个最终计划构建入口。
6. Service 按第6节实施；保留 `decision.OnShowDecision()`、`beginWrites()`、`ApplyByKingDecision`、`SupportStatusOfFinalDecision`、`ChangeClanInfluenceAction`、移除决议及双方完成事件的顺序。不要为了计算关系而提前转移封地或扣费。
7. 保留第四阶段的 `PreparedRuler`、快照更新、费用报价一致性检查、`IsKingsVoteAllowed`、1200/25% AI 限制、玩家无这两个限制以及无人申请归君主规则。不影响本体 `KingdomElectionRelationPatch` 的普通决议普适化。

## 8. 日志与汉化

复用 `SettlementAllocationDiagnostics` 和 `IsPlayerKingdom`；玩家没有王国时不打印本功能详细日志。不得对预览、每帧、每位候选人反复打印同一关系计划。现有 `ResolutionPlanned` 在实际提交执行前记录一次，`ResolutionCompleted` 在成功结束后记录。

建议将原 `MP_ResolutionRelation` 的措辞从 voter/candidate 改成无序领袖对的语义（若 ID 复用，核对所有引用及占位符；也可新增明确 ID 并清理不再使用的旧键）：

```text
[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {FIRST} and {SECOND}, vote={VOTE}, ruling={RULING}, grant={GRANT}, raw={RAW}, planned={PLANNED}.
[封地分配] {KINGDOM} / {SETTLEMENT}：{FIRST}与{SECOND}，投票关系={VOTE}，裁决关系={RULING}，受封关系={GRANT}，累计={RAW}，计划变化={PLANNED}。
```

实际执行阶段可增加一个 FileDebug（仅执行一次且同一对最多一条）：

```text
[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {FIRST} and {SECOND}, before={BEFORE}, planned={PLANNED}, applied={APPLIED}, target={AFTER}.
[封地分配] {KINGDOM} / {SETTLEMENT}：{FIRST}与{SECOND}，原关系={BEFORE}，计划变化={PLANNED}，实际变化={APPLIED}，目标关系={AFTER}。
```

计划日志明确不是实际变动；例如初始98、计划10、实际2、目标100。零贡献或已触及关系边界时不发实际关系通知；可用聚合统计记录跳过数量，不为每个零项输出日志。不要为每个来源重复打印一组变化。若现有日志已有足够上下文，避免冗余。

英文源文本、中文翻译、占位符集合一致；显示名称优先，内部 ID 仅作次要调试字段。异常继续走 `ResolutionFailed`/`ResolutionRejected`，用可行动原因（如 `InvalidRelationPair`、`RelationIdentityChanged`）而不是未解释的 ID。禁止打印整个王国无关关系或新增屏幕刷屏。

## 9. 数值验收样例

以下数值是关系计划贡献；基础关系假设0，所有票合法，关系无额外修正。设 A 是国王且未申请、未投有效票，申请者 B/C/D，其他氏族 E/F/G/H。B、E各100投B，C、F各60投C，D、G各20投D，H弃权。议会票数 B=6、C=4、D=2。

### 9.1 国王授予城镇给 C（推翻议会）

| 无序对 | 普通 | 裁决 | 感激 | 原始合计 | 计划变化 |
|---|---:|---:|---:|---:|---:|
| A-B | 0 | -5 | 0 | -5 | -5 |
| A-C | 0 | 0 | 10 | 10 | 10 |
| A-D | 0 | -1 | 0 | -1 | -1 |
| A-E | 0 | -5 | 0 | -5 | -5 |
| A-F | 0 | 6 | 0 | 6 | 6 |
| A-G | 0 | -1 | 0 | -1 | -1 |
| A-H | 0 | 0 | 0 | 0 | 0（不写） |
| B-C | -24 | 0 | 0 | -24 | -15 |
| B-D | -18 | 0 | 0 | -18 | -15 |
| C-D | -12 | 0 | 0 | -12 | -12 |
| B-E | 10 | 0 | 0 | 10 | 10 |
| C-E | -15 | 0 | 0 | -15 | -15 |
| D-E | -15 | 0 | 0 | -15 | -15 |
| B-F | -9 | 0 | 0 | -9 | -9 |
| C-F | 6 | 0 | 0 | 6 | 6 |
| D-F | -9 | 0 | 0 | -9 | -9 |
| B-G | -3 | 0 | 0 | -3 | -3 |
| C-G | -3 | 0 | 0 | -3 | -3 |
| D-G | 2 | 0 | 0 | 2 | 2 |

其他无序对无贡献。非零关系对共18；每对最多一次实际写入。

### 9.2 国王遵从议会、授予城镇给 B

国王关系：A-B +10（受封）、A-E +10（全力支持者）；A-C/A-D/A-F/A-G/A-H均0。普通投票的 B-C 等关系与 9.1 完全相同。城堡则 A-B +5、A-E +5。

### 9.3 国王授予城堡给 C（推翻）

A-B -5、A-C +5、A-D -1、A-E -5、A-F +3、A-G -1、A-H 0。其他普通关系保持不变。

### 9.4 国王申请并授予自身

A/B/C 申请，A 自投100，B 自投100，C 自投60，E 支持A 100，F 支持B 100。B 最高票（若 A 与 B 同票，应视为并列正常裁决；此处另加 G 支持B 20，使 B=7、A=6、C=2）。国王选择A，城镇、推翻。

- A-B：普通 -15-15=-30，裁决 -5，最终 -15。
- A-C：普通 -15-9=-24，裁决 -3，最终 -15。
- A-E：普通 +10，裁决 +10，最终 +10。
- A-F：普通 -15，裁决 -5，最终 -15。
- A-G：普通 -3，裁决 -1，最终 -4。
- 不产生 A-A 关系，也没有受封感激。

### 9.5 国王申请却授予其他氏族

A、B 均自投100，E 投B 100，最终授予 B 城镇（议会最高票，非推翻）。A-B 普通 -30，加受封感激10，原始 -20，最终 -15。A-E 普通 -15（E 未支持国王候选），裁决 +10，最终 -5。该结果说明政治对立与受封感激可相互抵消，但授予封地并不保证最终净关系一定上升；各分项正向收益已完整计入，保留用户已接受的合并规则。

### 9.6 无票与无人申请

- A、B 为申请者但均零有效票，最终授予B城镇：仅 A-B +10；城堡 +5。
- 仅 B 申请且零有效票：同上，君主未申请不影响感激收益。
- 无申请：最终归 A，关系计划为空，费用不变。
- A 是唯一申请者、E 全力支持A：普通 A-E +10，君主城镇支持收益 +10，最终 +10；无任何自身收益。

### 9.7 实际值边界

| 初始基础关系 | 合并计划 | 目标 | 实际变化 |
|---:|---:|---:|---:|
| 0 | +10 | 10 | +10 |
| 0 | -15 | -15 | -15 |
| 98 | +10 | 100 | +2 |
| -96 | -15 | -100 | -4 |
| 100 | +10 | 100 | 0，不写 |
| -100 | -15 | -100 | 0，不写 |
| 100 | -15 | 85 | -15 |
| -100 | +10 | -90 | +10 |

## 10. 测试与验收

参照仓库 `ModifiedPolitics/tests/Test-SettlementCooperation.ps1` 与 `Test-SettlementRuling.ps1` 的 PowerShell 7 + 反射测试风格。在本地编译后执行，不新增无必要测试框架依赖。优先针对实际生产纯逻辑方法测试，不能只用测试脚本重复公式自证正确。若使用未初始化本体对象作为身份 token，不访问其尚未初始化的 Leader/StringId 等属性；对纯合并算法可设计可注入的身份/排序策略，运行时适配另行验证。

### 10.1 公式和聚合单元测试矩阵

| ID | 验证点 | 预期 |
|---|---|---|
| R01 | w=0/1/2/3 | B=0/1/3/5 |
| R02 | 三种正向普通档位 | 2/6/10 |
| R03 | 三种负向普通档位 | -3/-9/-15 |
| R04 | 1、2、3、5名申请者 | 同一票正向不变 |
| R05 | 实际报价 100 与80，同档 | 关系一致 |
| R06 | 玩家与AI相同档位 | 关系一致 |
| R07 | 文化/性格/魅力不同 | 关系计划完全一致 |
| R08 | 弃权 | 不产生投票或君主支持/反对关系 |
| R09 | 零票申请者 | 可成为被其他票反对的申请者 |
| R10 | 非申请者 | 不被普通投票循环当作候选人 |
| R11 | 自投 | 无自身关系，但对其他申请人惩罚 |
| R12 | A-B、B-A 两笔负值 | 无序合并；-30限制-15 |
| R13 | 两个相同姓名的不同领袖 | 不混并 |
| R14 | 相同对重复多个来源 | 三项累计，一条输出 |
| R15 | +20-15 | +5，不逐条裁剪 |
| R16 | -30+10 | -15，不逐条裁剪 |
| R17 | +10-10 | 0，不写入 |
| R18 | 重新排列输入 | 同样的合并值和稳定输出顺序 |
| R19 | 城镇受封感激 | +10 |
| R20 | 城堡受封感激 | +5 |
| R21 | 城镇支持者各档 | 2/6/10 |
| R22 | 城堡支持者各档 | 1/3/5 |
| R23 | 受封者自身有效票 | 仅固定感激，不叠加支持者奖励 |
| R24 | 君主自身投票 | 无自身裁决关系 |
| R25 | 遵从议会、其他方投票 | 无额外惩罚 |
| R26 | 推翻议会、其他方投票 | -1/-3/-5 |
| R27 | 最高票并列，任选其一 | 无推翻惩罚 |
| R28 | 最高票并列，选择外部申请者 | 有推翻惩罚 |
| R29 | 选择非最高票但推翻费为0 | 有推翻惩罚 |
| R30 | 无票、有申请、他人受封 | 只有感激 |
| R31 | 无申请归君主 | 空关系计划 |
| R32 | 统治氏族自身受封 | 无自身感激，支持者照常奖励 |
| R33 | 国王未参与投票 | 裁决关系正常 |
| R34 | 国王也是申请者 | 普通与裁决合并，见9.4/9.5 |
| R35 | 9.1完整样例 | 18个非零领袖对，表内所有数值一致 |
| R36 | 城堡推翻完整样例 | 9.3一致 |
| R37 | 初始98，计划+10 | 目标100，实际+2 |
| R38 | 初始-96，计划-15 | 目标-100，实际-4 |
| R39 | 到达边界后向外变化 | 不写、不触发事件 |
| R40 | 到达边界后向内变化 | 正常变动 |
| R41 | 非法权重/重复投票/无效目标 | 现有验证拒绝，不产生关系计划 |
| R42 | 同一领袖对两边引用相同 | 不生成自关系 |
| R43 | 大量来源累加 | 不溢出、不越界 |
| R44 | 空关系集合 | 成功走现有结算，不额外修改关系 |
| R45 | 未完成玩家投票快照 | 不生成最终执行计划 |

### 10.2 本体 API/游戏集成门禁

以下需要实际 Bannerlord DLL、Campaign 或真实游戏存档，纯数值测试不能替代。

| ID | 验证点 | 预期 |
|---|---|---|
| I01 | 真实 DLL setter 的调用链 | 不经过 GetEffectiveRelationChange，保留事件 |
| I02 | 高魅力玩家领袖、不同性格 | 从基础关系0开始，计划+10实际+10，无放大 |
| I03 | 高魅力 AI/AI、不同仁慈荣誉等 | 固定数值、无因技能随机选择而放大 |
| I04 | 斯特吉亚文化及 FlexibleEthics | 关系固定；原影响力报价/扣费仍按现有规则 |
| I05 | 从98、-96写入 | 实际事件变化+2/-4，存储100/-100 |
| I06 | 相同无序对多来源 | 单次 setter 调用、单次本体关系事件 |
| I07 | 原始关系和展示关系可能不同 | 绝对值计算使用原始值；不改变全局展示公式 |
| I08 | 玩家投票、AI裁决 | 同一关系模型，玩家和AI一致 |
| I09 | 玩家君主确认 | 同一关系模型，费用规则不变 |
| I10 | 玩家君主 UI 预览/切换 | 无关系写入、无新随机数、无额外收费 |
| I11 | 取消、资格变化、失效快照 | 无关系写入 |
| I12 | 同一决议重复回调/点击 | 原防重复机制有效，无重复封地、扣费、关系 |
| I13 | 所有权事件中关系发生变化 | 按关系执行阶段实时基础值裁剪，不覆盖事件前结果 |
| I14 | 关系写入途中抛异常 | 原失败路径记录 stage；不重放先前写入 |
| I15 | 玩家王国之外、无王国 | 正常结算；本功能详细日志不输出 |
| I16 | 其他王国决议 | 现有 Harmony 普适化和本体公式不受影响 |
| I17 | 有效关系对象映射 | 与计划无序领袖对一致，无双写或错写 |
| I18 | 领袖变化/死亡 | 现有预检或失败路径，无静默写到新对象 |
| I19 | 城镇、城堡、零有效票、无人申请 | 感激与兜底按最终设计 |
| I20 | 读档及连续多次决议 | 不新增存档状态，不累计上次计划 |
| I21 | 本体事件监听器 | 一次关系事件，原有通知及外部监听器保持正常 |
| I22 | 费用/归属与阶段4对照 | 相同输入选择相同对象、扣相同费用、事件顺序不变 |

如果真实 DLL 不支持安全的绝对值 setter 或其内部新增了修正，不允许退回会超限的 Apply 路径；报告具体阻塞及实际 DLL 证据，暂停受影响的实现门禁。

### 10.3 现有逻辑回归与编译

```powershell
Set-Location D:\workspace\bannerlord
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj --no-restore
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementRelations.ps1
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementCooperation.ps1
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementRuling.ps1
# 发现其他现有封地测试时，也执行；先核实实际文件名。
Get-ChildItem .\ModifiedPolitics\tests\*Settlement*.ps1
git diff --check
git status --short
git diff --stat
```

项目为 `netstandard2.0`、`LangVersion=latest`，依赖本地 Steam Bannerlord DLL 和现有项目引用。不要新增第三方包或改变项目依赖，仅为测试复用现有加载方式。若 `--no-restore` 因缺少已还原依赖失败，按实际环境合理处理并记录，不把失败隐藏成 PASS。

检查所有调用点和资源：

```powershell
rg -n 'CalculateRelations|SettlementRelationModel|plan\.Relations|SetRelationBetweenHeroes|ApplyRelationChangeBetweenHeroes' ModifiedPolitics/ModifiedPolitics/SettlementAllocation
rg -n 'MP_ResolutionRelation' ModifiedPolitics/ModifiedPolitics
rg -n 'SturgianDecisionPenaltyFeat|GetInfluenceCostOfSupport|GetEffectiveRelationChange' ModifiedPolitics/ModifiedPolitics/SettlementAllocation
```

最后一条搜索并非要求全域不存在 `GetInfluenceCostOfSupport`，它必须继续用于阶段2–4的费用计算；只要求新的关系模型与关系执行路径无额外修正。注意其他已有功能可能仍需要这些本体接口。校验新增汉化 XML 格式及占位符；确保删除的旧关系逻辑无悬挂引用。

## 11. 施工顺序、完成标准与交付

建议按以下顺序实施，每一步检查 diff，不创建无关改动：

1. 核实 HEAD、工作区、AGENTS 与最新 DLL 的固定关系 setter 契约。
2. 纯模型、无序对聚合和单元测试；确认所有固定档位及合并结果。
3. 接入 `SettlementResolutionModel.Calculate` 与 `SettlementResolutionResult`；确保原费用、选择和预览不受影响。
4. 关系执行替换为绝对值 setter，实时基础关系及边界裁剪、异常语义检查。
5. 更新诊断及中文资源；执行单元测试、回归、编译和静态检查。
6. 在可用真实游戏环境执行集成矩阵；缺环境时明确标记 BLOCKED，不宣布运行验收通过。

完成时提供：

- 实际 HEAD、修改文件、各文件职责，明确未改阶段1–4及现有费用结算。
- 每项测试实际 PASS/FAIL/BLOCKED，报告真实运行命令及关键输出。
- 说明本体 setter 实际验证证据、边界及魅力/性格测试结果；若未运行游戏，直接标记未验证。
- 汇总未确认的外部回调/兼容风险，不能把计划值称为实际关系变化。
- 仅在用户明确提出时部署、提交或推送。默认不运行部署脚本、不自动 git commit。

### 最终参数速查

| 参数 | 最终值 |
|---|---|
| 标准关系档位 B | 0/1/3/5（20/60/100 标准投入） |
| 普通支持 | +2B |
| 普通反对 | -3B |
| 候选人数正向翻倍 | 取消 |
| 城镇/城堡受封感激 | +10/+5 |
| 城镇/城堡其他支持者 | +2B/+B（正常与推翻均适用） |
| 推翻时落选方 | -B |
| 君主/受封者重复收益 | 不重复计入自身/受封者的支持者收益 |
| 弃权 | 无投票或裁决贡献 |
| 同决议同一对领袖 | 先合并，再截断 [-15,+10] |
| 基础关系值 | [-100,+100] |
| 魅力、性格、技能、文化等关系修正 | 全部不应用于本阶段 |
| 费用折扣与支付规则 | 维持现有实现 |
| 结算方式 | 本体绝对值 Set API 一次写入，保留事件 |
| 其他王国决议 | 不修改 |

---

## 附录：来源与当前验证范围

代码依据为通过 GitHub 读取的 `main` 最新提交及对应代码。核心定位：

- `code/KingdomElection.cs` L255–324：普通投票原公式及玩家专属条件。
- `code/SettlementClaimantDecision.cs` L248–281：封地转移与空 `ApplySecondaryEffects`。
- `code/ChangeRelationAction.cs` L8–33、L47–61：增量修正路径、绝对值设置路径。
- `code/DefaultDiplomacyModel.cs` L199–246、L1070–1079：关系修正及有效对象映射。
- `code/CharacterRelationManager.cs`：原始基础关系读取接口。
- 最新 `SettlementResolutionModel.cs`、`SettlementResolutionResult.cs`、`SettlementRulingEvaluation.cs`、`SettlementElectionResult.cs`、`SettlementResolutionService.cs`、`SettlementAllocationDiagnostics.cs`：现有集成接口。
- 根 `AGENTS.md`：任务前置检查、日志、代码组织、发布与权限规范。

基线链接：https://github.com/GuihuaZhou/bannerlord/commit/57dac3ed7c6ac327f1966257580ef74e8f971dca

本方案是施工指令，不是已实现报告。当前环境未访问 Windows 本地最新 DLL、没有编译/游戏运行证据，需按第10节执行门禁。数值样例仅用于本阶段关系公式验收，不意味着真实游戏的所有事件监听器已验证。
