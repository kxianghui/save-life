---
title: refactor: 设置页面与提醒弹窗套用设计 Token（Toolbox Light）
type: refactor
status: active
date: 2026-12-24
origin: DESIGN_TOKENS.md
---

# 设置页面与提醒弹窗套用设计 Token

## Summary

把 `DESIGN_TOKENS.md`（浅色单主题 “Toolbox Light”）作为设计契约，对两处界面做**针对性视觉改造**，不改变任何交互与业务行为：

1. **设置页面**：主窗口 `SettingsForm` 与其内部的条目编辑对话框 `ItemEditorForm`。
2. **消息弹框页面**：右下角提醒卡片 `PopupForm`（当前为深色卡片，需改为浅色 Token 风格卡片）。

核心手段：建立一套**设计 Token 常量表**（C# 静态常量，直接对应 `DESIGN_TOKENS.md` 第 8 节 JSON）+ 一个**共享圆角几何函数**（遵守规则 5：“所有圆角统一由共享圆角路径函数生成”）+ 两个轻量可复用主题控件（`ThemeButton` 圆角按钮、`CardPanel` 圆角卡片），然后把两张表单改用这些 token 与控件。库存控件（输入框/复选/列表）按 WinForms 能力做令牌化配色与尺寸。

## Problem Frame

当前两类界面完全没有使用设计 Token：

- `SettingsForm`/`ItemEditorForm` 使用 WinForms 默认系统配色（灰底、系统按钮、系统分组框），与“Toolbox Light”契约的配色、圆角、排版、间距完全不符。
- `PopupForm` 是**深色卡片**（`#202228` 背景、浅色文字），方向与浅色主题相反。

用户已提供自包含的设计 Token 契约（`DESIGN_TOKENS.md`），要求把这两处界面按 token 做“针对性修改”。这是一个纯展示层改造：颜色、字体、间距、圆角、按钮/输入/列表/卡片的视觉状态，均以 token 为准。

## Assumptions

> 该计划从用户请求直接进入（无上游 brainstorm 文档，pipeline 模式）。以下为计划期做出的推断性取舍，实现与验收时以此为准。

- **A1 · “消息弹框页面” = 提醒卡片 `PopupForm`**：右下角浮出的提醒卡片即“消息弹框页面”。系统 `MessageBox.Show`（保存校验等）属操作系统原生对话框，不在本次主题化范围（见 Scope Boundaries）。
- **A2 · 静态外观优先，16ms 插值动画延后**：token 文档第 7 节的 16ms 定时器插值（hover/press/tab/pill/spinner/progress 追赶）对“hover/按下”等离散状态而言视觉差异极小，本次以**离散状态色切换**实现（hover → `AccentHover`/`BorderHover`/`HoverBack` 等直接切色），插值动画列入后续。
- **A3 · 输入类控件受 WinForms 原生限制**：`TextBox`/`ComboBox`/`NumericUpDown`/`DateTimePicker` 仅做背景（`CardBack`）、前景、尺寸（`controlHeight=32`）、`BorderStyle` 等**可设置属性**的令牌化；圆角输入框与自定义下拉弹层（`RoundedPopup`）列入后续。
- **A4 · 列表做自绘配色**：`ListView` 通过 `OwnerDraw` 套用表头/普通行/选中行的 token 配色；hover 行（需鼠标跟踪）列入后续。
- **A5 · 保留原生标题栏**：`SettingsForm` 为 `FixedDialog`，保留系统标题栏，仅主题化**客户区**；token 文档未定义标题栏样式。
- **A6 · 圆角 Region 按 DPI 缩放**：`Region` 使用设备像素，必须按 `DeviceDpi / 96f` 缩放圆角半径，避免高 DPI 下圆角过小；共享几何函数接收缩放因子。

## Requirements Trace

