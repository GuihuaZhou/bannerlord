# ModifiedPolitics 封地分配系统第五批施工方案 V1.0

## 一、施工目标

在前四批基础上完成玩家交互及完整业务闭环：正式投票地图通知、玩家正式投票、全部主动申领氏族展示、候选人横向滚动、影响力档位选择、玩家与AI投票汇总、玩家国王最终裁决、推翻议会结果费用展示、最终获封结果、统一结算及整体联调。

保留本体封地分配界面整体视觉风格；横向列表参考本体 Clan/Fiefs 总督任命弹窗。不限制合法获封氏族及主动申领氏族数量。不重新实现前三、四批业务模型，不通过原生 KingdomElection 重新计算选举，不影响其他类型王国决议。遵循 AGENTS.md，优先复用通用UI组件及现有Mod基础设施。

## 二、施工依据

仓库：`GuihuaZhou/bannerlord`。方案制定时HEAD：`b63418a377f849fc5ba58cc320758680a5bac766`。施工前重新检查最新HEAD、工作区状态及适用的AGENTS.md。

### 2.1 本体反编译源码

| 文件（code/ 下） | 参考内容 |
|---|---|
| KingdomDecisionsVM.cs | 王国决议入口、生命周期 |
| KingdomManagementVM.cs | 王国界面导航及决议调用 |
| DecisionItemBaseVM.cs | 原生投票交互及阶段控制 |
| SettlementDecisionItemVM.cs | 封地信息展示 |
| DecisionOptionVM.cs | 候选人卡片及投票档位 |
| DecisionSupporterVM.cs | 支持者展示 |
| DecisionSupporterGridWidget.cs | 支持者头像列表 |
| KingdomDecisionPopupWidget.cs | 裁决结果动画及关闭 |
| KingdomDecisionMapNotification.cs | 正式投票地图通知 |
| KingdomVoteNotificationItemVM.cs | 正式投票导航 |
| ClanCardSelectionPopupVM.cs | 横向卡片选择交互 |
| ClanCardSelectionInfo.cs | 卡片选择数据结构 |
| ClanCardSelectionItemInfo.cs | 候选卡片数据 |
| ClanCardSelectionItemPropertyInfo.cs | 卡片属性展示 |
| ScrollablePanel.cs | 滚动容器 |

### 2.2 本体GUI源码

```text
code/GUI/Prefabs/
├── KingdomManagement/Decision/
│   ├── KingdomDecision.xml
│   └── KingdomDecisionOptionItem.xml
└── Clan/
    ├── ClanFiefs.xml
    └── ClanCardSelectionPopup.xml
```

分别参考正式投票主界面、候选人卡片及横向滚动容器。

### 2.3 现有Mod参考源码

`ModifiedPolitics/ModifiedPolitics/SettlementAllocation/`、`KingdomFief/UI/`、`KingdomClan/UI/`、`Main.cs`。参考现有 UIExtenderEx 注册、PrefabExtension、ViewModelMixin。仅参考总督任命UI结构，不复用其业务逻辑；不得修改本体反编译源码。

## 三、代码组织

```text
SettlementAllocation/
├── Behaviors/SettlementAllocationBehavior.cs
├── Coordinators/SettlementAllocationCoordinator.cs
├── Models/
│   ├── SettlementAllocationModel.cs
│   └── SettlementResolutionModel.cs
├── Services/
│   ├── SettlementAllocationService.cs
│   └── SettlementResolutionService.cs
├── Domain/
│   ├── ClanVote.cs
│   ├── PlayerClaimState.cs
│   ├── SettlementElectionResult.cs
│   └── SettlementResolutionResult.cs
├── Notifications/
│   ├── SettlementClaimMapNotification.cs
│   └── SettlementElectionMapNotification.cs
├── Presentation/
│   ├── SettlementClaimNotificationItemVM.cs
│   ├── SettlementElectionNotificationItemVM.cs
│   ├── SettlementElectionVM.cs
│   ├── SettlementElectionOptionVM.cs
│   └── SettlementElectionVMMixin.cs
├── UI/
│   ├── SettlementElection.xml
│   ├── SettlementElectionOption.xml
│   └── SettlementElectionPrefabExtension.cs
├── Patches/
├── Persistence/
└── Diagnostics/
```

建议组织，可按实际接入调整，不创建无实际职责的文件。

