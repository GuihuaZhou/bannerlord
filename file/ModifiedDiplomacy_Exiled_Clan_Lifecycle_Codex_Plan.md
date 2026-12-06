# ModifiedDiplomacy — 流亡氏族生命周期完全接管施工方案

> 目标仓库：`GuihuaZhou/bannerlord`，审计基准 `main@17acd766606f3c1d05edd9a7947f3ab0d11f0461`（2026-12-06）。本文件是实施指令，不代表已实施或已通过测试。实际施工以本地最新源码、当前 DLL 及用户要求为准。只修改本功能，不自动部署、提交、推送。

## 0. 用户要求及决策边界

1. 流亡 Clan 默认与其他王国保持和平，不因零战力、零部队上限、低关系或随机概率而卡住。
2. 普通流亡氏族不得因失去王国、封地或长期流亡而灭亡；定居点叛乱产生的氏族排除。保留本体自然绝嗣、族长死亡及继承规则，不提供复活能力。
3. 流亡氏族尽快加入新的合法王国。每日必定评估，综合评分排序，不走本体谈判，不要求金钱补偿，不以正分为硬门槛。
4. 流亡氏族的决策由 ModifiedDiplomacy 独占；本体只负责标准状态变更 Action 和正常非流亡业务。不要借此修改 ModifiedArmy 部队上限、ModifiedPolitics 封地分配、其他外交/家族/经济规则。
5. 关键路径增加可定位问题的结构化日志，英文原文、中文本地化、按严重程度与频率分流。关键全局生命周期事件允许一次性文件日志，以便追踪非玩家王国的灭国；日常逐氏族诊断遵循仓库玩家王国过滤规则（见第 8 节）。

设计选择：所有合法目标评分为负也允许归附；保留既有文化领土和关系评分常量，确定性选择最高分。原有每日流亡加分对同一氏族的所有候选相同，保留仅用于历史兼容与诊断，不影响排序。允许玩家王国成为候选，与 AI 王国使用相同规则；不额外赠送金钱、关系或封地。不引入新的归附冷却，保留本体普通 Join Action 默认期限；真正的活动战斗/围城暂缓归附。特殊永久战争和明确的本体强制外交约束不篡改；需要记录排除原因。以上是上一轮讨论形成的设计默认值，若本地源码或用户新增要求冲突，报告后按明确要求调整，不擅自扩展业务。

## 1. 施工前必查与当前实现证据

从 `D:\workspace\bannerlord` 执行 `git status --short`、`git branch --show-current`、`git rev-parse HEAD`，阅读根及适用目录 `AGENTS.md`。保留无关未提交改动。若 HEAD 更新，只重新审计受影响路径，不盲目覆盖。基准远端审计无法替代本地 status、游戏 DLL 引用分析、编译和运行验证。

以下路径相对于仓库根。ModifiedDiplomacy 下文简称 `MD` = `ModifiedDiplomacy/ModifiedDiplomacy`。

