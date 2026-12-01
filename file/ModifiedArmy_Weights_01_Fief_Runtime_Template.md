# 01 · 封建兵多模式权重、独立运行时模板与零权重

## 任务与范围

实现封建兵权重底层能力：XML 中逐兵种定义三个预设，每个城镇/城堡独立运行时模板，实际生效权重仍从 `TroopProductionEntry.Weight` 读取。支持零权重和主动清除配额缓存（方案 C）。本阶段不新增 Behavior 存档，不修改职业兵权重系统，不添加 UI 或玩家操作入口。游戏正常流程仍使用默认权重。后续阶段通过本阶段接口恢复/修改权重。

代码路径以下相对于 `ModifiedArmy/ModifiedArmy/`；先读取实际仓库及 AGENTS.md/agent.md，不覆盖其他未提交改动。只改本阶段，完成编译与回归，不自动部署或提交。

## 1. 现有实现与定位

| 文件 | 核心方法/成员 |
|---|---|
| `ModuleData/fiefPartyTemplates.xml` | 7文化 × town/town_port/castle，共21模板 |
| `Fief/Models/FiefPartyTemplate.cs` | Deserialize、ParseTroop、TroopEntries、SupplyBranches、InitAllEnableTroops、TryGetSupplyBranch、FiefPartyTemplateManager |
| `Recruitment/Pools/Models/TroopProductionTemplate.cs` | TroopProductionEntry、ITroopProductionTemplate（职业兵共享） |
| `Fief/Models/PartyData/FiefPartyData.cs` | ResolveFiefPartyTemplate、InitialFeifPartyData、GetFiefPartyTemplate |
| `Fief/Models/VillageFiefData.cs` | EnsureDailySupplyBranchQuotas、InvalidateDailySupplyBranchQuotas、CanIncreaseSupply |
| `Fief/Models/FiefPartyManager.cs` | OnSessionLaunched、InitializeFiefData |
| `Recruitment/Pools/Models/TroopProductionTemplateRepository.cs` | 原始模板注册及结构资格查询 |

当前模板按文化+类型/港口查找，同一 ID 共享对象；`_fiefPartyTemplate` 为非持久化字段。`SupplyBranches` 与 `InitAllEnableTroops` 当前依据 `entry.Weight > 0`。配额按 Hearth 而非人数分配，使用最大余数法。其缓存条件有 campaignDay、template 引用、effectiveHearth、doctrine 两个权重，不包含兵种权重。`GetSupplyBranchRemainingHearth` 直接用 branch 对象索引配额字典。

## 2. XML：最终权重表（必须逐项落实）

保留所有现有 template ID、文化、兵种 ID、行顺序，不新增或删除兵种。给每条 `<troop>` 增加 `qualityWeight`、`quantityWeight`，原 `weight` 值不变。所有数字为整数。共23种不同根兵种、21个模板、67条兵种配置（帝国10条、阿塞莱6条、斯特吉亚9条、瓦兰迪亚15条、巴旦尼亚9条、库塞特9条、诺德9条）。同文化三种模板使用同一行权重；帝国 `empire_marine_t3` 仅 port。

| 文化 | NPCCharacter. 后的 ID | Tier（参考） | weight | qualityWeight | quantityWeight |
|---|---|---:|---:|---:|---:|
| empire | imperial_equite | 3 | 2 | 5 | 0 |
| empire | imperial_infantryman | 2 | 4 | 3 | 5 |
| empire | imperial_archer | 2 | 1 | 1 | 2 |
| empire | empire_marine_t3 | 3 | 1 | 2 | 0 |
| aserai | aserai_faris | 3 | 1 | 2 | 0 |
| aserai | aserai_tribesman | 2 | 2 | 2 | 1 |
| sturgia | sturgian_hardened_brigand | 4 | 1 | 2 | 0 |
| sturgia | sturgian_warrior | 2 | 2 | 2 | 3 |
| sturgia | sturgian_woodsman | 2 | 1 | 1 | 2 |
| vlandia | vlandian_knight | 4 | 1 | 2 | 0 |
| vlandia | vlandian_light_cavalry | 3 | 1 | 1 | 0 |
| vlandia | vlandian_feudal_infantry | 4 | 2 | 4 | 0 |
| vlandia | vlandian_footman | 2 | 3 | 0 | 5 |
| vlandia | vlandian_levy_crossbowman | 2 | 2 | 1 | 3 |
| battania | battanian_hero | 4 | 1 | 5 | 0 |
| battania | battanian_clanwarrior | 2 | 3 | 2 | 3 |
| battania | battanian_woodrunner | 2 | 2 | 1 | 2 |
| khuzait | khuzait_lancer | 4 | 1 | 3 | 0 |
| khuzait | khuzait_horse_archer | 4 | 1 | 4 | 0 |
| khuzait | khuzait_footman | 2 | 2 | 1 | 1 |
| nord | nord_jarlsmann | 4 | 1 | 4 | 0 |
| nord | nord_axe_warrior | 3 | 2 | 3 | 2 |
| nord | nord_freeman_archer | 3 | 1 | 1 | 1 |

