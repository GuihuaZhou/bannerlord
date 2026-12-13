# ModifiedPolitics：修复王国政策投票只显示标题的 UI 绑定问题

> Codex 实施方案｜2026-12-11｜针对当前 Git 源码，不是旧封地分配设计的重新实现。
>
> 目标仓库：`GuihuaZhou/bannerlord`，默认分支 `main`，本地工作目录 `D:\workspace\bannerlord`。
>
> 本方案编写时实际读取的远端 HEAD：`e989586e8ac4c30666bf9de36e8f80412ae01d7d`（`fix(ModifiedTroops): refine Ghilman equipment and expand armor variants`，提交时间 2026-12-11 12:37:14 UTC）。关键文件均按该 SHA 读取。实施前以本地真实工作树为准，若有更新必须核对差异，不能盲目覆盖。

## 0. 给 Codex 的执行指令

完整读取本方案以及根目录 `AGENTS.md`，完成源码核查、最小修复、结构测试、回归检查及编译，并报告实际结果。不要只回复分析或伪代码。遵守当前仓库规则，保留已有未提交修改。不要求重构整个封地分配系统；不要自行扩大范围。除非用户另行授权，不提交、不推送、不部署，不改游戏存档。运行游戏的验证若当前环境无法执行，明确标记 BLOCKED，并提供可复现步骤；不能用静态校验或构建成功冒充运行时验收。

本任务的核心交付是：恢复所有本体王国投票面板，包括政策投票；同时保留 Mod 自定义封地投票的现有流程、布局、四档投入及裁决机制。关键改动应集中于 `SettlementElectionPrefabExtension.cs`，辅助修改仅限针对性的结构检查、必要的状态诊断和测试。方案中示例代码表达具体实现方向，须根据当前本地 API 和实际源文件整合，不允许将整份旧代码覆盖到新版本。

---

## 1. 用户现象和验收目标

### 1.1 故障

玩家参加普通王国政策投票，进入正式投票窗口后：

- 背景的王国管理界面变暗；
- 顶部显示“王国决策”；
- 左侧政策说明、右侧投票卡片、投票阶段、影响力消耗及确认按钮全部不可见。

这不是仅某个政策选项文字丢失，也不是单一按钮布局问题。截图指向整个 native popup 分支未正常显示。由于本体正式投票会限制导航，空白窗口还可能造成玩家无法通过通常的 ESC/切换界面退出。

### 1.2 目标

1. 普通政策决议继续由本体产生、调度、初始化及结算，并正确显示原版投票 UI。
2. 其他本体决议复用同一 `KingdomDecision` prefab 时不再因 Mod UI 改造丢失内容。
3. 自定义封地投票只显示其自身标题、候选卡片及确认流程，不叠加原版标题或候选面板。
4. 两个投票分支共享外层遮罩，但其可见性控制必须落在正确的 DataSource 作用域。
5. 修复不引入双重选举、重复扣除影响力、重复决议事件、跳过决议、提前解锁导航或保存兼容性改变。
6. 继续支持现有四档封地投票、费用报价、裁决及低影响力处理；禁止将其回退到旧版三档 UI。

### 1.3 分析可信度与边界

已经在上述 Git 快照确认：错误的父级属性被直接写入切换 DataSource 的原版 popup 节点，静态结构与截图高度吻合；但是尚未取得实际运行时 Gauntlet 绑定错误日志，尚不能宣称唯一根因已经通过游戏实测证实。本方案将它作为第一修复目标。若修复后症状仍存在，按第 10 节进一步定位，不要叠加猜测性的补丁。

---

## 2. 实施前核查（必须执行）

从仓库根目录运行：

```powershell
Set-Location D:\workspace\bannerlord
git rev-parse --show-toplevel
git branch --show-current
git rev-parse HEAD
git status --short
git log -5 --oneline
Get-Content .\AGENTS.md
Get-ChildItem .\ModifiedPolitics -Filter AGENTS.md -Recurse
```

如发现当前目录适用的额外 `AGENTS.md`，也需阅读。远端快照中未发现 ModifiedPolitics 专属 AGENTS 文件。不要执行 `git reset --hard`、`git checkout --` 或未经授权的 pull/rebase；最新本地版本与本文基线不同时，先确认相关文件是否已经修复，并调整实施步骤。

### 2.1 文件清单

以下 `P/` 在本文中表示 `ModifiedPolitics/ModifiedPolitics/`，并非真实目录名。

| 文件 | 核查目的 | 修改预期 |
|---|---|---|
| `P/SettlementAllocation/UI/SettlementElectionPrefabExtension.cs` | 原版 prefab 读取、合并、作用域错误、预检、fallback | 必改 |
| `P/SettlementAllocation/Presentation/SettlementElectionVMMixin.cs` | 父级属性、刷新、关闭及 VM 生命周期 | 最小诊断；不改变状态公式 |
| `P/SettlementAllocation/UI/SettlementElection.xml` | 自定义子级 DataSource、IsOpen、结果回调 | 默认不改 |
| `P/SettlementAllocation/UI/SettlementElectionInfoPanel.xml` | 左侧自定义内容 | 不改 |
| `P/SettlementAllocation/UI/SettlementElectionOptionItem.xml` | 四档投票卡片和原有节点引用 | 不改 |
| `P/SettlementAllocation/Presentation/SettlementElectionVM.cs` | AskToOpen、Open、CheckLive、RefreshBindings、CloseInternal | 只读核查 |
| `P/SettlementAllocation/Patches/SettlementAllocationPatches.cs` | HandleDecision、RefreshWith、OnFrameTick、Confirm、Close 的 Harmony 语义 | 默认不改 |
| `P/SettlementAllocation/Coordinators/SettlementAllocationCoordinator.cs` | IsEnabled、Handles、native fallback 和选举 ownership | 不改 |
| `P/SettlementAllocation/Diagnostics/SettlementAllocationDiagnostics.cs` | 当前日志规范、复用位置 | 必要时新增 UI 专用 helper，避免混入经济计算 |
| `P/Utils/ModLogger.cs` | FileDebug/FileInfo/FileWarn/FileError | 不改 logger 本身 |
| `P/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml` | 新增日志字符串的汉化与占位符 | 若有新模板则改 |
| `P/Main.cs`、`P/ModifiedPolitics.csproj` | UIExtender 注册、依赖和资源输出位置 | 默认不改 |
| `ModifiedPolitics/tests/` | 现有测试风格及业务回归 | 新增一个 UI 结构测试 |
| `code/KingdomDecisionsVM.cs` | 原版决议及 VM 生命周期 | 只读 |
| `code/DecisionItemBaseVM.cs` | 选项初始化、结算、完成回调 | 只读 |
| `code/GauntletKingdomScreen.cs` | Confirm/ESC/导航限制 | 只读 |
| `code/KingdomDecisionPopupWidget.cs` | FinalDone 事件和结果动画 | 只读 |
| `code/GUI/Prefabs/KingdomManagement/Decision/KingdomDecision.xml` | 原版结构、属性和内部节点路径 | 只读 |
| `code/KingdomDecision_UI_CallChain_Index.md` | 本体调用关系参考 | 只读 |

### 2.2 确认实际运行版本

