# 设计 Token 规范（Save Life · Sage 自然配色）

> 本文件自包含：沉淀自 `design/*.html` 样式稿与 `src/SaveLife/Themes/Tokens.xaml`、`Controls.xaml` 的实际实现。
> 单位：尺寸为 WPF 设备无关像素（DIP，96 DPI 下的 px），字号为 px。主题：浅色单主题（Sage / 暖白）。

## 0. 使用规则

1. 颜色、圆角、间距、字号统一引用 `Themes/Tokens.xaml` 中的资源，禁止在 XAML / C# 中写死（例外：动效插值、半透明叠加等从 token 派生的中间色，须在注释中标明来源）。
2. 主色 `Accent`（鼠尾草绿）仅用于主操作、选中态、焦点态与启用状态；`Sand*`（沙色）仅用于「网页」类动作；`Danger` 仅用于删除与停用/失败语义。
3. 语义色只表达状态，不做装饰。
4. 间距优先使用基础序列 `4 / 8 / 10 / 12 / 14 / 16 / 20 / 22 / 28`。
5. 圆角分档：控件 `10`、输入框/分段容器 `12`、卡片/弹框/窗口 `16`、胶囊 `= 高度 / 2`；圆角一律由 `SquircleBorder` 按连续圆角曲率绘制。
6. 投影一律使用 `Tokens.xaml` 中预定义的 `DropShadowEffect` 资源，不临时创建。
7. 动效只用于解释状态变化（开关滑动、分段滑块、滚轮惯性），不做装饰。
8. 新增 token 时必须同步更新 `Tokens.xaml` 与本文档（含第 10 节 JSON），并写明语义而非具体位置。
9. 样式稿 `design/*.html` 是设计意图来源；实现取值以 WPF 代码为准（个别尺寸做过紧凑化，如托盘菜单宽度 236 → 204，见第 3 节）。

## 1. 颜色

### 1.1 核心色

| Token（x:Key） | 值 | 语义 / 使用位置 |
|---|---|---|
| `FormBack` | `#F5F4EF` | 窗口背景、设置页底色、分段容器外背景 |
| `CardBack` | `#FFFFFF` | 卡片、弹框、输入框、弹层背景 |
| `Border` | `#E4E3DA` | 卡片 1px 边框、输入框默认边框、分隔线、菜单外框 |
| `BorderHover` | `#CBC9BC` | 输入框 / 次级按钮 hover 边框 |
| `Text` | `#2C332E` | 主文本：标题、正文、按钮文字、列表行 |
| `Muted` | `#73796F` | 次要文本：副标题、提示、单位、表头式说明、占位图标 |
| `Label` | `#58635B` | 表单字段标签、弹框说明文字 |
| `Accent` | `#5E8C6A` | 主按钮填充、开关开启轨道、选中徽章文字、输入焦点边框、链接式计数 |
| `AccentHover` | `#4F7C5B` | 主按钮 hover |
| `AccentPressed` | `#42704E` | 主按钮按下 |
| `AccentSoft` | `#E7F0E8` | 徽章「弹窗」底、状态胶囊底、图标按钮 hover 底、分段滑块（弹窗态） |
| `AccentSoftHover` | `#DDEBE0` | 添加按钮 hover |
| `AccentSoftPressed` | `#D1E4D8` | 添加按钮按下 |
| `HoverBack` | `#F0F4EE` | 列表行 hover、时间胶囊背景、间隔胶囊背景、次级按钮 hover、步进器 hover |
| `SecondaryPressed` | `#E9E8E0` | 次级按钮 / 时间胶囊按下 |
| `DisabledBack` | `#EEEEE8` | 禁用填充 |
| `DisabledText` | `#A9AFA5` | 禁用文字、输入占位符颜色 |
| `Success` | `#3E8E5A` | 启用状态图标、状态圆点 |
| `Danger` | `#C9594C` | 删除按钮 / 停用状态图标 / 危险菜单项 |
| `DangerHover` | `#B84F43` | 危险按钮 hover |
| `DangerPressed` | `#A8443A` | 危险按钮按下 |
| `DangerSoft` | `#FBEBE8` | 删除图标按钮 hover 底、停用状态按钮 hover 底、危险菜单项 hover 底 |
| `SandSoft` | `#F3EEE2` | 徽章「网页」底、网页弹框图标底、分段滑块（网页态） |
| `SandFore` | `#8C6D3F` | 徽章「网页」文字、网页弹框图标色、分段文字（网页态） |
| `SandFill` | `#8C6D3F` | 「打开网页」按钮填充 |
| `SandFillHover` | `#7A5E36` | 「打开网页」按钮 hover |
| `SandFillPressed` | `#6A5230` | 「打开网页」按钮按下 |
| `SegBack` | `#F1F0E9` | 分段选择控件轨道背景 |
| `ToggleOff` | `#DCDDD3` | 开关关闭轨道 |
| `Scrim` | `#572C332E` | 弹框遮罩（`#2C332E` @ 34% 透明度） |

### 1.2 派生半透明色（代码内联，须注明来源）

