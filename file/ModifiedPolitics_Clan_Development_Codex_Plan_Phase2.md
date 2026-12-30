# ModifiedPolitics：AI 氏族分家实际执行施工方案（第二期）

**性质：Codex 施工规格，不代表已实现或通过测试。**  
**仓库：** `GuihuaZhou/bannerlord`，`main`；设计核查基线 `c57a24d9eca62a0580847cceb2533aefdc4c4faa`。  
**工作区：** `D:\workspace\bannerlord`。  
**目标：** 在现有 `ModifiedPolitics/ModifiedPolitics/ClanDevelopment` 第一阶段之上，实现 AI 贵族氏族实际分家、完整家庭支系迁移、新氏族创建、封地与资金分配、初始关系及历史谱系登记。  
**范围：** 原则上只修改 ModifiedPolitics；不修改 ModifiedArmy、ModifiedDiplomacy、ModifiedFamily、ModifiedTroops 或本体反编译文件。

---

## 0. 给 Codex 的执行要求

1. 阅读根目录 `AGENTS.md` 及适用的目录级规则。先执行 `git rev-parse --show-toplevel`、`git branch --show-current`、`git rev-parse HEAD`、`git status --short`。以当前工作树、实际 DLL API 和本方案最新明确规则为准，不还原至上述基线，不覆盖用户现有改动。
2. 完整实现本方案，运行构建及可执行测试，输出实际文件清单和 PASS / FAIL / BLOCKED 证据。没有实机证据的存档与事件兼容项不能冒充已通过。不得因为存在旧的一期设计文件就保留“一期不实际分家”的限制。
3. 保留一期倾向公式、人口口径、保存键、谱系类型 ID 与查询契约；不改变 ModifiedFamily 已有生育概率、婚姻、收养逻辑。
4. 不自行提交、推送、部署；不生成或编辑本体 DLL。必要的 API 缺口先从本地实际 DLL 或 ILSpy 核实，不盲目写反射猜测、不为分析方便大规模重反编译。
5. 下文 §2.2 是此前未最终确认的**建议默认规则**，用于使施工方案可执行，并非用户逐项明确授权的事实。正式采用本文件施工时按这张表统一实现，不自行发明其他参数；若实际模型不支持某项，报告具体阻碍，不暗换业务规则。特别是关系 100 的精确语义及部分失败处理须遵循 §10、§12 的限制。

## 1. 既有实现与本期边界

### 1.1 一期现状

现有目录 `ModifiedPolitics/ModifiedPolitics/ClanDevelopment` 包含：

- `Behaviors/ClanDevelopmentBehavior.cs`：唯一 Campaign 级倾向与谱系字典，监听原生 `WeeklyTickEvent`。
- `Domain/ClanDevelopmentRules.cs`、`ClanPopulationSnapshot.cs`、`ClanLineageData.cs`。
- `Models/ClanSplitTendencyModel.cs`：纯计算。
- `Services/ClanPopulationService.cs`、`ClanLineageService.cs`：人口快照、谱系查询及内部登记入口。
- `Persistence/ClanDevelopmentSaveDefiner.cs`、`Diagnostics/ClanDevelopmentDiagnostics.cs`。

核查基线的 Behavior 已经在周结算前复制 `Clan.All.ToArray()`，并在逐氏族处理前消耗 `_lastProcessedWeek`；本期应复用这一安全边界，不能把运行时新建 Clan 加入正在枚举的活集合。原有 `TryRegisterLineage` 只提供基础能力，尚无实际分家运行路径。

### 1.2 明确废弃的设计

以下方案不得以“兼容”“安全增强”或“以后扩展”为由重新引入：

- 分家准备期、跨游戏日的待分家计划、持久化成员预留、准备期超时。
- 将 Hero 设置为 Disabled、锁定或统一恢复 HeroState；新增长期任职限制或全局接任候选过滤补丁。
- 主动引导部队回城、归还封建兵、专门发起财政解散、定制部队接任生命周期。
- 部队跨 Clan 迁移，直接写 `MobileParty.ActualClan` 以将部队交给分家。
- 封地兵源预留、因封地已绑定部队而拒绝/降低封地评分、额外的兵源结算接口或重复军事账本。
- 新增无地氏族保护、专门投靠王国规则、谱系对政治集团/投票/继承的强制作用、玩家分家 UI。

**注意原生联姻语义：** 用户最终同意参考本体 AI 联姻的 Hero 迁移逻辑。该逻辑在原领袖离队时会调用 `DisbandPartyAction.StartDisband`，原生可能接任也可能真正解散。这里允许的只是该原生生命周期入口，不是额外的分家引导解散功能；不保证所有原部队存续，也不以找到接任者作为分家前置条件。禁止擅自将它替换为“必须事先找好领袖”的规则。

## 2. 决策冻结与建议默认值

### 2.1 已达成一致的硬规则

| 项目 | 规则 |
|---|---|
| 对象 | 普通 AI 贵族氏族，沿用一期 `ClanPopulationService.IsEligible`，排除玩家、叛军、强盗、小派系、雇佣兵等 |
| 周频率 | 每个原生游戏周一次，倾向 100 才尝试实际分家 |
| 人口 | 成年数量 > 8；分家后主家人数不得少于分家；完整家庭子树 |
| 家庭 | 配偶和未成年子女不被人为拆散；允许已故支系根，不迁移死者，不强制迁回其他 Clan 成员；保留婚姻及血缘 |
| 主家 | 主家领袖及主要继承人保留；主家 Clan 本身不销毁 |
| 战争状态 | 待迁移者不得被俘，相关部队不得在战斗/围城；拟授予封地被围攻则本次不分家 |
| 任职 | 正在领兵或担任总督不构成拒绝理由，相关处理属于执行行为 |
| 军事 | 先迁移非野战部队领袖，再迁移领袖；复用联姻迁移和原生部队生命周期；不跨 Clan 转移部队 |
| 封地 | 可有地/无地；有地加入原王国并用 ByGift 授地，不投票；不检查任何兵源绑定 |
| 氏族身份 | 新唯一 ID、原文化、本文化未使用的 Clan 名称和旗帜图标、正常贵族 |
| 金币 | 主家现有金币划拨，上限 150000，不能凭空增加；创始人原财产保留 |
| 关系 | 初始主家/分家关系目标 100，只初始化一次，不永久锁定 |
| 谱系 | 复用一期直接父 Clan 记录，历史永久保留 |
| 无地 | 独立无地贵族交现有 ModifiedDiplomacy 保护及自动投靠机制 |
| 失败/等待 | 无合格方案不改世界，下周再评估；成功时双方倾向归零；无准备期 |