- `code/` 是反编译参考，不是当前游戏运行时读取的 XML 或 Mod 编译输入。
- `SettlementElectionPrefabExtension.LoadFragment()` 实际读取 `BasePath.Name/Modules/SandBox/GUI/Prefabs/KingdomManagement/Decision/KingdomDecision.xml`。比较安装目录的 XML 与仓库镜像（哈希及结构）；若不同，以实际安装 XML 验证目标节点。
- 当前项目 `netstandard2.0`，`Bannerlord.UIExtenderEx` 版本 `2.13.0`，`Lib.Harmony` 版本 `2.4.2`（以本地 csproj 为准）。如需验证 DataSource 属性绑定语义，可利用本机 DLL 和反编译工具检查 Gauntlet loader/binding 的真实实现；不要假造 API、路径语法或引擎日志。
- 确认实际部署的 DLL、PDB、资源目录是否对应本地编译输出。Mod DLL 的静态 `Lazy` prefab 缓存不会因为切换存档自动重建，运行时回归必须完整退出并重新启动游戏进程。

---

## 3. 已确认的本体调用链

### 3.1 正式投票初始化

```text
KingdomVoteNotificationItemVM → OpenKingdom(decision)
  → KingdomNavigationElement / KingdomState
  → GauntletKingdomScreen.OnActivate
  → KingdomDecisionsVM.HandleDecision(curDecision)
    → 玩家确认参加（InquiryData）
    → KingdomDecisionsVM.RefreshWith(decision)
      → GetDecisionItemBasedOnType(decision)
        → KingdomPolicyDecision → new PolicyDecisionItemVM(...)
        → DecisionItemBaseVM 初始化选举、选项、支持者、消耗
      → CurrentDecision = 已初始化的 VM
      → CurrentDecision.SetDoneInputKey(...)
  → KingdomDecisionsVM.OnFrameTick()
    → IsActive = IsCurrentDecisionActive
  → Gauntlet KingdomDecision prefab 渲染
```

证据（基线文件行号，仅供定位）：

- `code/KingdomDecisionsVM.cs:19-25`：`IsCurrentDecisionActive` = `CurrentDecision != null && CurrentDecision.IsActive`。
- `:96-139`：HandleDecision 检查原版参与条件、发出确认询问。
- `:142-158`：单家族决议走直接结算加结果询问；普通多家族决议创建 CurrentDecision。单家族没有正式候选面板是原版正常行为，不得误判为 bug。
- `:190-211`：封地、封地预选、驱逐、政策决议各有独立 native VM。
- `code/DecisionItemBaseVM.cs:45-54, 107-131`：初始化 `DecisionOptionsList`，调用 `KingdomElection.StartElection()`、`DetermineOfficialSupport()`，最后设置 `IsActive=true`。
- `code/KingdomDecisionsVM.cs:168-178`：OnDecisionOver 刷新王国数据、Finalize 当前 VM、清空 CurrentDecision、恢复检查队列。

### 3.2 导航、确认和结果动画

`code/GauntletKingdomScreen.cs:53-71` 在 `Decision.IsActive` 时锁定导航，并把 Confirm 交给 `CurrentDecision.ExecuteFinalSelection()`。后续非投票分支才处理通常的退出操作。`KingdomDecisionPopupWidget` 的 `IsKingsDecisionDone` 会启动原版结果动画计时，并触发 `FinalDone`；XML 绑定到 `ExecuteDone`。因此本次必须保留 popup 的 widget 类型、事件绑定、结果动画及原版 `IsActive` 生命周期。

不得通过修改 ESC、强制 `IsActive=false`、自动确认或自动结算绕开空白窗口。这些做法会掩盖 UI bug 并改变决议的执行语义。

---

## 4. 当前 Mod 的业务接管边界（核对后保留）

### 4.1 接管只识别精确封地归属决议

`SettlementAllocationCoordinator.cs:45-54`：

```csharp
internal bool IsEnabled =>
    SettlementAllocationPatches.IsReady
    && SettlementResolutionModel.IsReady
    && SettlementElectionPrefabExtension.IsReady;

internal bool Handles(KingdomDecision decision)
{
    return IsEnabled && decision?.GetType() == typeof(SettlementClaimantDecision);
}
```

`SettlementAllocationPatches.cs:349-375`：`BeforeHandle()` 先检查自定义投票是否已打开；然后对非接管决议返回 `true`，使 Harmony 执行原版方法。接管的决议由自定义 VM 处理。以下行为均应保持：

| 场景 | 预期业务所有者 |
|---|---|
| 普通政策决议，未打开自定义投票 | 本体 |
| 宣战/议和/联盟/驱逐/国王选举等非接管决议 | 本体（其他既有模块补丁照常执行） |
| `SettlementClaimantPreliminaryDecision` | 本体，不属于精确接管类型 |
| 精确 `SettlementClaimantDecision` 且接管就绪 | ModifiedPolitics |
| 预检失败导致接管不就绪 | 既有 fallback 路径，不新增切换规则 |
| 自定义投票正在打开 | 既有互斥规则，不允许本体投票覆盖该窗口 |

### 4.2 FrameTick 和自定义投票生命周期

`SettlementAllocationPatches.cs:129-143` 的 Prefix 调用 `view?.CheckLive()`，在 `IsOpen` 或 `IsAsking` 时阻止原版 tick；Postfix 调用 `SettlementElectionVMMixin.RefreshVisibility(__instance)`。`KingdomConfirmPatch` 只在原版 `CurrentDecision == null` 且自定义窗口打开时处理 Confirm。`KingdomClosePatch` 保护打开的自定义窗口。

这些并不是已定位的 DataSource 缺陷。不要调整 Prefix 的执行次序、返回值、Transpiler 匹配数量、队列过滤、取消判断或通知机制；如果后续运行时发现另一个独立缺陷，单独报告，不在本 UI 修复中混入业务变更。

`SettlementElectionVM.IsOpen` 由 `_election != null` 决定，`IsResult` 由 `_result != null` 决定。`CloseInternal()` 释放订阅并刷新绑定后触发 `Closed`，mixin 的 `OnClosed()` 刷新显示状态并调用原版刷新回调。保留整个流程。

---

## 5. 根因：对错误 DataSource 作用域设置可见性

### 5.1 原版 prefab 的作用域

`code/GUI/Prefabs/KingdomManagement/Decision/KingdomDecision.xml:7-16` 的核心结构：

```xml
<Widget IsVisible="@IsActive" IsEnabled="true">
  <Children>
    <Widget>
      <Children><TextWidget Text="@TitleText" /></Children>
    </Widget>
    <KingdomDecisionPopupWidget DataSource="{CurrentDecision}"
        Command.FinalDone="ExecuteDone" IsKingsDecisionDone="@IsKingsDecisionOver">
      <!-- 所有 native 决议内容 -->
    </KingdomDecisionPopupWidget>
  </Children>
</Widget>
```

注意 `DataSource="{CurrentDecision}"` 使 popup 的本地绑定处于 `DecisionItemBaseVM`（具体为 `PolicyDecisionItemVM` 等）的上下文，而不是外层 `KingdomDecisionsVM`。原版 `DecisionType`、`DecisionOptionsList`、`CanEndDecision`、`IsKingsDecisionOver`、`ExecuteDone` 都是该子级上下文的内容。

### 5.2 当前错误代码

基线 `SettlementElectionPrefabExtension.cs:61-68`：

