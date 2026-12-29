---
title: feat: 滚轮时间选择器（工作时段与定点提醒时刻）
type: feat
status: active
date: 2026-12-29
---

# feat: 滚轮时间选择器（工作时段与定点提醒时刻）

## Summary

沿用当前 Sage 自然配色与连续圆角风格，新增一个可复用的「小时：分钟」滚轮时间选择器控件：小时/分钟两列竖向列表，鼠标滚轮选择，选中项带居中选中框。该控件在两处替代现有文本输入：设置页「基础设置·工作时段」的起止时间、编辑提醒弹框「触发方式=定点」的每日时刻。配置模型、校验语义、调度器与持久化格式完全不变。

---

## Problem Frame

工作时段起止与定点提醒时刻目前都靠手输 `HH:mm` 文本框（`TimePillBox` / `InputBox`），输入时需记住冒号与补零、容易格式出错，也没有「滚轮竖列选择」的直观体验。计划在不引入新视觉体系、不改变既有校验与存储语义的前提下，提供一个符合当前设计令牌的时间选择器，并统一这两处时间输入方式。

---

## Assumptions

*该计划从用户请求直接进入（无上游 brainstorm，LFG pipeline 模式，无同步交互确认）。以下为计划期推断取舍，实现与验收以这些为准：*

- **A1 · 选择器以窗口内浮层（overlay）呈现**：点击时间胶囊触发打开，卡片锚定在触发控件附近（空间不足时上翻），不内联展开。设置窗口固定 520×600，内联两列滚轮会显著挤压列表区或导致弹框溢出。
- **A2 · 滚轮方向与既有 `IntervalBox` 一致**（上滚 +1、下滚 -1）；每列按 120 的滚轮增量走一步（一个物理刻度 = 一步，触控板细粒度增量累积到 120 才走一步、余量保留），列表以约 0.18s ease-out 平滑滑动到目标行。
- **A3 · 两列均循环**：00↔23、00↔59，不在边界卡死。
- **A4 · 除鼠标滚轮外，点击可见行也会把选中项跳到该行**：列表型控件的自然伴随交互，成本低，便于无滚轮场景。
- **A5 · 选择即生效**：滚轮变化时实时写回触发胶囊的 `HH:mm` 文本；点击选择器外部或按 Esc 关闭，不额外增加「确定」按钮，关闭不撤销。
- **A6 · 两处均移除键盘手输时间**；模型层 `AppConfig.TryParseTime` / `TryValidate` 等解析与校验保留不变（服务旧配置与防御）。
- **A7 · 选中框视觉沿用现有 token**：`AccentSoft` 填充 + 1px `Accent` 边框 + `Accent` 文字 SemiBold + 圆角 10；非选中行按与中心行的距离降低不透明度（±1 = 0.55、±2 = 0.28，作为派生值记入设计文档）。选择器卡片复用 `CardBack` + 1px `Border` + 圆角 16、无投影（与现有弹框一致，避免分层窗口软件渲染逐帧重算阴影）。

---

## Requirements

- R1. 新增可复用时间选择器控件：两列竖向列表（小时 `00–23`、分钟 `00–59`），中间以「:」分隔，呈现为「小时：分钟」。
- R2. 鼠标滚轮作用于指针悬停的列，逐行滚动选择；两列循环；选中值变化以平滑滑动过渡。
- R3. 当前选中行带「选中框」样式：固定居中的选中框，竖向列表从框中穿过；非选中行弱化显示。
- R4. 外观全部沿用当前设计 token（Sage 自然配色 / Squircle 圆角 / 现有字号体系，不新增颜色 token）；新增组件尺寸、状态、动效与派生透明度同步写入 `DESIGN_TOKENS.md`（含机器可读 JSON，按文档规则 8）。
- R5. 设置页「基础设置 · 工作时段」的开始/结束时间改用该选择器选择（替换原 `TimePillBox` 文本输入）；保存仍写入 `WindowStart` / `WindowEnd` 的 `HH:mm`，保留「工作时段结束必须晚于开始」等既有校验。
- R6. 编辑提醒弹框「触发方式 = 定点」的每日时刻改用该选择器选择（替换原 `HH:mm` 文本框）；缺失或非法旧值回退默认 `08:30`；保存仍写入 `TimeOfDay` 的 `HH:mm`。
- R7. 非目标行为不变：间隔提醒、定点调度、配置模型与持久化 JSON 格式、`ReminderRowVm` 展示均不变。
- R8. 选择器打开/关闭/生命周期交互正确：点击触发胶囊打开；点击外部或 Esc 关闭；Esc 先关选择器再走既有关闭顺序（确认弹框 > 编辑弹框 > 窗口）；弹框打开/关闭、触发方式切回「间隔」、弹框内弹提示框时选择器不得残留。
- R9. 构建 0 警告 0 错误，既有与新增单测全绿，程序可运行且冒烟通过。