| 源文件 | 已核对的基准行为 |
|---|---|
| `MD/Clans/ExiledClanPolicy.cs` | 保护要求至少一位活成年成员；排除玩家、已灭亡、叛军、强盗、小势力、雇佣兵类型；归附另要求独立无地且族长成年在世。 |
| `MD/Clans/ClanDiscontinuationPatch.cs` | 仅 Postfix `CanClanBeDiscontinued`，不保护已进入旧档 `_independentClans` 的氏族。 |
| `MD/Clans/ExiledClanRealignmentBehavior.cs` | 仅 DailyTickClan；35%概率、单个加权随机目标、双方分数合计 >0，再执行 `ExecuteAiBarter`；目标仍可能因交易平衡失败而不加入。 |
| `MD/Clans/ExiledClanDiplomacyModel.cs` | 继承 DefaultDiplomacyModel，覆盖氏族归附意愿，未覆盖王国接收评分。 |
| `MD/Clans/DiplomaticBartersBehaviorPatch.cs` | `ForceIndependentClansToPeacePatch` 为 void Prefix，复制旧本体外交分支，原方法仍执行；`CurrentTotalStrength <= 0` 提前返回，且有随机宣战、和平和归附。 |
| `MD/Main.cs` | Harmony `com.mod.ModifiedDiplomacy` PatchAll；注册旧模型和 Behavior，另有 KingdomDiplomacyManager 等无关注册。 |
| `ModifiedArmy/ModifiedArmy/PartyManagement/Models/NewClanTierModel.cs` | 普通 AI `Math.Min(originalLimit, clan.Fiefs.Count)`；无城堡/城镇则 WarPartyLimit=0。 |
| `code/Clan.cs` | WarPartyLimit 直接调用 ClanTierModel；CurrentTotalStrength 来自野战部队与驻军。 |
| `code/DefaultDiplomacyModel.cs` | 王国接收军事价值依赖 `(CurrentTotalStrength + 150f * WarPartyLimit) * 20f`，两者均零时该项为零；无地氏族封地价值也为零。 |
| `code/FactionDiscontinuationCampaignBehavior.cs` | `CanClanBeDiscontinued` → `AddIndependentClan` 记录 28 天期限；DailyTickClan 直接调用 DiscontinueClan，无最终资格复核；字典由 SyncData 保存。亡国先逐 clan 离开，再 DestroyKingdom；新版扩展 OnClanChangedKingdom 的亡国检查及 v1.5.0 旧档处理。 |
| `code/ChangeKingdomAction.cs` | LeaveByKingdomDestruction 让普通氏族继承原王国敌对状态；离开时清零 ShouldStayInKingdomUntil；最后派发 OnClanChangedKingdom。JoinKingdom 更新阵营关系、债务、归属、部队移动状态与事件。 |
| `code/DestroyKingdomAction.cs`、`code/DestroyClanAction.cs` | 前者会直接销毁仍在其成员列表中的氏族；正常灭国时列表应已清空；后者先派发 OnClanDestroyed，DeactivateClan，再销毁部队及杀死成员，故绝不能在执行后才保护。 |
| `code/DiplomaticBartersBehavior.cs`、`code/JoinKingdomAsClanBarterable.cs`、`code/BarterManager.cs`、`code/BarterHelper.cs` | 本体外交日更、独立加入、双边交易平衡；旧模型合计正分不等于交易成功；Barter Apply 对玩家王国有额外关系处理，本次直接 Action 不复刻这些特殊奖励。 |
| `code/MakePeaceAction.cs`、`code/DeclareWarAction.cs`、`code/FactionManager.cs`、`code/StanceLink.cs` | 标准和平/宣战会维护战态缓存及事件；不可直接写 StanceLink 或 clan.Kingdom 替代。 |
| `code/CampaignEvents.cs` | `DailyTickClanEvent`、`OnClanChangedKingdomEvent`、`OnSettlementOwnerChangedEvent`、`OnGameLoadFinishedEvent`、`WarDeclared`、`OnClanCreatedEvent` 可用。实际签名见源码。 |

额外 preflight：用当前 DLL/ILSpy 或精确源码引用检查 `DestroyClanAction.Apply`、`DestroyKingdomAction.Apply`、`CanClanBeDiscontinued`、`DiscontinueClan`、`AddIndependentClan`、`ApplyByLeaveByKingdomDestruction`、`ApplyByJoinToKingdom`、`DiplomaticBartersBehavior.DailyTickClan`、`DeclareWarAction.ApplyInternal`、`FactionManager.DeclareWar`、`JoinKingdomAsClanBarterable.Apply` 全部调用方；查其它模块对这些入口的 Harmony patch 及事件监听，查真实 `IsRebelClan` 写入/清除点。不能只依赖 GitHub 文本搜索来声称完成全部引用分析。尤其核实定居点叛军是否可合法化而清除标志、直属保护入口与真实事件顺序。根 AGENTS 要求阻塞的关键安全门不允许假报通过。

## 2. 组织、状态所有权与分期

优先在现有 `MD/Clans/` 领域内按职责组织，避免为命名美观迁移无关文件。建议：

```
Clans/
  Models/ExiledClanPolicy.cs
  Models/ExiledClanTargetModel.cs
  Behaviors/ExiledClanRealignmentBehavior.cs
  Services/ExiledClanPeaceService.cs
  Services/ExiledClanJoinService.cs
  Patches/ClanDiscontinuationPatch.cs
  Patches/ExiledClanDiplomacyPatch.cs
  Diagnostics/ExiledClanDiagnostics.cs
  DiplomaticBartersBehaviorPatch.cs  # 非流亡旧行为适配，保留原业务
```

可保留现有文件位置，若移动同步 namespace/usings；不要无理由改公开类型和已序列化类型。Policy/Model 不写游戏状态；Behavior 管事件、调度和 campaign-scoped 临时去重；Service 执行 Action；Patch 只做狭窄拦截及必要原生名单清理；Diagnostics 只读并输出。避免另建流亡氏族权威台账：资格由本体 Clan 状态实时推导，流亡时间沿用 LastFactionChangeTime，临时队列/日志指纹不持久化。保留现有 Behavior 类型及空 SyncData，若后续确实需要持久化叛军起源，先完成第 3 节的证据检查，新增独立、向后兼容的保存键，不改变已有保存标识。不得保留 static 可变 Clan/Kingdom/Party/Settlement 引用。

实施顺序：P1 统一资格+存续；P2 和平与独占本体日更；P3 独立评分和直接归附；P4 注册/日志清理、回归验证。每阶段审计 diff、编译，核心测试 BLOCKED 要明确说明，不能把编译等同于运行通过。建议在同一次交付内完成全部阶段，临时半接管代码不得部署。

