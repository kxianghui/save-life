---
title: feat: 弹框堆叠修复、设置页布局与提醒选项优化
type: feat
status: completed
date: 2026-12-30
---

# feat: 弹框堆叠修复、设置页布局与提醒选项优化

## Summary

本计划一次处理 1 个缺陷与 4 项优化：修复不同形态提醒弹框混排时的遮挡问题（按实际卡片高度从下往上重排堆叠）；把设置页默认高度调整为完整显示全部基础设置与 4 行提醒列表的最大高度（超过 4 行才出现滚动条）；反转滚轮时间选择器的滚动数字方向；在添加/编辑提醒弹框中新增「弹框自动关闭」覆盖项（有效值 `-1–60`，`-1` 表示不自行设置、沿用基础设置）；在「关于」弹框中把开发者 `xianghui` 变为可点击跳转到 GitHub 仓库的超链接。

---

## Assumptions

*本计划在 LFG pipeline 模式下直接生成（无上游 brainstorm，无同步交互确认）。以下为计划期推断取舍，未获用户逐项确认，实现与验收以这些为准：*

- **A1 · 每条提醒自动关闭的 `-1` 语义为「沿用基础设置」**：用户原话「区别于基础设置有效值（-1~60）可以设置为 -1，-1 表示为不自行设置关闭时间」按“本条不单独设置关闭秒数，回退到基础设置”理解。因此每条提醒的范围为 `-1–60`：`-1` = 沿用基础设置，`0` = 不自动关闭（手动点 ×），`1–60` = 该条弹框的自动关闭秒数；基础设置范围保持 `0–60` 不变。当条目值 `>= 0` 时优先级高于基础设置。
- **A2 · 时间选择器滚轮方向反转为「下滚数值增大、上滚数值减小」**：Windows 滚轮向下（`Delta < 0`）走下一行、数值 +1；向上（`Delta > 0`）走上一行、数值 -1。两列循环、点击可见行跳转、120 单位一步与余量保留规则不变；`IntervalBox`（间隔/自动关闭输入框）的滚轮方向不做改动。
- **A3 · 设置页默认高度按「全部基础设置（含展开区）+ 列表 4 行最大高度」的完整场景设定，且基础设置展开区默认展开**：为保证「完整显示全部基础设置」，`AdvancedSection` 改为默认可见（折叠按钮仍可收起），窗口改为固定高度（按实际布局测量确定，目标约 660 DIP，须在实现期以保证 footer 与弹框不裁切为准微调）。提醒列表区 `MaxHeight` 改为 4 行高度（每行 `MinHeight 46` + 行下距 `2` = `48`，共 `192`），第 5 条起出现滚动条。
- **A4 · 每条提醒的自动关闭选项对所有弹框形态生效**：弹窗提醒、网页提醒·需点击确认、网页提醒·自动打开共用 `ToastWindow`，都按“条目覆盖优先、基础设置兜底”解析后的秒数生效。
- **A5 · 开发者链接地址取当前仓库 origin**：`https://github.com/kxianghui/save-life`。

---

## Problem Frame

1. **弹框遮盖**：`ToastWindow` 自行按 `_stackIndex * (自身 cardHeight + StackGap)` 定位，且在 `ActionDispatcher` 中以 `_openToasts.Count` 作为堆叠序号。它假定所有弹框等高且序号不重复，但实际上弹窗卡片（矮）与网页确认卡片（含 URL 行与按钮，更高）高度不同，混排时上方卡片会压住下方卡片；弹框关闭后 `Count` 变小，新弹框会复用已有弹框的序号，直接定位到同一位置造成完全遮盖。另透明投影留白 `28px` 与 `8px` 堆叠间距也无法靠固定索引避免窗口层叠。
2. **设置页高度与列表容量**：上一次提交把窗口改为 `SizeToContent="Height" MaxHeight="600"` 且默认折叠基础设置，列表区 `MaxHeight=152`（约 3 行多）。默认场景下窗口随条目数收缩，且无法完整显示全部基础设置与 4 条提醒。
3. **时间选择器滚轮方向**：`WheelColumn` 沿用「上滚 +1」的 `IntervalBox` 习惯，滚轮向上数值增大；用户期望滚轮向下时向下浏览列表（数值增大）。
4. **自动关闭粒度**：`PopupAutoCloseSeconds` 目前只有全局一个值，无法为某条提醒单独设置（例如某条必须手动确认的网页提醒需要常驻，而其他弹窗 10 秒关闭）。
5. **关于页开发者信息**：`OnAboutClick` 中 `开发者：xianghui` 是纯文本 `Run`，不可点击；仓库里已有 `holiday-cn` 超链接模式可复用。

---

## Requirements