---

## Scope Boundaries

- 不做：手输时间（键盘输入）与滚轮并存。
- 不做：秒级选择、12/24 小时制切换、AM/PM、固定分钟步长（如 5 分钟）选择。
- 不做：键盘方向键导航、可访问性焦点导航、触摸拖拽手势。
- 不做：配置模型、调度器、校验规则变更（`TimeOfDay` / `WindowStart` / `WindowEnd` 仍是 `HH:mm` 字符串）。
- 不做：Toast、列表胶囊等只读时间展示位置改动。

### Deferred to Follow-Up Work

- 滚轮时间选择器的键盘导航与无障碍支持：后续迭代。
- 若未来新增更多时间输入点（如一次性日期时间），复用同一控件扩展日期列：后续按需。

---

## Context & Research

### Relevant Code and Patterns

- `src/SaveLife/UI/Controls/IntervalBox.cs`：现有滚轮交互先例（`PreviewMouseWheel`、累积阈值、`CompositionTarget.Rendering` 逐帧跟随、`SnapTo`）。
- `src/SaveLife/UI/Controls/ToggleSwitch.cs` / `IconView.cs` / `SquircleBorder.cs`：自定义控件 + `Themes/Controls.xaml` 模板样式的组织方式。
- `src/SaveLife/Themes/Tokens.xaml` / `Controls.xaml`：Sage token（`AccentSoft`、`Accent`、`Text`、`Muted`、`Border`、`BorderHover`、`CardBack`、`HoverBack`）、`InputBox` / `TimePillBox` 样式、`InputBox` 焦点外环。
- `src/SaveLife/UI/SettingsWindow.xaml` / `.xaml.cs`：`WindowStartBox` / `WindowEndBox`（`TimePillBox`）与 `TimeInputBox` 的现状；`OnSaveClick` 校验与保存；`OnWindowKeyDown` 的 Esc 顺序；`Scrim` / `ModalCard` / `DialogScrim` / `DialogCard` 的窗口内浮层叠加模式；`OpenModal` / `CloseModal` / `OnModalSaveClick` / `SetScheduleKind`。
- `src/SaveLife/Models/AppConfig.cs`：`TryParseTime` / `TryParseWindow` / `TryValidate`（解析校验保留）。
- `src/SaveLife/UI/ReminderRowVm.cs`：定点展示 `每天 HH:mm`（不变）。
- `DESIGN_TOKENS.md`：本次新增组件需同步 §1.2 派生透明度、§3.3 尺寸、§6 组件配方、§7 动效、§9 JSON。
- `design/settings.html`、`design/settings-edit.html`：样式稿里的时间胶囊外观（64×34，圆角 10，`HoverBack` 背景，1px `Border`，13pt 居中）。

### Institutional Learnings

- 无 `.ai-wiki/` 知识库内容。

### External References

- 无需外部资料：仓库内已有强本地模式（自定义控件、滚轮输入先例、窗口内浮层弹框模式、设计 token），跳过外部检索。

---

## Key Technical Decisions

