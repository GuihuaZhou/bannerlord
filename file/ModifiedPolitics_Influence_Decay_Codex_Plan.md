# ModifiedPolitics：取消官职影响力收入与文化差异化影响力衰减 — Codex 施工方案

- 目标仓库：`GuihuaZhou/bannerlord`
- 本地工作区：`D:\workspace\bannerlord`
- 目标模块：`ModifiedPolitics`
- 设计核查基准：远端 `main`，`519afb8825dc94c5bb9e0321b8879cbb8674ae8b`（`fix(ModifiedPolitics): arrange vote buttons in a two-by-two layout`）
- 交付类型：实施指令、算法规格、修改清单、测试及验收标准。本文不是已实施报告。
- 权威顺序：用户本轮确认的需求 > 当前仓库实际代码与适用的 `AGENTS.md` > 本文的实现建议。旧方案只作为参考；本文不覆盖其他已实施或正在实施的需求。

## 0. 给 Codex 的执行要求

在本地完整读取本方案后实施，不要只输出分析或伪代码。先完成前置核查，再在同一任务中依次完成官职收入清理、文化参数配置、衰减模型、原生接入、汉化、日志及可执行测试。以实际代码为准纠正本文中的建议类名或路径，但不得擅自更改业务公式及已确认参数。

本轮不授权部署、提交、推送或修改其他模块。构建与测试不等于部署。不得删除用户未提交的变更、不得执行 `git reset --hard`，不得为通过测试而修改原生 DLL 或 `code/` 反编译资料。必须遵循根目录 `AGENTS.md` 以及实施时发现的下级规则。不得为新衰减机制增加补偿、回滚、冻结、强制重置影响力等业务流程。

### 0.1 前置核查命令

```powershell
Set-Location D:\workspace\bannerlord
git rev-parse --show-toplevel
git branch --show-current
git rev-parse HEAD
git status --short
Get-Content AGENTS.md
Get-ChildItem ModifiedPolitics -Filter AGENTS.md -Recurse
```

若本地 HEAD 与文档基准不同，检查相关 diff 和调用链；不要为了匹配旧 SHA 强制切换分支。核查当前 `Main.cs`、项目文件、`SubModule.xml`、实际 TaleWorlds DLL 的目标方法签名及现有 Harmony patch，尤其注意其他模块或外部 Mod 是否替换 `ClanPoliticsModel`。发现受影响文件含用户修改时保留并合理合并；无法安全合并时明确阻塞原因。

```powershell
rg -n 'OfficeInfluenceModel|OfficeInfluencePatches|GetDailyInfluencePerHolder|MP_OfficeInfluenceEffect|MP_OfficeDailySummary|MP_Office.*Effects' ModifiedPolitics
rg -n 'CalculateInfluenceChange|ClanPoliticsModel|ChangeClanInfluenceAction' ModifiedPolitics ModifiedArmy ModifiedDiplomacy code
rg -n 'HeroOfficeCultureConfigs|OfficeConfigManager|RegisterType<|LoadXML\(' ModifiedPolitics/ModifiedPolitics/Main.cs ModifiedPolitics/SubModule.xml
```

搜索结果中的 `file/`、备份、历史设计及反编译代码不能当作运行时代码。只清理当前生产代码、当前资源、当前测试中的相关旧逻辑，不删除历史资料。

## 1. 业务需求与冻结参数

### 1.1 取消任职者所属氏族的被动每日影响力收入

| 官职 | 当前每日收入/任职者 | 新规则 |
|---|---:|---:|
| 大元帅 Marshal | +5 | 0 |
| 首相 ChiefMinister | +5 | 0 |
| 宫廷总管 CourtSteward | +5 | 0 |
| 税务官 TaxOfficer | +1 | 0 |
| 农业官 AgricultureOfficer | +1 | 0 |
| 军事官 MilitaryOfficer | +1 | 0 |
| 治安官 SecurityOfficer | +1 | 0 |

玩家和 AI 一律适用。一个氏族任职多人也不产生任何官职每日影响力收入。不追缴历史已获得的影响力；不因安装新版撤销任职或重置存档。

官职功能本身全部保留。军团费用折扣、地方官职增益、任免规则、元帅候选评分、政治关系修正、保存结构均不在本次修改范围内。原生国王每日 +3 影响力、原生政策、技能、建筑、军团成员奖励、任务及战斗奖励均不取消。

### 1.2 影响力衰减阈值（已接受）

这里的参数是 **Influence Decay Threshold**，不是 hard cap，也不表示允许持有的最大库存。超过阈值才自然衰减，任何正常的收入或奖励仍然可以使库存超过阈值。不要使用 `Cap`、`MaxInfluence`、`LimitInfluence` 等容易产生硬上限误解的业务名称。

| 王国文化 | Culture.StringId | 君主氏族阈值 | 普通氏族阈值 |
|---|---|---:|---:|
| 帝国 | empire | 3000 | 1500 |
| 阿塞莱 | aserai | 2500 | 1750 |
| 瓦兰迪亚 | vlandia | 2250 | 2000 |
| 斯特基亚 | sturgia | 2000 | 1750 |
| 库塞特 | khuzait | 2000 | 1750 |
| 巴丹尼亚 | battania | 1750 | 1750 |
| 诺德 | nord | 1500 | 1500 |

所有文化统一衰减系数 `0.02`（每天）。帝国君主的 3000 是七种文化君主阈值中最高值，不是库存最高值。瓦兰迪亚、斯特基亚、库塞特、巴丹尼亚、诺德的政治设计不是中央集权体制，君主与普通氏族的阈值差异较小；巴丹尼亚和诺德相同。帝国不同分支王国使用相同的 `empire` 配置。

### 1.3 适用范围与角色识别

- 使用 `clan.Kingdom.Culture`，**不是** `clan.Culture`，也不是君主 Hero 的 Culture。异文化封臣同样遵守所属王国制度。
- 使用 `clan == clan.Kingdom.RulingClan` 判断君主氏族，不按氏族 Tier、Hero 官职或 `Clan.PlayerClan` 判断。
- 普通氏族包含有地与无地的正式王国成员。不因封地数量、魅力、氏族等级、战争状态、王国领土规模增加额外阈值。
- 玩家与 AI 同一规则；日志过滤不等于业务过滤。
- 建议采用此前讨论的范围：雇佣兵服役状态（`IsUnderMercenaryService`）不叠加本机制，因为原生已有影响力兑现/消耗规则；无王国、已灭亡王国、已灭亡氏族、强盗氏族、无有效领主或无法识别文化的对象也不衰减。不要仅凭 `IsMinorFaction` 排除已成为正式封臣的氏族。
- 君主更替、跨国加入/离开、王国文化改变时，下次正常模型计算立即使用新阈值；不触发一次性扣减，不保存旧阈值，不重新发放库存。
- 未配置的第三方文化：不猜测文化对应制度，不套用帝国等其他阈值；保留原生影响力变化，配置诊断说明缺项。这是本方案建议的兼容策略，非用户指定的文化平衡参数。

## 2. 每日自然衰减数学规格

设 `I` 为调用模型时的原生 `Clan.Influence`，`T` 为当前有效阈值，`k=0.02`。

