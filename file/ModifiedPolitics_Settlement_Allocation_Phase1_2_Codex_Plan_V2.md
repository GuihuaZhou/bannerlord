# ModifiedPolitics 封地分配：阶段 1 / 2 Codex 详细施工任务书

版本：V2.0 · 2026-12-06  
目标仓库：`GuihuaZhou/bannerlord` · `main`  
远端代码核对基线：`af39c9c7d6b359a8baae6f2eade1f5a2f196e493`  
目标模块：`ModifiedPolitics/ModifiedPolitics`  
施工范围：仅封地价值评估、AI 申请意愿与自身影响力投入档位。  
交付要求：完成代码实现、静态检查和编译；报告运行时验证情况；不自动部署、提交或推送。

> 本文是施工方案，不是已实现报告。用户已完成接管本体封地分配流程，本任务是在现有自定义流程内替换两个模型，而非重新接管本体。第三阶段氏族合作、第四阶段君主裁决、第五阶段结算不在本次改造范围内。远端最新 main 已通过 GitHub 核对，较 V1.0 基线 `15c8826` 仅新增 `code/DefaultVillageTypes.cs`、`code/VillageType.cs`、`code/DefaultItemCategories.cs`，目标模块运行时代码没有变化；未访问本地工作区、游戏 DLL 或实际存档，最终以 Codex 本地检查为准。

## 0. 施工前必须阅读的约束

1. 在 `D:\workspace\bannerlord` 执行 `git rev-parse --show-toplevel`、`git branch --show-current`、`git rev-parse HEAD`、`git status --short`。记录当前 HEAD，与上述远端基线比较；若有更新，重新核对本文涉及的实际方法，禁止盲目覆盖。
2. 阅读根 `AGENTS.md` 与目标目录适用的所有 `AGENTS.md`。远端基线根规则已读；对 `ModifiedPolitics/AGENTS.md`、`ModifiedPolitics/ModifiedPolitics/AGENTS.md`、`ModifiedPolitics/ModifiedPolitics/SettlementAllocation/AGENTS.md` 的读取均返回 404，施工时仍应检查本地是否存在或新增更深层规则。
3. 遵循业务域优先、Model 无写入、Service 持有执行、Coordinator 编排的规范；禁止新建重复资源账本，禁止静态持有 Campaign 对象，禁止随意改变存档字段、SaveId、SyncData 键、Harmony 入口和原生决议事件。
4. 仅玩家所在王国内输出 AI 封地诊断；玩家未入国则不打印这些诊断。保留英文模板、中文汉化、结构化原因码及可识别的本地化名称。日志不能触发再次评估或资源写入。
5. 本次核心规则及公式已由用户确认。模型命名、异常防护、诊断字段与测试 seam 等属于工程实施建议，不得表述为用户逐项确认。不得以此为由顺手重写后续阶段。

## 1. 用户已确定的设计与本次实施默认

### 1.1 已确定

- 第一阶段仅计算封地的经济价值和对指定氏族的价值；第二阶段判断 AI 氏族是否申请、申请时投入哪个影响力档位。
- 城镇比城堡更有价值，港口城镇比内陆城镇更有价值；小麦和马匹村庄有额外价值；文化相同、距离已有封地近有正向奖励，距离远不惩罚。
- 不按已有封地数量或已有封地总价值降低扩张欲望，不引入封地平均主义；不考虑日净影响力收入、金钱、军事力量、近期获封冷却、领土连片额外奖励、随机申请。
- 影响力储备越富有，已有封地氏族越挑剔，申请门槛越高；这里的富有指当前影响力而非第纳尔。领袖 `Calculating` 仅作为有地氏族的门槛修正，不直接修正投入档位；其他性格不参与。
- 无封地氏族直接申请并选择可承担的最高档位，允许在 0 影响力时申请并进入候选人集合；无虚拟影响力或虚拟票数。已有封地 AI 必须通过价值门槛且能投入正数档位；禁止零投入申请，玩家不受 AI 限制。
- 自身影响力投入使用 0/20/60/100 基础档位，对应权重 0/1/2/3，单次基础投入最多 100；保持现有 perk-aware 计价，不独立创建预算、预留或二次投入机制。
- 候选人可以超过三名。现有自定义流程已经没有三人截断，保持即可。
- 采用本体 `DefaultVillageTypes.WheatFarm` 和六种 HorseRanch 类型判断村庄产业，统一系数 1.3/1.5，不按马匹商品类别或主产物判断。有地投入公式设置最低名义20档，去除旧比例公式与申请门槛互斥的问题。阶段 1/2 的确定参数以第 4、5 节为实施基线；后续游戏测试可调整。不要新增 MCM 配置、XML 参数或通用游戏模型覆盖，仅在域内集中管理常量。

### 1.2 V2.0 最终确认记录与范围边界

| 事项 | 最终规则 |
|---|---|
| 无地氏族申请 | 直接申请，不设最低影响力，最高可承担档位，允许0票0费 |
| 有地氏族申请 | 门槛通过且实际可支付一个正数投入档位；否则不申请，进入既有合作路径 |
| 生产类型 | 小麦农场×1.3，六种本体马场×1.5，其他×1.0；已核实新增反编译代码 |
| 领袖性格 | 仅 Calculating 修正有地申请门槛；无 +400 加成、无其他性格修正 |
| 有地选档 | L=min(100,max(20,I×min(0.5,V/2000)))；用户已接受调整 |
| 君主裁决 | 属于阶段4，不是本轮待确认项；保持现有代码，不制定新的授封资格规则 |

本版替代 V1.0 全部未确认的玩法默认项及旧投入公式。第三至第五阶段保持原有行为，后续另行设计。工程命名、防护与诊断字段可按真实代码适配；不应再要求用户确认上述已确定的机制。未知自定义 VillageType 按其他类型处理，不根据字符串或商品类别猜测产业；这是对当前本体类型范围的工程边界，而非新增产业规则。

## 2. 当前远端代码事实与差距（已检查）

以 `ModifiedPolitics/ModifiedPolitics/SettlementAllocation/` 为相对路径根（下文简称 SA）。

