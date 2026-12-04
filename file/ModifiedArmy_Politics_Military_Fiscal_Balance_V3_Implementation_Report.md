# V3 实施与验证交接

日期：2026-12-04。分支：`main`。最终 HEAD：`e70c604cafab63403f986651c49cbe8fc8782ec4`（未提交）。

依据仅为 `ModifiedArmy_Politics_Military_Fiscal_Balance_Codex_Plan_V3.md`、当前源码、最新 `code/` 及本机游戏程序集。未部署、未提交、未推送；`code/`、ModifiedDiplomacy、存档类型/字段/键、兵员生命周期、工资模型均未修改。仓库没有 `ModifiedArmy/AGENTS.md`；遵循根 AGENTS.md 和 ModifiedArmy/CODE_ORGANIZATION_RULES.md。

## 实施结果

1. `ModifiedArmy/ModifiedArmy/ModuleData/militaryConfig.xml` 仅改帝国新批次免薪 35→28 天、瓦兰迪亚新返乡批次冷却 2→3 周。阿塞莱原已为 3/4/3，保留。旧批次仍读保存的 FreeWageDays/WaitWeeks，未新增迁移；实机旧档验证仍待完成。
2. `ModifiedPolitics/ModifiedPolitics/ModuleData/settlement_economy.xml` 和 `SettlementEconomy/Config/SettlementEconomyConfig.cs` 增加港口城市容量 ×1.20 和文化财政配置。旧 XML 缺港口节点默认 1.20；缺文化/税种/维度贡献零。重复/未知财政文化、负数、NaN、Infinity 拒绝。村庄/城堡及非港口不额外乘港口系数；已保存人口没有写入或重置。
3. `ModifiedArmy/.../Fief/Models/FiefPartyManager.cs` 新增只读单村理论减免接口；`PartyData/FiefPartyData.cs` 共享标准工资计算，保留旧全领地浮点接口。单村只从当前所属封地查询，包含恢复中、Ready/Serving/Cooling 和伤员；工资使用活动 PartyWageModel.GetCharacterWage、实际兵种等级及配置比例，不使用战时倍率或免薪后的实际工资。
4. 新增 `SettlementEconomy/Models/CulturalFiscalModel.cs`、`FiscalMath.cs`、`FeudalTaxReliefModel.cs`：按聚落/实际所属家族/王国三维求和；村庄先抵本村减免，仅不足转给所属堡垒。不跨村、不扣关税/项目、不结转未兑现部分。每村理论减免向下取整一次，文化后的村庄毛收入以 decimal 处理配置浮点噪声后向下取整；汇总用饱和 long，收入用饱和 int。
5. 新增 `SettlementEconomyClanFinanceModel.cs`，仅重写村庄收入和城镇关税；`HeroOffices/Models/OfficeSettlementModels.cs` 保持唯一土地税模型，政策改为通用加法，文化作为独立乘区，再扣村庄不足之和。Main.cs 注册模型及无持久化字段的最终模型兼容性检查。
6. 新增 `FiscalExplainedNumber.cs`：保留本体金额、因素、限值；定额减免归一化，遇极小因子被本体忽略、取消误差或整数截断变化时重建最终金额。重建先保存解释，避免 ExplainedNumber 浅复制共享 explainer 导致重复解释。所有城镇 ExplainedNumber 收入上限为不超过原上限且可安全转 int 的最大 float（2147483520），防止本体消费者强转溢出。
7. 新增 `SettlementEconomy/Diagnostics/FiscalDiagnostics.cs`：模型实例内保存去重字符串，不保存 Campaign/Party 等对象引用。归属异常和负税池仅通过共享玩家王国过滤器输出文件警告；模型注册冲突作为系统诊断报告。任一配对模型被覆盖时，封建减免两端整体停用，避免单端扣税；不替换其他 Mod 最终模型。
8. `KingdomFief/UI/KingdomSettlementFinanceVMMixin.cs` 保留净收入为零的村庄行。中文语言 XML 使用简洁的文化税收加成与封建兵税赋减免标题，说明明细展示实际货币增减额，不再包含括号说明。未新增会再次计入合计的减免行。城镇税率选择器本身没有使用旧乘法字符串，因此无需修改。