## 3. P1：统一资格与灭亡保护

### 3.1 Policy

提供纯判断 `IsExiledClan(Clan)`（或等价兼容命名）：非 null、非玩家、未灭亡、非 IsRebelClan、非强盗、非小势力、非 IsClanTypeMercenary、非当前雇佣服务、Kingdom==null、Settlements.Count==0。不要用 CurrentTotalStrength、WarPartyLimit、金钱、关系、族长可用性来决定流亡身份。不要将王国内普通无地氏族视为流亡。保留原有普通贵族类型判定语义，不凭空新增 IsNoble 限制；若本体有更精确可靠的类型区分，记录依据后再调整。

`ShouldProtectFromExileDiscontinuation` 与 `CanAttemptRealignment` 分开：前者为 IsExiledClan，仍有幼年成员的氏族也不得仅因流亡期限被清除；后者另要求合法在世成年族长（且属于此 clan）、无正在运行的 MapEvent/SiegeEvent 等本体归附安全前置条件。临时缺少族长不触发自定义灭亡；正常绝嗣仍交本体。对 `ShouldStayInKingdomUntil`：独立氏族正常离开时本体重置为 Zero；若存在未到期的真实有效约束，则暂缓并打印，不能为加速而盲目清零旧档字段。查验相关写入点；不将异常的历史残留期限悄悄转为永久阻塞。不要新增战力门槛。

叛军排除：`Clan.IsRebelClan` 是当前源码明确的创建标记（`Clan.cs` 叛军创建路径置 true）。用户要求的是定居点叛乱产生的氏族排除。若该标志在叛军合法化后会清除，需确认是否有现存可持久识别的起源字段；若有则使用它。若没有且确实要求历史起源永久排除，则只对未来创建事件可靠捕获 ID 并持久化，提供老档中仍带 IsRebelClan 标志的补录；对于已清除标志且无可靠历史信息的旧档不能凭名称、文化、ID 猜测，明确记录无法回溯的限制。检查实际调用路径后选择最小实现；不要为了推测中的问题盲目新增 save schema。

### 3.2 双层保护及旧存档名单

保留 `FactionDiscontinuationCampaignBehavior.CanClanBeDiscontinued(Clan)` Postfix：仅原结果 true 且 ShouldProtect 时置 false；其他完全透传。新增 `DiscontinueClan(Clan)` bool Prefix：保护对象从本体 `_independentClans`（Dictionary<Clan, CampaignTime>）移除，返回 false；非保护对象返回 true。用 Harmony field injection `____independentClans` 或经验证的 `AccessTools.FieldRefAccess` 访问准确字段，不能创建第二个字典；只移除当前保护对象。核实目标方法/字段签名、Harmony patch owner、运行时安装结果。禁止全局拦截 DestroyClanAction.Apply（有自然死亡、叛军清理等合法调用）。

旧档：在本体 `OnGameLoadFinished()` Postfix（实际字典就绪）清理已保护的名单项目，先复制 Keys 再遍历，保留其他记录及所有 native SyncData 键；即便回调顺序不同，最终 DiscontinueClan Prefix 也应兜底。可选通过当前行为实例的经验证访问完成同一工作，禁止两种方案同时运行。日志含清理数、名称/原因；日常名单拦截不刷屏。字段匹配失败不得无声通过；尽可能保留最终保护，标记兼容性失败并要求验证。不能把未安装最终保护的构建称为完成。

正常亡国仍由本体 `DiscontinueKingdom` 执行：FinalizeMapEvents → 各 clan 离开 → ruling clan null → DestroyKingdomAction；不替换整个流程。审计其他 DestroyKingdom 直接调用方。对正常领土亡国，必须验证保护对象已脱离原王国且未被销毁。如果发现可复现的领土灭亡旁路直接销毁仍在成员列表内的普通氏族，则记录准确调用原因、在安全的亡国边界先执行本体离开 Action，专项验证事件重入；不得笼统屏蔽销毁函数或擅自修改自然绝嗣、退位、叛乱等语义。若无法证明旁路安全，列为 BLOCKED 而不是隐瞒。旧档已灭亡氏族不复活。

## 4. P2：默认和平与外交独占

### 4.1 事件和安全调度

在唯一 `ExiledClanRealignmentBehavior.RegisterEvents()` 中订阅一次：DailyTickClanEvent、OnClanChangedKingdomEvent、OnSettlementOwnerChangedEvent、OnGameLoadFinishedEvent、WarDeclared。按实际声明实现签名：