| 文件/方法 | 远端基线事实 | 本次处理 |
|---|---|---|
| `Models/SettlementAllocationModel.cs`：`WantsSettlement` | AI 当前 `clan != Clan.PlayerClan && MBRandom.RandomFloat < 0.5f` | 完整替换随机申请 |
| 同文件 `CalculateClaimBudget` | `Math.Max(0f, clan.Influence) * 0.1f`；无封地价值参数实际未用 | 删除旧预算 API，改成一次性确定申请与档位 |
| 同文件 `CalculateElection` | 枚举 eligible/voters；玩家由 `PlayerClaimState.Claim` 决定；AI 由 `WantsSettlement` 决定；申请者对自己 `MatchTier`，其他人 `DetermineSupport` | 接入新价值/申请模型，AI 每次正式准备只评估一次；保留其余逻辑 |
| 同文件 `MatchTier` | 按名义 100/60/20 匹配 desired，再用 `decision.GetInfluenceCostOfSupport(voter, SettlementResolutionModel.Weight(weight))` 校验可付，逐级降档；自身零权重 Target 仍为自己，合作零权重 Target 为 null | 保留合作路径原语义；自身直接使用评估出的 ClanVote，不再重复计算档位 |
| 同文件 `GetEligibleVoters` / `GetEligibleClans` | 王国成员、非雇佣兵、未消灭、领袖存活；候选排除 `decision.ClanToExclude`，被排除者仍能投票 | 原样保留 |
| 同文件 `DetermineSupport` | `ClanCooperationModel.CalculateCooperationScore(... SettlementAllocation)`，选最高正分，StringId 打破平手；70/40 阈值确定 100/60/20 | 阶段 3，原样保留 |
| `Domain/ClanVote.cs` | `Voter/Target/Influence/VoteWeight/CooperationScore/ClaimBudget`；Influence 是承诺的实际费用，未扣款 | 保留票据语义；移除旧 ClaimBudget，更新全部引用 |
| `Domain/SettlementElectionResult.cs` | 不可变列表；ClaimantClans 无三人限制；NonClaimantClans=eligible.Except(claimants)；TotalVotes 汇总权重；HighestVoteClans 仅最高正票；WithPlayerVote 复制快照 | 可加入只读 AI 评估诊断；不改变统计和集合含义 |
| `Coordinators/SettlementAllocationCoordinator.cs` | `PrepareElection` 只在实际 UI 入口/自动结算准备时计算，`_elections` 缓存；`CheckSnapshot` 只比合法集合；`SubmitPlayerVote` 复制快照；`TryResolveElection` 使用既有结算流程 | 保持生命周期、缓存、玩家规则和资源写边界 |
| `Models/SettlementResolutionModel.cs` | `Calculate` 在 EligibleClans 上创建 outcomes；仍用原版式 `ScoreCandidateMerit`、`ScoreRulerSupport`，含旧平均主义和原版估值；非申请者仍可被君主选中；仅正权重票计费和关系 | 本次不要替换裁决评分，不要将阶段1价值直接塞给 `InitialMerit` |
| `Presentation/SettlementElectionVM.cs` | 普通投票枚举 `ClaimantClans`，君主裁决枚举 `EligibleClans`；玩家申请后只可投自己或弃权；结果页面可补充受封者 | 保持玩家自主决策，验证 4+ 候选人 |
| `UI/SettlementElection.xml` | `ScrollablePanel`、水平滚动条、`DecisionOptionsList` 动态列表 | 已支持可变长度布局，原则上无需改 XML，实机验证 |
| `Diagnostics/SettlementAllocationDiagnostics.cs` | `ElectionPrepared` 仅玩家王国；记录票及 ClaimBudget/CooperationScore；`MP_ElectionBudget` 中文为申请预算 | 更新日志语义，清理不再使用的旧预算标签 |
| `ModifiedPolitics.csproj` | SDK 风格 netstandard2.0，LangVersion latest，本地 TaleWorlds DLL 路径，引用 ModifiedArmy | 新增 .cs 默认纳入编译，禁止改变依赖方向或新加包 |

可复查基线链接：

- https://github.com/GuihuaZhou/bannerlord/blob/af39c9c7d6b359a8baae6f2eade1f5a2f196e493/ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Models/SettlementAllocationModel.cs
- https://github.com/GuihuaZhou/bannerlord/blob/af39c9c7d6b359a8baae6f2eade1f5a2f196e493/ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Models/SettlementResolutionModel.cs
- https://github.com/GuihuaZhou/bannerlord/blob/af39c9c7d6b359a8baae6f2eade1f5a2f196e493/ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Coordinators/SettlementAllocationCoordinator.cs

## 3. 总体结构与 API 合同

推荐新增两个小型域内模型，现有 `SettlementAllocationModel` 继续做申请和投票的编排，`SettlementResolutionModel` 继续负责阶段 4/5。不要继承 TaleWorlds 的全局 SettlementValueModel，不注册 CampaignGameStarter.AddModel，不改其他模块的估值调用。

```text
SettlementAllocation/
  Models/
    SettlementClaimValueModel.cs       # 新：阶段1，纯读
    SettlementClaimApplicationModel.cs # 新：阶段2，纯读
    SettlementAllocationModel.cs       # 修改：CalculateElection 接入
    SettlementResolutionModel.cs       # 不修改
  Domain/
    SettlementClaimValue.cs            # 新：经济值、文化及距离因子、最终值
    SettlementClaimEvaluation.cs       # 新：单次AI申请评估结果（不可变，非存档）
    ClanVote.cs                        # 修改：清理旧 ClaimBudget
    SettlementElectionResult.cs        # 修改：如需诊断，携带只读评估列表
  Diagnostics/SettlementAllocationDiagnostics.cs
  Presentation/、Coordinators/、Services/、Behaviors/、Persistence/、Patches/：原则上不动
```

名称只是建议，若本地已有对应类则复用，禁止为命名创建无意义转发层。对重要 API 写 XML 注释，新增文件写简短文件级职责和状态所有权说明。所有业务 API `internal` 即可（除非实际已有跨程序集调用，经检查确有必要）。

### 3.1 阶段1

```csharp
internal sealed class SettlementClaimValueModel
{
    internal float CalculateVillageEconomicValue(Village village);
    internal float CalculateSettlementEconomicValue(Settlement settlement);
    internal SettlementClaimValue CalculateSettlementValueForClan(
        Settlement settlement, Clan clan, float economicValue);
}
```

`CalculateSettlementValueForClan` 接收已计算的经济值，在一次 election 中共用；可提供便利重载（若有真实调用需要），但主链路禁止重复求附属村庄经济值。结果包括 EconomicValue、CultureMultiplier、DistanceMultiplier、可空 EstimatedTravelDays、OwnedOtherFortificationCount（或 HasOtherFief）、ClanValue。`ClanValue` 是无量纲分数，不是金钱、税收或影响力。

### 3.2 阶段2

```csharp
internal sealed class SettlementClaimApplicationModel
{
    internal SettlementClaimEvaluation Evaluate(
        SettlementClaimantDecision decision, Clan clan,
        SettlementClaimValue value);
}
```

一次 Evaluate 产生完整的申请决定和直接选定的票档。可以在内部抽取 `CalculateApplicationThreshold`、`ShouldApplyForSettlement`、`CalculateApplicationInfluence` 等纯函数以便测试，但不允许外部先算一次申请、再重复算一次影响力或价值；不需要预算对象。`SettlementClaimEvaluation` 至少包括 Clan、Value、CurrentInfluence（非负快照）、IsLandless、Calculating、Threshold（无封地可空）、ShouldApply、VoteWeight（0/1/2/3）、ActualInfluenceCost、Reason（稳定枚举/原因码）。建议增加即时选档上限/名义档位作为诊断值，而不是新业务预算或资源。可提供 `ToSelfVote()`，仅对 ShouldApply=true 时创建 `ClanVote(clan, clan, ActualInfluenceCost, VoteWeight)`；无写入。

