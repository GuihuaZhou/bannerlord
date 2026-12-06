# ModifiedPolitics 封地分配投票 UI 及剩余问题整改施工方案 V3.0

## 1. 目标及施工依据

本方案是 `Settlement_Allocation_Native_Flow_UI_V2_Codex_Plan.md` 的补充整改方案；有冲突时以本方案及用户最新明确要求为准。目标模块：`ModifiedPolitics/ModifiedPolitics/SettlementAllocation`。

审查基准：远程 main 的 `f52ecdc40cb277076e39a3c69c547be6ba5217c1`（`fix(ModifiedPolitics): require player rulers to select fief recipients`）。施工时以本地最新源码为准，不得退回该提交或覆盖无关变更。

**本次重点是真正复制本体投票 UI 和相关 VM 实现，然后做最小必要适配，而不是继续美化现有自制 UI。** 封地分配决议仍由 Mod 全面接管；本体仅提供经过确认的基础设施、资源、控件和底层 Action。候选列表支持横向滚动，不限制为 3 个。玩家国王必须亲自选择合法获封者，禁止弃权和委托 AI 裁决。普通封臣仍可弃权。

### 1.1 已有实现，原则上不再重做

以下内容在审查基准中已找到源码依据，尚不等于游戏运行验收：

- 删除人为测试宏限制，正常编译启用，保留技术就绪检查。
- 取消正式投票地图通知，保留申请获封通知和旧通知存档类型。
- 保留申请 3 游戏日、正式投票截止 1～3 游戏日、王国界面提示、国王到期强制处理。
- 普通封臣确认投票后立即由 AI 国王裁决；玩家国王跳过普通投票并明确选择获封者；后台不得代替玩家国王裁决。
- 合法获封者筛选、国王候选 merit 与支持评分已移入 Mod；封地转移使用底层 Action。
- 现有 AI 投票、预算、合作分、最高票及并列处理、关系结算、资源写入防重放机制继续保留。

### 1.2 仍需整改的源码证据

| 问题 | 审查基准的实际表现 | 本次目标 |
|---|---|---|
| 原版 UI 未复制 | `UI/SettlementElection.xml` 仍是自制布局，仅调整宽高和 Brush | 从原版 XML 重新复制并独立维护 |
| 原版 VM 未适配 | `SettlementElectionOptionVM.cs` 在该提交未修改 | 复制原版投票交互及绑定实现 |
| 弹窗重叠风险 | `SettlementElectionPrefabExtension` 仍通过 Child/Index=2 插入第三个子控件 | 一套共享遮罩，互斥内容分支 |
| 按钮无响应 | 旧实测存在；新提交只增设 IsEnabled，未证明根因或修复结果 | 检查实际控件树和输入链并验证 |
| UI 就绪判断 | `IsReady` 主要依赖 XML 加载 | 校验真实可用的注册、结构和绑定契约 |
| 推翻议会费用 | `SettlementResolutionModel.OverrideCost` 仍调用 `ClanPoliticsModel` | 审核并完成安全隔离，保持数值等价 |
| 日志语义 | `MP_ClaimAccepted`、`MP_ClaimTimedOut` 仍称选举将在若干天后发起 | 统一为正式投票已开放及截止时间 |

### 1.3 施工前置要求

读取根 `AGENTS.md` 和目标目录适用规则，记录仓库根、当前分支、HEAD、`git status --short`。核实本地实际代码、原版参考代码与游戏安装版本；不以提交标题或之前报告代替源码。检查 Harmony、UIExtenderEx 实际版本和注册接口、项目资源打包、已有存档类型和资源写入点。按下列阶段施工和验证；无法通过的必要门槛标记 BLOCKED，不得以调整方案或降低标准宣称完成。

不修改其他模块，不改原版 `code/` 参考文件，不新增配置开关、存档字段、业务队列、回滚或补偿机制，不擅自调整政治数值。未经明确授权不得部署、提交或推送。

## 2. 首先锁定投票业务契约（防止 UI 整改改变后台）