### 2.2 尚未逐项确认的建议默认规则（本文件的明确设计假设）

集中在 `ClanDevelopmentRules` 或现有纯 Model 中实现，不新增 XML/MCM 配置系统。若之后用户修改规则，只改对应决策点。

| 项目 | 建议默认值及理由 |
|---|---|
| 支系最低规模 | 至少 2 成年、3 存活总成员；主家至少 3 成年、4 存活总成员；避免单人氏族和过小主家 |
| 双重人口约束 | 主家剩余成年数 >= 分家成年数，并且主家剩余总人数 >= 分家总人数；相等允许 |
| 候选支系排序 | 成年数使主家尽可能接近 8，先最小化 `abs(remainingAdults-8)`；同分优先较大完整支系，再按根 Hero.StringId ordinal；不为凑数截断家庭 |
| 主要继承人 | 原生 `Clan.GetHeirApparents()` 中分数最高的有效候选；同分 ID ordinal；无有效候选则只保护领袖，不伪造继承人 |
| 创始领袖 | 合格活成年贵族，优先在世且合格的支系根，否则优先最接近根的后代，再按原生继承评分/年龄及 ID 稳定排序；配偶仅在缺少合格血缘候选时考虑；不因领兵扣除资格 |
| 创始人状态 | 必须有效成年、未俘、非 Disabled/NotSpawned、未标记死亡；优先 Active，缺少合格人选跳过；不对其他全体成员强制 Active |
| 初始等级 | 活动 ClanTierModel 的 CompanionToLordClanStartingTier（默认 2），以本体 API 设置相应最低声望；不扣主家声望，不复制主家高等级 |
| 初始影响力 | 0，不划拨主家影响力 |
| 土地意愿 | 主家属于有效王国且拥有至少 2 座城镇/城堡时分出 1 座；其他情况无地分家。保证主家至少保留 1 座；独立主家不授地（不改变其王国身份） |
| 封地排序 | 城堡优先于城镇；同类按繁荣度升序、ID ordinal；不看部队/兵源/驻军；先选定，再检查是否被围攻，不通过时本次暂缓，不换成无地分家 |
| 金币 | `min(150000, floor(max(0, parentGold) * branchAdults / totalAdults / 2))`，使用宽数值避免溢出；按实际执行时可用金上限截断，不另加最低资金条件 |
| 冷却 | 不新增成功/失败冷却字段；倾向归零与每周一次已形成自然节奏，避免无需求的存档扩展 |
| 名称/旗帜耗尽 | 使用现存未灭亡同文化氏族占用集合；已灭亡可释放显示名称/图标，但 Clan ID 永不复用；无可用项则暂缓，不随机跨文化或重复 |
| 关系精度 | 全部实际参与原生关系加权的跨氏族 Hero 对设 100；如出现 99 的浮点边界，按 §10 的狭义修正实现，不能宣称原生领袖关系 100 即 Clan 关系 100 |

## 3. 施工前应核查的真实源码

只核查相关链路，缺少的反编译类型可使用当前安装的真实 DLL 检查。`code/` 是参考，不是 runtime patch 目标。

| 文件/接口 | 必须核查的事实 |
|---|---|
| `code/Hero.cs` | Clan setter、Father/Mother/Children/Spouse/ExSpouses；`SetPartyBelongedTo` 会在当前领袖退出时清除领袖；`ChangeState` 是生命周期而非任职开关 |
| `code/MarriageAction.cs:45-88` | `HandleClanChangeAfterMarriageForHero` 的准确顺序；只复用 Clan 迁移语义，不调用完整婚姻 Action |
| `code/DisbandPartyCampaignBehavior.cs:81-122` | 非玩家部队 `MemberRoster.Count >= 10` 时尝试从原 Clan 找接任者；注意是 roster 条目数；找不到则本体正常解散 |
| `code/MobileParty.cs`、`PartyComponent.cs`、`LordPartyComponent.cs`、`TroopRoster.cs` | 原生领袖变更和成员移除事件，不直接写内部字段 |
| `code/DefaultMarriageModel.cs` | 正常婚姻候选排除 MapEvent 和 Army；分家业务不机械复制婚姻年龄、性别、单身限制 |
| `code/Clan.cs:1074,1314,1765,1799` | CreateClan 会立即注册；SetLeader 会迁移 leader.Clan；参考原生叛军/同伴升贵族初始化，不能直接调用专用创建函数 |
| `code/Clan.cs:1727`、`DefaultClanTierModel.cs` | `AddRenown` 可触发原生等级重算；`GetRequiredRenownForTier`、默认同伴等级 2 |
| `code/CultureObject.cs`、`NameGenerator`、`Banner` | `ClanNameList`、`PossibleClanBannerIconsIDs`；旗帜实际图标读法与颜色一致性 |
| `code/ChangeKingdomAction.cs` | `ApplyByJoinToKingdom` 原生入国事件与旗帜改色 |
| `code/ChangeOwnerOfSettlementAction.cs` | `ApplyByGift` 不走 openToClaim；原生移除总督，更新附属村庄；核查实际 MOD listener 是否尊重标志 |
| `code/GiveGoldAction.cs` | 从主家领袖账户支付，接收者新领袖，不额外覆盖私人财产 |
| `code/FactionManager.cs:228-282`、`Hero.SetPersonalRelation` | Clan 关系是原生加权并截断，分母初始 1e-5；个人关系直接 setter 不发常规 ChangeRelationAction 的领袖映射事件 |
| ModifiedArmy `PartySettlementBindingBehavior`、`FiefPartyManager`、财政 Behavior | 所有权变更引发解绑、原生兵源结算、财政刷新；不增加对 Army 的写入口 |
| ModifiedPolitics `Governor`、`HeroOffices`、`PoliticalBloc`、`SettlementAllocation` | 关注 Clan/Hero/封地/领袖变更事件、投票及任职合法性；只核查实际注册的路径 |
| ModifiedDiplomacy `Clans/ExiledClanPolicy`、`ClanDiscontinuationPatch`、`ExiledClanRealignmentBehavior` | 无地保护与每日投靠入口；不新增跨模块依赖 |