| 用途 | 值 | 来源 |
|---|---|---|
| 输入框焦点外环（`InputBox`） | `#295E8C6A`（Accent @ 16%，3px） | `rgba(94,140,106,.16)` |
| 输入框错误外环（`InputBox` `Tag="Error"`） | `#29C9594C`（Danger @ 16%，3px） | 派生自 `Danger` |
| 状态圆点光晕 | `#293E8E5A`（Success @ 16%） | `rgba(62,142,90,.16)` |
| 已暂停状态圆点光晕 | `#2973796F`（Muted @ 16%） | 派生自 `Muted` |
| 弹框遮罩 `Scrim` | `#572C332E`（Text @ 34%） | `rgba(44,51,46,.34)` |
| 时间选择器非选中行（`WheelColumn`） | `Text` Opacity `0.55`（±1 行）/ `0.28`（±2 行） | 距选中行越远越弱化，±3 及以外不可见 |

### 1.3 语义色映射

| 语义 | 前景 / 图标 | 背景 / 容器 |
|---|---|---|
| 启用中 | `Success` | 透明；hover `AccentSoft` |
| 已停用 | `Danger` | 透明；hover `DangerSoft` |
| 动作 · 弹窗 | `Accent` | `AccentSoft` |
| 动作 · 网页 | `SandFore` | `SandSoft` |
| 危险操作 | `Danger` | hover `DangerSoft`；按钮填充 `Danger` |
| 运行中状态 | `Accent` 文字 + `Success` 圆点 | `AccentSoft` 胶囊 |
| 已暂停状态 | `Muted` 文字 + `Muted` 圆点 | `HoverBack` 胶囊 |

## 2. 圆角

> 所有圆角容器使用 `UI/Controls/SquircleBorder`（苹果风格连续圆角/超椭圆，指数 `n = 4`）绘制：
> 直线边与圆角的衔接处曲率平滑归零，过渡比正圆弧（`n = 2`）更自然。
> 半径为短边一半的胶囊（开关、状态胶囊、添加按钮）退化为标准半圆端。
> 与 WPF `Border` 的差异：`CornerRadius` 为 `double`（不接受四角独立值），仅取左/上边框宽度。

| Token | 值 | 使用位置 |
|---|---|---|
| `RadiusControl` | `10` | 按钮、时间胶囊、步进器容器、网页按钮、菜单浮层（按钮态） |
| `RadiusInput` | `12` | 输入框、提醒列表行、类型徽章、间隔胶囊、分段容器 |
| `RadiusSegment` | `9` | 分段滑块与分段项 |
| `RadiusIcon` | `8` | 图标按钮、状态按钮、菜单项、关闭按钮 |
| `RadiusCard` | `16` | 卡片、模态框、确认框、设置窗口、Toast 卡片 |
| `RadiusPill` | `高度 / 2` | 开关（11.5）、状态胶囊（14）、添加按钮（15） |
| `RadiusAppIcon` | `= 边长 × 0.30` | 应用图标渲染（44 → 13、42 → 13、28 → 8、16 → 5） |

## 3. 间距与尺寸

### 3.1 基础间距

`4` · `8` · `10` · `12` · `14` · `16` · `20` · `22` · `28`

### 3.2 页面骨架（设置窗口）

```
Window 520 × 自适应高度（最大 660，内容即窗口，无投影留白）
└─ 内容卡片 520 × 自适应高度（最大 660），圆角 16，FormBack（无窗口投影）
   └─ ContentRoot 内边距 20, 20, 20, 20
      ├─ Header     44 图标 + 标题/副标题 | 状态胶囊 + 暂停/继续按钮 + 关闭按钮
      ├─ 基础设置    卡片，Margin-Top 14（折叠区默认展开，可点击右上角按钮收起）
      ├─ 提醒列表    卡片，Margin-Top 14，列表区 MaxHeight 192（4 行）可滚动；基础设置收起时上限增至 240（5 行）
      └─ Footer     Margin-Top 14：开机自启 + 关于 | 取消 / 保存
```

> 窗口高度随内容自适应（`SizeToContent="Height"`、`MaxHeight=660`）：条目不足时收缩不留空白，展开基础设置 + 4 行提醒列表时约 `655`；编辑弹框显示期间用 `MinHeight` 撑到 `660`，避免弹框被裁切。

### 3.3 尺寸