- R1. 任意数量的不同形态提醒弹框同时显示时，按实际卡片高度从屏幕右下角向上依次堆叠，卡片之间保持 `8` 间距且互不遮挡；任一弹框关闭或尺寸变化后其余弹框重新排布不留空位、不重叠。
- R2. 设置页默认高度完整显示全部基础设置（工作时段、弹框自动关闭、节假日判断、弹窗播放提示音）以及提醒列表 4 行高度的卡片，底部 Footer 不被裁切；提醒列表在超过 4 条时才出现滚动条。
- R3. 滚轮时间选择器（工作时段、定点时刻共用）滚轮方向反转：向下滚动数值递增、向上滚动数值递减；首尾循环、点击可见行、步进累积与滑动动效保持正常。
- R4. 添加/修改提醒弹框新增「弹框自动关闭」选项，有效值 `-1–60`：`-1` 表示不自行设置关闭时间（沿用基础设置），`0` 表示不自动关闭，`1–60` 为秒数；旧配置缺省该字段时默认为 `-1`（沿用基础设置）。
- R5. 弹框实际自动关闭秒数按条目覆盖优先级解析：条目值 `>= 0` 使用条目值，`-1` 使用基础设置 `AppConfig.PopupAutoCloseSeconds`；校验拒绝超出 `-1–60` 的条目值。
- R6. 「关于」弹框中开发者 `xianghui` 显示为可点击超链接，点击后用默认浏览器打开 `https://github.com/kxianghui/save-life`。
- R7. 相关文档同步：`DESIGN_TOKENS.md`（窗口尺寸、列表区最大高度、时间选择器滚轮方向、间隔输入框负数支持等）与 `README.md` / `README.en.md`（每条提醒自动关闭选项说明）。
- R8. 构建 0 警告 0 错误，既有与新增单测全绿，程序可运行且冒烟通过。

---

## Scope Boundaries

- 不做：修改 `IntervalBox`（基础设置自动关闭/间隔输入）的滚轮方向（保持上滚 +1）。
- 不做：`-1` 以外的继承/重置复杂规则（例如按动作类型分别默认），只做单值覆盖与回退。
- 不做：提醒列表中额外展示每条自动关闭秒数（仅编辑弹框内配置与生效逻辑）。
- 不做：为 `TimePicker`/`WheelColumn` 增加键盘导航、触摸手势或 UI Automation。
- 不做：改变弹框出现动画、音效逻辑、调度器（`ReminderScheduler`）与配置持久化格式的兼容性（仅新增一个带默认值的字段）。
- 不做：把「关于」页其他文本改为链接（仅开发者名称）。

### Deferred to Follow-Up Work

- 若后续需要为不同弹框形态提供更细粒度的自动关闭规则（如仅网页确认卡片），可在条目字段上扩展枚举：后续迭代。
- 时间选择器滚轮方向若需做成可配置项：后续按需。

---

## Context & Research

### Relevant Code and Patterns

- `src/SaveLife/UI/ToastWindow.xaml.cs`：`PositionBottomRight` 使用 `_stackIndex` 与自身 `cardHeight` 计算 `Top`；`ShadowMargin = 28`、`ScreenMargin = 16`、`StackGap = 8`；`_autoCloseSeconds` 直接取自 `config.PopupAutoCloseSeconds`；`OnContentRendered` 启自动关闭 `DispatcherTimer`。
- `src/SaveLife/UI/ToastWindow.xaml`：固定宽度 `400`，`SizeToContent="WidthAndHeight"`，卡片外层 `Grid Margin="28"`（投影留白）。
- `src/SaveLife/Services/ActionDispatcher.cs`：`_openToasts` 维护当前弹框列表，`ShowToast` 以 `_openToasts.Count` 作为 `stackIndex`；三类工厂 `CreatePopup` / `CreateWebConfirm` / `CreateWebAuto`。
- `src/SaveLife/UI/SettingsWindow.xaml`：`Width=520`、`SizeToContent="Height"`、`MaxHeight="600"`；`AdvancedSection` 默认 `Collapsed`；提醒列表 `ScrollViewer MaxHeight="152"`；编辑弹框字段使用 `IntervalBox` 的样式与 `InfoTip` 提示。
- `src/SaveLife/UI/SettingsWindow.xaml.cs`：`CloneItem` 逐字段复制 `ReminderItem`；`OpenModal` / `OnModalSaveClick` 维护条目字段；`OnAboutClick` 已用 `Hyperlink` + `RequestNavigate` 打开 `holiday-cn`。
- `src/SaveLife/Models/ReminderItem.cs`：新增字段需考虑旧配置缺省值（属性初始化器）。
- `src/SaveLife/Models/AppConfig.cs`：`TryValidate` 逐条校验文案、间隔、定点时刻、地址；`PopupAutoCloseSeconds` 全局字段当前默认 `0`。
- `src/SaveLife/Services/ConfigStore.cs`：`LoadConfig` 使用 `System.Text.Json` 反序列化并做旧配置迁移；缺失字段保留属性初始值。
- `src/SaveLife/UI/Controls/WheelColumn.cs`：`OnPreviewMouseWheel` 累积 `e.Delta`，`steps = (int)(_wheelAcc / WheelStepDelta)` 后 `Advance(steps)`；点击行已在 `OnMouseLeftButtonDown` 中按位置 `Advance(deltaRows)`（保持）。
- `src/SaveLife/UI/Controls/IntervalBox.cs`：`OnPreviewTextInput` 只允许 ASCII 数字、`OnPasting` 与 `OnTextChanged`/`Commit` 使用 `NumberStyles.None`，不支持输入负数（需要为 `-1` 放开前导负号）。
- `tests/SaveLife.Tests/ConfigStoreTests.cs`、`tests/SaveLife.Tests/ReminderSchedulerTests.cs`、`tests/SaveLife.Tests/WheelMathTests.cs`：测试风格与旧配置 JSON 测试写法。
- `DESIGN_TOKENS.md`：§3.2/§3.3 设置窗口骨架与尺寸、§6.8 间隔输入框、§6.9 Toast、§6.13 滚轮时间选择器、§9 机器可读 JSON。