- OnClanChangedKingdomEvent(Clan, Kingdom old, Kingdom new, ChangeKingdomAction.ChangeKingdomActionDetail, bool)：识别新进入/退出流亡；记录原王国、原因、初始战态；不要在亡国逐 clan 循环内部同步加入新王国。
- OnSettlementOwnerChangedEvent(Settlement, bool, Hero newOwner, Hero oldOwner, Hero capturer, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail)：检查受影响双方；当独立氏族失去最后领地时标记处理，获得封地时退出。
- OnGameLoadFinishedEvent：扫描 Clan.All 一次，识别现存流亡；延迟至安全 tick 执行，不在未完成 native 迁移时归附。
- WarDeclared(IFaction, IFaction, DeclareWarAction.DeclareWarDetail)：只对流亡 clan 与正常王国配对标记和平修复；不在宣战 Action 尚未结束时递归调用 MakePeaceAction。核实是否需要一个 campaign TickEvent 安全排空队列；在本体事件结束后的下一安全 tick 优先处理和平，归附仅在该 clan 的下一次 DailyTickClan 执行。若同一天多次回调，仅做一次归附，失败不进行 tight loop。禁止在载入、战斗、围城或灭国事件重入期间改变阵营。

运行时待处理集合、in-flight 防重入、上次尝试日期、诊断指纹由 Behavior 实例拥有；初次构建/加载时重建，退出资格时移除，不能跨 campaign 泄漏。不要为了每个 clan 每帧扫描 Kingdom.All；只处理待修复对象，另保留 DailyTickClan 兜底。

### 4.2 和平 Service

对所有 IsExiledClan（包括族长暂时不可用、零战力、零 WarPartyLimit）枚举当前活跃王国快照，包括玩家所属王国和征服者。仅对实际交战且非永久战争的王国调用 `MakePeaceAction.Apply(clan, kingdom)`；在每次 Action 前再次确认流亡资格、对方未灭亡、战争仍存在。常态已和平不调用、不打重复日志。不改关系，不释放/转移资产，不人为增加战力；不修改两个王国之间的战争。

`Campaign.Current.Models.DiplomacyModel.IsAtConstantWar(clan, kingdom)` 属于本体不可和平的特殊状态查询，并不是外交 AI 决策；如果真为 true，记录 PermanentWar，保持原规则。与强盗及其它非王国实体的战争不在本次默认和平范围。处理过程中若处于本体不允许改变战态的活动事件，按实测安全边界延期，打印具体原因；不得通过强行结束战斗制造和平。和平后重新读取 `clan.IsAtWarWith(kingdom)`，按实际结果记录成功/失败；仍交战的候选不得归附。每对最多一次安全尝试/日（新战争事件可按事件标记立即修复，但需防循环），异常只记录一次并等下一安全 tick。

### 4.3 防止旧 AI 重复执行

将现有 `ForceIndependentClansToPeacePatch.Prefix(Clan)` 改为 bool Prefix，并在任何随机调用、战力检查、枚举或旧逻辑之前判断 IsExiledClan：true 时返回 false，跳过该 clan 的本体 DailyTickClan 和旧 Prefix 业务；其他 clan 进入原有代码（可抽取现有 void LegacyPrefixCore，最后 return true）。不要直接把旧 void Prefix 中所有 return 改成 false，否则会改变非流亡氏族的本体逻辑。原有非流亡行为即使存在复制旧 AI 的技术债，也不在本次重写；另立任务处理。不要额外装一个会与旧 void Prefix 并发的相同目标补丁。

关键：若自定义 DailyTickClan 先完成归附，本体同一事件的 handler 后执行时，clan 已非流亡，可能再次执行旧 AI。用经验证的事件顺序、campaign-scoped 单次 tick 标记或把流亡归附安排到 native DailyTickClan 执行后的安全调度实现“一次氏族日更不会既归附又执行 native 外交”。不得借此额外屏蔽次日非流亡逻辑；测试两种订阅顺序、成功与失败。不要因族长暂不可用而放行 native 外交。

扫描其他自动加入路径（包括 AI barter、其他模块外交服务），如果可让当前流亡对象绕开新系统，按最小精确入口拦截自动 AI 路径；保留正常非流亡加入/叛变/雇佣、玩家 UI 显式交互，不全局 Patch 所有 barter。流亡 clan 的主动 AI 宣战被 DailyTickClan 阻断；其他 AI/本体/玩家引起的战争通过事件安全修复及日更兜底。若经引用分析发现另有自动主动宣战路径，窄化过滤到流亡 clan 主动对正常王国的 AI 宣战；不得阻止亡国期间本体战争继承、任务/显式玩家行为及 Join Action 内的必要外交同步。记录无法即时修复的原因，禁止泛化 FactionManager.DeclareWar 全局 Prefix。

## 5. P3：自主选择王国和直接归附

### 5.1 候选资格

