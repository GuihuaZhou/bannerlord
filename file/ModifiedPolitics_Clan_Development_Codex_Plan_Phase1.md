# ModifiedPolitics：AI 生育、分家倾向与氏族谱系基础施工方案（第一期）

**状态：可交给 Codex 施工的设计规格；不是已实现代码。**  
**仓库：** `GuihuaZhou/bannerlord`，`main`，核查基线 `400fb6968f1cdedbcc41b08b61c18766e0aee11b`（2026-12-12 08:45:09 UTC，`feat(ModifiedPolitics): add influence decay and widen vote buttons`）。  
**目标模块：** `ModifiedPolitics`。本地工作区：`D:\workspace\bannerlord`。  
**实施范围：** AI 生育概率调整、成年贵族人口统计、每周分家倾向、氏族谱系持久化及查询基础。  
**重要边界：本期绝不实际分家，不创建 Clan，不转移 Hero、封地、金币或部队，不变更任何内政决策。**

---

## 0. 给 Codex 的施工指令

以本文件为本期明确业务需求，结合当前仓库源码和根目录 `AGENTS.md` 施工。按下文阶段完成同一批工作，不把此前讨论中的废弃方案当成兼容要求。用户要求的是可施工方案；本文件编写时未修改仓库、未编译、未部署。Codex 执行时先检查本地 HEAD 和工作树，若比基线更新，重新核对受影响调用链并保留用户改动，不回退到基线。

- 阅读根 `AGENTS.md` 及实际适用的目录级规则；本次不修改 ModifiedArmy，无需以其专有组织规则替代本模块规则。如必须修改跨模块边界，先说明原因，本期原则上不得这样做。
- 业务域优先，所有新类按职责放在 `ClanDevelopment`；模型纯计算，Behavior 管事件与存档，Service 管查询或业务写入口，Patch 仅适配本体。
- 所有新文件加简洁文件头注释，关键公共/内部 API、存档、事件和 Harmony 方法加英文 XML 文档注释。
- 不动原有 SaveId、字段编号、SyncData 键、现有政策公式、其他模块配置和 UI。新增类型必须检查全仓库 ID 冲突；不得假设已有容器可以重复注册。
- 采用现有日志系统和本地化机制，不新建日志框架。业务对所有适用 AI 生效，日志仅玩家所在王国内；无王国时抑制逐实体日志。系统级兼容性失败只按生命周期输出一次。
- 先实现，再执行可运行的测试和构建，报告 `PASS / FAIL / BLOCKED` 及实测证据；不能将构建成功等同于游戏运行或存档通过。未经用户明确授权不提交、不推送、不部署。不要清理或覆盖无关未提交修改。

## 1. 冻结需求与废弃方案

### 1.1 需求决策表

| 事项 | 本期最终规则 |
|---|---|
| 生育目标 | 以游戏中有效成活后代近似历史上存活到较大年龄/成年的后代数量，不模拟历史全部出生数；初始调参目标多数家庭 2–4 个后代，整体约 3–4 个（非硬约束、非历史统计结论） |
| 生育影响 | 固定基础系数、年龄、已有子女数、Virile 技能；夫妻接触条件沿用本体 |
| 禁止生育影响因素 | Clan 人数、Clan Tier、封地、分家倾向、谱系、王国、财富，均不得进入新的概率公式 |
| 玩家保护 | 玩家本人、配偶及玩家氏族采用本体生育逻辑；AI 分家倾向也不作用于玩家氏族（保守边界，待用户若希望扩大范围再调整） |
| 分家观察 | 只观察普通 AI 贵族氏族，不实际分家 |
| 人口口径 | 计数存活成年贵族；未成年单独统计但不影响倾向；死亡、同伴、模板不计 |
| 成年阈值 | **8**（最新讨论取代旧 12；成年人数严格大于 8 才累积） |
| 分家倾向 | 0–100，初始化 0，每个游戏周一次；≤8 人衰减，>8 人增加；人口越多越快、封地越多越慢 |
| 封地口径 | 城镇和城堡等价计 1，所属村庄不单独计算 |
| 倾向达到 100 | 保持 100；既不分家、也不清零，不创建待执行任务 |
| 谱系 | 记录直接主家；保留历史关系，允许已故 Hero 作为将来分家谱系根节点；本期建立持久化及查询 API，不从现有血缘猜造历史 |
| 内政 | 仅保存/查询；不修改投票、分封、王国接纳、婚姻、军事或财政 |

明确删除旧设计：人口承载力、人口压力、按氏族人数变化的生育概率、15 名总人口硬上限、12 名成年人口触发值、持续超员 56 天检查、胎儿名额预留、双胞胎限制、按人口限制婚姻。本期也不引入实际分家冷却期，避免持久化尚无业务用途的字段；将来分家执行期再设计。

### 1.2 模块归属决策及边界

当前仓库同时存在 `ModifiedFamily`（婚姻、收养、家族交互）和 `ModifiedPolitics`（氏族政治、财政、封地分配等）。之前讨论约定 `ModifiedPolitics/ClanDevelopment`，本期继续沿用，避免拆成两个模块后新增依赖与启用顺序问题。生育概率调整亦由该域统一管理，未来若决定将生育独立迁入 ModifiedFamily，应另做迁移设计，不在本期同时挂两份补丁。

已核查 `ModifiedFamily/ModifiedFamily/Main.cs`：注册 `ModifiedMarriageModel` 与 `FamilyCampaignBehavior`；`ModifiedFamily/SubModule.xml` 未声明依赖 ModifiedPolitics；`ModifiedPolitics/SubModule.xml` 只声明 ModifiedArmy 依赖。保持该方向，不增加两模块之间的 DLL 引用或 SubModule 依赖。ModifiedFamily 自定义收养记录由其自己维护，不重复造一份关系数据。本期不调用它的内部服务。

## 2. 仓库现状与 native 调用链（实施前再次核对）

以下路径以仓库根为基准，反编译文件仅作参考，**不得编辑 `code/` 以达到运行时修改目的**。