```text
E = max(0, I - T)
D = min(E, k * E * E / T)
DailyNet = NativeDailyNetWithoutOfficeIncome - D
```

其中 `D` 为非负的每日衰减量，最终影响力说明项为 `-D`。当 `I <= T` 时返回 0；当 `I > T` 时二次增长，直至保护限制 `D <= E`。不使用整数取整、百分比固定扣减、分段硬截断或当前库存固定乘率替代已确认公式。阈值本身不扣费。

保护限制仅约束**本机制**的衰减量，不强行限制原生其他负收入造成的库存变化。不得使用 `Math.Max(T, finalInfluence)` 回填影响力，也不得使用 `Math.Min(T, finalInfluence)` 截断库存。每日新增收入不先计入 `I` 再计算衰减；一次性收入保持原生即时入账，下次日结算使用当时的库存。

在当前阈值与系数下，只有 `E >= T/k = 50T` 时才可能触及保护限制。即使旧档库存极高，数学上也不会由本机制单独扣至阈值以下。

### 2.1 数值验收表（每天的 D，保留两位仅供显示）

| 当前影响力 | T=1500 | T=1750 | T=2000 | T=2250 | T=2500 | T=3000 |
|---:|---:|---:|---:|---:|---:|---:|
| 1500 | 0 | 0 | 0 | 0 | 0 | 0 |
| 2000 | 3.33 | 0.71 | 0 | 0 | 0 | 0 |
| 2500 | 13.33 | 6.43 | 2.50 | 0.56 | 0 | 0 |
| 3000 | 30.00 | 17.86 | 10.00 | 5.00 | 2.00 | 0 |
| 4000 | 83.33 | 57.86 | 40.00 | 27.22 | 18.00 | 6.67 |
| 5000 | 163.33 | 120.71 | 90.00 | 67.22 | 50.00 | 26.67 |
| 6000 | 270.00 | 206.43 | 160.00 | 125.00 | 98.00 | 60.00 |

示例：帝国普通氏族当前 4000，每日原生净收入 +12，则本机制扣 83.333333，日净变化约 -71.333333；帝国君主同样持有 4000 时扣 6.666667，日净变化约 +5.333333。两者库存依然可以超过阈值。

### 2.2 理论长期平衡（用于调参，不是硬限制）

不计主动支出、一次性奖励，且未触发保护限制时，稳定的每日原生净收入 `G > 0` 对应 `I* = T + sqrt(G*T/k)`。

| 阈值 T | G=5 | G=10 | G=20 |
|---:|---:|---:|---:|
| 1500 | 2112 | 2366 | 2725 |
| 1750 | 2411 | 2685 | 3073 |
| 2000 | 2707 | 3000 | 3414 |
| 2250 | 3000 | 3311 | 3750 |
| 2500 | 3291 | 3618 | 4081 |
| 3000 | 3866 | 4225 | 4732 |

不要在代码中计算或追踪这个平衡点，也不要根据它强制改变库存。实际游戏受军团、投票、政策、外交及战斗支出等影响。

## 3. 当前仓库依据与接入决策

以下文件在设计基准提交中已实际读取或通过代码搜索核查。相对路径以仓库根目录为准：

| 文件 | 核查结果与实施意义 |
|---|---|
| `ModifiedPolitics/ModifiedPolitics/HeroOffices/Models/OfficeInfluenceModel.cs` | `GetDailyInfluence(Clan)` 遍历 `OfficeType`，按任职者氏族累计；`GetDailyInfluencePerHolder` 根据 `OfficeRules.IsLocal` 返回 1 或 5。 |
| `ModifiedPolitics/ModifiedPolitics/HeroOffices/Patches/OfficeInfluencePatches.cs` | `DefaultClanPoliticsModel.CalculateInfluenceChange` 的 Postfix `AddOfficeInfluence` 通过 `__result.Add(influence, OfficeInfluenceText)` 增加原生每日结果。没有单独的官职日扣/日发 Action。 |
| `ModifiedPolitics/ModifiedPolitics/HeroOffices/Behaviors/HeroOfficeBehavior.cs` | `OnDailyTick()` 调用清理、席位限制和 `LogPlayerKingdomSnapshot()`；日志显示每名任职者每日影响力。存档键 `_modifiedPoliticsHeroOfficeAssignments`，保留。 |
| `ModifiedPolitics/ModifiedPolitics/HeroOffices/UI/KingdomOfficeManagementVMMixin.cs` | `GetOfficeEffects` 中 7 个英文官职效果模板均包含每日影响力一行。 |
| `ModifiedPolitics/ModifiedPolitics/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml` | 上述 7 个模板的中文翻译、`MP_OfficeDailySummary`、`MP_OfficeInfluenceEffect` 均存在。 |
| `ModifiedPolitics/ModifiedPolitics/Main.cs` | `OnSubModuleLoad` 通过 Harmony `PatchAll(assembly)` 注册，`OnGameStart` 清空并加载既有文化 XML 配置，再添加 Model/Behavior。 |
| `ModifiedPolitics/SubModule.xml` | 通过 `Xmls/XmlNode/XmlName` 声明 XML 注册名称、路径与支持游戏类型。 |
| `ModifiedPolitics/ModifiedPolitics/ModuleData/hero_offices.xml` | 7 种文化 ID 已实际核查，包括 `nord`；官职配置含 `MarshalScore influenceTarget="1000"`，这是另一业务参数，不改。 |
| `ModifiedPolitics/ModifiedPolitics/HeroOffices/Config/OfficeCultureConfig.cs` | 现有文化 XML 类型使用 `MBObjectBase.Deserialize`、`ReadObjectReferenceFromXml<CultureObject>`，管理器按 `Kingdom.Culture.StringId` 查询。 |
| `ModifiedPolitics/ModifiedPolitics/ModifiedPolitics.csproj` | `netstandard2.0`、SDK 项目、`ModuleData/**` 复制规则、现有 TaleWorlds 引用。无需新增跨模块依赖。 |
| `code/DefaultClanPoliticsModel.cs` | 原生 `CalculateInfluenceChange(Clan clan, bool includeDescriptions=false)` 创建 `ExplainedNumber`；含原生君主 +3、政策、建筑、技能及雇佣兵消耗。 |
| `code/ClanVariablesCampaignBehavior.cs` | `DailyTickClan(Clan)` 在正常每日结算中先计算 `ClanPoliticsModel.CalculateInfluenceChange(clan,false).ResultNumber`，再一次 `ChangeClanInfluenceAction.Apply(clan,resultNumber)`。 |
| `code/Clan.cs` | `InfluenceChangeExplained` 调用同一模型（`includeDescriptions=true`）；`Influence` setter 在减少时走原生技能经验逻辑。 |
| `code/ChangeClanInfluenceAction.cs` | `Apply` 更新原生 `Clan.Influence` 并发出 `OnClanInfluenceChanged` 事件。 |
| `code/ExplainedNumber.cs` | `Add` 修改 BaseNumber，`ResultNumber` 受 `SumOfFactors` 和 LimitMin/Max 影响；支持说明项。 |
| `code/DefaultPerks.cs` / `code/PerkHelper.cs` | 当前 Immortal Charm 的原生主要效果为加法 `EffectIncrementType.Add`（+5 每日）；仍需核对实际 DLL 和问题/建筑模型是否产生额外修正。 |
| `ModifiedPolitics/ModifiedPolitics/Utils/ModLogger.cs` | 文件日志接口 `FileDebug/FileInfo/FileWarn/FileError`；实际 namespace 按源文件 using 复用。 |