### Institutional Learnings

- 无 `.ai-wiki/` 知识库内容（同此前计划）。

### External References

- 无需外部资料：问题均在本地代码内，仓库已有强本地模式（`Hyperlink` 链接、`IntervalBox`、`SquircleBorder`、`ToastWindow` 分层窗口模式、xUnit 测试）。

---

## Key Technical Decisions

- **弹框堆叠改为由 `ActionDispatcher` 按实际高度统一排版**：不再把 `stackIndex` 传给 `ToastWindow`。`ActionDispatcher` 在新增、关闭、`SizeChanged` 时调用 `LayoutToasts()`；顺序沿用现有列表（旧 → 新，自下而上）。纯计算抽成 `ToastStackLayout.ComputeCardTops(cardHeights, workAreaBottom, screenMargin, gap, minTop)`，返回每个卡片左上角 `Y`（卡片坐标，不含投影留白），`ToastWindow` 只负责根据卡片 `Left/Top` 换算窗口坐标（减去 `ShadowMargin`）。这样混排高度、序号复用、关闭后留空都能自然修复，且纯函数可单测。
- **`ToastWindow` 暴露 `CardHeight`/`CardWidth` 与 `PlaceCardAt(cardLeft, cardTop)`**：尺寸来源为 `ActualHeight - ShadowMargin*2`、`ActualWidth - ShadowMargin*2`；`Validate`（`Loaded`/`SizeChanged`）时由 `ActionDispatcher` 重新排版，避免首次布局完成后高度仍为 0 的竞态。`Top` 仍按工作区顶部钳制，防止超出屏幕。
- **设置页改为固定高度并默认展开基础设置折叠区**：移除 `SizeToContent="Height"` 与 `MaxHeight="600"`，设定计算后的固定 `Height`（目标约 660 DIP，实现期实测微调）；`AdvancedSection` 默认 `Visible` 且箭头初始向下/向上状态与提示文案一致（默认展开时显示向上箭头、`ToolTip="收起"`，点击可折叠）。列表 `ScrollViewer.MaxHeight` 从 `152` 改为 `192`（4 × `(46 + 2)`）。窗口仍保持 `Width=520`。
- **每条提醒自动关闭的数据模型**：在 `ReminderItem` 增加 `PopupAutoCloseSeconds`，属性初始值 `-1`（兼容旧配置缺省）；新增常量 `AutoCloseMin = -1`、`AutoCloseMax = 60` 与解析方法 `ResolveAutoCloseSeconds(int globalSeconds)`（`>= 0` 返回自身，否则返回全局值）。`AppConfig.TryValidate` 增加条目范围校验；`ConfigStore` 无需特殊迁移即可得到 `-1` 默认值（补充测试锁定）。
- **`IntervalBox` 支持负数最小值**：当 `Minimum < 0` 时允许输入/粘贴/解析前导 `-`（仅首位、仅一个负号），`Minimum >= 0` 时保持原有“仅数字”行为；失焦/保存校验越界仍回退到 `Minimum`（对每条提醒即合法最小值 `-1`）。
- **编辑弹框字段摆放**：在「触发方式」字段之后、「取消/保存」按钮之前新增「弹框自动关闭」字段行（`IntervalBox` `Width=56 Height=34`、单位「秒」），`InfoTip` 说明 `-1–60` 语义；`CloneItem` 与 `OpenModal`/`OnModalSaveClick` 同步该字段，新建提醒默认 `-1`。
- **关于页链接复用现有 `Hyperlink` 模式**：抽出一个小的私有辅助方法创建带 `NavigateUri`、`Accent` 前景、下划线、手型光标的 `Hyperlink`（供开发者与 `holiday-cn` 复用，避免重复事件订阅代码），开发者链接地址 `https://github.com/kxianghui/save-life`。

### High-Level Technical Design

> *This illustrates the intended approach and is directional guidance for review, not implementation specification.*

```
Toast 堆叠排版（ActionDispatcher 持有 _openToasts，旧→新）:
   workArea.Bottom - 16
        │
   ┌────▼────────────┐  ← 新弹框（高，网页确认）
   │   card (h2)     │
   └─────────────────┘
        gap 8
   ┌─────────────────┐  ← 旧弹框（矮，普通弹窗）
   │   card (h1)     │
   └─────────────────┘
   cardTop[i] = (i == 0 ? workArea.Bottom - margin - h[i]
                        : tops[i-1] - gap - h[i])

自动关闭解析（条目 → 基础设置兜底）:
   item.PopupAutoCloseSeconds == -1 → config.PopupAutoCloseSeconds
   item.PopupAutoCloseSeconds >= 0  → item.PopupAutoCloseSeconds   (0 = 手动关闭)
```

