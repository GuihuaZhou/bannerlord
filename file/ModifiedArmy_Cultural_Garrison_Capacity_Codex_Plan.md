# ModifiedArmy｜七文化驻军编制差异化：Codex 施工方案

- 状态：参数已定稿，待施工；本文不是已实施的代码变更。
- 仓库：`GuihuaZhou/bannerlord`；核对基线：`27a1d1515e3363591a1c95ddfe547325d576263e`。
- 本地工作目录：`D:\workspace\bannerlord`。施工前执行 `git status --short`、`git rev-parse HEAD`，核对本地最新代码及未提交改动；若基线不同，以本地实际签名和现有实现为准，不覆盖无关修改。
- 实施范围：`ModifiedArmy`；`code/` 是原版参考源码，不是本轮运行时代码修改目标。

## 1. 目标与不可变约束

帝国、阿塞莱依赖较大规模职业常备军；瓦兰迪亚主要依靠土地换军役；其余文化按文明及土地富饶程度排列。五档顺序为帝国 > 阿塞莱 > 瓦兰迪亚 > 库赛特=斯特吉亚 > 巴旦尼亚=诺德。只调整驻军硬编制的四项来源：基础编制、城镇额外编制、城墙容量、兵营容量。采用加法方案 A2，禁止最终编制再乘文化倍率。

**文化唯一依据：`Settlement.Culture`。** Clan、王国、领主、总督文化均不参与这四项计算；异文化统治不额外降低容量。易主、重新分封、加入/退出王国本身不改变四项容量；领袖技能或总督变更仍可按原逻辑改变实际总上限。港口城镇采用普通城镇容量配置，不为港口另设配置。

下列内容必须保持现状：

- `MinimumResidentGarrisonCount = 75`，无文化差异；它仍是既有驻军保护/抽调规则，而非强制生成75人。
- 内陆/敌对边境自动补员及接收上限 75%/85%，外援警戒线 50%/75%；保留既有 XML 可配置性、判定及取整，不重写比例。
- 领袖统御技能、总督 CorpsACorps/VeteransRespect 特长的原始调用与参数；不硬编码技能公式。
- 职业兵训练、文化匹配惩罚、可招等级、封建兵供养及征召、俘虏归顺、AI兵源权重、财政工资、粮食、民兵、其他 Party 编制、建筑建设成本与防御属性、兵营工资减免、城墙俘虏容量、训练场经验及其他建筑效果。
- 原有驻军超编、逃兵、裁军、调拨、外援、供粮护卫预留、旧存档处理；不新增即时裁军或补兵任务，不新增存档字段、配置文件、MCM/MCN 设置。

## 2. 现状与代码依据

以下 Mod 路径以 `ModifiedArmy/ModifiedArmy/` 为根。