`ClanVote.Influence` 保留真实成本；`VoteWeight` 保留票数；不要用 20/60/100 直接作为票数或把 1/2/3 当影响力成本。阶段 2 选档只是对后续投票的承诺，真正扣款仍在现有结算 Service。

## 4. 阶段1：封地价值模型（公式与实现）

### 4.1 村庄价值

```text
V_village = (10 + 0.025 * H) * M_production * M_state
H = Village.Hearth
M_production = 小麦 1.3 / 马匹 1.5 / 其他 1.0
M_state = Looted 0.8 / BeingRaided 0.85 / 其他 0.8 + (0.667 + 0.333 * HP) * 0.2
HP = village.Settlement.SettlementHitPoints
```

- 本体参考 `code/Settlement.cs:1006-1038`（`GetValue`），村庄状态公式逐项沿用，但基础值和生产系数是自定义，不调用原版 `GetValue` 直接缩放。`code/Village.cs:251` 确认 `Hearth` 为 float；`Village.cs:117` 确认 `VillageState`；`Village.cs:477` 确认 `VillageType`。
- **直接使用本体 VillageType 对象**，不要使用 `PrimaryProduction` 或物品类别推断村庄类型。新增反编译 `code/DefaultVillageTypes.cs` 第29–94行提供公开静态类型属性，第358–364行注册小麦及六种马场，第392–419行初始化，第491–557行添加马匹等产出。`code/VillageType.cs` 的 `PrimaryProduction` 取生产量×物品基础价值最大者，并非固定产业标签；`code/DefaultItemCategories.cs` 的 Horse/WarHorse/NobleHorse/PackAnimal 是物品分类，不是村庄分类。
- 使用 `TaleWorlds.CampaignSystem.Settlements.DefaultVillageTypes`，只在正常 Campaign 内比较实际对象。六种马场均加成1.5，沙漠马场的骆驼、各马场的驮畜不单独增减价值；小麦农场1.3；其他或无法识别的 VillageType 为1.0。不要按文化、StringId 后缀、显示名、`IsProducing`、主产物、库存或副产品分类。同一村庄只应用一个生产系数。

| 本体公开属性 | 注册 StringId（仅供核对） | 系数 |
|---|---|---:|
| WheatFarm | wheat_farm | 1.3 |
| EuropeHorseRanch | europe_horse_ranch | 1.5 |
| BattanianHorseRanch | battanian_horse_ranch | 1.5 |
| SturgianHorseRanch | sturgian_horse_ranch | 1.5 |
| VlandianHorseRanch | vlandian_horse_ranch | 1.5 |
| SteppeHorseRanch | steppe_horse_ranch | 1.5 |
| DesertHorseRanch | desert_horse_ranch | 1.5 |
| 其他 | — | 1.0 |

```csharp
private static float GetVillageProductionMultiplier(Village village)
{
    var type = village.VillageType;
    if (type == null) return 1f;
    if (type == DefaultVillageTypes.WheatFarm) return 1.3f;
    if (type == DefaultVillageTypes.EuropeHorseRanch ||
        type == DefaultVillageTypes.BattanianHorseRanch ||
        type == DefaultVillageTypes.SturgianHorseRanch ||
        type == DefaultVillageTypes.VlandianHorseRanch ||
        type == DefaultVillageTypes.SteppeHorseRanch ||
        type == DefaultVillageTypes.DesertHorseRanch)
        return 1.5f;
    return 1f;
}
```

源码链接：
- https://github.com/GuihuaZhou/bannerlord/blob/af39c9c7d6b359a8baae6f2eade1f5a2f196e493/code/DefaultVillageTypes.cs
- https://github.com/GuihuaZhou/bannerlord/blob/af39c9c7d6b359a8baae6f2eade1f5a2f196e493/code/VillageType.cs
- https://github.com/GuihuaZhou/bannerlord/blob/af39c9c7d6b359a8baae6f2eade1f5a2f196e493/code/DefaultItemCategories.cs

- 状态分支必须先 Looted/BeingRaided，再普通分支；`ForcedForVolunteers`、`ForcedForSupplies` 等按本体其他状态公式。不新增劫掠、驻军、粮食实时产出、村庄建筑、民兵、税收影响。
- 正常数据无截断/整数化。建议仅对非法负 Hearth 做非负防护，HP 在确认是 [0,1] 后对越界防护；NaN/Infinity 不可进入最终分数（第 7 节）。不要为正常游戏数值加新上限。

### 4.2 城镇/城堡经济价值

```text
V_econ = (B + 0.1 * Prosperity + Sum(V_village)) * M_type
城镇 B=100，内陆 M_type=1.0，港口 M_type=1.3
城堡 B=25，M_type=0.5（即使 HasPort 也仍为 0.5）
```

- 读取 `Settlement.IsTown`、`IsCastle`、`Town.Prosperity`、`Settlement.HasPort`（`code/Settlement.cs:588`）、`Settlement.BoundVillages`（同文件 668 行）。类型乘数在所有附属村庄相加之后统一应用，禁止只乘基础部分。
- 对 `BoundVillages` 遍历一次，每个附属村庄仅计一次；不使用 `TradeBound`/贸易依附，不计领地周边所有村庄。无附属村庄按和为 0。若本体保证无重复无需额外去重；若有兼容数据重复，则按真实 Village 对象去重，不能按名字。
- 城镇/城堡之外不参与封地决议。独立村庄价值通过专用 API；不得把其他 Settlement 当城镇进行估值。正常目标必须为 fortification 且 Town 存在。
- 不按氏族/领主改变经济值，不考虑当前所属王国、首个港口加成、市场流动性、税收/工资/实际财政、边境压力、兵力、城墙等级。

### 4.3 文化偏好

```text
M_culture = settlement.Culture == clan.Culture ? 1.2 : 1.0
```

比较目标城镇/城堡与氏族文化，不比较王国、君主或氏族领袖个人文化；若任一为空，则中性 1.0，避免 null==null 获奖励。不额外按附属村庄文化重复加成。

### 4.4 已有封地与距离偏好

按同一个合法持有定义计算首块封地和距离：目标氏族当前拥有的其他城镇/城堡，排除 `decision.Settlement`。优先使用本地已验证的 `clan.Settlements` 集合并过滤 `s.OwnerClan == clan && s.IsFortification && s != target`；若集合不完整，则使用 `Settlement.All` 同样过滤。本体 `ScoreCandidateMerit` 使用后者。不得将村庄、临时占领待分配的目标、其他氏族或王国封地计入。目标本身可能暂时归某氏族，在决议期间不应据此否认该氏族的首块封地需求。