原生调用链（保留原始写入职责）：

```text
CampaignEvents.DailyTickClanEvent
  -> ClanVariablesCampaignBehavior.DailyTickClan(clan)
     -> active ClanPoliticsModel.CalculateInfluenceChange(clan, false)
        -> DefaultClanPoliticsModel 原生计算
        -> 新 InfluenceDecayPatch：只追加负数说明项
     -> ChangeClanInfluenceAction.Apply(clan, netDelta)  [原生唯一日结算写入]
        -> Clan.Influence setter
        -> OnClanInfluenceChanged

UI / tooltip
  -> Clan.InfluenceChangeExplained
     -> 同一个模型 (includeDescriptions=true)
     -> 同一个衰减项，仅计算，不扣库存
```

必须保证玩家看到的每日净影响力与原生实际日结算使用的规则一致。UI 刷新可多次调用模型，但绝不能造成扣费、随机变化或新增影响力事件。不要对 `ChangeClanInfluenceAction.Apply`、`Clan.Influence` setter 添加全局限制，不另外注册一个每天扣影响力的 Behavior，不增加并行台账。

## 4. 第一阶段：彻底清理官职影响力收入

### 4.1 运行时逻辑

删除当前生产代码中的两个文件（先确认无额外调用方）：

```text
ModifiedPolitics/ModifiedPolitics/HeroOffices/Models/OfficeInfluenceModel.cs
ModifiedPolitics/ModifiedPolitics/HeroOffices/Patches/OfficeInfluencePatches.cs
```

仓库搜索显示这两个类仅彼此引用，实施时重新执行 `rg` 验证。若其他未预见生产代码调用旧接口，先追踪其用途，并清理仅与每日官职收入相关的调用；不要误删其他官职影响力成本规则。SDK 项目一般不需手工删除 Compile 项；核对 csproj。不要保留一个只返回 0 的无用模型或旧 Harmony patch 与新 patch 并存。完整重启游戏后验证 Harmony 不再安装 `AddOfficeInfluence`。

### 4.2 官职 UI 和汉化

在 `HeroOffices/UI/KingdomOfficeManagementVMMixin.cs` 的 `GetOfficeEffects(OfficeType)` 保留所有现有非收入行，只去掉 `Holder's clan influence +5/+1 per day` 及对应换行。相同 ID 的中文模板也去掉 `任职者所属家族每日影响力 +5/+1`，不要留下空白项目。

| 已有 ID（原样保留） | 保留描述，不改其他效果数值 |
|---|---|
| `MP_OfficeMarshalEffects` | 军团召集影响力消耗 -25%；军团维持影响力消耗 -20% |
| `MP_OfficeChiefMinisterEffects` | 全国所有地方官职效果 +10% |
| `MP_OfficeCourtStewardEffects` | 王国投票产生的负面家族关系变化 -25% |
| `MP_OfficeTaxOfficerEffects` | 治理定居点税收 +20% |
| `MP_OfficeAgricultureOfficerEffects` | 治理定居点粮食生产 +20% |
| `MP_OfficeMilitaryOfficerEffects` | 正规兵员生成速度 +25%；驻军招募速度 +50% |
| `MP_OfficeSecurityOfficerEffects` | 治理定居点忠诚度每日 +2 |

此表为当前 UI 描述的保留要求，不是本次重新实现或独立认证其他官职实际效果的请求。不要顺带修正其他官职机制或改 Gauntlet 布局。删除 `MP_OfficeInfluenceEffect` 翻译前确认无当前引用；若有语言资源依赖，保留兼容键但不再展示该收入项。

### 4.3 官职日志

在 `HeroOfficeBehavior.LogPlayerKingdomSnapshot()` 删除 `dailyInfluence` 局部变量、`{INFLUENCE}` 及其 `SetTextVariable`。保留现有官职席位、任职人、所属王国等信息及现有日志级别。同步修改 `MP_OfficeDailySummary` 中英文本：

```text
EN: [Hero Offices] {KINGDOM}: {OFFICE} {USED}/{LIMIT}; holders: {HOLDERS}.
CN: [官职系统] {KINGDOM}：{OFFICE} {USED}/{LIMIT}；任职：{HOLDERS}。
```

不要移除现有官职日志的文化/玩家王国过滤，也不要改变 `OnDailyTick()` 清理与通知逻辑。保留官职存档数据、ID 与任职列表。

## 5. 第二阶段：独立的文化影响力配置

### 5.1 文件组织

建议在 `ModifiedPolitics/ModifiedPolitics/` 下新增 `ClanInfluence` 业务域（如现有 HEAD 有更合适的同类目录，复用之）：

```text
ClanInfluence/
  Config/ClanInfluenceCultureConfig.cs
  Config/ClanInfluenceConfigManager.cs
  Models/ClanInfluenceDecayModel.cs
  Patches/ClanInfluenceDecayPatch.cs
  Diagnostics/ClanInfluenceDiagnostics.cs
  Behaviors/ClanInfluenceDiagnosticsBehavior.cs  # 仅观察/低频诊断，不写影响力
ModuleData/clan_influence.xml
```

类名只是实施建议，避免过度抽象或多层转发。配置属于氏族影响力领域，不放在 `HeroOffices`，也不把阈值塞进 `hero_offices.xml` 或 `MarshalScoreConfig`。不新增 MCM 页面，不新增存档配置或跨模块接口。

### 5.2 XML 全量配置

新建 `ModifiedPolitics/ModifiedPolitics/ModuleData/clan_influence.xml`：

```xml
<?xml version="1.0" encoding="utf-8"?>
<ClanInfluenceCultureConfigs>
  <ClanInfluenceCultureConfig id="empire" culture="Culture.empire" rulerDecayThreshold="3000" clanDecayThreshold="1500" decayCoefficient="0.02" />
  <ClanInfluenceCultureConfig id="aserai" culture="Culture.aserai" rulerDecayThreshold="2500" clanDecayThreshold="1750" decayCoefficient="0.02" />
  <ClanInfluenceCultureConfig id="vlandia" culture="Culture.vlandia" rulerDecayThreshold="2250" clanDecayThreshold="2000" decayCoefficient="0.02" />
  <ClanInfluenceCultureConfig id="sturgia" culture="Culture.sturgia" rulerDecayThreshold="2000" clanDecayThreshold="1750" decayCoefficient="0.02" />
  <ClanInfluenceCultureConfig id="khuzait" culture="Culture.khuzait" rulerDecayThreshold="2000" clanDecayThreshold="1750" decayCoefficient="0.02" />
  <ClanInfluenceCultureConfig id="battania" culture="Culture.battania" rulerDecayThreshold="1750" clanDecayThreshold="1750" decayCoefficient="0.02" />
  <ClanInfluenceCultureConfig id="nord" culture="Culture.nord" rulerDecayThreshold="1500" clanDecayThreshold="1500" decayCoefficient="0.02" />
</ClanInfluenceCultureConfigs>
```