---

## Implementation Units

### U1. 弹框堆叠布局修复

**Goal:** 修复不同形态弹框混排及关闭后新弹框复用槽位导致的遮盖，保证多条提醒卡片按实际高度从右下往上正确堆叠并随尺寸/关闭动态重排。

**Requirements:** R1

**Dependencies:** 无

**Files:**
- Create: `src/SaveLife/UI/ToastStackLayout.cs`
- Modify: `src/SaveLife/UI/ToastWindow.xaml.cs`
- Modify: `src/SaveLife/Services/ActionDispatcher.cs`
- Test: `tests/SaveLife.Tests/ToastStackLayoutTests.cs`

**Approach:**
- `ToastStackLayout`（internal static）提供 `ComputeCardTops(IReadOnlyList<double> cardHeights, double workAreaBottom, double screenMargin, double gap, double minTop)`：从底部 `workAreaBottom - screenMargin` 开始，按顺序（旧→新）逐张向上排列，返回每张卡片左上角 `Y`；若计算出的 `top < minTop` 则钳制到 `minTop`（保持既有“不超出屏幕顶”的语义），不抛异常，空列表返回空数组。
- `ToastWindow`：构造函数移除 `stackIndex` 参数；移除 `PositionBottomRight` 与 `Loaded`/`SizeChanged` 自定位逻辑；新增 `CardHeight`/`CardWidth` 只读属性与 `PlaceCardAt(double cardLeft, double cardTop)`（内部换算 `Left = cardLeft - ShadowMargin`、`Top = cardTop - ShadowMargin`）；保留 `ShadowMargin=28`、`ScreenMargin=16`、`StackGap=8` 常量（可移到共享位置或由 `ActionDispatcher` 使用）。
- `ActionDispatcher`：`ShowToast` 将弹框加入 `_openToasts` 后订阅其 `SizeChanged` 与 `Closed`；`SizeChanged` 触发 `LayoutToasts()`；`Closed` 时移除并重新 `LayoutToasts()`；`Show()` 后主动调用一次排版（结合后续 `SizeChanged`）。`LayoutToasts()` 从 `SystemParameters.WorkArea` 计算水平位置 `area.Right - ScreenMargin - cardWidth`，用 `ToastStackLayout.ComputeCardTops` 计算每张卡片 `Y` 后调用 `PlaceCardAt`。`Dispatch` 创建弹框时不再传 `_openToasts.Count` 作为索引。
- 不改变弹框出现时机、自动关闭计时器、音效、`Topmost`/不抢焦点窗口样式与 URL 打开行为。

**Patterns to follow:** `ActionDispatcher._openToasts` 生命周期管理；`ToastWindow` 现有分层窗口与 `ShadowMargin` 常量。

**Test scenarios:**
- Happy path（双弹框混排）：`cardHeights = [114, 184]`、`workAreaBottom = 1080`、`screenMargin = 16`、`gap = 8` → 第一张 `top = 1080 - 16 - 114 = 950`；第二张 `top = 950 - 8 - 184 = 758`；验证第二张卡片底边 `758 + 184 = 942` 与第一张顶边 `950` 间距恰为 `8`（不重叠）。
- Happy path（三张普通弹框）：`cardHeights = [114, 114, 114]` 结果依次递减且相邻卡片间距均为 `8`。
- Edge case（关闭中间弹框后新增弹框）：传入剩余实际高度序列重新计算，验证新弹框位置不再与既有弹框同坐标（`_openToasts` 顺序变化不产生重复 `top`）。
- Edge case（超高/小屏溢出）：总堆叠高度超过工作区高度时，靠上的卡片 `top` 被钳制在 `minTop`，结果数量与输入一致且不抛异常。
- Edge case（空列表/零高度）：空列表返回空数组；高度为 `0` 不影响其它卡片间距计算。
- Integration（窗口尺寸变化）：`ToastWindow` 内容高度变化触发 `SizeChanged` 后，`ActionDispatcher` 重新排版（由冒烟核对；无 WPF UI 测试设施）。

**Verification:**
- 同时触发普通弹窗与「打开前需点击确认」网页提醒（以及自动打开网页提醒），弹框从右下角向上堆叠、互不遮挡；关闭其中任意一条后剩余弹框重新贴合且不重叠；`dotnet test` 中 `ToastStackLayoutTests` 全绿。

---

### U2. 设置页默认高度与提醒列表 4 行容量

**Goal:** 让设置页默认完整显示全部基础设置，并把提醒列表最大高度设为显示 4 条后出现滚动条。

**Requirements:** R2

**Dependencies:** 无（建议先于 U4 落地，避免与 U4 同文件冲突）

**Files:**
- Modify: `src/SaveLife/UI/SettingsWindow.xaml`
- Modify: `src/SaveLife/UI/SettingsWindow.xaml.cs`（若需初始化折叠区箭头/Tooltip）
- Modify: `DESIGN_TOKENS.md`