- **R1**（规则 1/8）组件不得硬编码颜色/圆角/间距/字号，统一引用 Token → U1
- **R2**（规则 5、6.9）所有圆角由共享圆角几何函数生成，禁止各控件手写圆弧 → U1、U2
- **R3**（规则 2）主色 `Accent` 仅用于主操作/选中/焦点，不做装饰 → U2、U3、U5
- **R4**（规则 3）语义色仅表达状态 → 两张界面无状态位，**不涉及**（见 Scope Boundaries）
- **R5** 设置主窗口套用 FormBack/CardBack/Border/Text/Muted/Accent 配色、YaHei UI 排版、间距序列、圆角（控件 8 / 卡片 12）与页面骨架内边距 → U3
- **R6** 条目编辑对话框沿用同一套 token 与主题控件 → U4
- **R7** 消息弹框卡片改为浅色卡片（`CardBack` 填充、`Border` 1px、圆角 12、`Text` 正文、`Muted` 关闭按钮），并**保持既有行为**（置顶、`WS_EX_NOACTIVATE` 不夺焦、N 秒自动关闭、可堆叠定位、可选提示音）→ U5
- **R8** 构建 0 警告 0 错误，冒烟通过 → U6

---

## Key Technical Decisions

- **单一 `Theme` 常量类作为机器可读 Token**：在 `src/SaveLife/UI/Theme/Theme.cs` 用 `static readonly` 表达 `DesignTokens` 第 8 节 JSON 的全部数值与颜色（颜色以 `Color.FromArgb`）。字体静态复用（沿用 `PopupForm` 现有“进程级静态字体、只创建一次避免 GDI 泄漏”做法）。暂不落地独立 `design-tokens.json` 文件（见 Deferred）。
- **共享圆角几何函数**：`src/SaveLife/UI/Theme/RoundedGeometry.cs` 提供 `CreateRoundedPath(RectangleF, float radius)` 与 `CreateRoundedRegion(Size, int radius, float scale)`；`CardPanel`、`ThemeButton`、`PopupForm` 的 `OnPaint` 与 `Region` 全部复用此函数，满足 R2 的“统一生成”。
- **两个最小可复用控件**：`ThemeButton`（主/次两种 `Kind`，圆角 8，token 配色，含 Default/Hover/Pressed/Disabled/Focus 离散状态）与 `CardPanel`（`CardBack` 填充 + `Border` 1px + 圆角 12 + 可选标题）。两者都基于 `Region` 裁角 + `OnPaint` 描边，避免整块自绘控件框架。
- **保库存控件行为**：按钮仍继承 `Button`（保留键盘/助记符/`AcceptButton`/`CancelButton` 与无障碍），仅重写 `OnPaint` 绘制圆角背景与焦点环；`DialogResult` 语义不变。列表用 `ListView.OwnerDraw` 而非替换控件。
- **弹窗保持行为不变**：`PopupForm` 只改外观（浅色、圆角 Region、关闭按钮样式、内边距），不动 `ShowWithoutActivation`、`CreateParams`、`PositionBottomRight`、`_autoCloseTimer`、`SystemSounds`。
- **边框内缩绘制**：卡片/弹窗边框在边界内缩 1px、圆角取 `radius-1` 绘制，避免被 Region 裁切导致四角缺失（token 6.9 / 规则 9）。

### High-Level Technical Design（组件与 Token 映射，方向性指引，非实现规范）

```
设计 Token(DESIGN_TOKENS.md §8 JSON)
        │  手写对应
        ▼
   Theme.cs ──────────────┬─────────────┬──────────────┐
                          ▼             ▼              ▼
                 RoundedGeometry   ThemeButton     CardPanel
                    (共享圆角)      (主/次圆角按钮)   (圆角卡片)
                          │             │              │
        ┌─────────────────┴─────────────┴──────────────┴───────────┐
        ▼                              ▼                            ▼
   SettingsForm (客户区)            ItemEditorForm                PopupForm
   FormBack 背景 + CardPanel 卡片   同一套 Input/Button            CardBack 圆角卡片
   + ThemeButton + OwnerDraw 列表   + ThemeButton                 + 圆角 Region + 关闭按钮
```

**控件 → Token 映射表**

