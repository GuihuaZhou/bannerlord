# ModifiedArmy / ModifiedPolitics 军事制度与财政平衡：Codex 施工方案 V3

> 状态：设计已确认，待施工。本文件完整替代此前 Military_Fiscal_Balance 及 Detailed 版本，不再参考旧版中的城堡优先扣税、跨村庄比例分摊、最大余数法、财政结算快照设计。
> 基线：GitHub `GuihuaZhou/bannerlord` main，2026-12-04 已上传新版原版反编译参考代码。施工以本地最新工作树和实际游戏 DLL 为准。
> 工作目录：`D:\workspace\bannerlord`。阅读仓库 AGENTS.md / agent.md 等约束，检查 git status、diff，不覆盖用户已有改动。只修改本任务范围；完成编译及可执行验证，不自动提交、不自动部署。

## 1. 最终需求与范围

目标：帝国依靠常备军和土地财政；阿塞莱依靠商业财政及混合军事制度；瓦兰迪亚依靠封建供养。文化财政优势在相同通用加成条件下保持独立，人口容量提供长期发展潜力。

| 项目 | 确认值 |
|---|---|
| 阿塞莱军事权重（封邑/职业/雇佣） | 3/4/3（远端已符合，本地核查即可） |
| 帝国免薪期 | 35→28天 |
| 瓦兰迪亚返乡冷却 | 2→3周 |
| 港口城镇人口容量 | 所有文化 ×1.20 |
| 斯特吉亚、库赛特人口容量 | 原值不变 |
| 帝国土地税、关税 | 完整文化条件分别 +20%、+15% |
| 阿塞莱土地税、关税 | 分别 0%、+25% |
| 文化维度 | 定居点、家族、王国独立查表；加法合计，整体独立乘法 |
| 税收政策 | 加入现有通用百分比因子，不再独立乘法 |
| 村庄收入 | 适用文化土地税倍率 |
| 封建兵减免 | 本村优先，村庄不足的部分由其所属城堡/城镇土地税承担；其他村庄不承担 |
| 减免比例 | 保持标准工资×50%（继续读现有配置） |

明确不改：职业/封邑生产、驻军容量、兵种模板、招募权重（除阿塞莱指定项）、兵源供养成本、工资模型、战时工资倍率1.2、粮食、人口增长率、原有七文化基础容量、外交贡赋规则、实际市场贸易税率。无新存档字段、Saveable ID、SyncData、MCM 设置。不得修改 `code/` 反编译参考目录。玩家和 AI 共用相同规则。

## 2. 已核实的新版本体与项目调用链

以下均为前次读取 Git 仓库时所见源码；短 SHA 用于定位文件版本，不是整仓 commit。施工前重新确认本地 DLL 签名与参考源码一致。

| 文件（仓库根路径） | 真实行为 / 施工结论 |
|---|---|
| `code/DefaultClanFinanceModel.cs` (9cde96e7) | 私有 `AddSettlementIncome`：每个 town 先 `SettlementTaxModel.CalculateTownTax`，再活动财政模型 `CalculateTownIncomeFromTariffs`、`CalculateTownIncomeFromProjects`，最后 `this.CalculateVillageIncome` 遍历 `town.Villages`。无需跨村分摊或全局结算快照。 |
| `code/ClanFinanceModel.cs` (a2051062) | 两个目标财政方法仍为 abstract，可由派生模型 override。 |
| `code/DefaultSettlementTaxModel.cs` (8950e7d5) | `CalculateTownTax` 调用私有日税计算：繁荣度×0.35，原版政策、技能、文化特性、治安、忠诚、建筑，最终 `Clamp(0,float.MaxValue)`。继续 base 调用，不复制。 |
| `code/SettlementTaxModel.cs` (750bd319) | `CalculateTownTax(Town,bool)` 独立于 `GetTownTaxRatio/GetVillageTaxRatio/CalculateVillageTaxFromIncome`。不修改后面这些交易征税接口。 |
| `code/ExplainedNumber.cs` (fe26b636) | 未裁剪值 `BaseNumber + BaseNumber*SumOfFactors`；`ResultNumber` 读取时 Clamp；`Add` 改 BaseNumber，`AddFactor` 累加 SumOfFactors；明细显示传入的因子×100。 |
| `code/Building.cs` (98ddc32a) | `AddEffectOfBuilding` 根据 BuildingEffectIncrementType 分别 Add 或 AddFactor；保留原版固定金额语义。 |
| `code/ClanVariablesCampaignBehavior.cs` (c132f7bb) | 每日 `CalculateClanGoldChange(clan,false,true,false)`，Round 后 `GiveGoldAction.ApplyBetweenCharacters`。不得自行发钱。 |
| `code/CampaignEventDispatcher.cs` (5d5ddae7)、`code/CampaignEvents.cs` (ac3279b6) | `OnPlayerEarnedGoldFromAsset(AssetIncomeType,int)` 为公开事件入口，后者转发到监听器。新财政模型可保持事件一次且金额正确。 |
| `code/DefaultPartyWageModel.cs` (94ef839c) | 本体工资与 Mod 不同；减免必须使用当前活动 PartyWageModel.GetCharacterWage。 |
| `ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Models/NewPartyWageModel.cs` (f625d917) | 已重写高等级工资及雇佣兵倍率，保持不变。 |
| `ModifiedArmy/ModifiedArmy/Fief/Models/FiefPartyManager.cs` (cd8c97d4) | 原 `GetFeudalTaxReliefAmount` 只支持堡垒；已有 QueryFeudalTroops 支持村庄、GetFiefData 只查已有字典。 |
| `ModifiedArmy/ModifiedArmy/Fief/Models/PartyData/FiefPartyData.cs` | `CalculateFeudalTaxReliefAmount` 遍历 OrderedVillages，再遍历各村 QueryFeudalTroops(template).Troops，按 Total×单兵工资求和。 |
| `ModifiedPolitics/ModifiedPolitics/HeroOffices/Models/OfficeSettlementModels.cs` | 现有 OfficeSettlementTaxModel 是活动土地税模型；官员 AddFactor，政策目前归一化成乘法，减免目前全部扣堡垒。 |
| `ModifiedPolitics/ModifiedPolitics/Main.cs` | 在 OnGameStart 加载 SettlementEconomyConfig 并注册 OfficeSettlementTaxModel；尚无自定义 ClanFinanceModel。 |
| `ModifiedDiplomacy/ModifiedDiplomacy/Subjects/Patches/SubjectTributeFinancePatch.cs` | Postfix 直接 patch DefaultClanFinanceModel 的 CalculateClanGoldChange/Income/Expenses，不能绕过这些入口。 |
| `ModifiedDiplomacy/ModifiedDiplomacy/KingdomDiplomacy/Finance/SubjectTributeCalculator.cs` | 贡赋评估嵌套调用活动 ClanFinanceModel.CalculateClanGoldChange(false)，已有 IsBuildingAssessment guard。保持原逻辑。 |

