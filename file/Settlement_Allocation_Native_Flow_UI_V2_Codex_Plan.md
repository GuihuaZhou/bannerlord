# ModifiedPolitics 封地分配：投票流程本体化与 UI 最小适配施工方案 V2.0

## 1. 目标与施工边界

本方案替代此前 UI Refactor V1.0。适用模块 `ModifiedPolitics/ModifiedPolitics/SettlementAllocation`。参考远端源码 HEAD `6c36fd0bb88a94b75ded6c57a7319198a3262e8e`；施工以本地最新代码、Git 状态和本方案为准，不得覆盖无关改动。

**全面接管封地分配，参考/复制本体实现，慎重直接复用。** 只接管精确类型 `SettlementClaimantDecision`；保留本体决议对象、队列、存档与底层 Action，不调用本体完整选举链。UI 的 XML 和业务相关 VM 逻辑复制到 Mod 内独立维护，不直接把原版投票 UI 作为 Mod 的业务界面。视觉布局尽可能原样保留，唯一必要的布局变化是候选人列表支持左右滚动，不限制为三个。

实测：涅维扬斯克堡进入接管队列、3 天申请、正式投票通知、打开界面才计算 AI 均已出现；13 个合法氏族、7 个申请氏族、20 张 AI 票。当前自定义 UI 按钮无反应，存在原生面板残留迹象；具体事件拦截原因尚未定位。实际裁决及结算尚未验收。不要把截图或编译成功当作结算成功证据。

用户明确的新规则：取消正式投票地图通知；普通封臣确认投票后 AI 国王立即裁决；玩家国王直接进行最终裁决，不先进行普通投票；国王弃权委托 AI 裁决。其他已定政治公式不重新设计。

### 施工前必须完成

- 读取根目录及目标目录适用的 `AGENTS.md`；记录 repo root、branch、HEAD、`git status --short`，识别无关变更。
- 检查实际依赖、源码及安装版本 UI；以当前源码为准，不以旧报告代替实现。
- 记录所有资源写入点、原生调用链、Harmony 安装及匹配、存档 ID 和 UI 注册方式。按下文阶段施工，每阶段检查 diff、编译和静态验收。不能通过的依赖门槛标记 BLOCKED，不能宣称通过。
- 不新增功能开关；若本地还残留 `SETTLEMENT_ALLOCATION_PHASE_ONE_TEST`、`EnablePhaseOneTakeover`，删除其人为启用限制，保留实际技术就绪检查。已清理则无需再改。

## 2. 本体与 Mod 的职责契约

### 2.1 允许直接复用（基础设施及明确边界的 API）

| 本体对象/API | 允许用途 |
|---|---|
| `SettlementClaimantDecision`、`Kingdom.UnresolvedDecisions`、`TriggerTime` | 唯一决议实例、待决议队列、阶段截止时间；不另造队列或存档对象 |
| `Clan`、`Kingdom`、`Settlement`、`Hero`、`CampaignTime`、`MBRandom` | 权威世界状态、游戏时间及随机源 |
| `CampaignInformationManager`、`InformationManager`、导航接口、`KingdomState` | 通知基础设施、询问框、进入王国界面；不借此运行本体封地选举 |
| `MapScreen` 的现有强制国王决议入口 | 通过精确适配 `NeedsPlayerResolution` 保留本体唤起机制，不增加每帧主动弹窗系统 |
| `ChangeOwnerOfSettlementAction.ApplyByKingDecision`、`ChangeClanInfluenceAction.Apply`、`ChangeRelationAction.ApplyRelationChangeBetweenHeroes` | 由 Mod Service 单次执行状态写入 |
| `Kingdom.RemoveDecision`、`Kingdom.OnKingdomDecisionConcluded`、`CampaignEventDispatcher` | 原有生命周期及完成/取消事件 |
| `DecisionOutcome`、`ClanAsDecisionOutcome`、`Supporter` | 仅作为结果、事件兼容载体或纯数据；不得借它们构造原生选举 |
| `GetInfluenceCostOfSupport`、`GetInfluenceCost` | 保留现有特长折扣和费用契约；施工先核对其实际调用链，无选举执行副作用才允许直接调用 |
| `TextObject`、`GameTexts`、图像标识 VM、Hint、百科链接 | 基础显示/本地化、只读数据 |
| Gauntlet 基础布局、Brush、Sprite、纹理、通用控件 | 引用游戏资源，不复制资源文件；专用控件仅在确认不耦合本体选举对象后允许直接复用 |