```csharp
root.SetAttribute("IsVisible", "@IsElectionOverlayVisible");
foreach (var branch in new[] { title, popup })
{
    branch.SetAttribute("IsVisible", "@IsNativeElectionVisible");
    branch.SetAttribute("IsEnabled", "@IsNativeElectionVisible");
}
children.AppendChild(document.ImportNode(election, true));
```

与此同时，`SettlementElectionVMMixin` 是 `BaseViewModelMixin<KingdomDecisionsVM>`，其中声明 `IsElectionOverlayVisible` 和 `IsNativeElectionVisible`。这两个属性属于父 VM。

| 节点 | 实际 DataSource | 注入的属性 | 静态检查 |
|---|---|---|---|
| 公共遮罩 | KingdomDecisionsVM | IsElectionOverlayVisible | 作用域正确 |
| 原版标题 | KingdomDecisionsVM | IsNativeElectionVisible | 作用域正确 |
| 原版 popup | CurrentDecision（PolicyDecisionItemVM 等） | IsNativeElectionVisible | **错误：在子 VM 查找父级属性** |
| Mod popup | SettlementElectionVM | IsOpen、IsResult | 作用域正确 |

截图恰好表现为前两者可见、第三者不可见。实际绑定失败的缺省行为、具体日志及是否存在其他运行时因素需通过游戏验证，不在本文件中声称已经观察到了异常堆栈。

### 5.3 为什么既有预检没有发现

`ValidateBindings(election)` 仅验证自定义 fragment：滚动容器、卡片、四档按钮、mixin 属性、VM 属性和 commands。它能确认 `IsNativeElectionVisible` 确实存在于 mixin，却没有验证合成后的 native popup 是否在正确作用域引用该属性。XML 能解析、属性存在、编译通过均不等于运行时绑定正确。

---

## 6. 实施阶段一：修复 native 分支结构（核心必改）

### 6.1 采用父级包装容器，不跨作用域绑定

在 `SettlementElectionPrefabExtension.LoadFragment()` 中，用一个不声明 `DataSource` 的普通透明 `Widget` 包裹原版标题和原版 popup。由该父级包装容器绑定 `@IsNativeElectionVisible`。外层遮罩继续绑定 `@IsElectionOverlayVisible`，自定义 popup 继续绑定自己的 `@IsOpen`。

禁止在 `DataSource="{CurrentDecision}"` 的 popup 本体添加 `@IsNativeElectionVisible`。也不要为了绕过该问题而删除 `DataSource="{CurrentDecision}"`、把同名属性复制到每一种原版决议 VM、伪造跨作用域表达式，或去修改本体 DLL / XML。

生成结构（示意，实际必须完整保留 native 原有属性与子节点）：

```xml
<Prefab>
  <Constants>...</Constants>
  <Window>
    <Widget WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent"
            Sprite="BlankWhiteSquare_9" Color="#000000CC"
            IsVisible="@IsElectionOverlayVisible" IsEnabled="true">
      <Children>
        <Widget Id="ModifiedPoliticsNativeElectionBranch"
                WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent"
                IsVisible="@IsNativeElectionVisible" IsEnabled="@IsNativeElectionVisible"
                DoNotAcceptEvents="true">
          <Children>
            <!-- 原版标题节点，原样移动 -->
            <Widget>...</Widget>
            <!-- 原版 popup，原样移动 -->
            <KingdomDecisionPopupWidget DataSource="{CurrentDecision}"
                WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent"
                Command.FinalDone="ExecuteDone" IsKingsDecisionDone="@IsKingsDecisionOver">
              ...
            </KingdomDecisionPopupWidget>
          </Children>
        </Widget>
        <!-- 自定义 popup 原样导入 -->
        <KingdomDecisionPopupWidget DataSource="{SettlementElection}"
            IsVisible="@IsOpen" IsEnabled="@IsOpen"
            IsKingsDecisionDone="@IsResult" Command.FinalDone="ExecuteDone">
          ...
        </KingdomDecisionPopupWidget>
      </Children>
    </Widget>
  </Window>
</Prefab>
```

包装节点不额外绘制背景，不设 Sprite/Brush，不设固定尺寸、Margin 或位置偏移；伸展至公共遮罩的完整尺寸，避免改变原版布局。`DoNotAcceptEvents="true"` 的目的是让透明包装节点自身不抢输入；实施时核实本体同类容器的使用方式和运行时鼠标/手柄行为，不能误用 `DoNotPassEventsToChildren` 或使内部按钮失去事件。可按已验证的原版惯例调整包装节点自身的事件属性，但不得阻止子节点接收事件。

### 6.2 推荐最小 C# 实现

保留原有 `LoadFragment()` 中的加载、fallback 克隆、资源 inline、常量合并、四档预检和反射兼容性检查。仅替换原先 `foreach (var branch in new[] { title, popup })` 的属性注入部分，并在返回前校验合成结构。

可提取内部静态 helper，便于测试调用真实生产代码。以下为可直接整合的核心逻辑示例（若当前代码已更新，调整命名及参数）：

```csharp
private const string NativeBranchId = "ModifiedPoliticsNativeElectionBranch";

/// <summary>
/// Keeps the native visibility binding on the KingdomDecisionsVM scope;
/// moving the original nodes preserves CurrentDecision's own bindings.
/// </summary>
internal static XmlElement WrapNativeElectionBranch(
    XmlElement children, XmlElement title, XmlElement popup)
{
    if (children == null || title == null || popup == null ||
        !ReferenceEquals(title.ParentNode, children) ||
        !ReferenceEquals(popup.ParentNode, children) ||
        ReferenceEquals(title, popup))
        throw new InvalidDataException("Invalid native election branch nodes.");

    if (popup.Name != "KingdomDecisionPopupWidget" ||
        popup.GetAttribute("DataSource") != "{CurrentDecision}" ||
        title.HasAttribute("DataSource"))
        throw new InvalidDataException("Unexpected native election data source.");

    var document = children.OwnerDocument;
    if (document.SelectSingleNode("//*[@Id='" + NativeBranchId + "']") != null)
        throw new InvalidDataException("Native election branch already exists.");

    // Preserve native relative ordering; reject unexpected extra element
    // siblings rather than silently leaving another visible UI branch.
    var elements = new List<XmlElement>();
    foreach (XmlNode node in children.ChildNodes)
        if (node is XmlElement element)
            elements.Add(element);
    if (elements.Count != 2 || !ReferenceEquals(elements[0], title) ||
        !ReferenceEquals(elements[1], popup))
        throw new InvalidDataException("Unexpected native election branch layout.");

    var branch = document.CreateElement("Widget");
    branch.SetAttribute("Id", NativeBranchId);
    branch.SetAttribute("WidthSizePolicy", "StretchToParent");
    branch.SetAttribute("HeightSizePolicy", "StretchToParent");
    branch.SetAttribute("IsVisible", "@IsNativeElectionVisible");
    branch.SetAttribute("IsEnabled", "@IsNativeElectionVisible");
    branch.SetAttribute("DoNotAcceptEvents", "true");

    var branchChildren = document.CreateElement("Children");
    branch.AppendChild(branchChildren);
    children.InsertBefore(branch, title);
    // Both nodes are from the same XML document; AppendChild moves them.
    branchChildren.AppendChild(title);
    branchChildren.AppendChild(popup);
    return branch;
}
```

