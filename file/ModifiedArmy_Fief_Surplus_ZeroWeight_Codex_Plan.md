# ModifiedArmy 封建兵超配额清理与零权重修复施工方案

## 1. 背景与目标

当前封建兵权重支持默认、质量优先、数量优先。修改权重后，运行时模板及村庄供养配额已经可以更新，但原有士兵继续占用供养预算，且每周超配额清理明确排除玩家，导致玩家切换权重后兵力组成可能长期无法向新配额收敛。

另外，当前 `FiefPartyTemplate.SupplyBranches` 仍过滤 `Weight == 0` 的条目，而 `InitAllEnableTroops()` 已保留这些兵种的供养分支映射。这会导致分支身份存在但配额字典缺少对应键，进而使配额查询、清理等逻辑无法正确处理零权重分支。

本次仅实现两项变更：

1. 将现有每周封建兵超配额清理机制扩展到玩家家族所属封地，玩家与 AI 使用同一套现有规则。
2. 修复零权重分支的配额表示：保留分支身份及配额字典键，配额恒为 0。

不新增玩家专用清理比例、立即清理逻辑、存档字段、UI、XML 配置或新的生产算法。

## 2. 施工前检查

仓库：`D:\workspace\bannerlord`。以下 C# 路径均相对于 `ModifiedArmy/ModifiedArmy/`。

先阅读仓库的 AGENT.md/AGENTS.md（以实际文件为准）、检查 `git status`，保留用户已有修改。以下锚点来自设计讨论时读取的 GitHub 源码；以本地最新实现为准，不根据行号盲目替换。

| 文件 | 方法/属性 | 本次职责 |
|---|---|---|
| `Fief/Models/PartyData/FiefPartyReinforcement.cs` | `NormalizeWeeklyFeudalSurplus()` | 取消玩家豁免，沿用现有清理机制 |
| `Fief/Models/FiefPartyTemplate.cs` | `SupplyBranches`、`InitAllEnableTroops()` | 保留结构性分支，包括零权重 |
| `Fief/Models/VillageFiefData.cs` | `EnsureDailySupplyBranchQuotas()` | 完整配额字典、零权重不分配余数 |
| `Fief/Models/PartyData/FiefPartyData.cs`（实际目录） | `UpdateTroopWeights()` | 仅核对现有缓存失效调用 |


## 3. 修改一：保留零权重供养分支

文件：`Fief/Models/FiefPartyTemplate.cs`。

当前：

```csharp
public IReadOnlyList<TroopProductionEntry> SupplyBranches =>
    _troopEntries.Where(entry => entry?.Troop != null &&
        entry.Weight > 0).ToList();
```

目标：

```csharp
public IReadOnlyList<TroopProductionEntry> SupplyBranches =>
    _troopEntries.Where(entry => entry?.Troop != null).ToList();
```

同步修正 `SupplyBranches`、`TryGetSupplyBranch()` 等相关注释中将供养分支描述成“positive-weight XML roots”的过时表述。供养分支属于模板结构，实际权重只决定资源分配。

当前 `InitAllEnableTroops()` 已取消 `Weight > 0` 的判断，继续保持。不得通过启停权重改变 `IsEnableTroop()`、供养归属或升级树歧义判定。不得删除零权重 Entry，不得将其权重强制设为 1。

现有跨根升级树歧义（例如瓦兰迪亚步卒与轻骑兵）不属于本次修改范围，保持既有防护，不以改变映射规则掩盖问题。

## 4. 修改二：零权重分支配额恒为 0

文件：`Fief/Models/VillageFiefData.cs`。

修改 `EnsureDailySupplyBranchQuotas()`，保持原有预算计算、整数向下取整、最大余数法以及 StringId 稳定排序。完整分支集合均进入 `quotas` 字典；余数只允许分配给正权重分支。

参考关键代码（嵌入现有函数，不整体重写）：

```csharp
List<TroopProductionEntry> branches = template.SupplyBranches
    .OrderBy(entry => entry.Troop.StringId,
        StringComparer.Ordinal).ToList();
long totalWeight = branches.Sum(entry => (long)entry.Weight);
if (totalWeight <= 0)
    throw new InvalidOperationException(
        "Fief template has no positive supply branch weight.");

int budget = GetFeudalBudgetHearth(doctrine);
var quotas = branches.ToDictionary(entry => entry,
    entry => (int)((long)budget * entry.Weight / totalWeight));
int remainder = budget - quotas.Values.Sum();
foreach (TroopProductionEntry entry in branches
    .Where(entry => entry.Weight > 0)
    .OrderByDescending(entry =>
        (long)budget * entry.Weight % totalWeight)
    .ThenBy(entry => entry.Troop.StringId,
        StringComparer.Ordinal).Take(remainder))
{
    quotas[entry]++;
}
```

约束：

- 零权重分支存在于字典，配额为 0；其已有占用仍按原规则统计，剩余配额可以是负数。
- 所有分支配额之和等于当前村庄封建兵供养预算；不允许全部权重为 0，保留现有防护。
- 不改变兵营锁定分支占用配额、各村庄独立计算及不跨分支借用规则。
- 不修改缓存字段及缓存公式；沿用 `FiefPartyData.UpdateTroopWeights()` 调用 `InvalidateDailySupplyBranchQuotas()` 的方案 C。
- 不通过 `GetSupplyBranchQuotas(...)[branch]` 改为 `TryGetValue(...)? ... : 0` 来掩盖分支缺失错误。应修复数据源。

在当前正常非负权重的最大余数法下，零权重本就不会获得合法余数；显式过滤是防御性约束，不改变正权重分配结果。

## 5. 修改三：超配额清理扩展至玩家

文件：`Fief/Models/PartyData/FiefPartyReinforcement.cs`。