- **控件拆分：`WheelColumn`（通用竖列）+ `TimePicker`（组合小时/分钟两列）**：`WheelColumn` 支持任意整数区间（`Minimum`/`Maximum`/`SelectedValue`）、循环步进、滚轮与点击行选择；`TimePicker` 负责两列 + 「:」分隔 + 卡片外框 + 对外时间读写与变化事件。放在 `src/SaveLife/UI/Controls/`，与现有控件同构。
- **固定居中选中框 + 平移列表条带**：选中框是控件内固定在中心的 `SquircleBorder`，列表条带（各值 TextBlock 竖排）以 `TranslateTransform.Y` 动画穿过选中框；视口 5 行（当前行 ±2 行上下文），非选中行按距离衰减不透明度。这样「选中框」天然表达选择窗口，滚动时视觉连续。
- **循环步进纯函数化**：把「值 ± 步长在区间内循环」抽成无 UI 依赖的纯静态方法（`WheelMath.Step(value, min, max, delta)`），供 `WheelColumn` 调用并由单测覆盖；动画与事件留在控件内。
- **滚轮累积按 120 单位一步**：与 `IntervalBox`（阈值 40 + 停顿重置）不同，选择器列以 120 为一步（一个物理刻度 = 一步；快滚可多步并保留余量），避免选择器过快跳变；方向沿用「上滚 +1」，与 `IntervalBox` 一致。
- **选择器以窗口内 overlay 呈现**：在 `SettingsWindow` 根 Grid 增加 `PickerLayer`（位于 `ModalCard` 之上、`DialogScrim` 之下），全窗透明点击捕获层用于「点击外部关闭」；卡片按触发控件的窗口坐标定位（水平对齐触发控件并钳制在窗口内，下方空间不足时翻到上方）。沿用现有窗口内浮层模式，不引入 WPF `Popup` / 独立窗口（避免分层窗口与焦点问题）。
- **触发胶囊沿用时间胶囊外观**：新增按钮样式 `TimePillButton`（圆角 10、`HoverBack` 底、1px `Border`、13pt 居中、hover 边框 `BorderHover`、打开态边框 `Accent`、`Cursor=Hand`、`Focusable=False`），替换 `TimePillBox` 文本输入；`TimePillBox` 在确认无其它引用后移除并同步文档。
- **实时生效 + 外部点击/Esc 关闭**：滚轮变动即写回目标触发胶囊文本；弹框保存仍由既有文本解析生成 `TimeOfDay` 的 `HH:mm`，数据真实来源不变。
- **弹框内目标生命周期**：`OpenModal` 时按条目 `TimeOfDay`（解析失败回退 `08:30`）初始化定点胶囊并关闭任何已知选择器；`CloseModal`、`SetScheduleKind(false)`（切回「间隔」）、打开确认/提示弹框前、关闭窗口时强制关闭选择器，避免浮层残留或写入已关闭弹框。
- **保存路径不变**：`OnSaveClick` 继续用 `AppConfig.TryParseWindow` 解析两个触发胶囊文本并校验；弹框保存继续把选择器结果格式化为 `HH:mm` 写入 `TimeOfDay`。

### High-Level Technical Design（方向性指引，非实现规范）

```
SettingsWindow 根 Grid（自下而上）:
  ContentRoot
  ├─ 基础设置 · 工作时段: [TimePillButton 开始] 至 [TimePillButton 结束]
  ├─ 编辑弹框 FixedField: 每天 [TimePillButton 定点时刻]
  Scrim
  ModalCard
  ───────────────────────────────
  PickerLayer（透明点击捕获层；点击外部 = 关闭）
    └─ TimePicker（CardBack 卡片 + 圆角 16 + 1px Border）
         ┌ 小时列 ┐   :   ┌ 分钟列 ┐
         │  21   │       │  28   │   ← 视口 5 行
         │  22   │       │  29   │
         ╞══23═══╡       ╞══30═══╡   ← 居中选中框（AccentSoft 底 + Accent 边框）
         │  00   │       │  31   │
         │  01   │       │  32   │
         └────────┘       └────────┘
  DialogScrim
  DialogCard
```