| 场景 | 预期 |
|---|---|
| 玩家有申请资格 | 保留申请地图通知和最长 3 天响应期限，超时默认不申请 |
| 申请结束或无需申请 | 设置正式投票截止时间 1～3 天，不产生正式投票地图通知 |
| 截止前打开王国界面 | 仿照本体提示进入正式投票；取消提示不等于弃权，不计算 AI |
| 普通封臣正式进入 | 计算 AI 快照，阶段 0；全部申请者、弃权选项 |
| 玩家国王正式进入 | 计算 AI 快照，直接阶段 1；全部合法获封者，不显示普通档位、不显示弃权或委托 AI |
| 普通封臣确认 | 记录玩家票或弃权，AI 国王立即裁决并统一结算 |
| 玩家国王确认 | 必须指定合法获封者，按现有费用规则直接结算 |
| 普通封臣未参加、截止 | 自动计算 AI 并裁决，忽略玩家普通票但保留已记录申请 |
| 玩家国王未参加、截止 | 复用本体强制进入王国机制，必须亲自裁决 |
| 纯 AI 王国 | 沿用现有到期计算和自动裁决 |

普通封臣申请者只能支持自己或弃权；未申请者可以支持任一申请者或弃权。玩家国王可选择未申请但合法的氏族，包括自己（如果具备获封资格），不得套用普通投票的限制。没有申请者时普通封臣无需普通投票，保留既有自动裁决路径；玩家国王仍应选择合法获封者。无合法获封者或资格失效按现有合法性和错误处理路径处理，不凭空创建人选。

### 2.1 国王无委托的硬性验收

- `SettlementAllocationModel.CalculateElection` 保留玩家为国王时 `RequiresPlayerVote=false` 的条件。
- `SettlementAllocationCoordinator.SubmitPlayerVote` 保留国王身份拒绝条件；UI 不能通过普通投票入口绕过。
- `SubmitPlayerRuling` 要求 recipient 非空且合法；`TryResolveElection` 保留“玩家国王必须有显式 recipient，非玩家裁决者不得接受玩家指定 recipient”的授权校验。
- 国王不提供弃权卡片、弃权按钮、委托 AI 菜单、自动选择后确认的替代入口；未选择合法获封者，完成按钮禁用。即便从旧按钮绑定直接调用普通弃权方法，也不应改变国王裁决状态。
- 本体 `OnPlayerAbstainedAsRuler()` 是参考代码，**明确不复制此项功能**。删除 V2.0 中关于 `PlayerDelegated`、国王弃权、委托 AI 的所有施工要求；若本地存在残留实现或本地化，清理。不要改写非封地分配的原版国王弃权行为。
- AI 裁决算法仅供原有 AI 国王路径使用。国王超时不得触发该算法代替玩家。

## 3. 阶段 A：真正复制原生 XML（P0）

### 3.1 复制来源和目标

参考目录 `code/GUI/Prefabs/KingdomManagement/Decision/`：

| 原版文件 | Mod 独立文件（建议） |
|---|---|
| `KingdomDecision.xml` | `SettlementAllocation/UI/SettlementElection.xml` |
| `KingdomDecisionOptionItem.xml` | `SettlementAllocation/UI/SettlementElectionOptionItem.xml` |
| `SettlementDecisionPanel.xml` | `SettlementAllocation/UI/SettlementElectionInfoPanel.xml` |

**以三份原版文件内容为出发点复制，不以当前 `SettlementElection.xml` 自制内容为出发点改样式。** 保留原生布局、参数和常量、控件、尺寸、间距、Sprite、Brush、原版文字样式、相对路径和事件配置。去掉其他决议专属分支（仅限 Mod 副本）；改为 Mod 的独立资源名称、数据源和命令；只在确有兼容性或业务需要时修改其他细节，逐项说明原因。

先核实本项目 UIExtenderEx 及 Gauntlet 的 Prefab 注册与资源查找规则。优先保留三个独立文件；若运行时无法注册子 Prefab，可采用由三份原版结构复制形成的等价内联方案，必须报告实际限制、原文件对应关系、参数/常量如何等价解析、打包和验证证据。不得把 `<Prefab>` 根直接当作 `<Widget>` 注入；不得依赖原版投票 UI 的业务数据源；不得回退为自制卡片。技术上无法做到等价时应明确 BLOCKED。

