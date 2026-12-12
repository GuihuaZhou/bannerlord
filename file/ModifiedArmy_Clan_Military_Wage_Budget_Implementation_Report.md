# ModifiedArmy 军事工资预算实施记录

## Git 与范围

- 分支：`main`。
- 起始和最终 HEAD：`400fb6968f1cdedbcc41b08b61c18766e0aee11b`；未提交、推送或部署。
- 开始时工作区只有未跟踪的设计文档，本次未覆盖这些文档。
- 读取了根目录 AGENTS.md 和 ModifiedArmy/CODE_ORGANIZATION_RULES.md；本地没有 ModifiedArmy/AGENTS.md 或更深层 AGENTS.md。
- 修改仅涉及 ModifiedArmy 财政模型、历史采样、存档接线、诊断、本地化和测试；其他模块源码未改动。

## 代码变更

以下路径除测试和工具外，均位于 `ModifiedArmy/ModifiedArmy/`：

| 文件 | 用途 |
| --- | --- |
| PartyManagement/Finance/Models/MilitaryWageBudgetModel.cs | 新增纯计算模型和预算来源枚举；double 中间值、取高、向下取整、安全饱和 |
| PartyManagement/Finance/Models/FiscalSmoothingModel.cs | 保留两参数 7 日公式；新增周期重载和可直接测试的工资历史采样策略 |
| PartyManagement/Finance/Models/ClanFiscalModel.cs | 接收两套独立历史，替换军事预算公式，保持采购计算 |
| PartyManagement/Finance/Contracts/ClanFiscalSnapshot.cs | 增加双通道输入和结果；删除无其他消费者的旧工资公式诊断字段 |
| PartyManagement/Finance/Services/ClanFinancialEvaluationService.cs | 优化前采集工资、读取活动财政模型、初始化和推进工资历史、重置和 Attach |
| PartyManagement/Finance/Behaviors/ClanMilitaryManagementBehavior.cs | 持有并持久化新增三字典，清理失效氏族，沿用原生命周期接线 |
| PartyManagement/Finance/Diagnostics/ClanMilitaryFinanceDiagnostics.cs | 每日摘要输出两个通道及来源，沿用原王国过滤和每日去重 |
| ModuleData/submodule_strings.xml | 更新英文摘要，新增预算来源文本 |
| ModuleData/Languages/CNs/modifiedarmy-zho-CN.xml | 对应中文和占位符 |
| ModifiedArmy/tests/ModifiedArmy.BehaviorTests/ModifiedArmy.BehaviorTests.csproj | 链接生产预算纯模型 |
| ModifiedArmy/tests/ModifiedArmy.BehaviorTests/Program.cs | 公式、边界、旧历史初始化、采样日期、非法输入测试 |
| ModifiedArmy/tools/Test-ClanMilitaryManagement.ps1 | 采购公式、双通道、存档 key、优化前捕获静态回归 |

另新增本交付记录。没有修改 Main.cs、SubModule.xml、SaveableTypeDefiner、工资分配模型、工资写入服务、财政优化协调器或采购管理器。

## 公式和数据流

```text
G14 = EMA(Gold, 14), alpha = 1/14
RawMilitarySurplus = RawNetDailyIncome + ActualManagedMilitaryWageBeforeOptimization
S21 = EMA(RawMilitarySurplus, 21), alpha = 1/21
MilitaryWealthReserve = Max(30000, G14 * 0.40)
WealthBudget = Max(0, (G14 - MilitaryWealthReserve) / 20)
IncomeSupportBudget = Max(0, S21 * 0.96)
MilitaryWageBudget = Floor(Max(WealthBudget, IncomeSupportBudget))
```

整数超过 int.MaxValue 时饱和；负金币按 0 计算财富通道；非有限模型输入明确拒绝；相等时来源为 Wealth。