| 文件/方法 | 核实的现有行为 | 本轮处理 |
|---|---|---|
| `common/common.cs` / `GarrisonConstants` L7–28 | Base=100、TownBonus=50；Barracks=20、TrainingField=20 常量未发现运行时引用 | 替换前两项的来源；确认无引用后清除遗留常量 |
| `PartyManagement/Models/NewPartySizeLimitModel.cs` L72–114 | 基础100；家族领袖统御；城镇+50；两个总督特长；调用 `Town.AddEffectOfBuildings(GarrisonCapacity, ref result)` | 唯一硬上限入口；替换四项，不变更其余步骤 |
| `common/MilitaryConfig.cs` L80–125、226–259、284–297、549–593、723–728、747–762 | `CulturalMilitaryDoctrine` 保存文化配置；`ParseDoctrine` 解析 Professional/Training；`GetDoctrine(Settlement)` 用 `settlement.Culture`；`NonNegativeInt` 校验；Manager 注册/清理 | 扩展现有配置及解析，不建立第二套配置管理器 |
| `ModuleData/militaryConfig.xml` L205–438 | 七文化现有 MilitaryDoctrine、Professional/Training、Fief 等 | 每个 Professional 节点增加 Garrison；其他原值不动 |
| `Main.cs` | LoadXML(MilitaryConfigs) 后 RequireActiveConfig，再注册 NewPartySizeLimitModel | 复用已有加载生命周期 |
| `Garrison/Models/GarrisonRecruitmentCapacity.cs` L24–26、101–240 | 硬容量、自动补员/调拨余量、上下目标统一读取 PartySizeLimit 或模型；运粮护卫计入有效人数 | 不改变逻辑，做联动回归 |
| `Recruitment/Services/GarrisonRecruitmentExecutionService.cs` | 实际招募检查硬余量、软余量、每日额度及预算 | 不修改 |
| `ForceManagement/Models/ForceManagementModels.cs` / GarrisonDefenseRequirementModel | 防守警戒线读 GetLowerTarget；普通领主抽调另有75人常驻保护 | 不修改 |
| `ForceManagement/Transport/ReinforcementDispatchModel.cs` | 外援来源保护使用 max(75, defense.MinimumCount)，目的地读调拨余量 | 不修改 |
| `Recruitment/Preferences/Models/ProfessionalRecruitmentEligibilityModel.cs` L25–76 | 职业兵模板及基础训练使用定居点文化，文化组合决定训练效率和可招等级 | 不修改 |
| `code/DefaultBuildingTypes.cs` L382–411、501–530 | 原版四个建筑有 GarrisonCapacity；其他效果独立 | 只作参考，不编辑 |
| `code/Town.cs` L755–761 | AddEffectOfBuildings 遍历建筑并调用 AddEffectOfBuilding | 注意不能在原有全量容量上再叠加新值 |
| `code/BuildingType.cs` L111–201 | 全局 BuildingType；GetBaseBuildingEffectAmount(effect, level) 和 GetExplanationAtLevel(level) 均无定居点参数 | 不全局修改共享 BuildingType；UI 需在有定居点上下文的层接入 |
| `code/TownManagementVM.cs` L27–35、69–128；`code/SettlementBuildingProjectVM.cs` L16–31 | 建筑项目 VM 构造函数接收 Building 和 Settlement，管理界面通过 ProjectSelection 刷新 | 建筑 UI 定位入口；基类的确切说明调用需本地反编译核实 |

原有城镇基础150、城堡基础100。城镇城墙及兵营分别 +60/90/120；城堡城墙 +50/75/100，兵营 +20/40/80；无建筑级别为0时无容量加成。训练场和守卫所不提供 GarrisonCapacity。满级建筑不计技能，原城镇390、城堡280。

## 3. 最终配置（不得自行调参）

| 文化 ID | 基础 | 城镇额外 | 城镇城墙 L1/L2/L3 | 城堡城墙 L1/L2/L3 | 城镇兵营 L1/L2/L3 | 城堡兵营 L1/L2/L3 |
|---|---:|---:|---|---|---|---|
| Culture.empire | 150 | 100 | 30/45/60 | 25/40/50 | 60/90/120 | 30/60/90 |
| Culture.aserai | 140 | 80 | 25/40/55 | 25/35/45 | 50/75/105 | 25/50/80 |
| Culture.vlandia | 115 | 35 | 25/35/50 | 25/35/45 | 30/50/65 | 15/30/50 |
| Culture.khuzait | 105 | 25 | 20/30/45 | 20/30/40 | 20/35/50 | 10/25/40 |
| Culture.sturgia | 105 | 25 | 20/30/45 | 20/30/40 | 20/35/50 | 10/25/40 |
| Culture.battania | 100 | 15 | 20/30/40 | 20/25/35 | 15/25/35 | 10/15/20 |
| Culture.nord | 100 | 15 | 20/30/40 | 20/25/35 | 15/25/35 | 10/15/20 |

等级数值是该级总加成，不是升级增量。L0 = 0；L1~L3 直接索引。无额外文化倍率。基础编制对城堡和城镇均生效，TownBonus 仅 IsTown 生效。

### 3.1 XML 结构

在每个已存在的 `Culture/Professional` 中新增如下子节点，保留 Training 等现有子节点，禁止另建一个 Professional 或复制 Culture 节点。以下为七组完整的新节点（外层 Culture 仅用于指明位置，合并而非替换）。