| 组件 | 职责 |
|---|---|
| Behavior | Campaign事件、申领状态及通知生命周期 |
| Coordinator | 投票阶段、玩家操作、国王裁决及结算调度 |
| Model | 投票费用、合法性、支持率及裁决费用计算 |
| Service | 地图通知及实际业务结算 |
| Domain | 投票与选举结果数据 |
| Presentation | 展示、处理玩家UI操作 |
| UI | XML布局及组件绑定 |
| Patch | 本体UI及业务入口适配 |
| Persistence | 地图通知类型注册 |
| Diagnostics | 日志及诊断 |

Presentation不得直接修改氏族影响力、关系、封地归属及原生决议列表，实际操作统一通过Coordinator及Service。

## 四、完整业务流程

```text
原生封地分配决议创建
  ↓ 第二批：玩家申领地图事件
确定正式投票时间
  ↓ 第三批：计算AI申领及投票
判断是否需要玩家参与
  ├─ 不需要：AI国王裁决 → 第四批统一结算
  └─ 需要：正式投票地图通知 → 玩家普通投票
             ↓ 汇总完整选举结果
             ├─ AI国王自动裁决
             └─ 玩家国王手动最终裁决
             ↓ 第四批统一结算
          展示最终获封结果 → 清理通知及运行时状态
```

其他王国不经过玩家UI；所有王国共用国王裁决及结算接口。

## 五、正式投票地图通知

### 5.1 创建条件

在 Coordinator.PrepareElection() 完成第三批选举快照计算后，判断玩家是否仍需普通投票或是否为本次国王裁决者。仅需玩家交互时创建。未到 TriggerTime 不创建、不允许提前投票。

### 5.2 通知数据

新增 `SettlementElectionMapNotification : InformationData`，参考 `KingdomDecisionMapNotification`，优先保存原生 SettlementClaimantDecision 对象引用，准确区分同一封地不同批次决议。不重复保存投票快照、费用、选举结果及申领状态。原生 CampaignInformationManager 管理存档；扩展 SettlementAllocationSaveDefiner，保留所有已有ID、枚举及SyncData Key。

### 5.3 通知内容

标题「封地分配」，示例「瓦兰迪亚王国正在举行肖农的封地分配会议，请参与正式投票。」使用 `NotificationIdentifier = "vote"` 及 `event:/ui/notification/kingdom_decision`，全部文本本地化。

### 5.4 点击通知

参考 `NavigationHandler.OpenKingdom(decision)`。点击前检查玩家仍属于该王国、决议仍存在且未取消、已经到期、玩家仍具相应投票或裁决权限、游戏状态允许打开王国界面。不复制完整导航系统。

### 5.5 通知关闭

申领通知右键移除表示不主动申领；正式投票通知右键移除不等于正式弃权，不能代替国王裁决。保留决议并提供重新进入的入口，优先王国封地界面待处理决议入口。不因每次HourlyTick重复创建已主动关闭的通知。决议完成、取消或玩家离开王国时移除通知。

### 5.6 防止重复通知

使用 `InformationDataExists<T>(predicate)` 检查同一决议。核实原生王国决议通知发布入口，避免原生封地分配通知与Mod通知并存。拦截仅针对接管的 SettlementClaimantDecision，其他原生通知不变。

## 六、原生王国决议UI接入

### 6.1 保留入口

继续使用 `KingdomDecisionsVM.HandleDecision()`、`KingdomDecisionsVM.RefreshWith()`，将第一批拦截改为转接独立UI，而非跳过或调用原生 SettlementDecisionItemVM。

### 6.2 接入逻辑

其他决议走原生逻辑。接管决议检查阶段：未到期提示不可投票；等待普通投票打开Mod投票界面；等待国王裁决打开Mod裁决界面。ForceDecideDecision 不能绕过时间限制。

### 6.3 UI扩展方式

沿用 Main.cs 中 UIExtenderEx，建议 `BaseViewModelMixin<KingdomDecisionsVM>` 挂载 SettlementElectionVM，PrefabExtension 添加专用弹窗。CurrentDecision 为 DecisionItemBaseVM 类型，不允许不安全类型转换或强行继承会创建 KingdomElection 的VM。正确协调原生 IsActive 与Mod弹窗状态；打开时不得同时弹出其他原生决议，关闭后恢复调度与刷新。核实实际Prefab根节点和Mixin绑定能力。

### 6.4 原生待处理决议列表

