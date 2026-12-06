# ModifiedPolitics 封地分配系统第五批遗留问题修复施工方案 V2.0

## 一、目标与范围

本方案取代 `Settlement_Allocation_Phase5_Fixes_Codex_Plan.md`（V1.0）。以本体的决议生命周期为参考，修复提前计算 AI 投票导致的状态过期、正式投票无限等待、投票中途退出及 UI 就绪检查不足。保留前五批已实现的申领规则、全候选人范围、合作意愿模型、国王裁决、关系公式、横向滚动 UI 和统一结算服务。

用户已确认：实际打开正式投票 UI 时才计算 AI 投票；未打开 UI 的普通封臣在投票截止时视为不参与，届时计算并结算；玩家国王到期复用本体强制决议机制；正式 UI 一旦打开，必须完成选择（普通投票可弃权）后才能正常关闭。不要再设计长期缓存后的投票降档恢复、重新选择 AI 裁决、投票重开或单独的强制弹窗调度系统。

基准：已审查远程 main HEAD `b400fa6d0d913f09c42a7b588ffe14e617b0f936`。施工前重新确认 HEAD、git status、AGENTS.md 与实际 DLL。仅修改 ModifiedPolitics 封地分配相关代码、必要项目引用、资源及本地化；不改反编译参考源码，不自动部署、提交、推送，不默认开启正式接管。

## 二、本体依据及关键差异

| 本体参考 | 已核实的行为 |
|---|---|
| `code/KingdomDecision.cs` | TriggerTime 为决议截止时间；NeedsPlayerResolution 对本王国强制决议或到期的玩家国王决议为 true；DetermineSupportOption 根据当前影响力逐级降低投票力度；实际费用包含 FlexibleEthics 修正 |
| `code/KingdomDecisionProposalBehavior.cs` | UpdateKingdomDecisions 对到期且无需玩家处理的决议调用 StartElectionWithoutPlayer |
| `code/KingdomElection.cs` | StartElection 时计算 AI 支持，DetermineSupport 排除玩家，HandleInfluenceCosts 直接扣费；保留本 Mod 政治规则，不创建原生 KingdomElection |
| `code/DecisionItemBaseVM.cs` | 初始化正式投票 VM 时才 StartElection；ExecuteFinalSelection 确认，ExecuteDone 结束 |
| `code/MapScreen.cs` | OnFrameTick 检查原生队列中 NeedsPlayerResolution && !ShouldBeCancelled 的决议，在允许打开王国界面时调用 OpenKingdom；另有 IsEnforced 的通知弹窗路径，不应混淆 |
| `code/KingdomDecisionsVM.cs` | HandleDecision 的 InquiryData 以 !NeedsPlayerResolution 决定是否显示取消按钮；OnFrameTick/HandleNextDecision 查找待处理决议 |
| `code/GauntletKingdomScreen.cs` | OnFrameTick 根据 Decision.IsActive 锁定导航并进入仅处理确认快捷键的分支；CloseKingdomScreen 直接 PopState；OnActivate 处理 InitialSelectedDecision |
| `code/KingdomState.cs` | 原生王国菜单状态、指定决议导航 |
| `code/MapNavigationHandler.cs` | IsNavigationLocked |
| `code/ChangeClanInfluenceAction.cs`、`code/Clan.cs` | ApplyInternal 直接 clan.Influence += amount 并发布事件；setter 不进行非负限制 |
| `code/GUI/Prefabs/KingdomManagement/Decision/KingdomDecision.xml` | 正式投票无普通取消按钮 |

Mod 保持其他王国延时 1～3 个游戏日再执行的既定规则，不照搬本体其他王国在 AddDecision 立即结算的差异。Mod 玩家国王仍保留此前确定的普通投票与最终裁决两阶段，不因本体玩家国王 UI 直接裁决而取消普通投票。

## 三、正式投票时间与通知

### 3.1 阶段语义