交互状态机（简化）：
```
关闭 ──点击触发胶囊──► 打开（目标=开始/结束/定点；时间=胶囊当前文本，定点非法时回退 08:30）
打开 ──滚轮 / 点击行──► 更新该列值 → 写回触发胶囊文本(HH:mm) → 列表平移动画
打开 ──点击外部（含其它控件）/ Esc──► 关闭，恢复触发胶囊样式
打开 ──弹框关闭 / 切到间隔 / 弹出提示框──► 关闭
```

---

## Implementation Units

### U1. 滚轮时间选择器控件（WheelColumn + TimePicker）与设计文档同步

**Goal:** 产出可复用的「小时：分钟」滚轮时间选择器控件及其纯逻辑单测、样式与设计文档条目。

**Requirements:** R1, R2, R3, R4

**Dependencies:** 无

**Files:**
- Create: `src/SaveLife/UI/Controls/WheelMath.cs`
- Create: `src/SaveLife/UI/Controls/WheelColumn.cs`
- Create: `src/SaveLife/UI/Controls/TimePicker.cs`
- Modify: `src/SaveLife/Themes/Controls.xaml`
- Modify: `DESIGN_TOKENS.md`
- Test: `tests/SaveLife.Tests/WheelMathTests.cs`

**Approach:**
- `WheelMath`（internal static）：`Step(int value, int min, int max, int delta)` 在 `[min, max]` 内循环步进（含跨多步取模）；无 UI 依赖。
- `WheelColumn`（自定义控件）：`Minimum`、`Maximum`、`SelectedValue`（int DP，双向）、`RowHeight`、`VisibleRows`（默认 5）；可视树 = 固定视口（`ClipToBounds`）+ 列表条带（各值 TextBlock 竖排）+ 居中选中框（`SquircleBorder`）分层；选中值变化时用 `TranslateTransform.Y` 动画把目标行移到选中框（约 0.18s ease-out；快速连续滚动从当前视觉位置续接，不跳变）；`PreviewMouseWheel` 按 120 单位累积步进（正 = +1）；点击可见行跳到该行；非选中行 `Opacity` 按距离衰减（±1 = 0.55、±2 = 0.28）；值变化时同步更新行透明度与 `SelectedValue` DP。
- `TimePicker`（自定义控件）：布局 = 小时列（00–23）+ 「:」分隔 + 分钟列（00–59），外层 `SquircleBorder` 卡片（`CardBack`、1px `Border`、圆角 16、固定尺寸）；对外暴露时间读写属性与 `TimeChanged` 事件；内部同步两列与该属性。
- `Themes/Controls.xaml`：新增 `WheelColumn` / `TimePicker` 样式（若采用模板方式）与 `TimePillButton` 触发胶囊样式（基准 64×34；圆角 10；`HoverBack` 底；1px `Border`；13pt 居中；hover 边框 `BorderHover`；打开态边框 `Accent`；`Cursor=Hand`、`Focusable=False`）。颜色/圆角引用现有 token，不新增颜色 token。
- `DESIGN_TOKENS.md`：§1.2 记录派生透明度（±1 0.55 / ±2 0.28）来源；§2/§3.3 增补时间选择器尺寸（列宽、行高、视口 5 行、选中框）；§6 新增「时间选择器（TimePicker）」组件配方与触发胶囊；§7 增补滚轮动效参数与 120 阈值；§9 JSON 同步。

**Patterns to follow:**
- `IntervalBox` 的滚轮处理思路（但本控件采用 120 单位步进与 `TranslateTransform.Y` 动画平移）。
- `ToggleSwitch` / `SquircleBorder` 的自定义控件 + `Themes/Controls.xaml` 样式组织方式。
- `DESIGN_TOKENS.md` 规则 8（新增 token/组件须同步文档与机器可读 JSON）。

**Test scenarios:**
- Happy path：`WheelMath.Step(15, 0, 23, +1) = 16`；`Step(15, 0, 23, -1) = 14`。
- Edge case（小时循环）：`Step(23, 0, 23, +1) = 0`；`Step(0, 0, 23, -1) = 23`。
- Edge case（分钟循环）：`Step(59, 0, 59, +1) = 0`；`Step(0, 0, 59, -1) = 59`。
- Edge case（步长 0 与大增量）：`Step(10, 0, 23, 0) = 10`；`Step(0, 0, 23, +25) = 1`；`Step(0, 0, 59, -60) = 0`。
- `WheelColumn` / `TimePicker` 的视觉与滚轮交互不在单测覆盖（无 WPF UI 测试设施），由 U4 冒烟核对。