系数按行显式配置，初始 7 行必须相同；未来可以通过 XML 调参，而非 C# 重复维护文化参数。不要另设隐藏默认阈值覆盖配置。`rulerDecayThreshold`、`clanDecayThreshold` 为正数；`decayCoefficient` 为有限正数（第一版为 0.02；允许配置修改，0 不作为隐式禁用开关）。

### 5.3 配置加载契约

复用现有 Bannerlord XML object pipeline，而非手写游戏安装目录读取路径：

1. 定义 `ClanInfluenceCultureConfig : MBObjectBase`，在 `Deserialize` 中 `base.Deserialize(...)`，以 `ReadObjectReferenceFromXml<CultureObject>("culture", node)` 解析文化并转换为稳定字符串 ID。解析数字使用 `CultureInfo.InvariantCulture` 与有限性、范围验证（拒绝 NaN、Infinity、负值、0 阈值、空字符串及无效格式）。`netstandard2.0` 无 `double.IsFinite`/`Math.Clamp` 时使用 `IsNaN`/`IsInfinity` 和 `Math.Min/Max`。
2. 配置管理器按文化 ID 建立只读的已验证标量配置记录。避免进程级保存可变的 Campaign/Kingdom/Clan 引用；管理器生命周期沿用 `OnGameStart` 清理模式。若采用全局单例，仅保留 XML 的不可变标量记录，不保留本档业务状态。重复文化项不得静默覆盖；若原生 XML 合并提前去重，应以最终加载对象集合检查有效配置的唯一性，并用测试检查随模块交付的 XML。
3. `ModifiedPolitics/SubModule.xml` 加入新的 `XmlNode`，与已有自定义类型保持同样的游戏类型（Campaign、CampaignStoryMode、CustomGame、EditorGame）。运行时衰减仅在 Campaign 中生效。

```xml
<XmlNode>
  <XmlName id="ClanInfluenceCultureConfigs" path="clan_influence" />
  <IncludedGameTypes>
    <GameType value="Campaign" />
    <GameType value="CampaignStoryMode" />
    <GameType value="CustomGame" />
    <GameType value="EditorGame" />
  </IncludedGameTypes>
</XmlNode>
```

4. 在 `Main.OnGameStart` 的现有 Campaign 分支中按实际注册顺序执行 `Clear -> RegisterType<ClanInfluenceCultureConfig>("ClanInfluenceCultureConfig", "ClanInfluenceCultureConfigs", ...) -> LoadXML("ClanInfluenceCultureConfigs", true) -> Validate -> Publish`。参考当前 `OfficeCultureConfig` 注册的参数 `100U,true,false`，实施时确认类型注册 ID/序号语义与 DLL 一致，不破坏其他已注册对象类型。先完整验证再允许 patch 使用新配置；任何部分加载均不可提前生效。
5. 对七种随模块交付的文化检查完整性；不要把缺项悄悄替换成硬编码阈值。建议配置全局加载或必需行验证失败时：清空未完成快照、保持原生每日变化、输出一次明确的全局配置 Error；不影响官职收入删除及其他模块初始化，不把配置错误伪装成成功。这是兼容性建议，不是运行期冻结或库存补偿。第三方新增文化缺配置按 1.3 处理。
6. `ModuleData/**` 已有复制规则；核对 Debug/Release 输出中的 `ModuleData/clan_influence.xml` 以及源 `SubModule.xml`。不要新增绝对路径、安装时手工拷贝或改部署脚本。

启动日志至少显示配置成功/失败、实际加载的文化数、七种文化的君主/普通阈值和系数（可聚合为一条或有限的 7 条 FileDebug）。配置成功应在验证完毕后记录；配置错误须保留异常上下文。

## 6. 第三阶段：实现只读模型和唯一日结算接入

### 6.1 纯数值方法

`ClanInfluenceDecayModel` 提供可用反射测试的内部静态纯函数，例如：

```csharp
/// <summary>Returns the nonnegative daily natural influence decay without changing clan state.</summary>
internal static double CalculateDecay(double influence, double threshold, double coefficient)
{
    // Invalid configuration must be rejected during XML validation.
    // The caller must not propagate invalid native influence into an ExplainedNumber.
    if (double.IsNaN(influence) || double.IsInfinity(influence) ||
        double.IsNaN(threshold) || double.IsInfinity(threshold) || threshold <= 0d ||
        double.IsNaN(coefficient) || double.IsInfinity(coefficient) || coefficient <= 0d)
        throw new ArgumentException("Invalid influence decay inputs.");

    double excess = Math.Max(0d, influence - threshold);
    if (excess == 0d)
        return 0d;

    // D = min(E, k*E^2/T). Evaluate the ratio first to avoid unnecessary squaring.
    double ratio = coefficient * (excess / threshold);
    return ratio >= 1d ? excess : excess * ratio;
}
```

示例代码以原生 float 库存与正常配置范围为前提，内部 double 计算后仅在添加原生 `ExplainedNumber` 时转 float。配置解析/模型测试必须覆盖有限性、极端库存及结果的有限性；不允许 NaN/Infinity 进入原生结果。为任意极端自定义配置指定合理的可表达范围（例如阈值和系数采用有限正 float，或相同的安全范围），并在配置阶段拒绝不可表示值；不要在日常循环中静默钳制用户配置。原生负影响力是合法的输入情况，直接得到 0 衰减，不修改负库存。

### 6.2 运行时资格与阈值解析

建立单一入口（如 `TryEvaluate(Clan clan, out DecayEvaluation result)`），其中 `DecayEvaluation` 可使用简单 readonly struct 或输出参数，包含 `Influence`、`Threshold`、`Coefficient`、`IsRuler`、`Decay`、文化 ID；不保存 Clan 的历史库存。

伪代码：

```text
if Campaign.Current == null or config not ready: not applicable
if clan == null / eliminated / bandit / no living leader: not applicable
kingdom = clan.Kingdom
if kingdom == null / eliminated / no culture / no valid RulingClan: not applicable
if clan.IsUnderMercenaryService: not applicable
if clan is not a current member of kingdom: not applicable (verify native semantics; avoid enumerating all clans each call)
if culture ID not configured: not applicable
T = (kingdom.RulingClan == clan) ? config.RulerDecayThreshold : config.ClanDecayThreshold
I = clan.Influence
if I is invalid: report bounded diagnostic through diagnostics layer; no added term
D = CalculateDecay(I, T, config.DecayCoefficient)
return valid evaluation including D=0
```

`TryEvaluate` 不触发收入/支出、随机数、AI 决策、存档读写或每次调用的日志刷屏。对于非适用对象返回原生结果不变。君主身份和文化实时读取，不缓存身份或阈值到存档。配置读取 O(1)。不要给玩家专属优惠。

### 6.3 Harmony 接入

新增 `ClanInfluenceDecayPatch`，针对实际 DLL 的 `DefaultClanPoliticsModel.CalculateInfluenceChange(Clan,bool)`。保留原始方法执行；使用一个 Postfix，不使用 Prefix 跳过原生，不复制整份原生政治模型，不注册替代模型。`Main.OnSubModuleLoad()` 的现有 `PatchAll(assembly)` 应自动发现新 patch，不手动重复安装。