继续复用原生 `Kingdom.UnresolvedDecisions`、`KingdomDecision.TriggerTime` 和现有 `_playerClaimStates`，不新增业务存档字段。

- 需要玩家申领时：Pending 阶段 TriggerTime 是申领截止，最长 3 个游戏日。申领确认、拒绝、右键移除或超时按原规则结束申领。
- 无需玩家申领或申领结束：调用既有随机 1～3 日时间计算，TriggerTime 改为正式投票截止时间。立即发布正式投票通知（仅有玩家投票或裁决资格时），不计算任何 AI 申领/支持/裁决数据。
- 其他王国：无需玩家通知，在截止时计算及结算。
- 普通封臣主动参与：在截止前实际进入正式 UI 时计算选举；到期不参与，直接自动选举及结算。
- 玩家国王：截止前可主动参加；到期必须处理，由本体 MapScreen 自动打开王国界面，在真正进入正式投票 UI 时计算。不自动替玩家国王裁决。

注意：申领超时到正式投票阶段的切换必须先完成，不能把 Pending 阶段到期误认为国王投票到期。复用 `PlayerClaimState`，不另设阶段存档。已有待处理决议读档继续使用保存的日期和申领状态；旧版本未结算的正式决议按新截止语义处理。由于此前开发开关默认关闭，不增加复杂旧存档迁移；测试开启过旧版本的存档须明确验证。

### 3.2 通知与权限

调整 Coordinator.ScheduleElection、Tick、CanOpenElection、OpenElection、SettlementElectionMapNotification.IsValid 和通知 Service。CanOpenElection 不再要求 TriggerTime 已到期：正式阶段未到期允许合法玩家参与；到期的普通封臣不再允许发起新投票；到期玩家国王仍可进入。已开始的合法选举会话不受投票截止判断误伤。

通知描述显示截止剩余游戏日（沿用本地化及 CampaignTime）；不要使用现实时间倒计时。通知 IsValid 不依赖选举缓存。申领通知和正式通知不能重叠。玩家右键移除正式通知不等于投票或放弃申领，普通封臣仍可从原生王国待处理封地入口参与，超时后自动处理。保留既有会话内手动关闭通知的去重规则；读档后恢复有效通知的行为按既有约定，不新增保存字段。决议完成、取消、资格变化时清理通知。继续仅屏蔽被接管的原生重复投票通知。

### 3.3 超时玩家申领语义

普通封臣超时不参加普通投票不等于取消此前主动申领。若此前 Claim，仍属于合法申领者，AI 可支持玩家，国王也可授予玩家；玩家本次不投票、不支出普通投票影响力。保留本 Mod 的主动申领约束，不把玩家氏族当作 AI 随机申领或自动自投。玩家未申领依旧不进入普通候选范围，但只要合法仍可被国王选择。此处是对既有申领与投票独立规则的明确化。

## 四、按实际选举时机计算

调整 `SettlementAllocationCoordinator.PrepareElection()` 及 `SettlementAllocationModel.CalculateElection()`。显式区分需要玩家普通投票和不包含玩家普通投票的模式（具体接口以现有结构为准）。

1. 正式通知创建、通知查询、确认询问、王国界面仅浏览和普通刷新均不计算选举。
2. 自动选举：其他王国到期、普通封臣到期且未开始正式投票时，从当前合法候选人、当前选民、当前影响力及既有申领意愿计算一次完整 AI 投票，随即自动裁决并调用统一结算。
3. 交互选举：只有确认进入正式 UI，且所需 VM/界面入口已可用后，计算一次选举快照。使用当前氏族资格、当前影响力及合作意愿。绑定 UI 前建立会话，防止重复打开、重复随机计算；普通投票确认后只合并玩家投票，不重新抽取 AI 申领意愿。
4. 玩家国王普通投票及裁决在同一连续界面会话中完成。无人申领时保持此前规则，跳过无意义普通投票，进入裁决。普通封臣有有效投票对象时选择支持或弃权并确认。若无候选人可投，按无有效普通投票处理并正常显示结算结果，不让 UI 卡住。
5. `_elections` 只承担实际进行中的选举快照和必要重入保护，不再用于通知等待期间的长期缓存。未进入选举的决议不得出现在该缓存。失败前未修改游戏状态时不得永久封死玩家可用入口；不因普通刷新反复随机，也不建立复杂恢复账本。