| 文件 | 核查发现 / 施工用途 |
|---|---|
| `AGENTS.md` | 会话预检、职责划分、存档兼容、日志、本地化、构建部署规范 |
| `code/DefaultPregnancyModel.cs` | `GetDailyChanceOfPregnancyForHero(Hero)`：原始概率、年龄、Clan Tier、AliveLords、Virile |
| `code/PregnancyModel.cs` | 抽象怀孕模型和分娩参数；无需重写所有属性 |
| `code/PregnancyCampaignBehavior.cs` | `DailyTickHero` → `RefreshSpouseVisit` → 位置判定 → 概率 → `MakePregnantAction.Apply`；已孕和分娩另走原流程 |
| `code/HeroCreator.cs` | `DeliverOffSpring`：非玩家父母的后代归父亲 Clan；不修改 |
| `code/Hero.cs` | `IsAlive` 等价 `!IsDead`；`IsLord` 为 `Occupation.Lord`；`Clan` getter 优先 CompanionOf；原生亲属关系字段 |
| `code/Clan.cs` | `Clan.All` 来源为 `Campaign.Current.Clans`；`AliveLords` 为缓存，不以年龄过滤；`Fiefs` 缓存城镇/城堡，村庄另加到 Settlements |
| `code/DefaultAgeModel.cs` | 原版成年年龄 18，实际判断应使用活动 AgeModel.HeroComesOfAge |
| `code/DefaultPerks.cs` | Virile PrimaryBonus 为 0.30，任一方有技能即一次加成 |
| `code/Campaign.cs` | `DailyTick` 按 `CampaignStartTime.ElapsedDaysUntilNow % CampaignTime.DaysInWeek == 0` 触发全局 `WeeklyTick` |
| `code/CampaignEvents.cs` | `WeeklyTickEvent` 类型为无参 `IMbEvent`；`DailyTickClanEvent` 是逐氏族每日事件 |
| `code/KillCharacterAction.cs` | Hero 死亡会清除当前 Spouse，历史配偶仍可在 ExSpouses 中查找 |
| `code/AdoptHeroAction.cs` | 本体收养可写 Father/Mother；ModifiedFamily 的自定义收养路径另存收养关系、保留原生血缘 |
| `ModifiedPolitics/ModifiedPolitics/Main.cs` | `OnSubModuleLoad` 使用 Harmony PatchAll；`OnGameStart` 注册 Campaign model 和 behavior；现有各模块启动逻辑保留 |
| `ModifiedPolitics/ModifiedPolitics/ModifiedPolitics.csproj` | SDK 项目，netstandard2.0、LangVersion latest、Lib.Harmony 2.4.2；引用本地 TaleWorlds DLL 和 ModifiedArmy；新 .cs 默认被编译 |
| `ModifiedPolitics/ModifiedPolitics/ClanInfluence/Behaviors/ClanInfluenceDiagnosticsBehavior.cs` | Campaign 范围实例、事件订阅、按玩家王国过滤、状态变化日志参考 |
| `ModifiedPolitics/ModifiedPolitics/ClanInfluence/Diagnostics/ClanInfluenceDiagnostics.cs` | `TextObject` + `ModLogger.FileInfo/FileDebug/FileWarn`、ShouldLog 参考 |
| `ModifiedPolitics/ModifiedPolitics/SettlementEconomy/Behaviors/SettlementPopulationBehavior.cs` | `SyncData`、旧档初始化、会话事件参考 |
| `ModifiedPolitics/ModifiedPolitics/SettlementEconomy/Persistence/SettlementPopulationSaveDefiner.cs` | 自定义类及 Dictionary 容器注册参考 |
| `ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Persistence/SettlementAllocationSaveDefiner.cs` | 现有 SaveableTypeDefiner 规则参考 |
| `ModifiedPolitics/ModifiedPolitics/Utils/ModLogger.cs` | 现有 ModLogger；文件名 `ModifiedPolitics.log`，MCM 独立屏幕/文件等级；核对实际命名空间 `ModifiedPolitics.Tool` |
| `ModifiedPolitics/ModifiedPolitics/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml` | 简中字符串；基文本用 `{=ID}English`，占位符对齐 |
| `ModifiedPolitics/tests/Test-ClanInfluenceDecay.ps1` | 反射调用实际生产程序集的模型测试示例 |
| `ModifiedFamily/ModifiedFamily/Adoption/Execution/AdoptionExecutionService.cs` | 自定义收养只转 Clan 并记录 adoptive kinship，不要求修改生物学父母；本期不涉入 |

### 2.1 本体生育公式及问题

本体：设女性年龄 A，历史子女数 C，Clan Tier 为 L，存活领主数量 N，T=4+4L。

```
K = 非玩家夫妻 ? min(1, (2*T-N)/T) : 1
Pnative = 0.12 * (1.2 - 0.04*(A-18)) / (C+1)^2 * K
Pnative *= (夫妻任一方 Virile ? 1.30 : 1)
```

本体使用 `hero.Children.Count`，不是当前婚姻共同子女数；没有存活过滤。人口 K 可以为零甚至负值；我们不是把负值修正后再利用它，而是对适用 AI 完全移除 K。不可用 Postfix 将 `__result / K` 还原：K 为零、负数和浮点误差都可能使公式失效。原方法先访问 `hero.Clan.Tier`、`AliveLords`，后面又直接 `hero.Spouse.GetPerkValue`；因此对已知不完整输入需要在原方法运行前处理，单纯 Postfix 无法防止原生空引用。

`PregnancyCampaignBehavior.RefreshSpouseVisit` 在计算概率前执行 `CheckAreNearby`；同定居点/同部队可以满足接触，否则非玩家氏族有 20% 机会满足接触。不要再次乘 0.2，否则重复衰减；不要另外抽一次随机数，不新增每日怀孕 Behavior。分娩流程由本体管理，尤其存档中的 `_heroPregnancies`、`Hero.IsPregnant` 均不修改。

### 2.2 本体 Hero 亲属存档结构

| 字段 | 类型 | 本体 SaveableField |
|---|---|---:|
| `_father` | Hero 引用 | 700 |
| `_mother` | Hero 引用 | 710 |
| `_exSpouses` | MBList<Hero> | 720 |
| `_spouse` | Hero 引用 | 730 |
| `_children` | MBList<Hero> | 740 |

原生父母 setter 会加入父母 Children；Spouse setter 维护双向引用并保存旧配偶；Siblings 为动态计算。`AutoGeneratedInstanceCollectObjects` 收集上述引用。Hero 亲属本质是关系图，并非严格树（双亲、双向配偶和可能重叠路径）。**不额外持久化 Hero 家谱。** 将来分家需按有向后代路径抽取完整支系，并对死亡根、历史配偶、再婚及跨氏族成员做约束；本期仅留 `BranchRootHeroId` 元数据，绝不实现抽取/迁移。

## 3. 代码目录与职责

建议新增（同一 .cs 可适当合并小型纯 DTO，但不要用空壳服务或 partial 伪拆分）：

```text
ModifiedPolitics/ModifiedPolitics/ClanDevelopment/
├── Models/
│   ├── AiPregnancyChanceModel.cs            # 固定生育公式及输入校验
│   └── ClanSplitTendencyModel.cs             # 倾向纯函数
├── Patches/
│   └── NativePregnancyChancePatch.cs        # 单一 Harmony 入口与安全安装
├── Services/
│   ├── ClanPopulationService.cs             # 本体人口/封地快照
│   └── ClanLineageService.cs                # 谱系校验、查询、受控登记基础
├── Domain/
│   ├── ClanPopulationSnapshot.cs           # 不持久化
│   ├── ClanLineageData.cs                   # 可持久化历史记录
│   └── ClanDevelopmentRules.cs              # 集中固定常量（非额外配置系统）
├── Behaviors/
│   └── ClanDevelopmentBehavior.cs           # Campaign 状态、周事件、存档、查询入口
├── Persistence/
│   └── ClanDevelopmentSaveDefiner.cs
└── Diagnostics/
    └── ClanDevelopmentDiagnostics.cs
```

现有文件最小修改：`Main.cs`（新增定向补丁安装与注册 Behavior）、`modifiedpolitics-zho-CN.xml`（新增日志翻译）；新增 `ModifiedPolitics/tests/Test-ClanDevelopment.ps1` 和 `ModifiedPolitics/tests/ClanDevelopmentAcceptance.md`。如仓库实有技术文档应同步新增条目，但不随意重写历史设计文档。

本期不新增 MCM 页面、不新增 XML schema、没有新的 UI 菜单。数值集中于本域规则类，避免散布魔数；无需按 Clan/Culture 配置，也不新增一套配置 Manager。若用户日后要求配置化，再单独设计。无需修改 SubModule.xml、项目依赖和部署脚本；本地 csproj 使用 netstandard2.0，避免直接用可能仅 netstandard2.1 可用的 `Math.Clamp`、`float.IsFinite`、`Dictionary.TryAdd` 等 API，改用 Math.Min/Max、IsNaN/IsInfinity、TryGetValue 等已支持方法。

## 4. 阶段 A：AI 生育概率调整

### 4.1 业务公式（初始施工参数）

最终用户已确定机制，不曾锁定具体基准系数/指数。此处明确采用一组可测试的初值，后续根据实际存档再调参。年龄函数、基础值、Virile 沿用 native，子女数量衰减指数从 2 提高到 **2.5**，不改变本体怀孕周期、接触判定、男女、双胞胎、死胎、难产。没有每个夫妻的硬上限，也不人为抽取或保存「目标子女数」。

```
AgeFactor = 1.2 - 0.04*(A-18)
P = 0.12 * AgeFactor / pow(C+1, 2.5) * Kperk
Kperk = 任一方有 Virile ? 1+Virile.PrimaryBonus : 1
P = min(1, max(0,P))
A < 18 或 A > 45 => 0
```

