# ModifiedPolitics 封地分配最终补齐施工方案 V4.0

## 1. 目标、依据与完成标准

本方案是 V2.0（`Settlement_Allocation_Native_Flow_UI_V2_Codex_Plan.md`）及 V3.0（`Settlement_Allocation_UI_V3_Fixes_Codex_Plan.md`）的最终补齐方案；冲突时以本方案及用户最新明确要求为准。审查基准为远端 main `d9c62175fd35c186371cb95a2b65a26682c22a12`（`fix(ModifiedPolitics): refine settlement election UI and voting logs`）。施工以本地实际最新 HEAD 和游戏安装版本为准，不回退已完成提交。

**一次完成所有剩余项目，不把已知缺陷留给下一版。** 保留已经复制的三个 UI XML 和已经实现的后台政治业务，在此基础上补齐原生交互、输入、结果、数据绑定、资源合成、费用隔离、日志及回归验证。不要重新设计 UI，不要再次全面重构后台。封地分配仍全面由 Mod 接管：复制/参考原版实现，直接复用须核查边界。视觉布局仅增加候选列表横向滚动，以及用户明确授权的业务差异。

**玩家国王必须亲自指定合法获封者，禁止弃权、委托 AI、默认选择后自动确认；普通封臣可弃权。** 此要求优先于原版 `OnPlayerAbstainedAsRuler()` 及 V2.0 中的委托设计。其他原生决议不受影响。

### 1.1 施工前置要求

- 读取根 `AGENTS.md` 和适用的目标目录规则。记录 repo root、branch、HEAD、`git status --short`，保留无关或未提交改动。检查实际项目依赖、Harmony、UIExtenderEx、游戏安装程序集和 GUI 资源。已有原版参考源码优先使用 `code/`，若缺失专用控件实现，按现有仓库反编译规范补充查证，不猜测 API。
- 本次范围 `ModifiedPolitics/ModifiedPolitics/SettlementAllocation/`，必要的 `ModifiedPolitics.csproj`、本模块本地化和精确入口补丁。其他模块、无关关系及外交机制、原版参考 XML 不修改。
- 按第 2–8 节一次性完成，内部可分阶段编译检查，但不要以某阶段已通过为由终止剩余施工。所有可静态验证项必须完成；运行环境或数值等价确有阻碍则列明 BLOCKED 与证据，不虚报完成，不为了消除 BLOCKED 改变用户规则。
- 不新增人为功能开关、业务存档字段、独立队列或资源账本，不新增回滚、补偿、冻结机制。不得自动部署、提交、推送。

### 1.2 已完成的基础（保持）

| 已有内容 | 要求 |
|---|---|
| 三份原版风格 XML、左栏 InfoVM、原生标题/边框/阶段指示/进度条 | 保留，补齐缺失契约而非从零重画 |
| `PrefabExtensionReplacePatch` 共享原生遮罩及两个内容分支 | 保留结构思路，修正合成、实际互斥、注册和输入缺陷 |
| 申请通知、申请 3 天、正式截止 1–3 天 | 保持；不恢复正式投票地图通知 |
| 王国提示、普通封臣截止自动、国王到期强制进入 | 保持并验证 |
| 玩家国王跳过普通投票，拒绝空 recipient | 保持硬性前后端限制 |
| 现有 AI 申请、投票、预算、合作评分、关系及裁决规则 | 保持 |
| 合法候选筛选、复制的国王 merit/支持评分、直接底层 Action | 保持，做等价核对 |
| 无临时测试宏、旧通知兼容类型及原生决议队列 | 保持 |

## 2. 候选选择、档位、弃权和费用/关系预览（P0）

涉及 `Presentation/SettlementElectionVM.cs`、`SettlementElectionOptionVM.cs`、`UI/SettlementElectionOptionItem.xml`、`UI/SettlementElection.xml`；必要的只读 Model 辅助方法。参考 `code/DecisionOptionVM.cs` 构造、`ExecuteSelection`、`OnSupportStrengthChange`、`RefreshSupportOptionEnabled`，`code/DecisionItemBaseVM.cs` 的 `OnChangeVote`、`RefreshCanEndDecision`、`RefreshWinPercentages`、`RefreshInfluenceCost`、`RefreshRelationChangeText`。

### 2.1 候选人选择和普通投票力度必须分离