若需要补充 `CampaignObjectManager`、`TeleportHeroAction` 等类型，仅为理解真实初始化和原生事件，不以此为理由另写部队接任系统。

## 4. 目录和职责

建议新增以下类（按当前目录命名与已有职责合并，不强制多造包装类）：

```text
ClanDevelopment/
  Behaviors/ClanDevelopmentBehavior.cs                 # 已有，周结算/存档唯一所有者
  Domain/ClanDevelopmentRules.cs                       # 已有，增加集中决策参数
  Domain/ClanSplitCandidate.cs                         # 运行时只读候选家庭
  Domain/ClanSplitPlan.cs                              # 单次调用内临时方案，不序列化
  Models/ClanSplitSelectionModel.cs                    # 人口约束、排序、资产分配纯规则
  Services/ClanFamilyBranchService.cs                  # 家庭树识别，不写 native 对象
  Services/ClanSplitPlanner.cs                        # 只读准备、前置条件、最终检查
  Services/ClanSplitExecutor.cs                       # 唯一执行入口、顺序与结果
  Services/ClanMemberTransferService.cs                # 本体联姻式成员迁移
  Services/ClanCreationService.cs                      # 原生创建初始化、资源选择
  Services/ClanSplitRelationService.cs                 # 一次性初始化关系
  Services/ClanLineageService.cs                       # 已有，复用
  Diagnostics/ClanDevelopmentDiagnostics.cs            # 已有，扩展本地化日志
  Patches/...                                         # 仅 §10 必要狭义关系精度修正；不做军事补丁
  Persistence/ClanDevelopmentSaveDefiner.cs           # 保持原样，除非明确需要且用户同意迁移
```

`ClanSplitPlan` 只是本次同步执行中的只读数据，允许使用临时对象引用；不保存、不加入 Behavior 长期字典、不跨游戏日。含 Parent、BranchRoot、FoundingLeader、待迁移集合、主家保留集合、拟授予封地（可空）、文化资源、拟划拨金、人口快照。不得把它做成状态机。若有重入保护，仅限当前 Campaign/当前调用栈，使用 `try/finally` 释放执行标记，不冻结域、不修改 HeroState。

## 5. 每周入口与倾向结算

一期公式保持：

```text
A = 存活成年贵族数；F = 城镇和城堡总数
A <= 8: delta = -10
A > 8: delta = max(2, 2*(A-8)+6-2*F)
next = clamp(previous + delta, 0, 100)
```

保留现有 `WeeklyTickEvent` 与 `_lastProcessedWeek`。周索引取活动 CampaignStartTime 和 DaysInWeek，不补算历史、不按现实周结算。推荐从当前周快照得到候选 ID，在正常安全的主线程 Tick（如果周回调已安全则直接执行；如原生枚举尚在迭代则本帧或下一个安全 Tick 处理临时 ID，绝不持久化或形成准备期）完成：

1. 更新本周每个现有 eligible Clan 的倾向，保持原有 sparse zero 语义。复制列表，按稳定 ID 顺序或保持现有遍历顺序并保证测试可重现。
2. 仅倾向达到 100 且当前 A>8 的 Clan 尝试实际分家；已经是 100 也必须重试，不只处理从 99 到 100 的转换。
3. 只读构造候选并最终校验。一周内每个主家最多执行一次，不在同周失败后切换到另一份已部分执行的方案。新 Clan 本周不重复结算；如同周其他 Clan 的状态被事件改变，重新获取其实际输入。
4. 完整成功后清除主家和新 Clan 的倾向项（默认0）。临时不满足条件时保留计算结果，若下周人口 <=8 仍按原公式衰减，不能把 100 变成永不下降的锁。
5. 不修改系统级过滤或其它 AI 日常决策；业务全图生效。

## 6. 家庭支系识别

### 6.1 数据口径

复用一期人口服务的成年判定和贵族身份口径。成年人使用 `Campaign.Current.Models.AgeModel.HeroComesOfAge`；`IsAlive` 并不等价 Active。历史死者可以参与树遍历。非贵族同伴、模板、其他氏族的活成员不得计入拟迁移成员。与一期生育/人口统计无关的家族数据不另存一份。

### 6.2 候选根和家庭闭包

- 从主家实际存活贵族沿 Father/Mother 向上收集血缘根候选（包括已死祖辈），再以 Children 向下构造支系；通过访问集合防循环和重复引用。只在确有主家存活后裔的分支上继续。主家领袖、原生主要继承人若落入支系，则该候选不合格，不能将他们从集合剔除后继续迁移。
- 遍历后代时，收集仍属于主家的存活真实贵族；已故节点仅用于谱系；他族活成员只作边界/关系校验，不加入迁移集合，不因分家强制改归属。
- 将支系成员仍属主家的当前配偶加入迁移；配偶的父母、兄弟姐妹等不因此加入。夫妻的仍属主家未成年子女必须一起迁移。对已故根/后代，历史配偶只在确有原婚姻关联、仍属主家、没有与支系之外成员再婚且不破坏当前家庭时纳入；不能把全部 ExSpouses 当作当前配偶。
- 对当前配偶在其他氏族、子女与保留方存在关系等异常，不能把现存跨 Clan 婚姻作为可擅自修改的对象。若分家新造成夫妻或未成年与应同行父母分离，拒绝该候选。保持既有跨 Clan 归属不变；对未成年子女同时关联两个活的主家父母，要求两人一同迁移或都保留。
- 不遍历配偶整个娘家，不通过婚姻把整个主家闭包拉进分家。对再婚形成的复杂家庭，如果闭包触及保留方领袖、继承人或不满足人口约束，整支拒绝。禁止随意删除成员。
- 候选集合以排序后的 Hero ID 集合去重；多个祖先导出相同集合，按最接近该支系的合法血缘根（树距离、ID 稳定排序）保留一个，不能因多条父母边反复统计。