**Verification:**
- `dotnet build` 通过、`WheelMathTests` 通过；选择器可弹出，小时/分钟两列可滚轮循环选择，选中框居中高亮、非选中行弱化；尺寸/状态/动效与 `DESIGN_TOKENS.md` 一致。

**Execution note:** `WheelMath` 采用测试先行（先写 `WheelMathTests` 再实现纯函数）。

---

### U2. 设置页工作时段接入时间选择器

**Goal:** 把「基础设置 · 工作时段」的开始/结束时间从文本输入换为点击胶囊打开的时间选择器，并保持保存与校验语义。

**Requirements:** R5, R8

**Dependencies:** U1

**Files:**
- Modify: `src/SaveLife/UI/SettingsWindow.xaml`
- Modify: `src/SaveLife/UI/SettingsWindow.xaml.cs`
- Modify: `src/SaveLife/Themes/Controls.xaml`（确认无引用后移除 `TimePillBox` 样式）
- Modify: `DESIGN_TOKENS.md`（`TimePillBox` 相关描述改为 `TimePillButton` / 时间选择器）

**Approach:**
- XAML：`WindowStartBox` / `WindowEndBox`（`TimePillBox` TextBox）改为两个 `TimePillButton`（保留同样的 64×34 胶囊外观，显示 `HH:mm`）；根 Grid 在 `ModalCard` 之后、`DialogScrim` 之前新增 `PickerLayer`（透明全窗点击捕获层 + `TimePicker` 实例，默认 `Collapsed`）。
- 代码：
  - 打开：点击开始/结束胶囊 → 记录目标（枚举：无/开始/结束/定点），按胶囊文本设置 `TimePicker` 时间（解析失败回退既有默认 09:00 / 18:00），按触发胶囊窗口坐标定位浮层（水平对齐并钳制在窗口内；下方放不下自动上翻），显示 `PickerLayer` 并让触发胶囊进入打开态（边框 `Accent`）。
  - 实时生效：`TimePicker.TimeChanged` → 将 `HH:mm` 写回当前目标胶囊文本。
  - 关闭：点击 `PickerLayer` 空白（不含选择器卡片内部）或 Esc（`OnWindowKeyDown` 中优先级最高：选择器 > 确认弹框 > 编辑弹框 > 窗口）→ 隐藏浮层、恢复触发胶囊样式。
  - `OnSaveClick`：从两个触发胶囊文本读取开始/结束，沿用 `AppConfig.TryParseWindow` 解析与「结束必须晚于开始」校验；保存与持久化逻辑不变。
- 移除 `TimePillBox` 样式（全局搜索确认仅这两处使用），同步文档。

**Patterns to follow:** 现有 `Scrim` / `ModalCard` 的显隐切换、`SetUrlFieldVisible` / `SetScheduleKind` 的静态显隐控制、`OnWindowKeyDown` 的 Esc 分层顺序、`OnSaveClick` 的校验与保存结构。

**Test scenarios:** `Test expectation: none -- 纯 UI 布局与交互接线；循环步进逻辑由 U1 单测覆盖，界面在 U4 冒烟核对`。

**Verification:**
- 点击开始/结束胶囊弹出选择器并锚定在胶囊附近；滚轮改变小时/分钟即时更新胶囊文本；点击外部/Esc 关闭；保存后配置文件 `WindowStart` / `WindowEnd` 为所选 `HH:mm`；开始≥结束时仍提示「工作时段结束必须晚于开始。」。

---

### U3. 编辑弹框定点时刻接入时间选择器

**Goal:** 把编辑提醒弹框「触发方式 = 定点」的每日时刻输入换为时间选择器，并正确处理弹框 / 触发方式 / 选择器之间的生命周期与层级。