**Approach:**
- 窗口：移除 `SizeToContent="Height"` 与 `MaxHeight="600"`，设置固定 `Height`（按“Header + 展开态基础设置卡 + 列表卡（含 4 行最大高度）+ Footer + 内容内边距”的完整场景实测确定，目标约 `660` DIP，须验证 Footer 不被裁切且编辑弹框最坏组合可容纳）。
- 基础设置：`AdvancedSection` 默认改为可见（移除默认 `Visibility="Collapsed"`）；折叠按钮初始箭头角度/`ToolTip` 与“默认展开”一致（初始展开态显示可收起的箭头与 `ToolTip="收起"`），仍可点击折叠；`OnAdvancedToggleClick` 逻辑保持可见性切换与箭头旋转。
- 提醒列表：`ScrollViewer MaxHeight` 由 `152` 调整为 `192`（4 行 × `(MinHeight 46 + 行下距 2)`），保持 `VerticalScrollBarVisibility="Auto"`；超过 4 条出现滚动条。
- 检查编辑弹框在最坏高度组合（打开网页 + 二次确认 + 定点时刻 + U4 新增自动关闭字段）下是否超出窗口；必要时以弹框高度为下界微调窗口 `Height` 或收紧弹框间距（不缩小输入控件尺寸）。
- `DESIGN_TOKENS.md`：更新 §3.2 骨架（窗口高度、基础设置默认展开说明、列表区 `MaxHeight 192`/4 行）、§3.3 尺寸表与 §9 JSON 的 `settingsWindow` / `settingsContent` 等尺寸值。

**Patterns to follow:** 现有 `SquircleBorder` 卡片与 `MinHeight=46` 设置行；`AdvancedToggleButton` 的 `RotateTransform` 控制；`SettingsWindow.xaml` 现有 `Grid.Row` 结构。

**Test scenarios:** `Test expectation: none -- 纯 XAML 布局/显隐与固定高度调整；无 UI 自动化测试设施，由 U6 冒烟进行视觉核对`。

**Verification:**
- 启动后设置页打开即完整显示工作时段、弹框自动关闭、节假日判断、弹窗播放提示音四行；Footer 的「开机自启 + 关于 + 取消/保存」完整可见。
- 提醒列表 1–4 条时全部直接展示无滚动条；添加第 5 条后列表区高度保持 4 行并出现滚动条；折叠基础设置后可正常收起/展开。
- 编辑弹框在打开网页 + 二次确认 + 定点 + 自动关闭字段的最坏组合下按钮不被裁切。

---

### U3. 反转滚轮时间选择器方向

**Goal:** 让时间选择器遵循“向下滚动 = 下一行（数值增大）、向上滚动 = 上一行（数值减小）”。

**Requirements:** R3

**Dependencies:** 无

**Files:**
- Modify: `src/SaveLife/UI/Controls/WheelColumn.cs`
- Modify: `DESIGN_TOKENS.md`

**Approach:**
- 在 `WheelColumn.OnPreviewMouseWheel` 中把滚轮换算出的整步数取负后调用 `Advance`（即 `Advance(-steps)`）；保持 120 单位一步、停顿 220ms 清空累积与余量保留不变。
- 点击可见行 `OnMouseLeftButtonDown` 的 `Advance(deltaRows)` 不变（点击下方行选更大值，与视觉位置一致）。
- 更新类注释与 `DESIGN_TOKENS.md` §6.13 / §7 中「上滚 +1、下滚 -1」的描述为「下滚 +1、上滚 -1」。
- 不改动 `IntervalBox` 的滚轮方向和 `WheelMath.Step` 语义。

**Patterns to follow:** 现有 `WheelColumn` 滚轮累积与 `WheelMath.Step` 的循环步进；`IntervalBox` 不再作为方向参考（保持自身不变）。

**Test scenarios:** `Test expectation: none -- 方向仅在 WPF 控件滚轮事件接线中翻转，无独立新增纯逻辑；现有 WheelMathTests 覆盖循环步进并保持通过，方向由 U6 冒烟验证`。

**Verification:**
- 打开工作时段或定点时刻的时间选择器：鼠标向下滚动数值递增（分钟 `59 → 00` 循环、小时 `23 → 00` 循环），向上滚动递减；触控板细粒度滚动按 120 单位累积并保留余量；点击可见行仍选中该行；基础设置自动关闭/间隔输入框的滚轮方向不变。

---

### U4. 每条提醒的弹框自动关闭覆盖项

**Goal:** 为每条提醒增加独立的「弹框自动关闭」秒数配置，条目值优先于基础设置，`-1` 表示沿用基础设置。

**Requirements:** R4, R5, R7

**Dependencies:** U2（共用 `SettingsWindow.xaml` 布局；建议在其后落地）