- C 继续使用本体 `Children.Count` 的历史子女口径（含已故、已成年、前段婚姻的子女），不根据 Clan 和子女迁移改变，不因子女死亡而自动“补生”。这是本期选择，避免把历史成活目标误解为实时在世子女配额。未来如调整为存活数需单独验证死亡后出生反弹。已存在的子女不会被删除。
- 使用 double 中间计算，`C+1d` 避免 int 极值溢出；最后转 float，保证 [0,1]、有限值。年龄非法或计数非法不得产生正概率。数值测试应独立覆盖 18、45 和边界之外。
- 读取 native Perk 的 PrimaryBonus，不把 0.30 再当作另一个额外叠加。若夫妻双方都有技能，只应用一次。模型纯函数可接受 `bool hasVirile` 与 `double perkBonus`，由适配器取输入。
- 不影响玩家本人/配偶及玩家氏族贵族的原生正常输入。选择保护全玩家氏族是本期保守假设，区别于原生仅保护玩家本人及配偶免人口系数。
- 普通 AI 贵族氏族，包括王国成员和独立无地贵族；排除叛军、强盗、非贵族小家族/固定佣兵类（见 5.1）。若贵族临时效力佣兵，不因当前效力状态改变其家族生育。两位配偶应是正常存活贵族、Clan 非空且满足 AI 适用条件；若涉及玩家、特殊角色或外部模型，保留正常 native 路径。适用性只决定是否启用本模块，不可按人口/等级在同类 AI 中切换概率。

25 岁、无技能、满足接触条件、原生 K=1 的数值（百分比）：

| 已有子女 C | 原版 | 本期 |
|---:|---:|---:|
| 0 | 11.0400% | 11.0400% |
| 1 | 2.7600% | 1.9516% |
| 2 | 1.2267% | 0.7082% |
| 3 | 0.6900% | 0.3450% |
| 4 | 0.4416% | 0.1975% |
| 5 | 0.3067% | 0.1252% |
| 6 | 0.2253% | 0.0852% |

### 4.2 为什么采用 2.5（而非直接设 2 个孩子）

历史上各地区、时期、贵族阶层和儿童存活率差别很大；本期仅以历史成活后代作为设计原则，不把某个未经核实的历史均值作为事实或绝对阈值。本体 `AgingCampaignBehavior.IsItTimeOfDeath` 的自然衰老判定从 BecomeOldAge（原版 55）起，不能将现实婴幼儿死亡率直接等同于游戏儿童死亡率。因此优先控制创建后代的概率而不增加儿童死亡。

为检查初值，本方案编写时实际运行了独立 Monte Carlo（NumPy，30,000 对初始 25 岁无子女夫妻/场景，假定每年 84 游戏日、每天最多一次接触试验、36 日怀孕、原生双胞胎 3%、每个胎儿死胎 1%、母亲难产 1.5%，45 岁后停止怀孕并结算已孕；无技能、无其他死亡、无改嫁、无离婚、原生 K=1）。84 日是模拟假设，快速模式的实际时间推进和真实 AI 接触分布未核实，因此以下只是敏感性分析，并非游戏存档实测。

| 指数（系数 0.12） | 接触率 20%：平均活产子女 | 接触率 100%：平均活产子女 |
|---:|---:|---:|
| 2（原生 K=1） | 3.15 | 5.57 |
| 2.5（本期） | 2.64 | 4.41 |
| 3 | 2.28 | 3.65 |

取 2.5 是为了不过度压制长期出征夫妻，同时压低常同处家庭的第四/第五胎机会。20% 场景中约 41.1% 有 2 个孩子、41.1% 有 3 个、11.4% 有 4 个；100% 场景中约 37.8% 有 4 个、31.9% 有 5 个、14.1% 有 6 个及以上。后者仍有较多大户，**不能宣称已经保证平均 3–4 或每对只生 2–4 个**。移除原生 K 又可能提高原本高人口氏族的生育，实际人口净变化必须观察。若后续常同处家庭数量过多，可测试指数 2.75 或 3，而不是引入 Clan 人口抑制。本期不要擅自新增人口死亡/生育动态反馈。

### 4.3 Harmony 适配器设计

原生目标：`TaleWorlds.CampaignSystem.GameComponents.DefaultPregnancyModel.GetDailyChanceOfPregnancyForHero(Hero)`，实例、public、返回 float。采用 **Prefix**，对受管 AI 通过纯模型计算并设置 `ref float __result`，返回 false；对正常非受管输入返回 true 保留原方法。不要对虚方法使用不精确的名字搜索；不要对抽象 `PregnancyModel` 打补丁，不要复制/替换 `PregnancyCampaignBehavior`，不写 transpiler 修改多个 IL 常量。

考虑 `Main.OnSubModuleLoad` 已 `PatchAll(assembly)` 且未给各 Patch 加独立异常保护，为降低新增补丁不兼容使整个政治模块加载失败的风险，建议此补丁采用独立、明确的方法注册（不加 `[HarmonyPatch]` 被 PatchAll 再安装）：

1. 在已有 PatchAll 成功后，调用 `NativePregnancyChancePatch.TryInstall()`；使用专用稳定 owner，例如 `com.mod.ModifiedPolitics.ClanDevelopment.Pregnancy`。
2. 用 `AccessTools.DeclaredMethod` 或等价显式反射定位准确 `Hero` 参数，并核对非静态、非抽象、float 返回；验证 Prefix 签名。
3. 检查同 owner/同方法是否已经注册；有则不重复；正常安装后确认 PatchInfo 实际包含该 Prefix。安装失败仅关闭本项增强、输出一次系统级错误；不要 UnpatchAll、不卸其他补丁、不影响原有 Behavior。
4. Campaign 会话就绪时检查活动 `Campaign.Current.Models.PregnancyModel`；只支持 **活动类型确为 DefaultPregnancyModel** 的已核查调用链；其他模型（包括第三方派生/替代模型）不叠加或抢占，记录一次兼容性提示。Prefix 再核对当前 Campaign 与 active model（必要时 `ReferenceEquals(__instance, activeModel)`）；不能把上一存档缓存实例拿来用。没有已知活动模型时，不伪造正常模型。
5. 检查其他 Harmony owner（若存在直接修改该方法的其他补丁，记录冲突并保守不启用增强，按实际兼容情况验收）；不要默默覆盖第三方结果。代码实现可将补丁安装状态作为无 Campaign 引用的诊断标志；活动模型判断必须随 Campaign 实时或由 campaign-scoped behavior 确定，不静态缓存 Hero/Clan/Campaign。

建议 Prefix 逻辑（伪代码，Codex 需根据当前 DLL 确认参数和访问性）：

```csharp
static bool Prefix(DefaultPregnancyModel __instance, Hero hero, ref float __result)
{
    // 先安全判定活动模型兼容性；不干涉未支持模型。
    // 已支持默认模型遇到必需引用为空/已知非法输入：__result=0; return false;
    // 正常输入、非受管夫妻：return true;
    // 受管 AI：读取一次 age、children count、perk、clan 和 spouse 等快照；
    // 不读取 Tier 或 AliveLords.Count 参与生育公式。
    // 纯模型成功：__result=...; return false;
    // 暂时无法安全读取输入：本次无新增怀孕，受控诊断；不执行已知会空引用的原生方法。
}
```

### 4.4 安全要求（重要，避免最近反复出现的崩溃）

- 不写 `hero.Clan.Leader.Clan.Kingdom...` 等长链，也不假设 `IsAlive` 就说明 `CharacterObject`、`HeroDeveloper`、Perk 已完成初始化。逐级取局部变量、确认非空和活动 Campaign 上下文；查看 `Hero.GetPerkValue` 实现，确认其依赖对象后才读取。对 `hero.IsTemplate` 等间接访问属性同样核对底层依赖。不能在校验前用于日志。
- `hero == null`、Clan 缺失、Spouse 缺失、CharacterObject 缺失、已死、无有效子女列表/Perk 依赖、年龄 NaN/Infinity 等输入，已支持默认模型下返回零而非冒险运行原生空引用路径；正常非受管输入才保留原生。不要因为玩家属于保护范围就无条件在 invalid input 时回原生。
- 年龄合法但未婚或配偶死亡，本次自然无新增怀孕；原生日常行为本来也会拒绝。已有怀孕由 native 分娩流程继续；不得清空 `IsPregnant`。
- 仅在明确的取值边界捕获可恢复异常，附类型/堆栈的去重日志；不以广泛 catch 掩盖整个模块错误，不尝试捕获不可恢复进程故障。不能承诺拦截 native access violation；如有异常 dump，按实际调用栈处理。
- 逻辑适用范围与日志范围分离。生育概率方法可能频繁调用，不写盘、不构建每次调用的完整字符串、不执行全局 Clan 遍历，不产生新的随机数。无效输入日志去重；没有正常逐日概率日志。