```xml
<!-- Culture.empire / Professional -->
<Garrison baseSize="150" townBonus="100">
    <Town>
        <Fortifications level1="30" level2="45" level3="60"/>
        <Barracks level1="60" level2="90" level3="120"/>
    </Town>
    <Castle>
        <Fortifications level1="25" level2="40" level3="50"/>
        <Barracks level1="30" level2="60" level3="90"/>
    </Castle>
</Garrison>
<!-- Culture.aserai / Professional -->
<Garrison baseSize="140" townBonus="80">
    <Town>
        <Fortifications level1="25" level2="40" level3="55"/>
        <Barracks level1="50" level2="75" level3="105"/>
    </Town>
    <Castle>
        <Fortifications level1="25" level2="35" level3="45"/>
        <Barracks level1="25" level2="50" level3="80"/>
    </Castle>
</Garrison>
<!-- Culture.vlandia / Professional -->
<Garrison baseSize="115" townBonus="35">
    <Town>
        <Fortifications level1="25" level2="35" level3="50"/>
        <Barracks level1="30" level2="50" level3="65"/>
    </Town>
    <Castle>
        <Fortifications level1="25" level2="35" level3="45"/>
        <Barracks level1="15" level2="30" level3="50"/>
    </Castle>
</Garrison>
<!-- Culture.khuzait / Professional -->
<Garrison baseSize="105" townBonus="25">
    <Town>
        <Fortifications level1="20" level2="30" level3="45"/>
        <Barracks level1="20" level2="35" level3="50"/>
    </Town>
    <Castle>
        <Fortifications level1="20" level2="30" level3="40"/>
        <Barracks level1="10" level2="25" level3="40"/>
    </Castle>
</Garrison>
<!-- Culture.sturgia / Professional -->
<Garrison baseSize="105" townBonus="25">
    <Town>
        <Fortifications level1="20" level2="30" level3="45"/>
        <Barracks level1="20" level2="35" level3="50"/>
    </Town>
    <Castle>
        <Fortifications level1="20" level2="30" level3="40"/>
        <Barracks level1="10" level2="25" level3="40"/>
    </Castle>
</Garrison>
<!-- Culture.battania / Professional -->
<Garrison baseSize="100" townBonus="15">
    <Town>
        <Fortifications level1="20" level2="30" level3="40"/>
        <Barracks level1="15" level2="25" level3="35"/>
    </Town>
    <Castle>
        <Fortifications level1="20" level2="25" level3="35"/>
        <Barracks level1="10" level2="15" level3="20"/>
    </Castle>
</Garrison>
<!-- Culture.nord / Professional -->
<Garrison baseSize="100" townBonus="15">
    <Town>
        <Fortifications level1="20" level2="30" level3="40"/>
        <Barracks level1="15" level2="25" level3="35"/>
    </Town>
    <Castle>
        <Fortifications level1="20" level2="25" level3="35"/>
        <Barracks level1="10" level2="15" level3="20"/>
    </Castle>
</Garrison>
```

### 3.2 配置解析要求

在 `common/MilitaryConfig.cs` 增加轻量只读配置类型（建议 `GarrisonCapacityConfig`、`GarrisonBuildingCapacityConfig` 或等价结构），由 `CulturalMilitaryDoctrine.Garrison` 持有。使用现有 `ParseDoctrine`、`Required`、`NonNegativeInt` 与 Manager。不要建立新的单例、Saveable 类型或运行期可写数组接口。支持城镇/城堡各自的两个建筑等级表，港口复用 Town。

- 基础编制 >=100；其余参数非负整数；各建筑 L1 <= L2 <= L3；检查重复节点、缺失字段、整数溢出，错误应包含文化 ID 及 XML 路径。不要将错误值默默 Clamp 成合法值。
- 本方案建议七文化的 Garrison 必填，缺失/残缺配置按现有必填配置机制报错；新版 XML 与 DLL 一起发布。旧存档不依赖旧 XML 结构，不需迁移。若用户以后明确要求兼容第三方旧版自定义 XML，再另行设计，不在本轮静默回退旧参数。
- 不改变现有 `GetDoctrine` 对未知文化的失败策略；不以 Clan/Kingdom 或帝国默认值代替未知定居点文化。新配置应随现有生命周期加载和清理，不跨 Campaign 缓存 Settlement 实例。

## 4. 施工实现

### 4.1 单一容量解析器

建议放置 `Garrison/Models/CulturalGarrisonCapacityModel.cs`，或采用现有目录中等价的小型纯逻辑 helper。提供共享入口，供实际模型和 UI 调用：

```csharp
// 示意签名，不是已验证可直接编译的实现。
int GetBaseSize(Settlement settlement);
int GetTownBonus(Settlement settlement); // 城堡返回0
bool TryGetBuildingCapacity(Settlement settlement, BuildingType type,
    int level, out int capacity);
```