```csharp
[HarmonyPatch(typeof(DefaultClanPoliticsModel),
    nameof(DefaultClanPoliticsModel.CalculateInfluenceChange),
    new Type[] { typeof(Clan), typeof(bool) })]
internal static class ClanInfluenceDecayPatch
{
    [HarmonyPostfix]
    private static void ApplyDecay(Clan clan, ref ExplainedNumber __result)
    {
        // TryEvaluate reads the native state and the loaded culture configuration only.
        if (!ClanInfluenceDecayModel.TryEvaluate(clan, out var evaluation) || evaluation.Decay <= 0d)
            return;
        __result.Add(-(float)evaluation.Decay,
            new TextObject("{=MP_InfluenceNaturalDecay}Influence decay"));
    }
}
```

此示例适用于核查基准的正常加法日收入路径；实施时确认实际 Harmony 属性构造签名、using、结构体 `ref` 语义和活动模型类型。若 DLL 或现有补丁引入额外因子，必须按 6.4 验证，而非盲目套用。

`includeDescriptions=true/false` 必须获得同一数值。不得仅在 `includeDescriptions=false` 时计算衰减（会造成 UI 与实际不一致），更不得认为 `false` 一定是每日结算并执行写操作。不要用 `ChangeClanInfluenceAction.Apply` 从 Postfix 扣除 D，也不要注册任何第二条写入路径。

### 6.4 ExplainedNumber 的数值一致性与兼容检查

根据 `code/ExplainedNumber.cs`：`Add` 是对 BaseNumber 加法，最终结果可能受 `SumOfFactors` 或上下界影响。当前原生直接项及 Immortal Charm 是加法，但问题模型、其他 Mod 和后续版本并未在本次远端审阅中穷尽验证。

本次支持当前仓库与实际游戏 DLL 的原生模型：

- 用运行时证据确认当前正常日收入的 `SumOfFactors` 及 limits，比较添加前后 `ResultNumber`；在无额外 factor/limit 时差值必须为 D（float 精度内）。微小数值可能被原生 `Add` 的约 `1e-5` 容差忽略，属于原生浮点边界，不额外向下取整。
- 如果当前支持环境确有非零 factor，则不能让 D 被意外放大或缩小。核实无有效夹限且 `f = 1 + SumOfFactors` 有限且为正时，可使用 `Add(-D/f, ...)` 得到最终净变化 -D，说明项需明确是因子应用前的衰减，保留已有因子解释。该适配只在实际有需要时加入，并测试两种 includeDescriptions 模式；不要移除原生因子或重建全部説明项。
- 若活跃模型被第三方完全替换、因子或夹限使原生结果无法表达约定扣减，记录不兼容证据，不强行劫持其他模型、篡改原生上下界或偷偷增加另一条扣费路径。当前支持环境如存在这一情况，相关验收标记 `BLOCKED` 并说明。未测试的第三方 Mod 不声称兼容。
- `Clan.Influence` setter 可能对原生负的净变化执行 `SkillLevelingManager.OnInfluenceSpent`。本方案保留原生 setter、事件及日结算行为，不单独制造一次“花费”事件，也不修改技能经验公式；在游戏中观察并记录这一原生副作用。

### 6.5 原生收入与库存举例

```text
T=1500, I=4000, nativeNet=+12, officeIncomeOld=+5
旧：+17 / day（未考虑旧版其他补丁）
新：+12 - 83.333333 = -71.333333 / day
```

`I=1500` 时不衰减；原生收入 +10 后库存达到 1510，允许超过阈值；下次日结算才以 1510 计算 D。对于一次性获得 500、花费 150、君主裁决、军团消耗、战斗奖励、氏族间转移等，仍按原生/现有模块规则执行，完全不经过新硬限制。

## 7. 第四阶段：UI、本地化、诊断

### 7.1 影响力说明

通过同一个 `ExplainedNumber` 添加说明项：

```text
EN key MP_InfluenceNaturalDecay: Influence decay
CN key MP_InfluenceNaturalDecay: 影响力衰减
```

只在 D > 0 时出现（原生极小数容差除外）。中文界面例：`影响力衰减：-26.67`，具体符号与舍入由原生 tooltip 渲染。不要另做影响力 UI 页面，不改变投票或王国界面布局。若 6.4 确实需要 factor 适配，另加独立双语说明 key，明示因子调整前金额；正常路径保持简洁。

官职收入项不再出现在原生影响力说明中；官职界面不再承诺被动影响力。现有 `Clan.InfluenceChangeExplained`、`CampaignUIHelper` 原生调用链不另行 patch。UI 的多次刷新不应导致任何状态变化。

### 7.2 低频诊断原则

业务计算对全部符合条件的王国生效；重复日志仅限玩家当前王国，玩家无王国不输出逐氏族日志。沿用模块现有玩家王国过滤方式（若没有通用过滤器，则在 diagnostics 入口统一判断 `Clan.PlayerClan?.Kingdom == clan.Kingdom`），不能用日志过滤条件作为实际业务资格条件。使用 `ModifiedPolitics` 自己的 `ModLogger`、FileDebug 等级；不输出每日屏幕通知，不写每次 UI/模型调用的日志，不按氏族每天无条件打印。

建议实现一个非常轻量的 **只读诊断** Campaign Behavior，监听已核对的 `DailyTickClanEvent`，通过同一 `TryEvaluate` 获取当前衰减区间，仅在首次有效观察已超过阈值、进入/退出或跨越区间、君主身份/有效阈值变化时发 FileDebug。它不参与影响力计算流程，不调用 `ChangeClanInfluenceAction`，不再次计算整套原生 `CalculateInfluenceChange`，不影响日结算顺序。确认事件的真实签名与注册行为。

仅供日志的建议区间（不参与业务公式）：

| 区间 | 条件 |
|---|---|
| None | I <= T |
| Mild | T < I < 1.5T |
| Elevated | 1.5T <= I < 2T |
| Severe | I >= 2T |

区间判断只用已验证配置，不引入新的衰减档位。诊断缓存由该 Campaign Behavior 实例拥有，只保存少量玩家王国氏族的最后观察区间、角色及阈值；不保存库存台账、不持久化。`SyncData` 无新增键，读档/开始新 Campaign 清理缓存；玩家王国变化后清理旧缓存，及时清除离开/灭亡对象。首次观察不为所有未衰减氏族打印日志。日志状态缓存绝不可参与业务计算或去重日扣费。

事件监听顺序未在本次远端审阅中证明与原生日结算的先后关系，因此该日志描述为**观察时快照**，而非实际已扣费金额或结算前后真实库存。若要核对准确日净变化，使用原生 UI/实际 `OnClanInfluenceChanged` 事件或测试环境记录；不为日志新增业务写入或重跑整套原生模型。此前提出的“衰减前后净收入”以真实模型/测试证据展示，不在快照日志中虚构。

建议中英文模板（ID 及变量一致）：

```text
MP_InfluenceDecayBandChanged
EN: [Influence] {KINGDOM} / {CLAN}: culture={CULTURE}, role={ROLE}, influence={INFLUENCE}, threshold={THRESHOLD}, coefficient={COEFFICIENT}, estimated daily decay={DECAY}, band={OLD_BAND}->{NEW_BAND}, reason={REASON}.
CN: [影响力] {KINGDOM} / {CLAN}：文化={CULTURE}，身份={ROLE}，影响力={INFLUENCE}，衰减阈值={THRESHOLD}，系数={COEFFICIENT}，预计每日衰减={DECAY}，区间={OLD_BAND}->{NEW_BAND}，原因={REASON}。
```