注意：新版 PerkHelper.AddPerkBonusForTown 增加 bool 参数；新版家族收入内部包含贸易协定收入。禁止复制整个原版财政模型、复制旧版 perk 计算或重写家族日结入口。参考源码不是实机运行证据；若真实 DLL 不符，先报告差异，按本设计等价适配。

## 3. 军制配置修改

文件 `ModifiedArmy/ModifiedArmy/ModuleData/militaryConfig.xml`。只改对应文化节点，不全局字符串替换。

| 文化 | fief/professional/mercenary | freeWageDays | returnCooldownWeeks |
|---|---|---:|---:|
| empire | 1/4/3 | 28 | 2 |
| aserai | 3/4/3 | 35 | 2 |
| vlandia | 7/2/1 | 42 | 3 |
| sturgia | 6/4/1 | 28 | 2 |
| khuzait | 5/3/2 | 28 | 2 |
| battania | 3/1/1 | 21 | 3 |
| nord | 5/2/1 | 21 | 3 |

现有 `FiefPartyData.CreateServingDetachment` 取模板文化 doctrine.Service.FreeWageDays；`FiefServiceBatch.Create` 保存到 SaveableProperty(4)，SplitTo 继承旧值。故仅新帝国服役批次28天，旧批次35天不迁移。返乡 `FiefPartyReturn.cs`、`FiefTroopAdmission.cs` 使用现有 ReturnCooldownWeeks 创建/选择批次；`FiefReturnBatch.WaitWeeks` 已保存，旧批次剩余周数不重置，新批次3周（现有周 tick 语义，不擅自改为精确21天）。不改账本、每日服役计时、返乡状态机。

## 4. 港口人口容量

修改 `ModifiedPolitics/ModifiedPolitics/ModuleData/settlement_economy.xml` 与 `SettlementEconomy/Config/SettlementEconomyConfig.cs`（下文 MP 指 `ModifiedPolitics/ModifiedPolitics/`，MA 指 `ModifiedArmy/ModifiedArmy/`）。

在已有 `Population` 节点增加 `<PortCapacityFactor value="1.20" />`，不替换其他节点。配置类新增 `public float PortCapacityFactor { get; private set; }`，在 `Deserialize` 中读取并用原有 Number/Positive 辅助方法验证有限、>=1；缺失默认1.20（工程缺省，发布文件显式配置）。不改变现有 MBObject 注册流程。

`GetCapacity(Settlement settlement)` 原有分支保留，最终堡垒分支改为：

```csharp
float wall3 = settlement.IsCastle ? culture.CastleCapacity : culture.TownCapacity;
float factor = settlement.IsTown && settlement.HasPort ? PortCapacityFactor : 1f;
return wall3 * GetWallFactor(settlement.Town.GetWallLevel()) * factor;
```

村庄直接返回 VillageCapacity；港口不改变村庄、城堡，不增加直接繁荣度倍率。墙级仍0.4/0.7/1，城镇每户支持5繁荣度，城堡3，超额衰减84天。所有消费者继续通过 GetCapacity/GetNaturalCapacity（人口预测、初始化、UI、职业征募人口阈值等），禁止下游再乘一次。港口容量增加后既有职业兵人口保留阈值也会随之改变，属于原公式正常联动。

| 文化 | 村庄 | 普通城镇 | 港口城镇 | 城堡 | 普通/港口理论繁荣度上限 |
|---|---:|---:|---:|---:|---:|
| 帝国 | 700 | 2800 | 3360 | 800 | 14000/16800 |
| 阿塞莱 | 550 | 2600 | 3120 | 650 | 13000/15600 |
| 瓦兰迪亚 | 900 | 1850 | 2220 | 750 | 9250/11100 |
| 斯特吉亚 | 650 | 1650 | 1980 | 600 | 8250/9900 |
| 库赛特 | 550 | 1500 | 1800 | 500 | 7500/9000 |
| 巴旦尼亚 | 650 | 1200 | 1440 | 450 | 6000/7200 |
| 诺德 | 550 | 1000 | 1200 | 400 | 5000/6000 |