`NormalizeWeeklyFeudalSurplus()` 当前入口：

```csharp
if (!IsRuntimeReady || _fiefPartyTemplate == null ||
    _settlement?.OwnerClan == null ||
    _settlement.OwnerClan == Clan.PlayerClan) return 0;
```

目标：

```csharp
if (!IsRuntimeReady || _fiefPartyTemplate == null ||
    _settlement?.OwnerClan == null) return 0;
```

检查该方法的其他调用层是否还存在玩家专属豁免；只移除阻止玩家执行该清理的条件，保留其他无关的所有权、运行时、恢复及数据合法性防护。

直接复用现有 `WeeklyFeudalSurplusNormalization` 配置和原算法：

| 项目 | 规则 |
|---|---|
| 执行周期 | 现有每周 Tick |
| 开关 | 现有 Enabled，同时适用于玩家与 AI |
| 超额触发 | 现有 TriggerPercent，当前默认 120% |
| 清理目标 | 现有 TargetPercent，当前默认 105% |
| 排序 | 原有低 Tier 优先，同 Tier 依原有状态及稳定顺序 |
| 清理对象 | Ready 和 Cooling 中现有允许清理的士兵 |
| Serving | 禁止清理，不修改服役批次和外部部队名册 |
| Hearth | 不直接修改村庄 Hearth、MobilizedHearth 或动员记录 |

触发逻辑保留 `100L * before <= (long)config.TriggerPercent * quota` 的跳过条件。配额为 0 且占用大于 0 时，触发清理、目标为 0；按既有候选删除逻辑尽可能释放 Ready/Cooling 的超额占用。如果仍有 Serving 占用，允许剩余超额，等待其按正常流程返回后再次参与后续清理。不能为强行达到目标而删除服役士兵。

保持原有每周处理顺序、清理粒度及目标整数取整行为。不引入每周 25% 限制，不在 UI 应用权重时立即清理，也不额外发放生产额度。清理释放的是供养预算占用，之后由现有每日生产机制补充其他分支；兵营、生产速度和总供养限制仍然生效。

同步修改本方法及调用处关于“仅 AI 清理”的过时注释。日志继续复用现有本地化模板与 `RecruitmentLogFilter`；若发现日志文本明确写有 AI 专属语义，仅修正相关文本，保持显示封邑/村庄/兵种名称及原有过滤策略，避免每次查询刷屏。

## 6. 验收场景

### 6.1 配额计算

瓦兰迪亚质量优先：骑士 2、封建步兵 4、步卒 0、征召弩手 1、轻骑兵 1。

| 兵种 | 权重 | 预算 800 户时配额 | 预算 803 户时配额 |
|---|---:|---:|---:|
| 骑士 | 2 | 200 | 201 |
| 封建步兵 | 4 | 400 | 402 |
| 步卒 | 0 | 0 | 0 |
| 征召弩手 | 1 | 100 | 100 |
| 轻骑兵 | 1 | 100 | 100 |
| 合计 | 8 | 800 | 803 |

验证字典含步卒键，且 `TryGetSupplyBranch()` 对原本可唯一识别的零权重基础兵种及其升级兵种仍有效。零权重步卒有既有供养占用时，剩余配额应为负，不出现 KeyNotFoundException。预算为 0 和只有一个正权重分支也必须正确。当天 Default → Quality → Quantity → Default，缓存正常失效且配额一致。

### 6.2 清理和生产

| 场景 | 预期 |
|---|---|
| 玩家分支配额 100，实际占用 120 | 按默认 120% 阈值不触发 |
| 玩家分支配额 100，实际占用 121 或更高 | 按原规则清理，目标 105（受士兵整数成本及可清理数量限制） |
| 玩家步卒权重 0，有 82 名 Ready 步卒，无 Serving/Cooling 占用 | 该分支配额为 0；下一次有效每周清理应清除该分支可清理的全部 Ready 步卒 |
| 零权重分支同时有 Ready/Cooling/Serving | 只清理允许的 Ready/Cooling，Serving 及其动员记录不变 |
| 零权重分支仅有 Serving | 不删除士兵，不强行消除剩余超额 |
| 玩家切换质量优先但尚未到每周 Tick | 配额立即改变，现有兵力不会因本次切换立即被清理 |
| 清理后高级兵种存在配额缺口且总预算、兵营和产能充足 | 后续日常生产补充相应兵种 |
| AI 封地默认权重 | 清理行为与修复前保持一致 |
| Enabled=false / RecoveryRequired / 模板未就绪 | 保持原有跳过行为 |
| 保存、重新读取 | 权重恢复正常，原服役及冷却记录兼容 |

核对 `CanIncreaseSupply()`、`TryAddFeudalTroops()`、`PerformReinforcement()`、`PerformAutoUpgrade()` 等现有调用链：零配额阻止新增供养及增加供养成本的升级，正常征召、返回和冷却流程不因零权重改变兵种身份。原则上无需修改这些算法。

## 7. 交付要求

- 修改集中在上述三个核心文件；仅在确有必要时修正相关注释、本地化或直接调用层的玩家豁免。
- 不修改权重 XML 数值、统一 Behavior 的存档结构、兵种升级树、军事制度、供养成本、职业兵生产、UI 或其他模块。
- 使用仓库已有编译与测试方式检查 ModifiedArmy；如缺少游戏 DLL 或运行环境，明确报告无法完成的验证，不声称通过。
- 提供修改文件清单、关键差异、编译/测试结果及尚未验证的游戏内场景。不要自动部署，不要提交 commit。

本方案为施工指导，尚未实际修改代码、编译或进行游戏内验证。玩家使用与 AI 相同的阈值及目标是基于此前确认的直接复用方案，不引入额外玩家参数。
