# ModifiedPolitics 战争疲劳动态回归施工方案

## 1. 目标与授权

仅修改 ModifiedPolitics 的 WarDisposition 领域：以王国连续正式战争时间和当前敌对王国数量提高氏族每日战争疲劳。一次完成代码、资源、Debug/Release 编译及可执行测试。遵守根目录及适用 AGENTS.md；先确认分支、HEAD、工作树及实际调用链。不得部署、提交、推送，不修改其他模块，不改变外交决议、事件收益、人格基准、和平恢复或氏族资格。不得引入补偿、强制停战或每日状态修复。

本方案依据仓库 GuihuaZhou/bannerlord 已读取的源码及索引快照 b7f952d0b7903e9bd600e25dfb10b2a775286813；施工以本地最新源码为准。尚未执行编译或真实存档回放。

## 2. 已核查的现状

以下路径相对于 ModifiedPolitics/ModifiedPolitics：

- `WarDisposition/Models/Persistence/WarDispositionManager.cs`：CampaignBehaviorBase，RegisterEvents 订阅 OnSessionLaunchedEvent、DailyTickEvent；SyncData 保存 `_modifiedPoliticsWarDispositionData` 和 `_modifiedPoliticsWarDispositionTrackingStartTime`；OnDailyTick 遍历合资格氏族，清空日分类汇总，按战争/和平分支计算并 ClampDisposition。战争分支目前调用 GetLongestActiveWarDurationDays(clan) 仅用于日志，实际 GetWarDailyChange(previousValue) 不使用时长。和平分支维护 PeaceStartTime，接近基准 1 点时归基准。
- `WarDisposition/Models/Calculation/WarDispositionDailyReturnCalculator.cs`：HasActiveFormalWar、GetLongestActiveWarDurationDays(Clan,float)、私有 IsFormalKingdomWar；通过 MapFaction.FactionsAtWarWith、GetStanceWith、IsAtWar 排除非王国、强盗、小派系、覆灭对象。最长战争时间排除 Zero、未来日期及超过战役年龄的异常日期，未知时间使用 fallback。现有战争回归为 (-100-W)*WarWearinessRate。
- `WarDisposition/Config/WarDispositionConfig.cs`：MBObjectBase XML 反序列化，Number/NonNegative 已检查有限数，RequireActive 获取配置。
- `ModuleData/war_disposition.xml`：DailyReturn/WarWeariness rate 为 0.004；胜利 +2.5、战败 -2、攻城堡 +3、攻城镇 +4、获城堡 +4、获城镇 +6 等事件全部保持原样。
- `WarDisposition/UI/WarDispositionUI.cs`：现有 UI 也调用 GetLongestActiveWarDurationDays，须核查标签含义；若显示王国战争持续时间则改用新连续时间，若明确显示最长单场战争则保持原样。不得改变布局或其他 UI。
- 本体 `code/Kingdom.cs` 提供 FactionsAtWarWith、IsAtWarWith、GetStanceWith；`code/AllianceCampaignBehavior.cs`、`code/KingdomDecisionProposalBehavior.cs` 证实 WarDeclared、MakePeace、KingdomDestroyedEvent 的订阅签名。

## 3. 状态所有权与存档

在现有 WarDispositionManager 内维护唯一的 Campaign 实例级王国开战日期字典，建议 Dictionary<Kingdom, CampaignTime>，新增独立 SyncData key `_modifiedPoliticsKingdomWarStateStartTimes`。先核查实际 SaveableTypeDefiner、容器注册及本体序列化支持；若需注册容器，使用现有 definer 的未占用注册方式，不改已有 ID、类型、字段、key。若实际项目采用字符串王国 ID 字典且更符合既有序列化约定，可使用稳定 StringId，必须记录选择及验证。禁止静态跨战役缓存、重复账本、额外保存敌国列表、战争天数或倍率。保留旧 tracking start 字段及其用途。

字典存在条目代表连续战争期；不存在代表和平或尚未初始化。日期用 CampaignTime，禁止用现实时间或整数天累计。初始化在现有 OnSessionLaunched 中、氏族处理之前执行；SyncData 只恢复数据，不在外交关系尚未加载时推断。核查事件注册与加载顺序，避免初始化前回调覆盖已保存日期。重复初始化必须幂等。

初始化遍历所有未覆灭王国：有正式战争且有效日期存在则原样保留；有战争无记录则通过现有 GetLongestActiveWarDurationDays 反推 CampaignTime.Now 减去最长有效战争天数；无战争则删除条目；清理覆灭或失效王国。将最长战争计算提取/重载为 IFaction 或 Kingdom 输入，保留 Clan 入口兼容，复用原日期校验及 tracking fallback，不依赖国王氏族存在。反推时限制在有效战役起始日期至当前日期；未知且无有效 fallback 时用当前日期，记录一次迁移诊断。不得将未知日期当作历法零点。核查 CampaignTime 实际减法/Days API 后使用，勿猜测签名。旧存档只能近似还原，后续连续战争准确维护。初始化不写任何氏族 Value。