生产调用方式：

```csharp
root.SetAttribute("IsVisible", "@IsElectionOverlayVisible");
var nativeBranch = WrapNativeElectionBranch(children, title, popup);
var managedBranch = (XmlElement)document.ImportNode(election, true);
children.AppendChild(managedBranch);
ValidateComposedElectionBindings(root, nativeBranch, managedBranch);
return (document, true);
```

注意事项：

- 示例中的 `List<XmlElement>`、`InvalidDataException` 等命名空间当前文件已经使用；不要新增不必要的包。
- 当前原版根节点直接包含两个元素子节点（标题和 popup）。严格检查适用于基线；如果安装 XML 不同，必须先确认新增节点的归属及如何安全包装，再决定更新结构合同。不得把第三方节点直接丢弃，也不得在未知结构下报告 Ready=true。
- `title`、`popup` 必须移动原节点，不重新手写原版内部内容；保留属性、文本、子树和内部相对路径。`XmlDocument` 不同文档的自定义 fragment 必须通过 ImportNode 导入。
- 不应给原版 `title` 或 `popup` 新增上述父级属性。即使标题单独绑定父属性在技术上可用，也应统一通过包装容器管理，避免两处可见性状态不一致。
- 现有 `PrefabExtensionReplacePatch`、`Id`、`GetPrefabExtension()` 返回 clone 的语义维持不变。不要在运行时直接编辑游戏安装目录的原版 prefab。
- 自定义 popup 和 native wrapper 必须是同一个外层 `Children` 的兄弟节点，绝不能把自定义 popup 放进 native wrapper，否则 native=false 时自定义投票也会被隐藏。

### 6.3 核对 Widget 相对路径与输入命中

移动整个 native popup 子树并不会改变其内部节点间的相对层级，但会改变其到外层 root 的祖先距离。必须检查原版 subtree 中 `..\\`、`WidgetToCopyHeightFrom`、`ScopeParent`、`CollectionParent`、`WidgetToHideIfEmpty` 等路径，确认它们未越过 native popup 到原根节点。若某条路径跨过新增 wrapper，基于实际 Gauntlet 路径解析做最小必要适配，并记录理由，不能机械地替换所有路径。

基线包含原版 `ParentContainer`、`NavigationForcedScopeCollectionTargeter`、选项模板及各面板选择器；自定义 fragment 也使用部分同名局部 ID 与 CollectionID。验证两个分支的相对路径、导航 scope 和命中测试互不干扰；本次不主动改写原版 scope ID、控件类型或事件。若确有全局 ID 冲突或不可见分支拦截输入的运行时证据，单独定位相关属性，不盲目重命名所有 ID。

---

## 7. 实施阶段二：增加合成后结构预检与 fallback 验证

### 7.1 检查实际合成的 DOM，而非只检查 C# 属性存在

在 `LoadFragment()` 最终 return 前新增 `ValidateComposedElectionBindings(...)`，可使用现有 `RequiredElement`。建议将方法保持为独立内部 helper，使测试可直接调用。必须覆盖以下不变量：

| 编号 | 不变量 |
|---|---|
| B01 | 根遮罩唯一，`IsVisible="@IsElectionOverlayVisible"`，未切换到子 VM；原 `IsEnabled` 保留 |
| B02 | native wrapper 唯一，直接位于根 Children 下；无 DataSource，父级显示/启用属性均正确 |
| B03 | native wrapper 的 Children 中恰有原版标题及 native popup，次序保持 |
| B04 | native popup 唯一，`DataSource="{CurrentDecision}"`；其 `IsVisible`/`IsEnabled` 不得被设置为父级属性 |
| B05 | native popup 保留 `Command.FinalDone="ExecuteDone"`、`IsKingsDecisionDone="@IsKingsDecisionOver"` |
| B06 | 自定义 popup 唯一，直接位于根 Children 下且在 native wrapper 之外 |
| B07 | 自定义 popup 的 `DataSource="{SettlementElection}"`、`IsVisible="@IsOpen"`、`IsEnabled="@IsOpen"`、`IsKingsDecisionDone="@IsResult"` 和 `Command.FinalDone="ExecuteDone"` 保持 |
| B08 | `@IsNativeElectionVisible` 只出现在 native wrapper 自身的两个属性中；不出现在任何已经切换 DataSource 的节点及其子树 |
| B09 | 原版所有 `*DecisionPanel`、DecisionType 判断、投票选项列表、按钮及动画绑定仍存在（与原版实际 XML 比较） |
| B10 | 保留当前自定义 `DecisionSupportStrengthListPanel` 与 `FourthStrength` 及全部四档 VM/Command 预检 |

实现时检查 `@IsElectionOverlayVisible` 只绑定在根节点，并确认该根节点未另外声明使作用域变化的 DataSource。可通过 XPath 断言结构，使用明确的 `InvalidDataException` reason 描述失配点。示例：

```csharp
var nativePopup = RequiredElement(nativeBranch,
    "./Children/KingdomDecisionPopupWidget[@DataSource='{CurrentDecision}']");
if (nativeBranch.HasAttribute("DataSource") ||
    nativeBranch.GetAttribute("IsVisible") != "@IsNativeElectionVisible" ||
    nativeBranch.GetAttribute("IsEnabled") != "@IsNativeElectionVisible" ||
    nativePopup.GetAttribute("IsVisible") == "@IsNativeElectionVisible" ||
    nativePopup.GetAttribute("IsEnabled") == "@IsNativeElectionVisible")
    throw new InvalidDataException("Native election visibility scope mismatch.");
```

示例只是 B02/B04 的核心断言，不能替代全套检查。检查唯一性时限定合理的结构上下文，并通过 DOM 节点引用核对父子关系。不要使用易混淆的 `.//Widget[1]` 来选择不确定的后代节点。

### 7.2 不破坏现有原子 fallback

当前 `LoadFragment()` 先保存原版 XML 克隆，再修改另一个 document；异常时 `return (fallback, false)`。保留此行为：任何 composition 或预检失败时，不发布半成品、不返回 Ready=true；如果原版 XML 已成功取得，fallback 必须仍是原始 native prefab，包含原始 `IsVisible="@IsActive"` 且没有 custom wrapper/fragment。

测试需比较原始 fallback 和 source XML 的 `DocumentElement.OuterXml`（相同 XML 解析选项）或规范化 DOM。禁止直接在 fallback DOM 上移动节点。

原版文件不存在/无法读取时，当前 fallback 可能仍为 null，这是现有更早的异常边界。本次不得未经核查声称已解决该情形，不另行实现全局动态反注册或强行改原版资源。若本地 UIExtenderEx 对 null fallback 的处理不明，单独记录风险；不改变既有接管 readiness 或存档中的未完成决议。

`SettlementAllocationCoordinator.IsEnabled` 已依赖 prefab readiness；不要绕过该检查以强制启用 Mod。也不要在一次会话中随意切换已接管决议的业务所有者，避免重复结算。测试 fallback 使用独立测试 fixture 或临时隔离测试环境，而不是破坏正式存档或游戏安装目录。

### 7.3 保留最新四档逻辑

截至本方案 HEAD，`ValidateBindings(election)` 已检查：