实际投票期间复用原生 KingdomState 菜单状态和输入限制，验证战役时间不推进。不要全局冻结时间、禁止存档或增加新存档系统。正常游戏内投票不能退出，若游戏状态异常销毁或决议取消，保留必要资源清理和明确日志；未结算读档仍可根据原生队列重新准备，不承诺异常中断后恢复未保存投票快照。

## 五、原生国王强制处理及导航

### 5.1 保留 MapScreen 调度

优先复用本体 `MapScreen.OnFrameTick()`。不要 Patch 整个 MapScreen 帧循环，不新增 HourlyTick 强制弹窗或全局导航轮询。

必要时对 `KingdomDecision.NeedsPlayerResolution` 精确类型适配：仅在启用接管的 SettlementClaimantDecision 上，根据申领/正式阶段区分是否需要强制处理。申领阶段始终不触发正式选举的强制入口；正式阶段到期且玩家为国王时返回 true；其他情况保留本体语义，并明确处理原生 IsEnforced 的影响（不得使其绕过未结束的申领阶段）。其他类型决议完全原样。核查 `MapScreen.ShowNextKingdomDecisionPopup` 的 IsEnforced/NotifyPlayer 路径，避免被接管决议绕过申领阶段或重复提示；只在确有需要时精确适配，不改全局行为。

### 5.2 王国 VM 调度

当前 `SettlementAllocationPatches` 对 `KingdomDecisionsVM.OnFrameTick`、`HandleNextDecision` 以及 follow-up 决议进行了过滤。必须调整：允许正式阶段且具备玩家权限的接管决议进入原生 UI 调度入口，包括到期强制决议；仍过滤申领阶段及不允许玩家参与的决议。原生 `KingdomDecisionProposalBehavior.UpdateKingdomDecisions` 的业务队列过滤继续保留，禁止原生选举执行 Mod 决议。

`HandleDecision` 对接管决议复用原生确认询问语义，但标题/描述直接从 decision 及本地化获取，不创建原生 KingdomElection。主动参与前允许取消询问；到期国王确认询问不显示取消按钮。仅确认后转到独立 VM 并计算。`RefreshWith` 也须转接且检查阶段/资格；直接从封地列表导航及前置决议 follow-up 都不能绕过申领阶段。不要把已查看但未确认的可选决议永久从强制调度中排除；测试同一王国界面内拒绝可选询问、随后强制处理的情况。

确保多个决议顺序处理，Mod 活动会话中不弹出其他决议；原生强制决议不被错误过滤。检查王国界面初始化时 InitialSelectedDecision 的路径及无指定决议的 MapScreen.OpenKingdom 路径。复用原生确认与导航安全判断，不重复弹窗。对于本体强制入口因 UI 失败反复打开的情况，明确报告故障，不静默切回原生结算或新增全局冻结机制。

## 六、正式 UI 不允许中途退出

涉及 `SettlementElectionVM`、`SettlementElectionVMMixin`、`SettlementAllocationPatches`、`SettlementElection.xml`。