### 4.5 必须保持的 native 行为

| 项目 | 不修改的原生行为 |
|---|---|
| 怀孕接触 | 同地点/部队或原生非玩家 Clan 异地 20% 判定 |
| 怀孕持续 | 常规 36 日、Fast 18 日 |
| 后代性别 | 女 51%、男 49% |
| 双胞胎 | 3% |
| 死胎 | 1%（每个胎儿） |
| 难产 | 1.5%（母亲非 Hero.MainHero） |
| 分娩、父母引用、子女 Clan | 原生 HeroCreator、事件及保存流程 |
| 婚姻及收养 | 现有 native/ModifiedFamily 完全不修改 |

## 5. 阶段 B：氏族成年人口统计与分家倾向

### 5.1 适用氏族及计数口径

使用一个可复用的 `TryGetEligibleClan`/`TryBuildPopulationSnapshot` 入口，避免倾向、诊断、UI 各自统计出不同人口。建议范围：普通 AI 贵族氏族（`IsNoble`，非 `Clan.PlayerClan`，非 `IsEliminated`、`IsBanditFaction`、`IsRebelClan`、`IsMinorFaction`、`IsClanTypeMercenary`；允许 `Kingdom == null`；普通贵族临时雇佣状态不排除）。不因没有封地、Leader 临时为空或王国变更就将所有人口当 0。是否接受特殊贵族身份属于本期保守设计选择，实际 XML/存档若存在普通贵族 `IsNoble` 标记异常，应先报告并核对，不擅自扩大筛选。

成年人口：从 `clan.AliveLords` 取快照，逐个核对：Hero 非空、`IsAlive`、非模板、`IsLord`、`CompanionOf == null`、`hero.Clan == clan`、年龄有限。按实际 `Hero` 对象去重（若同 ID 出现不同对象，视数据异常，跳过该氏族本周更新并去重记录），不要把相同成员重复算入。`age >= Campaign.Current.Models.AgeModel.HeroComesOfAge` 计成年，否则计未成年。原生默认 18，但不要在统计层写死；生育年龄仍按原怀孕模型 18–45。统计包含被俘、老人、未激活/尚未生成场景实体但仍存活的真实贵族；不以 `IsActive` 排除小孩、俘虏。已死亡、同伴、流浪者（非领主）、模板剔除；`IsAlive` 在本体只是非死亡，临时 disabled 的真实贵族计入与否按上述存活口径（不因为临时禁用就改变人口）。如果年龄、成员归属、集合不完整到无法可靠计数，不用假零人口衰减；本次保留旧倾向并记录原因。

封地：`clan.Fiefs` 每项 `Town` 表示城镇或城堡。取一次快照，核实每项 Settlement 存在、当前 `OwnerClan == clan` 且 `IsTown || IsCastle`，按 Settlement 对象/稳定 ID 去重；附属村庄不计。拥有 0 封地是合法状态；空集合和不可读取/null 集合不是同一个概念。若快照与所有权暂时矛盾，跳过该氏族本周，而不是把异常当无地导致快速累积。不要扫描全图逐一查归属。

建议快照为纯数据，只含 `ClanId`、`AdultCount`、`MinorCount`、`FiefCount`、可选成年男女统计（如诊断需要）；`TotalCount=AdultCount+MinorCount` 动态计算。不持久化、不持有跨 Campaign 世界对象引用。每周 O(氏族数 + 存活贵族数 + 封地数)；不得每个 Hero 重扫全图。

### 5.2 每周倾向规则（最新数值）

A 为成年贵族人数，F 为城镇+城堡数，S 为当前分家倾向。`ThresholdAdultCount=8`, `MinTendency=0`, `MaxTendency=100`。

```
A <= 8:  Δ = -10
A >  8:  Δ = max(2, 2*(A-8) + 6 - 2*F)
S_new = min(100, max(0, S_old + Δ))
```

解释：人口超过 8 是唯一累积条件；封地只调节累积速度，不是另一个阈值，也不存在承载力或压力。即使有大量封地，超过 8 仍至少每周 +2。≤8 人即使无地也不累积，逐周衰减至零。本期不依赖 Clan Tier、未成年数、总人数、王国人数、财力、关系及谱系。

| A | 0 封地 | 1 封地 | 2 封地 | 3 封地 | 4 封地 |
|---:|---:|---:|---:|---:|---:|
| ≤8 | -10 | -10 | -10 | -10 | -10 |
| 9 | +8 | +6 | +4 | +2 | +2 |
| 10 | +10 | +8 | +6 | +4 | +2 |
| 11 | +12 | +10 | +8 | +6 | +4 |
| 12 | +14 | +12 | +10 | +8 | +6 |
| 13 | +16 | +14 | +12 | +10 | +8 |
| 14 | +18 | +16 | +14 | +12 | +10 |
| 15 | +20 | +18 | +16 | +14 | +12 |

从 0 达 100 所需周数 = ceil(100 / Δ)：9 人无地 13 周、1 地 17 周、3 地 50 周；10 人无地 10 周；12 人 1 地 9 周；15 人无地 5 周。上述是固定人口和封地的数学结果。实际存档中封地变动及成年/死亡会改变下一次结算。

本期倾向采用 int（全部参数和结果均为整数），避免浮点序列化误差。纯函数推荐 `CalculateWeeklyDelta(int adults,int fiefs)` / `CalculateNextTendency(int previous,int adults,int fiefs)`；中间用 long 防 int 极值溢出，若需要返回 int delta 可安全封顶 int 范围，不影响最终 clamp。非法负人口/封地返回失败或抛 ArgumentOutOfRangeException（行为层先验证，不传播至游戏事件）。旧值修复只对明确加载的越界值进行 clamp 并记录，不要将未知状态当正常数据覆盖。

### 5.3 调度和存档一致性

**只订阅一个全局 `CampaignEvents.WeeklyTickEvent`**，不另外 DailyTickClan、HourlyTick、OnSessionLaunched 计算倾向。已验证 `Campaign.DailyTick` 原生周事件按 CampaignStartTime 与 DaysInWeek 触发。

`ClanDevelopmentBehavior` 持有以下状态：

```csharp
private Dictionary<string, int> _splitTendencies = new Dictionary<string, int>(StringComparer.Ordinal);
private Dictionary<string, ClanLineageData> _clanLineages = new Dictionary<string, ClanLineageData>(StringComparer.Ordinal);
private int _lastProcessedWeek = -1;
```

`SyncData` 保存三个独立键：

```
ModifiedPolitics.ClanDevelopment.SplitTendencies.v1
ModifiedPolitics.ClanDevelopment.Lineages.v1
ModifiedPolitics.ClanDevelopment.LastProcessedWeek.v1
```

上述 int 字典按 ID 保存有效状态，零值可以不入字典（缺省即 0），实现时统一采用 sparse 方案；初始化/读档/查询都不会产生正倾向。不为所有历史/非适用 Clan 创建零值条目。新档缺失 key 恢复空字典、lastWeek=-1；只在原生 WeeklyTick 发生时首次结算。已有存档首次启用本 MOD 也从 0 开始，不按存档过去的周数补算。若当天恰好原生触发周事件，按事件自然进行首笔更新，不在初始化事件强行补一笔。

周索引必须与原生 `CampaignStartTime.ElapsedDaysUntilNow / CampaignTime.DaysInWeek` 一致，采用 floor（非负整数日）后整除，确认时间模型、开始时间、DaysInWeek 可安全读取；不可用则本次跳过，不使用系统日期、现实时间或硬编码天数代替。检查原生是否在快进模式仍使用该基准（源码已确认事件公式，实机验收还需测）。

顺序：