| G14 | S21 | 财富预算 | 收入保障预算 | 最终预算 | 来源 |
| ---: | ---: | ---: | ---: | ---: | --- |
| 100000 | 0 | 3000 | 0 | 3000 | Wealth |
| 45511 | 4700 | 775.55 | 4512 | 4512 | IncomeSupport |
| 200000 | 5000 | 6000 | 4800 | 6000 | Wealth |

`CaptureInputs -> actual wage -> TryReadRaw -> histories -> fiscal snapshot -> Plan -> allocation/optimization` 的顺序保持。Native DefaultClanFinanceModel 中领队工资独立计入，其余 WarPartyComponents 排除领队，驻军另计；CalculatePartyWage 在非提款预测时返回 TotalWage。当前 CaptureInputs 的 WarPartyComponents 和封地驻军采集已有 HashSet 去重，领队仅计一次。本次沿用这些受管对象，没有加回商队、雇佣兵费用、贡赋、债务或自动招募费用。

仍读取 `Campaign.Current.Models.ClanFinanceModel`。财政快照在工资上限写入和裁军前生成，优化后重算计划时继续使用冻结快照，不重新采样盈余。

## 采购回归和业务边界

采购仍用原始金币、原 7 日净收入和支出历史：

```text
Reserve = Max(30000, Max(RawGold * 0.40, SmoothedExpenses * 14))
forecast = net >= 0 ? net * 0.10 * 7 : net * 1.50 * 30
commitment = 0.10 * Max(0, gold + forecast - reserve)
purchase = Min(commitment, Max(0, gold - reserve))
```

通过差异审查和静态公式检查确认采购储备、预测、承诺、采购额度未改。采购池消费方式、80% 付薪招募门槛、100%/90% 压力策略、工资优先级、每日增长、唯一写入所有权、建军预留、裁军和 Native 解散生命周期均保持。预算输出变化会按原有规则影响后续业务，这是本次预期效果。

## 存档和采样

新增 key：

- `modifiedarmy_fiscal_smoothed_gold_v1`
- `modifiedarmy_fiscal_smoothed_military_surplus_v1`
- `modifiedarmy_fiscal_wage_sample_day_v1`

保留所有旧 key、Saveable ID、SyncData 类型和 `_schemaVersion < 2` 迁移语义。新增历史使用现有 Dictionary<string,float/int> 形态，不把快照或枚举注册为存档类型。

- 旧存档缺少任一工资历史项、历史非有限或日期在未来时，整体初始化该氏族工资历史。
- 有效旧 7 日净收入优先用于工资前盈余初始值；否则使用当前净收入。金币使用当前观察值。
- 新游戏无历史时使用当前金币、当前净收入加实际工资；不以 0 替代有效观察。
- 初始化不额外递推。只有 Native 授权每日流程允许工资历史递推，同日最多一次。
- 跨过多日时只消费一次当前真实观察；不伪造缺失日。
- 非有限原始输入或盈余加和失败时不写入历史、不推进日期。
- 历史字典由 Behavior 持有；沿用 Campaign facade 重置后 Attach 的顺序，只清理已不存在/灭亡氏族的项。

上述是源码和纯策略验证结果，尚不构成真实存档序列化验收。

## 执行检查

| 检查 | 退出码 | 结果 |
| --- | ---: | --- |
| dotnet run --project ModifiedArmy/tests/ModifiedArmy.BehaviorTests/ModifiedArmy.BehaviorTests.csproj | 0 | PASS，最终 128 项断言 |
| dotnet run --project ModifiedArmy/tests/ModifiedArmy.WageTests/ModifiedArmy.WageTests.csproj | 0 | PASS，工资组成、说明、零/负系数和支付截断 |
| pwsh -NoProfile -File ModifiedArmy/tools/Test-ClanMilitaryManagement.ps1 | 0 | PASS，含采购和存档接线静态回归 |
| pwsh -NoProfile -File ModifiedArmy/tools/Test-LocalizationPlaceholders.ps1 | 0 | PASS |
| ModifiedArmy Release build | 0 | PASS，零错误 |
| ModifiedPolitics Release build（门禁依赖检查） | 0 | PASS，零错误，未改源码 |
| Invoke-ReleaseValidation.ps1，默认保护基线 72ef039 | 1 | FAIL，当前 HEAD 的 ARCHITECTURE.md 已有历史改动，本任务未修改它；运行到此停止，未进入内置 runtime gate |
| Test-ArchitectureReleaseGate.ps1 -ProtectionBase 400fb6968f1cdedbcc41b08b61c18766e0aee11b | 0 | PASS，本次差异保护检查和全部其余架构检查通过；不覆盖上行默认门禁失败结果 |
| Test-RuntimeAcceptanceEvidence.ps1 -RequireGo | 非零 | BLOCKED，24 项缺少实机证据，NO-GO；宿主组合命令返回 1 |
| git diff --check | 0 | PASS |

