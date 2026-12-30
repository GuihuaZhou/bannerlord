# ModifiedFamily 全图统一生育概率与再婚子女统计 — Codex 施工方案

> 状态：待实现。本文是施工与验收规范，不代表代码已修改或通过测试。  
> 目标仓库：`GuihuaZhou/bannerlord`；本地根目录：`D:\workspace\bannerlord`。  
> 修改模块：`ModifiedFamily`；业务域：`Pregnancy`。  
> 方案日期：2026-12-13。

## 1. 需求与范围（必须实现）

1. 全图统一使用 ModifiedFamily **现有 Mod 生育公式**，包括男性玩家的妻子、女性玩家本人、玩家氏族其他夫妻及 AI 夫妻。不再按玩家身份、王国、氏族类型、领主/同伴身份区分概率公式。
2. 子女递减项只统计女性 Hero 与**当前配偶**共同生育的子女。与前配偶生育的孩子不计入；当前配偶与其他人的子女也不计入。
3. 保留现有 Mod 的基础系数 `0.12`、子女递减指数 `2.5`、年龄衰减、18～45 岁范围、原版 Virile 加成（读取实际 `PrimaryBonus`，不重复叠加）与概率限幅。
4. 全部适用夫妻均取消本体氏族人口/等级惩罚，保持 Mod 已采用的个人生育递减规则。不要恢复本体平方公式，也不要为玩家单独提高概率。
5. 不调整夫妻接触机制。继续由本体决定是否发生有效接触、是否进入每日怀孕判定、是否怀孕以及何时分娩。
6. 不改婚姻匹配、自动结婚、离婚/丧偶、亲属关系、氏族归属、怀孕时长、双胞胎、死产、产妇死亡、出生、继承、UI、MCM、存档结构或其他模块。

**“全图”指概率模型覆盖全图原本有资格进入本体怀孕判定的有效夫妻，不是强制全图每个 Hero 都可以怀孕。** 本体的生命循环开关、女性判定、成年判定、存活判定、叛军氏族限制、已有怀孕状态、接触规则等仍然有效。第三方怀孕模型/补丁冲突时沿用现有兼容性退让策略，不强行接管。

## 2. 施工前核查

遵守仓库根目录 `AGENTS.md` 及目标目录实际存在的更细粒度规则文件。先执行以下只读操作：

```powershell
Set-Location D:\workspace\bannerlord
git rev-parse --show-toplevel
git branch --show-current
git rev-parse HEAD
git status --short
Get-Content .\AGENTS.md
Get-ChildItem .\ModifiedFamily -Filter AGENTS.md -Recurse -File
```

阅读适用的规则文件、当前源码、测试和本体反编译代码。不要覆盖用户已有未提交改动。若远端/本地源码已改变，以当前有效调用链为准，保持本文需求与不变边界；若发现目标签名或模型所有权发生实质变化，报告并处理兼容性，不要盲目套用旧代码。

应核查：

| 路径（相对于仓库根目录） | 核查重点 |
|---|---|
| `code/DefaultPregnancyModel.cs` | 原版概率、Virile、氏族人口项、目标签名 |
| `code/PregnancyCampaignBehavior.cs` | DailyTickHero → RefreshSpouseVisit → CheckAreNearby → PregnancyModel → MakePregnantAction；确认接触及状态所有权 |
| `code/Hero.cs` | Children、Father、Mother、Spouse、ExSpouses 的真实关系语义 |
| `ModifiedFamily/ModifiedFamily/Pregnancy/Domain/PregnancyRules.cs` | 常量 0.12、2.5 |
| `ModifiedFamily/ModifiedFamily/Pregnancy/Models/AiPregnancyChanceModel.cs` | 现有纯概率计算器 |
| `ModifiedFamily/ModifiedFamily/Pregnancy/Models/PregnancyEligibilityModel.cs` | 当前普通 AI 贵族范围过滤 |
| `ModifiedFamily/ModifiedFamily/Pregnancy/Patches/NativePregnancyChancePatch.cs` | 已有唯一 Harmony Prefix、兼容性检查与输入保护 |
| `ModifiedFamily/ModifiedFamily/Pregnancy/Behaviors/PregnancyDiagnosticsBehavior.cs` | Campaign 生命周期、诊断去重、无存档字段 |
| `ModifiedFamily/ModifiedFamily/Pregnancy/Diagnostics/PregnancyDiagnostics.cs` | 本地化日志、玩家王国过滤 |
| `ModifiedFamily/ModifiedFamily/Main.cs` | PatchAll 和现有 Behavior 注册 |
| `ModifiedFamily/tests/Test-Pregnancy.ps1` | 现有模型、归属、Harmony 签名、本地化检查 |