每个符合 CanAttemptRealignment 的 clan 每日评估全部 Kingdom.All 快照，不再进行 35% 随机尝试、不随机选择单个王国、不调用旧加权算法。目标须：非 null、非灭亡、有实际城镇/城堡（排除正在灭亡的无地王国）、统治 clan 存活且属于该王国、合法活成年统治者、不是本 clan 的 MapFaction、已和平、非永久战争。玩家王国不作特别排除；明确的本体不可加入约束、其他 mod 已存在且有证据的条约/臣属约束应先审计，不能新增政治偏见。不能仅因为目标王国正在与第三国交战而排除；这属于普通加入后的阵营战争。当前血仇检查仅在本体叛变路径，本方案不将其擅自新增为独立归附硬门槛。

返回明确的候选结果对象（Kingdom、可用性、reason、评分分解），避免把 InvalidTarget 当极低分后被负分回退选中。建议 reason：EliminatedKingdom、LandlessKingdom、MissingRuler、InvalidRuler、SameFaction、AtWar、PermanentWar、NonFiniteScore、OtherVerifiedConstraint。全量扫描完后若无合法候选，仍保护、下一天重试。

### 5.2 自主评分 Model

将 `ExiledClanDiplomacyModel.GetScoreOfClanToJoinKingdom` 中已有纯评分迁入 `ExiledClanTargetModel`，不再继承/替换整个 DefaultDiplomacyModel，不使用 Campaign.Current.Models.DiplomacyModel 的归附评分，不使用王国接收分。所有常量保持：

```
score = -40000
      + (kingdom.Culture == clan.Culture ? 10000 : 0)
      + min(sameCultureTowns * 12000, 36000)
      + min(sameCultureCastles * 4000, 16000)
      + 30000 * territoryShare
      + 300 * FactionManager.GetRelationBetweenClans(kingdom.RulingClan, clan)
      + min(max(0, (CampaignTime.Now - clan.LastFactionChangeTime).ToDays) * 1000, 30000)
territoryShare = sameCultureFortificationsControlled / allSameCultureFortificationsInWorld
```

分母为 `Campaign.Current.Settlements` 中同文化 Town/Castle；不包含村庄，不按所有者文化统计，分母为0时 share=0；必要时校验 share [0,1] 及非有限数。每次 clan 评估只算一次分母；不要在纯模型写日志或状态。分解必须可供日志输出。排序按总分降序，完全同分按 Kingdom.StringId ordinal 稳定排序（只作技术 tie-break，不作日志主名称）。全部合法候选负分时仍选最高者。禁止加额外领土/战力/阶级/财政权重，禁止强制征服者优先。不再存在 `ForbiddenScore` 参与排序。无需为零 WarPartyLimit 伪造原生部队上限。

数值验算：拥有全部同文化要塞且城镇、城堡加成均达上限、异文化王国、关系 -80、流亡0天，得分 -40000+36000+16000+30000-24000=18000；无同文化领地、异文化、关系0得 -40000；最高者瓦兰迪亚。无同文化要塞分母时无 NaN；所有负分例 -20000、-40000 时选 -20000。时间加分对同一 clan 全部候选相同。若实际巴旦尼亚领土并非全部控制，得分按实际数据计算。

### 5.3 归附 Service：唯一写入

在安全 daily 调度中，先和平，后重新判断流亡身份和合法族长/活动 MapEvent、SiegeEvent；构建并排序候选；在真正写入前重新判断目标仍合法且 clan 仍独立无地。通过 `ChangeKingdomAction.ApplyByJoinToKingdom(clan, target, default(CampaignTime), true)`（基准 `code/ChangeKingdomAction.cs` 精确签名）完成普通贵族加入，不通过 barter，不调用直接字段赋值，不假装 Defection，不创建部队、不转移封地、不扣金钱、不发额外关系奖励。

标准 Join Action 会调用 FactionHelper.AdjustFactionStancesForClanJoiningKingdom、设置债务/阵营、处理必要部队状态并派发 OnClanChangedKingdom；审查 ModifiedPolitics 的相关事件监听和该 Action 的所有前置条件。尤其避免在玩家遭遇/围城中触发 Barter Apply 旧有的特殊中断语义：如当前活动事件涉及该 clan，暂缓，不复刻不相关的玩家特判。

每次 attempt 记录开始，调用后以 `clan.Kingdom == target`、`!clan.IsEliminated`、目标成员关系为真实结果。允许在首选目标**调用前**失效时继续下一候选；每 clan 每日最多实际调用一次 Join Action。若 Action 返回但未达到后置条件或异常发生，立即重新读取真实状态：已加入目标则禁止重试，记录异常与已发生的状态；仍独立则次日重试；加入其它王国/被灭亡/成员列表不一致则 Error 并停止本次处理。不执行自动 rollback、补偿、强行重写字段或重复 Action。遵守 AGENTS 对回调异常和状态所有权要求。成功立即退出流亡状态，清除临时标记（保留必要同日 native 去重），后续正常政治外交及封地分配由已有模块处理。

## 6. P4：注册与旧逻辑收口