| 项 | 值 |
|---|---|
| 设置窗口外框 / 内容区 | `520 × 自适应（最大 660）` |
| 窗口四周投影留白 | Toast `28`；托盘菜单 `24`（设置窗口无投影留白） |
| 内容区内边距 | `20, 20, 20, 20` |
| Header 应用图标 | `44 × 44`（源图 `/Assets/app.png`） |
| Header 标题 / 副标题 | `16 SemiBold` / `12`，副标题上距 `3` |
| 状态胶囊 | 圆角 `14`，内边距 `12, 6`；圆点 `7`（光晕 `13`），文字距圆点 `6`；运行中 `AccentSoft` 底 + `Accent` 文字，已暂停 `HoverBack` 底 + `Muted` 文字 |
| 状态切换按钮（`StatusToggleButton`） | 高 `28`，圆角 `14`，内边距 `10, 0`，字号 `12 Medium`；图标 `12`（线宽 `2`），距文字 `5`；运行中显示「暂停」+ `IcoPause`，已暂停显示「继续」+ `IcoPlay`；与状态胶囊、关闭按钮间距 `8` |
| 卡片 | 圆角 `16`，边框 `1px`；基础设置卡内边距 `16, 6, 16, 0`（末行内容距分隔线与卡片底边均为 `6`），提醒列表卡 `16, 6, 16, 8`；卡片间距 `14` |
| 卡片标题 | `13 SemiBold`，上 `10` 下 `6`（列表卡片含标题行的上 `10` 下 `8`） |
| 设置行 | `MinHeight = 46`，左右两端对齐 |
| 行内分隔线 | 高 `1`，`Border`，Opacity `0.8` |
| 时间胶囊 | `64 × 34`，圆角 `10`，字号 `13` 居中；分隔字「至」`12 Muted`，左右各 `8` |
| 时间胶囊按钮（`TimePillButton`） | `64 × 34`（定点时刻胶囊同为 `64 × 34`），圆角 `10`，内边距 `8, 0`，字号 `13` 居中；hover 边框 `BorderHover`；按下背景 `SecondaryPressed`；打开态边框 `Accent` |
| 时间选择器（`TimePicker`） | 卡片圆角 `16`，1px `Border`，内边距 `8, 10`，无投影；列宽 `56`、行高 `32`、视口 `5` 行（列高 `160`）；「:」`15 SemiBold Muted`，左右各 `2`；选中框高 `32`（= 行高）、圆角 `10`、`AccentSoft` 底 + 1px `Accent` 边框；行字号 `13.5`，选中行 `Accent SemiBold` |
| 开关 | `40 × 23`，圆角 `11.5`；圆点 `18`，边距 `2.5`，行程 `17` |
| 步进器 | 容器圆角 `10` + 1px 边框；± 按钮 `30 × 30`，字号 `16`；数值宽 `42`，字号 `13`；单位 `12`，左距 `8` |
| 添加按钮 | 高度 ≈ 27（padding `14, 7`），圆角 `15`，字号 `12 Medium`；图标 `13`（线宽 2.4），间距 `4` |
| 提醒行 | 内边距 `10, 9`，`MinHeight = 46`，圆角 `12`，行下距 `2`；列间距 `10` |
| 类型徽章 | 圆角 `12`，内边距 `10, 4`，字号 `12 Medium` |
| 间隔胶囊 | 圆角 `12`，内边距 `10, 4`，字号 `12` |
| 状态 / 编辑 / 删除按钮 | `28 × 28`，圆角 `8`；状态图标 `18`（线宽 1.8），编辑/删除图标 `16`（线宽 1.7）；编辑与删除间距 `2` |
| Footer 自启标签 | 字号 `13`，距开关 `9`；关于图标按钮与标签间距 `8` |
| Footer 按钮 | padding `20, 9`，圆角 `10`，字号 `13`，按钮间距 `10` |
| 编辑弹框 | 宽 `420`，圆角 `16`，内边距 `22, 20, 22, 22` |
| 编辑弹框头部 | 下距 `18`；标题 `16 SemiBold`；副标题 `12 Muted`，上距 `3`；关闭按钮 `28`，偏移 `-3, -4` |
| 表单字段 | 字段下距 `16`；标签 `12.5 Medium`（`Label`），下距 `7`；提示/计数 `11`（`Muted`） |
| 分段选择 | 高 `40`，圆角 `12`，padding `3`；滑块圆角 `9`；项字号 `13`，图标 `14`，间距 `5` |
| 触发方式分段 | 高 `30`，圆角 `10`，padding `2`；总宽 `112`（两列各 `56`）；滑块圆角 `8`，`AccentSoft` 底；项字号 `13`；与左侧 `34` 高输入框垂直居中对齐（上距 `2`） |
| 输入框 | 高 `40`，圆角 `12`，内边距 `13, 0`，字号 `13.5`；占位符左偏移 `15` |
| 二次确认选项行 | 顶部分隔线；上下间距各 `13`；说明行高 `16` |
| 间隔输入框 | `56 × 34`，内边距 `8, 0`（复用输入框样式）；单位 `12 Muted`，左距 `8`；定点「每天」前缀同为 `12 Muted`，右距 `8`；编辑弹框「弹框自动关闭」行同款输入框（`Minimum -1`、`Maximum 60`，`-1` 沿用基础设置、`0` 不自动关闭，位于触发方式字段之后） |
| 字段提示图标 | `20 × 20` 透明区域，图标 `13`（线宽 1.8），`Muted`，距标签 `4`；`InfoTip` 纯 hover 触发，无手型光标、无 hover 高亮；移出即关闭 |
| 提示小浮框 | 浮框视觉：`CardBack` 底 + 1px `Border` 边框，圆角 `8`，内边距 `10,7`，字号 `12`，行高 `17`，`CardShadow` 轻投影；ToolTip 全局样式保持一致；`InfoTip` 移入立刻在图标正上方居中浮现（间距 `6`），多条提示逐条加 `•` 圆点、条目间距 `4` |
| 弹框底部按钮行 | 上距 `22`，按钮间距 `10` |
| 确认/提示弹框 | 宽 `360`，圆角 `16`，内边距 `22, 20, 22, 20`；正文 `13 Label`，行高 `20`，上距 `10`；按钮行上距 `20` |
| Toast 卡片 | 内边距 `16`，圆角 `16`，1px 边框（内容宽度依据 `SizeToContent`） |
| Toast 图标框 | `42 × 42`，圆角 `13`；图标 `22`（线宽 1.7） |
| Toast 正文区 | 左距 `14`，右距 `6`；kicker `11 Muted`（下距 `3`）；正文 `15 SemiBold`，行高 `21`；URL 行 `12 Muted`，上距 `6`，链接图标 `13` |
| Toast 关闭按钮 | `26 × 26`，圆角 `8`，偏移 `-2, -2`；图标 `16`（线宽 1.9） |
| Toast 底部操作区 | 上距 `14`，内边距上 `12`，顶部分隔线；按钮 `12 Medium`，padding `16, 8`，图标 `14`，间距 `6` |
| 托盘菜单浮层 | 宽 `204`，圆角 `13`，内边距 `5`（样式稿 236 / 16 / 6，实现调小） |
| 托盘菜单头部 | 内边距 `8, 6`；图标 `28`；标题 `13 SemiBold`，副标题 `11 Muted`（上距 `3`），圆点 `6`，间距 `5` |
| 托盘菜单分隔线 | 高 `1`，`Border`，Opacity `0.85`，`Margin 8, 3` |
| 托盘菜单项 | padding `9, 6`，圆角 `8`，字号 `13`；图标 `15`，文字左距 `9` |