| 界面元素 | Token / 值 |
|---|---|
| 窗体背景 | `FormBack` `#F6F8FB` |
| 分组卡片背景/边框/圆角 | `CardBack` `#FFFFFF` / `Border` `1px #DFE4EB` / `RadiusCard=12` |
| 主文本、按钮文字、列表行文字 | `Text` `#1F242C` |
| 标签、表头、次要说明 | `Muted` `#6E7784` |
| 主按钮（保存/确定）填充 | `Accent` `#2F6BFF`；hover `AccentHover` `#1F5BEB`；pressed `AccentPressed` `#174CCD`；文字 `#FFFFFF` |
| 主按钮 disabled | `DisabledBack` `#F1F3F6` + 边框 `Border` + 文字 `DisabledText` `#A6ADB8` |
| 次级按钮（取消/增删改/上下移） | 背景 `CardBack` + 边框 `Border` + 文字 `Text`；hover 边框 `BorderHover` `#C1CAD6`、填充 `HoverBack`；pressed 填充 `ControlPressedBack` `#E8EDF5` |
| 按钮圆角 / 焦点环 | `RadiusControl=8`；次级焦点 `Accent` 内缩 3px 圆角 5；主按钮焦点 白 59% 内缩 3px |
| 输入框/数字框/时间框/下拉 背景/边框 | 背景 `CardBack`；边框默认 `Border`、hover `BorderHover`、focus `Accent` |
| 输入控件高度 | `controlHeight=32` |
| 列表表头 | 背景 `CardBack`、文字 `Muted` Bold 9、底部 1px `Border`（左右内缩 12） |
| 列表普通行 / 选中行 | `CardBack`/`Text` · `SelectedBack` `#EAF1FF`/`Text` |
| 弹窗卡片 背景/边框/圆角 | `CardBack` / `Border` 1px（内缩 1） / `RadiusCard=12` |
| 弹窗正文 | `Text`，`Microsoft YaHei UI` 12 Bold |
| 弹窗关闭按钮 | 前景 `Muted`，hover 背景 `HoverBack`，圆角 8 |
| 全局字体 | `Microsoft YaHei UI` 9pt Regular；卡片标题/表头 9pt Bold |

---

## Implementation Units

### U1. 设计 Token 基础设施（常量表 + 共享圆角几何）

**Goal:** 建立唯一的设计 Token 常量来源与共享圆角几何函数，供所有目标控件引用，杜绝散落硬编码。

**Requirements:** R1, R2

**Dependencies:** 无

**Files:**
- `src/SaveLife/UI/Theme/Theme.cs`（新建）
- `src/SaveLife/UI/Theme/RoundedGeometry.cs`（新建）
- `tests/SaveLife.Tests/ThemeGeometryTests.cs`（新建）

**Approach:**
- `Theme.cs`：`internal static class Theme`，按 `DESIGN_TOKENS.md` §8 JSON 定义：
  - 颜色：`Color` 常量（`FormBack`/`CardBack`/`Border`/`BorderHover`/`Text`/`Muted`/`Accent`/`AccentHover`/`AccentPressed`/`AccentSoft`/`SelectedBack`/`HoverBack`/`DisabledBack`/`DisabledText`/`ControlPressedBack` 等，全部用 `Color.FromArgb(0xR,G,B)`）。
  - 圆角：`RadiusControl=8`、`RadiusCard=12`。
  - 间距：`Xs=4/Sm=8/Md=12/Lg=16/Xl=24`。
  - 尺寸：`ControlHeight=32`、`ButtonHeightBottom=34` 等本页用到的项。
  - 焦点环参数：`FocusRingInset=3`、`FocusRingRadius=5`、主按钮焦点 `Color.FromArgb(150,255,255,255)`。
  - 静态字体：`UiFont`(9p Regular)、`HeaderFont`(9p Bold)、`PopupTitleFont`(12p Bold)，进程级复用。
  - 文件头注释注明来源 `DESIGN_TOKENS.md §8`，新增 token 需同步该文档（规则 8）。
- `RoundedGeometry.cs`：纯函数（无 WinForms 状态依赖，便于单测）：
  - `GraphicsPath CreateRoundedPath(RectangleF bounds, float radius)`：`radius` 钳制到 `min(w,h)/2`；返回含 4 段 `AddArc` 的闭合路径。
  - `Region CreateRoundedRegion(Size size, int radius, float scale)`：按 `scale` 放大圆角后生成 `Region`（供控件/窗体 `Region` 赋值）。
- `ThemeGeometryTests.cs`：针对 `CreateRoundedPath`/`CreateRoundedRegion` 的纯逻辑单测（见测试场景）。

**Patterns to follow:** `PopupForm.cs` 中“静态 `Font` 复用避免 GDI 泄漏”的注释与写法；`tests/SaveLife.Tests/*.cs` 的 xUnit `[Fact]`/`[Theory]` 风格。

