# ModifiedArmy：氏族军事工资预算双通道模型实施方案（Codex施工稿）

> 文档用途：交给 Codex 在本地仓库中按阶段实施。\
> 模块：`ModifiedArmy`\
> 仓库：`GuihuaZhou/bannerlord`\
> 审计分支：`main`\
> 审计 HEAD：`400fb6968f1cdedbcc41b08b61c18766e0aee11b`\
> HEAD 提交时间：`2026-12-12T08:45:09Z`\
> 方案状态：按本轮讨论的"双通道取高"方案编写；不代表代码已经修改。\
> 实施边界：只调整氏族军事工资预算模型及其必要的采样、持久化、诊断和测试，不改军事优化/裁军/解散业务规则。

------------------------------------------------------------------------

## 0. 给 Codex 的执行指令

本文件是施工方案，不是要求只做代码审查。开始实施后，应完成所有适用阶段，不能只输出分析或伪代码。

### 0.1 开始前必须完成的仓库核查

1.  在 `D:\workspace\bannerlord` 检查：
    -   `git status --short`
    -   `git branch --show-current`
    -   `git rev-parse HEAD`
    -   `git log -1 --oneline`
2.  不覆盖、不清理、不回滚任何与本任务无关的本地修改。
3.  当前方案依据的远端 `main` HEAD 是：
    `400fb6968f1cdedbcc41b08b61c18766e0aee11b`。 如果本地 HEAD
    已经更新，必须重新检查本方案涉及的文件和调用链，以本地最新代码为准。
4.  读取仓库根目录 `AGENTS.md`。
5.  读取 `ModifiedArmy/CODE_ORGANIZATION_RULES.md`。
6.  本次审计在 `main` 上未找到
    `ModifiedArmy/AGENTS.md`；如果本地存在该文件，以本地文件为额外约束。
7.  不要把旧 Codex
    方案、旧实施报告或旧日志当成当前实现事实。当前源代码、当前 Git
    状态和本方案明确的设计约束才是实施依据。

### 0.2 施工原则

-   先改纯计算模型，再改采样与持久化，再接入快照和诊断，最后补测试。
-   不要顺手重构整个财政系统。
-   不要改变采购预算公式。
-   不要改变部队工资上限分配、招募、建军预留、裁军、整队解散、AI
    部队创建条件。
-   不要修改其他 Mod。
-   不要新增 MCM 配置或 XML 配置项；本方案参数作为模型常量。
-   不要增加新的 `SaveableTypeDefiner`、SaveId 或修改已有存档类型 ID。
-   不要提交、推送、部署，除非用户另行明确要求。
-   完成后必须检查完整 `git diff`，并报告实际观察到的
    `PASS / FAIL / BLOCKED`。

------------------------------------------------------------------------

# 一、问题与目标

## 1.1 当前问题

当前 `ClanFiscalModel.Evaluate()` 的军事工资预算公式将以下内容直接叠加：

``` csharp
actualMilitaryWage
+ reserveDaily
+ incomeAdjustment
```

其中：

-   实际军事工资直接参与最终预算；
-   储备释放金额参与最终预算；
-   平滑净收入通过正负不同系数修正预算；
-   金币余额本身没有独立的 14 天平滑通道；
-   当前收入平滑与支出平滑都由同一个 7 天 EMA 工具计算。

这种计算存在两个问题：

1.  实际工资参与预算，可能让工资预算与裁军结果产生反馈关系。
2.  近期净收入/支出波动可能过度影响军事工资预算，出现财富只下降一小部分、预算却骤降很多的情况。

马涅俄利斯氏族体现了短期财政压力造成预算骤降、进而启动裁军的风险。索拉多斯氏族体现了低金币储备但持续盈利的氏族可能被财富公式过度限制的问题。

## 1.2 目标

新模型必须同时满足：

1.  金币余额是军事负担能力的主要决定因素。
2.  金币采用 14 天 EMA，避免大额金币到账后预算瞬间跳升。
3.  持续盈利能力采用独立的 21 天 EMA，不能因低储备而完全忽略。
4.  实际军事工资不能直接加到最终预算。
5.  实际军事工资只用于还原"支付受管军事工资之前"的财政盈余。
6.  财富预算与收入保障预算采用 `Math.Max` 取高，不相加。
7.  采购预算及其储备计算保持现状。
8.  100% 触发财政压力、90% 解除财政压力的现有规则保持不变。
9.  新旧存档均可安全加载；旧存档缺少新增平滑数据时不得将其解释成零。
10. 预算变化可通过日志完整解释。

------------------------------------------------------------------------

# 二、当前仓库实现核查结果

以下结论来自审计时 `main` 分支的实际源代码。Codex 开始施工时仍需以本地
HEAD 重新核对。

## 2.1 仓库约束

已读取：

-   `AGENTS.md`
-   `ModifiedArmy/CODE_ORGANIZATION_RULES.md`

关键要求：

-   Model 计算策略，不直接修改 Campaign 资源。
-   Behavior 负责 Campaign 事件和已有存档入口。
-   Service 负责业务执行。
-   一个资源只能有一个权威状态所有者。
-   保留已有 `SyncData` key、Saveable ID、SaveId 和存档格式。
-   重要决策必须有稳定原因码和有边界的诊断。
-   运行时缓存必须在 Campaign 生命周期边界重置。
-   不允许为了架构整洁而增加转发层或第二套账本。

## 2.2 当前财政模型

文件：

`ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Models/ClanFiscalModel.cs`

当前 `TryReadRaw()`：

``` csharp
float gold = clan.Gold;

float net = Campaign.Current.Models.ClanFinanceModel
    .CalculateClanGoldChange(clan, false, false, true)
    .ResultNumber;

float expenses = Math.Abs(Campaign.Current.Models.ClanFinanceModel
    .CalculateClanExpenses(clan, false, false, true)
    .ResultNumber);
```

重要约束：

-   必须继续调用
    `Campaign.Current.Models.ClanFinanceModel`，不要改成直接实例化或调用
    `DefaultClanFinanceModel`。
-   这样才能读取当前 Campaign 实际生效的财政模型及其 Mod 集成结果。
-   `CalculateClanGoldChange()` 返回收入减支出的净变化。
-   Native `DefaultClanFinanceModel.CalculateClanExpensesInternal()`
    会调用
    `AddExpensesFromPartiesAndGarrisons()`，其中包含领队部队、氏族
    WarPartyComponents、驻军等工资支出。
-   `CalculateClanExpenses()`
    还包含其他非军事支出，不能把全部费用都视为军事工资。

当前 `Evaluate()` 的关键计算：