## 4. 字体

- 字族：全局 `Microsoft YaHei UI`（`UiFont`）。
- 数字（时间、间隔、步进数值）使用等宽数字对齐（样式稿 `font-variant-numeric: tabular-nums`）。
- 行高统一约为字号的 `1.4–1.55` 倍：Toast 正文 `15 / 21`、弹框正文 `13 / 20`、提示浮框 `12 / 17`、11 号说明 `11 / 16`。

| 用途 | 字号 | 字重 |
|---|---|---|
| 窗口/弹框主标题、Toast 正文 | `16` / `15` | SemiBold |
| 卡片标题、菜单标题、状态项标题 | `13` | SemiBold |
| 正则正文、按钮、列表行、菜单项、分段项 | `13` | Regular（按钮中加粗态 Medium / SemiBold） |
| 输入框正文 | `13.5` | Regular |
| 表单字段标签 | `12.5` | Medium |
| 徽章、胶囊、副标题、状态文字、状态胶囊、小按钮（Toast 操作 / 状态切换） | `12` | Regular（徽章、小按钮 Medium） |
| 提示、计数、副标题说明、菜单副标题、Toast kicker | `11` | Regular |
| 步进器 ± | `16` | Regular |

## 5. 投影（DropShadowEffect 资源）

| 资源 Key | 颜色 | BlurRadius | ShadowDepth | Opacity | 用于 |
|---|---|---|---|---|---|
| `CardShadow` | `#2C332E` | 12 | 4 | 0.10 | 设置页卡片 |
| `ToastShadow` | `#2C332E` | 40 | 16 | 0.16 | Toast 卡片、托盘菜单 |
| `AppIconShadow` | `#5E8C6A` | 14 | 6 | 0.28 | 应用图标 |
| `PrimaryButtonShadow` | `#5E8C6A` | 12 | 4 | 0.28 | 主按钮 |
| `SandButtonShadow` | `#8C6D3F` | 10 | 4 | 0.24 | 「打开网页」按钮 |
| `DangerButtonShadow` | `#C9594C` | 12 | 4 | 0.28 | 危险按钮 |
| `KnobShadow` | `#2C332E` | 3 | 1 | 0.28 | 开关圆点 |
| `ThumbShadow` | `#2C332E` | 3 | 1 | 0.12 | 分段滑块 |

> 方向统一 `270°`（向下）。
> Toast 卡片投影向下偏移且存在模糊外扩，多卡堆叠（间隙 `8`）时仅最下方卡片保留 `ToastShadow`，其余卡片去掉投影，避免上层投影落在下层卡片顶部。
> 设置窗口是 WPF 分层窗口（`AllowsTransparency`，软件渲染），窗口外框与编辑/确认弹框不使用投影，避免逐帧重算大模糊阴影导致卡顿。

## 6. 组件配方

### 6.1 按钮（`Controls.xaml`）

| 样式 Key | 背景 | 文字 | 圆角 / padding / 字号 | Hover | Pressed | 特殊 |
|---|---|---|---|---|---|---|
| `PrimaryButton` | `Accent` | 白 | `10` / `20,9` / `13` | `AccentHover` | `AccentPressed` | `PrimaryButtonShadow`；键盘焦点外环 |
| `SecondaryButton` | `CardBack` + `Border` 1px | `Text` | `10` / `20,9` / `13` | 背景 `HoverBack` + 边框 `BorderHover` | 背景 `SecondaryPressed` + 边框 `BorderHover` | 键盘焦点外环 |
| `DangerButton` | `Danger` | 白 | `10` / `20,9` / `13` | `DangerHover` | `DangerPressed` | `DangerButtonShadow`；键盘焦点外环 |
| `SandButton` | `SandFill` | 白 | `10` / `16,8` / `12 Medium` | `SandFillHover` | `SandFillPressed` | `SandButtonShadow` |
| `AddButton` | `AccentSoft` | `Accent` | `15` / `14,7` / `12 Medium` | `AccentSoftHover` | `AccentSoftPressed` | — |
| `StatusToggleButton` | `CardBack` + `Border` 1px | `Text` | `14` / `10,0` / `12 Medium` | 背景 `HoverBack` + 边框 `BorderHover` | 背景 `Accent` + 边框 `Accent`，文字/图标 `White`，缩放 `0.8` | 高 `28` 胶囊，内容为「图标 + 文字」，`Focusable=False`；按压 `0.07s` 缩小（`CubicEase EaseIn`），释放 `0.32s` `BackEase(0.9, EaseOut)` 回弹，运行中/已暂停两态一致 |