- `MD/Main.cs` 删除 `campaignStarter.AddModel(new ExiledClanDiplomacyModel())`，只保留一次 `ExiledClanRealignmentBehavior` 注册；不动 KingdomDiplomacyManager、Subject、Vassal 等无关行为、UIExtender 或 Harmony ID。旧模型若无其他引用则删除旧文件；先搜索全仓库和编译依赖确认无其它功能需要它。
- 从流亡 Behavior 删除 DailyAttemptChance、权重选择、JoinKingdomAsClanBarterable、双方评分及 ExecuteAiBarter；删除已无用的旧日志方法。非流亡 LegacyPrefix 内的 barter 不属于删除范围。
- 保留 ModifiedDiplomacy → ModifiedPolitics 现有依赖，使用现有 `ModifiedPolitics.Tool.ModLogger`，不新增 ModifiedArmy DLL/模块依赖，不创建逆向依赖。检查其它模块是否注册外交模型；删除此模型后应回到实际其他模型/本体选择顺序，而非强行注册 DefaultDiplomacyModel 覆盖其他 mod。
- 检查 `.csproj` 编译/资源复制规则、namespace、SubModule.xml，不更改版本号或依赖关系作为顺手操作。保留已有 SaveableTypeDefiner/SyncData 标识，除非第 3.1 节经证实必须新增独立兼容记录。

## 7. 调试日志的具体施工要求

### 7.1 现有日志能力与本地化

基准 `ModifiedPolitics/ModifiedPolitics/Utils/ModLogger.cs`（namespace `ModifiedPolitics.Tool`）提供 Debug/Info/Notice/Warn/Error 及 FileDebug/FileInfo/FileWarn/FileError。现有文件输出为 Documents/Mount and Blade II Bannerlord/Configs/ModLogs/ModifiedPolitics.log；MCM 文件阈值默认 Info、屏幕默认 Notice。不要新造 Logger 或擅改全局阈值；调试时由用户将文件阈值设为 Debug，屏幕可维持 Notice/Warn。关键诊断集中在 `ExiledClanDiagnostics`，日志构造不能触发 Action 或改变业务判断。

新 key 使用 `ModifiedDiplomacy_ExiledClan...`，英文 fallback TextObject 和中文占位符一致。中文文件使用 `MD/ModuleData/Languages/CNs/modifieddiplomacy-zho-CN.xml`，核对 language_data.xml 已注册、资源复制到输出。当前旧 `ModifiedPolitics_ExiledClan*` 翻译实际位于 `ModifiedPolitics/ModifiedPolitics/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml`；只在确认无引用后清理本次废弃 keys，避免重复 ID、错误 key 归属；不改其它翻译。建议类别 `[流亡氏族]`、`[氏族和平]`、`[氏族归附]`、`[氏族保护]`（<=5汉字）。稳定英文 event/reason code 可作结构化字段。

### 7.2 必须落地的日志点（不是仅写注释）

| Event code | 级别/出口 | 触发及必要字段 |
|---|---|---|
| `ExileHooksReady` / `ExileHookMismatch` | Info/FileError，全局一次 | Harmony owner、目标签名、各补丁存在与否、独占模式、旧模型注册情况；未验证运行安装的字段标 Unknown。 |
| `ExileEntered` | FileInfo，生命周期一次 | 氏族/原王国/触发 detail、culture、活成人/未成年人、族长状态、战力、WarPartyLimit、封地数、现有部队数、交战王国名称、campaign day。 |
| `ExileLoadSummary` | FileInfo，全局一次 | 扫描数、保护数、已排除叛军数、待和平数、旧名单清理数；不要枚举全图。 |
| `ExileProtected` | FileInfo，每次流亡阶段一次 | 原 CanClanBeDiscontinued true→false、氏族、保护理由。 |
| `ExileDeadlineRemoved` | FileInfo，每个真实移除一次 | 原生字典记录是否存在、期限/已过期、入口 load 或 final guard、是否移除成功。 |
| `ExileNativeSkip` | FileDebug，按上下文及状态去重 | 确实跳过旧 Prefix 和本体日更、同日去重理由、当前资格。 |
| `ExilePeaceBegin` | FileDebug | clan/kingdom、触发来源、前置战态、战力、部队上限、是否永久战争。 |
| `ExilePeaceSucceeded` | FileInfo，实际状态变化 | 战前/战后、王国名、trigger、elapsed campaign time；无地零战力同样输出。 |
| `ExilePeaceBlocked` / `ExilePeaceFailed` | FileWarn/FileError | PermanentWar、UnsafeMapEvent、StillAtWar、Exception 等；before/after、exception 类型及必要堆栈。 |
| `ExileJoinDeferred` | FileDebug（长期异常可 FileWarn） | NoLeader/LeaderDead/LeaderChild/MapEvent/SiegeEvent/Commitment/NotIndependent/AlreadyAttempted 等可行动原因，cooldown 剩余及事件名；无战力不是原因。 |
| `ExileTargetRejected` | FileDebug | 具体候选名、原因代码及关键布尔/数值。候选为空要能追溯排除，而不是只有通用拒绝。 |
| `ExileTargetScore` | FileDebug | 同文化王国、同文化城镇/城堡、控制/世界总数、share、关系、流亡天数、每个加分项、总分、排序名次。 |
| `ExileEvaluationSummary` | FileDebug，单次评估一条 | clan、合法/拒绝数量、reason counts、第一候选及总分、次优差值、是否负分回退。 |
| `ExileNoTarget` | FileWarn，首次及原因变化 | 评估数、排除原因汇总、下次尝试时间；不能每天重复同一条。 |
| `ExileJoinBegin` | FileInfo，一次实际调用 | 唯一 attemptId、clan、target、score、原归属、战力/WarPartyLimit、有效候选数、Action 名。 |
| `ExileJoined` | FileInfo；玩家相关可 Notice | 同 attemptId、前后归属、是否真实成功、退出保护、耗时/流亡天数；不要凭“已调用”就报成功。 |
| `ExileJoinFailed` / `ExileJoinInconsistent` | FileWarn/FileError | 同 attemptId、目标、真实归属/成员状态、exception、是否允许次日重试；不得日志里再次尝试。 |
| `ExileExited` | FileInfo，生命周期一次 | 原因 Joined/AcquiredFief/Eliminated/NoLongerEligible；不与成功日志重复同样内容，可合并成功/退出。 |
| `ExileKingdomCollapseSummary` | FileInfo，全局一次 | 如已验证安全的亡国结束事件可接入，聚合原王国及流亡数量、保护/排除/意外灭亡数量；没有可靠边界则不杜撰统计，保留进入事件。 |