### 3.2 视觉验收基准

以用户提供的原版截图为准，保持以下内容：

- 顶部王国决策标题牌、统一背景、边框、左右分隔线。
- 左侧完整的 `SettlementDecisionPanel` 信息：定居点名称、图片、所有者头像/旗帜/姓名、实际适用的忠诚度、繁荣度、民兵、治安、驻军、粮食等属性和附属村庄及原版提示。
- 右侧原版 `KingdomDecisionOptionItem`：候选人头像、旗帜、支持者网格及 +N、羊皮纸姓名与描述、原生选中状态、投票力度、黄色支持率进度条。
- 原版阶段指示器、影响力及关系提示、底部完成按钮、国王印章和决议结果展示。
- 普通封臣原版风格的弃权卡；国王不显示弃权卡。这是明确授权的原版差异。

禁止仅将自制卡片的 Brush 换成 `Kingdom.Voter.Tuple`，禁止以大号通用按钮代替原版三个投票力度控件；不得在已有弹窗之上再画一个自定义结果窗。

### 3.3 唯一必要布局变化：候选人横向滚动

原版 `KingdomDecision.xml` 的 `DecisionOptionsList` 和 ItemTemplate 本身是动态列表；三个候选的限制来自本体业务而非 XML。沿用原版卡片大小，不缩放、不压缩、不分页、不限制候选人数。

参考 `code/GUI/Prefabs/Clan/ClanCardSelectionPopup.xml` 实际横向滚动实现，复制所需 `ScrollablePanel`、裁剪区域、内容列表、HorizontalScrollbar 和导航 Scope，保留实际控件的相对路径契约。可视区固定在原版右侧面板内，内容宽度随候选人数增长；滚动条仅在溢出时显示。少量候选时保持原版居中布局。标题、左栏、阶段、完成按钮固定，不跟随滚动。滚动不能重算选举、改变选择或使最后一张卡不可达；普通封臣的弃权卡同样可达。

验收要求：输出三份原版至 Mod 的逐项 diff 或等价结构对照，列明除横向滚动、绑定、分支及已授权差异外的每项变化。只有原版外观和交互得到保持，才算通过本阶段静态验收。

## 4. 阶段 B：复制原版 VM 并适配（P0）

不得直接实例化原版 `DecisionItemBaseVM`、`SettlementDecisionItemVM` 或 `DecisionOptionVM` 作为接管决议 VM，因为存在原版 `KingdomElection` 构造或依赖。复制封地投票所需完整实现，按 Mod 已有职责落在 `Presentation/SettlementElectionVM.cs`、`SettlementElectionOptionVM.cs`、必要的定居点信息/支持者辅助 VM 中；不机械复制无关决议和整个王国管理界面。

### 4.1 对照源文件

- `code/DecisionItemBaseVM.cs`：选择、支持力度、预览、确认、阶段、完成事件、提示及清理。
- `code/DecisionOptionVM.cs`：候选项/弃权项、头像、旗帜、支持者、选择状态、档位按钮、支持率。
- `code/SettlementDecisionItemVM.cs`：左侧定居点只读数据、所有者、属性、村庄及 Hint。
- `code/KingdomDecisionPopupWidget.cs`：原生动画、国王印章及 FinalDone 事件，审核是否只依赖 UI 契约。
- `code/KingdomDecisionsVM.cs`、`GauntletKingdomScreen.cs`：参考进入、原版提示、导航锁、完成和下一决议行为；保持现有精确接管入口。

专用控件及辅助 VM 逐项检查契约。确认无本体选举业务耦合后才可直接复用；否则复制相关实现、适配 Mod 数据。若 repo 缺少某个控件反编译源码，补充核查游戏安装程序集中的实现或报告缺失，不得凭名字假定无副作用。

### 4.2 VM 必须适配原版 XML，而非反向改画界面

以复制的 XML 实际绑定为准，以下为必须核对的典型成员（不是额外强制命名要求）：