**Files:**
- Modify: `src/SaveLife/Models/ReminderItem.cs`
- Modify: `src/SaveLife/Models/AppConfig.cs`
- Modify: `src/SaveLife/UI/Controls/IntervalBox.cs`
- Modify: `src/SaveLife/UI/SettingsWindow.xaml`
- Modify: `src/SaveLife/UI/SettingsWindow.xaml.cs`
- Modify: `src/SaveLife/UI/ToastWindow.xaml.cs`
- Modify: `src/SaveLife/Services/ActionDispatcher.cs`
- Modify: `README.md`
- Modify: `README.en.md`
- Modify: `DESIGN_TOKENS.md`
- Test: `tests/SaveLife.Tests/ConfigStoreTests.cs`
- Test: `tests/SaveLife.Tests/ReminderItemTests.cs`（新建）

**Approach:**
- 模型：`ReminderItem` 新增常量 `AutoCloseMin = -1`、`AutoCloseMax = 60` 与属性 `PopupAutoCloseSeconds`（初始值 `-1`，兼容旧配置文件缺省）；新增 `ResolveAutoCloseSeconds(int globalSeconds)`：条目值 `>= 0` 返回条目值，否则返回 `globalSeconds`。
- 校验：`AppConfig.TryValidate` 对每条提醒校验 `PopupAutoCloseSeconds` 在 `-1–60` 范围内，越界返回明确错误信息。
- 解析：`ActionDispatcher.Dispatch` 用 `item.ResolveAutoCloseSeconds(config.PopupAutoCloseSeconds)` 得到生效秒数，并传给 `ToastWindow.CreatePopup` / `CreateWebConfirm` / `CreateWebAuto`（工厂与构造函数增加 `autoCloseSeconds` 参数）；`ToastWindow` 不再直接读取 `config.PopupAutoCloseSeconds`，`config` 仍用于提示音。
- `IntervalBox` 负数支持：当 `Minimum < 0` 时允许首位输入/粘贴 `-`，文本解析使用允许前导符号的 `NumberStyles`；`Minimum >= 0` 时保持原有行为；`Commit` 仍对空/越界回退 `Minimum`。
- 设置弹框 UI：在「触发方式」字段之后增加「弹框自动关闭」字段行（`IntervalBox x:Name="ModalAutoCloseInput" Minimum="-1" Maximum="60" Value="-1" Width="56" Height="34"` + 单位「秒」+ `InfoTip` 说明 `-1 = 沿用基础设置`、`0 = 不自动关闭`；有效值 `-1–60`，支持滚轮）；`CloneItem` 复制新字段；`OpenModal` 用条目值（钳制 `-1–60`）初始化；`OnModalSaveClick` 先 `Commit()` 再钳制写回条目；新建提醒默认 `-1`；基础设置全局输入保持 `0–60` 与现有提示。
- 文档：`README.md` / `README.en.md` 功能说明补充每条提醒可覆盖自动关闭及 `-1` 语义；`DESIGN_TOKENS.md` §3.3 补充编辑弹框字段、§6.8 补充 `IntervalBox` 负数支持、§9 JSON 如有相关尺寸同步。
- 兼容性：旧 `config.json` 缺少该属性时反序列化为 `-1`（沿用基础设置），不改变既有行为；`ConfigStore` 的旧配置迁移逻辑无需改动。

**Patterns to follow:** `AppConfig.PopupAutoCloseSeconds` 全局字段与 `IntervalBox` 用法；`ReminderItem.RequireConfirm` / `Enabled` 的属性初始值与 `CloneItem` 复制模式；`ConfigStoreTests` 的旧配置 JSON 缺省测试写法；`ToastWindow` 构造工厂参数模式。

**Test scenarios:**
- Happy path（默认值）：新建 `ReminderItem` 的 `PopupAutoCloseSeconds == -1`。
- Happy path（解析优先级）：全局 `10`：条目 `-1` → `10`；条目 `0` → `0`；条目 `30` → `30`；条目 `60` 且全局 `0` → `60`。
- Integration（旧配置兼容）：`config.json` 条目缺少 `PopupAutoCloseSeconds` 字段时 `LoadConfig` 后为 `-1`，且不影响 `Enabled` / `RequireConfirm` 默认值。
- Happy path（持久化往返）：`SaveConfig` 后 `LoadConfig` 保留条目 `-1`、`0`、`30` 三种值。
- Edge case（校验）：`TryValidate` 接受条目 `-1`、`0`、`60`；拒绝 `-2` 与 `61` 并返回错误。
- Edge case（`-1` 后接全局 `0`）：条目 `-1` + 全局 `0` → `0`（不自动关闭）。
- Integration（弹框自动关闭生效）：条目设为 `2` 时即使全局为 `0`，弹框约 2 秒后自动关闭；条目 `-1` 时按基础设置秒数关闭；条目 `0` 时持续显示（由 U6 冒烟核对）。
- Manual（输入框负数）：`ModalAutoCloseInput` 可滚轮调到 `-1`、可手动输入 `-1` 并保存；输入 `61`/留空失焦回退到 `-1`；全局自动关闭输入框仍拒绝 `-` 与负数。

**Verification:**
- 编辑提醒弹框出现「弹框自动关闭」字段，默认 `-1`；可滚轮/键入设置 `-1`、`0`、`1–60` 并保存；保存后 `config.json` 中该条字段正确写入；旧配置加载为 `-1`；不同条目覆盖生效；`dotnet test` 全绿。

---