- `DecisionSupportStrengthListPanel[@Id='StrengthWidget' and @CurrentIndex='@CurrentSupportWeightIndex']`；
- `ButtonWidget[@Id='FourthStrength' and @Command.Click='ExecuteFourth' and @IsSelected='@SelectedFourth']`；
- `Fourth`、`CanFourth`、`SelectedFourth`、`CurrentSupportWeightIndex`、`SponsorVoteWeight`；
- `ExecuteFourth`。

这些检查及现有常量合并、滚动面板、封印 widget、支持者 commands 均应完整保留。新增预检不是将当前 `ValidateBindings()` 替换为旧版实现。

---

## 8. 实施阶段三：生命周期核查与关键诊断日志

### 8.1 保持现有可见性计算

`SettlementElectionVMMixin.cs:43-58` 当前逻辑：

```csharp
bool overlay = _vm.IsCurrentDecisionActive || SettlementElection.IsOpen;
bool native = _vm.IsCurrentDecisionActive && !SettlementElection.IsOpen;
_vm.IsActive = overlay;
// 分别在值变化时通知 IsElectionOverlayVisible / IsNativeElectionVisible
```

对于本次绑定错误，该公式不是故障的主要原因，默认保持不变。不要把 `_vm.IsActive` 当成 `native` 的输入，因为它是共享遮罩及导航锁的输出，而不是本体决议活跃状态的权威来源。不要令 custom `IsAsking` 自动等于 `IsOpen`，否则确认参加的 Inquiry 阶段也可能出现空遮罩。

| 状态 | CurrentDecision.IsActive（null 按 false） | 自定义 IsOpen | 公共遮罩/IsActive | native wrapper | custom popup |
|---|---:|---:|---:|---:|---:|
| 空闲 | false | false | false | false | false |
| 本体参加询问（尚未建立正式 VM） | false | false | false | false | false |
| 本体正式投票 | true | false | true | true | false |
| 本体结果动画，native VM 仍 active | true | false | true | true | false |
| 本体 ExecuteDone 后、结果 Inquiry 中 | false | false | false | false | false |
| 自定义参加询问（IsAsking） | false | false | false | false | false |
| 自定义正式投票 | false | true | true | false | true |
| 自定义结果动画（IsResult） | false | true | true | false | true |
| 自定义关闭 | false | false | false | false | false |
| 两种正式 VM 同时 active（异常状态） | true | true | true | false | true |

最后一行只用于诊断，不是新增支持的正常状态。保持现有互斥保护；不要自行关闭原版决议、清除队列、调用结算或删除存档数据。若实际发生，记录异常并单独分析。

### 8.2 日志应当用于证明故障层级

按 `AGENTS.md` 第 7 节，采用现有 `ModLogger` 的 file-only 日志，必要时在 `SettlementAllocation/Diagnostics` 中增加 `SettlementElectionUiDiagnostics.cs` 或向现有 diagnostics helper 增加独立方法。不要在 `Main.cs` 注册新的全局事件，也不要让日志触发选举计算或改变状态。

建议两类日志：

**A. 合成预检生命周期（每进程一次）**

- 结构校验成功时 FileInfo：记录 native DataSource、wrapper ID、custom DataSource、原版 popup 数量、预检成功。此记录表示 XML DOM 合成通过，不表示 Gauntlet 运行时绑定验证成功。
- 失败时保留既有 `MP_ElectionPrefabError` 和 FileError，补足具体失败 reason（现有 catch 会记录 exception.Message）。区分已取得原版 fallback 与原版文件本身不可用；若需要新增提示，使用可定位的独立模板，禁止重复输出同一异常。

**B. 王国决议显示状态切换（每次实际变化一次）**

在 `SettlementElectionVMMixin.RefreshVisibility()` 中，捕获已有状态更新前后的变化，更新完成后只在显示模式改变、native VM 实例切换、或者首次发现异常状态时记录快照。使用实例字段做去重，不使用进程级静态 Campaign/Clan/Settlement 引用，不在每帧写日志，不保留已销毁的 VM 作为全局缓存。

建议字段：

| 字段 | 来源 / 要求 |
|---|---|
| Kingdom | 玩家当前王国显示名称；无王国时跳过常规场景日志 |
| Mode | Idle / Native / Managed / Overlap（技术值） |
| PreviousMode | 上次记录的模式 |
| NativeVM | `_vm.CurrentDecision?.GetType().Name`，如 PolicyDecisionItemVM |
| NativeActive | `_vm.IsCurrentDecisionActive` |
| NativeOptions | `_vm.CurrentDecision?.DecisionOptionsList?.Count`，无 VM 记为 N/A，而非误报 0 |
| ManagedOpen | `SettlementElection.IsOpen` |
| ManagedAsking | `SettlementElection.IsAsking` |
| ManagedResult | `SettlementElection.IsResult` |
| OverlayVisible | 本次计算的 overlay |
| NativeVisible | 本次计算的 native |
| NavigationActive | `_vm.IsActive`，不是声称已经观测到导航锁的真实值 |

若需要具体决议类型而不只是 VM 类型，可在 `BeforeHandle` 的非接管分支记录现有 `curDecision.GetType().Name`，但优先使用已经可读的 VM 类型，不为日志增加反射读取私有 `_decision` 或引入新的决议跟踪系统。需要名称时使用已经准备好的 UI 文本（如 CurrentDecision.TitleText），不要调用 `new KingdomElection(...)` 或重复执行 `GetGeneralTitle()`、模型计算。

建议模板（示例为中文日志渲染结果，并非 C# 硬编码）：

```text
[决议界面] 王国=瓦兰迪亚，模式=Native，原模式=Idle，本体VM=PolicyDecisionItemVM，本体激活=True，选项数=3，自定义打开=False，自定义询问=False，自定义结果=False，遮罩=True，本体可见=True，导航激活=True
[决议界面] 王国=瓦兰迪亚，模式=Idle，原模式=Native，本体VM=无，本体激活=False，选项数=不适用，自定义打开=False，自定义询问=False，自定义结果=False，遮罩=False，本体可见=False，导航激活=False
```

选项数 `3` 仅为示例，不作为全部政策决议的固定断言。实际选项取决于原版决议、弃权选项及身份。

日志建议使用 FileInfo 记录正常开关/切换，FileWarn 记录首次异常重叠；更细的调查性探针使用 FileDebug。禁止在屏幕提示框刷 UI 诊断。英文基础文本和技术 reason code 使用稳定命名；若新增 `TextObject` 键，在 `ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml` 添加对应翻译并检查占位符完全一致、ID 不重复。示例键名：`MP_ElectionUiCompositionReady`、`MP_ElectionUiVisibilityChanged`、`MP_ElectionUiOverlap`，实施前搜索仓库避免冲突。类别中文长度尽量不超过五字。

### 8.3 可选的立即刷新：只有实测需要才做

目前自定义 AskToOpen 的确认回调调用 Open，原版 RefreshWith 设置 CurrentDecision；后续 tick 会统一刷新可见性。首次进入正式 UI 至下一帧之间存在正常的刷新时序。先完成 wrapper 修复并测试；若日志确证由于刷新通知未及时发出而持续空白，再考虑在已有入口或成功打开之后补充调用现有 `RefreshVisibility()`。不新增高频 Postfix 链、不改原版初始化顺序，不手工向子级 VM 发不存在的父级属性通知。

---