**Requirements:** R6, R8

**Dependencies:** U1, U2

**Files:**
- Modify: `src/SaveLife/UI/SettingsWindow.xaml`
- Modify: `src/SaveLife/UI/SettingsWindow.xaml.cs`

**Approach:**
- XAML：`FixedField` 内的 `TimeInputBox`（`InputBox` TextBox）替换为 `TimePillButton` 胶囊（保留「每天」标签，胶囊显示 `HH:mm`，宽 72 沿用原输入框宽度）；选择器浮层与 U2 共用同一 `PickerLayer` / `TimePicker`（在 `ModalCard` 之上，弹框内可覆盖显示）。
- 代码：
  - `OpenModal`：先关闭任何已打开的选择器；定点胶囊文本取 `item.TimeOfDay`，解析失败或为空回退 `08:30`（沿用既有默认）。
  - 点击定点胶囊 → 打开选择器（目标 = 定点），时间取胶囊当前文本；定位可相对窗口（弹框坐标）计算并钳制，空间不足上翻；滚轮变化实时写回定点胶囊文本。
  - `OnModalSaveClick`：从定点胶囊文本得到 `HH:mm`（保留 `AppConfig.TryParseTime` 防御性解析）写入 `TimeOfDay`；其余校验与保存不变。
  - `CloseModal`、`SetScheduleKind(false)`（切回「间隔」）、打开确认/提示弹框前（`ShowDialogAsync`）、关闭窗口时强制关闭选择器，避免浮层残留；Esc 顺序沿用 U2 扩展结果。
- 复用 U2 的 `PickerLayer` / 目标管理，不重复造浮层。

**Patterns to follow:** U2 的浮层与目标管理实现；既有 `OpenModal` / `CloseModal` / `OnModalSaveClick` / `SetScheduleKind` / `ShowDialogAsync` 结构。

**Test scenarios:** `Test expectation: none -- 纯 UI 接线；循环步进由 U1 单测覆盖，弹框/选择器交互在 U4 冒烟核对`。

**Verification:**
- 新建/编辑定点提醒时胶囊默认显示 `08:30`（或已存时刻）；点击弹出选择器并实时更新；保存后该条 `TimeOfDay` 为所选 `HH:mm`，列表行显示 `每天 HH:mm`；切回「间隔」、关闭弹框、弹提示框时选择器不残留；「打开网页 + 二次确认」最坏高度组合下弹框仍不超出 520×600 窗口。

---

### U4. 构建、测试与冒烟验证

**Goal:** 确认整体可编译、测试全绿、两处时间选择器行为正确且既有功能无回归。

**Requirements:** R7, R9

**Dependencies:** U1, U2, U3

**Files:** 无源码改动（仅验证）

**Approach:**
- `dotnet build`（Debug/Release）0 警告 0 错误；`dotnet test` 全绿（含新增 `WheelMathTests`）。
- 启动 `SaveLife.exe` 冒烟：设置页改工作时段（含边界 00:00 / 23:59 与开始≥结束校验提示）→ 保存并核对 config.json；添加/编辑定点提醒（默认 08:30、滚轮改到任意时刻）→ 保存并核对列表与 config.json；核对弹框最坏高度；核对 Esc 分层关闭与外部点击关闭；确认间隔提醒与调度未受影响；退出并清理进程。

**Test expectation:** `Test expectation: none -- 验证性单元，产出为命令结果与人工冒烟结论`。

**Verification:** 构建 0/0、测试全绿、冒烟通过。

---

## System-Wide Impact