| 外层契约 | 典型成员 |
|---|---|
| 标题及阶段 | `TitleText`、`CurrentStageIndex`、`IsPlayerSupporter` |
| 列表 | `DecisionOptionsList` |
| 费用和关系 | `InfluenceCostText`、`RelationChangeText`、`EndDecisionHint` |
| 确认与结束 | `CanEndDecision`、`DoneText`、`DoneInputKey`、`ExecuteFinalSelection`、`ExecuteDone` |
| 结果 | 原版 Popup 所需的阶段和结束状态，支持国王印章及一次性完成回调 |

候选项需覆盖 `Sponsor`、`Name`、`Description`、`SupportersOfThisOption`、`IsSelected`、`CanBeChosen`、`IsOptionForAbstain`、`CurrentSupportWeightIndex`、`IsSupportOption1/2/3Enabled`、`SupportOption1/2/3Text`、`WinPercentage`、`InitialPercentage`、`WinPercentageStr`、`ExecuteSelection`、`OnSupportStrengthChange`、原版支持者/百科 Hint 等实际契约。核实 DataSourceProperty、属性通知、命令注册和参数类型。

- 原版 0/1/2 档位索引映射到 Mod 1/2/3 票权，显示实际特长折扣后费用，不能混淆档位和票数。
- 所有候选项选中状态互斥；普通封臣不合法或不可负担的选项禁用，不把原版档位文字替换成三个“不可选”。国王选择候选项后仅作最终裁决预览，不增加玩家普通票。
- 选中、改选、档位变化、弃权、滚动均只更新 VM，不能提前扣影响力、修改关系或转移封地。以同一份 `SettlementElectionResult` 快照派生支持率、投票费用及关系提示，不创建第二份权威名单。关系提示使用已有关系规则的只读预览，不能误显示原版三候选公式计算出的结果。
- 普通封臣确认调用 `SubmitPlayerVote`，国王确认调用 `SubmitPlayerRuling`。确认后仅由现有 Coordinator/Service 结算；VM 不直接执行状态写入。结果动画及 `ExecuteDone` 只展示并清理，不再次提交。
- 原版支持者网格及 +N 布局保留。已知 `DecisionSupporterVM` 通过 Hero 名称查找头像，旧截图有黑色剪影；复制必要只读逻辑时优先使用已有 `ClanVote.Voter.Leader` 的真实角色对象生成头像，避免同名匹配和无效标识。对不存在或失效角色使用合理的原版空状态，不伪造人物数据。
- 完整复制左栏展示逻辑；不得再以定居点名称、单张图、繁荣度、影响力四项代替。百科链接及 Hint 按原版行为，核对是否会绕过投票期间的导航限制。

保持 Model 计算、Coordinator 编排、Service 写入、Presentation 显示及用户动作的职责分离；不能为复用原版 VM 构造 `new KingdomElection(managedDecision)`，也不得调用原版 `StartElection`、`DetermineSupportOption`、`NarrowDownCandidates` 或 `ApplySelection` 处理接管决议。

## 5. 阶段 C：互斥弹窗、输入与就绪验证（P0/P1）

### 5.1 结构整改

当前 `SettlementElectionPrefabExtension.cs` 使用 `PrefabExtensionInsertPatch`、`InsertType.Child`、`Index=2` 加入自制完整弹窗，然后分别控制原版标题及原版 Popup。不要保留此叠加实现仅换样式。

目标结构如下（示意，不是强制特定 API）：

```text
KingdomDecision 原生入口
└── 单一共享遮罩 / 根容器
    ├── 原生其他决议内容（保持原版完整行为）
    └── Mod 独立复制的封地决议内容（绑定 Mod VM）
```

两分支互斥可见、互斥接收输入；无活跃决议时均不可见、不拦截。每个活跃分支仅有一套标题、背景、边框及完成按钮。优先使用实际支持的结构级 Prefab 扩展形成互斥树，保留原生其他决议完整子树和数据源。若库限制导致必须多个补丁，则以实际生成树证明等价互斥，而非简单并列插入完整弹窗并期望属性生效。不要在安装目录改写原生 XML。

### 5.2 定位按钮无响应根因

旧实测中原生面板残留且按钮无反应，但具体拦截控件并未确定。不得声称增设 `IsEnabled` 即修复，也不以提高 Z 序作为通用解决办法。

检查：