当前 `ExecuteSelection() => _owner.Select(Clan, IsVoting && Clan != null ? 1 : 0)` 将点击卡片等同于选定1票，且再次点击会重置力度。原版 `DecisionOptionVM` 初始化为 `SupportWeights.Choose`，候选选中后再选力度；本次复制其状态语义。

- 选择普通候选人：只更新选中卡片，不自动产生普通票。未选力度时 `CanEndDecision=false`，支持率仍等于 AI 快照，不能提交。
- 力度选择：原版索引0/1/2映射 Mod 票权1/2/3；只有当前选中且可合法支持的候选人可选择。切换力度即时刷新所有候选的票数/支持率、费用和关系提示；再次点击已选候选不重置力度。不同候选的选择状态参照原版每卡 `CurrentSupportWeight` 行为实现，始终只有一张卡生效，绝不叠加玩家票。返回已选过力度的卡时可按原版保留该卡之前力度，但必须重新校验；初次选择的卡默认未选力度。
- `CanBeChosen`、`CanConfirm/CanEndDecision`、`GetPlayerVoteCost` 与提交校验一致；不能通过直接调用旧 `ExecuteLight/Strong/Full` 绕过选择、身份、资格或余额校验。弃权是显式选择，票权0、recipient null，仅普通封臣合法；未选择不等于弃权。
- 国王直接选择合法获封者，票权始终0，确认是最终裁决；无普通力度和弃权项。保留 Coordinator 的拒绝国王普通投票、拒绝空 recipient、非玩家国王不能接受玩家指定 recipient 的校验。
- 申请获封的普通封臣只能支持自己或弃权；未申请者可支持任一申请者或弃权。禁止非法支持者，费用不足禁用相应选项。零申请者保持既有自动裁决；国王仍可选择全部合法获封者。不要在候选切换、费用刷新、渲染时重新随机 AI 申请/投票/裁决。

### 2.2 恢复原生档位选中状态与候选样式

当前 XML 用普通 `ListPanel` 替换了 `DecisionSupportStrengthListPanel`，缺少 `CurrentSupportWeightIndex` 和档位选中视觉契约。核对安装程序集内 `DecisionSupportStrengthListPanel`、`KingdomDecisionOptionWidget` 的实现（若缺反编译源码，先核实）。它们若仅依赖 Widget/绑定而不依赖原版 `KingdomElection`，可直接复用；否则复制相关实现到 Mod 并用独立名称注册。恢复原版相关控件结构、路径、选中/禁用/悬停状态、支持力度图标和交互。必要时采用等价 Mod 控件，明确列出差异并证明选中效果一致。

- 补齐 `CurrentSupportWeightIndex`、`IsSelected`、`IsPlayerSupporter`、`IsKingsOutcome`、档位 Enabled、实际费用文本、命令参数及属性通知；初始无力度和真实索引不要混淆。原版 `OnSupportStrengthChange(int index)` 可复制适配为 Mod 命令。
- 非法支持候选保留原版档位样式及正常费用文本（禁用而非显示 `-1` 或三个“不可选”）；费用显示与许可校验分离。实际费用仍走现有 perk-aware API，不改变20/60/100名义档位和特长折扣。
- 保留原版弃权羊皮纸样式 `Kingdom.Voter.Abstain.Tuple`，修复当前固定 `Kingdom.Voter.Tuple` 导致弃权样式丢失的问题。空 Sponsor 不显示假人物、空旗帜、支持者或进度条；保留原版弃权描述及占位布局。只在 `RequiresPlayerVote` 创建弃权项；不能在国王阶段、结果阶段新增委托入口。
- 候选名称、描述参考原版 `GetDecisionTitle/GetDecisionDescription`，仅确认只读且不会构造原版选举时才直接调用；或复制本地化逻辑。普通封臣候选描述当前为空，应恢复原版封地授予含义。国王可附必要的申请状态、裁决费用，但不另造大块面板。

### 2.3 支持率、费用和关系预览

恢复 `InfluenceCostText`、`RelationChangeText`、`EndDecisionHint` 及原版对应控件。当前 `InfluenceCostText => Selection` 只是选择摘要，XML 的 Relation Change Text 只剩注释；补齐真正的费用与关系预览，而不是复制原版计算公式。