从 `MilitaryConfigManager.Instance.RequireActiveConfig().GetDoctrine(settlement).Garrison` 获取配置。识别四种建筑使用 `DefaultBuildingTypes.SettlementFortifications`、`CastleFortifications`、`SettlementBarracks`、`CastleBarracks`，并验证与定居点类型一致。level=0 返回0；1~3 取对应值。无关建筑返回 false，而不是声称所有建筑效果均为零。对异常等级沿用已验证的本体等级约束或安全处理并记录诊断，不导致索引异常。不得读 `Settlement.CurrentSettlement` 作为实际模型的文化来源，也不得使用玩家文化作为默认。

### 4.2 修改 NewPartySizeLimitModel

保留 `CalculateGarrisonPartySizeLimit(Settlement,bool)` 的覆盖及原有技能调用顺序；保留 `GetPartyMemberSizeLimit` 中运输队/运粮队等其他 Party 分支。仅替换基础与城镇值，并改造 `AddSettlementProjectBonuses`。

```csharp
// 原签名和文本对象保持；仅示意目标逻辑。
var result = new ExplainedNumber(GetBaseSize(settlement),
    includeDescriptions, _baseSizeText);
SkillHelper.AddSkillBonusForCharacter(
    DefaultSkillEffects.LeadershipGarrisonSizeBonus,
    settlement.OwnerClan.Leader.CharacterObject, ref result);
if (settlement.IsTown)
    result.Add(GetTownBonus(settlement), _townBonusText, null);
AddGarrisonOwnerPerkEffects(settlement, ref result);
AddSettlementProjectBonuses(settlement, ref result);
return result;
```

`AddSettlementProjectBonuses` 改为对实际 `settlement.Town.Buildings` 遍历：四种目标建筑读取共享 resolver，使用当前等级及本地化建筑名称 `result.Add`；跳过零加成。其他建筑仍委托原 `building.AddEffectOfBuilding(BuildingEffectEnum.GarrisonCapacity, ref result)`，以保留未知/第三方建筑可能提供的原始容量效果。施工前核实本地 DLL 的公开签名（仓库 `Town.cs` 已证实调用此方法）。若不可访问，设计等价的原始效果保留路径，不得因此丢弃其他建筑。原先整体 `Town.AddEffectOfBuildings(GarrisonCapacity)` 不可与新的四建筑加成并存，防止双算。仅处理 `GarrisonCapacity`；不得修改建筑对象的其他属性。

`includeDescriptions=true` 的 ExplainedNumber 需分别显示基础、城镇、城墙、兵营、原有技能/特长；不额外添加误导的文化倍率项。实际模型与 UI 读取同一配置，不硬编码任何七文化数值到 C#。

### 4.3 建筑 UI：必须完成，不能只改实际数值

已确认 `BuildingType.GetExplanationAtLevel(int)` 直接从共享 `_effects` 生成说明；`GetBaseBuildingEffectAmount(effect,level)` 同样无 Settlement 参数。因此不能全局 Postfix 这两个方法并靠玩家/当前城镇猜文化，更不能直接修改全局 `_effects`、重建 BuildingType 或在切换界面时临时改对象数据。

在本地先查看 `SettlementBuildingProjectVM` 的基类 `SettlementProjectVM`、`SettlementProjectSelectionVM`、`CampaignUIHelper` 以及 `code/GUI/Prefabs/TownManagement/DevelopmentItem.xml` 的实际绑定。仓库未提供 `code/SettlementProjectVM.cs`（读取返回404），不能假定其具体字段、说明方法或绑定名。使用现有编译引用中的 `TaleWorlds.CampaignSystem.ViewModelCollection.dll` 反编译验证；`TownManagementVM` 与 `SettlementBuildingProjectVM` 是已确认可定位入口。遵循项目现有 Harmony/UIExtenderEx 方式，优先在持有明确 Building、Settlement 的 VM 层修正容量说明。可用精确 Harmony patch 或已有 UI mixin；只在有必要时增加本地化条目。

UI 要求：当前级、下一级（若存在）、各级预览中的 GarrisonCapacity 都读取同一 resolver；对比增量若 UI 显示增量，使用新旧级差值而非该级总量；保留工资减免、俘虏容量及其他效果说明。优先复用 `str_building_effect_explanation` 的 GarrisonCapacity 文本，不替换整个提示导致其他行丢失，不做依赖中文/英文字符串的数字正则替换。只读查看其他领地时也必须使用该 VM 绑定的 Settlement；切换文化不同的定居点后 UI 即时正确刷新。若确切 hook 尚未定位，先继续本地反编译，不能把未完成 UI 标为验收通过。不得编辑 `code/` 下的反编译文件冒充修复。