构建出现环境变量未设置、旧 API、MSIL/AMD64 引用架构警告；WageTests 的 restore 还出现 NuGet 漏洞元数据源不可访问的 NU1900 警告。未把这些警告当作运行时验证。补跑架构门禁使用进程级 NuGetAudit=false 避免重复访问该元数据源，没有修改项目配置。

## 计划验收项

| # | 验收项 | 结果与证据范围 |
| ---: | --- | --- |
| 1 | 金币 14 日 EMA | PASS，生产策略测试 |
| 2 | 工资前盈余 21 日 EMA | PASS，生产策略测试 |
| 3 | 财富预算公式 | PASS，多个财富边界数值 |
| 4 | 收入保障公式 | PASS，正负盈余和接管案例 |
| 5 | 取高不相加 | PASS，6000 与 4800 输出 6000 |
| 6 | 实际工资不直接锚定预算 | PASS，模型仅接收平滑金币/盈余 |
| 7 | 工资用于还原盈余 | PASS，-922+2587=1665，1767+4418=6185 |
| 8 | 使用优化前工资 | PASS，调用顺序审查和静态检查 |
| 9 | 原 7 日采购平滑 | PASS，旧方法未改和测试 |
| 10 | 采购储备不变 | PASS，差异和静态检查 |
| 11 | 采购承诺/采购额度不变 | PASS，差异和静态检查 |
| 12 | 新增 SaveData key | PASS，SyncData/空值处理/Attach 审查 |
| 13 | 缺少新 key 可初始化 | PASS，纯策略和接线；真实旧存档见 25 |
| 14 | 同日不重复推进 | PASS，纯策略测试 |
| 15 | 无效输入不污染历史 | PASS，纯策略测试和读取失败前置返回 |
| 16 | 100%/90% 压力规则不变 | PASS，原文件无差异、既有断言 |
| 17 | 80% 付薪门槛不变 | PASS，原文件无差异、既有断言 |
| 18 | 工资唯一写入者不变 | PASS，静态门禁 |
| 19 | 裁军/解散流程不变 | PASS，相关源码无差异；运行时结果未验收 |
| 20 | 日志可解释预算来源 | PASS，快照字段和对应变量接线审查 |
| 21 | 中英文占位符一致 | PASS，本地化脚本 |
| 22 | BehaviorTests | PASS，128 项 |
| 23 | WageTests | PASS |
| 24 | Release/architecture gate | 构建 PASS；默认旧基线门禁 FAIL；任务起始基线门禁 PASS，详见上表 |
| 25 | 旧存档实机 | BLOCKED，无游戏加载/往返存档证据 |
| 26 | 新游戏实机 | BLOCKED，无游戏初始化证据 |
| 27 | 瓦勒里安诺斯 20–30 日 | BLOCKED，无本版本观察日志 |
| 28 | 索拉多斯 20–30 日 | BLOCKED，无本版本观察日志 |

金币大额到账、长期经营恶化、同日事件与重载、两类氏族预算压力以及解散后重建循环仍须实机观察。没有用历史不完整日志伪造 14/21 日回放，也没有修改运行时矩阵为 PASS。实现和自动检查已交付，完整发布验收仍为 NO-GO。