- 费用：普通封臣显示当前选择实际投票档费用及必要的结算规则提示（最终胜负影响折扣，不提前承诺随机裁决后的准确实扣）；国王显示显式选择的裁决费，按现有 Model 规则计算。弃权和无选择显示零或原版空提示。余额不足、未选力度、未选合法获封者的确认 Hint 正确。
- 关系：提取/复用 `SettlementResolutionModel` 已有纯计算中的关系变化规则，基于快照+临时玩家票计算确定的预期变化。不得调用会消耗随机数的完整 AI 裁决来预览关系，也不得调用原版三候选关系逻辑。玩家国王没有普通票，不能伪造其对候选人的投票关系变化。若存在多项变化，使用原版可读形式/提示，确保候选多时不覆盖固定完成按钮或遮挡列表。
- 所有预览只是快照派生值：不得转移封地、扣影响力、改关系、派发完成事件、将临时票写入权威快照。换选、滚动、Hover、刷新重复执行不增加 AI 随机抽样次数。最终结果使用实际结算 plan，不能显示预览为事实。
- 支持率使用现有票数及分母，不修改政治口径；未选档位、弃权、国王显式选择均不增加普通票；零票安全处理，最终显示采用实际快照。恢复原生黄色进度条和变化指示。显示取整可参考本体，但不得为凑100%修改真实票数。确认后不要继续用旧 `_selected/_weight` 叠加实际玩家票。

## 3. 支持者及左侧定居点信息（P0/P1）

### 3.1 支持者绑定真实 Hero 对象

当前 `SettlementElectionOptionVM` 仍创建原生 `DecisionSupporterVM(vote.Voter.Leader.Name, ...)`，其构造内部 `Hero.FindFirst(H => H.Name == name)`，可能出现同名误绑或空头像。参考 `code/DecisionSupporterVM.cs` 和 `code/DecisionOptionVM.cs`，复制所需显示逻辑至 Mod 辅助 VM（或现有展示类），直接使用 `ClanVote.Voter.Leader` 对象生成 CharacterImageIdentifier，真实姓名、旗帜/图标和票权，不能通过名称重新查询。合法空状态使用原版空显示，不伪造数据。

- 恢复 Sponsor 自身支持的 `SponsorWeightImagePath` 逻辑：候选氏族自投显示在 Sponsor 图标位置，不在支持者网格重复显示；网格显示其他有效加权支持者。普通玩家临时支持可参考原版显示方式，最终支持者数据与实际票记录一致，不把零票/弃权显示成有权重支持者。
- 保留 `DecisionSupporterGridWidget`、4头像和 +N 的原版布局及真实计数；恢复支持者 Tooltip，显示支持者姓名/氏族及支持力度或费用。Tooltip 不运行 AI 计算；支持者同名也必须使用正确角色。保留原版百科链接及 Hint，验证不能破坏决议锁定。

### 3.2 完整核对 SettlementElectionInfoVM

参考 `code/SettlementDecisionItemVM.cs` 的 `InitValues`，仅复制只读数据部分，不调用其基类选举初始化。现有 InfoVM 已有所有者、城墙、繁荣、治安、忠诚、民兵、驻军、粮食、村庄及名人数据，不需要重做。

**更正上一轮审查中的表述：本体忠诚度/治安显示 `-` 的判断是 `Settlement.Town == null`，不是 `IsCastle`。** 城堡通常也有 Town 对象，不应人为隐藏其属性。按原版实际条件核对各字段：繁荣度整数格式、`IsTown` 对繁荣 Hint 的差异、`Town != null` 的忠诚/治安、`IsFortification` 的粮食/驻军、城堡不枚举名人、实际附属村庄、图片/所有者/链接。保持必要空值防护，不扩展接管范围到村庄或其他决议。

- `SettlementElectionInfoPanel.xml` 中原版图片、大小、旗帜尺寸、Hints、村庄与名人控件保持；核对 `HeroVM`/`EncyclopediaSettlementVM` 只读 API 的使用契约。结果展示期间若所有者信息发生变更，按本体行为刷新或明确保留决议前快照，不能混淆旧所有者与实际获封者。
- 核查左栏所有 DataSource、命令及 tooltip 绑定，不因无 Town/无 Owner 等边界导致 UI 初始化异常。

## 4. 原版裁决结果、快捷键和输入锁（P0）

### 4.1 恢复原生结果生命周期