**Test scenarios:**
- `CreateRoundedPath`：给定 `RectangleF(0,0,100,40)`、radius 8 → 返回路径的 `GetBounds()` 与输入矩形一致（误差 < 0.5）。
- `CreateRoundedPath`：radius 超过 `min(w,h)/2`（如矩形 20×20、radius 50）→ 不抛异常，等效钳制为 10（四角为半圆，路径顶点仍在边界内）。
- `CreateRoundedRegion`：`Size(100,40)`、radius 8、scale 1.5 → 区域非空且可释放（`Dispose` 不抛）；scale 1.0 与 1.5 生成结果尺寸一致但内部圆角半径不同（以不抛异常、返回非 null 作为基本契约断言）。

**Verification:** 新文件编译通过；上述单测通过。

---

### U2. 可复用主题控件（圆角按钮 + 圆角卡片）

**Goal:** 提供 `ThemeButton` 与 `CardPanel` 两个最小可复用控件，二者复用 U1 的 token 与圆角几何，承载两张表单的主要视觉外观。

**Requirements:** R2, R3

**Dependencies:** U1

**Files:**
- `src/SaveLife/UI/Theme/ThemeButton.cs`（新建）
- `src/SaveLife/UI/Theme/CardPanel.cs`（新建）

**Approach:**
- `ThemeButton : Button`：
  - 新增 `enum Kind { Primary, Secondary }` 属性 `Kind`（默认 `Secondary`）。
  - 构造/尺寸变化时用 `RoundedGeometry.CreateRoundedRegion` 设置 `Region`（半径 8，按 `DeviceDpi/96` 缩放）。
  - 重写 `OnPaint`：平铺绘制圆角背景（按 `Kind`+状态取 token 填充/边框/文字），`TextRenderer` 居中绘字（细则见 §4 字体注释：统一 `TextRenderer`，不与 `DrawString` 混用）；`FlatStyle=Flat`、关闭原生边框。
  - 离散状态：用 `_hover`/`_pressed` 字段在 `OnMouseEnter/Leave/Down/Up` 切换后 `Invalidate()`；`Enabled=false` 时用 `DisabledBack`+`DisabledText`。
  - 焦点环：`Focused` 时按 `Kind` 绘制内缩 3px 圆角 5 的焦点环（Secondary=`Accent`、Primary=白 59%）。
  - 保留 `Button` 的键盘/`DialogResult`/`AcceptButton`/`CancelButton` 行为（不重写这些）。
- `CardPanel : Panel`：
  - 重写 `OnPaint`：`CardBack` 填充圆角矩形 + 1px `Border` 边框（内缩 1、圆角 `11`）；`Region` 用半径 12 裁角（按 DPI 缩放）。
  - 可选 `HeaderText` 属性（非空时在顶部用 `Muted` Bold 9 绘制标题，留出 token 内边距）。
  - `Padding` 由使用方设为 `Lg=16`，内容控件相对排布。

**Patterns to follow:** 现有 WinForms 自定义绘制的常规做法；`RoundedGeometry` 统一生成路径/Region（R2）；`TextRenderer.DrawText`（§4 明确要求）。

**Test scenarios:** `Test expectation: none -- 纯视觉控件（OwnerDraw/OnPaint），行为由 U6 冒烟覆盖；圆角几何逻辑已在 U1 验证`。

**Verification:** 两个控件可实例化并加入窗体正常绘制，无异常、无 GDI 泄漏迹象；构建 0 警告。

---

### U3. 设置主窗口应用 Token

**Goal:** 让 `SettingsForm` 客户区整体符合“Toolbox Light”：浅色窗体、圆角白色卡片分组、Accent 主按钮、次级按钮、令牌化列表与排版间距。

**Requirements:** R5

**Dependencies:** U2

**Files:**
- `src/SaveLife/UI/SettingsForm.cs`（修改）