## 4. 外交事件维护

在现有 manager RegisterEvents 增加以下本体事件（签名已由反编译调用点确认）：

- CampaignEvents.WarDeclared：Action<IFaction, IFaction, DeclareWarAction.DeclareWarDetail>。
- CampaignEvents.MakePeace：Action<IFaction, IFaction, MakePeaceAction.MakePeaceDetail>。
- CampaignEvents.KingdomDestroyedEvent：Action<Kingdom>。

施工前必须追踪 code/DeclareWarAction.cs、MakePeaceAction.cs、DestroyKingdomAction.cs、FactionManager.cs、CampaignEvents.cs 的实际调用顺序，确认回调时 stance、FactionsAtWarWith 缓存、IsEliminated 的更新时机。若缓存未更新，使用权威 stance 枚举未覆灭王国而非旧缓存；覆灭回调明确排除被覆灭王国。若事件先于 stance 写入，按已核实事件语义计算事件后的状态，不得盲目读取旧状态或增加每日修复。若原生存在绕过这些事件的正式战争变更路径，记录为阻塞并说明，不擅自新增轮询或 Harmony。

宣战/停战处理双方正式王国，非正式战争忽略；覆灭删除自身记录并遍历其余存活王国（数量少，无需额外敌国账本）。统一更新入口：当前敌国数>0 且无记录则记录 Now；>0 且已有记录则保持；为0则删除。重复回调幂等，部分停战、新增敌国不得重置日期。同日全面和平再开战必须重建日期。王国新建后首次正式宣战由同一事件处理。禁止修改 Value、PeaceStartTime 或直接调用每日回归；原和平计时行为保持。

每日计算只读字典和当前敌国数量，不维护、不补建、不清理、不每日检验。若缺失日期的异常状态发生，使用时长0进行当日计算并通过现有诊断体系限流报告，不隐式写入或重置；必须在测试中证明正常事件路径不会出现此情况。

## 5. 计算公式及配置

D=max(0, Now 与王国开战日期的间隔天数)，N=当前不同的正式敌对王国数量，N>=1 时：

```
T = 1 + A * D / (D + H)
C = 1 + B * (N - 1) / (N - 1 + K)
M = T * C
R = min(1, baseRate * M)
requestedChange = (-100 - currentDisposition) * R
```

配置初版采用已讨论候选值，不允许 Codex 自行调参：baseRate=0.004，A=5，H=200 天，B=2，K=3。XML 在现有 WarWeariness 节点增加 `timeMaxBonus="5" timeHalfSaturationDays="200" enemyMaxBonus="2" enemyHalfSaturationCount="3"`。对应属性建议 WarWearinessTimeMaxBonus、WarWearinessTimeHalfSaturationDays、WarWearinessEnemyMaxBonus、WarWearinessEnemyHalfSaturationCount。沿用 Number/NonNegative，A/B 非负，H/K 严格正，rate 在 [0,1]，验证乘积有限；不允许 NaN/Infinity。旧 XML 缺少新增属性时使用上述默认值以兼容旧配置；显式错误值按现有配置失败机制处理，不吞异常。更新实际 XML 及相关 schema（若存在）。

D 使用浮点连续天数，不取整、不按时间档位；T 从1平滑增长并趋近6，C 从1增长并趋近3，M 理论上限18，默认 R 上限7.2%。敌国数量离散变化允许立即改变倍率，不新增缓冲、滞后、历史平均。R 上限1仅防异常配置越界。N=0 不进入战争公式。使用 double 中间值或等价稳定计算防溢出，最终保持现有 float 数据类型。

## 6. 接入每日回归

提取共享正式战争判定与敌国计数，确保计数、时长初始化、事件维护采用同一正式战争定义；不同王国去重，排除自身、覆灭、小派系及非王国。核查现有 HasActiveFormalWar 对独立氏族的行为：原实现只要求敌方是王国，并不要求己方是王国。不得无意改变独立氏族原战争/和平分支；无所属正式王国但原判定为战争的氏族保留旧基础疲劳（M=1），不新增氏族战争日期。此兼容处理为本方案明确的实现选择。

在 OnDailyTick 使用氏族当前所属王国的 D、N；可在该次调用内按王国缓存只读计算结果，不持久化缓存。修改 GetWarDailyChange 或新增重载，保留现有调用者兼容并检查所有引用。保持现有 ResetDailyInfluences、ClampDisposition、实际变化计算及和平分支。氏族转国后自然使用新所属王国参数，不迁移或重置其倾向。每日仅执行一次现有回归，不因事件额外回归。