1. 实际 Prefab 扩展后树、XPath 唯一性、补丁顺序、子 Prefab 是否正确加载、根/父级 DataSource 是否正确。
2. `IsVisible`、`IsEnabled` 在 UI 生命周期中实际取值及属性通知；原生 `KingdomDecisionPopupWidget` 或其他专用 Widget 是否主动改变子树状态。
3. HitTest、鼠标焦点、遮挡、Clip、`DoNotAcceptEvents` 和 `DoNotPassEventsToChildren`，装饰控件不抢输入但档位子按钮不能被父控件错误拦截。
4. 命令是否真正注册、`Command.Click`/参数是否进入正确 Mod VM、选择后的 `CanEndDecision` 是否刷新。
5. 使用有限的诊断或游戏调试证据定位具体失败点；禁止每帧刷日志。若本地无法运行游戏，报告已做静态检查及待验证的实际输入路径，运行验收标记 BLOCKED。

### 5.3 原版交互锁定与完成

核对现有 `SettlementElectionVMMixin`、`SettlementAllocationPatches` 的 `GetUiQueue`、`CanPrompt`、`BeforeHandle`、`OnFrameTick`、`CloseKingdomScreen` 等入口。保留接管精确类型，原生其他决议照旧。Mod 活跃状态同步 `KingdomDecisionsVM.IsActive`，不使用假原生 CurrentDecision 占位。参考本体完成按钮与确认快捷键，核对快捷键仍绑定实际 Mod VM；仅在接管封地活跃时进行必要适配。正式 UI 打开后不可通过 ESC、切 Tab、关闭王国、其他导航跳过；决议结果确认后正确解绑、解锁并刷新王国界面。内部失效/teardown 清理不等同玩家取消。可选提示取消后同次王国界面不刷屏，重新进入可以再提示；强制裁决不可取消。

### 5.4 就绪检查与资源输出

将 `SettlementElectionPrefabExtension.IsReady` 从仅文件可加载提升为可证明的技术就绪契约：核对实际支持的 UI 注册、目标结构及 VM 绑定，所有必要扩展已安装且匹配、命令及资源有效。区分启动时可验证项和首次实际渲染才能验证的项，不为等待首次投票而设计互相依赖的接管/注册死锁。缺少必要契约时沿用现有全局错误处理并明确报告，不静默创建无法操作的接管决议；不新增业务回滚或冻结。技术就绪不是用户配置开关。

检查 `ModifiedPolitics.csproj` 与 `tools/Deploy-Mods.ps1` 的资源输出契约：所有复制 XML、独立子 Prefab 和必要资源都应被正确打包到实际加载位置；确认旧自制片段不再被注册或加载。不得自动删除游戏目录中的旧文件，也不得擅自部署。

## 6. 阶段 D：剩余后台隔离和日志（P1/P2）

### 6.1 国王推翻议会费用：保留数值口径的安全隔离

审查基准 `Models/SettlementResolutionModel.cs` 的 `OverrideCost` 仍直接调用 `Campaign.Current.Models.ClanPoliticsModel.GetInfluenceRequiredToOverrideKingdomDecision(...)`。按 V2.0 未完成项，参考 `code/DefaultClanPoliticsModel.cs` 对应方法复制必要公式到 Mod Model，先核实其真实运行模型、调用链和是否存在其他 Mod 替换。

- 保留当前 `CreateOutcome` 赋值口径：`TotalSupportPoints = voteCount / (totalVotes + 0.001f)`、`WinChance = supportRate / 100f`。原版费用方法有按 1、2、3 支持点判断的分支；这与当前归一化输入的关系属于独立数值问题，本次不得趁机改成整数票数或重定费用。
- 保留原公式玩家/AI国王差异、RoyalPrivilege 政策、特长折扣、浮点运算、取整顺序和现有 `Math.Max(0, ...)` 边界。对通用 `GetInfluenceCostOfSupport` 继续使用已审核的实际 API。
- 用相同输入对照旧调用与新函数，至少覆盖：玩家国王、AI国王、0票、并列、多种票差、政策开关、特长折扣。验证已有 `ScoreCandidateMerit`、`ScoreRulerSupport` 的等价性，避免额外调用或改变随机抽样次数。
- 若动态替换的运行模型与原版公式不等价，或无法证明保留数值契约，标记此项 BLOCKED，记录差异并保留现有可验证调用边界；不得自行改变游戏费用行为。该项与 UI P0 相互独立，可单独报告，不能据此虚报整体通过。

