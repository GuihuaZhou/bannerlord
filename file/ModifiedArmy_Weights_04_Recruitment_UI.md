# 04 · 招募管理 UI：职业兵与封建兵双页签

## 任务与范围

依赖阶段01～03已完成：每封地独立 FiefPartyTemplate、三套预设和零权重；一个统一权重 Behavior（职业兵、封建兵独立持久化记录），通过 TrySetFiefWeights 提交。仅扩展现有玩家 UI，不修改权重数值、存档模型、供养、生产、征召或升级业务算法。本阶段不实现雇佣兵页签或自定义封建兵权重。

路径相对于 `ModifiedArmy/ModifiedArmy/`，Prefab 例外位于 `ModifiedArmy/GUI/Prefabs/`。先阅读 AGENTS.md/agent.md 与当前源码及前三阶段交付的实际 API/Behavior 类名。不要重建现有弹窗体系，不自动部署/提交。

## 1. 现有 UI 源码基线

| 文件 | 现状 |
|---|---|
| `Recruitment/Preferences/Presentation/SettlementProfessionalPreferenceMenuBehavior.cs`（若02重命名用实际名） | 注册 `town_keep`、`castle` 的「招募管理」，只允许玩家家族拥有的 fortification；Tick 调用 ScreenService.Tick |
| `Recruitment/Preferences/Presentation/RecruitmentWeightScreenService.cs` | 单个静态 GauntletLayer/movie/VM；ui_partyscreen 图集加载/卸载；焦点、输入限制、ESC、OnPopScreen、失败回滚 |
| `Recruitment/Preferences/Presentation/RecruitmentWeightVM.cs` | 构造时获取职业兵 EligibleEntries 和 Reconcile 权重；Reset/Apply/Cancel；打开时 owner/template 身份验证；百科导航 |
| `Recruitment/Preferences/Presentation/RecruitmentWeightTroopItemVM.cs` | 头像、名称、Tier/Type 图标、权重0～9、加减、百科 |
| `ModifiedArmy/GUI/Prefabs/ModifiedArmyRecruitmentWeightPopup.xml`（仓库根相对） | 740×512、原生百科背景、标题、关闭按钮、滚动兵种列表、底部恢复默认和应用 |
| `ModuleData/Languages/CNs/modifiedarmy-zho-CN.xml`、`ModuleData/submodule_strings.xml` | 现有本地化，新增文本使用对应资源规则 |

保持一个菜单入口、一个弹窗、两个页签。既有 OptionId 可保留，避免重复菜单；城镇领主大厅/城堡出现「招募管理」。不在查看封邑子菜单加入口，不允许村庄/外国城镇编辑。原入口 `CanOpen` 的 owner 条件保留，并在提交时再次校验。

## 2. 布局（可施工的控件规格）

```
                  招募管理                    ×
          [ 职业兵 ]    [ 封建兵 ]
   封建兵页： [ 默认 ] [ 质量优先 ] [ 数量优先 ]
   ┌─────────────────────────────────────┐
   │ 头像+Tier/类型图标   兵种名称         权重 │
   │ ...                                 │
   └─────────────────────────────────────┘
   权重为0时停止新增该分支供养配额，已有士兵不受影响。
            [取消/恢复默认]   [应用修改]
```