### U5. 关于页开发者超链接

**Goal:** 让「关于 Save Life」弹框中的开发者 `xianghui` 可点击跳转到 GitHub 仓库。

**Requirements:** R6

**Dependencies:** 无（与 U4 同改 `SettingsWindow.xaml.cs`，建议排在 U4 之后）

**Files:**
- Modify: `src/SaveLife/UI/SettingsWindow.xaml.cs`

**Approach:**
- 把 `OnAboutClick` 中的 `Run("开发者：xianghui")` 拆为 `Run("开发者：")` + 一个 `Hyperlink`（内部 `Run("xianghui")`），`NavigateUri = https://github.com/kxianghui/save-life`；沿用现有 `holiday-cn` 链接的 `Accent` 前景、下划线、手型光标与 `RequestNavigate → ActionDispatcher.OpenUrl + Handled=true` 模式。
- 可把“创建链接”抽成私有辅助方法供 `xianghui` 与 `holiday-cn` 复用，减少重复事件订阅代码（不改变 `holiday-cn` 的显示与行为）。

**Patterns to follow:** `SettingsWindow.xaml.cs` 中现有 `sourceLink` 的 `Hyperlink` 构造与 `RequestNavigate` 处理。

**Test scenarios:** `Test expectation: none -- 纯 UI 文本与超链接接线，无独立可单测逻辑；由 U6 冒烟点击验证`。

**Verification:**
- 点击设置页「关于」图标，弹框显示「开发者：xianghui」且 `xianghui` 为高亮下划线链接；点击后默认浏览器打开 `https://github.com/kxianghui/save-life`；`holiday-cn` 链接仍正常。

---

### U6. 构建、测试与冒烟验证

**Goal:** 确认所有改动可编译、单测全绿，并完成缺陷与四项优化的界面冒烟。

**Requirements:** R7, R8

**Dependencies:** U1, U2, U3, U4, U5

**Files:** 无源码改动（仅验证与必要文档确认）

**Approach:**
- `dotnet build SaveLife.slnx`（Debug/Release）0 警告 0 错误；`dotnet test SaveLife.slnx` 全绿（含新增 `ToastStackLayoutTests`、`ReminderItemTests` 与 `ConfigStoreTests` 新增场景）。
- 启动 `SaveLife.exe` 冒烟：
  1. 同时触发普通弹窗与网页确认弹框（可临时设置相同触发时刻/间隔或通过配置触发），确认堆叠不遮挡、关闭一条后其余贴合；触发网页自动打开提醒验证混排。
  2. 打开设置页确认默认高度完整显示四行基础设置与 Footer；提醒列表添加至 4 条无滚动条、第 5 条出现滚动条；折叠/展开基础设置正常。
  3. 打开时间选择器（工作时段与定点时刻）验证滚轮向下数值增大、向上减小、循环与点击行正常；验证基础设置自动关闭/间隔输入框的滚轮方向未变。
  4. 新增/编辑提醒设置自动关闭 `-1`、`0`、`2` 保存，核对 `config.json` 与弹框实际关闭行为；测试旧配置缺省字段加载。
  5. 打开「关于」点击开发者链接跳转 GitHub；点击 `holiday-cn` 仍正常。
- 核对 `DESIGN_TOKENS.md` / `README.md` / `README.en.md` 与实现一致。

**Test expectation:** `Test expectation: none -- 验证性单元，产出为命令结果与人工冒烟结论`。

**Verification:** 构建 0/0、测试全绿、上述冒烟项全部通过。

---

## System-Wide Impact

- **Interaction graph:** `ActionDispatcher` 现在负责弹框布局（原先由 `ToastWindow` 自定位）；`ReminderItem` 新字段经 `SettingsWindow` 编辑、`ConfigStore` 持久化、`ActionDispatcher` 解析后传入 `ToastWindow`；`IntervalBox` 负数能力只影响 `Minimum < 0` 的实例；`WheelColumn` 只影响滚轮事件；`OnAboutClick` 仅 UI 文本。
- **Error propagation:** 条目自动关闭越界由 `AppConfig.TryValidate` 返回错误（设置页 `OnModalSaveClick` 先钳制到合法范围再写入，正常 UI 路径不会触发该错误）；旧配置缺省字段安全回退 `-1`；`ToastWindow` 读到的秒数始终为合法 `int`，`<= 0` 不启动自动关闭计时器（与现有 `0` 语义一致，`-1` 已在解析阶段替换为全局值）。
- **State lifecycle risks:** 堆叠列表 `_openToasts` 的移除、`Closed` 与 `SizeChanged` 回调均在 UI 线程；重排只改窗口 `Left/Top`，不再因布局变化改变自身大小，避免重排递归；弹框关闭后立即重排，避免遗留空洞。设置页编辑弹框新增字段后高度变化需在固定窗口高度下验证不裁切。
- **API surface parity:** `ReminderItem` 新增字段对 JSON 向后兼容（旧缺省 → `-1`）；`ActionDispatcher`/`ToastWindow` 工厂签名变化属于内部调用面，仅改调用点；`WheelMath` 与调度器接口不变。
- **Unchanged invariants:** 间隔提醒与定点调度（`ReminderScheduler`）、快照不补发、全局暂停、节假日判断、配置原子写、基础设置全局自动关闭范围 `0–60`、`IntervalBox` 在非负范围下的输入行为、Toast 宽度/不抢焦点/`Topmost` 样式、弹框出现无动画策略均不变。
- **Integration coverage:** 单测覆盖 `ToastStackLayout` 纯计算、自动关闭解析、校验与旧配置兼容；WPF 窗口排版、滚轮方向、弹框计时与超链接点击通过 U6 人工冒烟覆盖（无 UI 自动化测试设施）。