继续保留现有 `SettlementResolutionService` 结算次序、状态写入防重放、真实 Action 以及完成事件；不重写已有 Model/Service、不新增普通票或国王委托、不擅自修订其它旧公式。确认 `DecisionOutcome` 等原版类型仅用作兼容数据和事件载体，不触发完整原版选举。

### 6.2 日志截止语义

检查 `Diagnostics/SettlementAllocationDiagnostics.cs` 及 CNs `modifiedpolitics-zho-CN.xml`、其他对应源字符串：`MP_ClaimAccepted`、`MP_ClaimTimedOut`、`MP_ClaimElectionScheduled` 及其他相同语义路径。正式选举已开放而不是未来才发起。例如：

- 玩家决定申请{KINGDOM}的{SETTLEMENT}，正式投票已开放，截止期限还有{DAYS}天。
- {KINGDOM}的{SETTLEMENT}申请已超时，玩家默认不主动申请，正式投票已开放，截止期限还有{DAYS}天。

使用英文源模板及中文本地化，保持 key 和 placeholder 一致；关键生命周期记录一次。不得硬编码中文 C#，不得逐帧打印输入或就绪状态。遵守 AGENTS 的玩家王国过滤及全局系统错误规则。不顺便优化战争倾向等无关日志。

### 6.3 存档及原版路径回归

保留 `SettlementAllocationSaveDefiner` 基 ID `2026120501`、申请 class ID 2、旧正式通知 class ID 3、枚举 ID 1、已有字段和 SyncData 键。保留旧通知兼容类型及安全清理，不恢复旧通知生成，不将清理解释为弃权/申请拒绝。不增加国王裁决新存档字段。审查所有 managed 路径，包括提示、标题、预览、待决议、完成事件等，确认不会直接或间接进入原版 `KingdomElection` 完整计算/结算；对未接管类型原版行为不变。

## 7. 验收矩阵

逐项记录 PASS / FAIL / BLOCKED、实测依据。静态检查和运行检查分别记录；编译成功不得代替游戏运行验收。以下为本次整改的最低验收要求。