例如 `<troop id="NPCCharacter.vlandian_knight" weight="1" qualityWeight="2" quantityWeight="0" />`。Tier 仅说明设计依据，不能参与动态权重计算。当前所有默认根权重为正。缺少新属性回退至原 weight；保留旧 weight 缺省为1的行为。非法负数/非整数及整套全零必须有确定性处理：建议默认合法时整套非法预设回退默认并记录一次错误；默认无合法正根则拒绝该模板并沿现有初始化失败路径报告，禁止除零和凭空填1。保留历史默认零根禁用语义：若未来配置存在默认零根，当前阶段不允许预设启用它（要扩展资格必须另行设计），合法模式的正权重必须来自结构合法根。不要用职业兵的0～9规则裁剪封建兵。

## 3. 两套模板数据结构

新增 `Fief/Models/FiefWeightMode.cs`（Default=0, Quality=1, Quantity=2）与 `Fief/Models/FiefTroopWeightProfile.cs`，遵循现有 `ModifiedArmy.Models.Fief` 命名空间。Profile 不可变，含 `CharacterObject Troop`、`DefaultWeight`、`QualityWeight`、`QuantityWeight` 及 `GetWeight(mode)`。在 FiefPartyTemplate 中维护：

- `_troopWeightProfiles`：完整 XML 配置；实例可共享真正只读的 Profile 数据。
- `_troopEntries`：已有 `List<TroopProductionEntry>`，运行时生效权重；保留对外 `IReadOnlyList` 合约。

`ParseTroop()` 沿用 `BasicTroopGroupManager.FindBasicTroop`、兵营级别；同一基础兵种同时生成配置 Profile 和默认 Entry。解析后校验完整性（唯一 ID、完整键、合法权重）；禁止重复键静默覆盖。

建议新增接口（具体访问修饰符按现有代码）：

```csharp
public IReadOnlyDictionary<string, int> GetTroopWeights(FiefWeightMode mode);
internal bool TryUpdateTroopWeights(IReadOnlyDictionary<string, int> weights);
public FiefPartyTemplate CreateInstance();
```

`GetTroopWeights` 返回独立只读快照，键为 `Troop.StringId`；未知枚举拒绝，不将未知值默认为 Default。Update 校验完整 key set、无负数、正权重总和大于0、结构资格及算术安全，再一次性修改全部 Entry；失败无部分写入。给 `TroopProductionEntry.Weight` 增加 private setter 和 internal 更新方法；构造逻辑、Troop、RequiredBarracksLevel 和职业兵语义不变。Update 不重新创建 Entry、不重建升级树、不写存档。原始共享模板不可被运行时 Update 修改（显式 guard）。

## 4. 每个封地独立实例

在 `FiefPartyData.InitialFeifPartyData()` 现有 `ResolveFiefPartyTemplate(_settlement)` 获取原始模板后 `CreateInstance()`。每个城镇/城堡独立，所属村庄沿用该实例。保持查找规则 `{culture}_{town|castle}{_port?}` 和港口 fallback，保留实际模板 ID（不是预期不存在的 port ID）。原始模板依然注册到两个仓库，运行时实例绝不能重新注册或覆盖共享模板。