区分业务调度/原生选举执行（继续过滤）与玩家导航/待处理封地状态（展示真实状态）。Mod入口由Coordinator判断到期。不得简单恢复全部过滤，防止原生提前执行；不得因隐藏接管决议允许重复收回或分配提案。

## 七、正式投票界面

### 7.1 整体布局

保留本体左右布局：左侧封地信息、图片、繁荣度等原生属性；右侧候选人卡片、头像旗帜、支持者、支持率及20/60/100影响力档位；底部横向滚动条、当前影响力、弃权与确认。左侧参考 SettlementDecisionPanel 与 SettlementDecisionItemVM，不增加无关属性。

### 7.2 横向滚动列表

参考 `code/GUI/Prefabs/Clan/ClanCardSelectionPopup.xml`。原生结构：

```text
ScrollablePanel
├── ClipRect
│   └── NavigatableListPanel
│       └── 候选氏族卡片
└── HorizontalScrollbar
```

XML结构参考（并非完整可直接使用的XML）：

```xml
<ScrollablePanel ClipRect="ClipRect"
    InnerPanel="ClipRect\ItemList"
    HorizontalScrollbar="HorizontalScrollbar"
    AutoHideScrollBars="true">
  <Children>
    <Widget Id="ClipRect" ClipContents="true">
      <Children>
        <NavigatableListPanel Id="ItemList"
            DataSource="{DecisionOptionsList}"
            WidthSizePolicy="CoverChildren"
            StackLayout.LayoutMethod="HorizontalLeftToRight" />
      </Children>
    </Widget>
    <ScrollbarWidget Id="HorizontalScrollbar"
        AlignmentAxis="Horizontal" Handle="HorizontalScrollbarHandle" />
  </Children>
</ScrollablePanel>
```

固定可见区域、固定卡片宽度、从左到右动态排列、裁剪溢出内容、能滚到最后一项、候选较少自动隐藏滚动条、保持选中项可见、支持原生鼠标及手柄导航。不压缩全部卡片宽度，不在滚动或分页时重新计算AI投票。

### 7.3 候选人卡片

参考 KingdomDecisionOptionItem.xml：氏族名称 Clan.Name、领袖头像 Clan.Leader、原生旗帜、支持者 SettlementElectionResult.Votes、票数 GetVoteCount、支持率 GetSupportRate、三个支持档位、Model/Coordinator合法性、Presentation临时选中状态。优先复用 DecisionSupporterVM、DecisionSupporterGridWidget，超过默认可见数量保留“+N”，Tooltip查看实际支持者及力度。

### 7.4 不复用原生投票VM

DecisionItemBaseVM、SettlementDecisionItemVM、DecisionOptionVM 与 KingdomElection 高度耦合。新增独立VM，仅参考属性名、图标、Brush、Tooltip及布局。

## 八、玩家普通投票

### 8.1 候选范围

仅展示 `election.ClaimantClans`，未主动申领者不进入普通投票候选列表。

### 8.2 玩家已主动申领

只能支持自己或弃权，可选择不同影响力档位。其他候选人仍显示但不可投票。弃权不撤销申领，仍属于ClaimantClans并可获其他氏族支持。

### 8.3 玩家未主动申领

NotClaim或未进入询问时，可支持任一主动申领者或弃权，不允许临时加入申领候选列表或投给非申领者。不主动申领不等于失去投票权。

### 8.4 档位

| 投票力度 | 基础影响力 | 票数 |
|---|---:|---:|
| 弃权 | 0 | 0 |
| 轻度支持 | 20 | 1 |
| 强烈支持 | 60 | 2 |
| 全力支持 | 100 | 3 |

实际费用通过 `decision.GetInfluenceCostOfSupport(Clan.PlayerClan, supportWeight)`，保留 FlexibleEthics 等修正。UI显示实际费用，影响力不足档位禁用并解释。AI申领预算10%不限制玩家自由选择。

### 8.5 选举预览

实时预览投入、贡献票数、加入玩家投票后的票数及支持率。不实际扣费，不修改原AI记录，不重新调用随机申领或合作意愿计算。

### 8.6 确认投票

建议统一接口：

```csharp
bool SubmitPlayerVote(SettlementClaimantDecision decision,
    Clan target, Supporter.SupportWeights weight);
```

Coordinator检查决议有效、正式投票到期、玩家具普通投票资格、确实等待玩家投票、目标符合申领约束、档位合法及影响力足够。弃权允许target为null。通过后加入现有结果，不直接扣费。

### 8.7 无人申领