`DecisionSupporterVM` 等只读辅助 VM 亦须核查后再复用。保留 `KingdomDecision.IsAllowed/IsKingsVoteAllowed/OnShowDecision` 等已有必要条件或接口时，必须核对其具体实现和副作用，不能因为方法名字像基础设施就默认放行。对于仅返回本地化文本的原生决议标题/描述方法，可以作为显示 API 使用，前提是不触发选举构造或状态写入。

### 2.2 复制或参考本体，由 Mod 独立维护

| 本体源码 | Mod 落点/范围 |
|---|---|
| `code/KingdomElection.cs` | Coordinator、Model、Service：参考生命周期、裁决及结算次序，不实例化原生选举 |
| `code/DecisionItemBaseVM.cs` | `SettlementElectionVM`：复制选择、确认、费用/关系预览、阶段、结果展示及事件解绑等相关逻辑 |
| `code/DecisionOptionVM.cs` | `SettlementElectionOptionVM`：复制候选项、支持者、弃权项、档位、选中状态与提示绑定 |
| `code/SettlementDecisionItemVM.cs` | Mod 左侧定居点信息 VM（或整合进现有 VM）：复制只读展示及提示数据 |
| `code/KingdomDecisionsVM.cs` | 参考提醒、已查看/延后、打开、完成与下一决议的交互；Harmony 仅做必要入口路由 |
| `code/KingdomDecisionPopupWidget.cs` | 审核视觉状态/动画/FinalDone 触发契约；无业务耦合可使用，否则复制必要控件代码后适配 |
| `DecisionSupportStrengthListPanel`、`KingdomDecisionOptionWidget`、`DecisionSupporterGridWidget` | 审核绑定、导航、点击事件及是否依赖原生选举；若不具备独立契约，复制并适配，不强行直接复用 |
| 原生三个 XML（见第 6 节） | 全部复制到 Mod 独立命名，保留原版外观，修改必要绑定和横向滚动 |

不要机械复制整个王国管理界面、无关战争/政策业务或所有原生 VM。应复制封地投票所需的完整 UI 子树和相关实现，放入现有 domain-first 结构。

### 2.3 核心封地业务方法的隔离

当前远端代码仍直接调用 `DetermineInitialCandidates`、`CalculateMeritOfOutcome`、`DetermineSupport`、`DetermineChooser`、`GetInfluenceRequiredToOverrideKingdomDecision`、`ApplyChosenOutcome`、`ApplySecondaryEffects`。本次按以下边界处理：