使用 `rg` 搜索所有调用者以及是否有另一处概率补丁：

```powershell
rg -n 'AiPregnancyChanceModel|PregnancyEligibilityModel|NativePregnancyChancePatch|GetDailyChanceOfPregnancyForHero|MF_Pregnancy_' ModifiedFamily ModifiedPolitics code
```

本文编写时已读取远端上述核心实现、根规则和测试。远端当前源码不等于用户本地已部署 DLL，施工时须再次核对本地工作树与实际引用程序集。

## 3. 现状与目标公式

### 3.1 本体逻辑（对照，不作为新实现）

```text
N = 女性 Hero.Children.Count（全部历史子女）
T = 4 + 4 * ClanTier
C = 1                              （夫妻一方为 MainHero）
    min(1, (2*T - AliveLords)/T)    （其他夫妻）
K = 1 + Virile.PrimaryBonus         （任意一方具有 Virile）
    1                              （否则）
P_native = 0.12 * (1.2 - 0.04*(Age-18)) / (N+1)^2 * C * K
```

年龄不在本体生育范围时为零。原版人口系数的特殊情况不要带入新公式。玩家主角的直接夫妻本来免除 C，但玩家氏族其他夫妻并非必然免除 C。

### 3.2 当前 Mod 逻辑

```text
P_mod = clamp(0.12 * (1.2 - 0.04*(Age-18)) / (N+1)^2.5 * K, 0, 1)
```

现有 `AiPregnancyChanceModel.Calculate` 已实现上述公式，N 仍为全部历史子女。现有 Prefix 对玩家、玩家氏族、非领主、同伴，以及非普通 AI 贵族氏族等返回 `true`，让有效输入继续走原版；部分无效输入在豁免前返回零。当前 Mod 已取消其适用范围内的氏族人口项，且对第二胎及以后采用更强递减。

### 3.3 目标逻辑

```text
Age = 女性 Hero 的实际浮点年龄（不取整）
N = 女性 Hero 与当前配偶共同生育的子女数
K = hasVirile ? 1 + Virile.PrimaryBonus : 1
P = clamp(0.12 * (1.2 - 0.04*(Age-18)) / pow(N+1, 2.5) * K, 0, 1)
```

继续复用现有纯计算器，不新建玩家专用公式，不调用原版概率再乘系数。母亲年龄非法、低于18或高于45、N 非法、技能加成非法，按现有计算器安全规则返回零。父亲年龄不参与概率计算，不添加新的父亲生育年龄上限。对双方都拥有 Virile 的情况仅应用一次加成。

### 3.4 数值验收参考

年龄32岁、无技能、每天满足接触条件，所有值是概率模型结果，不代表已成功怀孕或一定在某天怀孕：

| 当前共同子女 N | 旧本体玩家概率（假设另有3个前夫子女） | 新统一概率 | 新公式平均有效判定天数 1/P |
|---:|---:|---:|---:|
| 0 | 0.48000% | 7.68000% | 13.0 |
| 1 | 0.30720% | 1.35765% | 73.7 |
| 2 | 0.21333% | 0.49267% | 203.0 |
| 3 | 0.15673% | 0.24000% | 416.7 |
| 4 | 0.12000% | 0.13738% | 727.9 |
| 5 | 0.09481% | 0.08709% | 1148.2 |

新公式中前配偶子女数为0、3或更多，N相同时结果完全相同。任意一方拥有30% Virile 时，N=0 的结果为 9.984%，双方都有仍为9.984%。年龄增长、实际接触频次与分娩耗时会改变真实游戏体验；上表按年龄固定的几何分布计算。

## 4. 子女统计规则（唯一口径）

在女性 Hero 的 `Children` 集合中，只统计满足以下条件的有效条目：

```csharp
child != null &&
child.Mother == mother &&
child.Father == currentSpouse
```

父母关系使用当前运行时 Hero 对象的关系属性，不使用名字、氏族、文化、婚姻日志或孩子出生日期猜测。固定使用本次读取的 `currentSpouse`，避免在一次计算中反复读取配偶。