- 关闭按钮只在 `IsResult` 为 true 时出现（`IsVisible="@IsResult"`）。玩家操作入口也应检查结果阶段，不能仅依赖隐藏按钮。内部清理方法与用户主动关闭命令区分；取消失效决议、VM OnFinalize 等正常清理仍能执行。
- 将 Mod 活动会话纳入原生 `KingdomDecisionsVM.IsActive`（及实际需要的 IsCurrentDecisionActive 使用点），使 `GauntletKingdomScreen.OnFrameTick` 自动锁定 NavigationHandler，并跳过 ESC、王国快捷键退出及切页分支。不能只调整独立 overlay 的可见性。保留原生 `CurrentDecision` 的真实语义，不能创建假原生 VM 或强行赋值。
- 当前 Mixin 使用 `_vm.IsActive` 判断原生标题/弹窗可见性；同步活动状态后须避免把 Mod 活动误当作原生决议活动，分别计算真实原生活动和 Mod 活动。现有 BeforeHandle、OnFrameTick 的 Prefix/Postfix 需同时核对，防止原生 IsActive 在 Mod 期间被错误覆盖或关闭后无法恢复。
- 原生确认快捷键依赖 `CurrentDecision.CanEndDecision`；Mod 活动时该字段可能为空。若要保留确认快捷键，用最小适配将该确认事件转发至 `SettlementElectionVM.ExecuteConfirm`，检查 CanConfirm，确保只触发一次；不重写整个屏幕帧循环。不为退出单独实现一套全局按键系统。检查原生 CloseKingdomScreen 是否还有独立按钮路径；如确有绕过，在该局部入口增加必要保护，而非全局拦截 PopState。
- 结果确认后清理会话、恢复原生活动状态及导航、刷新氏族和封地。保留横向滚动、支持者、费用预览和本地化。普通投票允许选择弃权并确认；玩家国王最终裁决必须选合法氏族，不允许用弃权代替裁决。

## 七、影响力及结算可靠性

### 7.1 投票计算

参考 `KingdomDecision.DetermineSupportOption`，在实际生成 AI 投票时根据当前影响力检查每个档位费用；使用本体 `GetInfluenceCostOfSupport` 而非仅写死 20/60/100。保留既定申领预算 10%、合作评分档位、目标选择和投票权重 1/2/3；只在当次计算时因支付能力必要降档，不在确认后重算投票结果。无力支付最低档则无有效票；主动申领意愿不变。玩家继续按实际费用禁用不能承担的档位。国王裁决费用预览及合计检查保留；AI 国王的裁决选择仍使用既定公式及可支付费用检查。

### 7.2 结算边界

`SettlementResolutionService.Execute` 继续使用 `ChangeClanInfluenceAction.Apply`；遵循本体扣费行为，不因扣费时余额变化拒绝整个决议，不增加余额下限、额外减免、扣费补偿、结算前重新抽票。删除 Coordinator 中仅因全体投票人当前余额不足而拒绝结算的检查，以及 Service 中仅因余额不足而中断的检查。保留合法性、当前国王及候选资格检查；不要把玩家操作时应有的费用检查一并删除。原生接口允许负影响力，这是扣费瞬间发生变化时的既有行为，并非鼓励主动超额投票。

`_resolving` 保留为重入保护。`_resolutionAttempts` 的永久禁止重复写入标记仅在实际写入边界（当前 Service.beginWrites，ApplyChosenOutcome 之前）设置，不能在 AI 裁决计算前设置。若有必要抑制纯 AI 异常导致的反复日志，明确区分计算异常与已开始写入，不引入第二套投票存档或裁决缓存；不得以永久阻塞作为普通余额不足的处理方式。对未开始实际写入的玩家非法操作，提示原因并保持合法界面可用。实际开始写入后若发生异常，记录阶段、禁止自动重复转移/扣费/关系修改；不增加自动回滚、补偿或全局冻结。真实异常路径仍可能需开发者排查，不承诺事务原子性。

保持第四批原生结算顺序、特长修正、所有主动申领者的关系奖惩以及原生完成事件。玩家超时未参与普通投票不应伪造 ClanVote 或 isPlayerInvolved；亲自投票（包括确认弃权）或最终裁决按真实参与情况标记。

## 八、UI 就绪检查与兼容性

继承 V1.0 中独立的 UI 就绪检查问题，以下为本版完整要求。