- 合法获封名单：在 `SettlementAllocationModel` 复制 `SettlementClaimantDecision.DetermineInitialCandidates()` 的筛选规则（排除 `ClanToExclude`、雇佣兵、已消亡、领袖死亡等），使用已校验属于当前王国的定居点；不引入原生候选人缩减。保留合法投票者与合法获封者两套含义，原被排除者仍可投票。
- 国王身份：以 `decision.Kingdom.RulingClan` 为权威（原生 `DetermineChooser()` 当前仅返回该值）；统一此判断，UI 与 Coordinator 不各自定义国王。
- 国王偏好评分：复制 `CalculateMeritOfOutcome` 及 `DetermineSupport` 封地相关公式与必要辅助逻辑到现有 Model，保留现有初始 merit、性格、关系、自身领地等输入和计算顺序；共享经济/外交模型只读 API 可继续调用。不可把国王评分换成普通氏族合作分。
- 国王推翻议会费用：以 `DefaultClanPoliticsModel.GetInfluenceRequiredToOverrideKingdomDecision()` 为参考复制对应公式，保留原有玩家/AI差异、政策、折扣、取整及输入口径。本次不是数值重平衡。**特别注意当前 `CreateOutcome` 的 TotalSupportPoints 是归一化值**，不得无意改成整数票数导致费用变化；发现现有口径与设计不一致、运行时模型被其他 Mod 替换而导致公式不等价时，列出差异和风险，不能悄悄改公式。复制前后以相同输入做数值对照；若无法证明等价，明确 BLOCKED 并保留可验证的现有边界，待用户确认差异。
- 执行获封：原生 `SettlementClaimantDecision.ApplyChosenOutcome()` 仅调用 `ChangeOwnerOfSettlementAction.ApplyByKingDecision`；由 `SettlementResolutionService` 直接调用该 Action，不再调用封地决议的高层 ApplyChosenOutcome。当前 `ApplySecondaryEffects()` 为空实现；核对安装版本后清除无意义调用；若存在实际副作用，复制必要逻辑、保留顺序，不能直接略掉。
- 原生决议对象仍可作为事件及存档载体；绝不创建 `new KingdomElection(managedDecision)`（包括标题、预览、估算、自动处理、UI 初始化等隐蔽路径）。严禁调用 `NarrowDownCandidates(...,3)`、`DetermineSupportOption`、原生 `StartElection/ApplySelection/ReadyToAiChoose/ApplyChosenOutcome` 完成接管决议。

以上隔离采用现有 Model/Service，不为每个方法新建空转发类。费用和规则复制需逐个核对来源及依赖；其余原有公式一律保持。

## 3. 阶段 A：删除正式投票通知，保留本体式入口

涉及 `SettlementAllocationCoordinator`、`SettlementAllocationService`、`SettlementAllocationBehavior`、`SettlementClaimNotificationRegistrationPatch`、`SettlementElectionMapNotification`、`SettlementElectionNotificationItemVM`、`SettlementAllocationSaveDefiner` 及诊断/本地化。

1. 保留现有玩家申请地图通知、申请询问、3 天响应期限及超时默认不申请。玩家没有申请资格时跳过申请；不因此剥夺合法投票权。申请阶段不得提示正式投票或强制裁决。
2. `ScheduleElection`：沿用原 `TriggerTime`，申请完成/超时/跳过时写入随机 1–3 游戏天截止时间。删除 `PublishElectionNotice` 及所有创建/补发正式通知的路径，包括 Tick 中的补发、`EnsureElectionNotice`、`_dismissedElectionNotices` 等仅用于正式地图通知的运行态。不要创建替代地图事件，不提前计算 AI。
3. 保留 `SettlementClaimMapNotification` 的创建、注册、恢复及清理。正式通知旧类型的 SaveDefiner（基 ID 2026120501，申请 class ID 2、正式 class ID 3、枚举 ID 1，现有字段、字典及 SyncData key）必须保持不变。对已有存档中残留的 `SettlementElectionMapNotification` 使用原生信息管理器安全移除，过滤旧通知显示/注册路径；避免触发申请拒绝、弃权或结算。兼容类型及必要加载适配可以保留，不能再生成新实例。核查 factory 过滤与存档加载先后顺序，不让旧通知 VM 成为新通知入口。
4. `GetUiQueue`/`CanPrompt`/`BeforeHandle`：正式阶段决议在合法条件下参与原生王国界面的决议提示，申请中的决议排除；用户拒绝本次可选提示不等于弃权，不得计算 AI；同一次打开王国界面不要逐帧重复弹，关闭后重新打开仍可提示。通过原生已有询问设施与 Mod 的标题及回调实现，不调用原生选举获取标题。处理多条决议，不能遮蔽其他原生决议。
5. 普通封臣在截止前打开王国可参与；若从未打开/未接受提示，到期由后台一次性 AI 结算（忽略玩家投票，保留已提交的申请意愿）。玩家国王截止时必须处理，由现有 `MapScreen` → `NeedsPlayerResolution` → `OpenKingdom` 机制触发；不额外写新的轮询弹窗、不允许强制提示取消。保留对接管决议原生通知的屏蔽，其他类型完全不变。
6. 正式阶段日志改成“正式投票已开放，截止期限还有 X 天”，不是“将在 X 天后发起”。无正式地图通知发送日志。