**Approach:**
- 窗体：`BackColor = Theme.FormBack`；`Font = Theme.UiFont`；保留 `FixedDialog` 标题栏（A5）。按页面骨架留外边距（token `cardHostPadding` 精神，采用 `Lg/Xl` 序列，如外距 16/12）。
- “基本设置”“提醒列表”两个 `GroupBox` 改为 `CardPanel`（`HeaderText` = 标题），设 `Padding=16`，内部控件坐标据此微调；卡片下方按钮行保持在同一卡片或独立底部区。
- 标签：普通说明用 `Muted`，输入相关标签可用 `Text`；字体 `UiFont`/`Body`。
- 输入控件：`DateTimePicker`/`NumericUpDown` 设 `BackColor=CardBack`、`ForeColor=Text`、高度 32（`controlHeight`）；`CheckBox` 前景 `Text`，背景随所在卡片。
- 列表 `_list`：`OwnerDraw=true`，`DrawColumnHeader` 用 `CardBack`+`Muted Bold`+底部 1px `Border`；`DrawItem`/`DrawSubItem` 普通行 `CardBack`/`Text`、选中行 `SelectedBack`/`Text`；`BackColor=CardBack`、`ForeColor=Text`、`BorderStyle` 与列表背景一致。hover 行列入后续（A4）。
- 按钮：`保存` → `ThemeButton{ Kind=Primary }`；`取消` 与列表操作（添加/编辑/删除/上移/下移）→ `ThemeButton{ Kind=Secondary }`；保持原有 `Click`/`DialogResult`/`AcceptButton`/`CancelButton` 接线。
- 间距：按钮高 32–34、按钮间距 8、卡片内边距 16，取自 token。

**Patterns to follow:** 现有 `BuildBasicGroup/BuildListGroup/BuildFooter` 的分组构建结构与事件接线；`RefreshList/SelectedIndex` 等逻辑保持不变。

**Test scenarios:** `Test expectation: none -- 纯样式/布局改动，行为逻辑（校验/列表增删改/保存）不变，由既有逻辑与 U6 冒烟覆盖`。

**Verification:** 打开设置窗口呈浅色主题、卡片圆角白底、保存为蓝色主按钮、其余为白底描边次级按钮、列表表头/行/选中配色符合 token；功能操作与改造前一致。

---

### U4. 条目编辑对话框应用 Token

**Goal:** `ItemEditorForm` 与设置主窗口保持同一套 token 与主题控件，避免风格割裂。

**Requirements:** R6

**Dependencies:** U2

**Files:**
- `src/SaveLife/UI/SettingsForm.cs`（修改，`ItemEditorForm` 部分）

**Approach:**
- 窗体：`BackColor=FormBack`、`Font=Theme.UiFont`，保留 `FixedDialog`。
- 标签 `Muted`/`Text`；`_action`(ComboBox)/`_text`/`_url`(TextBox)/`_interval`(NumericUpDown) 设 `BackColor=CardBack`、`ForeColor=Text`、高度 32。
- `确定` → `ThemeButton{Kind=Primary}`；`取消` → `ThemeButton{Kind=Secondary}`；保持 `AcceptButton/CancelButton`。
- 布局间距按 token `Sm/Md/Lg` 对齐，与主窗口一致。

**Patterns to follow:** 现有 `ItemEditorForm` 的控件布局、`UpdateUrlEnabled`、`Confirm` 校验逻辑保持不变。

**Test scenarios:** `Test expectation: none -- 纯样式/布局改动，校验与提交逻辑不变`。

**Verification:** 打开“添加/编辑提醒”对话框呈一致浅色主题；功能不变。

---

### U5. 提醒弹窗卡片改为浅色 Token 风格

**Goal:** 把 `PopupForm` 由深色卡片改为浅色 `CardBack` 圆角卡片，符合 token 配色，同时**完全保持其运行行为**。

**Requirements:** R7, R3

**Dependencies:** U1（复用几何与 token；不依赖 U2 的具体控件，但可在关闭按钮上选用 `ThemeButton` 风格或轻量自绘）

**Files:**
- `src/SaveLife/UI/PopupForm.cs`（修改）

**Approach:**
- 外观：`BackColor=Theme.CardBack`；`OnPaint` 用 `RoundedGeometry` 绘制 `CardBack` 填充 + 内缩 1px、圆角 11 的 `Border` 边框；尺寸变化时用半径 12 设置圆角 `Region`（按 DPI 缩放）。关闭系统阴影（保持无边框 `FormBorderStyle.None`）。
- 正文 `Label`：`ForeColor=Text`、`Font=Theme.PopupTitleFont`(12 Bold)、`BackColor` 透明/随卡片；`Padding` 用 token `Lg=16`（右侧为关闭按钮留位）。
- 关闭按钮：`Muted` 前景、hover `HoverBack` 背景、圆角 8 的样式（轻量自绘或复用 `ThemeButton` 的 Secondary/幽灵样式），保持原 `Click => Close()`。
- **不改**：`WS_EX_NOACTIVATE`/`WS_EX_TOOLWINDOW`、`ShowWithoutActivation`、`CreateParams`、`OnLoad`、`PositionBottomRight` 堆叠定位、`_autoCloseSeconds` 自动关闭、`SystemSounds` 提示音、`Dispose` 计时器释放。