现有 `OnResolved` 清空 Options 只保留获封者，`ExecuteFinalSelection` 在结果态变为关闭按钮，普通 Widget 替代 `KingdomDecisionPopupWidget`。这不等同原版裁决展示。

已核实 `code/KingdomDecisionPopupWidget.cs`：本体 Widget 的 `IsKingsDecisionDone=true` 启动展示计时（默认5秒 UI 时间），通知各 `KingdomDecisionOptionWidget.OnKingsDecisionDone()`，到时触发 `FinalDone` 并通知 `OnFinalDone()`；该类本身未持有 `KingdomElection`。核查其依赖的 OptionWidget 后，优先复用这些仅负责 UI 的控件和原版契约；若依赖不兼容则复制必要 Widget 及注册，不调用原版选举。

- 普通封臣确认后只提交一次票/弃权，AI 国王立即完成裁决；玩家国王确认后直接完成显式裁决。沿用原 Coordinator/Service 写入次序及防重放机制。真实 `ElectionResolved` 事件只进入展示状态，不再次写入。
- 结果态保留原候选卡片和支持率，刷新最终 tally、禁用所有选择与完成提交、阶段指示器进入1。标记真实获封者 `IsKingsOutcome` 并显示原版国王印章。若 AI 国王选择了原普通投票列表中未申请的合法氏族，必须补充其获封卡并确保可见/可定位（必要业务差异），不能为保持原列表而隐藏实际获封者。其余候选保持，不清空为单卡。弃权项按原版结果显示契约处理，不能继续操作。
- 恢复 `KingdomDecisionPopupWidget` 或等价 Mod Widget，绑定 `IsKingsDecisionOver`、`Command.FinalDone="ExecuteDone"` 等实际契约，按原版展示流程控制动画/印章。5秒为原版 UI 展示延时，不是游戏投票超时；不新建战役轮询或后台计时任务。
- `ExecuteDone` 只处理展示结束、原版风格结果询问框（可通过 `InformationManager.ShowInquiry`）、事件解绑、界面关闭和刷新。结果文字依据实际结算 plan，含真实获封者、支持率、实际支出及覆盖情况；不使用原版 `KingdomElection.GetChosenOutcomeText()` 计算结果。原版只读文字生成接口如确认无副作用可复用。`FinalDone`、重复点击和确认快捷键不可导致二次结算、重复询问或二次清理。
- 结果动画不再用“第二次点关闭”取代原版完成链。验证连续两次选举时 Widget 的结果标记、计时、候选状态和订阅正确重置；避免第一个界面延迟回调操作第二个决议。

### 4.2 确认快捷键与原生锁定

`code/GauntletKingdomScreen.cs` 的 `OnFrameTick` 目前仅对 `DataSource.Decision.CurrentDecision` 调用原版 `ExecuteFinalSelection`，Mod VM 不在该对象内。恢复复制 XML 中空白的 `DoneInputKey` / `InputKeyVisualWidget`、确认 Hint，参考原版 `DecisionItemBaseVM` 和 Screen 的输入注册。通过精确、最小的 Harmony 入口适配确认快捷键（使用实际原版同一个 Confirm 输入事件，不能同时另建会重复执行的处理），仅 Mod 封地决议活跃时路由至 Mod VM；其他决议及无决议分支完全原样。不要构造虚假原版 `CurrentDecision`。

核对 `SettlementElectionVMMixin`、`SettlementAllocationPatches`：`IsActive` 和 `IsCurrentDecisionActive` 的语义、`IsElectionOverlayVisible`、`IsNativeElectionVisible`、`OnFrameTick`、`CloseKingdomScreen`、原版导航锁。正式投票/结果展示期间 ESC、切 Tab、关闭王国、其他导航不应绕过处理；百科链接如本体允许则按本体行为，不得因此退出/放弃决议。结束后解锁并正确刷新下一决议。内部决议失效、界面 teardown 与用户取消区分；不要新增全局输入冻结。若无法运行实际游戏，明确鼠标、手柄、快捷键及锁定运行验证 BLOCKED。

## 5. 三份 XML 的精确适配、横向滚动及 Prefab 合成（P0）

### 5.1 保留本体资源尺寸、参数及绑定