- 所有按钮 `Cursor=Hand`、`FocusVisualStyle={x:Null}`。
- 键盘焦点外环：`PrimaryButton` / `SecondaryButton` / `DangerButton` 以 `IsKeyboardFocused` 显示 3px `#295E8C6A` 外环（外扩 3px、圆角 13，同输入框焦点环）；其余按钮 `Focusable=False` 不显示。
- 按压反馈统一为背景色加深（无缩放、无过渡）；仅 `StatusToggleButton` 保留缩放回弹动效。

### 6.2 图标按钮 / 状态按钮

| 样式 Key | 尺寸 | 圆角 | 默认前景 | Hover 背景 / 前景 | 焦点 |
|---|---|---|---|---|---|
| `IconButton` | `28 × 28` | `8` | `Muted`（透明底） | `AccentSoft` / `Accent` | `Focusable=False` |
| `DangerIconButton` | 同上 | `8` | `Muted` | `DangerSoft` / `Danger` | `Focusable=False` |
| `ModalCloseButton` | 同上 | `8` | `Muted` | `HoverBack` / `Text` | `Focusable=False` |
| `StateButton` | `28 × 28` | `8` | `Success`；`Enabled=False` 时 `Danger` | 启用：`AccentSoft`；停用：`DangerSoft` | `Focusable=False` |

### 6.3 输入框

| 状态 | 背景 | 边框 | 外环 |
|---|---|---|---|
| Default | `CardBack` | `Border` | — |
| Focus | 同 Default | `Accent` | 3px `#295E8C6A`，外扩 3px |
| Error（`Tag="Error"`） | 同 Default | `Danger` | 3px `#29C9594C`，外扩 3px；优先于 Focus |
| 占位符 | — | — | 文字色 `DisabledText` |

- 光标 `Text`，选区 `Accent`。
- 时间输入不再使用文本输入框：工作时段与定点时刻均改用 `TimePillButton` 触发胶囊 + 滚轮时间选择器（见 6.13）。

### 6.4 开关（`ToggleSwitch`）

- 轨道 `40 × 23`（圆角 `11.5`）：关 `ToggleOff` / 开 `Accent`（设置页与编辑弹框统一使用同一规格）。
- 圆点 `18`，白色，边距 `2.5`，`KnobShadow`；开启时横向位移 `17`。
- 开/关切换：`0.18s`，`BackEase`（Amplitude `0.25`，EaseOut）；初始应用不做动画。

### 6.5 分段选择（动作类型 / 触发方式）

- 轨道高 `40`，背景 `SegBack`，圆角 `12`，内边距 `3`；两等分列。
- 滑块圆角 `9`，`ThumbShadow`；弹窗态 `AccentSoft`，网页态 `SandSoft`。
- 选中项文字 `Accent` / `SandFore`，`SemiBold`；未选中 `Muted`；图标随文字变色。
- 滑块位移：`0.32s`，`KeySpline(0.30, 1.28, 0.56, 1)`（轻微回弹），起始延迟 `0.02s`。
- 滑块底色切换：`0.20s`（延迟 `0.06s`）；文字/图标颜色切换：`0.18s` CSS ease（延迟 `0.07s`）——形成「微迟滞」。
- 初始/无动画切换直接落位。
- 触发方式分段（间隔 / 定点）复用同一套滑块回弹 + 文字延迟变色动效：滑块恒为 `AccentSoft`（无底色过渡），带 `ThumbShadow` 阴影立体感，位移与文字变色参数同上；弹框打开时直接落位。

### 6.6 提醒列表行

- 容器：`Padding 10,9`，`MinHeight 46`，圆角 `12`，行距 `2`；默认透明，hover `HoverBack`。
- 类型徽章：圆角 `12`，`Padding 10,4`，`12 Medium`；弹窗 `AccentSoft`/`Accent`，网页 `SandSoft`/`SandFore`。
- 文案：`13 Text`，超长省略号；停用态 `Muted`。
- 间隔胶囊：圆角 `12`，`Padding 10,4`，`12 Muted`，背景 `HoverBack`。
- 停用态：徽章 Opacity `0.5`，间隔胶囊 Opacity `0.6`，文案 `Muted`。
- 列间距：文案与徽章 `10`；间隔与状态按钮 `10`；状态按钮与操作区 `10`。

### 6.7 编辑弹框 / 确认弹框

- 遮罩：`Scrim`（`#572C332E`），覆盖内容区并沿用窗口圆角 `16`。
- 卡片：`CardBack`，圆角 `16`，无投影。
- 确认框按钮：`取消` = `SecondaryButton`，确认 = `DangerButton`（删除场景）或 `PrimaryButton`（一般确认）。
- 地址字段：仅「打开网页」时显示，直接切换 `Visibility`（不做 `MaxHeight`/`Margin`/`Opacity` 动画，避免逐帧触发布局与整窗重绘）。

### 6.8 间隔输入框（`IntervalBox`）