```text
无其他城镇/城堡：M_distance=1，T=null
有其他封地：取有效距离中最近的1个或2个
1个有效距离：D=d1
>=2个有效距离：D=(d1+d2)/2
T=D/(Campaign.Current.EstimatedAverageLordPartySpeed * CampaignTime.HoursInDay)
M_distance=1+0.3*Clamp(1-T,0,1)
```

- 距离用 `Campaign.Current.Models.MapDistanceModel.GetDistance(owned, target, false, false, MobileParty.NavigationType.All)`。基线 `SettlementResolutionModel.ScoreCandidateMerit` 与 `code/SettlementClaimantDecision.cs` 同样使用此 API 及平均领主部队速度。禁止改用直线坐标或 UI 显示距离。
- 一次遍历维护最小和次小距离即可，不必对全部距离排序。排除负值、非有限值及原版用于不可达的 `>= Campaign.MapDiagonal` 哨兵（按本地 DLL 确认）。没有有效距离/速度无效则中性距离加成，而**不是**把有地氏族当无地。零距离合法，给予 +30%。两块封地只一块可达时使用有效的一块，诊断注明降级。
- `T` 浮点，0.25 天 +22.5%，0.5 天 +15%，0.75 天 +7.5%，>=1 天 0。无距离惩罚，无原版无地默认 1 地图单位的奖励；不使用原版 0.25~2.5 天幂函数。距离不再额外给“邻接数”加成。

### 4.5 输出

```text
V_clan = V_econ * M_culture * M_distance
```

两个因子相乘而非相加；最高共同乘数为 1.56。整个计算保持浮点，只有日志格式化小数；不能先四舍五入价值再决定门槛。经济值可在单次选举准备期间复用，不能跨日/存档缓存，文化和距离每氏族计算一次。

### 4.6 常量建议

域内 `private const float` 或一个同域 internal static 常量类即可。命名明确，例如 TownBaseValue、CastleBaseValue、ProsperityValueFactor、WheatProductionMultiplier、HorseProductionMultiplier、SameCultureMultiplier、MaxDistanceBonus、DistanceBonusRangeDays。不要在日志、UI 和测试复制生产代码公式；测试中的期望数值独立计算。状态公式三个常量可写明 Native compatibility 注释。

## 5. 阶段2：AI 申请意愿与直接投入档位

### 5.1 输入与门槛

`V=V_clan`，`I=max(0, clan.Influence)`，`C=clamp(clan.Leader.GetTraitLevel(DefaultTraits.Calculating),-2,2)`（正常本体范围）。当前存量，不读取日净收入。无地判定使用 4.4 的其他合法 fortification 数量，而非距离有效数量或价值大小。

```text
T_base = 100 + 500 * I/(I+500)
T = T_base + 50*C
```

为避免 float 极大值乘法溢出，可写 `100f + 500f * (I / (I + 500f))` 或 double 中间计算。正常 C 范围下 T 不小于0；不人为抬高最低门槛。基础门槛随 I 递增，I=500 时 350，I=1000 时约433.333，趋近600。性格中立不修正，-2 降100，+2 加100。高影响力氏族更挑剔；这与较早方案中门槛随影响力下降的旧公式相反，禁止使用旧式 `100+500/(1+I/100)`。

### 5.2 无封地分支

对已经通过候选资格筛选的 AI：`ShouldApply = true`，不检查 T、不检查最少影响力、不计算旧 +400 或 ×2。选择能够承担的最高真实成本档位，顺序 3、2、1、0。若影响力0且没有可支付正档，`Target=自己`、`VoteWeight=0`、`Influence=0`。仍进入 ClaimantClans；不进入合作选择，不追加支持点数。不能通过有地最小投入判断把它过滤掉。

### 5.3 有封地分支（V2.0 已确认）

```text
若 V < T：不申请
若 V >= T：直接选择名义投入档位
R = min(0.5, V/2000)
L = min(100, max(20, I*R))
名义档位 = 不超过 L 的最高一档（100/60/20）
实际档位 = 从名义档位向下，取真实 perk-aware cost <= I 且 cost > 0 的最高正档
若不存在可支付正档：不申请（不是零投入申请）
```

`L` 是即时选档阈值，不是独立预算、余额预留或第二次投入决策。最低20是**名义投入意愿**，不是赠送影响力，也不是强行扣除20点；实际支付能力仍由本体价格检查决定。旧 `min(100,I*R,0.5*V)` 整体替换，不保留 `0.5*V` 额外上限。V==T、L==20/60/100、I==真实费用均允许等号通过。已有封地数量不进入公式。

为什么调整：旧比例要求 V=120 的中立有地氏族至少拥有333.333影响力才有20档，但申请门槛仅在 I<=20.833 时通过，导致永远无法申请。新版 I=20 时 T=119.2308、L=20，在无折扣时可正常申请。V=220、I=50 时同样可申请20。对于 I<真实轻度支持成本的有地氏族，即使通过价值门槛仍不申请。无地氏族始终走独立分支。

有地名义档位由 L 与基础20/60/100比较，再按实际费用降档；例如 I=16、V=450、C=0，L=20，若轻度真实费用16，则可申请1档；若真实费用20，则不申请。不得把20名义下限错误实现为 `I>=20` 的硬性门槛。无地不受名义限制，直接检查所有档位的真实费用。

通过 `decision.GetInfluenceCostOfSupport(clan, SettlementResolutionModel.Weight(weight))` 获取实际报价。只选择正权重且合法可支付的正费用档位供有地申请；异常非正费用不应成为有地零费申请的绕过路径，使用明确诊断并降档或拒绝。无地无正档时仍允许0档。正常原版技能折扣不应被改写，不修改本体价格或结算规则。阶段2不调用 `ChangeClanInfluenceAction`。

### 5.4 推荐伪代码（非可直接复制的完整实现）

```csharp
var I = NonNegativeFinite(clan.Influence);
var V = value.ClanValue;
var C = ClampTrait(clan.Leader.GetTraitLevel(DefaultTraits.Calculating));
if (value.OwnedOtherFortificationCount == 0)
{
    var tier = HighestPayableTier(decision, clan, I, desiredWeight: 3);
    return Accepted(value, I, C, threshold: null, tier, "Landless");
}
float threshold = 100f + 500f * (I / (I + 500f)) + 50f * C;
if (V < threshold)
    return Rejected(value, I, C, threshold, "ValueBelowThreshold");
float limit = Math.Min(100f, Math.Max(20f, I * Math.Min(0.5f, V / 2000f)));
int desiredWeight = limit >= 100f ? 3 : limit >= 60f ? 2 : 1;
var actualTier = HighestPayableTier(decision, clan, I, desiredWeight, requirePositiveCost: true);
if (actualTier.Weight == 0)
    return Rejected(value, I, C, threshold, "NoPayablePositiveTier");
return Accepted(value, I, C, threshold, actualTier, "ValueMeetsThreshold");
```