| 情形 | 是否计入 N |
|---|---|
| 母亲与当前配偶的亲生子女 | 是 |
| 母亲与前配偶的子女 | 否 |
| 当前配偶与前妻的子女 | 否 |
| 共同子女已死亡或加入其他氏族 | 是，不按存活或氏族过滤 |
| 当前夫妻曾结婚、生育、分开后复婚 | 是，仍是同一对父母，不按本次结婚日期清零 |
| 父亲为空或父母关系不匹配 | 否，不推断亲属关系 |
| 集合中的 null 条目 | 跳过 |
| 收养/其他 Mod 改写亲属关系 | 以运行时 Mother/Father 为准；不保证识别游戏未单独标记的收养关系 |

正常 `Children` 集合由本体维护；不改写集合、不迁移存档、不修改亲属对象。若发现集合重复或损坏，按当前仓库可验证的真实不变量处理，不擅自修复关系数据；统计缺失的可选诊断不得引入全图刷屏。

## 5. 具体施工步骤

### 5.1 复用并通用化现有概率模型

在 `Pregnancy/Models/AiPregnancyChanceModel.cs` 中保留 `Calculate(double age, int children, bool hasVirile, double perkBonus)` 的数值实现、异常输入校验、double 运算和最终 float 返回。由于适用范围已不再限于 AI，可将文件与类型一并重命名为 `HeroPregnancyChanceModel`，同步引用与反射测试；不要保留两个实现或新旧兼容转发层。若本地已有通用化类型，直接复用，不重复重命名。

`PregnancyRules.cs` 常量不改。更新文件级注释和业务 API XML 注释，说明 children 是共同子女数量，模型只计算概率，不拥有游戏状态。

### 5.2 抽取明确的共同子女计数逻辑

在 `Pregnancy/Models` 中设置一个小型无副作用的计数方法，例如 `CurrentCoupleChildrenModel.Count(Hero mother, Hero currentSpouse)`，或将等价的计数方法放进统一模型旁已有合适职责的类型。保持单一实现，方便测试；无需新 Service、Behavior、缓存或 SaveableTypeDefiner。

使用现有 `Hero.Children`、`Hero.Mother`、`Hero.Father`、`Hero.Spouse` API。以下是核心计数示意（不是完整 Prefix）：

```csharp
internal static int Count(Hero mother, Hero currentSpouse)
{
    return mother.Children.Count(child =>
        child != null &&
        child.Mother == mother &&
        child.Father == currentSpouse);
}
```

调用前由输入校验保证 mother、currentSpouse、Children 非空。禁止将无效配偶当作零子女，从而错误地赋予最高生育概率。若要为测试提供纯关系计数入口，实际运行时必须经过同一个计数实现，避免测试替代品与真实生产逻辑脱节。

### 5.3 取消旧的普通 AI 贵族限定

现有 `PregnancyEligibilityModel.IsEligible(Clan)` 只允许普通 AI 贵族氏族。取消该政治身份范围判断：移除玩家氏族、贵族、雇佣兵、小家族、强盗、叛军、氏族消亡状态等**仅作为概率模型分流**的判断；不改变这些状态在本体其他流程中的作用。

若该类型经 `rg` 确认只有当前 Prefix 使用，且不再承担独立职责，删除该类型及相关测试/引用。不要改成永远返回 true 的无意义转发器，也不要将氏族政治限制搬入另一个类型。

氏族仅用于日志上下文，不参与目标概率计算。因此清除不再必要的 `Clan.AliveLords`、`Clan.Tier`、氏族非空及配偶氏族非空等计算前提。缺少氏族上下文但其余必要输入有效的夫妻，不应仅因无氏族而被排除；本体是否实际触发此类夫妻的判定保持原样。

### 5.4 修改唯一 Harmony Prefix

目标不变：

```csharp
[HarmonyPatch(typeof(DefaultPregnancyModel),
    nameof(DefaultPregnancyModel.GetDailyChanceOfPregnancyForHero),
    new[] { typeof(Hero) })]
```

继续使用当前 `NativePregnancyChancePatch`，保留 `Prefix(DefaultPregnancyModel __instance, Hero hero, ref float __result)` 的签名及 bool 返回语义。不要增加第二个 Harmony Patch，不要注册另一个 PregnancyModel，不要调用 MakePregnantAction，不要重复随机判定。