| ID | 验收项目 | 预期 |
|---|---|---|
| A01 | XML 来源 | 三份原版源码复制到 Mod，可提供逐项 diff 或等价结构证据 |
| A02 | 原版外观 | 与用户截图一致，除必要业务差异及横向滚动 |
| A03 | 左栏 | 所有者、图像、属性、村庄及提示完整 |
| A04 | 卡片 | 原版羊皮纸、头像旗帜、支持者、进度条、档位和选中效果 |
| A05 | 1～3候选 | 原版布局与大小，不溢出则无多余滚动条 |
| A06 | 7、13及更多候选 | 所有卡片完整可达，固定窗体和左栏、卡片不缩小 |
| A07 | 滚动 | 拖动滚动条、裁剪和焦点正确，选择不丢失 |
| B01 | VM 来源及绑定 | 原版相关实现已复制适配，每项实际数据和命令有明确来源 |
| B02 | 普通封臣选择 | 合法支持档位可点，非法或费用不足禁用 |
| B03 | 弃权 | 普通封臣可弃权并立即完成裁决，无普通票支出 |
| B04 | 国王阶段 | 直接阶段1，无普通投票档位及玩家普通票 |
| B05 | 国王选择 | 全部合法获封者可见，含未申请者；未选中不能确认 |
| B06 | 禁止委托 | 无弃权卡/委托按钮/委托后端入口，空 recipient 无法提交 |
| B07 | 预览 | 改选和档位即时刷新费用、关系及支持率，不写资源、不重抽 AI |
| B08 | 支持者 | 头像、旗帜、+N 和提示正常，无同名误绑及虚假头像 |
| B09 | 零申请/零票/并列 | 不除零，不制造空白死锁，沿用现有规则 |
| C01 | 控件树 | 单一遮罩，两个内容分支互斥，无重复背景、标题、完成按钮 |
| C02 | 输入根因 | 有明确定位证据，不仅修改 IsEnabled/Brush 或 Z 序 |
| C03 | 实际点击 | 选择、三个力度、弃权（封臣）、完成按钮鼠标可操作 |
| C04 | 确认快捷键 | 与原版相符，实际进入正确 Mod 命令且只执行一次 |
| C05 | 锁定 | 正式 UI 活跃时 ESC、切页、关闭及其他导航不能跳过 |
| C06 | 结算结果 | 原版风格阶段/印章/结果反馈；完成后解锁并刷新 |
| C07 | 提示 | 开王国可提示，取消提示不计算，重开可再提示，无每帧刷屏 |
| C08 | 普通封臣截止 | 未参与时自动处理一次 |
| C09 | 国王截止 | 原版入口强制唤起，绝不自动委托 AI |
| C10 | 多条决议 | 不遮蔽其他决议，不提示尚在申请阶段的正式投票 |
| C11 | UI readiness | 验证注册、结构、绑定和必要资源，失败有明确诊断 |
| C12 | 资源输出 | 编译输出含实际加载的全部 XML；旧自制 UI 不参与 |
| D01 | 数值隔离 | 推翻费用及已复制评分对照等价，或明确 BLOCKED 原因 |
| D02 | 政治规则 | 不改变 AI 概率、预算、合作分、关系、普通费用等旧规则 |
| D03 | 一次性结算 | 封地、费用、关系及完成事件与裁决相符，重复点击不重放 |
| D04 | 正式通知 | 无创建/补发/显示，申请通知照常 |
| D05 | 日志 | 申请结束路径统一截止语义，必要日志有中英文且不刷屏 |
| D06 | 存档 | 旧正式通知安全清理，阶段时间、申请状态和类型 ID 保持 |
| D07 | 其他决议 | 原版政策、战争、议和等视觉及行为不受影响 |
| D08 | 纯 AI 王国 | 保持到期计算和裁决，无玩家提示 |
| D09 | 原版调用链 | 接管封地没有原版 KingdomElection 计算/结算路径 |
| D10 | 编译宏/开关 | 无人为测试启用开关，保留技术就绪 |
| D11 | 构建 | 正常 Debug 编译成功、diff 检查通过 |

## 8. 施工及交付要求

按 A/B（共同完成原版 UI 与绑定）、C（输入与实际生命周期）、D（剩余隔离和日志）分阶段检查。不要仅修改旧自制 UI 的尺寸、颜色、Brush 就提交阶段 A。P0 的 UI/输入没有证据通过，不能宣称整体验收完成。每个阶段保留实际变更清单及源码对照，避免反复重做已通过的后台。

仓库根执行（按 AGENTS 要求使用现有依赖，不随意升级）：

```powershell
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj --no-restore -c Debug
git diff --check
git diff --stat
```

检查实际 XML 可解析性、参数和相对路径、命令绑定覆盖、输出文件；搜索已删除通知、国王委托、测试宏及 managed 原版选举路径。建议游戏测试使用用户原有攻城前/占领后未申请存档，先复现 7 候选普通封臣投票，再测试国王场景（13 候选、无弃权、超时强制）、普通封臣不参与超时、旧通知存档及其他原版决议。无法进行游戏测试则记录 BLOCKED，不伪造截图、日志或验收结果。

最终报告必须包含：

- 当前 HEAD、修改文件及未触碰范围；三份 XML 与相关 VM 的复制来源、必要改动及直接复用原版 API/控件清单。
- 单一遮罩及互斥树的实际结构；按钮问题的根因、修复证据和仍需游戏验证的事项。
- 国王必须亲自裁决的前后端校验，以及无委托路径证据。
- 费用及评分等价对照，若无法安全隔离说明具体限制。
- 编译结果、验收矩阵实际结果、风险及未完成事项。

不自动部署、不提交、不推送。由用户确认后进行部署和游戏验收。

**完成标准：复制原版投票 UI 与相关 VM，保持原版视觉和交互，仅增加横向滚动及必要业务差异；后台仍全面接管，玩家国王必须明确选择最终获封者。**
