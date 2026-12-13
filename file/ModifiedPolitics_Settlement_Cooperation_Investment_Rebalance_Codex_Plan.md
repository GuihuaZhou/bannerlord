# ModifiedPolitics：封地分配第三阶段合作投入上限调整 — Codex 施工方案

## 00. 任务范围与基线

- 仓库：`GuihuaZhou/bannerlord`；本地根目录 `D:\workspace\bannerlord`。
- 已核查远端 `main`：`848b7415e3db66a08081ef093bdfc1f5bc5d6ce6`（`feat(ModifiedArmy): unify clan fiscal and military management`）。[基线提交](https://github.com/GuihuaZhou/bannerlord/commit/848b7415e3db66a08081ef093bdfc1f5bc5d6ce6)。本地未提交代码不可由远端核查，施工时以实际工作区为准。
- 本次只调整第三阶段非申请 AI 氏族合作投票的名义影响力投入上限，解决有正向制衡收益且库存充足的 AI 仍然弃权的问题。
- **不实现文化威权接受度，也不增加预留接口、文化配置、占位模型或任何文化修正。** 不调整第四阶段君主裁决主观成本、第一/二/五阶段及其他业务模块。
- 遵守根 `AGENTS.md` 和目标路径适用的其他规则。先检查 `git rev-parse --show-toplevel`、`git branch --show-current`、`git rev-parse HEAD`、`git status --short`；保护现有修改。若本地已经实现新公式，核查而不是重复施工。无需大范围重构。
- 本任务要求连续完成下列全部可实施步骤、编译及适用测试；不自动部署、提交、推送。

## 01. 现有调用链与修改点

以下路径相对于仓库根目录，源码以该基线实际读取结果为依据。

| 文件 | 核查结论及施工职责 |
|---|---|
| `ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Models/SettlementCooperationVoteModel.cs` | `Run` 的两种重载构建投票输入、评估威胁及候选人、调用 `InvestmentLimit`、按名义档位选择并调用 `PayableTier`；唯一必要的生产公式改动在 `InvestmentLimit`。 |
| `ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Domain/SettlementCooperationVote.cs` | `CooperationVoter` 检查库存有限性、将库存限制为非负，慷慨和精于算计限制为 -2..2；`Personality = 1 + 0.1 * Generosity - 0.1 * Calculating`。`SettlementCooperationVote` 已记录 Score、Influence、Personality、Limit、NominalWeight、实际投票与原因。不改。 |
| `ModifiedPolitics/ModifiedPolitics/ClanCooperation/Models/ClanCooperationModel.cs` | 威胁、关系、个人政治倾向、竞争力及合作收益的计算逻辑，全部保持现状。 |
| `ModifiedPolitics/ModifiedPolitics/SettlementAllocation/Diagnostics/SettlementAllocationDiagnostics.cs` | 复核现有 `MP_CooperationEvaluation` 日志可输出实际使用的收益、库存、性格系数、投入上限、名义及实际档位、报价与原因。已有字段足够时不改。 |
| `ModifiedPolitics/tests/Test-SettlementCooperation.ps1` | 基线存在旧公式断言及依赖旧公式的顺序投票断言，必须同步更新并补充诺德回归。 |

施工前核查 `SettlementAllocationModel` 的有效投票者与申请者划分、快照、顺序及 `SettlementResolutionModel`、`SettlementResolutionService` 的资源写入边界，确认本次仍仅修改只读模型，不迁移状态、不改写收费逻辑。旧阶段方案仅作背景，不覆盖最新源码。

## 02. 确定的业务合同

旧公式：

```text
L_old = min(100, S, I * min(0.15, S / 500) * M)
```

新公式（本次唯一业务公式调整）：

```text
L = min(100, I * min(0.15, S / 250) * M)
```

- `I`：本轮快照中该投票氏族的非负影响力库存。
- `S`：现有第三阶段合作收益（已包含政治威胁差和竞争力），非负；不要使用基础威胁或最大威胁直接替代。
- `M`：原性格系数（0.6..1.4），定义不变，仅乘资源投入项。
- `L`：名义投入上限，不是实际扣费。移除 `L <= S` 的限制，分母 500 改为 250。基础资源比例仍最大 15%，性格修正后比例最高 21%，最终名义投入仍最大 100。不要另行把性格修正后的比例限制到 15%。
- `S = 0` 或 `I = 0` 时 `L = 0`；在合法输入域内对 I、S、M 单调非减。S 达到 37.5 后基础比例饱和。
- 保留 double 精度和现有比较：`L >= 100` → 3 票，`>=60` → 2 票，`>=20` → 1 票，否则 0。禁止四舍五入、向上取整、引入最低保底或强制富裕氏族投票。日志格式化后的 99.999… 不等于实际达到 100。
- 不改变 `PayableTier`：从名义允许档位开始向下检查原生报价，必须报价为正且库存可支付。技能折扣不能让氏族越过名义上限；零/负报价不构成免费正票。保留异常报价标记和现有原因码。
- 不改变申请者自投、玩家手动投票、无申请人、单候选人、全候选威胁相同、候选 ID 平手规则、单轮随机顺序及即时追加先前正票的机制。不重新抽签、不增加投票轮次、不预支影响力。
- 不改变最终实际收费、获封对象选择、君主额外费用、关系结算及存档结构。新票数自然影响现有下游结算，属于预期结果，不是修改下游公式的授权。

## 03. 实施细则

在 `SettlementCooperationVoteModel.cs` 保持方法名、可见性、参数和返回类型：

```csharp
/// <summary>Scales the nominal investment ceiling with political benefit and available influence, applying personality to the resource term.</summary>
internal static double InvestmentLimit(double influence, double score, double personality) =>
    Math.Min(100, influence * Math.Min(0.15, score / 250) * personality);
```

保留现有合法输入合同，不为本次一行公式额外增加不相关的验证、配置项、常量类或公共 API。更新附近过时注释（如果有），不要保留旧公式作为 fallback。

日志：继续使用现有全王国封地分配文件日志及其汉化、等级与去重策略；不恢复玩家王国限制，不改变屏幕通知策略。现有合作评估日志已经包含计算输入和结果，检查 `Limit` 确实来自更新后的方法。不要新增每 tick、每次 UI 刷新或重复计算日志。无需增加汉化项；若实际源码确实缺少必要字段，仅在原诊断模板内补齐并同步 CNs 占位符，报告原因。纯 AI 自动结算描述修正不属于本次范围。

## 04. 测试合同（复用现有 PowerShell 7 反射测试）

更新 `ModifiedPolitics/tests/Test-SettlementCooperation.ps1`，保留现有实力投影、关系平滑、政治倾向、报价校验、洗牌、空/单候选及汉化断言。不能只修改生产代码而留下过时测试；也不能删除顺序测试来获得通过。

### 4.1 投入上限数值

原有六组 `InvestmentLimit` 测试的预期按新公式更新：

| I | S | M | L |
|---:|---:|---:|---:|
|100|150|1|15|
|100|150|1.4|21|
|100|150|0.6|9|
|500|100|1|75|
|1000|19.999|1|79.996|
|1000|60|1|100|

补充以下测试（名义票数沿用生产档位比较，不使用断言容差决定档位）：

| I | S | M | L（期望） | 名义票 |
|---:|---:|---:|---:|---:|
|10000|0|1|0|0|
|0|40|1|0|0|
|493.6032|0.1064|0.8|0.168062017536|0|
|200|30|1|24|1|
|1000|4.999|1|19.996|0|
|1000|5|1|20|1|
|1000|14.999|1|59.996|1|
|1000|15|1|60|2|
|1000|24.999|1|99.996|2|
|1000|25|1|100|3|
|500|37.5|1|75|2|
|500|100|1|75|2|
|5000|5|1|100|3|
|10000|100|1.4|100|3|

数值可用现有 `Assert-Near`；档位边界通过生产 `Run` fixture 或实际投票结果检查，不复制一套测试投票算法冒充生产覆盖。浮点边界如因二进制表示出现差异，选取精确可表示的等价 fixture（例如 I=250, S=20, M=1 对应 L=20；I=500, S=30, M=1 对应 L=60；I=1000, S=25, M=1 对应 L=100），不改变生产比较规则。

### 4.2 原有顺序 fixture 的预期同步

现有 `$threatProvider` 设威胁对象相对实力 5、观察者 1、目标 1，基础威胁差 80；目标初始自投 0，竞争力从 0.7 开始。正常投票者库存 1000，性格 1，报价 20/60/100；第二投票者可切换为零库存。新公式使有库存的投票者均到 100。

- 原全员参与：`Assert-Sequence '1,1,2' '0,1,2' 7` → 权重 `3,3,3`，先前外部票数 `0,3,6`，外部支持氏族数 `0,1,2`，总票 `12`。
- 原第二人弃权：`Assert-Sequence '1,0,1' '0,1,1' 5` → 权重 `3,0,3`，先前外部票数 `0,3,3`，外部支持氏族数 `0,1,1`，总票 `9`。
- **现有 `Assert-Sequence` 错把先前支持氏族数与先前外部票数使用同一个 expectedPrior 断言**（旧 fixture 巧合一致）。本次应将参数分为 `$expectedPriorWeight` 与 `$expectedPriorCount` 分别比较，并保留原总票、票据数及顺序断言。不要把氏族数改成票数。
- 推荐同时断言非零票均投向 `$target`，零票 target 为 null，承诺报价与档位一致；保留一组低库存或低收益 fixture 检查 1/2 票并验证后续可见性，避免所有测试只覆盖满档。不要改变洗牌和生产合作顺序。
- 扩充报价测试：名义 3 档而最高报价不可支付时降档；名义 2 档即使 3 档折扣价可负担也不越级；名义 0 时不查询正档报价；全无可付报价则弃权并保留相应原因。

### 4.3 诺德哈卡许斯堡回归

来源：用户日志 `ModifiedPolitics(20261207-153417).log`，2026-12-07 23:31:21，合作明细对应 L4756–4758。旧实际结果三大贵族全部弃权。使用日志中的收益（旧无外部支持状态），计算新公式的保守基线：

| 投票氏族 | I | S | M | 截断前资源项 | L | 名义票 |
|---|---:|---:|---:|---:|---:|---:|
|许尔夫|3339.7534|7.3836|1.1|108.5013741|100|3|
|奥特尔|7725.3765|4.0814|0.9|113.5092659|100|3|
|肖尔德|5264.0566|6.2812|0.9|119.0325323|100|3|

增加以上三组数值回归。另建议使用现有注入 `CooperationVoter` 的 `Run` fixture 构造等价情景：君主为最高威胁，胡尔德为最佳候选（初始自投 2），其他候选初始各 1、威胁不低于胡尔德，三个投票氏族使用上述库存和性格，固定顺序，使用合法可支付报价。可用日志的最高威胁 8.2040 / 4.5349 / 6.9791、最佳候选威胁 0 构造等价威胁输入（例如观察者 1、候选投影 `1+maxThreat/20`、中立关系和倾向实现该威胁；该 fixture 是等价测试，不宣称还原全部原生关系）。断言三个实际权重均为 3，全部支持胡尔德；先前外部票数 0/3/6，支持氏族数 0/1/2，且后续竞争力由现有公式自然提高。不得硬编码诺德或这些氏族名称进入生产代码。

若完整保留原六个候选自投（3、2、1、1、1、1，合计 9），模拟总票 18，胡尔德 11 票（61.11%），君主 3 票（16.67%），其余各 1。仅作为同一候选集合、正档原生报价合法可付、最佳候选不变的预期议会结果；真实运行仍由现有候选评分、顺序、实际报价决定。不要强制结果或修改君主裁决以令胡尔德获封。

## 05. 编译、回归及交付验收

从仓库根目录运行（先核查实际项目及测试脚本存在）：

```powershell
dotnet build .\ModifiedPolitics\ModifiedPolitics\ModifiedPolitics.csproj -c Debug --no-restore
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementCooperation.ps1
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementRuling.ps1
pwsh -NoProfile -File .\ModifiedPolitics\tests\Test-SettlementRelations.ps1
git diff --check
git status --short
```

其他现有封地分配测试按实际仓库路径和依赖运行。若缺少 DLL、SDK、PowerShell 7 或测试依赖，报告实际 FAIL/BLOCKED 与具体错误，不伪造通过、不改游戏安装目录、不修改跨模块依赖绕过问题。源码与测试均通过后仍需真实游戏日志验证，不将 fixture 模拟称为游戏实测。

游戏运行验收（由用户正常游玩获得日志，不要求人为制造难以复现的场景）：

1. 所有王国仍有封地分配日志，文件 Debug 开启时可见每个合作氏族的完整评估。逐行复算新公式及实际降档。
2. 大库存、有正合作收益的氏族可投入满档；零收益或库存不足的氏族仍可弃权。观察是否存在长期过度消耗、低威胁高库存过于积极的行为（本次不追加新的阈值或修正）。
3. 票据仅在现有最终结算路径扣款一次，实际扣费和关系日志保持完整，未引入重复日志或原生行为变动。

交付报告包括本地 HEAD、基线差异、实际修改文件、编译/测试结果及运行时未验证项。预期仅修改合作模型和其测试脚本；其他文件若因必要兼容修复而改动，须说明依据。不得自动 commit、push 或部署。