### 6.3 人口约束与领袖

计算 Aparent、Nparent、Abranch、Nbranch；要求 `Aparent-Abranch >= Abranch`、`Nparent-Nbranch >= Nbranch`，并满足 §2.2 的最小规模。只迁移有效主家成员。死亡、婚姻、生育等在规划与执行之间改变时，重新计算完整集合或本次放弃，绝不使用陈旧缓存。创始人必须属于该集合。优先血缘根或后代，允许总督/部队领袖担任，不将军事职务作为排序或资格中的硬拒绝条件。对 `GetHeirApparents` 及活动模型适配失败，记录具体错误，不硬造主家继承人或创始人。

## 7. 只读前置检查及方案选择

前置检查不调用任何 Action，不解除职务、不动倾向（周公式自身写入除外）、不创建 Clan、不修改 HeroState。

| 检查 | 行为 |
|---|---|
| 主家 | 仍 eligible、存活，ID 有效，领袖有效，倾向100，成年>8 |
| 家庭 | 所有迁移成员仍属于主家，存活；完整性、人口和继承保护通过 |
| 俘虏 | 任一迁移成员 `IsPrisoner` 或实际俘虏引用非空，拒绝该支系；不主动释放 |
| 战斗 | 任一迁移成员关联部队 `MapEvent != null`、正在围城或处于相关受围攻战斗，拒绝该支系；核查 Army 的关联事件而非简单把 `Army != null` 等同于战斗 |
| 旅行 | 本体存在尚未完成且与迁移冲突的任职任务时，安全处理用本体接口；若无法确认不会产生跨 Clan 错误引用，本次暂缓，不新建准备期 |
| 创始人 | 有效成年；可以担任总督或领兵，不要求提前卸任 |
| 封地 | 拟授予的城镇/城堡仍归主家，原王国有效；被围攻必须本次暂缓；正在进行归属投票/所有权未定的封地不授予（建议保护规则） |
| 资源 | 文化名、旗帜图标、唯一 ID、有效家乡、可用的原生 API；资源用尽本次暂缓 |
| 财务 | 只计算上限和实际可用金额，无额外固定最低金币门槛 |

**明确不检查：** 现有总督、现有野战部队领袖职务、是否有部队接任候选、封地绑定/预留/封建兵服役/驻军、怀孕。不是因为部队没有接任者就放弃分家；不是因为封地已绑定部队就不选它。 

候选按 §2.2 排序，只读筛掉不合格家庭。选定土地后若 `IsUnderSiege` 为真，本次分家整体停止；不要通过临时取消赠地或改选另一座规避用户规则。可记录土地选择原因，但不得去读 ModifiedArmy 的绑定状态来影响决策。实际写入前再核对最新 Clan、Hero、fief 和战斗状态。

## 8. 新 Clan 创建与 Hero 迁移

### 8.1 初始化与原生事件

`Clan.CreateClan(stringID)` 会通过 CampaignObjectManager 注册新对象。新 ID 建议基于 `mp_branch_<parentId>_<序号>`；预先排除当前 Clan 和全部历史谱系 child/parent ID，验证本体最终分配的 ID，不能复用已灭亡历史 ID。名称使用文化库 TextObject，比较本体可稳定取得的名称 token/文本（避免语言切换造成重复；有重复显示的情况也去重）；图标比较真实 banner icon ID 而非旗帜颜色。优先 ordinal 稳定选择；颜色采用文化/主家的原生合法颜色组合，入国后允许原生按王国改色。不得复制完全相同的旗帜图标。

参考 `Clan.CreateSettlementRebelClan` 和 `CreateCompanionToLordClan` 的真实初始化顺序：`ChangeClanName`、Culture、Banner、颜色字段、HomeSettlement/InitialHomeSettlement、SetLeader、Tier/Renown、IsNoble、CalculateMidSettlement、原生 `OnClanCreated`。只借鉴，不调用这两个专用方法以免产生叛军、玩家或强制授地副作用。未赋值字段的必要默认值按真实 ctor/原生创建链检查，不凭空制造王国、外交关系、Influence 或 Gold。

建议起始声望通过活动 `ClanTierModel.GetRequiredRenownForTier` 与 `Clan.AddRenown(value, false)` 等原生公开入口设置，验证实际 Tier；不得仅赋 `Renown` 后假设 Tier 自动同步。新 Clan 必须使用正常贵族标识；初始 Influence=0。独立分家的初始家乡可使用主家有效 HomeSettlement/InitialHomeSettlement，本体模型重新选择；有地分家以拟赠封地为候选，授地完成后重新调用家乡计算。核查创建事件的 bool 参数语义及所有已加载 MOD 的监听器，不误标玩家升贵族。

`Clan.SetLeader(hero)` 内部会写 `hero.Clan = this`，因此不能先 SetLeader 再处理该 Hero 在原主家中的职责。执行器必须把创始人当成正常待迁移成员处理，保留真实旧 Clan 引用；创始人转移时通过原生 SetLeader 完成或在其迁移后立即调用（若实际调用链允许）。在任何事件可能观察新 Clan 时，确保必要身份、名称、文化及家乡已可用。`OnClanCreated` 只在初始化和必要成员就绪后触发一次，入国/赠地事件严格使用原生 Action，最终事件位置以实际 native listener 契约为准。

### 8.2 批量迁移：先非领袖，后领袖

固定本次完整待迁移集合。按迁移前的实际 `PartyBelongedTo.LeaderHero == hero`（并考虑 LordPartyComponent.Owner）划分，第一组为非野战部队领袖，第二组为野战部队领袖。第一组中包含总督、空闲成年、未成年、在其他部队但非领袖的 Hero 等；每组稳定排序，不因一条事件临时改变集合而误选回原成员。优先在组内先处理创始人（前提是不违反组间顺序）。