- 复用输入框样式，`56 × 34`，内边距 `8, 0`；默认仅接受数字，范围 `1–360`；当 `Minimum < 0` 时允许在文本开头输入一个前导负号（每条提醒弹框自动关闭 `-1–60`）。全局弹框自动关闭（`0–60`）与间隔输入同规则：失焦时为空或越界则回退最小值；未失焦直接保存时先执行同一校验再保存。
- 滚轮：累积阈值 `40` 才步进 ±1；停顿 `220ms` 清空累积；数值以 `0.16` 系数逐帧跟随目标（`diff < 0.05` 归位）。

### 6.9 Toast 弹框

- 结构：`[图标框] [kicker / 文案 / URL 行] [关闭]`，底部可选操作区（仅「需确认打开网页」时显示）。
- 图标框：弹窗提醒 `AccentSoft`/`Accent`（铃铛）；网页提醒 `SandSoft`/`SandFore`（地球）。
- 关闭按钮 hover：`HoverBack` 底 + `Text`。
- 底部操作区：顶部分隔线（`Border`），右对齐 `SandButton`「打开网页」。

### 6.10 托盘菜单

- 浮层：`CardBack`，1px `Border`，圆角 `13`，`ToastShadow`，宽 `204`。
- 菜单项：`Padding 9,6`，圆角 `8`，`13 Text`；hover `AccentSoft` 底 + `Accent` 文字/图标；危险项文字/图标 `Danger`，hover `DangerSoft`。
- 菜单项之间用 1px 分隔线（Opacity `0.85`，左右缩进 `8`）。

### 6.11 线条图标（`Icons.xaml` / `IconView`）

- 统一 `24 × 24` viewBox 路径，`Stroke = Foreground`，圆头圆角，线宽随尺寸等比缩放。
- 默认线宽 `1.7`；常用变体：状态图标 `1.8`，加号 `2.4`，关闭 `1.9`，暂停 `2.0`，地球 `1.5`。
- 现有图标：`IcoPause`、`IcoPlay`、`IcoSettings`、`IcoPower`、`IcoClose`、`IcoBell`、`IcoGlobe`、`IcoLink`、`IcoExternal`、`IcoCheckCircle`、`IcoBanCircle`、`IcoEdit`、`IcoTrash`、`IcoPlus`、`IcoPopup`、`IcoInfo`、`IcoHelp`。

### 6.12 应用图标

- 44×44（设置页 Header）/ 42×42（Toast）/ 28×28（托盘菜单），源图 `Assets/app.png`，`HighQuality` 缩放，附带 `AppIconShadow`（线性渐变 `#6C9B78 → Accent` 底 + 白色向上箭头，见样式稿）。

### 6.13 滚轮时间选择器（`TimePicker` / `WheelColumn`）

- 结构：外层卡片 `CardBack` + 1px `Border` + 圆角 `16`、内边距 `8, 10`、无投影；内部横向排列 小时列（`00–23`）+ 「:」+ 分钟列（`00–59`），列宽 `56`、行高 `32`、视口 5 行（列高 `160`）。
- 选中框：固定在列中央的 `SquircleBorder`（高 `32`、圆角 `10`、`AccentSoft` 底 + 1px `Accent` 边框）；列表条带以 `TranslateTransform.Y` 从框内穿过，选中行恒落在选中框内；可见 5 行始终由循环序列填满（如选中 `00` 时上方显示 `23`、`22`，选中 `23` 时下方显示 `00`、`01`），另备 1 行缓冲行供滑动进出。
- 行样式：行高 `32` 内文字水平、垂直居中；选中行 `Accent` + `SemiBold`；非选中行 `Text`，按与选中行的距离弱化不透明度（±1 行 `0.55`、±2 行 `0.28`、更远 `0`，见 1.2 派生透明度）。
- 交互：鼠标滚轮作用于指针悬停的列，每 `120` 单位走一步（下滚 +1、上滚 -1，余量保留），停顿 `220ms` 清空累积；两列首尾循环（`00↔23`、`00↔59`）；点击可见行跳到该行；变化即时触发 `TimeChanged`，由宿主写回触发胶囊文本（`HH:mm`）。
- 触发胶囊 `TimePillButton`：`64 × 34`（定点时刻同为 `64 × 34`），圆角 `10`，`HoverBack` 底，1px `Border`，字号 `13` 居中；hover 边框 `BorderHover`；按下背景 `SecondaryPressed`；打开态（`Tag="Open"`）边框 `Accent`；`Cursor=Hand`、`Focusable=False`。
- 浮层：选择器以窗口内 overlay 呈现（宿主根布局中的透明点击捕获层 + 卡片），锚定触发胶囊并在窗口边界内钳制、下方空间不足时上翻；点击外部或 Esc 关闭，关闭不撤销。

## 7. 动效