1. `RegisterEvents()` 只注册一次 WeeklyTick；初始化/读档生命周期事件仅建立或验证数据及缓存，不触发结算。
2. 会话就绪后，确认 Campaign、模型及 Clan.All 就绪。运行时缓存随 Behavior 实例所有；`OnGameLoadedEvent`/`OnGameLoadFinishedEvent` 或 `OnSessionLaunchedEvent` 按实际事件顺序重建，不清空已读档的持久化倾向、谱系和 week。
3. WeeklyTick：如 `week <= _lastProcessedWeek`，跳过（同周重复、读档重复回调、时间回退）。如果 week 跳跃，**只结算当前一次**，不追溯历史，因为没有每周人口和封地快照。
4. 复制 `Clan.All`，过滤适用 Clan，建立可靠快照；逐氏族计算旧/新值。先提交该氏族的倾向状态（S=0 删除 key），再诊断。遇到单一氏族读取失败则保留其旧值、记录去重原因，继续其他 Clan；不能因单一异常阻断全世界结算。
5. 为防同周事件重入，在成功取得全局周输入与 Clan 快照之后、逐实体更新之前标记 `_lastProcessedWeek=week`。本期允许无法读取的单一氏族跳过该周（下一周重新尝试），不做重复补算或复杂事务补偿。游戏主线程执行，不引入后台线程。全局前置条件失败不推进 week。若发生未预料的中途异常，已提交的部分状态不再重跑同周；必须报告处理边界，禁止设计成“重试整周导致重复加点”。
6. 已灭亡氏族可删除动态倾向；历史谱系永远不随氏族灭亡清除。对一时不适用/未能解析的 ID 保留记录，不误判为灭亡。玩家氏族、临时特殊身份等不接受本期新结算；若旧数据存在，按明确业务口径不暴露为有效倾向（保留历史存档而不静默重置）。
7. 倾向达到 100 仅记录到达边界的状态；后续若仍超过 8 人，继续保持 100。若降至 8 以下则 -10 正常衰减，不创建任何分家执行/预约/冷却信息。

建议公开只读 API `TryGetSplitTendency(Clan clan, out int tendency)` 或基于 ID 的等价接口：对适用氏族无条目返回 true/0，对无效输入、无当前 Behavior、不适用氏族返回 false；查询本身不创建记录、不更新时间、不输出重复日志。`TryGetPopulationSnapshot(Clan clan, out ClanPopulationSnapshot snapshot)` 只读本体并计算，不写缓存以外状态。无需增加当前 UI。本期观察主要通过关键节点日志、测试及后续 UI 可调用接口。

## 6. 阶段 C：主家/分家谱系（本期必做，实际分家仍禁用）

### 6.1 数据结构和事实来源

氏族分家谱系是有向多叉树的森林：一条边从新氏族指向直接来源氏族，一个分家只有一个父氏族，主家可以有多个孩子。不是当前王国组织树、封地所有权树，也不是 Hero 家族树。两个氏族同宗不意味着存在政治从属。

**唯一持久化事实来源：** `Dictionary<string, ClanLineageData>`，key 为分家 `Clan.StringId`，value 为分家创立元数据。不修改 native Clan/Hero，不保存重复的父子双方边，不保存外部 JSON，不在 `ClanLineageData` 中保存指向 Clan 或 Hero 的对象引用。使用 ID 是为了在源 Clan 灭亡或源 Hero 死亡时继续读出谱系历史。

建议字段按以下顺序固定，后续新增字段使用新的 SaveableField ID，不改变原含义：

```csharp
// Permanent foundation record; parent links are the only authority for clan lineage.
public sealed class ClanLineageData
{
    [SaveableField(1)] public string ParentClanId;
    [SaveableField(2)] public string BranchRootHeroId;
    [SaveableField(3)] public string FoundingLeaderHeroId;
    [SaveableField(4)] public CampaignTime FoundedTime;
}
```

- `ParentClanId`：直接分出该 Clan 的原氏族 ID，非宗族最早祖先，不能为空、不能等于字典 key。
- `BranchRootHeroId`：未来实际分家从 native Hero 家族图选择的支系根节点，可以已故，存档不保存该 Hero 实例。
- `FoundingLeaderHeroId`：未来新氏族的创立时领袖，不要求与支系根节点相同，不随领袖更换而更新。
- `FoundedTime`：实际分家创立时的游戏时间，不用 DateTime，不因读档、灭亡、改换王国而更新。

本期没有实际分家，故正常游戏中 `Lineages.v1` 初始为空，既没有人造分家记录，也没有从现有 Clan 名字、旗帜、血缘、王国、婚姻或收养关系自动推断/补录主家。原始 Clan 默认没有父节点，是各自独立宗族的根。不要因为用户要求记录关系，就创建一个测试 Clan 或在用户存档里注入测试关系。

`RootClanId`、`BranchGeneration`、直接/间接分家列表均从父链推导；不存在另一份持久化列表。若查询需要，可以建立运行时反向索引 `Dictionary<string, HashSet<string>> parent -> child IDs`，在载入、登记一条记录后重建/维护；本期关系量极小，直接遍历字典建立一次快照即可。索引不能成为事实源，不写入 SyncData，不放静态世界缓存中。

例如：

```text
clan_a (没有父记录，宗族根)
├── clan_b (parent=clan_a)
└── clan_c (parent=clan_a)
    └── clan_d (parent=clan_c)
```

只需三条记录。`clan_d` 的直接主家是 `clan_c`，宗族根为 `clan_a`，代数为 2；A/B/C/D 同宗。即便 A、C 灭亡，B/D 同宗关系仍能根据已保存的 ID 算出。

### 6.2 查询接口

以 `ClanLineageService` 为纯查询服务（只接收 Behavior 持有的字典/只读视图）和 Behavior 为持久化状态所有者；需要外部同模块访问时提供稳定的只读门面，调用 `Campaign.Current?.GetCampaignBehavior<ClanDevelopmentBehavior>()` 找当前 Campaign 实例。不要额外注册全局可变单例，不存跨存档对象引用。

建议提供接口（名称可以按项目实际风格调整，但语义必须一致）：

| 接口 | 语义 |
|---|---|
| `TryGetLineageRecord(string clanId, out ...)` | 查分家创立信息；返回不可变快照/复制，不把可写 DTO 直接暴露出去 |
| `TryGetParentClanId(string clanId, out string parentId)` | 根无父，返回 false；分家直接父节点按 ID 返回，包括历史灭亡氏族 |
| `TryGetRootClanId(string clanId, out string rootId)` | 沿父链到没有父记录的根，返回已知根 ID；独立已知 Clan 返回自己 |
| `TryGetBranchGeneration(string clanId, out int generation)` | 根=0；从父链边数计算 |
| `GetDirectBranchIds(string clanId)` | 直接分家 ID，稳定排序，返回复制集合 |
| `GetAllDescendantClanIds(string clanId)` | 递归后代 ID，不含自己；使用访问集合防循环，稳定排序 |
| `TryGetCommonAncestorId(string a, string b, out string commonId)` | 最近共同祖先；允许同一个已知节点与自己查询；不同宗族返回 false |
| `IsSameLineage(string a, string b)` | 两个已知有效节点根相同；同一已知节点为 true，未知/非法输入为 false |
| `IsDescendantClan(string clanId, string ancestorId)` | 严格祖先关系，不把自己当作自己的后代 |

已知节点定义：当前活动 Campaign 中确有该 Clan ID（可包括已灭亡但对象仍在表中的氏族），或字典中的 key，或任意有效记录的 ParentClanId。历史父氏族即使当前对象无法解析，仍是已知。未知 ID 不能仅凭「没有父记录」就算一个有效宗族根。解析 Clan 对象应当与历史 ID 查询分开；返回 ID 不要求存在当前存活 Clan。若未来 UI 想只列存活分家，则在 UI/read adapter 层过滤 `IsEliminated`，不删除历史记录。

所有遍历使用 `StringComparer.Ordinal`；不以本地化氏族名称为主键。禁止对大小写做隐式转换。对空/空白 ID 拒绝，不自动 Trim 后当另一个已存在对象。根查找迭代向上，用 `HashSet<string>` 侦测环路；后代查询用 Stack/Queue 和访问集合，不用可能栈溢出的无界递归。无效链返回失败、不返回错误的「自己是根」。调用同一个查询多次不会写入存档或增加倾向。

### 6.3 受控登记能力（给未来分家执行预留）

本期只提供内部、可单元测试的登记函数，例如 `TryRegisterLineage(childId, parentId, rootHeroId, foundingLeaderHeroId, foundedTime, out reason)`；由 `ClanDevelopmentBehavior` 所有的 Service 操作其唯一字典，未来实际分家成功后的协调器才能调用。本期 Campaign 运行没有任何调用它的分家路径；不注册 OnClanCreated 自动写入（原生叛军/同伴升贵族不是本 MOD 分家）。独立测试创建合成字典，不写玩家存档。