均为三级城墙；旧存档已有 Hearth 不迁移、不直接补人口或繁荣度。新开档/缺失条目继续由现有 GetInitialHearth（容量×初始化比例后取整）初始化。

## 5. 文化财政配置和取值

在 `settlement_economy.xml` 的现有 SettlementEconomyConfig 元素下增加独立节点（不是新 XML 根）：

```xml
<CulturalFiscalEfficiency>
  <Culture id="Culture.empire">
    <LandTax settlement="0.05" clan="0.05" kingdom="0.10" />
    <Tariff settlement="0.05" clan="0.05" kingdom="0.05" />
  </Culture>
  <Culture id="Culture.aserai">
    <LandTax settlement="0" clan="0" kingdom="0" />
    <Tariff settlement="0.10" clan="0.05" kingdom="0.10" />
  </Culture>
</CulturalFiscalEfficiency>
```

在 `SettlementEconomyConfig.cs` 新增独立文化财政字典及两个税种各三字段的只读配置对象，沿用 NormalizeCultureId、StringComparer.OrdinalIgnoreCase、NonNegative/Number/Error、Deserialize Clear 和最终 Register。未配置文化或整段节点缺失时财政加成0（兼容旧XML）；存在条目必须完整，重复/未知文化、NaN/Infinity/负数报错。不要改变人口配置七文化必填规则。不得在业务代码另硬编码帝国、阿塞莱倍率。

建议新增 `MP/SettlementEconomy/Models/CulturalFiscalModel.cs`，负责按 Settlement/OwnerClan/Kingdom 文化三维独立查表，并提供总和；采用实际领地所有者，不取玩家、总督、领主英雄文化。王国不存在或已灭亡则王国维为0，不以家族文化代替。村庄第一维取本村 Settlement.Culture，不取 Bound.Culture。易主、转投王国按当前状态即时计算，不做持久缓存。

| 定居点 / 家族 / 王国 | 土地税 | 关税 |
|---|---:|---:|
| 帝国/帝国/帝国 | 20% | 15% |
| 阿塞莱/阿塞莱/阿塞莱 | 0% | 25% |
| 瓦兰迪亚/帝国/帝国 | 15% | 10% |
| 帝国/瓦兰迪亚/瓦兰迪亚 | 5% | 5% |
| 帝国/阿塞莱/阿塞莱 | 5% | 20% |
| 阿塞莱/帝国/帝国 | 15% | 20% |
| 帝国/帝国/无王国 | 10% | 10% |
| 阿塞莱/阿塞莱/无王国 | 0% | 15% |

土地税：堡垒税收、村庄领主收入；关税：原版 CalculateTownIncomeFromTariffs 的收入。不要给村庄再加关税倍率。不修改独立项目、工坊、商队、赔款、贸易协定收入、附庸贡赋等额外入口。原版已经计入土地税/关税的建筑收入原样保留（包括同一个建筑在原版不同入口的行为），不要修正原版无关问题。

## 6. 计算公式与整数契约

土地税减免前 `T = max(0, B*(1+A+P))*(1+C_land)`（B 为原版 BaseNumber，A 为通用百分比含官员，P 为政策）；村庄减免前 `V_i = max(0, nativeVillageIncome)*(1+C_land_i)`；关税 `R = max(0,nativeTariff)*(1+C_tariff)`。保留原版固定金额、非百分比政策和技能计算，不将它们重新分类重算。现有高低税政策只适用于堡垒，不传播至村庄或关税。

| 政策 | P | 忠诚度/天 | 繁荣度/天 |
|---|---:|---:|---:|
| 极低 | -0.50 | +1 | +1 |
| 低 | -0.25 | +0.5 | +0.5 |
| 正常 | 0 | 0 | 0 |
| 高 | +0.25 | -1.5 | -1.5 |
| 极高 | +0.50 | -3 | -3 |

建议的统一整数契约（工程细节，避免调用方自行舍入）：村庄最终毛收入按非负值向下取整（接近整数的浮点误差用 double 或明确精度处理，不对真实小数四舍五入）；本村理论减免 `D_i = floor(标准工资总和 * 配置减免比例)`；每村取整一次，所有消费者使用同一 helper。堡垒保留 ExplainedNumber 浮点表示，真正结算仍为本体 `(int)ResultNumber`；减免为整数固定金额，最多扣至0。关税仍按本体 `(int)ResultNumber` 结算和发送事件。使用足够宽整数及 checked/saturating 边界处理，禁止 int 溢出变成负收入。理论减免按村取整可能比原先全领地浮点聚合少不足1/村，属于本方案显式舍入选择，不应无声引入更多误差；如改用其他规则须报告理由并保证同一村预览/实际一致。

### 6.1 土地税模型具体实现

修改 `MP/HeroOffices/Models/OfficeSettlementModels.cs` 中 `OfficeSettlementTaxModel.CalculateTownTax`，沿用唯一活动模型，不新增竞争的 SettlementTaxModel。