阶段 A 验收：申请通知仍正常；图2不再出现；打开王国提示且可取消/重入；申请未完成不提示；普通封臣截止自动处理；国王截止由原生入口唤起；其他决议提醒不变。旧通知存档恢复需单独测试。

## 4. 阶段 B：投票链本体化（重点后台）

原生 `DecisionItemBaseVM.InitValues()` 根据 `IsPlayerChooser` 直接设 `CurrentStageIndex=1`、`IsPlayerSupporter=false`；普通封臣进入 0。`KingdomElection.ApplySelection()` 对封臣走 `ReadyToAiChoose()`，对国王执行最终选择。`OnPlayerAbstainedAsRuler()` 委托 AI 裁决。Mod 模仿其职责与时序，不调用这些原生业务方法。

### 4.1 唯一正式选举快照

- `CalculateElection(decision, playerClaim, interactive)` 仍在实际确认进入投票界面或后台截止结算时执行；提示、进入王国前、Hover、渲染、滚动、费用预览不抽随机数。
- 保留当前 `SettlementElectionResult` 及 Campaign-scoped 快照。将 `RequiresPlayerVote` 条件明确限定为 interactive、玩家是合法普通投票者、不是裁决者且至少一个申请者。玩家国王不进入普通投票；仍可申请封地，但申请不产生其个人议会票。所有 AI 票保留原现有规则（包括当前 AI 国王作为合法 AI 投票者的行为，除非另有用户授权）。不增加业务存档字段。
- 推荐票/最高票并列、0票、无申请者仍按当前 Model 规则；候选人列表是快照投影，不形成第二份权威名单。

### 4.2 三条正式结算路径

| 情况 | 流程 |
|---|---|
| 普通封臣进入 UI | 计算一次 AI 票 → 阶段 0，显示全部申请者及弃权 → 选择力度或弃权 → 点击完成 → 记录一次玩家投票 → AI 国王立即裁决 → 统一结算 → 结果展示 |
| 玩家国王进入 UI | 计算一次 AI 票 → 直接阶段 1，显示全部合法获封者（含未申请者）及弃权 → 选择获封者或委托 AI → 点击完成 → 统一结算 → 结果展示 |
| 纯 AI/普通封臣未参与超时 | 截止时计算一次 AI 票 → AI 国王裁决 → 统一结算，无玩家投票 UI |

普通封臣申请者只可支持自己或弃权；未申请者可以支持任一申请者或弃权，仍遵守影响力足够条件。国王最终裁决不受该普通投票限制，不显示普通 20/60/100 档位；选择非议会最高票候选人按已有裁决费计算，未申请者可获封。无申请者时普通封臣无可支持对象，按原有自动裁决路径完成，不制造空白卡片或无可操作界面；玩家国王仍可从所有合法获封者选择。

### 4.3 Coordinator 和 Model 具体改造

- 修改 `SettlementAllocationModel.CalculateElection` 的 `RequiresPlayerVote` 判定；`SettlementElectionVM.Bind` 不能再把 `!RequiresPlayerVote` 一概等同玩家裁决，明确依据玩家是否为当前裁决者。保留无普通候选人自动结算路径。
- `SubmitPlayerVote` 仅接受普通封臣，删除“如果玩家是国王则先保存普通票再返回”的分支；仍先验证实时资格、余额、快照一致性。提交后立即 `TryResolveElection`，不可等待下一个日/小时 Tick。
- `PreviewPlayerRuling` 仅计算显式获封者预览，不使用随机数，不写世界状态。
- `SubmitPlayerRuling` 接受明确获封者；新增/调整一个明确的国王弃权（委托 AI）提交入口。不要以 `recipient == null` 同时表示自动结算、未选择和国王弃权。可用现有参数加显式模式或小型内部 enum 区分 `AiAutomatic` / `PlayerExplicit` / `PlayerDelegated`，仅运行态、不保存。
- 当前 `TryResolveElection` 的 guard 将“玩家国王”和“显式 recipient 非空”绑定，需要调整。授权必须根据模式、当前国王身份、同一活跃快照、决议状态校验；自动后台调用绝不能绕过玩家国王强制裁决。`PlayerDelegated` 使用现有 AI 裁决 Model（同一快照、实际确认时最多一次随机裁决，不在选中/预览/刷新时重抽），承担实际结果所需合法费用；不产生普通玩家票。若委托结果无法支付其裁决费用，遵循现有 AI 可负担规则及真实写入前校验，不能负扣或默默换规则。
- 仍保持玩家国王 `CanOpenElection` 到期后可打开，普通封臣到期后不能新进入；已打开界面禁止中途退出，保持原生暂停与锁定逻辑。快照失效/对象移除、游戏界面 teardown 才走内部清理，不允许用户以取消按钮跳过已打开选举。
- 不修改 AI 50% 申请意愿、申请者 10% 预算、20/60/100 名义档、合作分阈值、零票/并列规则、AI 国王覆盖阈值、关系增减规则、成功/失败普通票费用折扣等。若本地实现与该描述不一致，以现有源码记录差异，除本方案明确授权的行为外不要调整。