``` csharp
reserve = Max(
    MinimumReserve,
    Max(
        WealthReserveRatio * gold,
        ExpenseReserveDays * smoothedExpenses
    )
);

reserveDaily = Max(0, gold - reserve) / AvailableReserveDays;

incomeAdjustment = net >= 0
    ? 0.70 * net
    : 1.50 * net;

wageRaw = Max(
    0,
    actualMilitaryWage + reserveDaily + incomeAdjustment
);
```

当前常量：

  常量                       当前值
  ------------------------ --------
  `MinimumReserve`            30000
  `WealthReserveRatio`         0.40
  `ExpenseReserveDays`           14
  `AvailableReserveDays`         30

注意：`Reserve`、`RecruitmentTotalCommitment`、`RecruitmentTotalPurchase`
还被采购预算使用，不能把它们直接改成新的军事工资储备。

## 2.3 当前平滑模型

文件：

`ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Models/FiscalSmoothingModel.cs`

当前：

``` csharp
internal static float Next(float previous, float sample) =>
    (6f * previous + sample) / 7f;
```

即 7 天 EMA 的单次递推，`alpha = 1/7`。

当前 `ClanFinancialEvaluationService.RefreshFiscal()` 使用：

-   `SmoothedIncomeLedger`
-   `SmoothedExpensesLedger`
-   `FiscalSampleDayLedger`

在真实日结采样时更新。相同 Campaign 日重复评估不会再次推进采样。

## 2.4 当前财政评估服务

文件：

`ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Services/ClanFinancialEvaluationService.cs`

关键流程：

1.  `EvaluateCore()` 调用 `CaptureInputs(clan)`。
2.  从捕获的 `PartyWageInput` 计算当前实际工资：
    `actual = inputs.Sum(item => item.ActualWage)`。
3.  将该值传入 `RefreshFiscal()`。
4.  `RefreshFiscal()` 调用 `ClanFiscalModel.TryReadRaw()`。
5.  更新平滑账本。
6.  生成 `ClanFiscalSnapshot`。
7.  `ClanMilitaryManagementModel.Plan()` 根据快照中的
    `MilitaryWageBudget` 分配工资上限。
8.  日结授权后才执行 `MilitaryWageAllocationService.Apply()`
    和财政优化协调器。

本方案必须保留这一顺序。

尤其注意：传给新收入通道的 `actualMilitaryWage` 必须是 `CaptureInputs()`
刚刚取得的、任何本轮工资上限调整和裁军执行之前的值。不能在优化完成后重新读取工资并覆盖本轮财政样本。

## 2.5 当前持久化 Behavior

文件：

`ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Behaviors/ClanMilitaryManagementBehavior.cs`

当前 Behavior 持久化：

``` text
modifiedarmy_military_last_optimization_day_v1
modifiedarmy_military_global_pressure_v1
modifiedarmy_military_local_pressure_v1
modifiedarmy_military_wage_schema_version
modifiedarmy_military_wage_growth_days_v1
modifiedarmy_fiscal_smoothed_income_v1
modifiedarmy_fiscal_smoothed_expenses_v1
modifiedarmy_fiscal_sample_day_v1
```

当前 `_schemaVersion` 的迁移判断为：

``` csharp
bool migrateLimits = _schemaVersion < 2;
_schemaVersion = Math.Max(2, _schemaVersion);
```

本次只增加独立的新 `SyncData` key，不需要为了新平滑账本把
`_schemaVersion` 提高到 3。不要改变现有迁移条件。

`Initialize()` 会：

-   先建立 Campaign 级服务；
-   清理不存在的 Clan / Party 历史条目；
-   将持久化字典 Attach 到 `ClanFinancialEvaluationService`；
-   对所有 Clan 做一次不推进日采样的初始化评估。

新增平滑数据应接入同一生命周期，不另建 Behavior。

## 2.6 采购预算依赖

文件：

`ModifiedArmy/ModifiedArmy/Recruitment/Finance/ClanRecruitmentBudgetManager.cs`

它读取：

-   `fiscal.NetDailyIncome`
-   `fiscal.Reserve`
-   `fiscal.RecruitmentTotalCommitment`
-   `fiscal.RecruitmentTotalPurchase`

其中：

-   `Reserve` 是当前采购储备；
-   `NetDailyIncome` 是当前既有平滑净收入；
-   `RecruitmentTotalCommitment` 和 `RecruitmentTotalPurchase` 是
    `ClanFiscalModel.Evaluate()` 计算的采购额度。

本方案不得让新军事工资模型覆盖这些值或改变其公式。

## 2.7 现有军事压力和分配模型

文件：

`ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Models/ClanMilitaryManagementModel.cs`

当前规则：

-   `Pressure()`：首次超过预算 100% 触发；已处于压力状态时，超过 90%
    安全目标仍保持压力。
-   `SafeTarget()`：`90%`。
-   `RecruitmentBudgetClosed`：实际工资超过预算 80% 时关闭付薪招募。
-   工资额度分配、优先级、每日增长、硬上限均在此 Model 内。

本方案只改变输入的 `fiscal.MilitaryWageBudget`，不改这些规则。

------------------------------------------------------------------------

# 三、最终预算公式

## 3.1 参数表

  参数                           值 用途
  ------------------------- ------- ------------------
  金币 EMA 周期               14 天 财富预算输入
  工资前财政盈余 EMA 周期     21 天 收入保障预算输入
  最低军事财富储备            30000 财富预算计算
  财富储备比例                  40% 财富预算计算
  财富释放周期                20 天 财富预算计算
  收入保障比例                  96% 收入保障预算计算
  财政压力触发                 100% 保持现有规则
  财政压力解除                  90% 保持现有规则
  付薪招募关闭门槛              80% 保持现有规则

这些参数是本次模型常量，不新增 MCM 或 XML 配置项。

## 3.2 通道一：财富预算

### 输入

`G14`：氏族金币余额的 14 天 EMA。

14 天 EMA 的单次递推：

``` text
G14_next = (13 * G14_previous + Gold_today) / 14
```

### 军事财富储备

``` text
MilitaryWealthReserve = Max(
    30000,
    G14 * 0.40
)
```

### 财富预算

``` text
WealthBudget = Max(
    0,
    (G14 - MilitaryWealthReserve) / 20
)
```

含义：

-   先保留最低 30000 或平滑金币的 40%；
-   剩余财富按 20 天释放；
-   金币越多，常规军事负担能力越高；
-   金币突然增加时，14 天 EMA 让预算逐步恢复。

参考值：

    平滑金币 G14   财富储备   财富预算
  -------------- ---------- ----------
           30000      30000          0
           45511      30000     775.55
           50000      30000       1000
           75000      30000       2250
          100000      40000       3000
          200000      80000       6000
          500000     200000      15000
         1000000     400000      30000