1. `base.CalculateTownTax(town, includeDescriptions)` 保留原版政策、建筑、技能及 clamp。
2. 税务官员原有 `AddFactor(factor, TaxOfficeText)` 保持。
3. 政策改为 `result.AddFactor(tax.Multiplier - 1f, TaxPolicyText)`，删除原来的乘以 existingMultiplier 逻辑。
4. 文化独立乘区：先取 `m = 1f + result.SumOfFactors`，`C` 为三维总和，调用 `result.AddFactor(C*m, ...)`，得到 `(1+A+P)*(1+C)`。保留最小0限制；若通用结果为0或负，不得凭文化加成生成正收入。新版原版上限为 float.MaxValue。若实际 DLL 有有限上限，需要在应用文化后保证约定限值和实际目标一致，勿盲目使用归一化公式。
5. 求当前堡垒各村不足减免之和（见第7节），在文化后扣固定金额。禁止保留旧 `GetFeudalTaxReliefAmount(fief)` 的全额扣除与新扣除并存。

`ExplainedNumber.Add` 会进入 BaseNumber，并再次乘因子。若需要扣除 d（非负且不超过正的 ResultNumber），必须 `result.Add(-d/(1f+result.SumOfFactors), FeudalTaxReliefText)`，仅在正且有限倍率下执行；倍率<=0时结果本就为0，不扣，不做除零。对极小正因子/极大基数导致的误差，按实际结果校验，必要时采用明确的净额重建方法并保留解释；禁止静默跳过应扣金额。最后 LimitMin(0)；保留其他有效限值。

**解释明细注意**：AddFactor 传入的是 `C*m`，例如名义20%、通用倍率1.85时显示37%是数学等效因子，不是文化本身37%。固定减免 Add 的归一化金额也不是实际扣除金额。使用明确的本地化标题（例如“文化财政 +20%（折算因子）”“封建兵税赋减免 200（折算基数）”），或在已有 tooltip 中显示真实名义倍率与实际减免；不能误导玩家、不能为显示再加一次。现有解释结构无法表达独立乘区时接受等效因子显示，必须注明真实值。核查 UI 整数截断与净额解释。

极低忠诚度原版 AddFactor(-1)：新加法政策和其他通用加成有可能抵消该因子，导致存在正收入。这是用户确认的加法模型的直接结果，不擅自添加“极低忠诚度强制零税”规则；测试并报告。无文化加成时必须与修改政策后的原版计算一致。

## 7. 封建兵减免：村庄优先（替代旧版全部分摊逻辑）

### 7.1 唯一正确规则

每个村庄只承担自身绑定封建兵的标准工资减免。统计 Ready/Serving/Cooling 全部当前登记兵，包括伤员；沿用现有 FiefTroopQuery、模板过滤和实际等级工资。保留 `HearthEconomy.FeudalTaxReliefWageRatio` 当前0.5，不硬编码、不使用实际支付的工资，不乘战争、技能、免薪、文化倍率；服役状态变化不应改变同一批士兵标准减免。不得重新创建、修复或清理兵员数据来获取财政信息。

对本村 i：

```
D_i = floor(wage_i * ratio)
V_i = 本体收入经文化土地税乘区后的整数毛收入
vRelief_i = min(V_i, D_i)
shortfall_i = D_i - vRelief_i
netVillage_i = V_i - vRelief_i
```

对于所属堡垒（城镇、城堡同规则）：

```
S = sum(shortfall_i)  // 仅当前合法附属村庄
fortRelief = min(max(0,T), S)
netFort = max(0,T-fortRelief)
```

未兑现部分放弃，不转移到其他村、领地或次日，不扣关税、项目或其他收入。被劫掠村庄收入0，其减免全转所属堡垒。当前合法附属关系依据 `village.Bound == fortification.Settlement`，所有者需与堡垒一致；异常未分配所有者/跨家族数据不得把减免转嫁给其他家族，保持原版基础收入路径并报告异常。无附属村/无登记兵时减免0。

### 7.2 ModifiedArmy 查询接口：只读复用

现有 `MA/Fief/Models/PartyData/FiefPartyData.cs` 的 `CalculateFeudalTaxReliefAmount(float wageRatio)` 已按村庄遍历 QueryFeudalTroops(template).Troops。抽取共用单村工资统计，建议新增 manager 公共方法 `GetVillageFeudalTaxReliefAmount(Settlement villageSettlement)`（float/double 返回理论值，按本方案统一在财政层取整）。

首选方案：在 `MA/Fief/Models/FiefPartyManager.cs` 检查参数 Village、Bound、当前 FiefData，复用 `QueryFeudalTroops(villageSettlement, FiefTroopState.All, excludeRecovery:false)`；先核查此公开查询与旧 `OrderedVillages` + `VillageFiefData.QueryFeudalTroops` 对恢复中数据的语义是否等价。若不完全等价，直接在 FiefPartyData 新增按当前村庄过滤的内部查询，抽取旧 `CalculateFeudalTaxReliefAmount` 内的共用工资 helper；不要使用 GetVillageFiefData 的跨领地 fallback 作为财政归属。旧总额接口保留兼容，不能为了新功能改其他调用方语义。没有合法记录、模板或模型时按原有0值语义返回。查询只读，不新增 ledger/cache/save fields。

工资核算核心（伪代码）：

```csharp
long wages = 0;
foreach (var pair in snapshot.Troops)
    wages = checked(wages + (long)Math.Max(0, wageModel.GetCharacterWage(pair.Key)) * pair.Value.Total);
return wages * (double)ratio;
```

### 7.3 ModifiedPolitics 纯计算 helper