日志示例（仅模板，实际数值从真实状态取得）：

```
[Info] [流亡氏族] 某氏族离开巴旦尼亚并进入流亡。封地=0，战力=0，部队上限=0，交战王国=瓦兰迪亚。 event=ExileEntered reason=LeaveByKingdomDestruction ...
[Info] [氏族保护] 某氏族已从原生灭亡名单移除。 event=ExileDeadlineRemoved trigger=Load expired=true ...
[Info] [氏族和平] 某氏族与瓦兰迪亚已和平。 event=ExilePeaceSucceeded before=War after=Neutral strength=0 warPartyLimit=0 ...
[Debug] [氏族归附] 某氏族评估瓦兰迪亚，综合评分18000。 event=ExileTargetScore townScore=36000 castleScore=16000 shareScore=30000 relationScore=-24000 ...
[Info] [氏族归附] 某氏族开始加入瓦兰迪亚。 event=ExileJoinBegin attemptId=... score=18000 ...
[Info] [氏族归附] 某氏族已加入瓦兰迪亚。 event=ExileJoined attemptId=... actualKingdom=瓦兰迪亚 ...
```

### 7.3 过滤、节流、全局调试的兼容

根 AGENTS 要求高频/逐实体日志默认仅玩家王国内；流亡对象自身无王国，不能简单用 clan.Kingdom==playerKingdom 否则永远无明细。按实际上下文：原王国（进入时）、交战/候选/目标王国、玩家王国关联；复用现有共享过滤 helper（先检索实际接口，不猜名字），玩家无王国则抑制这类高频明细。全球真实进入/离开、一次性名单清理、实际和平与归附结果等低频生命周期允许文件日志；全局配置/兼容错误可见。非玩家相关日常失败仅聚合在有限生命周期日志内，不能全图逐日输出；玩家相关高频只文件 Debug，按 `(clanId, reason/target, campaign day/状态)` 去重。若需要完整复现非玩家亡国调试，可利用一次性亡国生命周期汇总的有限关键字段；额外跨王国全量 Debug 模式会改变现有过滤规则，须另获明确授权，不擅自新增 MCM 配置。日志包含本地化名称优先，ID 只作次级字段，所有占位符有值，空对象安全。异常堆栈在文件中，屏幕不刷技术诊断；同一 attemptId 跨 begin/result 对齐。不得每帧打印、每日重复 NoTarget、每个非流亡 clan 打 skip。日志缓存 campaign-scoped，按退出/载入清理；不污染存档。

## 8. 验证矩阵与交付门槛

尽可能为纯评分和 policy 增加现有测试框架可支持的测试；若 repo 无适用框架，不引入大型依赖，使用可运行的轻量测试/静态检查并报告范围。检查 native DLL 目标方法的实际签名与 Harmony 注入字段，验证所有实例只注册一次。静态搜索确认流亡路径无 `ExecuteAiBarter`、`JoinKingdomAsClanBarterable`、`GetScoreOfKingdomToGetClan`、`DailyAttemptChance`、`CurrentTotalStrength <=` 或 `WarPartyLimit` 门槛，日志读取和非流亡 LegacyCore 中允许存在相关符号。