## 3.3 通道二：持续盈利能力预算

这是本次方案的关键。

### 为什么不能直接使用 `raw.NetDailyIncome`

`CalculateClanGoldChange()` 已经扣除了部队和驻军工资。

如果直接对净收入做 21 天 EMA：

-   现有军队工资越高，净收入越低；
-   净收入越低，预算越低；
-   预算越低，又可能触发裁军；
-   裁军后净收入改善，预算又可能恢复。

因此，收入通道必须先还原受管军事工资。

### 原始工资前盈余

``` text
RawMilitarySurplus =
    RawNetDailyIncome
    + ActualManagedMilitaryWageBeforeOptimization
```

其中：

-   `RawNetDailyIncome` 来自当前活动
    `ClanFinanceModel.CalculateClanGoldChange()`。
-   `ActualManagedMilitaryWageBeforeOptimization` 来自当前
    `CaptureInputs()` 已捕获的实际工资总和。
-   实际工资只用于还原已经从净收入中扣除的受管军事工资。
-   不得将它直接加到最终军事工资预算。
-   不得使用裁军、士兵转移或工资上限写入之后重新计算的工资。

### 受管军事工资口径

优先复用当前：

``` csharp
int actual = inputs.Sum(item => item.ActualWage);
```

其中 `inputs` 来自当前 `CaptureInputs(clan)`：

-   活跃的 `clan.WarPartyComponents`；
-   当前 Clan 封邑的驻军；
-   已有去重逻辑。

施工时必须核对 Native `AddExpensesFromPartiesAndGarrisons()`
的扣薪范围，确认领队部队只计一次，并确认所有由本 Mod
工资预算管理的野战部队和驻军均被纳入。

如果发现 Native 扣除的某个受管部队工资没有进入
`CaptureInputs()`，只补齐缺失的受管工资样本；不得把商队工资、雇佣兵费用、贡赋、债务、自动招募费用等非本模型管理项目错误地当成受管军事工资加回。

### 21 天 EMA

`S21` 为工资前盈余的 21 天 EMA：

``` text
S21_next = (20 * S21_previous + RawMilitarySurplus) / 21
```

### 收入保障预算

``` text
IncomeSupportBudget = Max(
    0,
    S21 * 0.96
)
```

含义：

-   持续盈利的氏族可以依靠经营现金流承担军队工资；
-   暂时没有积蓄但持续盈利的氏族，不会仅因金币余额较低而被过度裁军；
-   长期亏损时，收入保障通道不会产生负预算；
-   96% 的收入保障比例保留 4% 的工资前盈余，不把全部盈余都用于军费。

本方案不增加"收入保障预算不得超过财富预算若干倍"之类未讨论过的隐藏上限，也不以当前金币储备差额再次封顶收入通道，否则会重新限制索拉多斯一类氏族。

## 3.4 最终预算：两通道取高，不相加

``` text
MilitaryWageBudgetRaw = Max(
    WealthBudget,
    IncomeSupportBudget
)

MilitaryWageBudget = Floor(
    ClampToIntRange(MilitaryWageBudgetRaw)
)
```

预算来源：

``` text
if WealthBudget >= IncomeSupportBudget:
    BudgetBasis = Wealth
else:
    BudgetBasis = IncomeSupport
```

两通道相等时归类为 `Wealth`，突出财富是常规主导因素。

**禁止写成：**

``` text
WealthBudget + IncomeSupportBudget
```

两通道代表同一氏族军事工资的两种负担能力估算，不能重复相加。

------------------------------------------------------------------------

# 四、采购预算与军事工资预算必须分离

这是本次施工最重要的边界之一。

## 4.1 保留既有采购输入

当前以下平滑账本和公式继续保留：

-   `SmoothedIncomeLedger`：现有 7 天 EMA；
-   `SmoothedExpensesLedger`：现有 7 天 EMA；
-   `FiscalSampleDayLedger`：现有采样日期；
-   `ClanFiscalSnapshot.NetDailyIncome`；
-   `ClanFiscalSnapshot.DailyExpenses`；
-   `ClanFiscalSnapshot.Reserve`；
-   `RecruitmentTotalCommitment`；
-   `RecruitmentTotalPurchase`。

这些字段继续服务于 `ClanRecruitmentBudgetManager`。

## 4.2 采购储备公式保持不变

继续使用当前：

``` text
ProcurementReserve = Max(
    30000,
    Max(
        RawGold * 0.40,
        SmoothedDailyExpenses * 14
    )
)
```

注意：

-   采购储备仍然使用当前原始金币和既有平滑支出；
-   不改成 `SmoothedGold`；
-   不将新的 `MilitaryWealthReserve` 写入原 `Reserve` 字段；
-   不改变正收入预测、负收入风险预测、采购额度、承诺额度。

## 4.3 采购预算公式保持不变

当前：

``` text
forecast = net >= 0
    ? net * 0.10 * 7
    : net * 1.50 * 30;

commitment = 0.10 * Max(
    0,
    gold + forecast - reserve
);

purchase = Min(
    commitment,
    Max(0, gold - reserve)
);
```

必须保持原语义。

`ClanRecruitmentBudgetManager` 不应因本次改动而发生公式或消费行为变化。

## 4.4 明确区分三个"储备"

代码和日志中必须明确区分：

1.  `MilitaryWealthReserve`：新军事工资财富通道使用。
2.  `Reserve` / `ProcurementReserve`：现有采购预算使用。
3.  真实 `clan.Gold`：实际现金余额，继续用于采购安全判断和本体财政结算。

不能用一个 `Reserve` 字段混合三种含义。

------------------------------------------------------------------------

# 五、代码实施清单

## 阶段 A：纯计算模型

### A1. 修改 `FiscalSmoothingModel.cs`

路径：

`ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Models/FiscalSmoothingModel.cs`

保留原有两参数方法，确保采购通道仍是 7 天 EMA：

``` csharp
internal static float Next(float previous, float sample)
    => (6f * previous + sample) / 7f;
```

新增带周期参数的重载：

``` csharp
internal static float Next(
    float previous,
    float sample,
    int period)
```

计算：

``` text
((period - 1) * previous + sample) / period
```

要求：

-   `period <= 0` 必须明确处理，不得静默产生 NaN。
-   使用 `double` 中间值，最后检查结果是否有限。
-   不能改变现有两参数方法的 7 天计算语义。
-   新工资通道分别传入 14 和 21。
-   不要把原有采购收入/支出平滑周期改成 14 或 21。

### A2. 新增 `MilitaryWageBudgetModel.cs`

路径：

`ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Models/MilitaryWageBudgetModel.cs`

职责：

-   只负责双通道预算纯计算；
-   不读取 Clan、Campaign 或存档；
-   不修改任何资源；
-   可以被 `ModifiedArmy.BehaviorTests` 直接链接测试。