`SettlementElectionPrefabExtension.IsReady` 只证明 XML 可以读取及解析，不证明实际注入和绑定。保留 Harmony 签名/匹配数、通知注册、TriggerTime setter、Outcome setter 检查。调整过滤补丁后同步更新 RequiredTranspilerCount 及精确匹配断言；不得为通过检查而放宽匹配。验证 csproj 输出路径、实际部署资源、XPath 命中唯一性、UIExtenderEx 注册、Mixin 属性及反射字段；失败明确系统级错误。若需要访问 SandBox.View/Gauntlet DLL，核实实际依赖及项目引用，不凭空增加引用。

在真实王国界面验证 Mixin 实例及绑定、原生与 Mod 活动状态、导航和快捷键、实际 Gauntlet 渲染。若 UIExtenderEx 提供公开的注入验证接口，可使用；否则以静态预检加受控游戏测试证明，不虚构运行时验证 API。不得要求先打开王国界面才能启动纯 AI 业务；不因中途 UI 失败切换已接管决议到原生选举。验证接管宏关闭时所有原生 UI 仍正常，因当前 Prefab 扩展即使开关关闭也可能全局注册，需要特别检查。必要时收窄扩展范围或按实际支持方式控制注册。横向滚动不重做，检查 1～3、10 个以上候选人、最后一项可选、支持者头像、费用和结果；其他原生决议及总督选择弹窗不受影响。

## 九、文件与职责

以现有目录为准，预计修改：

| 文件 | 责任 |
|---|---|
| Coordinators/SettlementAllocationCoordinator.cs | 申领/投票截止调度、通知时机、选举入口、重入保护 |
| Models/SettlementAllocationModel.cs | 当前支付能力、自动选举与玩家选举模式 |
| Models/SettlementResolutionModel.cs | 复核裁决费用检查，保持既有规则 |
| Services/SettlementResolutionService.cs | 原生扣费与实际写入边界 |
| Services/SettlementAllocationService.cs、Notifications/SettlementElectionMapNotification.cs、Presentation/SettlementElectionNotificationItemVM.cs | 正式通知生命周期及导航 |
| Patches/SettlementAllocationPatches.cs、必要局部 Patch | 原生强制决议语义、VM 调度和活动状态适配 |
| Presentation/SettlementElectionVM.cs、SettlementElectionVMMixin.cs | 必须完成选择、结果关闭、原生 UI 状态同步 |
| UI/SettlementElection.xml、SettlementElectionPrefabExtension.cs | 关闭按钮、注入与可见性 |
| Diagnostics/SettlementAllocationDiagnostics.cs、现有语言文件 | 必要日志和汉化 |

不要求为了目录清单新增无职责文件；沿用 Main.cs 的 PatchAll(assembly) 及 UIExtenderEx 注册，不另建 Install 入口。Behavior 维护 Campaign 事件及既有保存入口；Coordinator 编排，Model 计算，Service 修改游戏状态，Presentation 展示和发起动作，Patch 最小适配。不得引入新的独立待处理决议列表、业务存档、循环依赖或额外随机恢复系统。

日志遵守 AGENTS.md：英文源文本及中文本地化，分类简洁规范（中文括号内不超过五字），正常业务及实体相关日志仅玩家当前王国，系统级错误保留，不按每帧/每次 hover/预览刷屏。关键点包括正式通知发布、选举实际开始（手动或超时）、国王强制处理的实际进入、确认和结算、资格失效与异常失败阶段。遵守文件级职责注释及公共/复杂接口 XML 文档要求。

## 十、验收标准