无有效候选人时建议跳过无意义的普通投票选择，按第四批由国王从全部合法氏族裁决。玩家国王手动裁决，AI国王自动裁决。

## 九、选举结果汇总

复用 `SettlementElectionResult` 的 EligibleClans、EligibleVoters、ClaimantClans、NonClaimantClans、Votes、RequiresPlayerVote、TotalVotes、HighestVoteClans、RecommendedClan。

采用不可变结果替换：原AI快照 + 玩家ClanVote → 完整SettlementElectionResult。复用现有构造函数及支持率计算，不重新随机AI投票。确认弃权同样标记已完成；替换 `_elections` 中对应快照，RequiresPlayerVote=false，重新计算票数、最高票与推荐对象。AI国王立即裁决结算，玩家国王进入最终裁决。

## 十、玩家国王裁决界面

### 10.1 候选范围

展示 `election.EligibleClans`，包括主动申领、未主动申领及符合资格的王族，不受普通候选数量或范围限制。

### 10.2 候选卡片

复用横向滚动界面，不再显示普通投票档位。展示氏族名称、领袖头像旗帜、是否申领、议会支持者、完整票数及支持率、议会推荐标记、推翻费用、当前可授予状态。未申领者即使0票也可选择。

### 10.3 裁决费用预览

扩展 SettlementResolutionModel，提供无随机、无游戏状态修改的预览接口。调用：

```csharp
Campaign.Current.Models.ClanPoliticsModel
    .GetInfluenceRequiredToOverrideKingdomDecision(
        popularOption, overridingOption, decision);
```

保留第四批归一化支持点数语义，不擅自改为原始票数。最高票并列选任一最高票不视为推翻；无人申领或零票无推翻费用。核实本体玩家国王专属分支，确保不重复计算已确认的普通投票费用。预览与最终结算同一套逻辑。

### 10.4 国王影响力检查

玩家国王承担普通投票实际费用 + 推翻费用。普通投票实际费用取决于最终获封对象。UI分别展示普通费用、裁决额外费用、总费用（例如20、25、45，仅示例）。不能只检查推翻费用；不足时禁止确认。

### 10.5 玩家裁决接口

```csharp
bool SubmitPlayerRuling(SettlementClaimantDecision decision, Clan recipient);
```

验证玩家仍为统治氏族、普通投票已结束、目标合法、当前允许裁决、费用可支付、决议未结束。确认后进入第四批结算，不调用AI随机裁决。

### 10.6 第四批模型调整

从当前 Calculate() 提取公共Outcome适配、议会推荐、费用及关系计算。AI国王沿用第四批公式，玩家国王使用明确选择，之后统一生成 SettlementResolutionResult。不得分别实现两套费用和关系公式。

## 十一、最终结算及结果展示

### 11.1 复用第四批Service

调用 `SettlementResolutionService.Execute(...)`，顺序保持：封地转移 → SupportStatusOfFinalDecision → 影响力扣除 → 原生SecondaryEffects → 氏族关系 → 移除决议 → 完成事件 → 清理申领及缓存。继续对全部其他主动申领氏族产生反对关系惩罚。

### 11.2 玩家参与标记

`CampaignEventDispatcher.Instance.OnKingdomDecisionConcluded(decision, chosenOutcome, isPlayerInvolved)`。真实完成普通投票或亲自裁决标记true，纯AI为false。

### 11.3 结果界面

显示最终获封氏族、领袖及旗帜、议会最终支持率、是否推翻、玩家实际费用。参考 KingdomDecisionPopupWidget 的 IsKingsDecisionDone 及延迟 FinalDone 事件，动画只负责展示及关闭，不重复结算。注意其依赖 KingdomDecisionOptionWidget；复用成本过高可独立实现但保留本体风格。

### 11.4 结果生命周期

完成事件会清理 `_elections`，结果界面应持有本次只读展示结果，不在结束后重新查询待处理决议。关闭后释放UI对象，刷新王国封地、氏族及决议界面。

## 十二、界面关闭、存档及恢复

### 12.1 尚未确认投票

关闭不提交临时选择、不扣费、不默认弃权，保留决议并允许重新打开。同一Campaign中继续使用缓存AI结果。

### 12.2 已确认普通投票

玩家国王已确认普通投票但尚未裁决时，保留运行时完整结果；重新打开直接进入裁决，不重复提交。UI销毁不影响Coordinator中的确认结果。

### 12.3 存档约束