阶段 B 验收：普通封臣只有一次确认；国王无普通票，直接裁决或弃权委托；后台自动路径不替玩家国王裁决；所有路径只计算一次 AI 快照及最多一次实际 AI 裁决，预览无随机数与扣费。

## 5. 阶段 C：结算边界及兼容性核查

沿用现有 `SettlementResolutionService`，不重写已经存在的统一结算体系。结合第2.3节将封地转移高层调用改为底层 Action。保持当前执行顺序：必要执行前条件 → beginWrites → 所有权转移 → SupportStatus → 影响力 → 必要附加效果 → 关系 → RemoveDecision → KingdomConclusion → CampaignConclusion → 展示结果。原生完成事件的 outcome 类型、支持率及支持者数据仍须兼容。

保留 `_resolving` 和 `_resolutionAttempts` 写入边界：仅真正开始写入时标记不可重放，提交重复点击、结果动画回调或 HourlyTick 不得再次结算。进入界面不写任何资源。玩家选项确认前做资格和费用校验；不新增普遍余额冻结/预留/扣费回滚；不因所有权变更回调导致影响力变化而重放已写入操作。原生余额允许扣成负值的现有结算契约不得因新 UI 而改变（国王委托/显式选择仍须按提交前可负担规则校验）。不新增异常补偿或冻结方案。遇到写入后异常沿用现有诊断，报告实际失败阶段。

## 6. 阶段 D：复制原生投票 UI，最小修改

### 6.1 原始文件及复制目标

原始目录 `code/GUI/Prefabs/KingdomManagement/Decision/`：

| 原生文件 | Mod 目标（建议沿用现有目录） |
|---|---|
| `KingdomDecision.xml` | `SettlementAllocation/UI/SettlementElection.xml` |
| `KingdomDecisionOptionItem.xml` | `SettlementAllocation/UI/SettlementElectionOptionItem.xml` |
| `SettlementDecisionPanel.xml` | `SettlementAllocation/UI/SettlementElectionInfoPanel.xml` |

三份文件从本体复制，保留必要的 Constants、Parameters、Widget 层级、相对路径、Brush/Sprite、尺寸、对齐和输入属性；删除其他决议类型专属分支。可按现有 UIExtenderEx 加载方式将复制的独立 Prefab 包装为可注入片段，保留原有常量及参数解析语义；不能只把完整 `<Prefab>` 根当作普通 `<Widget>` 注入。子 Prefab 引用需使用 Mod 独立资源名及实际加载路径，防止误加载原生候选卡片。若当前项目 XML 注册方式不支持独立子 Prefab，使用同等结构的 Mod 内联片段，并在报告说明选择。不得直接修改 `code/GUI` 原始参考文件或游戏安装目录原版 XML。

原版截图即视觉验收基准：左侧拥有者头像和旗帜、定居点图像及属性、附属村庄；右侧羊皮纸候选卡、候选人头像和旗帜、支持者网格与数量、姓名/描述、支持力度、黄色支持率进度条、阶段指示器、国王印章、完成按钮、费用/关系提示；保留原版配色、字体、尺寸和位置。不重新设计面板、不使用新样式卡片、不增加额外背景或自定义确认弹窗。