建议常量：

``` csharp
internal const int GoldSmoothingDays = 14;
internal const int MilitarySurplusSmoothingDays = 21;

internal const double MinimumWealthReserve = 30000d;
internal const double WealthReserveRatio = 0.40d;
internal const int WealthReleaseDays = 20;
internal const double IncomeSupportRatio = 0.96d;
```

建议计算结果至少提供：

-   `MilitaryWealthReserve`
-   `WealthBudget`
-   `IncomeSupportBudget`
-   `BudgetRaw`
-   `Budget`
-   `BudgetBasis`

建议定义明确的预算来源枚举：

``` csharp
internal enum MilitaryWageBudgetBasis
{
    Wealth,
    IncomeSupport
}
```

边界要求：

-   使用 `double` 中间计算。
-   对负金币输入按 0 处理，不能生成负财富预算。
-   非有限输入必须明确返回无效结果或安全失败，不得产生 NaN/Infinity
    进入快照。
-   最终值大于 `int.MaxValue` 时安全饱和。
-   预算小于 0 时为 0。
-   最终整数预算向下取整。
-   两个通道只取高，不相加。

## 阶段 B：快照合同

### B1. 修改 `ClanFiscalSnapshot.cs`

路径：

`ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Contracts/ClanFiscalSnapshot.cs`

保留仍被采购预算和现有业务读取的字段。

新增字段：

``` text
SmoothedGold
RawMilitarySurplus
SmoothedMilitarySurplus
LastWageFiscalSampleDay
MilitaryWealthReserve
WealthMilitaryWageBudget
IncomeSupportMilitaryWageBudget
MilitaryWageBudgetBasis
```

继续保留：

``` text
Gold
RawNetDailyIncome
RawDailyExpenses
NetDailyIncome
DailyExpenses
LastFiscalSampleDay
ActualMilitaryWageAtEvaluation
Reserve
MilitaryWageBudgetRaw
MilitaryWageBudget
RecruitmentTotalPurchase
RecruitmentTotalCommitment
ReasonCode
```

语义必须清晰：

-   `Gold`：当前原始金币，供采购公式使用。
-   `SmoothedGold`：14 天平滑金币，只供军事财富预算使用。
-   `NetDailyIncome`：既有 7 天平滑净收入，供采购预算使用。
-   `SmoothedMilitarySurplus`：21
    天平滑工资前盈余，只供收入保障预算使用。
-   `Reserve`：原采购储备，不能改语义。
-   `MilitaryWealthReserve`：新军事财富储备。

如果确认 `AvailableReserveDaily` 和 `NetIncomeAdjustment`
已无其他引用，可删除；若暂时保留，必须明确标记为旧公式诊断字段，不得继续参与预算计算。

不得把 `ClanFiscalSnapshot` 当作存档类型；它仍是运行时快照。

## 阶段 C：独立工资平滑账本和存档兼容

### C1. 修改 `ClanMilitaryManagementBehavior.cs`

路径：

`ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Behaviors/ClanMilitaryManagementBehavior.cs`

新增三个字段：

``` csharp
private Dictionary<string, float> _smoothedGold =
    new Dictionary<string, float>();

private Dictionary<string, float> _smoothedMilitarySurplus =
    new Dictionary<string, float>();

private Dictionary<string, int> _wageFiscalSampleDays =
    new Dictionary<string, int>();
```

新增三个独立 `SyncData` key：

``` text
modifiedarmy_fiscal_smoothed_gold_v1
modifiedarmy_fiscal_smoothed_military_surplus_v1
modifiedarmy_fiscal_wage_sample_day_v1
```

要求：

-   使用已有 `Dictionary<string,float/int>` 序列化形态。
-   读取后对 null 做 `??=`。
-   保留所有既有 key 原样。
-   不修改旧 `modifiedarmy_fiscal_sample_day_v1`。
-   不修改 `_schemaVersion` 的 `< 2` 迁移语义。
-   不新增 SaveableTypeDefiner、SaveId 或自定义序列化对象。

### C2. 初始化与旧存档迁移

`Initialize()` 清理历史字典时，对新增三个字典也使用现有 `liveClanIds`
清理已灭亡/不存在 Clan 的记录。

首次初始化新工资账本时：

1.  读取当前原始金币。
2.  读取本轮 `CaptureInputs()` 得到的实际受管军事工资。
3.  计算原始工资前盈余： `raw.NetDailyIncome + actualMilitaryWage`。
4.  初始化 14 天金币平滑值。
5.  初始化 21 天工资前盈余平滑值。
6.  将 `_wageFiscalSampleDays[clanId]` 设为当前 Campaign 日。
7.  本次初始化不得再次推进 EMA。

旧存档缺少新 key 时的工资前盈余初始值：

-   优先使用已有有效的 7 天 `SmoothedIncomeLedger`
    加当前实际受管军事工资：
    `legacySmoothedIncome + actualMilitaryWage`。
-   如果旧 7 天平滑值不存在或无效，才退回当前：
    `raw.NetDailyIncome + actualMilitaryWage`。
-   金币平滑值没有历史金币账本，使用当前原始金币作为初始值。
-   不得用 0 初始化有效历史。
-   不得伪造过去 14 天或 21 天的样本。

新游戏无历史时：

-   金币平滑初始值 = 当前原始金币；
-   工资前盈余平滑初始值 = 当前原始净收入 + 当前实际受管军事工资；
-   采样日 = 当前 Campaign 日。

如果新增的金币、盈余、采样日三项中任意一项缺失、非有限或采样日位于未来，按该
Clan 的新工资账本整体重新初始化，避免两个通道的采样日期不一致。

### C3. 采样推进规则

新工资账本独立于原有采购账本。

-   只在真实授权的每日财政采样中推进。
-   `advanceSample == false`
    的读档初始化、战争变化、领地变化等评估不得推进。
-   同一 Campaign 日多次刷新不得重复推进。
-   仅当 `wageSampleDay < currentDay` 时推进一次。
-   如果历史采样日落后多个 Campaign
    日，只用本次真实读取的当前样本更新一次；不要伪造缺失日的历史收入。
-   原始财政数据读取失败或非有限时，不得覆盖已有有效平滑值，也不得推进采样日期。
-   不能因为一次读档或同日事件将 EMA 重置成当前样本。

### C4. 接入 `AttachFiscalLedger`

`ClanFinancialEvaluationService.AttachFiscalLedger()`
当前只接收旧收入、支出和日期字典。

扩展该入口，使新账本由 `ClanMilitaryManagementBehavior` 统一 Attach。

禁止新增第二个持久化 Behavior 或让 Model 自己保存静态历史。