原生 SetLeader 隐式迁移与组间顺序必须兼容：若创始人在第二组，先安全迁移第一组，之后再完成创始人任命；施工时核查第一组 HeroChangedClan 回调是否允许新 Clan 处于短暂的未设 Leader 状态。若 native listener 不允许该中间态，应采用经过核实的原生初始化方式解决，不先把带兵创始人移走而留下其他活跃待迁移候选；不使用伪造临时领袖、强制 Disabled 或自定义候选补丁。此为重要实机门禁，确有 API 阻碍要具体报告，不能宣称已通过。

处理完第一组后，断言其所有成员已不在主家。处理第二组的每名领袖时，尚未处理的其他待迁移领袖仍有自身部队，因此不符合原生接任候选 `PartyBelongedTo == null`；已处理成员已归新 Clan。这样本体正常情况下只会选择主家保留成员，不用额外 Patch。每次原生 Action 后检查是否出现异常重入/他者部队关系改变；若剩余待迁移领袖已失去部队等导致候选隔离失效，不能假装顺序保证仍成立，应先处理当前已不领兵的待迁移成员并核实，避免调用下一次接任时暴露这些人。只处理本次实际状态，不启动跨日任务。

### 8.3 单个 Hero 的本体联姻式迁移

严格参考当前 `MarriageAction.HandleClanChangeAfterMarriageForHero`，实现专用迁移 Service，不调用 `MarriageAction.Apply`，不产生婚姻事件、配偶变化、求爱状态或结婚关系奖励。

原生参考调用链（简化示意，不直接作为可编译代码粘贴）：

```csharp
Clan oldClan = hero.Clan;
if (hero.GovernorOf != null)
    ChangeGovernorAction.RemoveGovernorOf(hero);

MobileParty oldParty = hero.PartyBelongedTo;
if (oldParty != null)
{
    // 按本体实际语义处理跨 faction 的军团/敌对关系；
    // 不自行重写 Army 系统，不额外强制解散军团。
    bool wasLeader = oldParty.LeaderHero == hero;
    oldParty.MemberRoster.RemoveTroop(hero.CharacterObject, 1, default, 0);
    MakeHeroFugitiveAction.Apply(hero, false);
    if (wasLeader && oldParty.IsLordParty)
        DisbandPartyAction.StartDisband(oldParty); // 原生生命周期入口，仅一次
}
// 创始人通过适当的原生 SetLeader 路径，其他成员使用：
hero.Clan = newClan;
```

准确行为要求：

- 对非领兵且无部队者，不额外设 Fugitive/Active，不修改生命周期状态；未成年、已孕、Fugitive、Released 等按自身状态迁移。原生 Action 必然造成的状态变化允许，不是全局手工更改。
- 不修改 roster 里的普通士兵、伤兵、装备、船只、物品、金钱、俘虏或服务记录。不迁移 oldParty，不改 `ActualClan`。使用 native RemoveTroop 自动同步 Hero.PartyBelongedTo、领袖、部队角色等；禁止直接写内部字段。
- 原生联姻跨国时若原部队是 Army 领袖，可能调用 `DisbandArmyAction.ApplyByUnknownReason`，普通军团成员则离开军团，且调用 `FactionHelper.FinishAllRelatedHostileActionsOfNobleToFaction`。针对分家比较**最终政治归属**（有地分家最终同王国、无地分家独立），避免因新 Clan 初始化时 Kingdom 暂时为 null 误走跨国逻辑；按原生语义必要时处理，不新增额外军团操作。原生婚姻模型对在 Army 中的 Hero 有筛选限制，分家不据此无条件排除所有军团成员；需核查实际 Army 领袖退出及大元帅事件，不把“非战斗”当作已通过所有引用安全测试。
- 本体已支持非玩家部队自动接任：`DisbandPartyCampaignBehavior.OnPartyDisbandStarted` 对 AI 且 `MemberRoster.Count >= 10` 寻找空闲 active Hero，调用 `TeleportHeroAction.ApplyDelayedTeleportToPartyAsPartyLeader`；其余走原生等待解散。本期不绕过原生阈值，不安排额外接任，不要求接任实际完成才分家，不阻止自然解散。不得将本体 `Count` 误解为 `TotalManCount`。
- 无论后续接任是否发生，已迁移 Hero 必须不再是原部队领袖/所有者的有效职责承担者；原生在无领袖期间可能保留旧 Owner 引用用于生命周期处理，这是需要结合真实 native 语义验证的临时引用，不应直接写 Owner 破坏原生接任。必须确认不会把 oldParty 视为新 Clan 的资源或错误使用新 Clan 金币。
- 解除总督参考本体 Action。已有 GovernorTravelService 能识别延迟任职，发生冲突时用实际原生支持的取消/完成路径，不直接清旅行字段。与王国官职有关的现有资格由其模块处理，不全量清除所有官职、不额外更改官职政策。
- 最后更新主家、新 Clan 全体 Hero 的 `UpdateHomeSettlement()`，复用 `ConsiderAndUpdateHomeSettlement`，避免逐人迁移重复全量刷新造成过多事件（在确保 listener 契约的前提下批量刷新）。

## 9. 资产分配及外交

### 9.1 有地分家

通过 `ChangeKingdomAction.ApplyByJoinToKingdom(newClan, parentKingdom, ...)` 加入原王国，再 `ChangeOwnerOfSettlementAction.ApplyByGift(settlement, newClan.Leader)`。不调用 Siege、LeaveFaction 等会触发 openToClaim 的路径，不新建 SettlementClaimantDecision，不手动移除别人的投票。实际 native API 签名和通知参数以 DLL 为准。授地前再次确认所有权和 `IsUnderSiege == false`；若原生 ByGift 已处理现任总督，无需重复解除。附属村庄、驻军及封地所有权变更通知交本体，正常事件应只触发一次。