处理顺序：

1. 原样执行 `CheckCompatibility()`：核查当前 Campaign 模型、目标方法、自有 Prefix 安装状态及其他 Harmony patch。兼容性失败时 `return true`，交还本体/第三方执行；继续记录去重的系统诊断。
2. 保留 `ReferenceEquals(models?.PregnancyModel, __instance)` 检查，非当前模型实例时 `return true`。
3. 在既有安全异常边界内读取 hero、当前 spouse、Children、年龄、双方 CharacterObject/HeroDeveloper 和 Virile；保留实际必要的空值、模板、存活、有限数值、技能对象等保护。无有效配偶、非法数据、无法安全读取技能或亲属关系时沿用返回零的策略，并使用已有诊断。不要在无效输入时回落到可能解引用空对象的原版实现。
4. 移除 `Hero.MainHero`、`Clan.PlayerClan`、`IsLord`、`CompanionOf`、`PregnancyEligibilityModel.IsEligible` 等旧身份豁免分支。对所有正常可生育女性使用同一模型；本体行为已负责女性筛选，若模型被直接查询非女性 Hero，保持原调用语义（不要新增其参与怀孕行为的入口，也不要擅自改变非女性查询语义）。
5. 调用共同子女计数方法，而不是 `children.Count`。一次读取任意一方 Virile 持有状态，使用现有 `perk.PrimaryBonus`；现有公式只关心女性年龄，不给丈夫追加年龄范围限制。配偶年龄若保留原有非法值保护，须明确其不是概率参数。
6. 调用统一模型，将结果赋值给 `__result`，清理已有输入失败去重状态，`return false`，避免原版覆盖新值。
7. 保留当前针对 NullReferenceException、InvalidOperationException、ArgumentException 的失败边界及零结果策略。日志失败不得影响已经算出的业务结果；不要用宽泛 catch 吞掉未知业务错误，也不要让日志触发第二次概率计算。

伪代码（说明分支，不替代实际源码核查）：

```text
if incompatible or notActiveModelInstance:
    return true
try:
    read required inputs once
    if incomplete/invalid:
        result = 0; report input issue; return false
    if nonfemale direct query:
        preserve existing native query behavior
    n = CountCurrentCoupleChildren(mother, spouse)
    virile = mother.HasVirile OR spouse.HasVirile
    result = existingModFormula(age, n, virile, primaryBonus)
    clear input issue
    optionally record bounded diagnostics using already-read values
    return false
catch existing recoverable input exceptions:
    result = 0; report input issue; return false
```

说明：非女性直接查询不是本体每日怀孕路径；需要核对实际调用者，若有直接调用则应保持兼容性。不得因保留这种无关查询行为而对正常女性恢复玩家/AI 身份分流。

### 5.5 日志与生命周期

沿用 `PregnancyDiagnosticsBehavior` 和 `PregnancyDiagnostics`。保持 `Main.cs` 现有唯一注册及 PatchAll 机制，不新增每日 Hero 事件。必要时补充以下诊断：

- Campaign 启动/载入时成功启用全图统一公式的 file-only 系统信息，一次每生命周期，说明统计口径、系数、指数；失败继续使用现有兼容性系统警告。不要以启动成功日志代替运行时验证。
- 对玩家直接夫妻记录首次有效计算及配偶、共同子女数、技能状态等离散参数发生变化时的 file-only Debug/Info（以仓库实际日志 API 和级别为准）。记录双方本地化姓名、女性年龄、总子女数、共同子女数、排除数量、最终概率及技能加成。年龄连续变化和每次随机失败不触发日志。
- 保留普通 AI 输入失败的玩家当前王国过滤与按 Hero/原因去重；不要扩大为全图逐人/逐日输出。玩家无王国时继续遵循根规则的 per-entity 日志过滤；全局系统状态仍可记录。
- 如确需验证无王国玩家的概率，优先用调试器/测试环境，而非无条件扩大正式日志范围。

日志示例（仅说明内容，C# 使用英语模板并提供中文本地化）：

```text
[生育] 全图统一生育模型已启用：基础系数=0.12，递减指数=2.5，子女口径=当前夫妻共同子女。
[生育] <妻子> / <配偶>：年龄=32.00，历史子女=3，共同子女=0，排除子女=3，技能加成=0%，每日概率=7.680%。
```