`HighestPayableTier` 返回 (weight,cost)；有地分支传入 requirePositiveCost=true，找不到合法正费用档时返回 (0,0) 并拒绝申请；无地分支可返回 (0,0) 并仍申请。不修改 Influence，不记录额外票；循环最多三次。现有 `MatchTier` 是合作路径也使用的共享实现，允许提取完全等价的私有 helper（先证明调用语义一致），也可保留原合作 helper、新模型独立使用极短降档逻辑；不得让合作改用新门槛。`WantsSettlement`、`CalculateClaimBudget` 原 AI 路径必须删除，禁止留着随机 fallback 或固定10%回退。

## 6. 接入现有封地分配流程

### 6.1 唯一接入点：`SettlementAllocationModel.CalculateElection`

在保持现有签名与调用时机不变的前提下改写其内部逻辑。

```csharp
var eligible = GetEligibleClans(decision).Distinct().ToArray();
var voters = GetEligibleVoters(decision).Distinct().ToArray();
var player = Clan.PlayerClan;
var economicValue = _claimValueModel.CalculateSettlementEconomicValue(decision.Settlement);
var evaluations = new Dictionary<Clan, SettlementClaimEvaluation>();
foreach (var clan in eligible)
{
    if (clan == player) continue;
    var value = _claimValueModel.CalculateSettlementValueForClan(decision.Settlement, clan, economicValue);
    evaluations.Add(clan, _claimApplicationModel.Evaluate(decision, clan, value));
}
var claimants = eligible.Where(clan => clan == player
    ? playerClaim == PlayerClaimState.Claim
    : evaluations[clan].ShouldApply).ToArray();
var claimantSet = new HashSet<Clan>(claimants);
var votes = voters.Where(clan => clan != player).Select(clan => claimantSet.Contains(clan)
    ? evaluations[clan].ToSelfVote()
    : DetermineSupport(decision, clan, claimants)).ToArray();
return new SettlementElectionResult(decision, eligible, voters, claimants, votes,
    interactive && player != decision.Kingdom.RulingClan && claimants.Length != 0 && voters.Contains(player)
    /* 如新增诊断，传入 evaluations 的只读副本 */);
```

以上是接入示意，按实际新类型签名调整。`eligible` 的原顺序、`voters` 原顺序保留，避免在阶段 4/5 中改变关系事件顺序。每个氏族最多一条普通票；候选人不能又对自己投票又支持他人。玩家及 excluded clan 特殊处理沿用原逻辑。

- `GetEligibleClans` 是客观合法资格；`ClaimantClans` 是明确申请的氏族；`EligibleVoters` 还可能含被排除的原领主。三集合保持独立，不将 eligible 直接替换为 claimants。
- 先评估所有申请人，再将完整的申请人列表传给 `DetermineSupport`。不能根据合作方数量、支持率或君主倾向重新计算申请，也不允许合作阶段改变候选人集合。
- 若所有 AI 都不申请且玩家也未申请，允许 `ClaimantClans.Count==0`，保持现有君主裁决兜底。不可临时强塞随机候选人、将所有人改为申请者或人为造票。若无合法受封者，沿用现有拒绝路径。
- `RequiresPlayerVote` 保留原判断。玩家仍通过现有通知明确申请或不申请；无地玩家不自动申请，富有玩家不受 AI 门槛，玩家可在投票界面弃权。玩家君主仍然必须亲自裁决，AI 君主保留自动结算。
- 0 权重无地申请者必须在 `ClaimantClans` 中；`ClanVote` 的 `Target=clan`，权重0、费用0。可接受其他氏族投票；自己不产生支持点数，不扣款，不产生投票关系变化。现有 `HighestVoteClans` 仅在最高正票时非空，所有0票时不把所有候选人标为议会推荐。
- 不引入 Take(3)、TopN、排序截断，也不修改 native `KingdomElection.NarrowDownCandidates`。本轮并非重新接管本体。

### 6.2 快照、玩家交互、持久化

`SettlementAllocationCoordinator.PrepareElection` 已在实际入口统一创建结果，且有 `_preparing` 和 `_elections` 防重。保持该生命周期：不在通知生成、显示 Tooltip、VM 刷新、日 tick 候选探测、玩家预算预览时计算申请或价值。取消 `CalculateElection` 相关随机抽签的旧注释，勿误删仍合法的 `GetElectionTime()` 1~3天随机延迟。

- `SettlementElectionResult` 是运行时只读快照。若加入诊断 `AiClaimEvaluations`，复制成只读列表；`WithPlayerVote` 必须保留原 AI 评估与投票，不重新调用两个模型。可将相关诊断仅保存在此快照，不创建进程全局缓存或 SaveDefiner 字段。
- `CheckSnapshot` 现有逻辑只比资格集合，保持不变；影响力、繁荣度、村庄等在准备后变化时，不为本轮引入重算/重投。沿用原结算 preflight 与费用核验；不得以“预留资金”方式扣除资源。若本地发现原结算对快照后影响力变化存在缺陷，在报告中标为既有问题，不擅自改第五阶段或引入退款补偿。
- 现有存档中玩家选择、通知、未解决 native decision、触发时间等保持原样。新增纯运行时类型不加 SaveableClass 或字段，不改变原有 SyncData/SaveableTypeDefiner。旧存档加载后尚未准备的决议使用新模型；原有快照恢复行为照旧。
- UI：`SettlementElectionVM.Open` 的普通投票列表基于 ClaimantClans；君主裁决列表基于 EligibleClans。`SettlementElection.xml` 已有水平滚动列表，不先改界面。重点验证 4、8、15 个候选人时滚动、选择、确认、投票卡及关系预览；若发现真实截断，最小范围修复并注明，不全面重写 GUI。

### 6.3 阶段3/4/5 边界

保持 `DetermineSupport` 的合作分数、70/40 阈值、目标 tie-break、合作真实价格检查；保持 `SettlementResolutionModel.Calculate`、`ScoreCandidateMerit`、`ScoreRulerSupport`、`OverrideCost`、`CalculateRelations`、`GetOrdinaryCost` 和现有 `SettlementResolutionService`。新价值模型暂不接入原版式君主 merit：虽然该 merit 存在本体平均主义，与长期目标不同，但这是阶段4的明确遗留，不能在本轮顺便修正。

当前 `SettlementResolutionModel.CalculateRelations` 在候选数大于2时采用现有倍率；候选更多可能增加关系结算次数，这是当前机制的自然结果，留给阶段5评估。`ClanVote.Influence` 是选档的实际报价，结算仍按当前本体 API、胜败与 perk 规则计算实际扣款（失败半价、GoodNatured 等），不要把阶段2选档理解成已经扣除的影响力。