ModifiedArmy 现有监听会进行绑定重校验、失地兵源服役结算、财政调整；无绑定部队可继续存续。直接使用其既有机制，不查询绑定作为决策条件、不重复结算。确认 ByGift 后不存在归属投票；若发现现有 ModifiedPolitics listener 无视 openToClaim，只针对本期触发的错误路径按真实因果修复本模块，不修改其他正常分封规则。

### 9.2 无地分家

保持 `newClan.Kingdom == null`、无封地、正常贵族、非雇佣兵、非叛军、非小派系。使用本体正常的 `LastFactionChangeTime` 语义（核查创建/入国接口的默认值，不为控制投靠时间发明冷却）。既有 ModifiedDiplomacy `ExiledClanPolicy` 负责识别、保护，Realignment Behavior 负责投靠；不主动指定新王国，不额外实现保护，不引用 ModifiedDiplomacy DLL。若用户未安装该模块，本期不承诺无地保护；验收须区分模块启用/禁用环境。

### 9.3 金币

主家资金来自 `parent.Leader.Gold`（Clan.Gold 由领袖账户提供），通过 `GiveGoldAction.ApplyBetweenCharacters` 转入新领袖。金额按 §2.2 及执行时真实可用金计算，0 时不调用 Action。不得直接给新 Clan 写一笔同时又从主家支付；不扣新领袖既有个人金币。记录 before/after 实际金额和本体 Action 的返回或观察结果，验证主家减少量、新领袖增加量均与实际划拨一致。不迁移粮食、影响力、声望或其他成员私产。

## 10. 主家和分家初始关系 100

本体 `FactionManager.GetRelationBetweenClans` 不是独立 Clan 关系字段：遍历双方 AliveLords，年龄严格大于当前成年年龄，依据领袖/配偶身份和领袖对加权后取整数；分母初始 `1E-05f`。`ChangeRelationAction` 的有效关系重映射可能将跨氏族操作指向双方领袖。因此只设置两个领袖为 100 不满足目标。

### 10.1 一次性原生关系写入

迁移完成并确认双方真实成员后，对双方所有成年存活贵族对（包括刚好成年者，为避免边界跨日变动；原生当下只读取严格大于成年者）通过 `Hero.SetPersonalRelation(other, 100)` 或经过核实的等价原生基础关系写入，按无序 Hero 对去重。该公开 setter 走 CharacterRelationManager，不能使用直接私有字段写入。仅初始化主家与这次新 Clan 的跨成员关系，不影响双方内部或其他 Clan。按本体活动 DiplomacyModel 最大关系限制核查是否允许 100；不修改全局上限。不要额外发出虚假的婚姻关系或政治集团事件；原生个人 setter 是否触发关系通知以实际实现为准。

**设计影响：** 这会一次性覆盖这些跨成员原有个人关系，而不仅是领袖关系；是为实现 Clan 初始关系 100 的建议实现，不能掩盖其影响。不增加持久化关系账本或日常重设。

### 10.2 精确 100 的浮点边界（建议默认技术方案）

先调用原生 `GetRelationBetweenClans` 观察实际结果，可能得到 99（即使所有参与加权的基础关系都是 100）。不能写 101 绕过原生上限，也不能修改全局加权公式或无条件将谱系 Clan 关系设 100。

若验收确认存在该边界，采用**极窄的返回值规范化**作为建议默认：在 `FactionManager.GetRelationBetweenClans` 的 Harmony Postfix 中，仅针对一期谱系已知的直接父子 Clan 对，原结果为 99、且双方至少有一组实际参与原生加权的 Hero 对、所有这些基础关系均等于 100 时返回 100；其余情况原样返回（含无谱系、远亲、任一基础关系低于100、其他返回值）。判定成员口径必须与当前 native 方法一致，不能直接读取缓存的旧列表。谱系服务未就绪或目标方法不匹配时保留原结果并输出一次明确诊断。

这是精度修正，不是关系锁定：任一参与的关系真实下降即恢复正常加权计算，不持续写个人关系、不增加政治规则。只有当 §10.1 实测原生确实返回99时才新增该最小补丁；如果当前 DLL 已修复则不做 Patch。完成谱系登记之后再执行最终显示值检查。若用户不接受上述个人关系覆盖/窄修正，保留问题说明待确定，不宣称精确100已实现。测试必须覆盖非谱系99不受影响、谱系关系下降不被锁100、正反顺序一致。

## 11. 谱系、倾向与存档

复用 `ClanLineageData` 四字段：ParentClanId、BranchRootHeroId、FoundingLeaderHeroId、FoundedTime；child StringId 为唯一 dictionary key。调用 Behavior 所有的 `ClanLineageService.TryRegisterLineage` 现有内部受控入口；不在通用 OnClanCreated 上自动登记本体叛军等其他氏族。仅为本期确实完成的分家登记一次，保留历史死者根/旧主家，禁止覆盖父关系、循环及历史 ID 冲突。

保持以下现有键与 SaveDefiner（核对当前源码实际值）：

```text
ModifiedPolitics.ClanDevelopment.SplitTendencies.v1
ModifiedPolitics.ClanDevelopment.Lineages.v1
ModifiedPolitics.ClanDevelopment.LastProcessedWeek.v1
ClanDevelopmentSaveDefiner base ID: 2026121202; ClanLineageData class ID: 1
```

不新增 pendingPlan、pendingHero、cooldown、protection、operation journal 等持久化数据。旧档首次加载不补建谱系或历史分家；已有合法谱系继续查询。成功后双方倾向 sparse remove，下一周正常开始计算；同周加载不重复执行。日志不可作为业务账本。无其他模块存档变更。

## 12. 执行顺序与异常边界

正常执行（原生事件的确切位置应与当前 DLL 契约一致）：

