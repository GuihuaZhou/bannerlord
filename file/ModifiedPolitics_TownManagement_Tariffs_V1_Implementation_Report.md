# 城镇管理关税展示 V1 实施报告

日期：2026-12-04。分支：main。HEAD：`e70c604cafab63403f986651c49cbe8fc8782ec4`。未部署、未提交、未推送。

## 本次文件

| 文件 | 改动 |
|---|---|
| `ModifiedPolitics/ModifiedPolitics/SettlementEconomy/Presentation/TownManagementFinancePatch.cs` | 新增私有 RefreshTownManagementStats 的 Harmony Postfix |
| `ModifiedPolitics/ModifiedPolitics/SettlementEconomy/Behaviors/FiscalModelCompatibilityBehavior.cs` | 复用已有 Campaign 生命周期保存诊断去重对象，转发 UI 异常；不增加事件、存档数据或刷新任务 |
| `ModifiedPolitics/ModifiedPolitics/SettlementEconomy/Diagnostics/FiscalDiagnostics.cs` | 新增按聚落和原因去重的关税行缺失警告，沿用玩家王国过滤器 |
| 本报告 | 验证证据、限制和手动操作命令 |

仓库已有未提交的 V3 财政改动，本次保留。没有修改经济模型、税率、工资、减免、村庄收入、SettlementFinanceBreakdown、只读权限、Main 注册、经济 XML、GUI 或 code 目录。

## 实现

- 沿用 Main.cs 现有 `PatchAll(assembly)` 注册，无新框架和依赖。
- 从 Harmony 参数 `Settlement ____settlement` 读取 VM 的实际 `_settlement` 字段，不读 CurrentSettlement。
- `IsTown != true` 直接退出，城堡在调用财政模型之前排除，不建立行或占位。不加玩家所有权条件。
- 检查 Town、OwnerClan、活动 ClanFinanceModel、MiddleFirstTextList 及至少一个原生税收行。只调用活动模型 `CalculateTownIncomeFromTariffs(owner,town,false)` 一次。
- 检查结果为有限、非负且可转 int 的数值后，以 int 截断。未计算、放大或提取关税，未写税池或调用金币事件。
- 复用 TownManagementDescriptionItemVM，ValueChange=0、Gold 图标、Hint=null，在索引1插入。零收入保留。
- 根据后续命名要求，使用独立本地化 ID `MP_TownManagementTariffs`：英文 Settlement Tariffs、简体中文定居点关税。新增中文条目位于 ModifiedPolitics/ModifiedPolitics/ModuleData/Languages/CNs/modifiedpolitics-zho-CN.xml，仅影响本面板新增行，不改动其他界面的关税名称。
- 复制本体 str_LEFT_colon 的 TextObject 并设置局部 LEFT，保持冒号格式；不修改全局 LEFT，避免原税收标题刷新时串字。
- 正常刷新不打印日志。异常只跳过本次新行，保留本体属性；日志注明城镇、所属家族、原因和结果，经共享玩家王国过滤器按聚落/原因去重。无全局实体缓存、计时器或去重行状态。

## 实际程序集检查

从安装中的 TaleWorlds.CampaignSystem.ViewModelCollection.dll 反编译确认缺失的 TownManagementDescriptionItemVM 完整实现，另反编译 BasicTooltipViewModel 核实悬浮逻辑。参考输出放在临时检查目录，没有写入 code。

- 列表项构造函数为 `(TextObject,int,int,DescriptionType,BasicTooltipViewModel=null)`。
- Gold 为本体 DescriptionType 枚举值。
- null Hint 被原生构造函数转换为默认 BasicTooltipViewModel，三个回调均为空；ExecuteBeginHint 在此情况下直接返回，不打开空提示。
- 实际 TownManagementVM 存在私有 RefreshTownManagementStats 和 `_settlement` 字段。隔离进程中使用 Harmony 2.4.2 的 net9 构建实际安装 Postfix 成功，验证了目标及四下划线字段注入。该探测不等同于游戏加载器的实机验证。仓库 Harmony 薄 DLL 在隔离环境缺 MonoMod.Backports，探测改用本机已有同版本 NuGet 完整 DLL；未改变项目或游戏依赖。
- 游戏 ViewModelCollection DLL SHA-256：`4CBE024692CA9A3619A3B3C90CA6FA5772376B066A82327ABF5226B72F05268D`。