| 数据 | 保存位置 |
|---|---|
| 原生决议 | Kingdom.UnresolvedDecisions |
| 玩家申领意愿 | _playerClaimStates |
| 正式投票时间 | TriggerTime |
| 地图通知 | CampaignInformationManager |

前四批不新增独立业务存档结构；第三批 `_elections` 不跨读档保存，本版保持。

### 12.4 读档恢复行为

未结算决议保留原TriggerTime、申领意愿及有效通知，重新建立运行时选举快照。读档可能重新产生AI申领及投票结果；玩家在确认普通投票后、国王裁决前保存并读档，也需要重新完成普通投票。这是明确限制，不宣称完整跨读档恢复。不未经批准新增选举快照或玩家正式投票存档字段。

### 12.5 减少中间阶段存档问题

尽量在同一连续界面会话内完成两阶段，复用原生王国决议暂停行为，不全局禁止存档。若要求已确认投票跨读档保存，单独提出存档设计变更并等待确认。

### 12.6 完成后读档

已完成决议不得再次出现或重复结算。

## 十三、合法性变化及重复结算保护

第四批 `_resolutionAttempts` 和 `_resolving` 分别用于结算尝试及重入保护。

### 13.1 玩家操作前重新检查

决议存在、玩家仍属于对应王国、投票及裁决资格、候选人合法性、影响力足够。失效操作拒绝并提示原因。

### 13.2 结算前失败

尚未执行实际结算，仅因影响力不足或非法点击失败时，允许重新选择。不得因一次无效点击永久加入 `_resolutionAttempts`。快照不合法（例如氏族离开）时提示状态变化，通过统一入口重新准备合法结果；仅必要状态变化可重新准备，不因刷新或预览重复随机。

### 13.3 结算开始后失败

实际易主、扣费或关系修改开始后禁止自动重试整个结算，保留重入保护、记录失败阶段。不擅自增加回滚、补偿、全局冻结；部分结算失败在验收报告明确记录。

## 十四、其他原生决议兼容性

仅接管准确类型 `typeof(SettlementClaimantDecision)`。SettlementClaimantPreliminaryDecision、KingdomPolicyDecision、DeclareWarDecision、MakePeaceKingdomDecision、ExpelClanFromKingdomDecision、KingSelectionKingdomDecision 及其他决议均保留原生流程。

验证前置封地收回决议及其后续正式分配、政策及外交等原生决议、原生投票通知、总督任命弹窗；现有氏族关系Patch不与Mod结算重复执行。不得全局替换所有决议横向列表，仅作用于接管封地决议。

## 十五、日志及本地化

扩展 SettlementAllocationDiagnostics：正式通知创建Info、打开UI Debug、确认投票或弃权Info、普通投票结束Info、开始国王裁决Info、确认获封或推翻Notice、条件失效Warn、UI注册或结算失败Error。

中文模板示例：

```text
[封地分配] 肖农的正式投票已经开始，等待玩家投票。
[封地分配] 玩家支持戴·科万，承诺投入60影响力，贡献2票。
[封地分配] 玩家完成普通投票，进入国王裁决阶段。
[封地分配] 玩家国王决定将肖农授予戴·莫拉恩，额外裁决费用25影响力。
[封地分配] 肖农分配完成，最终获封氏族为戴·莫拉恩。
```

正常业务日志仅玩家所在王国；全局UI注册及接管失败保留系统级错误。英文基础文本与中文本地化完整，不在C#硬编码中文。不因悬停、预览、滚动或每帧刷新重复打印。遵循AGENTS.md注释规范。

## 十六、正式接管控制

保持 `SETTLEMENT_ALLOCATION_PHASE_ONE_TEST` 受控开发开关，先完成开发及测试。正式启用前确认：必要Patch安装、通知类型注册、TriggerTime访问器、Outcome访问器、UI加载、纯AI完整结算、玩家普通投票结算、玩家国王裁决结算、其他原生决议兼容。不能只因编译通过而默认开启。游戏内验证未完成则保留受控开关并报告BLOCKED，不擅自修改正式存档。

## 十七、验收标准