**Patterns to follow:** 现有 `PopupForm` 的构建顺序与生命周期方法；`RoundedGeometry` 统一圆角（R2）；`TextRenderer` 绘字。

**Test scenarios:** `Test expectation: none -- 纯外观改动；置顶/不夺焦/自动关闭/堆叠/提示音行为由 U6 冒烟与代码不变性保证`。

**Verification:** 弹窗呈白色圆角卡片、深色正文、右上角灰色关闭按钮（hover 有底色）；仍置顶、不夺焦点、按配置自动关闭或手动关闭、堆叠定位正确、可播放提示音。

---

### U6. 构建、测试与冒烟验证

**Goal:** 确认改造整体可编译、既有测试全绿、程序可运行且两处界面外观达标。

**Requirements:** R8

**Dependencies:** U1, U2, U3, U4, U5

**Files:** 无源码改动（仅验证）

**Approach:**
- `dotnet build`（Debug）0 警告 0 错误；`dotnet test` 全绿（既有 34 条 + U1 新增几何用例）。
- 启动 `SaveLife.exe` 冒烟：托盘出现 → 右键“设置...”打开设置窗口核对外观 → 添加/编辑一条提醒核对编辑对话框 → 触发一次弹窗（可临时调短间隔）核对浅色卡片 → 退出清理进程。
- 核对要点即“控件→Token 映射表”各行。

**Test expectation:** `Test expectation: none -- 验证性单元，产出为命令结果与人工冒烟结论`。

**Verification:** 构建 0/0、测试全绿、冒烟两处界面符合 token 且行为无回归。

---

## System-Wide Impact

- **受影响方：** 最终用户（视觉体验变化，交互不变）；后续维护者（新增 `UI/Theme/` 基础设施，后续界面应复用）。
- **不变契约：** 两处界面的公开行为（校验规则、配置读写、调度与弹窗触发流程、托盘菜单）完全不变；`AppConfig`/`ReminderItem`/`ConfigStore` 等模型与服务不改动。
- **DPI：** 需在 PerMonitorV2 下核对圆角与字体缩放（A6）。

## Risks

- **WinForms 圆角与高 DPI**：`Region` 为设备像素，若不做 `DeviceDpi/96` 缩放，高 DPI 圆角会偏小/裁剪异常 → 共享几何函数强制接收缩放因子。
- **库存控件能力边界**：`TextBox/ComboBox/NumericUpDown` 无法原生圆角、`ListView` 表头默认样式难改 → 采用 `OwnerDraw` 与可设置属性，圆角输入框等列入后续（A3/A4），避免假装达成。
- **自绘按钮的可访问性**：继承 `Button` 保留键盘/助记符/`DialogResult`，避免改成 `Control` 丢失 `AcceptButton/CancelButton` 语义。
- **弹窗行为回归**：改造仅动 `OnPaint`/配色/内边距，严禁触碰置顶/不夺焦/自动关闭/堆叠/提示音逻辑（R7）。
- **GDI 资源**：字体与画刷走静态复用/及时 `Dispose`，沿用现有注释约定，防止弹窗反复创建泄漏。

## Scope Boundaries

**本次不做（Non-goals / Deferred to Follow-Up Work）：**
- 16ms 插值动效（按钮 hover/press、tab 指示滑动、pill 切换、spinner 旋转、进度追赶、状态文字渐隐）——本次以离散状态色实现（A2）。
- 自定义滚动条主题（`ScrollTrack/ScrollThumb`）与 `ListView` hover 行。
- 圆角输入控件与自定义下拉弹层 `RoundedPopup`（`ComboBox` 下拉、圆角输入框）。
- 系统 `MessageBox.Show` 校验/错误提示的主题化（操作系统原生，A1）。
- 生成独立 `design-tokens.json` 文件（当前以 `Theme.cs` 常量对应 §8；如需机器可读文件可后续从 MD 导出）。
- 应用图标绘制（§6.10）与语义状态 pill（本两处界面无状态位，R4 不涉及）。
- 对 `Tray/` 托盘菜单 `ContextMenuStrip` 的主题化（不在“设置页 / 消息弹框”范围）。