### 6.2 唯一必要布局变化：横向滚动

原生 `KingdomDecision.xml` 中 `DecisionOptionsList` 的 ListPanel + ItemTemplate 原本可动态渲染，不是 XML 写死三个；原生数量限制来自 `KingdomElection.Setup()`。

复制后将这一段候选人容器改为水平 `ScrollablePanel` + Clip + 可导航的横向列表；参考 `code/GUI/Prefabs/Clan/ClanCardSelectionPopup.xml` 的实际 `HorizontalScrollbar`、`ClipRect`、`InnerPanel`、NavigationScope 和滚动条 Brush。保持原生单张卡片大小、间距和高度，固定可视窗口宽度（沿用原生右面板 1370 的布局约束，按实际内边距计算，不硬塞 1370 给裁剪区）；超过宽度时滚动，不能把外层弹窗撑宽。3 个及以下无额外滚动时保持原生居中观感；超过3个时完整显示可达卡片，包括原生样式的弃权卡。标题、左栏、底部完成及阶段指示器不随列表滚动。选择不会被滚动或重新渲染清空。

### 6.3 取消双弹窗与输入抢占

当前 `SettlementElectionPrefabExtension` 插入第三个子控件，再单独修改根/标题/原生 Popup 可见性；实测出现原生背景/绿色按钮残留且按钮无响应。此结构是重点排查对象，但不是已证实的输入根因。

- 在 `KingdomDecision` 原生入口只保留一个共享外层遮罩和互斥的两套内容分支：普通原生决议内容原样保留；接管封地时显示 Mod 复制后的完整面板。不要叠加两个完整弹窗。尽量用一个结构级 Prefab 扩展形成互斥树；如果技术上必须多个扩展，保证实际 XPath、顺序、绑定及可见性/输入状态均经过验证。
- 原生分支不可见时不得拦截鼠标/手柄，Mod 分支关闭时不得影响原生其他决议。核对专用 Popup Widget 是否会主动覆盖子树可见性/启用状态。不要依靠单纯提高 Z 序来修复。
- 检查实际运行时 XML 扩展后的控件树、DataSource、父级 IsEnabled、命令注册、命令参数、HitTest/事件传递、裁剪、焦点、`DoNotAcceptEvents` 与 `DoNotPassEventsToChildren`，定位按钮无反应的真实原因。保持原生视觉装饰不抢事件，不能把支持档位子按钮也屏蔽。核对各相对控件路径/ID（原生特殊控件引用的 ID 也要正确），按实际控件行为修正。
- `IsReady` 不能仅等价于 XML 文件可解析。验证所有必要 Prefab 插入/替换与 VM mixin 的注册及目标匹配，运行中没有实际绑定时不得假装 UI 已就绪；保留现有错误处理，不能无提示创建不可处理的接管决议。遵守 AGENTS，不新增回滚/冻结机制；若运行时无法保证接管就绪需报告 BLOCKED。
- 检查 `.csproj` 三份 XML 的打包/CopyToOutputDirectory、独立 Prefab 加载路径及部署脚本实际目录。遗留安装资源不自动删除；确保旧片段不再被注册/引用。

### 6.4 VM 按原生 XML 契约适配，而非反向重画 UI

参考原生 VM 实际成员及命令（以下列的是核对重点，不是要求复制所有无关字段）：