登记校验：

1. 所有 ID 非空白，父子不同，来源是已知 Clan/谱系节点；新氏族 ID 在未来登记时必须是实际新建对象，不可复用任何历史 key 或 parent ID；本期纯函数测试允许提供 synthetic known-ID resolver。
2. 检查 childId 是否已有记录：完全相同记录重复调用为幂等 no-op；父节点或创立元数据冲突则拒绝，不覆盖历史。根 ID 也不得作为新分家 ID 重用。
3. 检查父链合法，无循环；如果 proposed parent 可沿父链到 child，则拒绝。拒绝未知父节点、父链循环、非法输入或时间数据（验证 CampaignTime 原生 API；不得写入系统时间）。
4. 已故谱系根允许；本期不验证真正的 Hero 家族子树或实际迁移结果，因为没有分家执行；将来实际分家业务必须在登记前验证支系及执行成功。
5. 只有所有数据通过校验才一次新增记录并刷新运行时索引；拒绝时不改变任何持久化关系。不要对历史关系提供任意 Remove/SetParent API。

注意：将来新 Clan ID 分配应同时检查本体的当前 ID 和谱系历史的 key/parent 集合。`Clan.CreateClan` 使用 CampaignObjectManager 查找当前唯一 StringId，但不保证被物理移除的历史 ID 永不复用。本期不实现 Clan ID 生成器，也不调用该 API。

### 6.4 存档注册和旧档兼容

独立 `ClanDevelopmentSaveDefiner : SaveableTypeDefiner`，建议新 base ID **2026121202**（候选，施工前必须用全仓 `rg` 核实没有冲突，包含其他模块；若已占用选择未使用新 ID 并在验收报告记录，不能修改已发布 ID）。新 class local ID 1 注册 `ClanLineageData`；字段 ID 固定 1–4。注册 `Dictionary<string, ClanLineageData>` 及 `Dictionary<string,int>` 所需容器前，检查 native/本仓已有 SaveDefiner 的容器注册策略，避免重复或冲突；若 `Dictionary<string,int>` 已注册且可直接使用，不重复注册。参考已有模块实际 SaveableTypeDefiner 和 DLL SaveSystem；不能把本地默认编译通过当作容器序列化成功。

示意（类 ID/容器最终必须通过实际存档注册验证）：

```csharp
public sealed class ClanDevelopmentSaveDefiner : SaveableTypeDefiner
{
    public ClanDevelopmentSaveDefiner() : base(2026121202) { }
    protected override void DefineClassTypes()
    {
        AddClassDefinition(typeof(ClanLineageData), 1);
    }
    protected override void DefineContainerDefinitions()
    {
        ConstructContainerDefinition(typeof(Dictionary<string, ClanLineageData>));
        // Only add Dictionary<string,int> if actual SaveSystem registration requires it.
    }
}
```

`SyncData(IDataStore store)` 使用第 5.3 节三个新 key。实际保存前保证非 null；读取后恢复缺省值与 ordinal 比较器。`SyncData` 内不访问世界对象、不根据当前 Clan.All 修改已读档数据；世界对象绑定及验证放在会话就绪事件。原生存档框架是否支持空的自定义字典和非空自定义 record，均须测试。正常旧档不存在这些键，不能以不存在为异常，也不要要求新开档。

对于从存档读取的非法谱系（空记录、无效 ID、冲突/环路），不自动删除或重新挂父节点，不覆盖唯一历史。验证并记录一次明确错误，对无效链的查询安全返回失败；合法且不依赖非法链的其他宗族仍可查询。不得设计成全模块冻结。倾向状态只在明确的越界数字时 clamp 0–100；无意义的非法 key 不用于结算，保留必要诊断。若发现不可反序列化的问题，不声称可通过 catch 解决；如需存档迁移，按 AGENTS 另行确认。

## 7. 日志、本地化与观测能力

### 7.1 总原则

使用 `ModifiedPolitics.Tool.ModLogger`（实际命名空间以源码为准）和本域 `ClanDevelopmentDiagnostics`，沿用现有 MCM 文件/显示等级。所有逐实体日志仅在玩家当前王国内，读取 `Clan.PlayerClan?.Kingdom` 逐级校验；没有王国则不输出。该限制**仅作用于诊断，不得作用于生育或每周倾向结算**。全图正常 AI 都应受新规则，独立无地氏族也按第 5.1 节统计。

不输出全图逐周人口周报、不记录每一次日常怀孕概率、不记录每一次普通倾向增减、不增加新的日志文件。初始配置/安装失败、活动模型不兼容等系统事件每生命周期一次；逐 Clan/Hero 错误按对象 ID+reason 去重，恢复正常后可清除该去重项以便将来记录新的失败。去重状态仅运行时，不保存，不使用静态世界对象。对无法确定氏族的非法 Hero 输入，不生成无上下文每 tick 警告，可使用一次系统级计数/兼容警告，遵守无王国及去重规则。

### 7.2 倾向关键状态转换

| 条件 | 等级 / 形式 | 内容 |
|---|---|---|
| 首次 0→正值 | FileInfo | 王国/氏族名称、成年/未成年数、封地、旧值→新值、变化量 |
| 首次 <100→100 | FileInfo 或 FileNotice（不弹窗） | 同上，明确本期实际分家尚未启用 |
| 正值→0 | FileInfo | 同上，说明人口恢复到阈值内或持续衰减 |
| 100→100、0→0、普通中间变化 | 无 | 避免刷屏 |
| 本周输入无效、跳过 | FileWarn（去重） | 有名字的上下文、reason、未改变原状态 |
| 安装失败/活动模型不兼容/存档谱系异常 | FileWarn/Error | 系统级一次，含实际模型/owner/方法、异常或 reason，不泄露敏感数据 |

建议增加英文基文和中文对应 key（实际 XML 查重，不用硬编码中文 C#）：

| ID | 中文模板示例 |
|---|---|
| `MP_ClanDevelopment_TendencyStarted` | `[分家] {KINGDOM} / {CLAN}：开始累积分家倾向，成年={ADULTS}，未成年={MINORS}，封地={FIEFS}，倾向={OLD}->{NEW}，变化={DELTA}。` |
| `MP_ClanDevelopment_TendencyReached` | `[分家] {KINGDOM} / {CLAN}：达到分家阈值，成年={ADULTS}，未成年={MINORS}，封地={FIEFS}，倾向={OLD}->{NEW}；本期未启用实际分家。` |
| `MP_ClanDevelopment_TendencyCleared` | `[分家] {KINGDOM} / {CLAN}：分家倾向归零，成年={ADULTS}，未成年={MINORS}，封地={FIEFS}，倾向={OLD}->{NEW}。` |
| `MP_ClanDevelopment_SnapshotSkipped` | `[分家] {KINGDOM} / {CLAN}：本周人口或封地数据无法确认，保留原倾向，原因={REASON}。` |
| `MP_ClanDevelopment_PregnancyUnsupported` | `[生育] 当前怀孕模型或补丁组合不受支持，保留原逻辑，模型={MODEL}，原因={REASON}。` |
| `MP_ClanDevelopment_PregnancyPatchFailed` | `[生育] 怀孕概率补丁安装失败，保留原逻辑，错误={ERROR}。` |
| `MP_ClanDevelopment_PregnancyInputSkipped` | `[生育] {KINGDOM} / {CLAN} / {HERO}：输入暂时不可用，本次不新增怀孕，原因={REASON}。` |
| `MP_ClanDevelopment_LineageInvalid` | `[谱系] 载入的氏族谱系存在无效记录，相关查询将返回失败，原因={REASON}。` |

基文本示例 `new TextObject("{=MP_ClanDevelopment_TendencyStarted}[Clan split] {KINGDOM} / {CLAN}: tendency started, adults={ADULTS}, minors={MINORS}, fiefs={FIEFS}, tendency={OLD}->{NEW}, delta={DELTA}.")`；通过 `SetTextVariable` 传入已安全读取的局部值。原生对象名字优先用本地化 `TextObject`，内部 ID 只用于辅助技术上下文；理由用稳定英文 code 或本地化文本（如 `MissingAgeModel`, `InvalidHeroAge`, `InconsistentFiefOwner`, `UnsupportedPregnancyModel`, `ConflictingHarmonyPatch`, `LineageCycle`）。占位符与 XML 对齐，英文与简中语义一致。