建议新增 `MP/SettlementEconomy/Models/FeudalTaxReliefModel.cs`，职责仅限整数化理论减免、单村净收入及剩余减免、堡垒不足汇总。可用不可变小 struct `VillageRelief`（Gross, Requested, Deducted, Shortfall, Net），不保存、不全局缓存。计算一村只依赖本村的 gross 和 request；不能调用堡垒最终税收。堡垒汇总时必须使用第8节提供的**减免前**村庄查询，禁止调用已减免的 `CalculateVillageIncome` 再扣一次。

示例：村A毛收入100、理论减免300，村B毛收入750、理论减免450；堡垒毛税350。

| 项目 | 毛收入 | 减免 | 净收入 | 转堡垒不足 |
|---|---:|---:|---:|---:|
| A | 100 | 100 | 0 | 200 |
| B | 750 | 450 | 300 | 0 |
| 堡垒 | 350 | 200 | 150 | 0 |
| 合计 | 1200 | 750 | 450 | — |

若堡垒只有50，则堡垒净0，未兑现150，B净收入仍300。禁止把150再分摊给B。

## 8. 财政模型施工（首选实现路径）

新增 `MP/SettlementEconomy/Models/SettlementEconomyClanFinanceModel.cs`，继承 `DefaultClanFinanceModel`；在 `MP/Main.cs` 的 OnGameStart 模型注册区、原配置成功加载后注册一次 `campaignStarter.AddModel(new SettlementEconomyClanFinanceModel());`。保留 OfficeSettlementTaxModel、OfficeSettlementLoyaltyModel 等注册。已有 SDK-style csproj 自动编译新文件，无需新增包、Harmony 或项目依赖。

只 override 以下两个原版入口，另提供明确命名的只读毛收入 helper。不覆盖家族收入/支出/净收入总入口，不修改其 private 方法，不创建跨日或跨调用的财政快照。若本地有其他财政模型，先核对加载顺序与模型实际类型，不覆盖已有功能；实际 DLL 的 virtual dispatch 必须验证。

### 8.1 村庄毛收入只读接口（避免递归）

在派生模型内提供 `internal int CalculateVillageGrossIncome(Clan clan, Village village)`，执行：

```csharp
// 伪代码，按本地 API、namespace、边界检查完善。
int native = base.CalculateVillageIncome(clan, village, false);
float cultureBonus = CulturalFiscalModel.GetLandTaxBonus(village.Settlement).Total;
return ToNonNegativeIncome(Math.Max(0, native) * (1d + cultureBonus));
```

`ToNonNegativeIncome` 按第6节整数规则，防止溢出。**不调用 Campaign.Current.Models.ClanFinanceModel.CalculateVillageIncome** 来实现 gross，否则调用派生 override 后已经扣除本村减免，造成循环或重复扣除。base(false) 保留本体当前 LandTax 5%、ForestKin、Logistician 的整数及先后计算行为，不手写复制技能逻辑。

土地税模型的 `CalculateTownTax` 在文化乘区之后读取当前活动 `SettlementEconomyClanFinanceModel` 的 gross helper；对 town.Villages 中合法附属村逐一计算 shortfall，累加后扣堡垒税。可将循环放入 FeudalTaxReliefModel，传入只读 gross 查询委托，禁止该 helper 再访问最终堡垒税收。

实际活动模型未就绪或不是预期类型时，不要通过最终村庄收入冒充毛收入。应显式检测并报告模型注册冲突；如确需兼容回退，必须同一套减免规则整体切换，避免只有村庄扣税或城堡重复扣全额。启动/加载阶段的缺数据按现有0减免行为处理，不创建兵员记录。

### 8.2 村庄收入 override

新版原版方法签名：

```csharp
public override int CalculateVillageIncome(
    Clan clan, Village village, bool applyWithdrawals = false)
```

参考伪代码（不得直接复制而不检查本地可编译性）：

```csharp
// 先取得本体此次提取量；与 base 方法的 int 转换和村庄状态判断一致。
int rawWithdrawal = (village.VillageState == Village.VillageStates.Looted ||
                     village.VillageState == Village.VillageStates.BeingRaided)
    ? 0
    : (int)((float)village.TradeTaxAccumulated / RevenueSmoothenFraction());

int gross = CalculateVillageGrossIncome(clan, village);
int requested = FeudalTaxReliefModel.GetVillageRequested(village.Settlement);
int net = gross - Math.Min(gross, requested);

if (applyWithdrawals)
{
    village.TradeTaxAccumulated -= rawWithdrawal;
    if (clan == Clan.PlayerClan)
        CampaignEventDispatcher.Instance.OnPlayerEarnedGoldFromAsset(
            DefaultClanFinanceModel.AssetIncomeType.Taxes, net);
}
return net;
```

重要：保留原版零收入时的事件触发次数（玩家 true 路径仍发送一次，金额可为0）。只扣原版 rawWithdrawal，不扣 gross 或 net，不因封建减免把原始税款返还税池。false 路径不改累计值、不发事件、不改变金钱。不要执行 `base.CalculateVillageIncome(..., true)` 后再次扣税；不得在此处直接调用 GiveGoldAction。若调用 clan 与实际 OwnerClan 不一致，按真实领地文化判定且不得让其他家族负担本村减免；记录该异常契约，常规归属一致路径不得误判。保留原版对输入的合法性要求，不扩展或吞掉原版异常。

### 8.3 关税收入 override

新版原版方法签名：

```csharp
public override ExplainedNumber CalculateTownIncomeFromTariffs(
    Clan clan, Town town, bool applyWithdrawals = false)
```