1. 在安全 Tick 获取最新候选并完成所有只读前置校验；生成临时方案。检查谱系 ID、原生创建接口和资产写入前提。
2. 开始单次执行，记录主家成员/资金/封地实际 before 值和诊断阶段。按 §8 初始化新 Clan，并先非领袖后领袖迁移；创始人 SetLeader 与迁移顺序协调。
3. 确认创建完整、人员归属及主家人口符合要求；原生 ClanCreated 事件在必要身份完整后触发一次；有地分家按原生入国及赠地链执行。
4. 从主家支付金币一次；一次性初始化个人关系；更新家乡和必要 faction 派生数据（用 native/现有 listener，非自建缓存）。
5. 检查最终归属、领袖、文化、名称、旗帜、封地、金币、主家人口；通过现有谱系服务登记。关系精确100检查在谱系可用后完成；若失败，不报完全成功。
6. 成功时清除双方倾向，记录一次成功日志；退出本次执行标记。此后本体原生异步部队接任/自然解散继续，不等待它作为成功门槛。

### 12.1 错误处理禁止项

`Clan.CreateClan` 已经写入世界，Hero.Clan、GiveGold、封地 Action 都可能触发同步回调，无法声称原子事务。按照 AGENTS.md：不默认引入 rollback、compensation、domain-freeze，不通过 DestroyClanAction 清理半成品（会有删除 Hero 等副作用），不把失败的分家当未发生直接重试，也不靠人工补发士兵/金币恢复。

前置失败必须无世界写入。执行期异常记录当前阶段、已发生的真实结果及对象上下文，本次调用停止，不在同一次周处理里再次创建/赠地/支付，不吞异常并报成功。保持已经合法发生的本体修改，不增加跨日恢复状态机。若发现部分执行可能导致以后重复支付/重复建 Clan 或不完整谱系，列出触发点、已写对象、数据风险及可选处理，遵循根 AGENTS 先由用户确认专门恢复策略；不要自行冻结整个氏族/领域或引入持久化任务。此项是关键风险门禁，不应把尚无恢复设计冒充生产级事务保证。

## 13. 日志与本地化

沿用 `ClanDevelopmentDiagnostics` 和 `ModLogger`，C# 英文基文本 + TextObject 键 + `modifiedpolitics-zho-CN.xml` 中文翻译，日志类别 `[氏族分家]`（4个汉字），更新原“一期未启用实际分家”阈值日志。默认逐实体日志仅玩家所在王国；分家独立后仍按操作开始时主家的王国判定，避免主家在玩家王国内却因新 Clan 无王国漏日志。全图正常运行不受日志过滤影响；无王国时抑制逐实体日志；系统级兼容问题按生命周期一次。不要输出人口周报或每个 Hero 的高频日志。

| 事件 | 建议等级 | 字段 |
|---|---|---|
| 倾向首次到100 | Info | 原王国、主家、成年/未成年、封地、倾向 |
| 分家计划拒绝 | Debug/Info，按 Clan + reason 去重 | 命名主家、原因、候选数量、必要人口/封地信息 |
| 执行开始 | Debug/Info | 主家、支系根、创始人、人数、拟授封地或无地 |
| 原生领兵迁移 | Debug，按操作聚合 | 原领袖/部队名称、native lifecycle 已触发；不提前宣称接任成功 |
| 分家成功 | Notice/Info | 主家/分家、创始人、迁移人数、两方剩余人口、土地、实际金币、最终关系、谱系 |
| 部分失败/异常 | Error | 阶段、原主家与新 Clan 名称/ID、已迁移数量、实际土地/资金、具体异常；不冒充成功 |

原因码建议：NoEligibleBranch、ProtectedHeir、FamilyClosureConflict、PopulationImbalance、MemberPrisoner、MemberBattle、ConflictingTravel、FiefUnderSiege、FiefOwnershipChanged、ClanNameExhausted、BannerIconExhausted、NativeCreationFailed、MemberTransferFailed、GiftFailed、GoldTransferFailed、LineageRegistrationFailed、RelationInitializationIncomplete。稳定英文 code，玩家可见理由本地化。正常等待不反复 warn；恢复可重新记录后续不同状态。不要用内部 StringId 作首要人类身份。

成功示例（仅模板，不是实测）：

```text
[氏族分家] 瓦兰迪亚 / 德伊·莫尔孔：分家完成，新氏族=德伊·阿尔蒙，创始人=阿尔蒙，迁移成年=3，迁移总人数=5，主家剩余成年=6，主家剩余总人数=8，授予封地=塔利维尔堡，划拨金币=120000，关系=100。
```

## 14. 施工阶段（同一次任务完成，分阶段验证）

| 阶段 | 施工内容 | 退出检查 |
|---|---|---|
| P0 | 根规则、HEAD、实际源码/API、事件和保存链路 | 记录影响范围和关键 native 写入顺序；确认缺少 API 的真实证据 |
| P1 | 支系识别、候选选择、人口约束、只读 Plan | 合成家庭测试与真实模型边界测试通过，不改世界 |
| P2 | native 创建/迁移 Service、组间顺序、封地/金币 | 编译，核查 native 调用和回调；无部队迁移、无准备期 |
| P3 | 接入周 Behavior、关系及谱系、日志 | 倾向和谱系兼容，实际入口唯一；翻译 XML 合法 |
| P4 | 回归、构建、测试、最终 diff | 实测 PASS/FAIL/BLOCKED；未授权不部署/提交/推送 |

不得仅交付未接入运行时的服务或测试样板。阶段分解是同一次施工内部组织，不要求用户对常规编辑重复确认。若触发 AGENTS 的具体重大风险门禁，明确标记阻碍和需要确认的部分，其余独立工作继续完成。

## 15. 验收测试矩阵

现有 `ModifiedPolitics/tests/ClanDevelopmentAcceptance.md` 和一期测试继续运行。新增二期测试文件及生产 API 反射/纯模型测试；不复制公式到测试后声称测试的是生产代码。实机测试需真实 Campaign/存档和事件数据，禁止伪造日志或声称本地 mock 已覆盖本体 Action。

### 15.1 纯规则与家庭树（自动化）