不要调用业务计算两次以便写日志；周结算已生成的 snapshot 和 before/after 值直接交给诊断。日志失败不得改动业务结果。普通阈值到达并不等于错误，不用 Warning 误导玩家。

## 8. 明确不实现的功能及将来接口边界

以下内容仅保留设计背景，**禁止在本期出现任何生产调用、半实现的分家执行器或临时作弊命令**：

- 基于 Hero 家庭树抽取候选支系、实际分家决策与选择；未来选择一个血缘根节点（可已故），向下递归 Children，把支系中仍属原氏族的存活配偶及后代整体迁移；需处理死亡后 Spouse 清除、ExSpouses、再婚、未成年子女归属、主家继承人。不能按人数随意抽取 Hero，不强制迁回已婚迁出成员。将来至少 2 名成年贵族、原氏族保留成年领袖和必要成员等仍需另案确认。
- 调用 `Clan.CreateClan` / `Clan.CreateCompanionToLordClan` / `Hero.Clan=...` / `SetLeader` / `ChangeOwnerOfSettlementAction` / `GiveGoldAction` / `ChangeKingdomAction` / `DestroyClanAction` 或其他创建、转移、灭亡、资源写入 API；不在本期加入调试执行器。不要假设直接写 Clan 能处理部队归属。
- 分家后主家有足够封地时可以划拨一部分城镇/城堡及附属村庄，主家没有多余封地则分家成为流浪贵族；旧人口承载力已删除，未来应重新制定封地分配条件。本期无此算法或代码。
- 流浪氏族加入王国和灭亡：本体 `FactionDiscontinuationCampaignBehavior` 在相关失地/离国事件登记独立无地贵族，28 日计时；`DestroyClanAction` 会移除存活 Hero、清除部队等。新建独立氏族不一定自动登记；不能直接用此机制作为本期分家处理。未来需专门处理生存期限、ModifiedArmy 兵源地绑定、部队迁移等。
- 内政联动：同宗加成、投票集团、封地申请、关系变化、国家接纳、叛离、婚姻限制、宗族席位、财政等全部后置。`ClanLineageService` 查询是基础，不得改变现有调用链。
- 不修改 Hero 生育死亡以外的生命周期、不手动生成英雄、不改变儿童死亡率、不为了降低人口而清理存档。已存在的大氏族不做初始化拆分或削减。

## 9. 施工步骤、检查门与验收矩阵

### 9.1 施工顺序

| 步骤 | 修改内容 | 完成门 |
|---|---|---|
| P0 | 本地 git 状态/HEAD、根 AGENTS、核对实际 DLL 方法、所有已有相关补丁与 SaveId | 给出确认路径、版本及未触及边界 |
| P1 | 规则类、纯模型、人口快照及测试 | 数学与边界测试通过；无 game-state 写入 |
| P2 | 精确 Harmony Prefix 及 Main 中注册，活动模型/冲突校验 | 默认模型唯一适配；不覆盖其他模型、不破坏 native 正常非目标输入 |
| P3 | 谱系 DTO、服务、SaveDefiner、Behavior 及周事件 | 三个新保存键、旧档初值、每周只一次、无执行分家 |
| P4 | 诊断、简中、只读查询及注册测试 | 占位符匹配、按玩家王国过滤、同周去重 |
| P5 | 生产模型测试、构建、静态审查、运行/存档证据 | 按验收矩阵报告，明确阻塞及风险 |

无需在日常小步骤反复要求用户确认；确有超出本期的资源变动、数据迁移或 AGENTS 所定义的关键阻塞则据实报告，不擅自实施新业务。可以完成独立的其他施工内容，但不能对依赖未通过门的功能宣称完整验收。不得为“全部执行”而伪造游戏测试。

### 9.2 自动化测试（必须调用生产模型）

参照 `ModifiedPolitics/tests/Test-ClanInfluenceDecay.ps1` 载入实际编译程序集，而不是在测试脚本复制一份公式自测。建议 `Test-ClanDevelopment.ps1` 调用纯模型/谱系服务的实际入口，若反射加载依赖需检查本地 bin 和 TaleWorlds DLL，失败明确报 BLOCKED/FAIL。

| ID | 测试场景 | 预期 |
|---|---|---|
| P01 | 25 岁、0/1/2/3/4/5/6 历史子女、无 Virile | 概率与第 4.1 表一致，float 误差允许 1e-6 |
| P02 | 18、45、17.99、45.01 岁 | 18 无子女 0.144、45 无子女 0.0144；年龄区间外 0 |
| P03 | 25 岁、有 Virile | 0 子女 0.14352；任一方技能一次计算，双方不叠加 |
| P04 | 固定年龄，子女数增加 | 严格下降且 ≥0；第一个子女前与 native K=1 一致 |
| P05 | 固定子女数，年龄在 18–45 增加 | 单调非增且有限 |
| P06 | 极大子女计数、极端 perk、NaN/Infinity、负子女数 | 安全拒绝非法输入或返回 0；合法极值不溢出，概率 ≤1 |
| P07 | 不同 Clan Tier/人数/封地/分家倾向 | 纯公式不接收这些量；实际相同 age/children/perk 的适用 AI 得同一结果 |
| T01 | A=8、F=0、S=0 | 0（不变） |
| T02 | A=8、F=0、S=7 | 0（下限） |
| T03 | A=8、F=10、S=100 | 90 |
| T04 | A=9、F=0、S=0 | 8 |
| T05 | A=9、F=1、S=0 | 6 |
| T06 | A=9、F=2、S=0 | 4 |
| T07 | A=9、F=3 或 100、S=0 | 2（最小正增量） |
| T08 | A=12、F=1、S=0 | 12 |
| T09 | A=15、F=0、S=96 | 100（上限） |
| T10 | A=15、F=0、S=100 | 100（不触发任何分家） |
| T11 | A=0、F=0、S=100 | 90（可靠空人口才合法） |
| T12 | A=9、F=0 从 0 反复结算 | 第 13 次到 100，之后不增 |
| T13 | 固定 A>8，增加 F；固定 F，增加 A | 增量分别单调非增、单调非减；A>8 始终正数 |
| T14 | A<=8 且大量未成年、无地 | 不增长；未成年不进入公式 |
| T15 | 负人口/封地、int 极值 | 非法拒绝；合法极值稳定 clamp |
| L01 | 已知原始 Clan A，无任何父记录 | 根 A、代数0、无父无分家 |
| L02 | A→B/C，C→D | 父、根、代数、后代、共同祖先、同宗查询正确 |
| L03 | A/C 对象不可解析但历史关系仍在 | B/D 同宗、根 A、D 直接父 C |
| L04 | 两个不同独立根 | 非同宗，无共同祖先 |
| L05 | 空/未知 ID、同一已知 ID | 未知不算根/同宗；已知自身同宗但非自身后代 |
| L06 | 自指、环路、重复登记、冲突父节点 | 拒绝不写入；相同历史重复登记幂等 |
| L07 | 非法载入链、另有正常宗族 | 非法链安全失败；合法链仍可查；无自动重写/删除 |
| L08 | 查询返回集合/DTO 后调用方尝试修改 | 原字典不可被外部修改 |
| L09 | 支系根 Hero ID 与创始领袖 ID 不同、根已故/不解析 | 历史记录可保存/查询；本期不做 Hero 迁移 |
| L10 | 新 ID 与历史 key 或父 ID 冲突 | 登记拒绝；旧记录保持 |

补充静态检查：整个新增域仅在 Prefix、周结算和 `SyncData` 写自己拥有的状态；不存在 `CreateClan` 等执行调用；不存在 `SplitPressure`、`PopulationCapacity`、12 人旧阈值、胎儿名额、动态人口生育系数；不存在额外随机数、每天全图扫描、跨存档静态对象；配置、MCM、UI、其他模块均无未授权改动。检查所有新增中英文 `TextObject` key 与 XML ID 不重复、占位符集合一致。