参考伪代码：

```csharp
int rawWithdrawal = (int)((float)town.TradeTaxAccumulated / RevenueSmoothenFraction());
ExplainedNumber result = base.CalculateTownIncomeFromTariffs(clan, town, false);
float bonus = CulturalFiscalModel.GetTariffBonus(town.Settlement).Total;
result.AddFactor(bonus * (1f + result.SumOfFactors), CultureTariffText);
// 保证符合设计非负收入及原版整数结算约定；不改变原有建筑和技能项。
if (applyWithdrawals)
{
    town.TradeTaxAccumulated -= rawWithdrawal;
    if (clan == Clan.PlayerClan)
        CampaignEventDispatcher.Instance.OnPlayerEarnedGoldFromAsset(
            DefaultClanFinanceModel.AssetIncomeType.Taxes, (int)result.ResultNumber);
}
return result;
```

原版先把累计税池平滑提取值转 int 再 MathF.Round；在正常 int 金额范围两者一致，施工应保留原版转换及必要的边界校验。`RevenueSmoothenFraction()` 现为5f，但必须调用接口，禁止硬编码。原版关税构造 ExplainedNumber 时 includeDescriptions=false，派生模型不需要为加成强制开启解释。若出现负因子或异常负税池，保留原版原始扣除契约、按设计保证净额非负并记录差异，不在本任务顺手修复税池源头。

例：累计5000、平滑系数5、原版关税1300、阿塞莱+25% => 净关税1625，累计税池4000，玩家事件1625一次。村庄累计500、原版毛100、帝国+20%、本村请求300 => 毛120，净0，剩余减免180，累计税池400，玩家事件0一次。

### 8.4 为什么不需要旧版财政快照

已核实 `DefaultClanFinanceModel.AddSettlementIncome` 对每个堡垒的顺序为：

1. 调用活动 SettlementTaxModel.CalculateTownTax。此时相关村庄累计税收尚未因该堡垒的逐村结算被提取，读取 base(false) 计算其 gross 与 shortfall。
2. 计算并提取该堡垒关税（只影响 town.TradeTaxAccumulated）。
3. 计算项目收入。
4. 依次调用 `this.CalculateVillageIncome`，只查询当前村庄自身 gross、requested 并结算；不需要再查询其他村庄余额。

因此在这一条已核实的原版路径中，前一村提取不会影响后一村减免。无需 SettlementFiscalScope、比例分配器、最大余数法、跨村收入缓存、总财政入口 override 或新 Harmony 结算补丁。UI 逐村 false 预览也不改变累计值。

必须检查实际 DLL 中 `this.CalculateVillageIncome` 为虚分派并实际进入派生模型；检查是否有其他 Mod 在同一结算中提前提取村庄收入、或在税收与村庄调用之间同步改变领地所有者/封建兵记录。若出现确凿的额外调用路径违反此前提，记录实际调用链，并以最小范围的单堡垒调用上下文解决，而非默认恢复复杂的跨家族快照。独立 false 查询反映查询时数据；不能承诺在实际扣款后重新预览仍等于扣款前快照，这是原版税池变化造成的正常现象。

### 8.5 与王国政策及 ModifiedDiplomacy 的兼容

`DefaultClanFinanceModel.CalculateClanIncomeInternal` 先处理 ruling clan income，再 AddSettlementIncome。`AddRulingClanIncome` 中：LandTax 按其他领主村庄原始税池计算5%；WarTax 查询活动堡垒税模型，取其税额5%；CrownDuty/RoadTolls 可能在普通领地关税计算前提取 town 税池。原样保留。WarTax 可能自然随新堡垒净税变化，不额外乘文化倍率；LandTax 的王室份额不做文化额外加成。实际对比预览和结算时须使用相同的原版提取顺序，王国政策改变税池导致的原版预览差异不得被误判为本任务重复提取。

`ModifiedDiplomacy/.../SubjectTributeFinancePatch.cs` patch 的是 DefaultClanFinanceModel.CalculateClanGoldChange/Income/Expenses。新模型继承这些方法，不 override、不绕过原版总入口，保留现有 Harmony Postfix。贡赋评估中重新调用活动模型 false 时，不需要全局递归锁；其既有 IsBuildingAssessment guard 保持不变。测试附庸缴纳方、宗主收取方、嵌套预算查询均无重复贡赋/额外税池扣除。避免为兼容性另写贡赋计算。

## 9. UI、AI 与本地化