文化、氏族、王国优先使用本地化显示名；技术 ID 仅作辅助。技术原因码稳定英文（如 `EnteredDecay`、`ExitedDecay`、`BandChanged`、`ThresholdChanged`）；角色/区间若作为玩家可见内容则用 TextObject 翻译。配置加载错误属于全局诊断，允许不受玩家王国过滤。无效库存/未知文化等重复异常只在玩家王国做去重诊断。不要使用每次调用都触发的 `Warn`/`Error`，不要硬编码中文在 C# 中。

### 7.3 汉化及资源核查

修改 `ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml`，保持既有 XML 结构和所有无关 key。检查新 ID 唯一、英文模板与中文模板变量完全一致、XML 格式合法、UTF-8 编码；对日志模板的技术变量使用稳定字段。检查所有实际语言资源文件，若存在其他语言仍含官职 +1/+5 描述，也按同一原则清理对应行，不删无关文本。

## 8. 持久化、调用边界与异常处理

1. 唯一库存权威仍是原生 `Clan.Influence`；每日变化唯一写入仍是 `ClanVariablesCampaignBehavior` 使用原生 Action。模型/patch/配置/诊断不写库存。
2. 不增加 SaveableTypeDefiner、类 ID、字段 ID、SyncData 键或数据迁移。官职任命存档及其他政治系统保存结构不变。XML 对象类型注册不是存档字段变更；本次不可把运行时配置对象存入存档。
3. 旧档第一次加载不立即扣钱或扣影响力；只有原生正常每日 tick 应用新净变化。读取存档、启动 Campaign、打开 tooltip、任命/免职、国王更替均不能主动扣除超额。
4. 每日模型可能被多次调用，但每次都只是纯计算；原生日结算一次写入。不要用“今天已经计算过”的标志跳过 UI 或模型调用，否则会破坏说明一致性。诊断观察去重不影响衰减。
5. 保留原生事件、setter、触发顺序与其他资源修改。原生收入为负时，本机制只在超过阈值时额外减 D；不得补发影响力阻止原生负增长。
6. 不改变 ModifiedArmy 军团费用/召集，不改变 ModifiedDiplomacy 外交操作，不改变封地申请、4 档投票、政治实力 60/30/10、君主主观成本、裁决权限、实际付款、关系规则或多轮投票。它们只通过读取真实库存自然受到长期平衡变化影响。
7. 配置解析/加载问题按 5.3 明确报告；无效临时对象不追加衰减，避免异常向每日模型传播。不得吞掉原生方法异常，不能 catch 全局错误后伪造成功，也不能采用补偿/重放方式修复日结算。

## 9. 修改文件清单（预计）

| 操作 | 路径（以仓库根目录为准） |
|---|---|
| 删除 | `ModifiedPolitics/ModifiedPolitics/HeroOffices/Models/OfficeInfluenceModel.cs` |
| 删除 | `ModifiedPolitics/ModifiedPolitics/HeroOffices/Patches/OfficeInfluencePatches.cs` |
| 修改 | `ModifiedPolitics/ModifiedPolitics/HeroOffices/Behaviors/HeroOfficeBehavior.cs` |
| 修改 | `ModifiedPolitics/ModifiedPolitics/HeroOffices/UI/KingdomOfficeManagementVMMixin.cs` |
| 新增 | `ModifiedPolitics/ModifiedPolitics/ClanInfluence/Config/ClanInfluenceCultureConfig.cs` |
| 新增 | `ModifiedPolitics/ModifiedPolitics/ClanInfluence/Config/ClanInfluenceConfigManager.cs` |
| 新增 | `ModifiedPolitics/ModifiedPolitics/ClanInfluence/Models/ClanInfluenceDecayModel.cs` |
| 新增 | `ModifiedPolitics/ModifiedPolitics/ClanInfluence/Patches/ClanInfluenceDecayPatch.cs` |
| 新增 | `ModifiedPolitics/ModifiedPolitics/ClanInfluence/Diagnostics/ClanInfluenceDiagnostics.cs` |
| 新增 | `ModifiedPolitics/ModifiedPolitics/ClanInfluence/Behaviors/ClanInfluenceDiagnosticsBehavior.cs`（只读观察） |
| 新增 | `ModifiedPolitics/ModifiedPolitics/ModuleData/clan_influence.xml` |
| 修改 | `ModifiedPolitics/ModifiedPolitics/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml` |
| 修改 | `ModifiedPolitics/ModifiedPolitics/Main.cs`（仅加载配置及注册诊断观察） |
| 修改 | `ModifiedPolitics/SubModule.xml`（仅新增 XML 注册） |
| 新增 | `ModifiedPolitics/tests/Test-ClanInfluenceDecay.ps1` |
| 新增或整合 | `ModifiedPolitics/tests/Test-OfficeInfluenceRemoval.ps1`（也可合并到上述测试，避免重复脚本） |

以上为建议的最小文件范围。若可将简单配置对象和管理器合在同一现有风格文件中，允许，不强求文件数量。新增/实质重构 runtime 文件按 AGENTS 要求写文件级注释，内部业务 API、特殊 Harmony 或生命周期方法写 XML 文档。不得顺手改动现有封地分配、多轮投票、财政、军团、官职任免逻辑。

## 10. 第五阶段：可执行测试与验收

### 10.1 自动化测试组织

遵循现有 `ModifiedPolitics/tests/` 的 PowerShell 7 测试风格（可参考 `Test-SettlementCooperation.ps1`、`Test-SettlementRuling.ps1`、`Test-SettlementVoteTiers.ps1` 的当前版本）。构建 Debug 后加载实际 `bin/Debug/netstandard2.0/ModifiedPolitics.dll` 及需要的 TaleWorlds 依赖，通过反射调用生产数值方法。不要复制业务公式到测试里然后只测试测试自己的实现；期望值应使用固定手算样例和独立边界断言。

建议测试脚本分组：

- XML 注册与配置校验：解析 XML、文化 ID、参数表、数量、唯一性、`SubModule.xml`、构建资源输出；测试真实配置解析方法的失败输入，而非仅测试 XML 字符串。
- 纯计算：直接调用生产 `CalculateDecay`，验证精确结果、连续性、单调性、保护限制、输入有效性。
- 资格与角色：尽量使用轻量真实对象 fixture 或生产模型的可注入只读输入 seam，验证同一文化下角色切换、跨文化王国、雇佣兵排除；不得靠只读字符串匹配冒充运行时验证。若脱离游戏无法构造 native 对象，保留游戏验收项并标记 `BLOCKED`，不能宣称已完成。
- 原生模型集成：使用 `ExplainedNumber` 实际结构体，验证应用衰减项后的净变化与双模式说明一致。需要真实 Campaign 才能运行的部分明确交由游戏测试。
- 官职收入移除：检查实际编译产物不含旧 patch 类型/旧模型（或不再注册），扫描当前运行时源码、UI、汉化中所有旧收入项；验证保留的官职功能、存档键与 XML 规则没有被误改。
- 日志、汉化：解析 XML 校验 key 唯一、模板变量对等；验证诊断分区转换、去重、玩家王国过滤与业务不受日志开关影响。