## 7. 非法数据、异常与性能边界

- 所有常规输入（真实 Settlement、有效 Clan、存活 Leader、正常 Campaign）由现有资格和协调器保证。不得捕获所有异常后伪造价值/申请或将影响力清零。非法输入的首选处理是抛出明确的 ArgumentException/InvalidOperationException，让现有 `PrepareElection` catch/去重诊断处理；无效路径距离、缺少村庄类型、文化缺失可用明确的中性降级，并记录可诊断的原因。
- .NET Standard 2.0 不使用较新框架才支持的 `float.IsFinite`、`Math.Clamp` 等，除非本项目已有兼容实现。可用 `!float.IsNaN(x) && !float.IsInfinity(x)`，`Math.Min/Max` 或项目已有 TaleWorlds.MathF API；避免 `System.MathF` 与 TaleWorlds.Library.MathF 歧义。按真实 DLL 核对命名空间、枚举和属性。
- 负影响力按0参与模型；非有限影响力、繁荣、Hearth 或结果不得默默通过申请判断，明确报错走既有准备失败路径。正常非负小数不丢精度。不要根据日志中四舍五入的数值做决策。
- 阶段1经济值每次 election 仅一次；阶段1氏族偏好和阶段2 Evaluate 各对 eligible AI 一次；距离仅访问该氏族其他 fortification，不每个氏族都遍历所有地图结算（如果 `Clan.Settlements` 不可用，可在该次调用中预分组 Settlement.All，不建立全局缓存）。时间复杂度 O(目标附属村庄数 + 各氏族已有封地总数 + 候选合法人数)，既有阶段3复杂度不动。
- 本轮不增加 Harmony target、不改 campaign 事件订阅、不添加独立每日行为或 Job，不通过全局 patch 修改本体外交/交易的估值。

## 8. 诊断与中文汉化

### 8.1 删除旧预算概念

在本地用 `rg -n 'ClaimBudget|claimBudget|CalculateClaimBudget|MP_ElectionBudget|WantsSettlement' ModifiedPolitics` 确认全部引用。远端搜索已定位到 SA 的 `ClanVote.cs`、`SettlementAllocationModel.cs`、`SettlementAllocationDiagnostics.cs` 及 `ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml`。`ClanVote` 非存档对象，删除旧 `ClaimBudget` 属性和构造参数前再次查找所有 `new ClanVote`（包括 `SettlementElectionVM`、Coordinator、合作分支），保留已有调用签名的必要默认参数。不要误删合作分 `CooperationScore`。

如果采用单次申请诊断列表，可把 `ElectionPrepared` 中 AI 评估与投票打印分开：申请者和不申请者都能看到原因；票据行自身标识为 SelfClaim，合作标识为 Cooperation，弃权标识为 Abstention。不要再将即时 L 命名为预算。旧 `MP_ElectionBudget` 在确认没有任何消费方后清理相应 CN/base localization，不保留无用条目，不复用旧 ID 表示新含义。

### 8.2 诊断格式（按现有 TextObject/ModLogger 实现）

在现有 `SettlementAllocationDiagnostics.ElectionPrepared` 的 `IsPlayerKingdom` guard 内输出：

- 每场决议现有 Info 摘要保留（王国/定居点名、eligible/claimants/voters/状态）；可增加一次客观经济价值摘要，不新增周报、不每帧/每日打印。
- 每个 eligible AI 的申请评估用 FileDebug 一次，建议新 ID `MP_ClaimEvaluated`，示例英文模板：`[Settlement Allocation] {KINGDOM} / {SETTLEMENT}: {CLAN}, economic={ECONOMIC}, culture={CULTURE}, distance={DISTANCE}, value={VALUE}, landless={LANDLESS}, influence={INFLUENCE}, calculating={CALCULATING}, threshold={THRESHOLD}, decision={DECISION}, tier={TIER}, cost={COST}, reason={REASON}`。中文模板的所有占位符完全一致。无地门槛显示“—”或本地化 NotApplicable；不能输出伪造0门槛。可按可读性拆成两条模板或精简字段，但单次每氏族一个申请决策记录为宜。
- 票据沿用 `MP_ElectionVote`，替换原 budget basis 分支为申请/合作/弃权本地化标签，保持 {VOTER}、{TARGET}、{BASIS}、{INFLUENCE}、{VOTES} 占位符。无地0权重申请不是放弃申请，诊断务必区分。
- 技术原因码建议：`Landless`、`ValueBelowThreshold`、`NoPayablePositiveTier`、`ValueMeetsThreshold`。采用稳定英文码（可另加本地化展示），不要拼接硬编码中文。日志中显示本地化名字，StringId 仅可作辅助字段。
- 失败通过既有 `ElectionFailed` 等诊断入口，并限制在玩家王国，不能因阶段1模型遍历每个村庄就新增一条日志；不向屏幕显示高频评分。沿用现有全局配置错误的特殊规则（本次不新增配置）。

## 9. 典型场景及精确验收数值

本节数据是独立算出的期望，不是游戏已运行结果。测试用近似比较（例如绝对误差 1e-3），表中显示值允许格式化；门槛判定用未舍入结果。除标记 perk 场景外，假设无技能折扣。符号“拒绝(0)”表示不申请，而“申请(0)”只在无地或玩家主动申请等允许路径出现。

### 9.1 阶段1纯数值

| 场景 | 输入 | 期望 |
|---|---|---:|
| 普通村庄 | H=400, HP=1, Normal | 20 |
| 小麦村庄 | H=400, HP=1, Normal | 26 |
| 马匹村庄 | H=400, HP=1, Normal | 30 |
| 小麦被劫掠 | H=400, Looted | 20.8 |
| 马匹正在被劫掠 | H=400, BeingRaided | 25.5 |
| 普通村庄耐久0 | H=400, Normal, HP=0 | 18.668 |
| 普通村庄耐久0.5 | H=400, Normal, HP=0.5 | 19.334 |
| 内陆城镇 | Prosperity=3000，无附属村庄 | 400 |
| 内陆城镇 | Prosperity=3000，附属小麦26+马匹30+普通20 | 476 |
| 港口城镇 | 同上，HasPort=true | 618.8 |
| 城堡 | Prosperity=1500，同样三个附属村庄 | 125.5 |
| 同文化 | 客观476，无距离加成 | 571.2 |
| 异文化距离0.25天 | 客观476 | 583.1 |
| 同文化距离0.25天 | 客观476 | 699.72 |
| 同文化距离0天 | 客观476 | 742.56 |
| 同文化距离>=1天 | 客观476 | 571.2 |
| 异文化无地 | 客观476 | 476 |