全面停战只清除王国日期，氏族 Value 原样保留；随后原和平机制向人格基准恢复：min(0.005+0.002*peaceDays,0.06)，保留原 1 点吸附规则。禁止将 Value 置0、直接置基准或修改原和平恢复速率。

## 7. 数值验收基准

下表为默认参数综合倍率 M（允许浮点误差 1e-5）：

| D | N=1 | N=2 | N=3 | N=4 |
|---:|---:|---:|---:|---:|
|0|1|1.5|1.8|2|
|50|2|3|3.6|4|
|100|2.666667|4|4.8|5.333333|
|200|3.5|5.25|6.3|7|
|400|4.333333|6.5|7.8|8.666667|
|600|4.75|7.125|8.55|9.5|
|1000|5.166667|7.75|9.3|10.333333|

D=400,N=2 时 R=0.026；W=100/80/0/-100 的每日变化分别为 -5.2/-4.68/-2.6/0。固定该速率、假设每日事件净收益 +2 时理论平衡 W=-23.076923；+4 时 W=53.846154，说明强势王国仍可能主战，不能承诺强制和谈。事件收益是假设而非真实存档统计。不得因模拟结果自动改参数。

## 8. 日志及本地化

遵守根 AGENTS.md 及用户要求：新增/修改日志使用英文源文本和本地化资源，中文译文正式书面表达，不使用等号、括号、无意义内部 ID。使用现有共享日志过滤和本地化设施，先定位实际 API，不另造框架。状态变更日志仅玩家当前王国，初始化一次摘要；日回归 Debug 仅玩家氏族（延续当前粒度），包含王国/氏族名称、连续战争天数、敌国数量、基础速率、时间系数、数量系数、综合倍率、实际回归速率、变化前、实际变化、变化后。和平日志不混入战争倍率。移除或降级该路径现有每日全图 Info 汇总以免刷屏；不修改其他领域日志。异常按现有级别及过滤规则限流，配置失败全局可见。新增代码及注释英文，不扩展无关旧中文代码清理。

## 9. 自动化测试与验收

先发现现有测试项目、PowerShell 脚本、构建配置和资源复制机制，优先扩展既有测试。不得只做字符串匹配冒充运行验证；纯公式测试使用实际生产计算函数。至少覆盖：

1. 上表所有组合及 W 边界、D 小数连续性、N 单调性、时间边际增幅递减、极长战争与极端合法配置有限且不越界；非法 XML 参数及旧 XML 默认值。
2. 时间线：0天 A-B 开战，100天 A-C 开战，200天 A-B 停战，300天 A-D 开战，400天 A-C 停战，500天 A-D 停战，550天 A-B 再开战。A 的 D 依次为0/100/200/300/400/无记录/0，N 为1/2/1/2/1/0/1；双方均检查。重复事件、同日全面停战再开战、非正式战争、覆灭最后敌国与覆灭部分敌国、缓存更新时序。
3. 新档初始战争、旧档无记录按最长战争反推、未知/未来/异常日期、已有有效日期跨保存加载保持、和平残留清理、跨战役无状态泄漏。真实存档加载与保存若环境不可执行标 BLOCKED，不宣称通过。
4. 部分停战不改变 Value 或日期；全面和平事件不改变 Value（例如 -65），下一次每日回归严格按旧和平公式；再开战不重置 Value。氏族换国、独立氏族、玩家/AI 同规则，日回归只执行一次。无每日字典写入。
5. 动态模拟至少 1000 天，初值 -100/-40/0/40/100，敌国1至4，每日事件净收益 -2/0/1/2/4/6，比较旧机制和新机制，输出关键天数、跨过 +50 的时间、最小最大值；加入上述外交时间线及400天旧档迁移场景。明确模拟事件顺序（每日回归后事件、逐步 clamp），不将模拟视为真实回放。若有真实日志可补充，不编造数据。
6. Debug/Release 构建、资源 XML/本地化校验、现有相关回归测试、git diff --check，检查保存注册及调用点无遗漏。真实游戏验证：连续战争跨停战、覆灭、保存重载及和平恢复；无法运行则列出人工验收步骤与 BLOCKED 原因。

## 10. 交付

报告实际修改文件、HEAD、关键原生事件调用顺序证据、存档兼容方案、参数模拟结果、日志样例、各测试 PASS/FAIL/BLOCKED 及原因。不得宣称真实游戏验证通过除非实际执行。若发现必须改变已约定机制或现有存档契约才能完成，说明具体阻塞，不擅自修改。不得部署、提交或推送。