### 10.2 数值用例（必须执行）

纯函数使用 double 精度比较；例如常规样例 `abs(actual-expected) <= 1e-6`，float 集成结果按库存规模使用适当绝对/相对容差，并明确容差。不要先四舍五入 D 再扣除。

| ID | I | T | k | 预期 D | 目的 |
|---|---:|---:|---:|---:|---|
| M01 | -100 | 1500 | 0.02 | 0 | 负库存不额外衰减 |
| M02 | 0 | 1500 | 0.02 | 0 | 零库存 |
| M03 | 1499.9 | 1500 | 0.02 | 0 | 阈值以下 |
| M04 | 1500 | 1500 | 0.02 | 0 | 阈值恰好相等 |
| M05 | 1501 | 1500 | 0.02 | 0.0000133333333333 | 刚超过阈值，纯函数不整数取整 |
| M06 | 1750 | 1500 | 0.02 | 0.833333333333333 | 轻微超额 |
| M07 | 2250 | 1500 | 0.02 | 7.5 | 1.5 倍阈值 |
| M08 | 3000 | 1500 | 0.02 | 30 | 2 倍阈值 |
| M09 | 3000 | 1750 | 0.02 | 17.8571428571429 | 非整数衰减 |
| M10 | 4000 | 2000 | 0.02 | 40 | 不同阈值 |
| M11 | 4000 | 2250 | 0.02 | 27.2222222222222 | 瓦兰迪亚君主 |
| M12 | 4000 | 2500 | 0.02 | 18 | 阿塞莱君主 |
| M13 | 4000 | 3000 | 0.02 | 6.66666666666667 | 帝国君主 |
| M14 | 5000 | 1500 | 0.02 | 163.333333333333 | 严重超额 |
| M15 | 6000 | 3000 | 0.02 | 60 | 高库存 |
| M16 | 76500 | 1500 | 0.02 | 75000 | E=50T，保护边界 |
| M17 | 100000 | 1500 | 0.02 | 98500 | 保护限制，不扣至阈值以下 |
| M18 | 4000 | 1500 | 0.01 | 41.6666666666667 | XML 改系数能生效 |

额外断言：

- 对每个已配置 T，连续抽取 `I` 从 0 至 `100T`（包含阈值前后与保护边界），验证 `0 <= D <= max(0,I-T)`、D 随 I 单调不减，未达保护限制时超额翻倍使衰减变为四倍。
- 在正常固定 I 下验证较大的 T 不会产生较大的 D。相同 T、相同 I 不因玩家/AI身份产生不同 D。
- T 为 0、负数、NaN、Infinity；k 为 0、负数、NaN、Infinity；I 为 NaN、Infinity：配置/模型明确拒绝，无效运行时输入不污染原生结果。
- 极大但有限的原生 float 库存：衰减有限，不发生平方溢出、负数反转或 NaN；纯函数保护有效。
- 不要把上表 M05 的原生 float tooltip 显示值四舍五入为 0 当作函数错误；纯函数应保留精度，UI 由本体格式化。

### 10.3 文化/身份及配置用例

| ID | 场景 | 预期 |
|---|---|---|
| C01 | 七种文化配置加载 | 7 行且完整匹配第 1.2 节；系数均为 0.02 |
| C02 | 三个帝国分支王国 | 均采用 empire 3000/1500 |
| C03 | 帝国普通氏族 I=4000 | T=1500，D=83.333333... |
| C04 | 帝国君主氏族 I=4000 | T=3000，D=6.666666... |
| C05 | 帝国文化氏族加入瓦兰迪亚成为普通封臣 | T=2000，不使用氏族自身文化 |
| C06 | 原帝国君主变为普通氏族 | 下次计算改为 T=1500；更替时库存没有被额外扣除 |
| C07 | 瓦兰迪亚普通氏族成为君主 | 下次计算改为 T=2250 |
| C08 | 巴丹尼亚、诺德的君主及普通氏族 | 分别同阈值 1750、1500 |
| C09 | 雇佣兵/无王国/灭亡氏族/强盗 | 无本机制衰减；保留原生日变化 |
| C10 | 无地的正式王国成员 | 按普通氏族规则衰减 |
| C11 | 第三方未知文化 | 不猜测阈值，无新衰减，诊断有界 |
| C12 | 配置缺项、重复、非法值、解析失败 | 不发布半成品；明确配置错误，原生变化保留 |
| C13 | 先加载一份配置，再开始新 Campaign | 清除旧配置和日志观察状态；不存在跨档污染 |
| C14 | 玩家从一个王国加入另一个王国 | 业务按新王国文化，日志过滤随之变化 |
| C15 | 修改 XML 阈值后正常重启加载旧档 | 使用新阈值，不需要存档迁移或重新开档 |

### 10.4 原生集成与官职移除用例

| ID | 场景 | 预期 |
|---|---|---|
| I01 | 原生净收入 +12，T=1500、I=4000 | 计算结果约 -71.333333，说明项 D 约 -83.333333 |
| I02 | 原生净收入 +12，T=3000、I=4000 | 计算结果约 +5.333333 |
| I03 | 原生净收入 -4，T=1500、I=3000 | 结果 -34，原生负收入不被覆盖 |
| I04 | 原生净收入 +10，T=1500、I=1500 | D=0，日结算后库存 1510，非硬上限 |
| I05 | 原生每日变化 0，T=1500、I=3000 | 日结算 -30，库存 2970 |
| I06 | 模型 includeDescriptions true/false | 相同净结果；true 模式中有且仅有一个衰减项（D 大于原生容差时） |
| I07 | 连续多次打开 UI/反复调用模型 | 原生库存和影响力变更事件次数不变，不新增写入 |
| I08 | 正常每日 Clan tick | 原生 Action 一次应用完整净变化；不另扣 D |
| I09 | 一次性奖励 +500，库存已超阈值 | 原生即时增加 +500，不触发衰减或裁切 |
| I10 | 一次性投票、军团费用、外交支出 | 原有实际费用与行为保持一致 |
| I11 | `ExplainedNumber` 因子或限制（如当前支持环境存在） | 实际最终差额与 D 一致；不静默乘上额外 factor；保留说明 |
| I12 | 同一氏族同时任职多名 Hero | 无任职收入叠加；与无官职但同等原生条件的日变化相同 |
| I13 | 七种官职分别任职/解除 | 不增加/减少被动官职影响力收入；其余职能效果和任免正常 |
| I14 | 国王原生每日 +3、Immortal Charm、建筑/政策 | 原有原生来源保持，只有官职收入消失和新增自然衰减项 |
| I15 | 雇佣兵影响力兑现 | 仍执行原有规则，不叠加衰减 |
| I16 | 旧存档保存官职任命，加载新版 | 任职不丢失；库存没有即时扣除；下次正常日结算使用新机制 |
| I17 | 保存/退出/重新加载同一旧档或新档 | 无新增存档键、重复结算或清除原生影响力 |
| I18 | 两个非玩家王国均有超阈值氏族 | 两者均发生衰减，逐氏族日志仅玩家王国 |
| I19 | 诊断同区间连续多日、反复 UI | 无重复区间日志，无额外扣费 |
| I20 | 诊断进入/退出/跨区间，或角色变化 | 产生有限的带身份和阈值的记录；标签说明为预计值 |
| I21 | 玩家不属于任何王国 | 无逐氏族诊断，但其他王国衰减不受影响 |
| I22 | EN/CN 官职界面、原生影响力说明 | 七种官职无旧收入描述；衰减项双语正确，不显示原始 key |