排除数量表示有效历史子女中未匹配当前父母关系的数量，不应把缺失父亲的条目误报为已证实的前夫子女。统计用于诊断时应复用已读取的数据，不额外调用概率模型或重复随机。日志缓存必须 Campaign-scoped，使用现有生命周期清理，`SyncData` 保持空实现，无新持久化字段。检查日志工具支持的 file-only 级别，不假定存在某个方法。所有新增模板使用 `MF_Pregnancy_*` 的唯一键，更新 `ModuleData/Languages/CNs/modifiedfamily-zho-CN.xml`，保证占位符一致；如有其他基础语言资源约定也同步遵守。不得硬编码中文运行时消息。

### 5.6 测试文件与必要清理

更新 `ModifiedFamily/tests/Test-Pregnancy.ps1` 的类型名、测试说明、旧玩家保护/普通 AI 限定断言和最终 BLOCKED 描述，使其验证新规则而非旧需求。保留原有数值、单调性、非法值、极端值、Harmony 归属/签名、跨模块依赖与本地化检查。

不得删除 `ModifiedPolitics` 的旧生育归属防回归检查；若测试依赖其 Debug DLL，可为执行原测试构建对应模块，不能因此修改该模块源码或引入新依赖。补充共同子女统计的实际生产代码测试；优先使用可构造的真实 Hero 测试对象或经过验证的纯关系测试入口。若本体 Hero 构造/亲属设置依赖真实 Campaign，明确将该测试标为 BLOCKED 并提供游戏内验收步骤；不得将源码字符串匹配或另写一套模拟公式宣称为已完成行为测试。

## 6. 验收矩阵

| ID | 场景 | 预期 | 验证层级 |
|---|---|---|---|
| T01 | 25岁，N=0..6 | 现有测试的 Mod 数值完全不变 | 自动 |
| T02 | 32岁，历史3、共同0 | 0.0768，而非 0.0048 或 0.0024 | 计数+模型/游戏 |
| T03 | 32岁，历史4、共同1 | 0.0135764502 | 计数+模型/游戏 |
| T04 | 32岁，历史5、共同2 | 0.0049267223 | 计数+模型/游戏 |
| T05 | 32岁，历史6、共同3 | 0.0024 | 计数+模型/游戏 |
| T06 | 前夫子女0、3、6，共同N相同 | 概率完全相同 | 计数+模型 |
| T07 | 共同子女死亡/转氏族 | 仍计入；概率不随存活/氏族变化 | 计数/游戏 |
| T08 | 前妻子女、未知父亲、空条目 | 不计入；不抛异常 | 计数/游戏 |
| T09 | 同一配偶复婚 | 共同子女仍计入 | 计数/游戏 |
| T10 | 更换为不同配偶 | 按新配偶重新统计，不改历史关系 | 计数/游戏 |
| T11 | 男玩家妻子、女玩家本人、玩家氏族其他女性、普通AI女性 | 同年龄/N/技能时模型概率相同 | 真实 Prefix/游戏 |
| T12 | 非普通贵族、同伴、独立/受雇氏族等有效女性 | 不因政治身份回落原版；仅在本体确实触发时计算 | 真实 Prefix/游戏 |
| T13 | 氏族等级/存活领主数变化 | 其余输入相同时概率不变 | 真实 Prefix/游戏 |
| T14 | 18、45、17.99、45.01岁 | N=0时分别 0.144、0.0144、0、0 | 自动；成年 tick 另测 |
| T15 | 32岁N=0，无/单方/双方 Virile | 0.0768 / 0.09984 / 0.09984（实际技能为30%时） | 自动+技能路径 |
| T16 | NaN、Infinity、负子女数、极端输入 | 保留原校验与 [0,1] 限幅 | 自动 |
| T17 | 空/死亡配偶、缺失技能/Children 等必要输入 | 安全零结果；不新增怀孕、不崩溃 | 真实 Prefix/游戏 |
| T18 | 当前已怀孕、生命循环关闭、没有有效接触 | 不新增怀孕；行为保持原版 | 游戏 |
| T19 | 已孕旧存档读档、分娩、再次保存读取 | 原怀孕与父母记录完整，无新增存档迁移 | 游戏 |
| T20 | 第三方模型/额外 Harmony patch/非当前模型实例 | 保持兼容性退让、无重复概率执行 | 运行时兼容性 |
| T21 | 编译后 Harmony 入口及模块依赖 | 唯一归属 ModifiedFamily；无 Politics 双向依赖 | 自动 |
| T22 | 日志、本地化、重复调用及读档 | 正确模板与上下文、有限输出、缓存正确清理 | 自动+游戏 |
| T23 | 长期多氏族人口观察 | 记录再婚与首次/后续生育分布；不得声称已证明人口平衡 | 游戏长期观察 |