## 阶段 D：财政采样与快照生成

### D1. 修改 `ClanFinancialEvaluationService.RefreshFiscal()`

路径：

`ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Services/ClanFinancialEvaluationService.cs`

保留当前流程：

``` text
CaptureInputs
  -> actual military wage
  -> TryReadRaw
  -> update fiscal histories
  -> ClanFiscalModel.Evaluate
  -> Plan
```

在同一次 `RefreshFiscal()` 中计算：

``` text
rawMilitarySurplus =
    raw.NetDailyIncome + actualMilitaryWage
```

注意：

-   `actualMilitaryWage` 必须来自本轮优化前的
    `inputs.Sum(item => item.ActualWage)`。
-   不能在 `ClanFinancialOptimizationCoordinator.Run()` 之后再取值。
-   不能将工资上限 `PaymentLimit` 当成实际工资。
-   不能使用七日预测工资 `ForecastWage7` 替代实际工资。
-   不能把采购费用、商队工资或雇佣兵费用作为受管军事工资加回。
-   对输入和相加结果做有限性检查。

分别更新：

  账本                                 周期 用途
  --------------------------------- ------- --------------------
  `SmoothedIncomeLedger`               7 天 原采购预算，保持
  `SmoothedExpensesLedger`             7 天 原采购储备，保持
  `SmoothedGoldLedger`                14 天 新财富工资预算
  `SmoothedMilitarySurplusLedger`     21 天 新收入保障工资预算

### D2. 修改 `ClanFiscalModel.Evaluate()`

路径：

`ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Models/ClanFiscalModel.cs`

调整参数，使它能够接收：

-   既有 7 天平滑净收入；
-   既有 7 天平滑支出；
-   14 天平滑金币；
-   当前原始工资前盈余样本；
-   21 天平滑工资前盈余；
-   原有采样日；
-   新工资采样日；
-   当前实际受管军事工资；
-   Revision。

计算顺序：

1.  验证输入。
2.  计算现有采购储备。
3.  计算现有采购预测、承诺预算和采购预算，公式不变。
4.  调用 `MilitaryWageBudgetModel` 计算财富预算和收入保障预算。
5.  取两个通道最大值，生成 `MilitaryWageBudgetRaw` 和整数
    `MilitaryWageBudget`。
6.  填充快照的诊断字段。

必须删除旧军事工资公式对以下内容的直接依赖：

-   `actualMilitaryWage` 直接加到最终预算；
-   `reserveDaily` 直接加到最终预算；
-   旧 `incomeAdjustment` 直接修正最终预算。

`actualMilitaryWage` 只保留为诊断字段及原始工资前盈余还原输入。

### D3. 保持当前活动财政模型

`TryReadRaw()` 继续读取：

``` csharp
Campaign.Current.Models.ClanFinanceModel
```

不得绕过当前活动模型直接调用 Native 默认模型。

------------------------------------------------------------------------

# 六、明确禁止修改的业务边界

本任务只更换氏族军事工资预算的计算来源。

以下文件或机制原则上不应修改：

## 6.1 工资分配和压力策略

`PartyManagement/Finance/Models/ClanMilitaryManagementModel.cs`

不得修改：

-   100% 首次触发压力；
-   90% 压力解除目标；
-   80% 付薪招募关闭门槛；
-   驻军/领队/其他野战部队优先级；
-   每日增长额度；
-   工资硬上限；
-   largest remainder 分配算法。

允许的变化：该 Model 从 `ClanFiscalSnapshot.MilitaryWageBudget`
读取的新预算值自然变化。

## 6.2 工资上限写入

`PartyManagement/Finance/Services/MilitaryWageAllocationService.cs`

不得修改：

-   `SetWagePaymentLimit()` 唯一写入所有权；
-   `SetGarrisonWagePaymentLimit()` 唯一写入所有权；
-   新建部队工资预留；
-   预留转换；
-   预留释放；
-   reservation token 语义。

## 6.3 财政优化和解散

`ForceManagement/Services/ClanFinancialOptimizationCoordinator.cs`

不得修改：

-   普通士兵裁减顺序；
-   返还封邑兵/驻军转移；
-   75 人等最低部队规模保护；
-   解散前比较逻辑；
-   `StartDisband()`；
-   Native 解散生命周期；
-   当前任务保护。

本任务只让其接收到更平滑、合理的新预算。

## 6.4 招募与建军

不得修改：

-   `ClanRecruitmentBudgetManager` 的采购池消费方式；
-   招募价格；
-   30 天承诺成本；
-   采购预算的正负收入预测；
-   新建部队 3000 工资预留；
-   `CanCreateManagedParty()` 的其他资格条件；
-   原版创建流程和 dry-run 行为。

注意：`ClanRecruitmentBudgetManager.ApplyFiscalSnapshot()` 现有 80%
工资门槛会自然使用新的工资预算，但门槛本身不变。

## 6.5 其他 Mod

不得改动 `ModifiedPolitics`、`ModifiedDiplomacy`、`ModifiedTroops`
等模块。

------------------------------------------------------------------------

# 七、诊断日志

## 7.1 修改位置

`ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Diagnostics/ClanMilitaryFinanceDiagnostics.cs`

`LogDailySummary()` 当前已经按 Clan、Campaign 日做状态变化去重，并通过
`RecruitmentLogFilter.ShouldLog(clan)` 限制日志范围。

保留该行为。

## 7.2 新日志必须解释双通道

每日摘要至少应包含：

  字段                    含义
  ----------------------- -------------------------------
  原始金币                当前真实 Clan 金币
  14 日平滑金币           财富通道实际输入
  原始净收入              Native 活动财政模型输出
  7 日平滑净收入          采购通道输入
  原始实际受管军事工资    采样时、优化前实际工资
  原始工资前盈余          原始净收入 + 实际受管军事工资
  21 日平滑工资前盈余     收入保障通道实际输入
  军事财富储备            `Max(30000, G14*0.4)`
  财富预算                财富通道输出
  收入保障预算            收入通道输出
  预算来源                `Wealth` 或 `IncomeSupport`
  最终工资预算            两通道取高后的整数值
  采购储备                原采购 `Reserve`
  原始/平滑支出           继续用于解释采购储备
  实际/七日预测工资       当前军事管理计划值
  采购剩余额度/承诺余额   继续使用原值

建议日志结构示意：