深复制所有 Entry，保留 Troop 引用、默认 Weight、RequiredBarracksLevel；Profile 共享只读数据；独立构建 `_allEnableTroops`、`_supplyBranches`、`_ambiguousSupplyTroops`，确保映射指向本实例 Entry。可复用 InitAllEnableTroops；不要按当前权重重新定义身份。`MBObjectBase.StringId`/构造方式须查实际依赖 API；如果无法安全实例化，不假造对象注册，使用保持现有访问合约的最小运行时实现并报告。禁止浅克隆导致 Entry 或映射共享。不要把模板对象加入存档。

## 5. 零权重：结构资格固定

`SupplyBranches` 与 `InitAllEnableTroops()` 目前通过实际 Weight >0 筛根。改为依据原始模板默认正权重根（当前全部为正），固定结构集合；当前 Weight=0 的结构根仍包含在 SupplyBranches 和分支映射中。原有 `_allEnableTroops` 与跨根歧义判定保持不变；切换模式不能使歧义突然消失或重新出现。

`EnsureDailySupplyBranchQuotas()` 继续用 Entry.Weight 计算预算和最大余数：零权重配额=0，仍在字典中；整套零由上游拒绝。已有 Ready/Serving/Cooling 照常统计供养、征召、返回和冷却；不清理，不释放 Hearth，不强制转换。零权重禁止新增供养负担和正成本差升级。已有超额分支只停止新入，其他分支也仍受总预算限制。`CanIncreaseSupply()`、`TryAddFeudalTroops()`、`PerformAutoUpgrade()` 原有配额门槛应自然满足，检查所有调用点，必要时只修正与零权重混淆的结构资格。玩家征召沿用现有非模板加权路径；AI 仍默认。不要修改专业兵、自动升级算法或跨根歧义规则。

已知基线风险：ModifiedTroops `vlandian_footman` 升级树可达 `vlandian_light_cavalry`（另一根）。测试时应对比默认旧行为，记录实际分支歧义，不能通过动态过滤零权重根、改升级树或重分配根来掩盖。

## 6. 方案 C：缓存主动失效

在 `VillageFiefData.cs` 将现有 `InvalidateDailySupplyBranchQuotas()` 改为 internal。保持 `EnsureDailySupplyBranchQuotas()` 公式及缓存条件不变；不新增 WeightVersion，不取消缓存。

在 FiefPartyData 新增 `internal bool UpdateTroopWeights(IReadOnlyDictionary<string,int> weights)`：校验模板已建立、数据合法；调用实例的 TryUpdate；成功后遍历全部非空 Villages 实例调用 Invalidate（包括潜在缓存旧数据，不创建新村庄记录）；返回 true。初始化期间可调用（模板已建立即可，不能要求尚未置位的 IsRuntimeReady），但外部玩家提交入口由阶段03检查 readiness。失败不改权重、配额或兵员。此为后续 Behavior 唯一运行时写入入口。

## 7. 验收与交付

- XML 结构和默认值逐项对比旧文件：21模板、23根ID、67条；所有三套模式均有正权重，帝国海军仅 port。用脚本或实际测试记录结果。
- 两个同模板城镇实例、原始模板三者 Entry 引用独立；修改 A 不影响 B/原始模板，分支映射仍引用原有 A Entry，模板未重复注册。
- 同一游戏日、同一 Hearth/doctrine 连续更新权重再读取配额：以 80 户瓦兰迪亚预算为例，质量权重 2:1:4:0:1 得 20/10/40/0/10，数量 0:0:0:5:3 得 0/0/0/50/30；零根查询无 KeyNotFound；总额80。实际存量/歧义会限制生产，此为配额公式测试。
- 权重全零、负数、缺键、多键、未知模式提交拒绝且无部分写入；缺新 XML 属性回退默认；非玩家正常路径不改变默认权重。
- 构造含 Ready/Serving/Cooling 的零权重分支，权重修改前后供养统计及记录相同，新增/正差升级拒绝，已有兵正常结算。测试当前玩家/AI默认行为无回退。
- 编译 ModifiedArmy，检查 git diff --check、XML 解析；报告实际命令和未能执行的游戏测试，不自动部署/提交。建议 commit `fix(fief): support independent settlement troop weight templates`。