## 9. 实施阶段四：自动化测试和编译

### 9.1 新增生产结构回归测试

建议新增 `ModifiedPolitics/tests/Test-KingdomDecisionPrefabBindings.ps1`，与已有测试组织方式保持一致。测试应优先验证真实的 production composition 代码，不要只用 PowerShell 重写一份相同算法，再测试复制品。

可选实现路径：

1. 编译后通过反射调用新提取的 `WrapNativeElectionBranch` 和 `ValidateComposedElectionBindings`。使用 `code/GUI/Prefabs/KingdomManagement/Decision/KingdomDecision.xml` 加载 XmlDocument 作为 fixture，加载实际 Mod `SettlementElection.xml` 的根 fragment，并调用真实 helper。
2. 若反射装载 `PrefabExtensionReplacePatch` 需要游戏/UIExtenderEx 程序集，按现有测试和 csproj 中实际 DLL 位置设置解析路径；依赖不全必须明确失败或 BLOCKED，禁止跳过测试后打印 PASS。
3. 若现有安装资源路径和测试环境允许，可把 `LoadFragment()` 的文档合并部分提取为一个接收已加载 XmlDocument 的可测试方法，再用真实代码覆盖 Inline、ComposeConstants、ValidateBindings、wrapper 和 composed validation。保留生产 `LoadFragment()` 的真实 I/O、反射校验、异常捕获、fallback 及 Lazy 缓存语义。仅在确有测试必要时提取，不重构整个 UIExtender 框架。
4. 若自动化只能调用 wrapper + composed validation，则报告该覆盖范围；真实完整 `LoadFragment()`、fallback 的集成路径及 Gauntlet 绑定仍需分别验证。

测试建议采用断言失败即 throw、`$ErrorActionPreference = 'Stop'` 的既有风格，明确输出每组 PASS，不依赖游戏 Campaign 对象或触发业务模型。对于必须先初始化游戏才能读取的类型/属性，不要以伪造未初始化业务对象来掩盖运行时要求。

### 9.2 自动化用例清单

| 编号 | 输入和操作 | 断言 |
|---|---|---|
| S01 | 原版 XML fixture | 能准确找到 root、title、native popup；保留原始 DOM 副本 |
| S02 | 调用实际 wrapper helper | B01–B08 成立；native/custom 同级互斥结构 |
| S03 | 比较移动前后的 title、popup | `OuterXml` 或规范化结构完全一致；原版 popup 的全部子树与属性保留 |
| S04 | 检查原版政策、宣战、议和等面板 | PolicyDecisionPanel 仍绑定 DecisionType=3；其他索引和面板不变 |
| S05 | 检查所有父级 visibility 引用 | `@IsNativeElectionVisible` 仅出现于 wrapper 两个属性，overlay 仅在公共根 |
| S06 | 检查自定义 fragment | `{SettlementElection}`、`@IsOpen`、`@IsResult`、FinalDone 保留 |
| S07 | 故意把错误 binding 加回 native popup | composed validation 必须拒绝，不能只检查 wrapper 存在 |
| S08 | 故意在 wrapper 加 DataSource | 必须拒绝 |
| S09 | 故意将 managed popup 放入 native wrapper | 必须拒绝 |
| S10 | 删除 native popup 的 FinalDone 或改 DataSource | 必须拒绝 |
| S11 | 原版缺失 title/popup、重复 popup、额外未知根元素或 wrapper 重复 | 必须按明确原因拒绝，而非静默产生错误 UI |
| S12 | 构造已读取 native 后的合成失败 | 若覆盖完整生产路径，Ready=false，fallback 未修改；否则标记该集成验证待执行 |
| S13 | 成功合成后再次从相同输入构造文档 | 不重复注入 wrapper、不污染原版 fixture；生产 clone 契约保持 |
| S14 | 最新四档自定义控件和 bindings | 现有预检仍检查第四档；无丢失/回退；实际加载验证完整 inline 后的节点 |
| S15 | 本地安装版 XML（可获得时） | 同一套结构测试对实际 native XML 通过，或明确报告版本差异 |
| S16 | XML 语言文件 | 可解析；新增翻译 ID 唯一，英文模板与汉化占位符一致 |

S03 是防止为了修复可见性而破坏原版内部内容的关键测试。S07 是必须保留的负例，直接覆盖本次故障机制。对变形用例使用独立 clone，禁止污染下一用例的基础 fixture。S12 如果无法直接调用完整生产路径，不允许以测试自己构造的 fallback 对象冒充生产 fallback 已验证。

### 9.3 构建及既有业务测试

在仓库根执行，具体参数以本地脚本为准：

```powershell
Set-Location D:\workspace\bannerlord
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj --no-restore -c Debug
```

`ModifiedPolitics.csproj` 存在对 `ModifiedArmy` 的 ProjectReference，构建依赖项目属于正常行为；禁止为了让 UI 修复编译通过而修改 ModifiedArmy 或新增项目依赖。若缺少 NuGet 恢复、游戏 DLL、PowerShell 运行时或 SDK，按实际报错处理并记录；不得把构建失败伪装为成功。

编译后运行新增测试以及现有封地业务测试（基线确实存在下列文件）：

```powershell
# 先确认所用 PowerShell 版本和脚本依赖；各脚本建议独立进程运行，
# 防止 Reflection.Assembly.LoadFrom 读取上一轮已加载的旧 DLL。
$tests = @(
    'Test-KingdomDecisionPrefabBindings.ps1',
    'Test-SettlementClaimApplication.ps1',
    'Test-SettlementCooperation.ps1',
    'Test-SettlementRelations.ps1',
    'Test-SettlementRuling.ps1',
    'Test-SettlementVoteTiers.ps1'
)
foreach ($test in $tests) {
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path '.\ModifiedPolitics\tests' $test)
    if ($LASTEXITCODE -ne 0) { throw "Test failed: $test (exit $LASTEXITCODE)" }
}
git diff --check
git status --short
git diff --stat
```

如果已有测试明确要求 `pwsh` 或特定 .NET 运行时，以其实际要求替换 `powershell.exe`；先读脚本，不要盲目宣称 PowerShell 5.1 与所有反射 API 兼容。测试应使用本次编译出的 DLL，不使用已部署的旧版本。

### 9.4 输出及部署验证

检查 `bin/Debug/netstandard2.0` 中的 DLL/PDB/资源输出，确认 `SettlementAllocation/UI/SettlementElection*.xml` 和 ModuleData 的复制规则正常。当前 csproj 使用 `CopyToOutputDirectory=PreserveNewest`。本次核心变更编译进 DLL，而不是仅替换 XML。