``` text
[军事财政] {CLAN_NAME}：
金币原始/14日平滑={GOLD}/{SMOOTHED_GOLD}；
净收入原始/7日平滑={RAW_NET_INCOME}/{NET_INCOME}；
受管实际工资={ACTUAL_MILITARY_WAGE}；
工资前盈余原始/21日平滑={RAW_MILITARY_SURPLUS}/{SMOOTHED_MILITARY_SURPLUS}；
财富储备={MILITARY_WEALTH_RESERVE}；
财富预算={WEALTH_BUDGET}；
收入保障预算={INCOME_SUPPORT_BUDGET}；
预算来源={BUDGET_BASIS}；
最终工资预算={WAGE_BUDGET}；
采购储备={PROCUREMENT_RESERVE}；
...
```

这只是字段结构，实际文本按当前本地化格式实现。

## 7.3 日志约束

-   不要每次 getter、每次重算都打印。
-   保持每日每 Clan 最多一条常规摘要。
-   高频细节仍走 Debug 或状态变化日志。
-   重要技术 reason code 使用英文。
-   中文日志使用 `GameTexts` 本地化，不得在 C# 拼接硬编码中文。
-   新增/修改 `modifiedarmy-zho-CN.xml` 时，保持占位符名称与 C#
    设置变量完全一致。
-   不能为了打印新数据再次调用 Native 财政模型；使用已生成的快照。

------------------------------------------------------------------------

# 八、测试方案

## 8.1 扩展 BehaviorTests

目录：

`ModifiedArmy/tests/ModifiedArmy.BehaviorTests`

当前 `Program.cs` 已有：

-   `FiscalSmoothingModel.Next(0,49) == 7`；
-   `ClanMilitaryManagementModel` 的 80/90/100% 规则测试；
-   工资分配测试；
-   财政日授权测试。

扩展 `ModifiedArmy.BehaviorTests.csproj`，链接新增：

``` text
ModifiedArmy/PartyManagement/Finance/Models/MilitaryWageBudgetModel.cs
```

在 `Program.cs` 增加新断言。

### EMA 测试

  输入                                    预期
  ----------------------------- --------------
  `Next(0,49)`（原 7 天方法）                7
  `Next(0,140,14)`                          10
  `Next(0,210,21)`                          10
  `Next(100,100,14)`                       100
  `Next(100,0,21)`                约 95.238095

### 双通道公式测试

1.  `G14=100000, S21=0`

    -   WealthReserve=40000
    -   WealthBudget=3000
    -   IncomeSupportBudget=0
    -   FinalBudget=3000
    -   Basis=Wealth

2.  `G14=45511, S21=4700`

    -   WealthReserve=30000
    -   WealthBudget=775.55
    -   IncomeSupportBudget=4512
    -   FinalBudget=4512
    -   Basis=IncomeSupport

3.  `G14=100000, S21=2000`

    -   WealthBudget=3000
    -   IncomeSupportBudget=1920
    -   FinalBudget=3000
    -   Basis=Wealth

4.  `G14=100000, S21=-5000`

    -   IncomeSupportBudget=0
    -   FinalBudget=3000

5.  `G14=30000, S21=5000`

    -   WealthBudget=0
    -   IncomeSupportBudget=4800
    -   FinalBudget=4800

6.  `G14=200000, S21=5000`

    -   WealthBudget=6000
    -   IncomeSupportBudget=4800
    -   FinalBudget=6000
    -   不能得到 10800（验证不是相加）。

7.  测试 30000、50000、75000、100000 等储备分界。

8.  测试负金币、极大数值、NaN、Infinity、`int.MaxValue` 边界。

9.  测试两通道相等时归类为 Wealth。

### 工资前盈余还原测试

至少覆盖：

``` text
raw net = -922, actual managed wage = 2587
raw pre-military surplus = 1665
```

``` text
raw net = 1767, actual managed wage = 4418
raw pre-military surplus = 6185
```

``` text
raw net = -5070, actual managed wage = 4679
raw pre-military surplus = -391
```

并证明：

-   在工资前盈余相同的情况下，改变 `actualMilitaryWage`
    不应直接改变最终预算；
-   actual wage 只影响本次工资前盈余样本的还原；
-   不能把 `actualMilitaryWage` 再加到 `MilitaryWageBudgetRaw`。

## 8.2 采购预算回归

本次不允许改变采购预算。

增加静态/单元回归检查，确认：

-   `ClanRecruitmentBudgetManager` 仍读取
    `NetDailyIncome`、`Reserve`、`RecruitmentTotalCommitment`、`RecruitmentTotalPurchase`；
-   `ClanFiscalModel` 的采购储备公式不变；
-   正收入预测 `0.10 * 7` 不变；
-   负收入预测 `1.50 * 30` 不变；
-   承诺比例 `0.10` 不变；
-   采购预算仍使用真实 `raw.Gold`；
-   新 `SmoothedGold` 不得被采购预算意外引用。

可在 `ModifiedArmy/tools/Test-ClanMilitaryManagement.ps1`
中加入静态检查。

## 8.3 采样和存档测试

验证以下场景：

1.  新游戏：首次有效采样正确初始化两条新 EMA。
2.  旧存档：不存在新增三个 key 时可以正常加载并初始化。
3.  旧存档初始化优先使用现有 7 天平滑净收入加当前实际工资，作为 21
    天工资前盈余的 warm start。
4.  读档初始化 `advanceSample=false` 不推进已有新 EMA。
5.  同一天重复刷新不重复推进。
6.  下一 Campaign 日的授权日结只推进一次。
7.  领地变化、战争变化、部队变化等非日结事件不推进 EMA。
8.  无效原始输入不覆盖历史值、不推进采样日。
9.  新增账本只保留现存 Clan；清理已消亡 Clan 时不误删其他 Clan。
10. Campaign 切换后运行时缓存重置，Behavior 持久化字典重新 Attach。

## 8.4 既有测试和 Release Gate

按当前仓库脚本检查并运行：

``` powershell
dotnet run --project .\ModifiedArmy\tests\ModifiedArmy.BehaviorTests\ModifiedArmy.BehaviorTests.csproj
dotnet run --project .\ModifiedArmy\tests\ModifiedArmy.WageTests\ModifiedArmy.WageTests.csproj
pwsh -NoProfile -File .\ModifiedArmy\tools\Test-ClanMilitaryManagement.ps1
pwsh -NoProfile -File .\ModifiedArmy\tools\Invoke-ReleaseValidation.ps1
```

注意：

-   `Test-ArchitectureReleaseGate.ps1` 会执行 ModifiedArmy 和
    ModifiedPolitics Release build，并检查受保护文件、SaveId 8/9
    等项目。
-   `Test-RuntimeAcceptanceEvidence.ps1` 检查
    `T01_T24_ResultMatrix.md`，静态测试通过不等于实机验收通过。
-   如果没有本次运行的游戏存档证据，必须将对应实机项标记为
    `BLOCKED`，不能伪造 `PASS`。
-   运行脚本前阅读参数和脚本行为；不要因为脚本内部会构建就重复执行无意义的构建。