- `MP/KingdomFief/Models/SettlementFinanceBreakdown.cs` 已通过活动税收/财政模型读取 Taxes、Tariffs、VillageIncomes、ProjectIncome、GarrisonWages。保留这一事实来源，村庄/城堡显示净额，Profit 仍为各净收入之和减驻军工资。无需在 UI 新增另一条参与合计的减免费用行。
- `MP/KingdomFief/UI/KingdomSettlementFinanceVMMixin.cs` 当前 AddIfNonZero，不会展示净收入0的村庄；本轮不改变列表布局。如补减免说明，仅作 tooltip/明细解释，不再次参与合计。若不新增 tooltip，至少保证土地税解释和现有净收入正确。
- `MP/SettlementEconomy/Presentation/TownManagementTaxPolicyVMMixin.cs` 已确认仅五档选项，切换后 RefreshTownManagementStats。保持五档名称及交互，核查实际用到的 `MP_TaxIncomeMultiplier` 文本，若仍显示“税收：×倍率”，改成百分比加法文案，同时修改调用者传参（不可仅改翻译占位符导致数值错误）。未被引用的旧字符串可保留或一致修正，不新建冗余UI。
- `MP/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml`：沿用 `MP_FeudalTaxRelief`，必要时新增文化财政/实际减免说明；英文 TextObject 与中文占位符一致，遵守仓库已有本地化规则。
- `MP/SettlementEconomy/Behaviors/SettlementTaxPolicyBehavior.cs` 和 `Models/SettlementTaxDecisionModel.cs`：保持财政状态和民生需求、切换保护规则及五档数值。当前行为通过 ClanFiscalStateModel 金钱阈值与候选忠诚/繁荣度评估选择政策；不需要为此改写决策树，只核查是否存在旧独立乘法收入假设。
- `MA/Recruitment/Finance/ClanRecruitmentBudgetManager.cs`、`MP/KingdomClan/UI/KingdomClanFinanceUI.cs`、`MP/WarPotential/Models/WarPotentialModel.cs` 均读取活动财政模型，预期自动使用新净收入，无需修改。核对无硬编码或重复补偿即可。

## 10. 文件清单与推荐施工顺序

路径以仓库根目录的 MA、MP（见第4节）为前缀。新增类型命名为建议，可按项目风格调整，但不得改变职责边界。

| 阶段 | 文件 | 操作 |
|---|---|---|
| 1 | MA/ModuleData/militaryConfig.xml | 帝国28天、瓦兰迪亚3周、核查阿塞莱3/4/3 |
| 2 | MP/ModuleData/settlement_economy.xml | 港口倍率、文化财政参数 |
| 2 | MP/SettlementEconomy/Config/SettlementEconomyConfig.cs | XML解析、GetCapacity、文化查表 |
| 3 | MA/Fief/Models/FiefPartyManager.cs | 新增只读单村理论减免接口 |
| 3 | MA/Fief/Models/PartyData/FiefPartyData.cs | 如需要，抽取现有按村工资计算，保留总额 API |
| 3 | MP/SettlementEconomy/Models/CulturalFiscalModel.cs | 新增三维文化查表、共享乘区规则 |
| 3 | MP/SettlementEconomy/Models/FeudalTaxReliefModel.cs | 新增纯单村减免及堡垒剩余减免计算 |
| 4 | MP/SettlementEconomy/Models/SettlementEconomyClanFinanceModel.cs | 新增关税、村庄收入 override 与 gross helper |
| 4 | MP/HeroOffices/Models/OfficeSettlementModels.cs | 政策加法、文化乘法、仅扣各村不足 |
| 4 | MP/Main.cs | 注册唯一活动财政派生模型 |
| 5 | MP/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml | 财政说明本地化，核查旧文案 |
| 5 | MP/SettlementEconomy/Presentation/TownManagementTaxPolicyVMMixin.cs | 核查，不必强行修改 |
| 5 | MP/KingdomFief/Models/SettlementFinanceBreakdown.cs 等第9节 | 核查统一净收入，不重复计算 |

阶段1~2先验证配置兼容和人口容量；阶段3纯函数/只读查询测试；阶段4一次接入两端减免（不能部署只改一端的中间版本）；阶段5验证 UI/AI 和跨模块。不要新增旧版 SettlementFiscalScope、FeudalTaxReliefAllocation、全局结算缓存或新存档结构。`FiefSettlementTaxModel` 在 ModifiedArmy/Main.cs 中未注册，保持未启用；不要误启用旧模型。

## 11. 验收测试矩阵（输入与预期）

### 11.1 配置、军事、人口

| ID | 输入 / 场景 | 预期 |
|---|---|---|
| M01 | 三指定文化 XML | 3/4/3；帝国28天；瓦兰迪亚3周，其他文化不变 |
| M02 | 旧帝国服务35天及拆分 | 原值保留；新征召28天 |
| M03 | 旧瓦兰迪亚冷却剩1/2周 | 剩余值保留；新返乡3周 |
| M04 | 免薪到期 | 原有工资与超期服役语义不变 |
| P01 | 帝国港口墙1/2/3 | 容量1344/2352/3360 |
| P02 | 帝国普通城镇墙1/2/3 | 容量1120/1960/2800 |
| P03 | 七文化港口及村庄/城堡 | 表4正确；后两类不乘1.2 |
| P04 | 旧存档、新初始化 | 已保存人口不补；新初始化使用新容量 |
| P05 | 缺新增配置、重复文化、NaN、负倍率 | 缺省行为明确；非法配置依原启动验证拒绝 |

### 11.2 财政乘区

| ID | 输入 | 预期 |
|---|---|---|
| F01 | B=1000, A=.60, P=.25, C=.20 | 税毛2220（不是2400或2050） |
| F02 | 同上 C=0 | 毛1850 |
| F03 | B=1000, A=.60, P=-.25, C=.20 | 毛1620 |
| F04 | B=1000, A=0, P=0, C=.20 | 毛1200 |
| F05 | 原版关税1300，帝国/阿塞莱/其他 | 1495/1625/1300 |
| F06 | 原版村庄收入1000，帝国/阿塞莱 | 毛1200/1000 |
| F07 | 第5节混合文化表、无王国、易主 | 每维独立准确；无缓存旧值 |
| F08 | 0收入、因子为-1或低于-1 | 不因文化变正；无除零、NaN、负收入 |
| F09 | 原版极低忠诚-1、高税+.25、其他因子0，B=1000、C=.20 | 毛300；体现确认的加法语义，不擅自强制为0 |
| F10 | 税毛2220、剩余减免300 | 净1920，固定扣300不被倍率放大 |
| F11 | 固定建筑/技能金额、原版政策 | 保留 BaseNumber 与 SumOfFactors 原逻辑，不统一转百分比 |