### 4.4 下游与旧存档

`GarrisonRecruitmentCapacity`、AI 补员、俘虏归顺、跨城调拨、防守警戒及封邑兵转换等继续使用统一硬上限；确认 `Party.PartySizeLimit` 的原有缓存/刷新机制可读取更新值。容量低于当前人数时，新招募硬余量为0，自动补员仍遵循既有软上限；供粮护卫继续计入预留。不要额外删除任何驻军、改动供养/服役记录、回收 Hearth 或改变原版逃兵机制；原有超编后果保持现状并在旧存档实测报告中注明。75人保护线不变；本配置最小基础100，正常自动目标在未计建筑/技能时也不低于75。

### 4.5 清理及范围控制

全文 `rg 'GarrisonConstants|BaseGarrisonSize|TownGarrisonBonus|BarracksGarrisonBonus|TrainingFieldGarrisonBonus'`，确认无实际调用后清理四个旧常量，若类为空则删除该类而非整个 `common.cs`。同步 `ModifiedArmy/ARCHITECTURE.md` 的驻军编制及常量条目；不回改历史设计文档。新增 UI 文本时同步 `ModuleData/submodule_strings.xml`、`ModuleData/Languages/CNs/modifiedarmy-zho-CN.xml`（按项目现有机制），不要改无关翻译。

## 5. 验收矩阵

所有下表均**不计技能/特长**，为精确预期硬上限；测试可通过纯函数验证或从实际模型结果扣除原有技能/特长贡献。列“初级”=一级城墙+无兵营，“中级”=二级城墙+二级兵营，“满级”=三级城墙+三级兵营。

| 文化 | 城镇初级 | 城镇中级 | 城镇满级 | 城堡初级 | 城堡中级 | 城堡满级 |
|---|---:|---:|---:|---:|---:|---:|
| 帝国 | 280 | 385 | 430 | 175 | 250 | 290 |
| 阿塞莱 | 245 | 335 | 380 | 165 | 225 | 265 |
| 瓦兰迪亚 | 175 | 235 | 265 | 140 | 180 | 210 |
| 库赛特/斯特吉亚 | 150 | 195 | 225 | 125 | 160 | 185 |
| 巴旦尼亚/诺德 | 135 | 170 | 190 | 120 | 140 | 155 |
| 旧实现 | 210 | 330 | 390 | 150 | 215 | 280 |

### 5.1 自动补员与保护线（无技能、满级）

| 文化 | 城镇硬上限 | 内陆75% | 边境85% | 城堡硬上限 | 内陆75% | 边境85% |
|---|---:|---:|---:|---:|---:|---:|---:|
| 帝国 | 430 | 322 | 365 | 290 | 217 | 246 |
| 阿塞莱 | 380 | 285 | 323 | 265 | 198 | 225 |
| 瓦兰迪亚 | 265 | 198 | 225 | 210 | 157 | 178 |
| 库赛特/斯特吉亚 | 225 | 168 | 191 | 185 | 138 | 157 |
| 巴旦尼亚/诺德 | 190 | 142 | 161 | 155 | 116 | 131 |
| 旧实现 | 390 | 292 | 331 | 280 | 210 | 238 |

上述是数学期望；游戏原方法以 float ratio 和 Floor/Ceiling 计算，验收应直接使用原方法并保留其既有取整行为，不为了匹配表格而改算法。外援警戒应继续使用原有 Ceil(50%/75%)。75人常驻保护独立不变。

### 5.2 必测场景