- 外层：`TitleText`、`DecisionOptionsList`、`CurrentStageIndex`、`IsPlayerSupporter`、`CanEndDecision`、`DoneText`、`InfluenceCostText`、`RelationChangeText`、`EndDecisionHint`、`DoneInputKey`、`ExecuteFinalSelection`、`ExecuteDone`、阶段 Tooltip。原生 `DecisionItemBaseVM` 构造或 `InitValues()` 会创建 KingdomElection，严禁直接实例化/调用它作为 managed VM。
- 候选卡：`Sponsor`（头像旗帜与百科入口）、`Name`、`Description`、`SupportersOfThisOption`、`IsSelected`、`CanBeChosen`、`IsOptionForAbstain`、`CurrentSupportWeightIndex`、`IsSupportOption1/2/3Enabled`、`SupportOption1/2/3Text`、`WinPercentage`、`InitialPercentage`、`WinPercentageStr`、`ExecuteSelection`、`OnSupportStrengthChange` 等。按原生 `CommandParameter.Click=0/1/2` 转换为 Mod 1/2/3 票权，不混淆索引与票数。只用已算快照做支持率及费用预览；切换候选人/档位刷新全部受影响卡片及确认可用性。候选人未获支持时可展示 0%，不生成虚假头像。支持者网格与 +N 采用原生布局。
- 左侧：复制 `SettlementDecisionItemVM` 相关只读信息、Hint、Owner、BoundVillages 绑定；依据实际定居点类型显示属性。不得为了复用 VM 调用其带原生选举副作用的构造或基类初始化。
- 国王：`CurrentStageIndex=1`，直接选择合法获封者，隐藏普通支持力度；弃权卡改为委托 AI，提示不产生普通票；费用显示裁决费用。普通封臣阶段0：原生档位及弃权卡；不能支持的候选人禁用但保留原版卡片外观和档位文字。完成后参考本体展示裁决、印章及结束反馈，不再叠加另一套自制结果面板；最终完成回调只负责展示/清理，不再次写入资源。
- `SettlementElectionVMMixin` 同步原生 `KingdomDecisionsVM.IsActive`、当前决议可见性和导航锁；明确原生分支判定与 Mod 分支判定，保持原生 CurrentDecision 不被假的原生对象占位。检查原生确认快捷键依赖 CurrentDecision 的路径，为 Mod 提供最小适配，仅接管活跃封地界面时生效。ESC、Tab、王国关闭/其他导航、完成后的解锁行为参考原生。任何入口不得允许用户中途退出已经进入的投票；内部失效/teardown 清理和用户完成区分。

阶段 D 静态验收：三份复制 XML 与原生逐项对照，列出必要差异；绑定覆盖所有命令和数据属性；不再使用原有自制卡片与重复弹窗；无 native election 构造；实际游戏验证按钮点击和滚动后才可标记运行验收 PASS。

## 7. 日志与本地化

严格执行 AGENTS.md：英文源模板、中文本地化、方括号分类尽量不超过5个汉字，玩家王国过滤适用于所有重复实体级日志和错误；全局技术初始化错误保留；不刷屏。沿用 `SettlementAllocationDiagnostics`。关键节点：接管、申请开启/响应/超时、正式投票截止、接受投票入口、AI快照一次、普通封臣确认、国王显式裁决/委托、实际裁决、结算完成/失败阶段。区分提示已打开与正式投票已打开；仅用户进入界面或实际自动结算时记录计算。清理已不再使用的正式通知模板时保留旧存档兼容类型依赖的最小文本。其他战争倾向模块的重复日志不在本次范围。

## 8. 验收矩阵（逐项标记 PASS/FAIL/BLOCKED）