参考 `code/GUI/Prefabs/KingdomManagement/Decision/` 下 `KingdomDecision.xml`、`KingdomDecisionOptionItem.xml`、`SettlementDecisionPanel.xml`。当前三个 Mod 文件已具备原版结构，不再从旧自制 UI 开始修改。当前 `SettlementElectionPrefabExtension.ReadWindow()` 仅抽取 `/Prefab/Window/*`，`Inline()` 丢弃子 Prefab 的 `Constants/Parameters`；部分尺寸被写死为310×360、55×72 等，弃权 Brush 参数未生效。对此应按实际 Gauntlet/UIExtenderEx 机制处理：

- 优先实现原版等价的子 Prefab/参数/常量契约，允许经核实的独立 Prefab 注册或内联合成。不将完整 `<Prefab>` 根当普通 Widget 注入；避免子 Prefab 常量同名冲突、原版与 Mod 的常量污染；动态参数如 `IsOptionForAbstain` 必须正确映射到卡片数据。若采用内联等价实现，应在合成时或实际绑定中明确实现原版表达式、资源尺寸及参数分支，并提供逐项对照。不得保留未解析的 `!`/`*` 参数引用、随意猜测硬编码像素。未能证明等价标记 BLOCKED。
- 原版顶部标题、背景、边框、左右分隔、470左栏/1370右栏/900高度、羊皮纸尺寸、头像旗帜大小、原版按钮 Brush 和底部控件布局均保持。仅为横向滚动和 Mod 业务差异调整必要属性。删除多余空 Widget、失效注释和重复绑定时以实际契约为准，不做无关整理。

### 5.2 横向滚动

`SettlementElection.xml` 的 `ScrollablePanel`、ClipRect、`ElectionCards`、Scrollbar 已存在；参考 `code/GUI/Prefabs/Clan/ClanCardSelectionPopup.xml` 的实际水平布局与导航范围，显式保证候选内容为 `HorizontalLeftToRight`（不要依赖默认 StackLayout），内容宽度随人数增长，视口宽度固定且裁剪正确。少量候选居中，超过视口时首尾均可达，不因水平 Center 导致首尾不可滚。原版卡片尺寸、间距不缩小；滚动条不遮挡候选支持率，列表实际高度足以显示头像/支持者/卡片/支持率。标题、左栏、阶段及底部确认固定。核对鼠标拖动、手柄导航、边缘裁剪和选中状态保持；不新增分页或限制候选数。1、3、7、13及更多候选验证，普通封臣弃权卡同样可达。

### 5.3 共享遮罩及可靠合成

现有 `SettlementElectionPrefabExtension : PrefabExtensionReplacePatch` 已改为从原版 XML 复制根节点再内联 Mod 分支，采用共享遮罩、原生标题/Popup 与 Mod 内容互斥。保持这个目标，不退回第三个完整弹窗盲目叠加。

- 核对当前从 `BasePath.Name/Modules/SandBox/GUI/Prefabs/KingdomManagement/Decision/KingdomDecision.xml` 读取的文件在真实游戏安装版本是否存在、与实际被扩展的 Prefab 是否同源；不要假定反编译参考 XML 所在路径就是安装路径。若安装资源为其他模块/打包形式，使用该版本实际支持的原始资源读取/结构扩展方式。保留其他 Mod/原生其他决议的必要扩展，不用过期原版文件覆盖其运行时树。说明选定方式及兼容边界。
- 校验实际目标 XPath 唯一匹配、结构替换生效、原版原有子节点/参数/常量保留、Mod 分支有正确独立 DataSource；活动分支唯一、另一分支不可见且不接收输入。没有活动决议时共享根不拦截。验证是否存在原生 Popup 内部动画/可见性改变导致残留输入。不要仅设置属性或提高 Z 序后宣称通过。
- 核对 HitTest、父子 `IsEnabled`、`DoNotAcceptEvents`、`DoNotPassEventsToChildren`、Clip、装饰 Widget 和边框/分隔线输入属性、命令注册与参数、鼠标焦点。定位此前按钮无响应的实际原因；记录具体控件/绑定/事件证据。静态看到风险不等同运行时根因，不可伪造调试证据。

### 5.4 真正的技术就绪检查及输出