| 编号 | 验收内容 |
|---|---|
| T01 | git 工作区预检、职责与注释符合 AGENTS.md，编译通过 |
| T02 | 新决议申领阶段最长3日，国王也不会因申领到期直接进入正式投票 |
| T03 | 申领确认/拒绝/超时后立即发布正式通知，截止在1～3游戏日 |
| T04 | 无申领询问的玩家王国决议正确进入正式阶段 |
| T05 | 正式通知创建、查询、刷新、普通确认询问均不计算 AI 选举 |
| T06 | 普通封臣截止前点击通知、确认后才计算 AI 投票 |
| T07 | 可取消进入正式 UI 前的普通确认询问，之后仍可主动参与 |
| T08 | 正式通知右键移除不等于弃权，可从王国封地入口重新进入 |
| T09 | 普通封臣未打开 UI 到期自动选举、无玩家普通票及费用 |
| T10 | 玩家已申领但超时未投票，仍为申领者，可获 AI 支持和获封 |
| T11 | 其他 AI 王国在既定截止时间直接计算并结算 |
| T12 | 玩家国王截止前可主动进入 UI |
| T13 | 玩家国王到期未处理，本体 MapScreen 自动打开王国界面 |
| T14 | 强制确认无取消按钮，不依赖手动点击通知 |
| T15 | 战斗、游戏菜单等状态下保持本体安全导航限制，恢复后能处理 |
| T16 | 多项决议顺序处理，既不会反复打开空王国界面，也不会重叠弹窗 |
| T17 | 正式 UI 活动状态同步到原生 IsActive，导航锁定生效 |
| T18 | 正式投票时无关闭按钮，ESC、王国快捷键、导航退出无效 |
| T19 | 正式选举期间战役时间不推进 |
| T20 | 确认快捷键（如适配）与按钮都只提交一次 |
| T21 | 玩家支持/弃权可正确确认；国王必须完成合法裁决 |
| T22 | 玩家国王普通投票到最终裁决期间不能正常退出或重新抽票 |
| T23 | 无人申领、无有效普通票时可以正常裁决/结算，不形成空 UI 死锁 |
| T24 | AI 投票按实际开始时影响力与本体特长费用选择可负担档位 |
| T25 | AI 申领预算、合作意愿、玩家申领约束及所有合法获封范围不变 |
| T26 | 普通投票及裁决费用预览正确，玩家无力支付的选项禁用 |
| T27 | 扣费瞬间余额变化不拒绝整个决议，使用本体扣费语义 |
| T28 | 结算前非法玩家操作不被标记为已经实际写入，允许合法选择 |
| T29 | 写入开始后异常不自动重放，日志标明失败阶段 |
| T30 | 封地、影响力、关系、原生完成事件正确结算且不重复 |
| T31 | 最终结果展示正确，关闭后原生活动状态、导航和 UI 刷新恢复 |
| T32 | 决议取消、资格变化、异常 VM 销毁时必要清理有效 |
| T33 | 待投票存档读档保持截止及申领状态，不提前计算；已完成决议不重放 |
| T34 | 通知类型与保存 ID 不变，无新增业务存档字段 |
| T35 | XML 输出、XPath、Mixin、Harmony 检查与真实 Gauntlet UI 加载通过 |
| T36 | 1～3 及10个以上候选人的横向滚动、支持者、最后一项选择正常 |
| T37 | 原生封地收回前置决议、政策、战争、和平及其他决议正常 |
| T38 | 原生总督任命弹窗正常，接管关闭时原生 UI 正常 |
| T39 | 日志及本地化符合 AGENTS.md，无重复刷屏 |
| T40 | 受控测试开关保留，未完成游戏内验收不默认启用接管 |

## 十一、交付与限制

执行 `dotnet build --no-restore` 对实际 ModifiedPolitics csproj 的编译检查（若本机依赖缺失，明确 BLOCKED），核对 git diff、XML 及本地化。汇报实际修改文件、实际本体调用链适配、关键测试结果（PASS/FAIL/BLOCKED）及偏离本方案的决定。未执行的游戏内测试不得标记 PASS；不自动部署、提交或推送。

本方案以用户已确认的时间与交互规则为准；正式通知剩余时间展示、超时后保留申领意愿、结果阶段确认关闭属于对现有规则的具体化。真实 UI 注入接口、原生活动状态适配的最小 Patch 位置及异常处理细节以实际编译与游戏测试为准。没有独立验证当前代码在真实游戏中的运行状态。不得把 V1.0 的长期快照恢复策略重新纳入施工。