| 编号 | 项目 | 预期 |
|---|---|---|
| A01 | 新征服定居点 | 仅接管一次；申请通知正常 |
| A02 | 申请是/否/超时 | 3天窗口、超时不申请，正式截止1–3天 |
| A03 | 正式地图通知 | 不创建、不补发、不显示 |
| A04 | 打开王国界面 | 可选提示；取消后无 AI 计算；重新打开可再提示 |
| A05 | 普通封臣超时 | 不参与投票，后台自动裁决一次 |
| A06 | 玩家国王超时 | 原生入口强制处理，不能取消或跳过 |
| A07 | 多条待决议 | 申请中不提示；正式及其他原生决议顺序可处理 |
| B01 | 普通封臣申请后 | 只能支持自己/弃权，其他卡不可投 |
| B02 | 普通封臣不申请 | 可支持合法申请者，或弃权 |
| B03 | 普通封臣确认 | AI 国王立即裁决，一次点击完成业务 |
| B04 | 玩家国王 | 直接阶段1、无普通档位、无普通玩家票 |
| B05 | 玩家国王显式选择 | 全部合法获封者可查看；覆盖费用规则不变 |
| B06 | 玩家国王弃权 | 委托 AI；只确认一次、无普通玩家票 |
| B07 | 零申请/零票/并列 | 原有规则，无空白死锁，无除零 |
| B08 | 低影响力 | 禁用不可负担选项，确认再次校验 |
| B09 | 数值对照 | 复制前后资格、merit、国王分数、费用和原有政治规则等价（新授权行为除外） |
| C01 | 真实封地转移 | 最终获封者与裁决一致 |
| C02 | 费用及关系 | 各次实际写入与预期一致、无重复扣除 |
| C03 | 重复点击/回调 | 结算一次，移除决议及完成事件一次 |
| C04 | 快照预览 | 不花影响力、不转移封地、不重抽 AI |
| C05 | 异常边界 | 原有写入防重放及错误诊断保留 |
| D01 | 原生 UI 外观 | 与用户原版截图一致（除横向滚动） |
| D02 | 左侧定居点 | 所有者、属性、附属村庄齐全 |
| D03 | 3个及以下候选 | 原生尺寸，无多余滚动或遮挡 |
| D04 | 7个、13个候选 | 横向滚动到最后一个及弃权，卡片不缩小 |
| D05 | 选中、档位、弃权、完成 | 鼠标点击均真正响应，状态和支持率即时更新 |
| D06 | 国王裁决 | 点击候选、弃权、完成均正常；无普通档位 |
| D07 | 支持者/提示/百科 | 正确显示，支持者+N，鼠标提示可用 |
| D08 | 图层 | 单一遮罩/边框/完成按钮，无原生残留输入拦截 |
| D09 | 输入锁 | 投票期间 ESC、切页、退出不能绕过；完成后恢复 |
| D10 | 滚动与选择 | 拖动滚动条、滚动后选择、边缘裁剪及焦点正常 |
| D11 | 结果展示 | 原版风格，无重复结算或卡死 |
| E01 | 旧存档 | 旧正式通知可加载并安全清理，保留申请状态及截止 |
| E02 | 新存档 | 申请中/正式等待/结算完成分别保存重载，状态一致 |
| E03 | 其他原生决议 | 战争、议和、政策等 UI/投票/结算无回归 |
| E04 | 其他王国 | 纯 AI 封地结算正常，无玩家通知 |
| E05 | 编译宏与就绪 | 正常编译，无人为开关；实际补丁/VM/资源有效 |
| E06 | 包装及编译 | 三份 XML 和所需资源正确输出，编译成功 |
| E07 | 代码静态审计 | 接管决议不存在原生 KingdomElection 调用路径，其他类型原样 |

### 建议游戏回归顺序

保留攻城前和占领后未响应申请的存档。先复现原来 7 候选场景，检查无图2、王国提示、滚动与按钮，再确认投票并核对国王裁决、实际归属、费用与关系；重载分支测试不申请、弃权、普通封臣超时。另用玩家国王存档测试直接裁决、委托、强制进入和13候选。用普通王国决议做回归。日志与截图结合，记录每个阶段实际观察结果。没有相应存档或无法运行游戏则标记 BLOCKED，不虚报。

## 9. 编译与交付

从 repo root 执行：

```powershell
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj --no-restore -c Debug
```

检查 `git diff --check`、`git diff --stat`、关键 diff、XML 可解析性、原生调用/测试宏/旧通知创建路径全局搜索及资源输出。编译成功不等于运行通过。报告：修改文件、直接复用 API 白名单及新增依赖、复制的源文件和差异、输入问题根因及修复证据、公式对照、所有验收项实际状态、未验证风险、当前 HEAD。不得自动部署、提交、推送；不修改其他模块及无关功能。

**最终验收定义：后台采用 Mod 政治规则全面接管，投票链仿照本体，原生 UI 源码复制后独立适配，仅候选列表布局增加横向滚动。不是把原生选举对象接回来，也不是另造一套投票 UI。**