目前 `IsReady => Fragment.Value.Ready` 只能说明加载/结构预处理和 `_refreshKingdomManagement` 反射字段检查通过。补齐可验证契约：UIExtenderEx 注册成功、目标实际存在/唯一匹配、合成资源可用、必要 Widget/VM 属性与命令注册、必要 Harmony 补丁安装和匹配。利用实际库支持的接口、必要的有界诊断及首次真实绑定检查；区分启动静态检查和实际渲染检查，不设计“必须先创建接管投票才能检测是否允许接管”的循环依赖。失配时沿用既有错误边界，不能静默生成不可用接管决议，也不能在已接管/已开始结算后让本体重复处理；若必须改变现有失败策略，先报告具体 BLOCKED 和风险，不自行增加回滚/冻结。

核对 `ModifiedPolitics.csproj` 的 `SettlementAllocation\\UI\\SettlementElection*.xml` CopyToOutputDirectory、DLL 相对资源路径及 `tools/Deploy-Mods.ps1` 实际部署目录。检查三个 XML 及必要的新增资源均正确输出，旧自制 UI 不再注册；不自动删除游戏安装目录文件。以真实运行时控件树和输入测试作为最终证明。

## 6. 后台费用隔离、数值等价和现有规则保护（P1）

涉及 `Models/SettlementResolutionModel.cs`、必要的只读辅助函数。审查基准仍直接调用 `Campaign.Current.Models.ClanPoliticsModel.GetInfluenceRequiredToOverrideKingdomDecision(...)`，V2/V3 未完成此项。

### 6.1 复制裁决费用公式

以 `code/DefaultClanPoliticsModel.cs` 的 `GetInfluenceRequiredToOverrideKingdomDecision` 为依据，确认安装游戏实际活跃模型和其他 Mod 是否覆盖该公式。在现有 ResolutionModel 内复制对应公式，保留玩家与 AI 国王分支、RoyalPrivilege、现有实际 `GetInfluenceCostOfSupport` 特长折扣、浮点运算、先按5取整再政策折扣的顺序及 `Math.Max(0, ...)` 边界。仅调用确认无完整选举/世界写入副作用的底层通用 API。

**禁止改变当前支持点输入口径。** 现有 `CreateOutcome` 采用 `TotalSupportPoints = voteCount/(totalVotes+0.001f)`、`WinChance = supportRate/100f`；原版费用公式含按1/2/3支持点分支。本次仅隔离调用，不把归一化支持点改为整数票，不改推翻费用平衡。该数值疑点可记录供未来独立决策，但不作为本次修改授权。

做可复现的等价对照（旧调用 vs 复制函数，相同输入/政策/特长/国王身份），至少覆盖零票、并列、多个归一化票差、玩家/AI国王、RoyalPrivilege 有无、特长费用折扣及取整边界；也核对已经复制的 `ScoreCandidateMerit/ScoreRulerSupport` 和合法候选筛选。若实际动态 Model 替换导致不等价，或缺少运行条件无法验证，保留现有可验证的调用边界并记录具体 BLOCKED 与差异，不以复制形式达标为由擅改实际费用。

### 6.2 保持后台语义

- 不修改 AI 申请50%、申请预算10%、20/60/100档位、合作分阈值、AI国王覆盖阈值、票数/并列/无申请者规则、现有关系公式、胜负及特长折扣。保留现有 AI 国王普通投票行为，不额外修改政治平衡。
- 保留原生决议实例、队列、TriggerTime，`DecisionOutcome/ClanAsDecisionOutcome/Supporter` 仅作为结果/事件兼容数据。禁止接管决议任何路径实例化 `new KingdomElection` 或调用其完整计算、缩减候选、结算链；其他原生决议保持不变。
- `SettlementResolutionService` 继续执行原有一次性写入顺序：必要条件 → beginWrites → ChangeOwnerOfSettlementAction → 支持状态 → ChangeClanInfluenceAction → ChangeRelationAction → RemoveDecision → KingdomConclusion → CampaignConclusion → 结果展示。不得因为动画、输入、提示新增第二个写入点。保留 `_resolving`、`_resolutionAttempts` 和现有写入边界；不新增普遍资源冻结、预留、补偿或事后回滚。

## 7. 日志、本地化、存档和其他决议（P1/P2）

### 7.1 汉化漏改必须补齐

英文 `SettlementAllocationDiagnostics.ClaimStage` 已修正，但 `ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml` 中 `MP_ClaimAccepted` 和 `MP_ClaimTimedOut` 仍称“正式选举将在{DAYS}天后发起”。修改为：