## 结算与跨模块证据

- 安装游戏 DLL：`D:/Steam/steamapps/common/Mount & Blade II Bannerlord/bin/Win64_Shipping_Client/TaleWorlds.CampaignSystem.dll`。
- SHA-256：`D7E5C67A04EF83964C882FDA2A1F20F0E2AFAF2BFE31345ED31D1061C495D462`。
- 实际 DLL 反射/IL 已核实两个入口可 override，AddSettlementIncome 先算土地税，随后对村庄使用 callvirt CalculateVillageIncome。继承的贸易协议和王室政策路径没有重写。
- 毛收入明确调用 base.CalculateVillageIncome(false)，避免从最终净收入反推毛收入；全程没有跨调用/跨日快照、额外兵员账本或全局重入保护。
- true 路径先读取原始平滑提取量，再调用 base(false) 计算，最后仅从原税池减去原始提取量一次，再发一次净收入资产事件。false 不扣池、不发事件。没有直接 GiveGoldAction，家族实际金钱仍由本体每日总账发放。事件回调可能抛错，保留本体“扣池在前、事件在后”的语义，不加重试/补偿。
- 编译产物 IL 核实：村庄和关税入口各有一个税池写入点、一个资产事件发送点，且先写池再回调；三个总入口 CalculateClanGoldChange/Income/Expenses 仍由 DefaultClanFinanceModel 声明，未绕过 ModifiedDiplomacy 的 Harmony Postfix。该检查是结构证据，不等同于在实机中监听到事件次数。
- SettlementFinanceBreakdown、家族财政 UI、AI 招募预算、WarPotential 保持读取活动财政模型；税收 AI 使用财富档位和忠诚/繁荣预估，没有旧独立乘区假设需要改写。
- 无 Army→Politics 反向依赖；Politics→Army 原方向保留，所有依赖声明未修改。附庸贡赋的 IsBuildingAssessment guard 保持；外交模块只做编译兼容验证。

## 已执行验证

| 检查 | 结果 | 说明 |
|---|---|---|
| ModifiedArmy Release 构建 | PASS | 实际游戏程序集引用，0 errors |
| ModifiedPolitics Release 构建 | PASS | 实际游戏程序集引用，0 errors |
| ModifiedDiplomacy Release 构建 | PASS | 未修改源码，0 errors |
| 新增 FiscalBalance 可执行测试 | PASS | 150 项断言；源文件复用真实配置/文化/算术/ExplainedNumber 适配器；另检查实际游戏 DLL 与生产 DLL IL |
| M01、帝国港口 P01 数值 | PASS | 军事 XML 定点修改；港口墙 1/2/3 容量 1344/2352/3360 |
| 财政配置兼容/非法输入、八组混合文化/无王国/无家族 | PASS | 无 Campaign 的对象夹具与真实配置反序列化，不能替代实际易主/转投测试 |
| F01–F11 关键算术 | PASS | 2220/1850/1620/1200、关税1495/1625/1300、固定减免1920、原版-1因子被加法政策抵消后300、固定建筑金额、有限上限、极小因子、整数边界 |
| R01–R10 | PASS | 村庄/堡垒净额、未兑现额、守恒、按村向下取整；包括R07不向有盈余村追加扣款 |
| MA 既有本地化检查 | PASS | 原脚本未修改 |
| 新财政本地化占位符 | PASS | 英文 TextObject 与中文 PERCENT/AMOUNT 等占位符一致 |
| git diff --check | PASS | code/、外交源码与受保护文件本次无改动 |
| 默认 ArchitectureReleaseGate | FAIL（既有基线差异） | 默认 ProtectionBase=72ef039；HEAD 中 ARCHITECTURE.md 已与该基线不同。本次与 HEAD 比较该文件零改动；其他构建/架构检查通过。未修改门禁或历史文档掩盖结果 |
| 既有 Test-HearthGrowthMath.ps1 | FAIL（既有断言失配） | H17/Burden 预期 -0.14、实际0；脚本仍引用已无配置的 burdenPerCapacity。使用 HEAD 原始 XML 再运行同样失败，未修改脚本或恢复旧机制 |
| Test-RuntimeAcceptanceEvidence -RequireGo | BLOCKED / NO-GO | T01–T24 均缺实机证据。未把构建或对象夹具测试标为运行时验收通过 |