部署不属于默认授权。需要实际游戏回归时，由用户执行或另行明确授权：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File D:\workspace\bannerlord\tools\Deploy-Mods.ps1 -Modules ModifiedPolitics
```

如果尚未编译，可改用 `-Build -Modules ModifiedPolitics`，但不要在已完成构建后无意义重复构建。仓库脚本会校验已复制文件 SHA-256；不得手工覆盖其他 Mod 或复制 TaleWorlds 框架 DLL 到游戏模块目录。按 AGENTS.md，部署后验证实际目标 DLL/资源的哈希，并完整重启游戏。

---

## 10. 实施阶段五：运行时回归测试与未通过时的定位

### 10.1 测试环境和准备

使用与截图同版本的游戏、相同启用的 Mod 集合及测试存档备份。不要直接在唯一正式存档中反复触发决议或消耗影响力。优先使用已有待处理的政策决议；测试新增决议时利用本体正常提议入口。记录测试存档、玩家所在王国、玩家是普通领主还是统治者、游戏版本、DLL SHA-256 和本次 Mod 日志时间范围。

不要以新游戏偶然出现的单家族决议替代普通多家族正式投票测试。若某类决议在当前存档不存在，标记 BLOCKED，不伪造触发条件、UI 截图或实际结算记录。

### 10.2 运行时验收矩阵

| 编号 | 场景 | 必须观察的结果 |
|---|---|---|
| R01（关键） | 复现普通多家族政策投票，确认参加 | 背景遮罩、单一标题、政策说明、候选项、影响力投入、确认按钮均正常；无空白 |
| R02（关键） | 政策投票选择、切换投入、确认及结果 | 按钮与选项交互正常；本体费用、支持者、结果、动画及完成回调保持；只结算一次 |
| R03 | 普通领主取消参加非强制政策投票 | 不显示正式投票遮罩，原版取消行为不变；仍可正常进行后续游戏 |
| R04 | 玩家为统治者、必须处理的原版政策决议 | 能进入并完成原版裁决；原版不可取消约束保持 |
| R05 | 宣战与议和投票 | 原版左侧信息及右侧选项正常；WarDisposition 等既有补丁继续有效 |
| R06 | 驱逐家族、国王选举 | 各自原版面板及选项正常 |
| R07 | 联盟、呼叫参战、贸易协定 | 原版面板正常；适用于当前游戏版本可触发的决议 |
| R08 | ModifiedDiplomacy 复用 StartAllianceDecisionItemVM 的现有决议 | 现有自定义外交文字和原版投票流程不被 wrapper 破坏；可触发时验证 |
| R09 | 原版封地预选决议（非精确接管类型） | native SettlementDecisionPanel 正常；不误入 Mod 封地投票 |
| R10（关键） | Mod 封地投票，玩家接受参加 | 只显示自定义标题和候选卡片，无原版内容重叠；正常滚动、选择 |
| R11（关键） | 自定义封地投票四档投入 | 四档、报价、支持者和选择状态与修复前一致；第四档保持正常 |
| R12（关键） | 自定义封地投票结果、动画与关闭 | FinalDone 及 ExecuteDone 正常；只扣费和分配封地一次；遮罩消失 |
| R13 | 自定义投票询问取消/强制进入 | 非强制可取消；强制入口保留，IsAsking 不造成空白正式遮罩 |
| R14（关键） | 同一王国界面先本体后自定义投票 | 分支正确切换，没有旧标题、旧卡片、未释放导航锁或错误 Confirm |
| R15（关键） | 同一王国界面先自定义后本体投票 | 自定义关闭后恢复正常本体投票；无子 VM 的父级绑定异常 |
| R16 | 连续两个本体决议、连续两个自定义决议 | 正常完成/切换，实例生命周期和回调无重复 |
| R17 | 正式投票时按 ESC、快捷键及 Confirm；完成后再次操作 | 正式投票保留原版或 Mod 的导航约束；结束后恢复导航；不提前解锁 |
| R18 | 鼠标点击、悬浮提示、手柄/键盘导航（若支持） | wrapper 不拦截子节点事件，隐藏分支不抢焦点 |
| R19 | 关闭王国界面再打开、多次进入/读档 | 无残留遮罩或重复 VM mixin；完整重启后 prefab 重新生成 |
| R20 | 原版单家族决议 | 直接结算及结果 Inquiry 的原版行为不变；不强制显示候选面板 |
| R21 | 受控测试的 composition 预检失败 | 已取得原版 XML 时 fallback 保持原版，记录 Ready=false，不展示半合成 prefab；使用独立测试环境，不破坏正式存档 |
| R22 | 普通 AI-only 封地分配及非玩家参与决议 | 原有队列/结算行为不因 UI 改造改变；无新增高频全图日志 |

对 R01、R02、R10、R11、R12、R14、R15 至少保留代表性截图及对应日志。实际未执行的测试不得标 PASS。R02/R12 的扣费与归属检查用正常测试存档中的前后数值和既有结算日志，不通过额外调用结算模型制造证据。

### 10.3 关键失败分流表

修复后若仍然空白，按下表顺序检查；不要直接继续修改经济模型或猜测性地添加 Harmony Patch。

| 运行时表现 | 下一步检查 |
|---|---|
| `NativeVM=PolicyDecisionItemVM`、`NativeActive=true`、选项数正常、`NativeVisible=true`，但标题下仍空白 | 检查实际生效的合成 DOM、wrapper 的 DataSource、UIExtenderEx 是否采用新 prefab、绑定/渲染日志、其他 Mod 对该 prefab 的修改 |
| Native VM 为 null，非单家族决议却已确认参加 | 检查 `BeforeHandle` 是否拦截、RefreshWith 是否执行或抛异常、决议取消或参与条件；重点确认 IsOpen/IsAsking 实际值 |
| Native VM 存在但 `IsActive=false` | 检查本体 InitValues、ExecuteDone、决议已结算状态；区分真实故障与结果 Inquiry 的正常阶段 |
| NativeActive=true 但 NativeVisible=false，ManagedOpen=true | 检查异常重叠的状态和已有互斥条件；不直接重置 CurrentDecision |
| Overlay=true，NativeVisible=true，custom 标题/卡片仍叠加 | 检查 custom DataSource / IsOpen / 隐藏分支事件与可见性；不改业务队列 |
| 标题与整个遮罩也消失 | 检查 Mixin 注册、实例映射、RefreshVisibility 调用及 property change；确认是否落入 fallback |
| DOM 预检失败且 fallback 正常 | 根据具体异常 reason 修复 XML 结构或版本不匹配；不要强制 readiness=true |
| UI 正常显示但按钮不响应 | 核对 wrapper 自身事件属性、导航 scope、相对路径、隐藏分支命中测试；保留原版 Command 绑定 |
| 可以选择但结果动画/关闭异常 | 检查 `IsKingsDecisionDone` 与 `Command.FinalDone` 的正确 DataSource、原版与 custom ExecuteDone 回调；不要引入额外结算调用 |
| 部署后仍出现旧症状且日志完全没有新模板 | 检查实际加载 DLL 的路径、SHA-256、完整进程重启、实际启用的 Mod 版本 |

如需要临时导出最终合成 XML 诊断，优先通过测试调用生产 helper 生成快照，或在独立调试环境中一次性导出到明确的诊断目录；不要长期增加游戏每次启动的文件写入副作用，不要修改游戏原版 XML。若观察到另一个 Mod 同时替换 `KingdomDecision`，记录其补丁类型、加载顺序和实际最终 DOM，另行设计兼容，不将跨 Mod 兼容假设为已证实。

---

## 11. 不允许的修复方式与变更边界

- 不得把全部政策、外交、国王选举改用 `SettlementElectionVM`。
- 不得扩大 `Handles()` 匹配范围，或将 `SettlementClaimantDecision` 精确类型匹配换成所有 `KingdomDecision`。
- 不得为原版每个 DecisionItem VM 增加同名 visibility mixin 或复制父级业务状态。
- 不得删除 native popup 的 `DataSource="{CurrentDecision}"`、重写原版政策 VM、修改 `code/` 下的反编译代码或直接修改安装目录本体 XML。
- 不得重置 CurrentDecision、强行关闭窗口、提前设置 IsActive=false、自动投票或自动调用 ApplySelection 来掩盖 UI 空白。
- 不得修改 native/managed 队列 ownership、选举事件、AI 申请/投票、家族关系、费用计算、影响力档位、裁决规则或低影响力 fallback。
- 不得改动 SaveableTypeDefiner、SyncData keys、存档字段或决议序列化类型。
- 不得把最新第四档预检删掉或恢复为旧版 20/60/100 三档 UI。本次不讨论第四档的具体平衡参数。
- 不得为了测试额外引入运行时外部依赖、长期调试 Patch、每帧日志或全图日志。
- 不得自动部署、提交、推送或覆盖用户未提交修改。

---

## 12. 最终交付要求

### 12.1 源码交付

最小必要文件：

```text
ModifiedPolitics/ModifiedPolitics/SettlementAllocation/UI/
    SettlementElectionPrefabExtension.cs