计算测试用预期值为 0～1 的小数，不是百分数。数值断言复用现有 `Near` 容差或使用更严格且适合 float 的容差。全图一致性验收比较的是概率模型的条件概率，不要求玩家与 AI 在本体接触规则不同的情况下产生相同的实际出生频率。任何真实游戏或外部 Mod 组合测试未运行都应标 BLOCKED，不用编译通过替代。

## 7. 构建、测试、部署边界

从仓库根目录运行，优先采用实际存在的测试入口和本地引用：

```powershell
Set-Location D:\workspace\bannerlord
dotnet build .\ModifiedFamily\ModifiedFamily\ModifiedFamily.csproj -c Debug --no-restore
# Test-Pregnancy.ps1 同时检查 ModifiedPolitics 已编译的 DLL；若缺失/过期，按实际项目路径单独构建对应 Debug 输出。
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\ModifiedFamily\tests\Test-Pregnancy.ps1
git diff --check
git status --short
git diff --stat
git diff -- ModifiedFamily
```

注意现有测试依赖本地游戏 DLL、Harmony NuGet 和 ModifiedPolitics Debug 输出；先核查环境，报告实际构建/测试结果。不要假定脚本最后一行 BLOCKED 就代表前面断言失败，也不要反过来把静态 PASS 当作实机 PASS。

用户只要求施工方案时，不执行部署、提交或推送。Codex 实现时仅在用户明确要求部署后使用根部署脚本，例如：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File D:\workspace\bannerlord\tools\Deploy-Mods.ps1 -Build -Modules ModifiedFamily
```

如果后续用户明确要求提交，遵循根规则的英文提交格式，如 `feat(ModifiedFamily): unify fertility and count current couple children`，只暂存本次相关文件，不覆盖其他变更。未经授权不要执行 commit/push。

## 8. 最终交付要求

Codex 按上述步骤实际完成代码修改与可执行的构建/测试，不要仅输出方案复述。检查实际 diff，逐项汇报：

1. 本地分支、HEAD SHA、修改文件及变更原因，是否有保留的用户原有改动。
2. 全图统一概率路径与共同子女计数的实际调用链，明确没有玩家专用公式、旧政治身份豁免、重复 Harmony 补丁或新增存档字段。
3. T01～T23 各项 `PASS` / `FAIL` / `BLOCKED`（注明证据、命令、错误原因和未验证场景）。
4. 需要实机复核的重点：32岁妻子与前夫已有3个孩子、当前与玩家无共同子女、双方满足接触条件时，新计算应为7.68%（无 Virile）或9.984%（30% Virile）。确认不是一次读档实际受孕与否来判断公式正确性。
5. 说明是否部署、是否提交/推送；未获授权时均不得执行。未通过必要验收不得声称完整实机验收成功。

## 9. 风险及明确的设计决策

- 再婚会对新配偶重新计算共同子女数，因此一名女性一生可能拥有更多总子女；这属于本次明确要求的预期效果。先保持 2.5 指数，不追加终身子女上限、全图人口阈值、年龄/基础系数平衡补偿。
- 氏族人口项取消及玩家氏族/其他原豁免夫妻统一使用 Mod 公式，会改变这些夫妻的生育分布。这不是单纯提高所有人的概率；对已有多个共同子女且原本没有人口惩罚的夫妻，2.5 次方会降低概率。
- 本体接触机制未修改，玩家与 AI 实际受孕频次仍可能不同；本体叛军等行为层限制也不在本次解除范围内。
- 本体当前只提供父母关系作为共同子女口径；不自行判定收养、未知父母或历史婚姻发生时间，不改变亲属记录。
- 兼容性冲突时退让而非强制覆盖是现有 Mod 安全约定。全图统一仅在当前 Mod 模型适配正常时成立。
- 本方案不需要新存档字段，预期兼容旧档；仍须以读档/分娩/再保存实机测试确认。本文未执行本地代码修改、编译、部署或实机人口模拟。