- `MP_ClaimAccepted`：`[封地分配] 玩家决定申请{KINGDOM}的{SETTLEMENT}，正式投票已开放，截止期限还有{DAYS}天。`
- `MP_ClaimTimedOut`：`[封地分配] {KINGDOM}的{SETTLEMENT}申请已超时，玩家默认不主动申请，正式投票已开放，截止期限还有{DAYS}天。`

核对 `MP_ClaimElectionScheduled` 及其他同义路径、英文模板、中文 key/placeholder 一致性。新增 UI 文本如确有需要使用 TextObject/GameTexts 并提供中文，不在 C# 硬编码中文，不新增国王弃权/委托文本。日志遵守 AGENTS：按玩家王国过滤重复实体事件、系统初始化错误保留、分类尽量≤5汉字、关键生命周期一次、禁止每帧输入/绑定刷屏。不处理无关战争倾向日志。

### 7.2 保存与加载

保留 SaveDefiner 基 ID `2026120501`、申请 class ID 2、旧正式通知 class ID 3、枚举 ID 1、既有序列化字段和 SyncData key。旧正式通知类型仍可加载并安全过滤/清理，不恢复通知生成，不触发弃权或申请拒绝。无需新增持久化 UI/动画/选中状态。检查旧存档（含正式通知）、申请中/正式等待/结算完成存档重载，原生决议身份与时间不变。

### 7.3 原生机制与接管范围

继续仅接管精确 `SettlementClaimantDecision`。测试普通封臣打开王国提示、取消后无计算且重开再提示、超时后台结算；国王到期用原版强制唤起、无取消/无自动裁决；其他 AI 王国照旧。多条决议及政策、战争、议和、其他原生决议的 UI、输入及结算不回归。不得为解决 Mod 快捷键而篡改其他决议流程。

## 8. 一次性验收矩阵与交付

所有条目分别记录 PASS / FAIL / BLOCKED（静态与运行证据分开），不能将编译成功作为实测通过。以下为最低完整门槛；已确认的后台仍做回归，不重做。