------------------------------------------------------------------------

# 九、马涅俄利斯与索拉多斯验收

这两个氏族是本次公式的核心回归案例。

## 9.1 马涅俄利斯：短期亏损不能令预算骤降

重点观察日志中的：

-   金币原始值与 14 天 EMA；
-   原始工资前盈余与 21 天 EMA；
-   WealthBudget；
-   IncomeSupportBudget；
-   最终预算和来源；
-   实际工资；
-   `RequiresGlobalOptimization`；
-   `SafeOptionsExhaustedOrPendingTask`；
-   Native disband 开始与最终生命周期。

验收要求：

1.  短期单日亏损不能直接把 21 天平滑盈余改成当天亏损值。
2.  金币只下降一小部分时，财富预算不能因为单日净收入突变而同步崩溃。
3.  不能因为预算模型短期抖动导致连续裁军、整队解散、随后又重新创建。
4.  如果长期真实财富和工资前盈余均持续恶化，模型仍应允许触发财政优化；不能通过硬性保护永久禁止裁军。
5.  不要求保证该氏族永远不裁军；要求的是裁军必须来自持续的负担能力不足，而不是单日噪声。

## 9.2 索拉多斯：低储备但持续盈利不能被过度压制

重点观察：

-   14 天平滑金币；
-   21 天平滑工资前盈余；
-   收入保障预算；
-   最终预算来源是否为 IncomeSupport；
-   实际工资与预算差距；
-   是否仍出现没有持续亏损依据的整队解散。

验收要求：

1.  低金币余额不能自动压制持续盈利氏族的全部军事负担能力。
2.  如果 21 天平滑工资前盈余足以支持现有工资，IncomeSupport
    通道应当能够接管预算。
3.  不能把 WealthBudget 与 IncomeSupportBudget 相加。
4.  不能把真实金币安全检查取消。
5.  如果该氏族之后连续多日出现真正的工资前经营亏损，收入保障预算应逐步下降，不能永远保留过去的高盈利能力。

## 9.3 金币突然到账

构造金币大额增加场景：

-   原始金币突然增加；
-   14 天 EMA 逐日变化；
-   WealthBudget 逐日变化；
-   最终预算不能在同一日按原始金币跳升到新财富水平。

## 9.4 长期盈利突然恶化

构造工资前盈余由正转负场景：

-   21 天 EMA 逐日下降；
-   IncomeSupportBudget 逐日下降；
-   WealthBudget 独立存在；
-   最终预算取两个通道中较高者；
-   不得让一次负收入样本直接清零整个军事预算。

## 9.5 历史日志回放说明

历史日志回放必须从完整连续原始样本重建 14 天和 21 天 EMA。

如果日志不包含足够的历史样本，必须明确标记为"近似回放"，不能把用当前样本初始化的结果宣称为完整
14/21 天 EMA 历史结果。

不要把此前对话中的估算表直接写成自动化测试的精确预期值。

------------------------------------------------------------------------

# 十、实施文件范围

## 10.1 预期修改文件

  ----------------------------------------------------------------------------------------------------------------------------------------------------
  文件                                                                                                修改目的
  --------------------------------------------------------------------------------------------------- ------------------------------------------------
  `ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Models/FiscalSmoothingModel.cs`                  增加周期参数重载，保留 7 天旧方法

  `ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Models/MilitaryWageBudgetModel.cs`               新增纯双通道预算模型

  `ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Models/ClanFiscalModel.cs`                       使用新双通道模型生成军事工资预算，采购公式保持

  `ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Contracts/ClanFiscalSnapshot.cs`                 增加新工资预算诊断字段

  `ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Services/ClanFinancialEvaluationService.cs`      采集工资前盈余、维护独立 EMA、生成快照

  `ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Behaviors/ClanMilitaryManagementBehavior.cs`     新增三项持久化字典和初始化迁移

  `ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Diagnostics/ClanMilitaryFinanceDiagnostics.cs`   输出双通道预算解释字段

  `ModifiedArmy/ModifiedArmy/ModuleData/Languages/CNs/modifiedarmy-zho-CN.xml`                        更新每日财政摘要本地化占位符

  `ModifiedArmy/tests/ModifiedArmy.BehaviorTests/ModifiedArmy.BehaviorTests.csproj`                   链接新纯模型

  `ModifiedArmy/tests/ModifiedArmy.BehaviorTests/Program.cs`                                          新增 EMA 和双通道预算测试

  `ModifiedArmy/tools/Test-ClanMilitaryManagement.ps1`                                                增加采购不回归、双通道和新采样静态检查
  ----------------------------------------------------------------------------------------------------------------------------------------------------

## 10.2 原则上不修改文件

除非施工时发现实际必要且能说明理由，否则不修改：

-   `ClanMilitaryManagementModel.cs`
-   `MilitaryWageAllocationService.cs`
-   `ClanRecruitmentBudgetManager.cs`
-   `ClanFinancialOptimizationCoordinator.cs`
-   `ClanFinancialEvaluationPatch.cs`
-   `Main.cs`
-   `SubModule.xml`
-   `SaveableTypeDefiner` / SaveId 相关文件
-   其他模块代码
-   任何 XML 军事制度或兵种配置

如果必须修改以上文件，先在施工报告中说明调用链证据、必要性和风险，不得借机扩展需求。

------------------------------------------------------------------------

# 十一、建议施工阶段与阶段验收

## Phase 0：Preflight

-   检查本地 Git 状态、分支、HEAD。
-   读取 AGENTS 和代码组织规则。
-   重新检查上述源文件。
-   确认没有未提交改动被覆盖。
-   输出简短核查结果后继续，不需要等待用户重复批准。

完成条件：本地代码与方案涉及的审计快照差异已识别。

## Phase 1：纯模型

-   增加周期 EMA 重载。
-   新增 `MilitaryWageBudgetModel`。
-   编写纯模型测试。
-   不接入游戏流程。

完成条件：公式单元测试全部 PASS。

## Phase 2：持久化与采样

-   增加三项新字典。
-   增加 SyncData key。
-   Attach/Reset/cleanup。
-   实现旧存档 warm start。
-   保证同日不重复推进。

完成条件：采样与迁移逻辑可验证，既有 key 不变。

## Phase 3：财政快照集成

-   `RefreshFiscal()` 采集工资前盈余。
-   更新两条新 EMA。
-   `ClanFiscalModel.Evaluate()` 使用双通道取高。
-   保留旧采购计算。

完成条件：工资预算使用新模型，采购预算输入和公式未改变。

## Phase 4：诊断和本地化

-   增加双通道预算字段。
-   明确采购储备与军事储备。
-   更新中文摘要。
-   检查占位符。