- **Interaction graph:** 仅 `SettingsWindow` 交互层变化；`WheelMath` / `WheelColumn` / `TimePicker` 为新控件；不触及 `ReminderScheduler`、`ConfigStore`、`TrayController`、`ActionDispatcher`、`ReminderRowVm`。
- **Error propagation:** 选择器只产出合法 `HH:mm`；既有解析/校验错误路径保留（`AppConfig.TryValidate`、`OnSaveClick` 时段先后校验）；弹框中原「定点提醒的时刻格式必须为 HH:mm。」提示在 UI 路径不再触发，但模型层校验保留。
- **State lifecycle risks:** 选择器浮层状态（目标、打开态）仅在 UI 线程；`OpenModal` / `CloseModal` / `SetScheduleKind` / `ShowDialogAsync` / 关窗时须清理，避免浮层残留或写入已关闭弹框。
- **API surface parity:** 配置模型与持久化格式（`WindowStart` / `WindowEnd` / `TimeOfDay` 为 `HH:mm` 字符串）完全不变。
- **Unchanged invariants:** 间隔提醒网格、定点每日触发、全局暂停、不补发、配置原子写与旧配置迁移、设置窗口 520×600 与分层窗口无投影策略均不变。

---

## Risks & Dependencies

| Risk | Mitigation |
|------|------------|
| 选择器浮层在分层窗口（软件渲染）中动画卡顿 | 浮层无投影（沿用现有弹框做法）；仅对列表条带 `TranslateTransform.Y` 做小幅平移动画，不整窗重绘。 |
| 浮层在设置区/弹框/窗口边缘溢出 | 按触发控件窗口坐标定位并钳制在窗口边界内，下方空间不足自动上翻；U4 在 520×600 下逐处核对。 |
| 编辑弹框最坏高度组合（打开网页 + 确认行 + 定点胶囊）溢出 | 胶囊沿用 34 高（原 `InputBox` 为 40 高），不增加弹框高度；U4 目视核对。 |
| 滚轮过灵敏/触摸板误触导致值跳变 | 120 单位一步 + 余量保留；U4 冒烟调节手感，必要时仅调整阈值常量。 |
| 移除 `TimePillBox` 样式造成遗漏引用 | 全局搜索确认仅这两处使用；样式移除与文档同步在同一单元完成。 |
| 选择器与既有遮罩/弹框层级或 Esc 交互冲突 | 明确层级顺序（`PickerLayer` 在 `ModalCard` 之上、`DialogScrim` 之下）与 Esc 优先级（选择器最先）；U3 处理弹框/切换时的强制关闭。 |

---

## Open Questions

### Resolved During Planning

- 内联展开还是浮层呈现？→ 浮层（A1，受 520×600 固定窗口与弹框高度限制）。
- 滚轮到边界是否循环？→ 循环（A3）。
- 是否保留手输时间？→ 不保留（A5/A6）。
- 是否新增颜色 token？→ 不需要，复用 `AccentSoft` / `Accent` / `Border` / `BorderHover` / `CardBack` / `HoverBack` / `Text` / `Muted`；新增尺寸/动效/派生透明度写入 `DESIGN_TOKENS.md`。

### Deferred to Implementation

- `TimePicker` 对外时间属性用 `TimeOnly` 还是 `string`（`HH:mm`）：实现期按接线最简决定（对外行为一致：合法 `HH:mm`）。
- 选择器卡片与列宽/行高的精确像素值：按文档尺寸意图实现，并在 520×600 下微调至视觉协调。
- 控件采用 XAML 模板（`DefaultStyleKey`）还是代码构造可视树：实现期按仓库现有自定义控件风格最简选择。

---

## Documentation / Operational Notes

- `DESIGN_TOKENS.md` 随 U1/U2 更新：新增时间选择器组件配方（含选中框状态与非选中透明度）、触发胶囊样式、滚轮动效与阈值，以及 §9 机器可读 JSON；移除 `TimePillBox` 相关描述（若样式被移除）。
- 无配置迁移、无发布流程变化。

---

## Sources & References

- 相关代码：`src/SaveLife/UI/SettingsWindow.xaml(.cs)`、`src/SaveLife/UI/Controls/IntervalBox.cs`、`src/SaveLife/Themes/Tokens.xaml`、`src/SaveLife/Themes/Controls.xaml`、`src/SaveLife/Models/AppConfig.cs`
- 设计文档：`DESIGN_TOKENS.md`；样式稿 `design/settings.html`、`design/settings-edit.html`
- 既有计划：`.ai-raw/plans/2026-12-28-001-feat-fixed-time-reminders-plan.md`