| 动效 | 参数 |
|---|---|
| 开关滑动 | `0.18s`，`BackEase(Amplitude 0.25, EaseOut)`，位移 `0 ↔ 17` |
| 分段滑块位移 | 延迟 `0.02s`，`0.32s`，`KeySpline(0.30, 1.28, 0.56, 1)`（动作类型 / 触发方式共用） |
| 分段滑块底色 | 延迟 `0.06s`，`0.20s` 线性 |
| 分段文字/图标颜色 | 延迟 `0.07s`，`0.18s`，`KeySpline(0.25, 0.1, 0.25, 1)`（动作类型 / 触发方式共用） |
| 胶囊按钮按压 | 按下 `0.07s` `CubicEase(EaseIn)` 缩放至 `0.8` 并填充 `Accent`（内容变 `White`）；释放 `0.32s` `BackEase(Amplitude 0.9, EaseOut)` 回弹至 `1` |
| 地址字段显隐 | 无动画，直接切换 `Visibility` |
| 间隔滚轮惯性 | 阈值 `40`，停顿重置 `220ms`，每帧 `shown += diff * 0.16`，`|diff| < 0.05` 归位 |
| 滚轮时间选择器滑动 | 阈值 `120` 一步（余量保留），停顿重置 `220ms`，列表条带 `0.18s` `CubicEase(EaseOut)` 平移，连续滚动从当前视觉位置续接 |
| 按钮 / 行 hover | 离散状态切换，无过渡（`.15s` 样式稿过渡在 WPF 中未实现） |
| 常规按钮按压 | 按下仅切换背景色（`AccentPressed` / `SecondaryPressed` / `DangerPressed` / `AccentSoftPressed` / `SandFillPressed`），无缩放、无过渡 |
| Toast / 菜单出现 | 无动画 |

## 8. 已知与样式稿的差异

| 项 | 样式稿 | 实现 | 原因 |
|---|---|---|---|
| 托盘菜单浮层 | 宽 236，圆角 16，内边距 6 | 宽 204，圆角 13，内边距 5 | 紧凑化以贴近系统菜单体量 |
| 菜单项内边距 | `9, 10` | `9, 6` | 同上 |
| Toast 固定宽度 | 384 / 400 | 统一 `400`，`SizeToContent` 自适应高度 | 统一宽度，避免不同提醒类型弹框大小不一 |
| 分段容器高度 | 自适应（约 42） | 固定 `40` | 简化布局 |
| 卡片 / 按钮投影 | CSS 双层阴影 | 单一 `DropShadowEffect` | WPF 效果能力限制 |
| 窗口 / 弹框投影 | CSS `--shadow-modal`、窗口外投影 | 无投影 | 分层窗口软件渲染下大模糊阴影逐帧重算导致卡顿 |
| 按钮 hover 过渡 | CSS `transition .15s` | 无过渡 | 见第 7 节 |
| 圆角曲线 | CSS 正圆弧 | 连续圆角（`SquircleBorder`，超椭圆 `n = 4`） | 苹果风格平滑过渡，避免直线—圆弧接点生硬 |

## 9. 机器可读版本

> 与 `Themes/Tokens.xaml` 内容一致，可直接复制使用。