## 编译与验证

| 检查 | 结果 |
|---|---|
| ModifiedPolitics Release，依赖 ModifiedArmy | PASS，0 errors；保留现有11项警告 |
| 原版列表项显示数值0和286、ValueChange=0、Gold、无警告色 | PASS，实际程序集隔离探测 |
| null Hint 的空回调与 ExecuteBeginHint | PASS，反编译及实际调用 |
| 实际 Harmony 私有方法 Postfix、字段注入、未注册 Prefix | PASS，隔离进程安装验证 |
| 空 VM/空定居点入口 | PASS |
| 原版重复刷新先 Clear 再 Add 属性 | 源码核对通过；实机连续刷新待验证 |
| 本地化复用与代码差异 | PASS；code 没有变更，既有未提交文件未覆盖 |
| T01–T14 完整游戏场景 | BLOCKED，未运行游戏，不能宣称面板、经济状态或旧档验收通过 |

T01–T14 待实机重点：城镇税收下一行、城堡无行及无空位、零关税、市场建筑及总督影响、税率多次刷新不重复、反复开关、非玩家只读城镇、关税无提示而原税收提示不变、旧档、与家族财政同状态金额一致、布局、刷新不扣税池及不产生资产事件。

## GUI 判断

当前原版 Top.Height=220，左侧单行 MinHeight=38，五行最低190，采用 CoverChildren 垂直列表，理论可容纳。不调整 GUI、字号或左右布局。实际缩放、长文本及渲染是否重叠仍需 T13 实机确认。

## 手动部署

本次构建为 Release；退出游戏后在仓库根目录执行，仅部署，不重新编译：

```powershell
Set-Location D:\workspace\bannerlord
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
& .\tools\Deploy-Mods.ps1 -Modules ModifiedPolitics -Configuration Release
```

如果本机尚未部署此前 V3 配套的 ModifiedArmy，请将上面的 Modules 改成 `@('ModifiedArmy','ModifiedPolitics')`，确保两模块配套。若自行重新编译 Debug，则明确改用 `-Configuration Debug`，不要混用旧输出。

## 手动 Git 提交

当前 V3 的诊断类和行为仍是未跟踪文件，本次直接复用它们。因此不应仅把新 Patch 提交到尚无这些类的 HEAD。推荐先保存当前 V3 及本次诊断支持，再提交独立 UI 入口；以下均需用户手动执行，第一步包含先前已确认的 V3 工作：

```powershell
Set-Location D:\workspace\bannerlord

# 提交前先确认暂存区没有其他任务的文件。
git diff --cached --stat

# 保存现有 V3 和诊断支持，排除本次 UI Patch。
git add -- ModifiedArmy/ModifiedArmy/Fief/Models/FiefPartyManager.cs ModifiedArmy/ModifiedArmy/Fief/Models/PartyData/FiefPartyData.cs ModifiedArmy/ModifiedArmy/ModuleData/militaryConfig.xml ModifiedPolitics/ModifiedPolitics ':!ModifiedPolitics/ModifiedPolitics/SettlementEconomy/Presentation/TownManagementFinancePatch.cs' file/ModifiedArmy_Politics_Military_Fiscal_Balance_Codex_Plan_V3.md file/ModifiedArmy_Politics_Military_Fiscal_Balance_V3_Implementation_Report.md
git diff --cached --stat
git commit -m "feat(ModifiedPolitics): implement cultural fiscal balance"

# 单独提交本次关税展示入口及交接报告。
git add -- ModifiedPolitics/ModifiedPolitics/SettlementEconomy/Presentation/TownManagementFinancePatch.cs file/ModifiedPolitics_TownManagement_Tariffs_V1_Implementation_Report.md
git diff --cached --stat
git commit -m "feat(ModifiedPolitics): display tariffs in town management"
```

如果你准备采用其他方式整理 V3 提交，先完成 V3 与诊断支持提交，再执行第二组即可。本次没有自动运行任何 git add/commit/push 或部署命令。