### 9.3 实机/存档/兼容性矩阵（不能用纯测试冒充）

| ID | 实机验证 | 必须观察的证据 |
|---|---|---|
| R01 | 启用 ModifiedPolitics，已有正常 Campaign 加载 | 新 Behavior 注册一次、无新存档键加载错误，其他系统仍运行 |
| R02 | 新档与旧档首次启用 | 倾向初始 0；不补算历史，不产生假谱系 |
| R03 | 8/9/10+ 成年贵族的真实氏族；同一王国观察 | 数量口径和每周增量正确；其他王国同样结算但无逐实体日志 |
| R04 | Hero 成年、死亡、被俘、暂未生成、同伴、婚姻迁入/迁出 | 成年/未成年数按当前归属变化；不会重复计数或用临时异常当 0 |
| R05 | 无地氏族，攻占/失去城镇或城堡，附属村庄 | 城镇/城堡等权，村庄不重复；只改变下一周增量 |
| R06 | 普通速度和 Fast，跨周及同周保存读档 | 使用游戏周，不重复；重新开另一个档无状态串扰 |
| R07 | 倾向达到100后等待数周 | Clan 数量、Hero 归属、封地、财产没有本功能引发的变化；倾向仍100 |
| R08 | 超员氏族人口恢复至阈值内 | 每周 -10 至0，日志只在归零时触发 |
| R09 | AI 怀孕和本期前已经怀孕的 Hero 分娩 | 本体怀孕和分娩正常，后代归属、亲属关系、周期及既有孕期保存正常 |
| R10 | 玩家本人、配偶、玩家氏族 | 正常原生怀孕路径保持；玩家不产生分家倾向 |
| R11 | 默认模型遇临时 null spouse/clan/不完整对象 | 本新增 Prefix 不引入空引用或重复怀孕；若出现 native 其他堆栈错误单独记录 |
| R12 | 第三方替换 PregnancyModel 或冲突 Patch | 不抢占其正常路径，有一次可定位兼容提示，政治模块其他功能不受影响 |
| R13 | 开启/关闭 ModifiedFamily 的组合 | 没有新增依赖错误，婚姻、收养保持现有逻辑，生育仍只有一个有效入口 |
| R14 | 新 SaveDefiner 空谱系 + 非空倾向的保存/读档 | int 字典及 lastWeek 完整恢复；读档前后不丢、不重复累加 |
| R15 | 隔离测试存档/测试工具写入非空合成谱系，再通过实际 SaveSystem 读档 | 自定义类、字段及容器正确恢复，含历史父 ID；不污染用户真实存档 |
| R16 | 中文与英文、不同 MCM 日志级别，无王国/换王国 | 内容可读、无硬编码中文、无同周重复/高频刷屏；日志不影响计算 |
| R17 | 连续游戏若干年观察出生量与分家倾向 | 记录样本年龄/接触条件/起始子女数，按阶段记录分布，不声称仅数周已证明世代平衡 |

R15 若当前没有可安全生成合成 Campaign 存档的测试工具，标记 `BLOCKED` 并明确尚未验证非空谱系的真实序列化，不能以空字典存档或 reflection test 冒充。禁止为测试把真实 Hero 移入新的 Clan。R17 属于调参观测，不是要求当前阶段运行几十年；应保留可重复的观测口径并说明限制。

## 10. 本地施工与构建命令

在 Windows PowerShell，从仓库根执行（先检查状态，不自动 pull 覆盖用户文件）：

```powershell
Set-Location D:\workspace\bannerlord
 git status --short
 git branch --show-current
 git rev-parse HEAD
 Get-Content .\AGENTS.md -Raw
 rg -n "2026121202|SaveableTypeDefiner|Dictionary<string,\s*int>|DefaultPregnancyModel|GetDailyChanceOfPregnancyForHero|ClanDevelopment" --glob '*.cs' --glob '!code/**' --glob '!**/test_backups/**' .
```

以上前导空格只是 PowerShell 排版，不影响命令。若 `rg` 不可用，使用 `Get-ChildItem` + `Select-String` 等价检查。核对实际 DLL 和路径（游戏版本、MethodInfo、Model 是否仍匹配）。本方案基于远端提交，无法确认用户本机未提交内容及实际 DLL 版本。

完成后：

```powershell
 dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj --no-restore -c Debug
 powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\ModifiedPolitics\tests\Test-ClanDevelopment.ps1
 git diff --check
 git status --short
 git diff -- ModifiedPolitics
```

不要在构建失败时无条件跳过检查；如缺失 SDK/NuGet/游戏 DLL，应记录具体路径和错误并根据现有本地构建方式处理。不改变项目框架、DLL 路径、依赖以掩盖测试失败。

若用户另行明确要求部署，沿用根 `AGENTS.md` 和 `tools/Deploy-Mods.ps1`，不要自行复制到 Steam 目录：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File D:\workspace\bannerlord\tools\Deploy-Mods.ps1 -Modules ModifiedPolitics
```

该命令只部署现有 Debug 输出；若需同时编译且明确授权部署，加 `-Build`。本期设计任务不授权执行部署、提交、推送。若后续用户要求提交，先列出实际新增/修改文件，按根规则使用英文 commit message，如 `feat(ModifiedPolitics): add clan development foundations`；不要将无关修改一起提交。

## 11. Codex 最终交付清单

最终报告必须包含：

1. 实际本地 branch、HEAD、是否存在其他未提交改动、读过的 AGENTS 及涉及文件；注明相对于本方案基线的差异。
2. 生育概率最终参数、Harmony 方法签名和 owner、活动模型/冲突保护方式；玩家和其他 AI 范围；本体参数保持情况。
3. 周事件、周索引、人口统计与封地口径、8 人阈值和 0–100 的保存/更新规则；提供真实或测试日志示例，明确来源。
4. 谱系 data schema、SaveDefiner base ID/class ID、容器及三个 SyncData key，查询接口和异常处理；说明空谱系是正常现象，未执行实际分家。
5. 实际修改文件清单、编译结果及测试矩阵 `PASS/FAIL/BLOCKED`；附具体失败原因和未验证项。运行日志和 dump 分析只基于真实证据。
6. 未做事项：实际创建 Clan、迁移人口/封地/金币/部队、流浪氏族灭亡、内政使用、UI（均非本期欠账）。不改 ModifiedArmy/ModifiedFamily/其他模块。
7. 用户可复现的构建/测试命令；没有明确请求时不部署、不提交、不推送。

## 12. 本期设计的剩余风险与非明确授权参数

- 最新明确阈值为 8，公式沿用上一轮提议；实际氏族人口分布尚无自动采样数据，长期累积速度仍需实机评估。
- 生育指数 2.5 为本设计选择，不是用户已经确认的数值或历史研究得出的精确参数；独立模拟显示接触率对结果很敏感，完全消除原生 Clan 人口系数可能增加部分大氏族出生率。历史成活后代目标与游戏出生数量只是近似关系，不做儿童死亡机制修改。
- 玩家氏族全体保护、只针对普通 AI 贵族、历史 Children.Count 口径、稀疏字典、全局周索引、防重复规则、指定模块和无 UI 均为保守施工选择，已在文中明示；如用户希望玩家家族 AI 亲属也参与新生育公式，可后续单独调范围。
- 远端已核查真实源码，但未访问本地 Windows 工作树及安装 DLL，未执行 C# 编译、Harmony runtime 或真实存档序列化。本期特别要关注新 SaveDefiner 注册、未知第三方模型以及本体对象临时不完整状态。不能宣称这些已通过。
- 实际分家尚未实施，因此谱系不会自然出现新记录，倾向达到 100 也不会降低氏族人数。若只安装本期，仍可能有成年 Hero 数量持续上升的氏族；这是明确的阶段边界，而不是需要用强制人口上限或删除 Hero 修补的问题。

---

**验收结论标准：** 生育调整在支持的默认模型中独立于 Clan 人数和等级；分家倾向只由成年人口阈值、封地数量和原倾向决定，每周更新且始终处于 0–100；主家/分家历史结构可持久化并安全查询；整个阶段没有任何实际分家或内政资源变动。其余仅在相应实机验收有证据后标为通过。