| 编号 | 验收项目 |
|---|---|
| T01 | ModifiedPolitics编译通过 |
| T02 | 代码职责符合AGENTS.md |
| T03 | 正式投票地图通知按时创建 |
| T04 | 申领阶段与正式投票阶段正确区分 |
| T05 | 正式投票通知不会重复创建 |
| T06 | 点击正式投票通知正确打开王国界面 |
| T07 | 未到TriggerTime不能提前投票 |
| T08 | 候选人卡片保留本体视觉风格 |
| T09 | 普通投票展示全部主动申领氏族 |
| T10 | 1～3个候选人布局正常 |
| T11 | 超过3个候选人能够横向滚动 |
| T12 | 10个以上候选人仍可正常查看 |
| T13 | 可以滚动并选择最后一个候选人 |
| T14 | 支持者头像及数量正常显示 |
| T15 | 支持率及票数显示正确 |
| T16 | 玩家主动申领时仅支持自己或弃权 |
| T17 | 玩家未申领时可以支持其他申领者 |
| T18 | 影响力不足的投票档位正确禁用 |
| T19 | 本体费用特长修正正确显示 |
| T20 | 投票预览不扣除实际影响力 |
| T21 | UI刷新不重新随机AI投票 |
| T22 | 玩家确认投票正确汇入选举结果 |
| T23 | 玩家弃权正确结束普通投票阶段 |
| T24 | 无申领者时正确进入国王裁决 |
| T25 | AI国王使用第四批既有裁决模型 |
| T26 | 玩家国王可以选择全部合法氏族 |
| T27 | 玩家国王可以选择未申领氏族 |
| T28 | 国王裁决费用预览正确 |
| T29 | 普通投票费用与裁决费用不重复扣除 |
| T30 | 实际结算费用与UI预览一致 |
| T31 | 关系结算仍覆盖全部其他申领者 |
| T32 | 封地转移及原生完成事件正确执行 |
| T33 | 最终获封结果正常显示 |
| T34 | 结果动画不会重复执行结算 |
| T35 | 关闭未确认投票界面不会自动弃权 |
| T36 | 重新打开界面保持运行时投票结果 |
| T37 | 正式投票通知关闭后仍能重新进入决议 |
| T38 | 决议取消后UI及通知正确清理 |
| T39 | 尚未结算的决议能够按既定限制读档恢复 |
| T40 | 已完成决议读档后不重复结算 |
| T41 | 玩家更换王国或失去裁决权时正确处理 |
| T42 | 结算前非法操作不会永久阻塞决议 |
| T43 | 实际结算开始后不会自动重复执行 |
| T44 | 纯AI王国仍正常完成封地分配 |
| T45 | 原生其他王国决议正常工作 |
| T46 | 原生总督任命横向列表不受影响 |
| T47 | 不新增未经批准的业务存档字段 |
| T48 | 日志、本地化及注释符合项目规范 |

按实际测试标记PASS、FAIL或BLOCKED，不将未运行的游戏内测试标记为PASS。

## 十八、施工交付要求

1. 实际新增及修改文件列表。
2. UIExtenderEx挂载位置及Prefab修改方式。
3. 横向滚动结构及本体参考来源。
4. 正式通知及王国界面导航链路。
5. 玩家投票加入现有AI快照的方式。
6. 玩家国王及AI国王统一结算模型。
7. 界面关闭、重新打开及读档恢复行为。
8. 检查git diff。
9. 实际编译结果。
10. 游戏内测试结果。
11. 未验证事项、已知限制及实际方案差异。
12. 不自动部署。
13. 不自动提交Commit。

完整流程：申领意愿 → 正式投票 → 国王裁决 → 影响力结算 → 氏族关系结算 → 封地分配完成。全部必要验收通过后才正式启用接管。

## 本版设计决定与待验证事项

| 事项 | 本版处理 |
|---|---|
| 横向滚动 | 参考原生总督任命弹窗 |
| 投票主界面 | 保留本体封地分配布局 |
| 玩家正式投票VM | 独立实现，不调用KingdomElection |
| 玩家国王裁决 | 同一界面，切换候选范围及操作按钮 |
| 正式投票通知右键关闭 | 不视为弃权 |
| 无人申领 | 跳过无意义的普通投票选择 |
| 新增业务存档结构 | 暂不增加 |
| 正式接管 | 完整验收通过后开启 |

读档时重新计算尚未完成的正式选举，是本版需要明确接受的限制。如要求正式投票结果及已确认投票跨读档完全一致，需另外讨论存档结构。UI挂载、导航及原生Widget复用依据反编译源码确定方向，尚未进行实际游戏内验证，施工必须重点验证接口。本文是聊天版施工方案的文字整理，交互布局演示未嵌入Markdown；业务要求、章节及验收项目保留。