| ID | 验收项目 | 预期 |
|---|---|---|
| T01 | UI 来源与资源 | 三份原版复制结构保留，差异有依据，不回退自制布局 |
| T02 | 常量与参数 | 原版卡尺寸、旗帜、弃权 Brush 等等价，无丢失/未解析绑定 |
| T03 | 小列表 | 1/3候选原生居中，固定窗体 |
| T04 | 大列表 | 7/13及更多候选可水平滚动至首尾，弃权可达 |
| T05 | 裁剪与焦点 | 固定左栏/标题/完成，滚动无截断遮挡、选择不丢 |
| T06 | 初次选候选 | 只选卡，无自动1票，完成禁用直至选合法档位 |
| T07 | 力度选择 | 1/2/3票正确，原版高亮、图标、费用刷新 |
| T08 | 改选与重复点卡 | 一次只生效一张卡，重复点击不重置档位，不叠加票 |
| T09 | 不合法及余额不足 | 禁用并正确提示，无 `-1` 费用显示，后端再次校验 |
| T10 | 普通封臣申请者 | 只能支持自己或弃权 |
| T11 | 普通封臣未申请 | 可合法支持任一申请者或弃权 |
| T12 | 弃权卡 | 原版样式，无假头像/支持率/力度，显式0票 |
| T13 | 玩家国王 | 直接阶段1，全部合法获封者，非空合法选择才可确认 |
| T14 | 禁止国王委托 | 无弃权卡/按钮/提交入口，后台不得替代玩家裁决 |
| T15 | 支持率 | 预览分母正确，零票安全，国王不增加普通票，最终不重复加票 |
| T16 | 费用/关系预览 | 真实规则、及时刷新、无需随机数或写入 |
| T17 | 支持者身份 | 真实 Hero，避免同名错误，自投图标与网格不重复 |
| T18 | 支持者提示 | 原版网格、+N、Tooltip 正确，无虚假头像 |
| T19 | 左栏 | 城镇/城堡原版属性条件、图片、所有者、村庄及提示 |
| T20 | UI合成 | 原版资源来源真实，扩展目标唯一，参数/常量有效 |
| T21 | 共享遮罩 | 活动分支唯一，无重复标题、边框、按钮及输入抢占 |
| T22 | 鼠标 | 卡片、力度、弃权、完成及滚动实际可操作 |
| T23 | 输入根因 | 有具体控件/绑定/事件证据，不能仅宣称改 IsEnabled 已修复 |
| T24 | 确认快捷键 | 原版提示、实际 Mod 命令一次，其他决议不受影响 |
| T25 | 导航锁 | 正式选举及展示期间不能 ESC/切页/退出跳过，结束恢复 |
| T26 | 普通确认 | AI国王立即裁决，不等待下一 Tick |
| T27 | 国王确认 | 玩家直接裁决，无普通票和委托 |
| T28 | 结果显示 | 保留候选、真实获封者及国王印章，非申请获封者也可见 |
| T29 | 动画完成 | 原版式阶段、FinalDone、结果询问，单次清理刷新 |
| T30 | 连续决议 | 无上次动画/订阅/选择泄漏，无二次处理 |
| T31 | 一次性写入 | 封地、影响力、关系、队列、完成事件均正确且只一次 |
| T32 | 费用公式 | 复制前后等价，动态 Model 差异明确；未验证标 BLOCKED |
| T33 | 评分及既有规则 | 合法名单、评分等价，未擅改概率、预算或关系等 |
| T34 | 正式通知 | 不创建/补发/显示，旧通知安全清理，申请通知保留 |
| T35 | 王国提示 | 取消不投票/不计算，重开可提示，不刷屏 |
| T36 | 普通封臣超时 | 自动裁决一次，忽略玩家普通票 |
| T37 | 国王超时 | 原版强制入口、必须亲自裁决 |
| T38 | 无申请/零票/并列 | 沿用原有规则，不制造死锁 |
| T39 | 中文日志 | 两处 key 截止语义修正，中英文 placeholder 一致 |
| T40 | 就绪验证 | 注册、结构、绑定、补丁、资源检查有效，失败有明确诊断 |
| T41 | 输出 | 三份 XML 及必要资源正确输出到实际加载位置 |
| T42 | 存档 | 旧通知/申请/正式等待/完成状态加载兼容，ID 不变 |
| T43 | 原生其他决议 | 政策/战争/议和等原版行为、UI、输入正常 |
| T44 | AI王国 | 到期自动计算和裁决，无玩家提示 |
| T45 | 接管边界 | 无原生 KingdomElection 完整链、无三候选限制、无新测试开关 |
| T46 | 构建及差异 | 正常 Debug 编译、XML 合成/绑定静态检查、diff 无无关改动 |

### 8.1 实际施工与验证顺序

先锁定当前源码和原版控件契约；完成第2–3节交互/绑定；完成第4–5节结果、输入与资源合成（互相依赖处共同验证）；完成第6–7节后台隔离及汉化；最后按矩阵全量回归。不可只修 UI 部分或只修英文日志后交付。

建议使用已有攻城前及占领后未响应申请存档：普通封臣7候选，测试选卡/力度/改选/弃权/横向滚动/确认/结果与真实归属；同一存档重载测试不申请和超时。另用玩家国王13候选测试直接裁决、无弃权、覆盖费用、未申请候选、截止强制。测试城镇与城堡、旧正式通知、原生其他决议、连续两次决议。对实际资源写入与日志核对。不为制造验收证据擅自部署或修改用户存档；本地没有游戏测试授权或环境时如实记录待用户验证项目。

在仓库根执行：

```powershell
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj --no-restore -c Debug
git diff --check
git diff --stat
```

同时检查完整 `git diff`、XML 可解析和实际合成/资源输出、各数据源及命令覆盖、旧委托/旧正式通知/测试宏/接管原版选举入口。可利用已有测试/工具，避免新增不必要框架。不得以只通过 XML 语法或编译推断游戏可操作。

### 8.2 交付报告

提供当前 HEAD、修改文件清单、保持不变的边界、原版源码复制/直接复用 API 和控件清单、合成方式和原版尺寸参数对照、真实输入根因及验证证据、国王无委托前后端校验、费用和评分对照、日志汉化结果、构建与46项验收实际状态。任何无法实测/无法证明等价的项列明原因和风险；不隐瞒，不虚报 PASS，不擅改业务绕过。用户需要的是一次性完整整改，不是提交一部分后等待再次设计。最终由用户手动部署、游戏验证、提交与推送。