构建保留既有架构不匹配（MSIL/AMD64）、BuildResources 环境变量、过时 API 等警告，没有为本任务修改项目构建设置。最终可执行测试：

```powershell
dotnet run --project .\ModifiedPolitics\tests\FiscalBalance\FiscalBalance.csproj -- D:\workspace\bannerlord D:\workspace\bannerlord\ModifiedPolitics\ModifiedPolitics\bin\Release\netstandard2.0\ModifiedPolitics.dll
```

## 待实机验证（BLOCKED）

- M02–M04：旧帝国35天批次、旧瓦兰迪亚剩余冷却、新批次28天/3周、超期工资。
- P04：载入旧档不重置已保存人口；各文化港口人口、职业兵阈值及 UI 实际读取。
- 同批兵 Ready/Serving/Cooling、伤员、升级、死亡、俘获、解散和易主后的当前合法记录；双堡垒隔离。
- C01–C13 的完整运行时链：重复 false 不写池/发事件；C02 5000→4000且净1625事件一次；C03 500→400、村净0、堡垒不足180；劫掠/被劫掠状态；村庄遍历顺序；每日家族金币入账；LandTax/WarTax/CrownDuty/RoadTolls；贸易协议；附庸递归预估/贡赋；UI和AI同状态金额；旧档退出再开；第三方模型加载顺序冲突。
- 启动日志应确认 `OfficeSettlementTaxModel` 与 `SettlementEconomyClanFinanceModel` 配对生效。若其他 Mod 替换其中一个，会有明确冲突日志并停用本方案配对减免，不会静默只扣一端。实际第三方 Mod 组合尚未验证。

结论：V3 源码实现和可执行的构建/算术/API/IL检查完成；发布与实机验收仍为 NO-GO，不能把上述待测项目视为通过。

## 后续规范调整

- 本体查询先验证再使用：补充聚落与绑定对象关系、空对象、建筑集合、平滑系数、税池扣除范围、标准工资和兵员计数、文化加成及 ExplainedNumber 非有限值检查。异常数据不进入自定义扣池路径；合法数据仍保留原结算公式与一次扣池、一次事件契约。
- UI 去掉折算因子和折算基数括号说明。保留文化名义比例，解释行改为实际货币增减额；已增加明细中实际文化收益370及空参数入口的回归断言。
- 必要日志由财政诊断助手构造：非法输入 Warn、每日每项资产首笔扣池 Debug、堡垒每日首次只读税额评估 Debug、扣池后资产事件异常 Error。均含对象名称、家族、原因或前后金额；实体日志使用共享玩家王国过滤器，按对象原因去重或按日限流，不重复业务操作。
- 本轮 ModifiedArmy 与 ModifiedPolitics Release 构建通过，0 errors；150 项财政断言、精简 UI 文案及本地化占位符检查通过。测试中的空城镇模型采用隔离夹具验证入口保护，没有启动实机或宣称存档验收通过。
- 未部署、未提交。既有静态门禁基线差异、旧人口脚本断言失配及实机运行证据 BLOCKED 状态保持，未为通过检查修改这些脚本。