```json
{
  "meta": {
    "name": "Save Life · Sage Natural",
    "version": "2.0.0",
    "theme": "light",
    "source": ["design/*.html", "src/SaveLife/Themes/Tokens.xaml", "src/SaveLife/Themes/Controls.xaml"],
    "units": { "size": "dip@96dpi", "font": "px" }
  },
  "color": {
    "formBack": "#F5F4EF",
    "cardBack": "#FFFFFF",
    "border": "#E4E3DA",
    "borderHover": "#CBC9BC",
    "text": "#2C332E",
    "muted": "#73796F",
    "label": "#58635B",
    "accent": "#5E8C6A",
    "accentHover": "#4F7C5B",
    "accentPressed": "#42704E",
    "accentSoft": "#E7F0E8",
    "accentSoftHover": "#DDEBE0",
    "accentSoftPressed": "#D1E4D8",
    "hoverBack": "#F0F4EE",
    "secondaryPressed": "#E9E8E0",
    "disabledBack": "#EEEEE8",
    "disabledText": "#A9AFA5",
    "success": "#3E8E5A",
    "danger": "#C9594C",
    "dangerHover": "#B84F43",
    "dangerPressed": "#A8443A",
    "dangerSoft": "#FBEBE8",
    "sandSoft": "#F3EEE2",
    "sandFore": "#8C6D3F",
    "sandFill": "#8C6D3F",
    "sandFillHover": "#7A5E36",
    "sandFillPressed": "#6A5230",
    "segBack": "#F1F0E9",
    "toggleOff": "#DCDDD3",
    "scrim": "#572C332E"
  },
  "derived": {
    "inputFocusRing": { "hex": "#295E8C6A", "width": 3 },
    "inputErrorRing": { "hex": "#29C9594C", "width": 3 },
    "statusDotHalo": "#293E8E5A",
    "pausedStatusDotHalo": "#2973796F",
    "scrim": { "hex": "#2C332E", "alpha": 87 },
    "pickerRowOpacity": { "near": 0.55, "far": 0.28 }
  },
  "semantic": {
    "state": {
      "enabled": { "foreground": "color.success", "hoverBackground": "color.accentSoft" },
      "disabled": { "foreground": "color.danger", "hoverBackground": "color.dangerSoft" },
      "running": { "foreground": "color.accent", "dot": "color.success", "background": "color.accentSoft" },
      "paused": { "foreground": "color.muted", "dot": "color.muted", "background": "color.hoverBack" }
    },
    "action": {
      "popup": { "foreground": "color.accent", "background": "color.accentSoft" },
      "web": { "foreground": "color.sandFore", "background": "color.sandSoft" }
    }
  },
  "radius": {
    "cornerStyle": "continuous superellipse (exponent 4, capsule falls back to 2)",
    "control": 10,
    "input": 12,
    "segment": 9,
    "icon": 8,
    "card": 16,
    "pill": "height/2",
    "appIcon": "edge*0.30"
  },
  "spacing": [4, 8, 10, 12, 14, 16, 20, 22, 28],
  "font": {
    "family": "Microsoft YaHei UI",
    "size": {
      "title": 16,
      "toastText": 15,
      "body": 13,
      "input": 13.5,
      "fieldLabel": 12.5,
      "small": 12,
      "hint": 11
    },
    "weight": {
      "title": "SemiBold",
      "cardTitle": "SemiBold",
      "fieldLabel": "Medium",
      "body": "Regular"
    }
  },
  "shadow": {
    "card": { "color": "#2C332E", "blur": 12, "depth": 4, "opacity": 0.10 },
    "toast": { "color": "#2C332E", "blur": 40, "depth": 16, "opacity": 0.16 },
    "appIcon": { "color": "#5E8C6A", "blur": 14, "depth": 6, "opacity": 0.28 },
    "primaryButton": { "color": "#5E8C6A", "blur": 12, "depth": 4, "opacity": 0.28 },
    "sandButton": { "color": "#8C6D3F", "blur": 10, "depth": 4, "opacity": 0.24 },
    "dangerButton": { "color": "#C9594C", "blur": 12, "depth": 4, "opacity": 0.28 },
    "knob": { "color": "#2C332E", "blur": 3, "depth": 1, "opacity": 0.28 },
    "thumb": { "color": "#2C332E", "blur": 3, "depth": 1, "opacity": 0.12 }
  },
  "size": {
    "settingsWindow": { "width": 520, "maxHeight": 660 },
    "settingsContent": { "width": 520, "maxHeight": 660 },
    "reminderListMaxHeight": { "expanded": 192, "collapsed": 240 },
    "toastShadowMargin": 28,
    "contentPadding": [20, 20, 20, 20],
    "headerIcon": 44,
    "statusChip": { "radius": 14, "padding": [12, 6], "dot": 7, "halo": 13, "dotGap": 6 },
    "statusToggleButton": { "height": 28, "radius": 14, "padding": [10, 0], "icon": 12, "iconGap": 5, "gap": 8 },
    "card": { "radius": 16, "border": 1, "padding": [16, 6, 16, 8], "gap": 14 },
    "cardTitleMargin": [0, 10, 0, 6],
    "rowMinHeight": 46,
    "rowGap": 10,
    "timePill": { "width": 64, "height": 34, "radius": 10 },
    "timePillButton": { "width": 64, "height": 34, "radius": 10 },
    "timePicker": { "columnWidth": 56, "rowHeight": 32, "visibleRows": 5, "cardRadius": 16, "cardPadding": [8, 10], "selectionRadius": 10 },
    "toggle": { "width": 40, "height": 23, "knob": 18, "knobInset": 2.5, "travel": 17 },
    "stepper": { "button": [30, 30], "valueWidth": 42, "iconFont": 16 },
    "addButtonPadding": [14, 7],
    "addButtonIcon": 13,
    "reminderRow": { "padding": [10, 9], "minHeight": 46, "radius": 12, "marginBottom": 2 },
    "badge": { "radius": 12, "padding": [10, 4] },
    "chip": { "radius": 12, "padding": [10, 4] },
    "iconButton": [28, 28],
    "footerButtonPadding": [20, 9],
    "footerButtonGap": 10,
    "editModal": { "width": 420, "radius": 16, "padding": [22, 20, 22, 22], "headGap": 18 },
    "fieldGap": 16,
    "fieldLabelGap": 7,
    "segmented": { "height": 40, "radius": 12, "padding": 3, "thumbRadius": 9 },
    "input": { "height": 40, "radius": 12, "paddingX": 13, "placeholderInset": 15 },
    "intervalBox": { "width": 56, "height": 34, "paddingX": 8 },
    "confirmModal": { "width": 360, "radius": 16, "padding": [22, 20, 22, 20] },
    "toast": { "padding": 16, "radius": 16, "iconBox": 42, "iconBoxRadius": 13, "icon": 22, "close": 26 },
    "toastFoot": { "marginTop": 14, "paddingTop": 12 },
    "sandButtonPadding": [16, 8],
    "trayMenu": { "width": 204, "radius": 13, "padding": 5, "itemPadding": [9, 6], "itemRadius": 8, "itemGap": 9, "icon": 15, "headerIcon": 28, "sepMargin": [8, 3] }
  },
  "motion": {
    "toggle": { "duration": 0.18, "easing": "BackEase(0.25, EaseOut)" },
    "segThumbSlide": { "delay": 0.02, "duration": 0.32, "spline": [0.30, 1.28, 0.56, 1] },
    "segThumbColor": { "delay": 0.06, "duration": 0.20 },
    "segTextColor": { "delay": 0.07, "duration": 0.18, "spline": [0.25, 0.1, 0.25, 1] },
    "intervalWheel": { "threshold": 40, "settleMs": 220, "follow": 0.16, "snapThreshold": 0.05 },
    "pickerWheel": { "stepDelta": 120, "settleMs": 220, "slide": 0.18, "easing": "CubicEase(EaseOut)" },
    "buttonPress": { "pressDuration": 0.07, "pressScale": 0.8, "pressEasing": "CubicEase(EaseIn)", "releaseDuration": 0.32, "releaseEasing": "BackEase(0.9, EaseOut)" }
  }
}
```