### 10.5 真实存档运行验证（不能以编译通过代替）

使用用户正常可运行的游戏和测试存档，优先备份存档后在测试副本进行。不要在正式存档中通过修改库存来制造测试条件；如需测试高库存，在隔离测试存档使用已有调试方式，并明确注明。至少观察一个完整的氏族日结算周期（不同氏族的日 tick 可能错开），覆盖玩家氏族、AI 君主及 AI 普通封臣；建议再观察 10～30 游戏日以发现长期异常。收集真实前后影响力、原生日收入/支出变化和衰减解释，而非只截取最终库存推断。

建议运行记录表：

```text
Campaign day / Clan name / Kingdom / Culture / Ruler or ordinary
Influence before native daily evaluation / Threshold / Expected D
Native daily net excluding decay / Final net / Observed influence after settlement
Other influence actions between observations / UI explanation / log evidence
```

若同一观察区间还发生战斗、军团、投票等一次性变动，单独记录并排除其干扰；不要把它们误认成重复日衰减。运行期证据需要确认活动政治模型确实命中新 Postfix，并且真实游戏 DLL 的 `ExplainedNumber` 计算符合第 6.4 节。

若无法启动游戏或缺少测试存档，真实运行、Gauntlet UI、存档兼容、原生回调等验收必须标 `BLOCKED`（说明原因和待补证据），不能声称通过或已全部验收。禁止以额外日扣费路径绕过集成验证。

## 11. 构建、静态检查和最终验收

从仓库根目录运行。先确认实际项目文件和现有脚本参数（下列为已核查的项目路径和建议新增脚本命令）：

```powershell
Set-Location D:\workspace\bannerlord

dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj --no-restore -c Debug
# 若依赖未恢复，先按仓库现有流程 restore，再重新构建并记录实际结果。

pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-ClanInfluenceDecay.ps1
# 若拆成独立脚本，再执行：
# pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-OfficeInfluenceRemoval.ps1

# 运行现有受影响的回归测试；先确认脚本存在及其参数。
Get-ChildItem .\ModifiedPolitics\tests -Filter '*.ps1'
# 重点：封地投票/君主裁决、政治合作、官职及军团相关契约（实际存在的脚本）。

# 检查资源输出
Test-Path .\ModifiedPolitics\ModifiedPolitics\bin\Debug\netstandard2.0\ModuleData\clan_influence.xml

# 检查生产路径旧逻辑残留（不要把历史方案和备份当作失败）
rg -n 'OfficeInfluenceModel|OfficeInfluencePatches|GetDailyInfluencePerHolder|daily influence per holder|Holder.s clan influence|任职者所属家族每日影响力' ModifiedPolitics/ModifiedPolitics
rg -n 'ClanInfluenceCultureConfigs|MP_InfluenceNaturalDecay|rulerDecayThreshold|clanDecayThreshold|decayCoefficient' ModifiedPolitics
rg -n 'ChangeClanInfluenceAction|\.Influence\s*[-+*/]?=' ModifiedPolitics/ModifiedPolitics/ClanInfluence

git diff --check
git diff --stat
git status --short
git rev-parse HEAD
```

说明：`rg` 无匹配的退出码通常为 1，不应被误判为执行错误；对旧逻辑清理扫描，期望生产代码中无旧发放或旧显示引用。新目录的影响力写入扫描应无实际资源写入（可能出现解释性注释，要人工判断）。若旧 key 被保留作兼容而无运行时引用，记录理由。

### 11.1 交付清单

以下每项单独报告实际 `PASS` / `FAIL` / `BLOCKED`，附命令、关键结果或阻塞原因，不输出虚构的测试通过信息。

| 验收门 | 通过条件 |
|---|---|
| G01 范围 | 仅 ModifiedPolitics 相关生产/资源/测试文件变化，用户原变更未被覆盖 |
| G02 官职收入 | 7 类官职无新增被动影响力；旧 patch/旧发放模型不再执行 |
| G03 官职表现 | 英中 UI 和日志不再显示 +1/+5；任免、其他职能和存档结构未改 |
| G04 配置 | 七种文化 14 个阈值及 0.02 系数准确，注册及输出路径正常 |
| G05 纯函数 | 数值、单调性、输入校验、保护限制通过 |
| G06 角色与文化 | 君主/普通、跨文化、雇佣兵、无王国等资格正确 |
| G07 原生接入 | 真实活动模型接入且 UI/日结算数值一致，不重复扣费 |
| G08 收支边界 | 一次性奖励/支出不受额外干扰，不存在库存硬上限 |
| G09 存档 | 新旧档读取、保存、重载，官职与影响力状态保持 |
| G10 日志 | 关键配置诊断和有界玩家王国内观察日志；全部王国业务生效 |
| G11 构建与测试 | Debug 编译及新增/受影响回归测试实际执行结果 |
| G12 代码质量 | 文件级与方法级注释、汉化占位符、`git diff --check`、最终 diff 审阅 |

### 11.2 最终回复格式

Codex 实施后提供：实际 HEAD/分支及工作区变更状态；删除/新增/修改的文件；核心公式与最终参数表；原生日结算接入位置、是否有其他活动模型/因子风险；官职 UI 与日志清理结果；构建及测试实际状态；真实存档尚未验证的内容、任何偏离方案的决策及理由。

本次不要自动 commit/push/deploy。用户后续明确要求部署时才执行仓库标准脚本，例如 `powershell.exe -NoProfile -ExecutionPolicy Bypass -File D:\workspace\bannerlord\tools\Deploy-Mods.ps1 -Modules ModifiedPolitics`（需要重新编译部署时按脚本约定另加 `-Build`）。提交与推送必须另行获得用户明确授权。

## 12. 本方案的已确认项与建议实现决策

**用户已确认的业务：** 取消王国官职给任职 Hero 所属 Clan 的每日影响力；按王国文化与君主/普通身份设置不同的衰减阈值；帝国君主阈值 3000 为最高；采用第 1.2 节全部七文化数值及此前统一的 0.02 二次衰减方案；阈值不是硬上限。无额外经济或政治模型调整。

**实现建议而非新增用户平衡需求：** 排除雇佣兵以保留其原生兑现规则；未知文化及配置加载失败保留原生变化并诊断；XML 类型及目录名称；将诊断分为 1.5T/2T 的观察区间，使用 Campaign 实例的非持久缓存防刷屏。诊断区间不影响实际扣减算法。以上建议不扩大资源写入范围。

**核查限制：** 本方案根据指定远端提交读取源代码与反编译文件整理，未访问用户本地 D 盘、真实当前 DLL、工作树、存档或执行游戏/编译。当前原生 `ExplainedNumber` 是否实际叠加非零因子、实际活动 `ClanPoliticsModel` 类型、诊断事件相对日结算顺序等须在施工时确认，不能把本文当作运行期证明。本方案制作没有修改或提交任何仓库源码。