- 复用 `StdAssets\\standart_popup`、`Encyclopedia.Canvas`、`StdAssets\\tabbar_popup`、`Party.TroopTupple.Right`、`Party.TroopBack`、现有兵种卡和按钮 brush；继续加载 `ui_partyscreen`。不要直接移植整套 PartyScreen 控件及其转移业务。保持原生风格。
- 职业兵页保留原有行布局：头像/名称可跳百科，单一权重，减/加按钮、0～9范围，底部「恢复默认」「应用修改」。封建兵行只显示一个权重，不显示 +/-；不同时列当前/默认/预览三列。模式按钮置于列表上方，选中态清晰。
- 封建兵列表显示实际独立模板 `TroopEntries` 的全部基础兵种（包括权重0、兵营不足、库存0），保持 XML 顺序；不显示升级树额外兵种，不复用职业兵 EligibleEntries 过滤。使用同样的 `CharacterImageIdentifierVM`、`CampaignUIHelper.GetCharacterTierData/GetCharacterTypeData` 和本地化 `troop.Name`。
- 页面切换显示对应控件；保留滚动条和 ClipRect。740×512为原尺寸，可适当增高/调整 margins，先检查5个兵种及长中文/英文名称是否重叠，低分辨率 UI 缩放下可滚动。禁止为显示全部行硬编码固定兵种数。
- 默认打开职业兵页以保留既有入口体验（施工建议）；封建兵模式按钮「默认」「质量优先」「数量优先」。提示文案用本地化，说明0权重语义；当前无可用模板时显示空状态并禁用应用，职业兵页仍正常。

## 3. VM 结构与绑定要求

`RecruitmentWeightVM` 作为 popup 根 VM，独立维护职业兵/封建兵草稿及打开时的实际权重快照、所属 templateId 和 ownerClanId。可新增内部 Tab 枚举 Professional/Fief，公开可绑定属性 `IsProfessionalTab`、`IsFiefTab`、`IsDefaultSelected`、`IsQualitySelected`、`IsQuantitySelected`、`Troops` 或两套 binding list、`CanApply`、`IsEmpty`、提示文本等。新增 `ExecuteSelectProfessionalTab`、`ExecuteSelectFiefTab`、`ExecuteSelectDefault`、`ExecuteSelectQuality`、`ExecuteSelectQuantity`；所有受切页/模式/草稿影响的属性及时触发 `OnPropertyChangedWithValue`，核对 Prefab 绑定属性名和 command。不得复用一个草稿覆盖另一页。

`RecruitmentWeightTroopItemVM` 复用头像及百科；增加 `IsWeightEditable`（职业 true，封建 false），加减按钮在封建页隐藏并禁用；职业兵才调用 NormalizeProfessionalWeight/0～9。封建权重只由合法预设或实际值加载，不允许通过命令越权逐项编辑，不能被职业兵 setter 裁剪。可增加内部 `SetPreviewWeight` 或两个轻量行 VM（若更符合现有绑定），避免重复头像构建逻辑。

初次打开封建兵页：从统一 Behavior 的 GetFiefWeights/实际 Entry 获取完整生效权重，不调用 Update、不覆盖历史存档。和模板 `GetTroopWeights(Default/Quality/Quantity)` 精确比较键和值；匹配则高亮对应模式；多套完全一致时按 Default→Quality→Quantity 选中（确定性 UI 规则）；无匹配则三个按钮均不选中，显示实际值及「当前权重」提示，直到玩家选择预设。选择模式刷新草稿，只显示预览，不写入运行时或存档；不依赖模式字段持久化。

## 4. 应用、取消与草稿状态

两个页签独立草稿，切换时保留草稿；本阶段采用以下建议细节（原讨论未单独确认）：

- 职业兵页继续通过 `TrySetProfessionalWeights(settlement, weights, Clan.PlayerClan)`（或02最终接口）提交当前完整合法键集合；恢复默认只修改职业兵草稿，原候选清理在 Behavior 内执行。保持已有可用性及0～9规则。
- 封建兵页 `ExecuteApply` 在用户明确选择合法预设、当前模板/owner/运行时状态仍有效时调用 `TrySetFiefWeights(settlement, selectedMode, Clan.PlayerClan)`。不能直接修改 Entry、缓存、存档或调用 FiefPartyData.Update 绕过权限。预览若与当前相同可禁用应用；历史权重未匹配任何模式时不得自动应用默认。
- 点击应用只提交当前页，不做跨页联合事务。成功后更新当前页基线；另一页存在未提交修改则保持弹窗打开，否则按现有行为关闭。失败保持弹窗及草稿，显示本地化失败提示。重新加载其他页的实际数据不得覆盖其尚未提交草稿。
- 封建兵页的「取消修改」若提供，仅恢复该页草稿为当前实际权重；关闭按钮/ESC 按现有行为关闭弹窗并丢弃未提交草稿，已提交修改不回滚。无需新增确认弹窗。打开百科仍保留当前页签/两页草稿，返回不重建/关闭弹窗。
- UI 打开时校验 owner/template ID，在提交时重新核对对应体系的合法兵种集合、owner、模板及选中模式预览一致性；若打开期间数据变化导致预览过期，应拒绝并提示重新打开/刷新，不能把旧草稿提交到新所有者或新模板。封建兵锁定兵营不是非法权重，仍显示全部基础兵种。职业兵或封建兵任一页不可用不能导致另一页无法打开。