| ID | 场景 | 预期 |
|---|---|---|
| F01 | A=8/9、不同 F、倾向99/100 | 一期公式不变，100合格时每周重试，人口下降仍衰减 |
| F02 | 主家成年9、支系成年4，总人数符合 | 合格；剩余5不少于4 |
| F03 | 主家成年9、支系成年5 | 拒绝，不能拆支系凑4 |
| F04 | 成年满足、总人数分家超过主家 | 拒绝 |
| F05 | 相等人口且最小规模满足 | 允许 |
| F06 | 已故支系根、遗孀、子孙 | 正确收集；死者只作谱系节点 |
| F07 | 再婚、历史配偶、他族婚出 | 不误拉回、不拆当前家庭 |
| F08 | 配偶是主家领袖/主要继承人 | 整支拒绝，不剔除保护成员后迁移 |
| F09 | 祖先重复、双亲路径、异常环 | 去重且终止，无无限递归 |
| F10 | 多个合法支系同分 | 稳定选择，重复评估结果一致 |
| F11 | 支系有未成年、孕妇、Fugitive、Released、NotSpawned | 允许随家庭迁移；不要求全员 Active |
| F12 | 俘虏或活动战斗 | 拒绝该支系，不写世界 |
| F13 | 无合格创始人 | 拒绝，未创建 Clan |
| F14 | 资金为0、小额、大额、极大数 | 按公式非负且 <=150000、<=实际可用金 |
| F15 | 0/1/2+ 座城堡城镇、独立主家 | 依默认土地规则选择；不查询部队绑定 |
| F16 | 选中封地被围攻 | 整次暂缓，不降级无地分家 |
| F17 | 名称、旗帜用尽/历史 ID 冲突 | 暂缓或选择新合法 ID，绝不重用历史 ID |

### 15.2 本体及 MOD 集成（实际运行）

| ID | 场景 | 预期 |
|---|---|---|
| R01 | 无领兵成员的有地分家 | 创建正常贵族，家庭完整，入原王国、直接赠地、无投票 |
| R02 | 无地分家 | 新 Clan 独立，无封地；启用外交模块时被保护并按现有评分投靠 |
| R03 | 待分家总督 | 迁移时解除，非提前卸职；正常治理系统后续接管 |
| R04 | AI 野战领袖 + 空闲待分家亲属 | 亲属先迁移，本体接任候选不包含他们 |
| R05 | 两个及以上待分家部队领袖 | 逐一迁移，本体不能选中尚未迁移但仍在领兵的成员；校验实际事件后的候选变化 |
| R06 | 原生存在合格接任者，roster 满足阈值 | 原生调遣接任者，原部队仍属主家；可延迟完成 |
| R07 | 无接任者或 roster 未满足阈值 | 仍能分家；按原生自然解散路径运行，不额外创建或引导解散 |
| R08 | 创始人正在领兵且有非领袖迁移成员 | 迁移顺序、SetLeader 隐式 Clan 变化、事件时 Leader 合法性真实通过 |
| R09 | 原部队处于 Army、但非战斗 | 验证原生军团关系及元帅/官职回调，不出现跨 Clan 部队归属；活动战斗必须跳过 |
| R10 | 赠送已有绑定的封地 | 不影响分家资格；现有 ModifiedArmy 自行解绑/兵源结算；不额外改变部队 roster |
| R11 | 赠送封地的总督不属于待迁移成员 | 原生赠地解除/处理总督，不提前干预 |
| R12 | 赠地前围攻或归属变化 | 最终检查阻止操作，不临时降级无地 |
| R13 | 金币0及非0两种情况 | 金币守恒、只支付一次、新领袖既有私人金币保留 |
| R14 | Clan 关系初始化 | 对应个人关系及双方原生汇总为100，检查浮点99边界；未来真实关系下降不锁100 |
| R15 | 新档、一期旧档、已有真实谱系旧档 | 无需新开档；原保存键/ID正确，历史关系保留 |
| R16 | 分家成功保存/读档，同周再进 | 不重复分家、授地、划拨；新 Clan 可正常枚举、活动及后续产生分家倾向 |
| R17 | 多 Clan 同周分家 | 无集合修改异常，最多每原 Clan 每周一次，新 Clan 同周不处理 |
| R18 | 新氏族日常生育、婚姻、成年、死亡、继承 | 原有 ModifiedFamily 和本体生命周期正常，不设置 Disabled |
| R19 | 中文/英文、玩家无王国/在王国 | 日志可读、去重、全图业务不受过滤影响 |
| R20 | 原生 Action 或监听器抛异常 | 阶段/实写状态可查，不在本次重复创建/支付、不自动删除 Clan/补发/冻结；未解决恢复风险标 BLOCKED |
| R21 | 非谱系 Clan 与政治集团/投票回归 | 不产生额外关系重设、自动入集团或强制投票；非谱系 99 不被修正 |
| R22 | 连续多周及数年观察 | 记录分家频次、氏族数量、人口、领地和自然部队解散；不承诺未经实测的历史平衡 |

## 16. 构建及交付

在本地仓库根目录检查实际项目路径、现有测试脚本和构建约定后运行，例如：

```powershell
Set-Location D:\workspace\bannerlord
git status --short
# 路径与依赖以实际 checkout 为准
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj --no-restore -c Debug
# 执行实际存在的一期与新增二期测试脚本；解析修改后的本地化 XML
git diff --check
git diff --stat
git status --short
```

若 NuGet、游戏 DLL、Windows 实机或现有测试资源缺失，报告具体命令、错误与 BLOCKED 项；不凭空给 PASS，不擅自部署。最后提供：

- 当前 HEAD、实际修改文件、实现的候选规则及所有 §2.2 默认值是否采用。
- native 创建、迁移、接任、赠地与关系的真实调用顺序和重要事件核查结果。
- 三个一期保存键及 SaveDefiner 未变化的证据。
- 测试矩阵与实际输出，明确运行时未验证项，尤其创始人领兵、原生延迟接任、赠地解绑、非空谱系保存、关系100、部分异常。
- 明确未修改其他模块、未执行未经授权的部署、提交或推送。

**本方案编写时仅完成源码与一期设计核查，未修改仓库、未编译、未进行游戏实测。** 建议默认值集中在 §2.2；原生初始化事件顺序、关系精度和部分失败恢复为需要真实验证/风险确认的关键边界。不得将这份方案本身当作已实现的验收记录。