距离测试：平均领主速度=5，HoursInDay=24（测试 fixture；正式运行读本体），距离30/90地图单位分别为0.25/0.75天；两者平均60=>0.5天，距离因子1.15；若加第三块距离300，仍取30和90；若只30有效，因子1.225；若全部不可达，因子1。目标暂时归氏族且无其他城镇/城堡时，OwnedOtherFortificationCount=0，距离1。若另有不可达封地，仍不是无地。六种 HorseRanch 分别验证 H=400、HP=1 时均为30；WheatFarm 为26，其他类型即使有副产粮或马匹也为20。马场同时产出多个马匹类别或骆驼只应用一次1.5倍。

### 9.2 阶段2无地氏族（V=60、C 任意）

| I | 申请 | 名义投入/真实成本 | 权重 |
|---:|:---:|---:|---:|
| 0 | 是 | 0 | 0 |
| 15 | 是 | 0 | 0 |
| 20 | 是 | 20 | 1 |
| 35 | 是 | 20 | 1 |
| 59.99 | 是 | 20 | 1 |
| 60 | 是 | 60 | 2 |
| 80 | 是 | 60 | 2 |
| 100 | 是 | 100 | 3 |
| 3000 | 是 | 100 | 3 |

所有情况下必须出现在 ClaimantClans，不能因文化不同、距离远、C=+2 或影响力不足取消。测试模拟 perk 成本为16/48/80时，I=16/48/80 应分别选1/2/3档（此价格仅测试 stub，不是断言本体折扣固定如此）。

### 9.3 已有封地：富有越挑剔（C=0）

采用已确认的新公式和正投入申请规则。数值同时验证申请门槛、最低名义20档及真实支付能力，无技能折扣。

| I | T | 城堡 V120 | 富裕城堡 V220 | 城镇 V450 | 繁荣城镇 V750 | 港口 V1000 |
|---:|---:|---:|---:|---:|---:|---:|
| 0 | 100 | 拒绝(0) | 拒绝(0) | 拒绝(0) | 拒绝(0) | 拒绝(0) |
| 15 | 114.563 | 拒绝(0) | 拒绝(0) | 拒绝(0) | 拒绝(0) | 拒绝(0) |
| 20 | 119.231 | 申请(20) | 申请(20) | 申请(20) | 申请(20) | 申请(20) |
| 50 | 145.455 | 拒绝(0) | 申请(20) | 申请(20) | 申请(20) | 申请(20) |
| 100 | 183.333 | 拒绝(0) | 申请(20) | 申请(20) | 申请(20) | 申请(20) |
| 200 | 242.857 | 拒绝(0) | 拒绝(0) | 申请(20) | 申请(60) | 申请(100) |
| 300 | 287.5 | 拒绝(0) | 拒绝(0) | 申请(60) | 申请(100) | 申请(100) |
| 500 | 350 | 拒绝(0) | 拒绝(0) | 申请(100) | 申请(100) | 申请(100) |
| 1000 | 433.333 | 拒绝(0) | 拒绝(0) | 申请(100) | 申请(100) | 申请(100) |
| 2000 | 500 | 拒绝(0) | 拒绝(0) | 拒绝(0) | 申请(100) | 申请(100) |
| 5000 | 554.545 | 拒绝(0) | 拒绝(0) | 拒绝(0) | 申请(100) | 申请(100) |

关键回归：V120、I20、C0 必须申请20；I15、同一V及性格虽通过门槛但无法支付20，必须拒绝；I50 则因价值不足拒绝。V220、I50、C0 申请20；I200 则因门槛过高拒绝。原公式造成 V120/V220 中立有地氏族全影响力区间均不申请的冲突已修复。不得保留旧比例公式、旧表格期望或默认A分支。

### 9.4 性格、边界与封地数量

| I | V | C | T | 期望 |
|---:|---:|---:|---:|---|
| 500 | 300 | -2 | 250 | 申请60（L=75） |
| 500 | 300 | -1 | 300 | 申请60，等号通过 |
| 500 | 300 | 0 | 350 | 不申请 |
| 500 | 300 | +2 | 450 | 不申请 |
| 500 | 450 | +2 | 450 | 申请100，等号通过 |
| 200 | 200 | -2 | 142.857 | 申请20，L=20 |
| 300 | 400 | 0 | 287.5 | 申请60，L=60 |
| 400 | 500 | 0 | 322.222 | 申请100，L=100 |
| 200 | 199.99 | -2 | 142.857 | 申请20，最低名义档保底 |
| 19.99 | 450 | 0 | 119.222 | 不申请，真实费用20不可支付 |
| 20 | 120 | 0 | 119.231 | 申请20，真实费用等号通过 |
| 16 | 450 | 0 | 115.504 | 若真实轻度费用16则申请，若费用20则不申请 |
| 0 | 1000 | -2 | 0 | 不申请，有地不能零投入 |

补充价格异常 fixture：有地氏族不因正权重但报价0或负数而获得零投入申请资格；正常正费用技能折扣允许。无地在没有可支付正档时仍申请0。

在 V=450、I=500、C=0 的 fixture 内，1/2/5/10 块其他封地结果均为申请100；控制 V 相同避免把距离加成误判为数量惩罚。V=450、I=2000、C=0 不申请；若提高 V 至600 则申请100。若目标仅临时归属该氏族，且没有其他合法封地，则应按无地分支。

### 9.5 综合快照场景

场景 A：混合 8 个合法氏族，其中 2 无地（I=0/80）、3 个有地通过门槛及正档、2 个有地不申请、1 玩家选择申请。期望 6 个候选（含玩家和零票无地）；AI 票每人最多一条，非申请者走原合作，不人为截断候选。普通玩家打开时可弃权或投合法目标；若玩家主动申请，保持只能支持自己/弃权的现有约束。玩家投票后 WithPlayerVote 不改 AI 评估或票。

场景 B：零影响力无地 A 自票0，其他非申请者 B 以既有合作逻辑为 A 投60档、2点；C 申请100、3点。A 仍是正式候选并显示2点；若再有 D 投20档给 A，A/C 同为3点，保留现有君主裁决平票处理。阶段2不能自行定胜负。

场景 C：无任何申请者；EligibleClans 非空；全部普通票弃权、TotalVotes=0、HighestVoteClans 空。现有君主 fallback 从 EligibleClans 选择合法受封者。玩家君主应能进入裁决界面，不因无候选人自动跳过；普通玩家无需参与无目标投票。现有空 eligible 拒绝路径保持。

场景 D：ClanToExclude 即使无地也不能申请，但仍可能作为投票人给其他候选支持；雇佣兵/已消灭/死领袖不得进入合法候选或投票集合。玩家尚未选择、未到触发时间、通知已出现但未打开等路径不提前评估。