1. 七种文化、两种定居点类型、城墙0~3×兵营0~3 全组合，理论 224 组；0级城墙可作纯函数边界测试，正常游戏城墙起始一级。检查建筑等级总值、无重复累加、港口复用 Town。
2. 同文化/异文化 Clan 与王国、三者皆异、无王国 Clan：四项容量只由 Settlement.Culture 决定；技能/总督固定条件下相同结果。帝国城镇三级建筑易主瓦兰迪亚，仍430；反向仍265。旧职业兵文化效率与可招等级不变。
3. 原领袖统御加成和两个总督特长单独/同时存在：新旧模型差值只能来自四项容量；总督特长仍分别+30、+20（需符合原条件）。
4. 建筑升级、重开城镇管理、切换不同文化、只读查看非玩家领地：实际驻军硬上限及说明一致；城墙俘虏容量、兵营工资减免、训练场经验/民兵等不变。
5. 自动职业兵与俘虏招募开关独立；在硬/软上限附近、无驻军 Party、运粮护卫外出、领主捐兵/抽调、跨城增援、封邑兵转换等路径验证容量，不更改原审批逻辑。
6. 旧存档已有超编驻军（重点瓦兰迪亚、库赛特、斯特吉亚、巴旦尼亚、诺德）；读取后不新增即时裁减、不重复扣 Hearth，观察原有超编处理及退出重进一致性。正常存档、开新档、切换 Campaign 均不新增保存字段。
7. 配置负值、缺失、重复、非整数、降序、溢出：明确拒绝；七组有效配置全部加载。检查未改变 Training、MilitaryDoctrine、Fief、AI 及其他 XML 节点。
8. 回归运输/运粮 Party 编制、其他领主 Party 编制和工资/粮食模型；确认未因本次容量改动出现额外逻辑变化（人数变化带来的自然工资/粮食变化不属于回归失败）。

## 6. 施工顺序与交付

1. 本地核对最新代码、原版实际 DLL 及工作区，查清 UI hook 和建筑 effect API；不因本方案中的示意签名而制造不存在的 API。
2. 添加七文化 XML、配置类型/解析/校验；测试配置读取。
3. 实现共享 resolver，改造 NewPartySizeLimitModel，验证全部数值；保持已存在模型注册。
4. 实现建筑说明与驻军 tooltip 一致性，验证异文化及上下级预览。
5. 清理旧常量与同步架构说明，完成编译及回归测试。

本地编译命令（按项目现有 SDK、游戏 DLL 和 `harmony/0Harmony.dll` 配置；不改 Harmony 引用）：

```powershell
Set-Location D:\workspace\bannerlord
dotnet build .\ModifiedArmy\ModifiedArmy\ModifiedArmy.csproj -c Release
git diff --check
git status --short
```

如本地需部署测试，复用现有脚本：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File D:\workspace\bannerlord\tools\Deploy-Mods.ps1 -Modules ModifiedArmy
```

Codex 交付时报告：实际修改文件、核心调用链、配置验证、数值验证、UI hook 的真实签名及依据、编译结果、实际游戏回归结果（不能运行的项目明确标为未验证）、旧存档超编观察。不要把编译成功等同于游戏验证。不要擅自提交或修改无关文件。建议单独一个 commit，待用户确认后提交。

## 7. 本方案的证据边界

已在远程 GitHub 基线核对实际容量模型、XML 配置解析、原版建筑配置与共享 BuildingType 说明实现；未获得本地未提交代码、实际游戏 DLL 或存档。`SettlementProjectVM.cs` 远程读取404，具体 UI patch 目标须按本地 DLL 验证。配置类/共享 resolver 的命名、必填配置校验策略、保留未知建筑原效果及 UI 施工路径是本文为实现所选的技术设计，不是现存仓库实现；七文化数值、文化归属和不修改范围为讨论定稿。未修改 Git 仓库、未编译/部署。若发现本地 API 与基线不同，记录差异并采取最小适配，不扩大需求。

参考：[GitHub 基线](https://github.com/GuihuaZhou/bannerlord/tree/27a1d1515e3363591a1c95ddfe547325d576263e)、[容量模型](https://github.com/GuihuaZhou/bannerlord/blob/27a1d1515e3363591a1c95ddfe547325d576263e/ModifiedArmy/ModifiedArmy/PartyManagement/Models/NewPartySizeLimitModel.cs)、[配置解析](https://github.com/GuihuaZhou/bannerlord/blob/27a1d1515e3363591a1c95ddfe547325d576263e/ModifiedArmy/ModifiedArmy/common/MilitaryConfig.cs)、[容量下游](https://github.com/GuihuaZhou/bannerlord/blob/27a1d1515e3363591a1c95ddfe547325d576263e/ModifiedArmy/ModifiedArmy/Garrison/Models/GarrisonRecruitmentCapacity.cs)、[建筑定义](https://github.com/GuihuaZhou/bannerlord/blob/27a1d1515e3363591a1c95ddfe547325d576263e/code/DefaultBuildingTypes.cs)、[建筑说明](https://github.com/GuihuaZhou/bannerlord/blob/27a1d1515e3363591a1c95ddfe547325d576263e/code/BuildingType.cs)。