完成条件：日志可以解释最终预算来自哪个通道。

## Phase 5：回归测试

-   BehaviorTests。
-   WageTests。
-   Test-ClanMilitaryManagement。
-   Release Gate。
-   检查 `git diff`。

完成条件：静态和构建检查全部 PASS；无法实机验证的项目明确 BLOCKED。

## Phase 6：实机验收

使用旧存档和新存档：

-   验证旧存档加载；
-   验证新游戏初始化；
-   验证同日采样；
-   验证马涅俄利斯；
-   验证索拉多斯；
-   验证金币大额到账；
-   验证长期盈利恶化；
-   观察连续 20～30 个游戏日；
-   确认没有因预算抖动造成部队反复解散和重建。

完成条件：有实际日志和存档证据，不以"编译成功"替代实机验收。

------------------------------------------------------------------------

# 十二、最终验收清单

Codex 完成后逐项报告：

    \# 验收项                              期望
  ---- ----------------------------------- -----------------
     1 金币 14 天 EMA                      PASS
     2 工资前盈余 21 天 EMA                PASS
     3 财富预算公式                        PASS
     4 收入保障预算公式                    PASS
     5 两通道取高，不相加                  PASS
     6 实际工资不直接进入最终预算          PASS
     7 实际工资仅用于还原工资前盈余        PASS
     8 使用优化前实际工资样本              PASS
     9 旧 7 天采购平滑不变                 PASS
    10 采购储备公式不变                    PASS
    11 采购承诺和采购额度不变              PASS
    12 新增 SaveData key                   PASS
    13 旧存档缺少新 key 可初始化           PASS
    14 同日重复评估不重复采样              PASS
    15 无效输入不污染历史账本              PASS
    16 100%/90% 压力规则不变               PASS
    17 80% 付薪招募门槛不变                PASS
    18 工资上限唯一写入者不变              PASS
    19 裁军和解散业务流程不变              PASS
    20 新诊断字段可解释预算来源            PASS
    21 中文占位符一致                      PASS
    22 BehaviorTests                       PASS
    23 WageTests                           PASS
    24 Release build / architecture gate   PASS
    25 旧存档实机验证                      PASS 或 BLOCKED
    26 新游戏实机验证                      PASS 或 BLOCKED
    27 马涅俄利斯 20～30 日观察            PASS 或 BLOCKED
    28 索拉多斯 20～30 日观察              PASS 或 BLOCKED

不得把 BLOCKED 改写成 PASS。

------------------------------------------------------------------------

# 十三、Codex 最终交付报告格式

完成后必须报告：

1.  **Git 基线**
    -   实际分支；
    -   实际起始 HEAD；
    -   最终 HEAD；
    -   工作区是否有用户原有改动。
2.  **代码改动**
    -   修改文件清单；
    -   每个文件改动目的；
    -   新增 SyncData key；
    -   旧 key 是否保持不变；
    -   是否修改了非目标业务边界。
3.  **公式验证**
    -   14 天 EMA；
    -   21 天 EMA；
    -   WealthBudget；
    -   IncomeSupportBudget；
    -   最终取高；
    -   至少列出 3 组数值断言。
4.  **采购回归**
    -   采购储备；
    -   采购预测；
    -   承诺额度；
    -   采购额度；
    -   证明没有被本次改动改变。
5.  **测试结果**
    -   每条命令；
    -   退出码；
    -   PASS/FAIL/BLOCKED；
    -   失败时提供真实错误，不得隐藏。
6.  **存档兼容**
    -   新存档；
    -   旧存档；
    -   新字段缺失迁移；
    -   同日重复采样。
7.  **实机观察**
    -   马涅俄利斯；
    -   索拉多斯；
    -   大额金币到账；
    -   持续亏损。
8.  **风险和未验证项**
    -   明确列出仍然 BLOCKED 的项目。
    -   不得声称编译成功就代表实机行为已通过。
9.  **Git 操作**
    -   不要自行 commit、push 或部署。
    -   等待用户后续指令。

------------------------------------------------------------------------

# 附录 A：本次审计所依据的主要源文件

审计快照：`400fb6968f1cdedbcc41b08b61c18766e0aee11b`

-   `AGENTS.md`
-   `ModifiedArmy/CODE_ORGANIZATION_RULES.md`
-   `ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Models/ClanFiscalModel.cs`
-   `ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Models/FiscalSmoothingModel.cs`
-   `ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Contracts/ClanFiscalSnapshot.cs`
-   `ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Services/ClanFinancialEvaluationService.cs`
-   `ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Behaviors/ClanMilitaryManagementBehavior.cs`
-   `ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Models/ClanMilitaryManagementModel.cs`
-   `ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Services/MilitaryWageAllocationService.cs`
-   `ModifiedArmy/ModifiedArmy/PartyManagement/Finance/Diagnostics/ClanMilitaryFinanceDiagnostics.cs`
-   `ModifiedArmy/ModifiedArmy/ForceManagement/Services/ClanFinancialOptimizationCoordinator.cs`
-   `ModifiedArmy/ModifiedArmy/Recruitment/Finance/ClanRecruitmentBudgetManager.cs`
-   `ModifiedArmy/tests/ModifiedArmy.BehaviorTests/Program.cs`
-   `ModifiedArmy/tests/ModifiedArmy.WageTests/Program.cs`
-   `ModifiedArmy/tools/Test-ClanMilitaryManagement.ps1`
-   `ModifiedArmy/tools/Invoke-ReleaseValidation.ps1`
-   `ModifiedArmy/tools/Test-ArchitectureReleaseGate.ps1`
-   `ModifiedArmy/tools/Test-RuntimeAcceptanceEvidence.ps1`
-   `code/DefaultClanFinanceModel.cs`
-   `code/Clan.cs`

# 附录 B：公式速查

``` text
G14 = EMA(Gold, 14)

RawMilitarySurplus =
    RawNetDailyIncome
    + ActualManagedMilitaryWageBeforeOptimization

S21 = EMA(RawMilitarySurplus, 21)

MilitaryWealthReserve =
    Max(30000, G14 * 0.40)

WealthBudget =
    Max(0, (G14 - MilitaryWealthReserve) / 20)

IncomeSupportBudget =
    Max(0, S21 * 0.96)

MilitaryWageBudget =
    Floor(Max(WealthBudget, IncomeSupportBudget))
```

注意：

-   `ActualManagedMilitaryWageBeforeOptimization` 只用于计算
    `RawMilitarySurplus`。
-   `WealthBudget` 与 `IncomeSupportBudget` 只取高，不相加。
-   原采购预算仍使用原始金币、7 天平滑净收入和 7 天平滑支出。
-   现有 100%/90% 财政压力规则、80% 招募关闭规则不变。