| ID | 验收场景 | 预期/证据 |
|---|---|---|
| T01 | 巴旦尼亚最后要塞被瓦兰迪亚占领 | 本体正常亡国，所有合法存活贵族脱离；记录每个氏族去向，未因流亡被删除。 |
| T02 | 零战力、零 WarPartyLimit、零封地 | 默认和平；当日/下一次安全 DailyTick 归附，日志字段仍为0；无凭空部队。 |
| T03 | 与多个正常王国交战、包含玩家王国 | 全部非永久战争解除；已和平不重复 Action；不改王国间战争。 |
| T04 | 进入流亡时尚处于亡国事件栈，WarDeclared 重入 | 不在 native 循环内加入/递归和平；安全调度且事件只发一次。 |
| T05 | 旧存档字典含过期保护氏族，加载顺序变化 | 清理原生记录或最终拦截；28/100天无目标也存活。非保护记录不删除。 |
| T06 | 仅幼年成员/族长暂不可用 | 流亡保护有效，归附延期；真正自然继承/绝嗣仍正常。 |
| T07 | 叛乱生成氏族、强盗、小势力、雇佣兵、玩家 | 不受本方案接管；原有行为不变；若起源标记可清除，验证新旧档明确边界。 |
| T08 | 王国内无地氏族、独立有地氏族 | 不受接管；原 Prefix 和 native 方法非流亡路径保持原语义。 |
| T09 | 文化领土评分、关系负值、同分、分母0、全部负分 | 精确复现第5节，排序稳定，不拒绝全负合法目标，无 NaN。 |
| T10 | 首选王国无地/刚灭亡/统治者无效/永久战争 | 拒绝并记录具体 reason；评估其它候选；合法目标为空则保护。 |
| T11 | 活动战斗、围城、有效归属承诺 | 仅暂缓安全相关业务，不强行结束活动或改字段；解除后正常归附。 |
| T12 | Join Action 成功 | 实际归属、成员列表、事件、正常外交同步，退出保护；后续玩家/AI 封地分配保持原规则。 |
| T13 | Action 抛错或未实际加入/部分完成 | 真实状态与日志一致；无重复写入、无擅自回滚；只在仍合格时次日重试。 |
| T14 | native handler 前后两种顺序及重复 tick | 归附当日不会再次执行旧 native AI；次日恢复正常非流亡外交。 |
| T15 | 保存/读档、多次新开战役 | 不丢数据、不重复 listener、不残留旧 campaign 对象；已加入不重复归附。 |
| T16 | 玩家王国作为最高分候选 | 可正常加入，无额外金钱/关系赠送；玩家相关 Notice 合理。 |
| T17 | ModifiedArmy 与 ModifiedPolitics 联合运行 | WarPartyLimit=0 规则及封地分配保持不变；获得封地后依原制度恢复部队创建。 |
| T18 | 日志阈值 Info/Debug、玩家无王国、非玩家亡国 | 关键全局生命周期可追踪；候选明细按规则过滤，日志无重复/硬编码中文，XML 占位符匹配。 |
| T19 | 其他亡国/自然死亡/叛乱路径 | 本体正常语义未被全局拦截；引用分析覆盖潜在旁路，真实发现的风险单列。 |

本地构建（先核对实际项目路径与依赖）：

```powershell
cd D:\workspace\bannerlord
git status --short
git diff --check
dotnet build .\ModifiedDiplomacy\ModifiedDiplomacy\ModifiedDiplomacy.csproj --no-restore
```

检查编译产物、中文 XML parse/key 唯一性及占位符匹配，检查实际依赖项和 Harmony 目标。若本地依赖缺失或旧安装的 ModifiedPolitics DLL 与源码不一致，明确 BLOCKED 原因，不能将依赖自动改为其它 DLL 或虚报成功。无需改 ModifiedArmy/ModifiedPolitics 业务代码；只有经确认废弃的旧日志翻译可做窄范围清理。

部署只在用户授权后使用：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File D:\workspace\bannerlord\tools\Deploy-Mods.ps1 -Modules ModifiedDiplomacy
```

如果确实清理了 ModifiedPolitics 的旧翻译，应在授权部署时同时部署 ModifiedPolitics 对应最新构建；不要直接复制游戏原生 DLL。不要自行 commit/push。提交命令由用户另行要求时依据最终实际 diff 列出；建议英文 commit `fix(ModifiedDiplomacy): take ownership of exiled clan lifecycle`。

最终施工报告必须包括：基准与施工 HEAD、真实变更文件、是否移除旧模型/旧 AI 路径、关键 Harmony 安装验证、测试 PASS/FAIL/BLOCKED、未验证的本体引用/旧档/运行风险、日志路径与如何开启 Debug、必要的用户验收步骤。静态代码/编译通过不等于游戏验证通过。