场景 E：同一决议反复查看、玩家投票预览、重新刷新 UI，已有快照 AI 评估次数不增加；读档后按照原快照生命周期重新准备，不改已保存的玩家申请选择。禁止为重复通知随机重投、提前扣款或重复分配封地。

## 10. 实施顺序与验证门禁

### Step 0 — 本地事实确认

- 查阅本地 `AGENTS.md`、相关代码、DLL 引用、`SettlementClaimantDecision.cs`/`Settlement.cs`/`Village.cs`/`KingdomDecision.cs`/`DefaultVillageProductionCalculatorModel.cs`/`DefaultVillageTypes.cs`/`VillageType.cs`/`DefaultItemCategories.cs`。
- 核对 SA 全部旧预算调用、`ClanVote` 构造调用和 localization，检查测试项目/脚本是否存在：`rg --files ModifiedPolitics | rg -i 'test|validation|agents\.md|settlementallocation'`。远端按 `SettlementAllocationTests` 搜索未找到专用测试，不代表本地没有其他测试工程。
- 对原结算 Service、Behavior/SaveDefiner、Patch 路径再做本地只读确认，记录本轮不修改的写入与存档边界。特别注意原行为禁止重复结算的 gate。本文未逐行核查所有这些未改文件，不能当作全部验证已通过。

### Step 1 — 实现阶段1，独立验收

- 新增纯读价值类型和模型，使用统一的其他封地定义、准确村庄类型及状态公式。
- 提供可测试纯函数（例如由 raw 数值和枚举计算单村庄、经济值、距离因子），避免必须创建真实 TaleWorlds Campaign 才能验证简单算术。
- 校验第9.1所有数值及正常/异常边界，编译。此阶段尚不改变候选人行为。

### Step 2 — 实现阶段2，独立验收

- 新增申请模型，统一计算门槛、是否申请和真实选档；使用与阶段1相同的其他封地定义。
- 测试纯门槛与档位转换，成本可通过最小测试 seam（如 `Func<int,int>` 提供价格）注入模拟值；不为测试引入跨域 DI 框架。
- 跑第9.2~9.4 典型场景，特别确认无地0票、富有门槛方向、等号档位、真实折扣、有地最低名义20档与实际支付检查。

### Step 3 — 接入正式流程

- 修改 `CalculateElection`，删除旧随机申请和旧预算计算。清理 `ClanVote.ClaimBudget`，将只读评估带入诊断所需快照。
- 保持其他流程及玩家交互，运行第9.5 集成用例。检查合作模型与结算模型没有意外差异。若既有合作 helper 发生机械提取，验证前后所有档位/成本/零票 Target 完全一致。
- 清理注释与日志，补齐中文汉化；检查占位符一致性、重复 ID、废弃 ID。日志只在真实准备时且玩家王国出现。

### Step 4 — 编译、静态检查与实际游戏验证

建议 PowerShell 命令（从仓库根执行；按实际环境调整，不自动部署）：

```powershell
Set-Location D:\workspace\bannerlord
git status --short
git rev-parse HEAD
rg -n 'ClaimBudget|claimBudget|CalculateClaimBudget|MP_ElectionBudget|WantsSettlement' ModifiedPolitics
rg -n 'new ClanVote|CalculateElection|CalculateSettlementValueForClan|SettlementClaimApplicationModel' ModifiedPolitics
git diff --check
git diff --stat
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj --no-restore -c Debug
```

若环境尚未 restore，则按项目既有依赖恢复流程处理，不修改 csproj 仅为迁就当前机器。若测试工程可用，按其实际路径运行；没有自动化测试时，至少制作可重复数值测试（优先复用仓库规范），保留输入、期望和实际结果。禁止只把文档里的期望表当作测试已通过。

运行时验证需用户授权部署后或用户在实机测试：普通领主/玩家君主/其他王国自动决议各一轮；4+ 候选滚动；无地0影响力进入候选且可获其他支持；不同影响力与性格日志对比；无申请者及全0票；存档读档；结算费用只扣一次；非玩家王国无 AI 申请日志。检查日志没有历史 50% random claim 或 10% claim budget 文字及重复 AI 评估。

不执行自动 commit/push，不直接部署。若用户另行请求部署，可使用仓库标准脚本（示例：`powershell.exe -NoProfile -ExecutionPolicy Bypass -File D:\workspace\bannerlord\tools\Deploy-Mods.ps1 -Modules ModifiedPolitics`），部署前确认该 Debug 输出是最新编译结果。提交命令由用户另行要求时给出，遵循 `feat(ModifiedPolitics): model settlement claim value and applications` 英文格式。

## 11. 最终验收清单与 Codex 汇报格式

| 验收项 | 条件 |
|---|---|
| P1-01 | 经济值完全符合公式，与评估氏族无关，村庄类型和村庄状态正确 |
| P1-02 | 港口/城堡类型乘数作用于总和；文化/距离只在氏族值中计算一次 |
| P1-03 | 无地距离中性，最近两块平均，排除目标，无远距离惩罚 |
| P2-01 | 影响力越高申请门槛越高，Calculating 正向增加门槛，无日收入 |
| P2-02 | 无地零影响力可申请，仍是候选，0票0费，无虚拟票 |
| P2-03 | 有地门槛及新选档公式正确，必须有可支付正投入；无单独预算或预留 |
| P2-04 | 真实成本使用 native API，权重始终0/1/2/3，单次名义100上限 |
| P2-05 | 无已有封地数量/总价值惩罚，无随机申请，无三人上限 |
| INT-01 | 每场准备每个 eligible AI 评估一次，完整候选集合后才走合作 |
| INT-02 | 玩家自主选择、玩家君主必须裁决、原合法集合、空候选 fallback 均保持 |
| INT-03 | 阶段3/4/5行为、原事件/资源写入、存档 ID/键未修改 |
| LOG-01 | 诊断有原因码和数值，旧 budget 清理，中英文占位符一致，仅玩家王国 |
| BUILD-01 | git diff --check、目标项目 build 与适用测试结果有实际证据 |
| GAME-01 | 实机多候选、零票、读档、费用、无重复等关键回归有实际证据 |

Codex 最终汇报按 `PASS/FAIL/BLOCKED` 标记每项，注明真实执行命令与输出摘要；没有游戏环境则 GAME-01 为 BLOCKED，不能声称全量验收。列出当前 HEAD、变更文件、工程适配及未实测风险、旧君主 merit 尚存的平均主义（阶段4，不改）、普通城堡最低20档冲突修复的实际测试证据，以及任何本地与远端基线差异。不得扩大任务范围解决无关缺陷。未取得用户确认不得实施补偿、回滚、领域冻结或改变资源结算契约。

**本次终点：** 两个模型已接入现有新流程，AI 的 50% 随机申请和固定10%旧预算彻底退出；第一阶段价值可供后续第三、四阶段按各自需求使用；后续阶段暂不重构。完成上述任务后停止，不自行开始氏族合作重设计。