---

## Risks & Dependencies

| 风险 | 缓解 |
|------|------|
| 固定窗口高度估算偏差导致 Footer 或编辑弹框被裁切 | 实现期用实际布局测量（尤其网页 + 二次确认 + 定点 + 自动关闭字段的最坏弹框）确定 `Height`；U6 逐项目视核对，必要时以弹框高度为下界微调。 |
| `ToastWindow` 重排在 `SizeChanged`/`Loaded` 时序中拿到 0 尺寸 | 同时订阅 `SizeChanged` 并在 `Show` 后与尺寸变化时重排；`CompleteCardTops` 对零/负高度做防御，最终尺寸稳定后再排一次。 |
| 重排引发窗口移动/尺寸循环 | 重排仅改 `Left/Top`，不触发 `SizeChanged`；`SizeChanged` 处理器中不修改尺寸。 |
| `IntervalBox` 放开负号后影响非负输入框行为 | 仅当 `Minimum < 0` 才允许前导 `-`，其余走原有数字校验；U6 验证全局自动关闭与间隔输入框仍拒绝负数/非数字。 |
| `-1` 语义理解偏差（沿用全局 vs 永不关闭） | 在 `InfoTip`、README 与计划假设中显式写明；若用户反馈不同，只需调整 `ResolveAutoCloseSeconds` 与文案，不影响持久化字段。 |
| 旧配置缺省值误为 0（变成“不自动关闭”） | 属性初始化器设为 `-1` 并用 `LoadConfig` 缺省字段单测锁定。 |
| 默认展开基础设置改变既有折叠默认行为 | 属 A3 假设；保持折叠按钮功能，若用户希望默认收起可仅修改 `Visibility`/箭头初始状态，不影响布局高度计算方案。 |

---

## Open Questions

### Resolved During Planning

- 每条提醒 `-1` 表示沿用基础设置还是永不自动关闭？→ 沿用基础设置（A1），并在提示文案与 README 中明确。
- 时间选择器滚轮方向具体如何反转？→ 下滚 +1、上滚 -1（A2）；`IntervalBox` 不变。
- 设置页默认高度目标如何确定？→ 按“全部基础设置（含默认展开的折叠区）+ 4 行列表最大高度”完整场景固定高度（A3）。
- 开发者 GitHub 地址？→ 当前 origin：`https://github.com/kxianghui/save-life`（A5）。
- 是否需要为每条提醒展示自动关闭秒数？→ 不需要（Scope Boundaries）。

### Deferred to Implementation

- 设置页固定 `Height` 的精确值（约 660 DIP）与必要时弹框字段间距微调：实现期按实际 WPF 布局测量确定，验收以“全部可见且不裁切”为准。
- `ToastWindow` 与 `ActionDispatcher` 之间共享常量（`ScreenMargin` / `StackGap`）的最终归属与访问修饰：实现期以最简可读方式确定，保持纯计算函数可测。
- `OnAboutClick` 链接辅助方法是否合并 `holiday-cn` 构造代码：实现期按最小改动与可读性选择。

---

## Documentation / Operational Notes

- `DESIGN_TOKENS.md` 随 U2/U3/U4 同步：设置窗口高度/列表最大高度/基础设置默认展开、时间选择器滚轮方向、`IntervalBox` 负数支持与编辑弹框新字段、§9 JSON 尺寸值。
- `README.md` / `README.en.md` 补充每条提醒自动关闭覆盖及 `-1` 语义说明。
- 无配置迁移脚本；旧配置直接兼容；无发布流程/环境变量变化。

---

## Sources & References

- 相关代码：`src/SaveLife/UI/ToastWindow.xaml(.cs)`、`src/SaveLife/Services/ActionDispatcher.cs`、`src/SaveLife/UI/SettingsWindow.xaml(.cs)`、`src/SaveLife/UI/Controls/WheelColumn.cs`、`src/SaveLife/UI/Controls/IntervalBox.cs`、`src/SaveLife/Models/ReminderItem.cs`、`src/SaveLife/Models/AppConfig.cs`
- 测试：`tests/SaveLife.Tests/ConfigStoreTests.cs`、`tests/SaveLife.Tests/WheelMathTests.cs`、`tests/SaveLife.Tests/ReminderSchedulerTests.cs`
- 设计文档：`DESIGN_TOKENS.md`；样式稿 `design/settings.html`、`design/settings-edit.html`、`design/popup.html`、`design/popup-web.html`
- 仓库地址：`https://github.com/kxianghui/save-life`