## 5. ScreenService 与本地化

原 `RecruitmentWeightScreenService` 仍为唯一 popup 生命周期管理者：防重复 Open、原 host、GauntletLayer、InputUsageMask.All、GenericPanelGameKeyCategory、ui_partyscreen Load、LoadMovie 原名称、OnPopScreen、TrySetFocus、Tick Exit、Close 逆序释放、异常回滚、OnFinalize 均保留。仅调整统一 Behavior 类型引用和扩展后的 VM；验证百科成为 top screen 再 pop 不关闭原 host layer。Prefab 不新建平行 movie，保持部署目录与命名不变。

新增中文与英文文本建议：职业兵/Professional troops、封建兵/Feudal troops、默认/Default、质量优先/Quality first、数量优先/Quantity first、当前权重/Current weights、取消修改/Cancel changes、权重为0时停止新增该分支供养配额，已有士兵不受影响、当前封建兵模板不可用、权重应用失败（所有权/模板/运行时变化）。遵循现有 TextObject id 和 ModuleData 本地化机制，保留现有职业兵「招募管理」「恢复默认」「应用修改」及其 ID，英文 fallback 不硬编码中文。

## 6. 验收测试

| 测试 | 预期 |
|---|---|
| 玩家城镇/城堡打开菜单 | 只有一个招募管理入口、两个页签 |
| 外国城镇/村庄 | 不出现可修改入口 |
| 职业兵页加减/恢复默认/应用/取消 | 原行为完整，0～9，不影响封建兵 |
| 瓦兰迪亚封建兵列表 | 骑士、轻骑兵、封建步兵、普通步兵、征召弩兵均显示；Tier/类型/头像正常 |
| 切换质量/数量/默认 | 分别显示2:1:4:0:1、0:0:0:5:3、1:1:2:3:2（按上述兵种顺序） |
| 选择模式但未应用 | 实际权重及存档不变 |
| 应用封建兵模式 | Behavior 保存实际权重，配额立即失效并刷新，不影响另一城/职业兵 |
| 兵营不足、权重0、库存0 | 对应基础兵种仍显示；没有逐项加减按钮 |
| 历史实际权重不匹配预设 | 三个模式均不选中，实际数值仍显示 |
| 两页都有草稿，应用一页 | 另一页草稿保留；应用当前页后不误提交另一页 |
| 点击兵种进入百科再返回 | 弹窗、页签、草稿保留 |
| 关闭/ESC/宿主退出、打开失败 | 无重复 layer/movie、焦点和图集资源正常释放 |
| 打开期间所有权/资格变化 | 过期提交拒绝，不能修改另一所有者 |
| 多分辨率、长名称、列表滚动 | 无遮挡、裁切错位或交互阻挡 |

检查 XML well-formed、所有 DataSource/Command 绑定与 C# 属性匹配、`git diff --check`、编译 ModifiedArmy。实际游戏中验证布局、输入及读档应用；无法运行则明确未验证，不宣称实际 UI 正常。报告修改文件、测试结果、实际尺寸/绑定变化和风险，不部署/提交。建议 commit `fix(recruitment): add feudal weight presets to recruitment popup`。