### 11.3 村庄减免（毛收入与请求均为整数）

| ID | V_A / D_A | V_B / D_B | T | 预期 A净 / B净 / 堡垒净；未兑现 |
|---|---|---|---:|---|
| R01 | 100/300 | 750/450 | 350 | 0 / 300 / 150；0 |
| R02 | 100/300 | 750/450 | 50 | 0 / 300 / 0；150 |
| R03 | 750/300 | 750/450 | 350 | 450 / 300 / 350；0 |
| R04 | 0/300 | 750/450 | 350 | 0 / 300 / 50；0 |
| R05 | 0/300 | 0/450 | 100 | 0 / 0 / 0；650 |
| R06 | 100/0 | 750/0 | 350 | 100 / 750 / 350；0 |
| R07 | 100/300 | 750/0 | 50 | 0 / 750 / 0；150（禁止B代扣） |
| R08 | 100/300 | 无村B | 350 | 0 / — / 150；0 |
| R09 | 无村 | 无村 | 350 | — / — / 350；0 |
| R10 | 两村工资分别3、5，ratio=.5 | 毛收入均足够 | 任意 | 理论减免分别1、2；按村floor，而非汇总4 |

所有案例满足：村庄净收入非负、堡垒净税非负、同一村实际减免不超过本村请求及毛收入；堡垒只扣各村 shortfall 的总和且不超过自身税收；实际总减免 = 各村实际减免之和 + 堡垒实际减免。注意不能把总减免公式简化为 min(总请求, 所有土地收入总和)，因为允许别村保留盈余而本村仍有未兑现减免（R07）。

补充真实兵账验证：同村 Ready→Serving→Cooling 状态转换且兵种/数量不变，理论减免保持；升级改变标准工资后按新等级计算；伤员计数一次；死亡/解散/易主后只统计当前合法归属；战时倍率、免费期不会改变标准工资减免。两个村各自数据不得串账。

### 11.4 本体结算及兼容

| ID | 操作 | 预期 |
|---|---|---|
| C01 | 对村/关税重复 false 预览 | 同状态相同结果；无税池、事件、金钱变化 |
| C02 | 城镇累计5000，原版关税1300，文化25%，true | 返回1625，累计4000，玩家事件一次1625 |
| C03 | 村累计500，原版100，帝国20%，请求300，true | 返回0，累计400，玩家事件一次0，堡垒预先承担180 |
| C04 | 村被劫掠，累计仍有500 | 原版提取0，净0，请求转堡垒；累计不变 |
| C05 | 同领地两村颠倒迭代顺序 | 在相同初始状态下两村净收入和堡垒减免不变 |
| C06 | 实际每日家族结算 | 派生 override 生效；无额外 GiveGoldAction，税池扣原始量一次 |
| C07 | 多领地、两个家族、无王国 | 不串数据、无多余王国加成 |
| C08 | 附庸/宗主、贡赋评估重入 | 原补丁仍执行一次，false 重入无提取/递归异常 |
| C09 | LandTax/WarTax/CrownDuty/RoadTolls | 原版政策及顺序保持；仅允许新净收入自然变化 |
| C10 | 新版本体贸易协定 | 原版收入路径仍存在，不重复增加 |
| C11 | 领地财政UI、AI预算 | 同状态、同口径净值一致；注意真实结算后预览税池已改变 |
| C12 | 旧存档加载、退出并再开档 | 无新增保存字段、无跨档缓存、原兵账不破坏 |
| C13 | 实际活动模型被其他 Mod 覆盖 | 发现并报告；不得静默双扣或跳过半边减免 |

## 12. 编译、交付与明确未验证事项

施工前阅读仓库构建/部署脚本、当前项目约束。编译 ModifiedArmy 与 ModifiedPolitics，核对实际游戏 DLL 引用路径和新 API；按仓库既有测试脚本执行适用的静态检查及可执行测试。不要为通过本次编译擅自升级依赖、修改 `code/`、改部署脚本或恢复其他人改动。ModifiedDiplomacy 不需要修改，但需做兼容回归。无实际游戏环境时将相关测试标为 BLOCKED / 待实机验证，不伪造 PASS。用户另行决定编译后部署和 git commit。

交付摘要必须包含：实际修改文件、配置 diff、活动模型注册/分派证据、原版税池扣除量及玩家事件次数、按村减免实际结果、UI/AI读取路径、构建及测试结果、待实机验证项。特别报告低忠诚因子、整数舍入、名义文化倍率与 ExplainedNumber 等效因子说明，以及是否发现新版本体或其他 Mod 调用顺序冲突。

本文件新增的具体工程约定（用户未单独指定）：单村减免向下取整、旧服务/返乡批次保留已保存期限、缺新配置的默认值、解释明细的折算显示方式、首选派生财政模型实现。均基于现有代码与此前讨论，不改变已经确认的游戏平衡目标。最新本体核心反编译源码已核对，实际 DLL 虚分派、事件监听器全集、游戏运行和编译尚未验证。本文只提供施工方案，未修改仓库。