ModifiedPolitics/tests/
    Test-KingdomDecisionPrefabBindings.ps1
```

预期辅助文件（依据实际实现选择，日志键需同步汉化）：

```text
ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Presentation/
    SettlementElectionVMMixin.cs
ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Diagnostics/
    SettlementElectionUiDiagnostics.cs     # 建议新文件名，非已有文件
    或 SettlementAllocationDiagnostics.cs # 复用时不必另建
ModifiedPolitics/ModifiedPolitics/ModuleData/Languages/CNs/
    modifiedpolitics-zho-CN.xml
```

如果为测试提取额外纯 XML helper，仍应放在 SettlementAllocation/UI 域内，不扩展到其他模块。每个新增或实质修改文件遵守 `AGENTS.md` 的文件头和函数级 XML 文档要求。额外文件变化须说明原因；禁止顺手格式化大批无关代码。

### 12.2 Codex 执行报告格式

提交最终报告时应包含：

1. 本地 branch、HEAD SHA 和初始 git status；与本文远端基线的差异（若有）。
2. 已核查的根因证据；明确是静态确认的作用域错误，还是已通过运行时日志确认。
3. 实际修改文件和方法；展示合成前后简化 XML 结构，解释为什么原版标题与 popup 不再跨 DataSource 绑定。
4. 新增结构预检、负例测试、fallback 验证的具体覆盖范围。
5. 关键日志模板、触发条件及去重策略；不要只给“已添加日志”的结论。
6. `git diff --check`、编译和每个测试的实际 PASS/FAIL/BLOCKED 及失败原因。
7. 运行时矩阵逐项结果；未运行游戏时统一明确标记 BLOCKED，不声称已经修复运行时表现。
8. 未改动的关键业务和存档边界；新增 wrapper 的相对路径/导航风险是否验证。
9. 用户下一步需要的部署命令（仅提供命令，不自行部署）与可复现运行时步骤。

建议最终状态分三层：

- **代码修复完成**：核心 DOM 结构改正，相关自动化检查通过。
- **构建可交付**：本次 Debug 构建及必要业务回归实际通过。
- **运行时验收完成**：关键矩阵通过，确认截图问题不再出现，自定义封地投票不回归。

前两层通过不代表第三层已完成。若当前执行环境不能进入游戏，在报告中清楚说明尚待用户实测。

用户另行要求提交时，可采用以下英文 commit message（以实际 diff 为准）：

```text
fix(ModifiedPolitics): restore native kingdom election visibility bindings
```

## 13. 方案编写的证据索引与限制

本方案按远端 `main` 的上述 SHA 读取关键源码，以下链接固定到同一快照，便于复查。实际实施时优先读取本地源文件，固定链接仅用于解释本方案的基线。

- [AGENTS.md](https://github.com/GuihuaZhou/bannerlord/blob/e989586e8ac4c30666bf9de36e8f80412ae01d7d/AGENTS.md)
- [SettlementElectionPrefabExtension.cs](https://github.com/GuihuaZhou/bannerlord/blob/e989586e8ac4c30666bf9de36e8f80412ae01d7d/ModifiedPolitics/ModifiedPolitics/SettlementAllocation/UI/SettlementElectionPrefabExtension.cs)
- [SettlementElectionVMMixin.cs](https://github.com/GuihuaZhou/bannerlord/blob/e989586e8ac4c30666bf9de36e8f80412ae01d7d/ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Presentation/SettlementElectionVMMixin.cs)
- [SettlementAllocationPatches.cs](https://github.com/GuihuaZhou/bannerlord/blob/e989586e8ac4c30666bf9de36e8f80412ae01d7d/ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Patches/SettlementAllocationPatches.cs)
- [SettlementAllocationCoordinator.cs](https://github.com/GuihuaZhou/bannerlord/blob/e989586e8ac4c30666bf9de36e8f80412ae01d7d/ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Coordinators/SettlementAllocationCoordinator.cs)
- [SettlementElection.xml](https://github.com/GuihuaZhou/bannerlord/blob/e989586e8ac4c30666bf9de36e8f80412ae01d7d/ModifiedPolitics/ModifiedPolitics/SettlementAllocation/UI/SettlementElection.xml)
- [SettlementElectionVM.cs](https://github.com/GuihuaZhou/bannerlord/blob/e989586e8ac4c30666bf9de36e8f80412ae01d7d/ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Presentation/SettlementElectionVM.cs)
- [ModifiedPolitics.csproj](https://github.com/GuihuaZhou/bannerlord/blob/e989586e8ac4c30666bf9de36e8f80412ae01d7d/ModifiedPolitics/ModifiedPolitics/ModifiedPolitics.csproj)
- [KingdomDecisionsVM.cs](https://github.com/GuihuaZhou/bannerlord/blob/e989586e8ac4c30666bf9de36e8f80412ae01d7d/code/KingdomDecisionsVM.cs)
- [DecisionItemBaseVM.cs](https://github.com/GuihuaZhou/bannerlord/blob/e989586e8ac4c30666bf9de36e8f80412ae01d7d/code/DecisionItemBaseVM.cs)
- [GauntletKingdomScreen.cs](https://github.com/GuihuaZhou/bannerlord/blob/e989586e8ac4c30666bf9de36e8f80412ae01d7d/code/GauntletKingdomScreen.cs)
- [原版 KingdomDecision.xml](https://github.com/GuihuaZhou/bannerlord/blob/e989586e8ac4c30666bf9de36e8f80412ae01d7d/code/GUI/Prefabs/KingdomManagement/Decision/KingdomDecision.xml)
- [Test-SettlementVoteTiers.ps1](https://github.com/GuihuaZhou/bannerlord/blob/e989586e8ac4c30666bf9de36e8f80412ae01d7d/ModifiedPolitics/tests/Test-SettlementVoteTiers.ps1)

方案编写阶段未读取本地未提交工作树、未运行游戏、未取得实际 Gauntlet binding 异常、未执行构建/部署/提交，也没有修改 Git 仓库。采用父级透明 wrapper、生产 DOM 校验、状态变化日志及测试矩阵是本方案提出的实施设计，不是已经合入的功能。实际事件属性及安装版 XML 兼容性需由 Codex 按上述流程验证。
