# ModifiedFamily：Clan/Member 原生界面恢复 Codex 实施方案

## 0. 任务目标与代码基线

- 仓库：`GuihuaZhou/bannerlord`，默认分支 `main`。
- 核查基线：`b5f80020d0929581513d4dba1a8915266c189647`（远端最新提交，2026-12-13 23:43:20 UTC+8，`feat(ModifiedFamily): unify fertility and count current couple children`）。[基线提交](https://github.com/GuihuaZhou/bannerlord/commit/b5f80020d0929581513d4dba1a8915266c189647)。
- 本地工作目录：`D:\workspace\bannerlord`。
- 本体 UI 权威参考：`code/GUI/Prefabs/Clan/ClanMembers.xml`（已按上述 SHA 实际读取）。
- 任务性质：单模块 UI 减法修复。一次完成源文件清理、构建、可执行静态检查和能够执行的测试，不引入替代 UI。

**最终要求：Clan → Member（家族 → 成员）页面除现有“联姻”按钮及其后续弹窗外，完全恢复本体布局与行为。** 保留现有联姻按钮在成员列表顶部、家族和同伴分类之前的位置（截图实际位于左侧列表）；不移动按钮，不重新设计其样式，不改弹窗内容。删除人物详情自定义滚动区、底部预留区域、收养按钮及其专用 VM 扩展。

本任务中的“其他修改全部干掉”限定为 ModifiedFamily 对 Clan/Member 主页面的额外 UI 修改，不意味着删除收养后台、其他场景通知、AI 联姻或新实现的全局生育机制。若其他模块也有对该页面的扩展，记录证据但不擅自修改其他模块。

## 1. 实施前检查（必须执行）

遵守根目录 `AGENTS.md`；检查目标目录是否有更细粒度的 `AGENTS.md`，如有一并遵循。已核查基线中 `ModifiedFamily/AGENTS.md` 和 `ModifiedFamily/ModifiedFamily/AGENTS.md` 不存在，但本地执行时仍需确认。

```powershell
Set-Location D:\workspace\bannerlord
git rev-parse --show-toplevel
git branch --show-current
git rev-parse HEAD
git status --short
Get-Content -Raw .\AGENTS.md
```

如本地 HEAD 比本方案基线更新，以本地当前实际代码和用户要求为准，重新核查目标文件、绑定与引用。禁止自动 reset、checkout 覆盖未提交工作或强制同步远端。特别保护刚完成的生育机制修改。记录初始工作树状态与 HEAD；不得提交、推送或创建 PR。部署不属于此次默认授权。

在仓库根目录执行以下检索，并检查匹配项实际作用域：

```powershell
rg -n 'ClanMembers|ClanLordItemVM|ClanManagementVMMixin|FamilyActionsPrefabExtension|ClanMemberDetailsScrollablePatch|FamilyActionsButton\.xml|ModifiedFamilyMemberDetails|ModifiedFamilyMemberActions|ModifiedFamilyAdoptionButton|ExecuteOpenAdoptionActions|ShowAdoption|AdoptionActionsText' ModifiedFamily
rg -n 'ClanElementsListPanel|CurrentSelectedMember|RightPanel|FamilyHeader|CompanionsHeader|SkillGrid' code/GUI/Prefabs/Clan/ClanMembers.xml
rg -n 'MarriageScreenService|FamilyActionScreenHost|MarriageEntryButton\.xml|MF_UI_MarriageButton' ModifiedFamily
```

历史报告和设计文档命中不代表运行时仍有依赖；应区分 C#、实际 UI XML、项目资源项与历史文档。若没有 `rg`，使用 `git grep -n` 或 PowerShell `Select-String` 实现同等核查。

## 2. 当前实现核查与原因定位

下列路径除特别说明外均相对 `ModifiedFamily/ModifiedFamily/`。已按固定 SHA 读取实际代码，并针对关键符号检查 GitHub 代码搜索结果。

| 当前文件 | 实际职责 | 结论 |
|---|---|---|
| `UI/Clan/ClanMembersMarriagePrefabExtension.cs` | 向成员列表首行插入联姻按钮 | 保留 |
| `UI/Clan/MarriageEntryButton.xml` | 联姻按钮样式与命令绑定 | 保留 |
| `UI/Clan/ClanMembersMarriageVMMixin.cs` | `ClanMembersVM` 的联姻按钮文本、可用性、打开命令 | 保留 |
| `UI/Clan/ClanMemberDetailsScrollablePatch.cs` | 替换本体右侧详情 ListPanel，包裹自定义滚动容器 | 删除 |
| `UI/Clan/FamilyActionsPrefabExtension.cs` | 向右侧人物详情容器注入操作栏 | 删除 |
| `UI/Clan/FamilyActionsButton.xml` | 当前仅含收养按钮 | 删除 |
| `UI/Clan/ClanManagementVMMixin.cs` | 实际扩展 `ClanLordItemVM`，只提供收养按钮绑定 | 删除 |
| `ModifiedFamily.csproj` | 声明 UI XML 复制到输出目录 | 删除收养按钮资源项，其余保持 |
| `Main.cs` | UIExtenderEx 自动注册整个程序集 | 保持 |

### 2.1 本体右侧详情布局

`code/GUI/Prefabs/Clan/ClanMembers.xml` 第 48 行附近使用 `DataSource="{CurrentSelectedMember}"`，第 68–70 行为：

```xml
<Widget DoNotAcceptEvents="true" VisualDefinition="RightPanel" WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" PositionXOffset="800" MarginLeft="300">
  <Children>
    <ListPanel DoNotAcceptEvents="true" WidthSizePolicy="StretchToParent" HeightSizePolicy="CoverChildren" MarginLeft="20" MarginRight="20" StackLayout.LayoutMethod="VerticalTopToBottom">
```

本体人物详情包含姓名、重命名、关系、地点、召回、谈话、特质及技能列表等控件。原版右侧详情并未采用 ModifiedFamily 的滚动容器。`SkillGrid` 原版为六列，相关导航 scope 与原生层级应原样保留。

`ClanMemberDetailsScrollablePatch` 当前以如下 XPath 替换原始 ListPanel：

```xpath
descendant::Widget[@VisualDefinition='RightPanel']/Children/ListPanel[@StackLayout.LayoutMethod='VerticalTopToBottom']
```

补丁从安装目录 `SandBox/GUI/Prefabs/Clan/ClanMembers.xml` 运行时读取本体 XML，重设详情 ID 和右边距，再包进滚动结构。具体差异：

- 新增 `ModifiedFamilyMemberDetailsContent` ID。
- `MarginRight` 从原版 `20` 调整为 `35`。
- 新增 `ModifiedFamilyMemberDetailsScrollHost`，设置 `MarginBottom='82'`。
- 新增 `ModifiedFamilyMemberDetailsScrollablePanel`、`ModifiedFamilyMemberDetailsClipRect`、`ModifiedFamilyMemberDetailsScrollbar`。
- `HeightSizePolicy` 被显式设为 `CoverChildren`，其值本身与当前本体一致；实际布局差异来自外层容器、边距和层级变更。

所以截图中的人物详情右侧滚动条、额外裁剪和底部空间来自这个替换补丁，而不是联姻弹窗。应直接撤销补丁，不能仅隐藏滚动条。

### 2.2 收养入口

`FamilyActionsPrefabExtension` 向 `descendant::Widget[@VisualDefinition='RightPanel']/Children` 插入资源，`Position => 2`。

`FamilyActionsButton.xml` 中外层 `ModifiedFamilyMemberActions` 只包含 `ModifiedFamilyAdoptionButton`，绑定：

```xml
IsVisible="@ShowAdoption" Command.Click="ExecuteOpenAdoptionActions"
```

`ClanManagementVMMixin` 只提供 `ShowAdoption`、`AdoptionActionsText`、`ExecuteOpenAdoptionActions()`。显示条件为当前人物非家族成员且是玩家家族的同伴；命令调用 `FamilyPlayerInteractionService.ShowAdoptionActionsFor(hero)`。

这与联姻按钮所在的 `ClanMembersVM` 是两个不同的数据上下文。删除此 UI 专用类不需要修改共享的收养或婚姻 Service。

### 2.3 联姻入口与弹窗调用链

本体第 230 行附近 `ClanElementsScrollablePanel` 是**成员列表原生滚动区**，第 237 行附近 `ClanElementsListPanel` 是列表内容容器。现有联姻注入准确定位：

```xpath
descendant::NavigatableListPanel[@Id='ClanElementsListPanel']/Children
```

`ClanMembersMarriagePrefabExtension.Position => 0`；插入 `MarriageEntryButton.xml`，使用原有 `Clan.Management.LeftTuple` 样式。

```text
ClanMembers.xml / ClanMembersVM
  └─ ClanMembersMarriagePrefabExtension
     └─ MarriageEntryButton.xml
        └─ ExecuteOpenMarriage()
           └─ ClanMembersMarriageVMMixin
              └─ MarriageScreenService.Open()
                 └─ FamilyActionScreenHost.Open(
                      "ModifiedFamilyMarriageShell",
                      "ModifiedFamilyMarriageLayer",
                      new MarriageNavigationVM())
```

按钮绑定 `@MarriageText`、`@CanOpenMarriage`，使用 `MF_UI_MarriageButton` 本地化键。Mixin 根据玩家家族符合 `MarriageEligibilityModel.CanNegotiateHero(hero).IsAllowed` 的成员决定是否可用；Service 打开前再次验证。`MarriageNavigationVM` 初始页面为 `OwnHeroList`，后续进入目标家族列表、家族详情、候选人物详情和联姻条件，提交沿用 `FamilyProposalService.TryCreateMarriageProposal`。`FamilyActionScreenHost` 管理 Movie、Layer、暂停及关闭。所有这些机制独立于右侧人物详情滚动补丁与收养按钮。

注意：左侧本体自带的列表滚动条以及联姻弹窗自己的滚动区必须保留，禁止为了删除右侧自定义滚动条而全局删除 `ScrollablePanel` 或 `Standard.VerticalScrollbar`。

## 3. 精确实施步骤

### 3.1 删除四个文件

仅在确认本地状态与第 1 节依赖检查后删除下列四个源文件：

```text
ModifiedFamily/ModifiedFamily/UI/Clan/ClanMemberDetailsScrollablePatch.cs
ModifiedFamily/ModifiedFamily/UI/Clan/FamilyActionsPrefabExtension.cs
ModifiedFamily/ModifiedFamily/UI/Clan/FamilyActionsButton.xml
ModifiedFamily/ModifiedFamily/UI/Clan/ClanManagementVMMixin.cs
```

必须实际删除，不保留空壳类、永远返回 false 的显示属性、注释掉的补丁或新的恢复补丁。不要全量覆盖本体 `ClanMembers.xml`，不要直接改游戏安装目录的原版资源。恢复本体布局是撤销注入的自然结果。

### 3.2 删除项目资源复制项

编辑 `ModifiedFamily/ModifiedFamily/ModifiedFamily.csproj`，仅删除当前第 11 行：

```xml
<Content Include="UI\Clan\FamilyActionsButton.xml" Link="UI\Clan\FamilyActionsButton.xml"><CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory></Content>
```

保留相邻的资源声明，尤其是：

```xml
<Content Include="..\GUI\Prefabs\ModifiedFamilyMarriageShell.xml" Link="GUI\Prefabs\ModifiedFamilyMarriageShell.xml"><CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory></Content>
<Content Include="..\GUI\Prefabs\ModifiedFamilyMarriageProposal.xml" Link="GUI\Prefabs\ModifiedFamilyMarriageProposal.xml"><CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory></Content>
<Content Include="UI\Clan\MarriageEntryButton.xml" Link="UI\Clan\MarriageEntryButton.xml"><CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory></Content>
```

保留项目现有 SDK、依赖、程序集、目标框架及其他资源。不要引入新的 `.csproj` 条件或配置开关。

### 3.3 保持 UIExtender 注册机制

`Main.cs` 当前：

```csharp
_uiExtender = new UIExtender("ModifiedFamily");
_uiExtender.Register(Assembly.GetExecutingAssembly());
_uiExtender.Enable();
```

删除对应扩展类后，新 DLL 不会再注册已删除的补丁。**不修改 `Main.cs`**，不关闭 UIExtender，不改成手动白名单注册。否则可能同时破坏联姻及其他仍需要的 UI 扩展。

### 3.4 不变范围

- `UI/Clan/` 中三个联姻文件的内容不变，包括按钮顺序、样式、文本和可用性判断。
- `UI/Marriage/`、联姻 Shell/Proposal Prefab、共享 `FamilyActionScreenHost`、`FamilyPlayerInteractionService` 和地图联姻通知保持不变。
- 收养后端、共享家族事务接口、其他收养场景、现有收养本地化键保留。不要仅凭一个入口消失就删除公共方法或 Saveable 类型。
- 不改婚姻资格、评分、礼金、候选过滤、AI 行为、执行与存档状态机；不改全局怀孕、生育公式和本次基线刚更新的现任夫妻子女计数。
- 不修改 `code/`、本体 UI、其他模块、部署脚本及已有历史报告。
- 不增加每帧或每次切换成员的日志。此任务只删除 UI 注入，无新增业务状态或高频决策，不需要新增日志；保留原有弹窗诊断及本地化。

## 4. 预期变更范围

| 状态 | 文件（相对于 `ModifiedFamily/ModifiedFamily/`） |
|---|---|
| D | `UI/Clan/ClanMemberDetailsScrollablePatch.cs` |
| D | `UI/Clan/FamilyActionsPrefabExtension.cs` |
| D | `UI/Clan/FamilyActionsButton.xml` |
| D | `UI/Clan/ClanManagementVMMixin.cs` |
| M | `ModifiedFamily.csproj` |

预期 4 删除、1 修改、0 新增。若最新本地版本存在额外有效引用，先确认是否属于本次删除的 UI 专用代码，最小化清理并说明偏离；不得扩大到业务域或其他模块。若发现必需保留的共享功能与待删除代码耦合，则报告具体证据和阻塞，不静默破坏该功能。

目标 `UI/Clan/` 运行时文件集合：

```text
ClanMembersMarriagePrefabExtension.cs
ClanMembersMarriageVMMixin.cs
MarriageEntryButton.xml
```

## 5. 静态检查和编译

### 5.1 确认无残留运行时引用

```powershell
Set-Location D:\workspace\bannerlord
rg -n 'ClanMemberDetailsScrollablePatch|FamilyActionsPrefabExtension|FamilyActionsButton\.xml|ClanManagementVMMixin|ModifiedFamilyMemberDetails|ModifiedFamilyMemberActions|ModifiedFamilyAdoptionButton|ExecuteOpenAdoptionActions|ShowAdoption|AdoptionActionsText' ModifiedFamily/ModifiedFamily -g '*.cs' -g '*.xml' -g '*.csproj' -g '!**/bin/**' -g '!**/obj/**'
```

预期无待删除 UI 的有效引用（`rg` 无匹配时退出码 1 属于通过）。如出现同名但不相关的有效绑定，核查而非盲删。

确认本体 XPath 匹配唯一、保留按钮 XML 有正确的 VM 绑定，以及本体右侧详情树不被 ModifiedFamily 其他扩展替换。以下 PowerShell 可作为基本检查；每项失败均应停止并分析：

```powershell
$base = '.\ModifiedFamily\ModifiedFamily'
$native = [xml](Get-Content -Raw '.\code\GUI\Prefabs\Clan\ClanMembers.xml')
$entry = [xml](Get-Content -Raw "$base\UI\Clan\MarriageEntryButton.xml")
$proj = [xml](Get-Content -Raw "$base\ModifiedFamily.csproj")
if ($native.SelectNodes("//NavigatableListPanel[@Id='ClanElementsListPanel']/Children").Count -ne 1) { throw 'Marriage XPath is not unique' }
if ($native.SelectNodes("//Widget[@VisualDefinition='RightPanel']/Children/ListPanel[@StackLayout.LayoutMethod='VerticalTopToBottom']").Count -ne 1) { throw 'Native right panel structure changed' }
if ($entry.SelectNodes("//ButtonWidget[@Command.Click='ExecuteOpenMarriage' and @IsEnabled='@CanOpenMarriage']").Count -ne 1) { throw 'Marriage button binding mismatch' }
if ($entry.SelectNodes("//TextWidget[@Text='@MarriageText']").Count -ne 1) { throw 'Marriage text binding mismatch' }
if ($proj.SelectNodes("//Content[@Include='UI\Clan\FamilyActionsButton.xml']").Count -ne 0) { throw 'Removed resource still referenced' }
if ($proj.SelectNodes("//Content[@Include='UI\Clan\MarriageEntryButton.xml']").Count -ne 1) { throw 'Marriage resource missing' }
foreach ($file in @('ClanMemberDetailsScrollablePatch.cs','FamilyActionsPrefabExtension.cs','FamilyActionsButton.xml','ClanManagementVMMixin.cs')) {
    if (Test-Path "$base\UI\Clan\$file") { throw "Removed file remains: $file" }
}
Write-Host '[PASS] Clan member UI static checks'
```

本体 XML 本身只作为参考，不需要构造或写入一个自定义 `ClanMembers.xml`。以上静态检查不等价于运行时 Gauntlet/UIExtenderEx 测试。

### 5.2 编译 ModifiedFamily

使用本地游戏 DLL 及现有 NuGet 依赖，只编译目标模块。先执行正常 clean，避免旧输出中的资源造成误判：

```powershell
$project = '.\ModifiedFamily\ModifiedFamily\ModifiedFamily.csproj'
dotnet clean $project -c Debug
if ($LASTEXITCODE -ne 0) { throw 'ModifiedFamily clean failed' }
dotnet build $project -c Debug --no-restore
if ($LASTEXITCODE -ne 0) { throw 'ModifiedFamily build failed' }
```

若缺少 assets 文件或已声明依赖，按仓库现有环境执行 `dotnet restore` 后再构建；不擅自更改包版本、游戏 DLL 引用或项目配置。报告编译真实退出码、错误/警告数。确认输出的 `ModifiedFamily.dll`、`UI/Clan/MarriageEntryButton.xml` 和两个联姻 Prefab 均存在；核对构建输出路径与项目实际配置。若旧 `FamilyActionsButton.xml` 残留于 bin，检查是否是历史输出而非新项目复制，不能因为一个陈旧 XML 就认为补丁仍存在，也不要无授权清理安装目录。

若本地具备 ILSpy/程序集检查工具，可进一步验证新 DLL 中三种已删除的 C# 类型不存在、两个联姻入口类型仍存在。工具缺失则标记此额外检查未执行，不伪造结果。

### 5.3 Git diff 检查

```powershell
git diff --check
git diff --stat
git status --short
git diff -- ModifiedFamily/ModifiedFamily/ModifiedFamily.csproj ModifiedFamily/ModifiedFamily/UI/Clan
```

若工作树初始已有修改，应区分任务新增 diff 与先前变更，确保此次实际修改只包含目标五个文件；不清除既有修改。不得自动 stage、commit、push。

## 6. 部署与实机验收

默认任务只授权修改、构建及可执行测试，不自动部署。用户另行授权时，使用根目录已有脚本：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File D:\workspace\bannerlord\tools\Deploy-Mods.ps1 -Modules ModifiedFamily
```

如需部署前重新构建，可加 `-Build`。关闭游戏后再部署，并重新启动游戏（UI 注册与程序集加载发生在进程生命周期内）。脚本只复制并验证文件，不清理安装目录历史额外文件。旧的 `FamilyActionsButton.xml` 如仍存在但新 DLL 无加载引用，不影响本次 UI 恢复；不要擅自修改部署工具或递归删除安装目录。若用户另行要求清理，只删除核实的单一过时资源。

建议在相同分辨率、UI 缩放、相同存档下对比本体（无 ModifiedFamily 注入）和新版本。截图中原联姻入口位置作为额外参照。实际有其他模组改变页面时，区分其影响与 ModifiedFamily 的影响。

| ID | 验收步骤 | 预期 |
|---|---|---|
| T01 | 打开 Clan → Member | 正常进入；成员列表首行仅额外显示一个“联姻”按钮 |
| T02 | 展开/折叠家族和同伴分类，滚动和排序 | 原版行为不变，原生左侧滚动条保留 |
| T03 | 依次选择主角、其他家族成员、同伴 | 人物模型、姓名、关系、位置、特质、技能与本体一致 |
| T04 | 观察右侧详情 | 无 ModifiedFamily 新增滚动条、裁剪容器、82 底部预留或额外右边距；原生布局恢复 |
| T05 | 选择同伴 | 不显示收养按钮、不出现空白自定义操作栏 |
| T06 | 有符合条件的己方人物时点击联姻 | 原有联姻 Shell 正常打开，先选择己方人物 |
| T07 | 无符合条件的己方人物时 | 保持原有按钮禁用逻辑，不打开弹窗 |
| T08 | 浏览目标家族、候选、联姻条件，再返回 | 各页正常显示、返回、滚动与交互；不改变候选和条件逻辑 |
| T09 | 关闭弹窗，重复打开关闭三次，并切换家族页面 | 无重复 Layer、焦点异常或卡住暂停状态，回到原页面 |
| T10 | 在测试存档提交一条合法联姻请求（如具备条件） | 按原逻辑提交一次，无重复请求；不改礼金、资格或执行公式 |
| T11 | 加载包含既有婚约/收养记录的存档，检查正常运行 | 不丢记录、不触发存档迁移、不影响后台业务 |
| T12 | 检查游戏日志、中文界面 | 无已删除补丁注册、绑定失效、缺失 XML 导致的异常；联姻按钮继续中文显示 |

T01–T12 为实机测试，只有实际执行并有证据时才能报告 PASS；如果没有游戏进程、可用存档或部署授权，标记 `BLOCKED` 并明确原因，不能用编译成功冒充实机测试通过。不新增测试存档内无法回滚的真实操作；T10 使用可丢弃测试存档。

## 7. Codex 最终交付格式

完成时提供以下信息：

1. 初始/最终 HEAD、分支及是否存在无关未提交修改；远端基线与本地差异（如有）。
2. 实际删除/修改文件清单和简短原因，明确保留的三个联姻入口文件未修改。
3. 静态 XPath、绑定、资源及运行时引用检查结果（PASS/FAIL/BLOCKED）。
4. 编译退出码、警告/错误、DLL 及必要 XML 输出检查结果。
5. 实机 T01–T12 的真实结果和未执行原因，若不能执行，不宣布整体验收完成。
6. 确认未修改生育、婚姻、收养后台、存档结构、其他模块及本体资源；无新增日志刷屏；未提交、推送或未经授权部署。

## 8. 核查来源与限制

以下均为本方案固定基线下的仓库源文件（可用于复核）：

- [根目录 AGENTS.md](https://github.com/GuihuaZhou/bannerlord/blob/b5f80020d0929581513d4dba1a8915266c189647/AGENTS.md)
- [本体 ClanMembers.xml](https://github.com/GuihuaZhou/bannerlord/blob/b5f80020d0929581513d4dba1a8915266c189647/code/GUI/Prefabs/Clan/ClanMembers.xml)
- [当前 UI/Clan 源码目录](https://github.com/GuihuaZhou/bannerlord/tree/b5f80020d0929581513d4dba1a8915266c189647/ModifiedFamily/ModifiedFamily/UI/Clan)
- [ModifiedFamily.csproj](https://github.com/GuihuaZhou/bannerlord/blob/b5f80020d0929581513d4dba1a8915266c189647/ModifiedFamily/ModifiedFamily/ModifiedFamily.csproj)
- [Main.cs](https://github.com/GuihuaZhou/bannerlord/blob/b5f80020d0929581513d4dba1a8915266c189647/ModifiedFamily/ModifiedFamily/Main.cs)
- [MarriageScreenService.cs](https://github.com/GuihuaZhou/bannerlord/blob/b5f80020d0929581513d4dba1a8915266c189647/ModifiedFamily/ModifiedFamily/UI/Marriage/MarriageScreenService.cs)
- [MarriageNavigationVM.cs](https://github.com/GuihuaZhou/bannerlord/blob/b5f80020d0929581513d4dba1a8915266c189647/ModifiedFamily/ModifiedFamily/UI/Marriage/MarriageNavigationVM.cs)
- [FamilyActionScreenHost.cs](https://github.com/GuihuaZhou/bannerlord/blob/b5f80020d0929581513d4dba1a8915266c189647/ModifiedFamily/ModifiedFamily/UI/FamilyActionScreenHost.cs)
- [Deploy-Mods.ps1](https://github.com/GuihuaZhou/bannerlord/blob/b5f80020d0929581513d4dba1a8915266c189647/tools/Deploy-Mods.ps1)

本文件是依据最新远端源码编写的实施任务书，不是已执行的修改报告。编写时无法读取用户 Windows 本地未提交代码、游戏安装 DLL 或运行游戏；这些由 Codex 在执行时检查。若远端基线后续变化，必须重新核查目标文件，不机械照搬行号。
