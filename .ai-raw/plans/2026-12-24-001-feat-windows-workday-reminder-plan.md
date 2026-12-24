---
title: feat: Windows 工作日间隔提醒工具（save-life）
type: feat
status: active
date: 2026-12-24
origin: .ai-raw/brainstorms/2026-12-24-windows-workday-reminder-requirements.md
deepened: 2026-12-24
---

# feat: Windows 工作日间隔提醒工具（save-life）

## Summary

用 C# / .NET 10（WinForms）实现一个托盘常驻的提醒工具：单一固定间隔 + 多文案轮换（每项自带"打开网页 / 置顶卡片"动作），仅在工作日的工作时段内触发，工作日按中国法定节假日（联网按年获取并缓存，离线兜底）判定。计划以"服务分层 + 纯逻辑可测"组织：把工作日判定、触发时序、轮换、配置持久化做成可脱离 UI/网络单测的单元，WinForms 界面（卡片、设置窗口、托盘）以手动验证覆盖。最终以自包含单文件发布，目标机免装 .NET。

---

## Problem Frame

工作日在长时间专注、久坐或连续切换任务时，人容易忘记起身、喝水、按时切换节奏，或忘记去看某个工作用的网页/看板；手机闹钟与第三方番茄钟要么过于打断、要么被忽略，Windows 自带通知又不可控，且难以把"到点打开某网页"与"自定义文案的醒目卡片"按工作日规律地合起来安排。法定节假日与调休更让"固定周一到周五"的简单规则经常对不上。详细背景与产品定义见来源文档（origin）。本计划只解决"如何实现"，不重新定义产品行为。

---

## Requirements

- R1. 在工作日且处于设定的每日工作时段内（默认 09:00–18:00，可配置起止），按一个全局固定间隔循环触发提醒；时段外自动暂停，进入下一时段后继续。
- R2. 每次触发按顺序取"提醒列表"的下一条；到末尾后循环回到第一条。
- R3. 睡眠、关机或程序未运行时错过的触发不补发；恢复后从下一周期继续。
- R4. 提醒列表为有序条目集合，每条包含：文案文本、动作类型、目标地址（仅"打开网页"动作需要）。
- R5. 支持两种动作：用系统默认浏览器打开指定网页 URL 或本地文件/页面路径（如 .html）；或弹出提醒卡片显示该条文案。
- R6. 列表内各条可混用两种动作，触发时执行当前条目自身的动作。
- R7. 弹窗为固定样式卡片：屏幕右下角浮出、始终置顶、不抢占当前焦点，显示该条文案；样式不可由用户调整。
- R8. 卡片默认需用户手动关闭，可选"N 秒后自动关闭"；可开关的轻微提示音。
- R9. 工作日按中国法定节假日日历判定：跳过法定节假日；周末若为调休上班日则算作工作日。
- R10. 节假日/调休数据通过联网从公开接口自动获取；离线或获取失败时，优先使用上次成功缓存的数据，无缓存则退化为"周一至周五为工作日"。
- R11. 通过托盘图标右键菜单打开一个设置窗口，可视化编辑：固定间隔、每日工作时段起止、提醒列表（增删改排序，每项文案+动作+地址）。
- R12. 配置保存在本地，重启后保留。
- R13. 以托盘常驻方式运行，无常驻主窗口，单实例（重复启动不产生多个图标/多套计时）。
- R14. 托盘菜单提供：暂停/继续、打开设置、退出。
- R15. 支持开机自启（登录时启动），可在设置中开关。
- R16. 打包为免安装便携程序（单文件或单目录），双击即用。
- R17. 空闲（非触发时）CPU 占用接近 0、常驻内存保持较低水平（软目标，具体数值在技术选型后校准）。

**Origin actors:** A1（用户：单人自用办公用户），A2（本程序：托盘提醒进程）
**Origin flows:** F1（日常提醒循环），F2（编辑提醒配置）
**Origin acceptance examples:** AE1（Covers R1,R2），AE2（Covers R9），AE3（Covers R10），AE4（Covers R3），AE5（Covers R5,R6,R7），AE6（Covers R1）

> 计划补充（源自本次确认）：节假日数据改为"按年拉取一次并缓存"——仅在跨年或当年缓存缺失时请求一次；新一年数据未发布时先退化为"周一至周五"，数日内重试成功即止，之后整年不再请求（细化 R10，与"低占用"一致）。

---

## Scope Boundaries

- 弹窗外观自定义（位置/配色/字号/主题）、富文本/图片/表情渲染。
- 多条各自独立定时的提醒（多套并行 schedule）、间隔随机抖动。
- 声音自定义（自定义音频/多套音效）、提醒历史/统计/打卡。
- 跨设备或云端同步配置、macOS/Linux 支持。
- 仅支持同一天内的工作时段（不支持跨零点的时段）。
- 仅针对主显示器定位弹窗卡片（不做多屏分别定位）。
- 后台自动更新机制、代码签名（v1 不包含）。

### Deferred to Follow-Up Work

- 安装程序（MSI/Inno）与自动更新：作为后续独立迭代，v1 仅交付免安装单文件。
- 托盘图标在浅/深色任务栏下的自适应：后续优化，v1 用固定图标。

---

## Context & Research

### Relevant Code and Patterns

- 绿色项目，仓库当前为空（除 `.ai-raw/` 文档外无源码）。无既有实现模式可复用，所有代码为本计划新建。
- 技术基线：`dotnet --version` 实测 `10.0.405`；目标框架 `net10.0-windows`；`UseWindowsForms=true`。

### Institutional Learnings

- 无 `.ai-wiki/` 学习库可用（项目全新）。

### External References

- `holiday-cn`（NateScarlet，MIT）：按年 JSON，`{ year, papers[], days[]{ name, date, isOffDay } }`；每日抓取国务院公告更新。CDN：`https://cdn.jsdelivr.net/gh/NateScarlet/holiday-cn@master/{year}.json`，回退 raw：`https://raw.githubusercontent.com/NateScarlet/holiday-cn/master/{year}.json`。
- 工作日判定规则：命中 `days` 则取 `!isOffDay`；未命中则周一~周五为工作日、周末非工作日。
- WinForms 常驻托盘：`NotifyIcon` + `ApplicationContext`；置顶且不抢焦点窗口：`TopMost=true` + 重写 `ShowWithoutActivation => true` + `CreateParams` 追加 `WS_EX_NOACTIVATE (0x08000000)`；打开浏览器/本地文件：`Process.Start(new ProcessStartInfo(path){ UseShellExecute = true })`。

---

## Key Technical Decisions

- 技术栈 C# / .NET 10 LTS + WinForms：原生 Windows、置顶弹窗与托盘控制最自然、无外部运行时依赖（自包含发布）、无第三方 NuGet 依赖（`System.Text.Json`、`HttpClient` 均为内置）。
- 纯逻辑与 UI 分离：工作日判定、触发时序、轮换、配置序列化独立成可单测单元；网络与时钟通过可注入抽象隔离，保证测试不访问真实网络/真实时间。
- 定时策略：不使用固定高频轮询；每次计算"下一个触发时刻"并设置**单次**定时器到该时刻，触发后重算下一个。时段外/暂停时不唤醒，空闲 CPU 近 0。
- 节假日数据按年缓存：`%APPDATA%\SaveLife\holidays\{year}.json`；仅在跨年或缓存缺失时请求，失败时按需次日重试。
- 配置与运行状态分离：`config.json`（用户配置）与 `state.json`（轮换指针、暂停、上次触发时刻）分开，避免频繁改写用户配置。
- 轮换指针跨重启保留（不按天重置）；列表被编辑导致长度变化时对指针做夹取。
- 打包：自包含单文件 `win-x64`（`PublishSingleFile=true`, `SelfContained=true`），免安装双击即用；不开启激进裁剪（WinForms 裁剪支持有限），接受约 60–150MB 体积。
- 单实例：命名 `Mutex` 守护；开机自启：写入 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`。

---

## Open Questions

### Resolved During Planning

- 技术栈：C# / .NET 10 WinForms（用户确认）。
- 节假日源与频率：holiday-cn 按年 JSON，每年仅拉取并缓存一次（用户确认）。
- 打包方式：自包含单文件（默认确认）。
- 轮换进度：跨重启保留（默认确认）。

### Deferred to Implementation

- 卡片视觉细节（圆角、阴影、字体、深浅色）：实现时按美观与可读性微调，不影响契约。
- 精确资源占用测量（内存 MB、空闲 CPU%）：发布构建后在目标机实测校准 R17 软目标。
- DPI/多显示器边缘情形的最终处理：依赖 `app.manifest` 的 per-monitor 感知，实现时验证。
- 时段跨零点的支持：明确不做；若未来需要另立需求。

---

## Output Structure

    save-life/
      SaveLife.sln
      src/
        SaveLife/
          SaveLife.csproj
          app.manifest
          Program.cs
          Models/
            AppConfig.cs
            ReminderItem.cs
            ReminderAction.cs
          Services/
            AppPaths.cs
            ConfigStore.cs
            HolidayService.cs
            ReminderScheduler.cs
            ActionDispatcher.cs
          Tray/
            TrayApplicationContext.cs
            StartupRegistrar.cs
          UI/
            PopupForm.cs
            SettingsForm.cs
          Assets/
            app.ico
      tests/
        SaveLife.Tests/
          SaveLife.Tests.csproj
          ConfigStoreTests.cs
          HolidayServiceTests.cs
          ReminderSchedulerTests.cs

此结构为范围声明，实现时可微调；各单元的 `Files:` 为其权威依据。

---

## High-Level Technical Design

> *以下为方向性设计说明，用于评审确认思路，不是实现规格；实现者应作为上下文参考，而非照抄。*

组件与依赖：

- `TrayApplicationContext`（托盘/生命周期）：持有 `NotifyIcon`、菜单（暂停/继续、设置、退出），装配 `ReminderScheduler` 与 `ConfigStore`，订阅调度触发事件交给 `ActionDispatcher`。
- `ReminderScheduler`（纯逻辑 + 单次定时器）：依据 `AppConfig`、`HolidayService`、当前时间与暂停状态，算出下一个触发时刻；触发时发出当前轮换项。
- `HolidayService`（数据 + 判定）：按年获取/缓存节假日 JSON，提供 `IsWorkday(date)`。
- `ActionDispatcher`（动作执行）：`OpenUrl` → 默认浏览器打开；`Popup` → 显示 `PopupForm`。
- `ConfigStore` / `AppPaths`：读写 `%APPDATA%\SaveLife\` 下的 `config.json`、`state.json`、`holidays\{year}.json`。

单元依赖关系：

```mermaid
flowchart TB
    U1["U1 脚手架与托盘骨架"]
    U2["U2 配置与状态持久化"]
    U3["U3 节假日服务"]
    U4["U4 调度引擎"]
    U5["U5 提醒动作执行（弹窗/浏览器）"]
    U6["U6 设置窗口"]
    U7["U7 整体接线与打包发布"]
    U1 --> U2
    U1 --> U3
    U1 --> U5
    U1 --> U6
    U2 --> U4
    U3 --> U4
    U2 --> U5
    U2 --> U6
    U4 --> U7
    U5 --> U7
    U6 --> U7
```

调度决策流（每次定时器到点 / 启动 / 状态变化时重算）：

```mermaid
flowchart TB
    A["定时器到点 / 启动 / 时段或状态变化"] --> B{"已暂停?"}
    B -- 是 --> Z["不触发，等待下一次状态变化"]
    B -- 否 --> C{"当前是工作日 且 在时段内?"}
    C -- 否 --> Y["计算并睡到下一个可触发时刻"]
    C -- 是 --> D["取轮换列表当前项"]
    D --> E{"动作类型"}
    E -- 打开网页 --> F["默认浏览器打开 URL/本地路径"]
    E -- 弹窗 --> G["弹出置顶卡片显示文案"]
    F --> H["轮换指针+1 并持久化"]
    G --> H
    H --> Y
```

`IsWorkday` 判定表：

| 情况 | 结果 |
|---|---|
| 日期命中节假日数据，`isOffDay=true`（法定假日/连休） | 非工作日 |
| 日期命中节假日数据，`isOffDay=false`（调休上班） | 工作日 |
| 未命中数据，周一~周五 | 工作日 |
| 未命中数据，周六/周日 | 非工作日 |
| 无数据（离线且无缓存） | 退化为：周一~周五为工作日 |

---

## Implementation Units

### U1. 项目脚手架与托盘骨架（单实例、托盘菜单、开机自启）

**Goal:** 建立解决方案与 WinForms 项目，程序以托盘常驻运行（无主窗口），实现单实例守护、托盘右键菜单（暂停/继续、设置、退出）、开机自启注册能力，为后续单元提供骨架。

**Requirements:** R13, R14, R15

**Dependencies:** 无（首个单元）

**Files:**
- Create: `SaveLife.sln`
- Create: `src/SaveLife/SaveLife.csproj`（`net10.0-windows`，`UseWindowsForms=true`，`ApplicationManifest=app.manifest`，`ApplicationIcon=Assets/app.ico`）
- Create: `src/SaveLife/app.manifest`（per-monitor v2 DPI 感知）
- Create: `src/SaveLife/Program.cs`（入口，单实例 Mutex，启动 `TrayApplicationContext`）
- Create: `src/SaveLife/Tray/TrayApplicationContext.cs`（托盘图标与菜单、退出清理）
- Create: `src/SaveLife/Tray/StartupRegistrar.cs`（`HKCU\...\Run` 读写自启）
- Create: `src/SaveLife/Assets/app.ico`

**Approach:**
- `Program.Main` 用命名 `Mutex` 实现单实例：已存在实例则直接退出，不新建托盘。
- `TrayApplicationContext` 继承 `ApplicationContext`，构造 `NotifyIcon` 与 `ContextMenuStrip`；菜单项先接线为占位（暂停/继续切换状态、设置打开 U6 窗口、退出结束消息循环）。
- 暂停/继续按钮的文案与状态由运行状态驱动（后续单元接入调度）。
- `StartupRegistrar` 以 exe 绝对路径写入/删除 Run 键；提供查询当前是否已自启。

**Patterns to follow:**
- WinForms `ApplicationContext` + `NotifyIcon` 标准常驻模式。

**Test scenarios:**
- Test expectation: none -- 托盘/单实例/注册表均为 GUI 与系统集成胶水，靠手动验证。

**Verification:**
- 运行后任务栏托盘出现图标、无主窗口；再启动第二个实例不新增图标（静默退出）；托盘菜单三项可点击，退出能结束进程；勾选自启后注册表 Run 键出现对应值。

---

### U2. 配置与状态持久化（模型、ConfigStore、AppPaths、state）

**Goal:** 定义配置与运行状态数据模型，实现本地读写（`%APPDATA%\SaveLife\`），为设置窗口与调度引擎提供统一存取与健壮的缺省/容错。

**Requirements:** R4, R12（并为 R11、R1、R2 提供数据基础）

**Dependencies:** U1

**Files:**
- Create: `src/SaveLife/Models/ReminderAction.cs`（`enum { OpenUrl, Popup }`）
- Create: `src/SaveLife/Models/ReminderItem.cs`（`Text`、`Action`、`TargetUrl?`）
- Create: `src/SaveLife/Models/AppConfig.cs`（`IntervalMinutes`、`WindowStart`、`WindowEnd`、`Items`）
- Create: `src/SaveLife/Services/AppPaths.cs`（`%APPDATA%\SaveLife\`、`config.json`、`state.json`、`holidays\{year}.json` 路径）
- Create: `src/SaveLife/Services/ConfigStore.cs`（`LoadConfig/ SaveConfig`、`LoadState/SaveState`；`System.Text.Json`）
- Test: `tests/SaveLife.Tests/ConfigStoreTests.cs`
- Create: `tests/SaveLife.Tests/SaveLife.Tests.csproj`（xUnit + Microsoft.NET.Test.Sdk）

**Approach:**
- `AppConfig` 默认值：`IntervalMinutes=45`、`WindowStart=09:00`、`WindowEnd=18:00`、`Items` 含一条示例弹窗项（"该起身活动一下了"），便于首次运行即可见效果。
- 运行状态 `state.json` 单独建模（`CurrentIndex`、`Paused`、`LastFiredAtUtc?`），与配置分离，避免频繁改写用户配置。
- `ConfigStore` 使用可注入的存储根目录，便于测试指向临时目录；读失败（文件缺失/JSON 损坏）回退默认且不崩溃，写采用原子替换（先写临时文件再替换）。
- 目标地址允许为空（仅 `Popup` 动作时）；`OpenUrl` 动作要求非空（校验留给设置窗口）。

**Technical design:** *(方向性)*
- 序列化用 `System.Text.Json`，枚举以字符串存（可读、向前兼容）。
- 时长/时刻用字符串 `"HH:mm"` 表示工作时段起止，避免 `TimeOnly` 序列化差异。

**Test scenarios:**
- Happy path: 构造 `AppConfig`（含混合动作项）保存后重新加载，字段与顺序完全一致（Note: 覆盖 R4/R6 数据结构）。
- Edge case: 目标文件不存在时 `LoadConfig` 返回默认配置、不抛异常。
- Error path: 目标文件内容为非法 JSON 时回退默认配置、不崩溃，并可被下一次保存覆盖修复。
- Happy path: `LoadState/SaveState` 往返一致（含 `Paused`、`LastFiredAtUtc`）。
- Edge case: `Items` 为空时保存/加载正常。

**Verification:**
- 单元测试全绿；在临时目录读写后能正确往返；损坏文件不会导致进程异常。

---

### U3. 节假日服务（按年缓存、离线兜底、工作日判定）

**Goal:** 实现 `HolidayService`：按年从公开接口获取节假日/调休数据并缓存到本地，提供纯函数式 `IsWorkday(date)` 判定，含离线/失败兜底。

**Requirements:** R9, R10

**Dependencies:** U1

**Files:**
- Create: `src/SaveLife/Services/HolidayService.cs`（获取、缓存、解析、`IsWorkday`）
- Test: `tests/SaveLife.Tests/HolidayServiceTests.cs`

**Approach:**
- 网络访问抽象为可注入的"获取某年原始 JSON 文本"的委托/接口；`HttpClient` 为其生产实现；测试用内存桩，保证逻辑单测不触网。
- 获取时机：当目标年份缓存缺失时请求一次；成功即写入 `holidays\{year}.json` 并整年复用；失败或不存在的年份数据（如新一年未发布）先退化为"周一~周五"，由启动流程在次日重试直到成功。
- 解析为内存结构 `{ date -> isOffDay }`；`IsWorkday(date)` 严格按判定表实现（命中取 `!isOffDay`，未命中按周一~周五）。
- 时钟通过 `Func<DateTime>` 或等效注入，便于测试跨年与边界。

**Test scenarios:**
- Happy path: 命中 `isOffDay=false`（调休上班的周末）→ `IsWorkday` 为 true（Covers AE2）。
- Happy path: 命中 `isOffDay=true`（法定假日）→ false（Covers AE2）。
- Happy path: 未命中的周一 → true；未命中的周六/周日 → false。
- Edge case: 缓存已存在时不触发获取（断言未调用获取委托）。
- Error path: 获取失败且无缓存 → 退化为周一~周五判定（周六 false、周一 true，Covers AE3）。
- Error path: 获取失败但有缓存 → 使用缓存判定，不退化。
- Edge case: 跨年——当年缓存有、次年被请求一次。

**Verification:**
- 单元测试覆盖上述分支全绿；给定固定年份数据能正确判定工作日/非工作日；离线场景按缓存/退化生效。

---

### U4. 调度引擎（时段内固定间隔、轮换、不补发、低占用定时）

**Goal:** 实现 `ReminderScheduler`：根据配置、工作日、时段与暂停状态计算"下一个触发时刻"，用单次定时器在到点时发出当前轮换项，前移并持久化指针；空闲不轮询。

**Requirements:** R1, R2, R3

**Dependencies:** U2, U3

**Files:**
- Create: `src/SaveLife/Services/ReminderScheduler.cs`
- Test: `tests/SaveLife.Tests/ReminderSchedulerTests.cs`

**Approach:**
- 纯逻辑核心：给定 `now`、`AppConfig`、`IsWorkday(now.Date)`、暂停状态，计算 `nextFireAt`。规则：仅在"工作日且时段内且未暂停且列表非空"时产生触发点。
- 首触发：进入可触发状态后等待一个完整间隔再触发首条（不在时段开始的瞬间弹）——与 origin 假设一致。
- 时段结束/非工作日：下一个触发点越过当日时段则跳到**下一个工作日**的"时段开始 + 间隔"（同一天、不跨零点）。
- 不补发：设备睡眠/时钟跳跃导致的"错过"只补触发**至多一次**（发出当前项后立即重算下一个），不批量补发历史点数（Covers AE4）。
- 触发时序：到点 → 取 `Items[CurrentIndex]` 发出事件 → `CurrentIndex=(CurrentIndex+1) % Items.Count` 并持久化到 state → 重算下一个时刻并设单次定时器。
- 依赖注入时钟与定时器抽象（`Func<DateTime>` + 可替换的"设一个到点回调"），使时序可确定性测试。
- 暂停/继续、配置变更、跨入新工作日等事件触发"重算"。

**Execution note:** 以单元测试驱动纯逻辑（下一个触发点计算、轮换、暂停、非工作日跳过、错过只补一次），确保不依赖真实时间与真实定时器。

**Test scenarios:**
- Happy path: 工作日 10:00 处于时段内、间隔 45 分 → 下一次触发 10:45；再下一次 11:30（Covers AE1）。
- Happy path: 轮换——发出后 `CurrentIndex` 前移，到末尾回绕到 0（Covers R2）。
- Edge case: 当前时间早于时段开始 → 下一触发点为"时段开始 + 间隔"（首触发等一个间隔）。
- Edge case: 当前时间晚于时段结束 → 跳到下一个"工作日"的时段开始 + 间隔。
- Edge case: 当天是非工作日 → 不触发，直接排到下一个工作日（Covers AE2/AE3 的上层行为）。
- Edge case: 暂停状态 → 不排触发；恢复后重新计算。
- Edge case: `Items` 为空 → 不产生触发点。
- Error/Edge: 模拟时钟从 10:00 跳到 11:30（错过若干点）→ 最多补触发一次后按新时刻重算，不补发多个（Covers AE4）。
- Edge case: 时段短于间隔（如 09:00–09:30、间隔 60 分，且首触发需等一个间隔）→ 当日不额外触发（Covers AE6）。

**Verification:**
- 单元测试在注入的确定性时钟/定时器抽象下全绿；覆盖首触发、回绕、非工作日跳过、暂停、错过补一次、时段过短等分支。

---

### U5. 提醒动作执行（弹窗卡片 + 浏览器打开）

**Goal:** 实现动作执行层：`OpenUrl` 用默认浏览器打开网页/本地文件；`Popup` 弹出固定样式、置顶且不抢焦点的卡片，支持手动关闭、可选自动关闭与可开关提示音。

**Requirements:** R5, R6, R7, R8

**Dependencies:** U2（使用 `ReminderItem`/`ReminderAction`）, U1（宿主）

**Files:**
- Create: `src/SaveLife/UI/PopupForm.cs`（固定样式卡片窗口）
- Create: `src/SaveLife/Services/ActionDispatcher.cs`（按动作类型分发）
- Test: none（UI/系统集成，手动验证）

**Approach:**
- `ActionDispatcher.Dispatch(item)`：`OpenUrl` → `Process.Start(new ProcessStartInfo(item.TargetUrl){ UseShellExecute = true })`（同时支持 http/https 与本地文件/`.html` 路径）；`Popup` → 构造并 `Show` 一个 `PopupForm`，传入文案与显示选项（自动关闭秒数、提示音开关）。
- `PopupForm` 约束：`FormBorderStyle=None`、`ShowInTaskbar=false`、`TopMost=true`；重写 `ShowWithoutActivation => true`，`CreateParams` 追加 `WS_EX_NOACTIVATE` 与 `WS_EX_TOOLWINDOW`，确保置顶但不抢焦点；定位到主显示器工作区右下角并留边距。
- 固定视觉：深色卡片、内边距、文案标签、关闭按钮；可选 `Timer` 自动关闭（N 秒，默认关闭手动模式）；可选 `SystemSounds` 轻提示。
- 提示音与自动关闭的默认值与开关来自配置（R8），v1 只需可开关，不做音频自定义。
- 打开 URL 失败（如非法地址）时静默记录，不崩溃主进程。

**Test scenarios:**
- Test expectation: none -- 卡片视觉、置顶/不抢焦点、定位、自动关闭与提示音均为 WinForms/系统行为，靠手动验证。

**Verification（手动）：**
- `Popup` 项触发后右下角浮出卡片、保持置顶、**不夺走当前窗口焦点**；点关闭消失；开启自动关闭时 N 秒后自动消失；开启提示音时有轻响。
- `OpenUrl` 项用默认浏览器正确打开网页与本地 `.html` 路径（Covers AE5）。

---

### U6. 设置窗口

**Goal:** 实现设置窗口，可视化编辑固定间隔、每日工作时段起止、提醒列表（增删改排序与校验）与开机自启开关，保存后驱动调度按新配置生效。

**Requirements:** R11, R15（自启开关）, R12（保存持久化）

**Dependencies:** U1, U2

**Files:**
- Create: `src/SaveLife/UI/SettingsForm.cs`（设置窗口）
- Modify: `src/SaveLife/Tray/TrayApplicationContext.cs`（"设置"菜单项打开本窗口）
- Test: none（UI）；数据合法性校验尽量下沉到可测单元（如 `AppConfig` 的校验方法），复用 U2 测试

**Approach:**
- `SettingsForm`：分组编辑——间隔（分钟）、时段起止（`HH:mm`）、提醒列表（增删、上下移排序、每项选择动作类型并按需填地址）；保存前校验：`start<end`，`OpenUrl` 项地址非空、`Popup` 项地址可为空。
- 保存走 `ConfigStore.SaveConfig`，并向外抛"配置已变更"事件/回调，供接线层（U7）触发调度重算。
- 自启开关放在设置窗口，调用 `StartupRegistrar` 读写 Run 键。

**Patterns to follow:**
- WinForms 对话框式设置窗口（`Form` + 控件事件 + 保存校验）。

**Test scenarios:**
- Test expectation: none -- 设置窗口交互为 UI，靠手动验证；其校验规则应下沉到可测单元并复用 U2 覆盖。
- Happy path（若下沉校验到模型）：`start>=end` 的时段判为非法；`OpenUrl` 项地址为空判为非法；`Popup` 项地址可为空。

**Verification（手动）：**
- 打开设置可增删改排序提醒项、修改间隔与时段并保存；重启后配置保留（Covers R12）。
- 非法时段/空地址被拦截提示；自启开关切换后 Run 键相应增删（Covers R15）。

---

### U7. 整体接线与打包发布

**Goal:** 把调度引擎、动作执行、配置、托盘菜单、开机自启整合为完整可运行程序，并产出免安装单文件发布。

**Requirements:** R1–R15 的端到端接线，R16（免安装单文件），R17（低占用）

**Dependencies:** U4, U5, U6（并间接依赖 U1/U2/U3）

**Files:**
- Modify: `src/SaveLife/Tray/TrayApplicationContext.cs`（接线：订阅调度触发→`ActionDispatcher`；暂停/继续切换状态并重算；启动流程加载配置/状态 → 后台尝试获取当年节假日 → 计算初始调度 → 进入托盘消息循环；监听 U6 的配置变更事件触发重算）
- Modify: `src/SaveLife/Program.cs`（首次运行确保 `%APPDATA%\SaveLife\` 目录、必要时引导开启自启）
- Modify: `src/SaveLife/SaveLife.csproj`（发布属性：`RuntimeIdentifier=win-x64`、`SelfContained=true`、`PublishSingleFile=true`）
- Test: none（系统集成/胶水，端到端手动验证）

**Approach:**
- 启动顺序固定为：单实例守护 → 加载 `config.json`/`state.json` → 当年节假日缓存缺失则后台获取（不阻塞 UI）→ 计算初始调度 → 托盘消息循环。调度触发事件回调 `ActionDispatcher.Dispatch`。
- 暂停/继续与配置变更都触发"重算下一个触发时刻"。
- 发布方向性命令：自包含单文件 `win-x64`，产物为单个 exe 并嵌入 `app.ico`；不开启激进裁剪（WinForms 裁剪支持有限）。
- 发布前实测空闲 CPU 与常驻内存，校准 R17 软目标。

**Test scenarios:**
- Test expectation: none -- 接线与打包为系统集成，靠端到端手动验证。
- Integration（手动）：配置一个 1 分钟间隔、含"弹窗"与"打开网页"两项，运行后按序触发并轮换；暂停后不再触发、继续后恢复。

**Verification（手动，端到端）：**
- 完整运行一整天工作时段内按间隔轮换触发（Covers R1/R2/R6）。
- 暂停/继续、设置修改保存后即时生效；跨工作日与非工作日行为正确（Covers R9/R10 的集成表现）。
- `dotnet publish` 产出单个 exe，在未安装 .NET 的环境双击可运行（Covers R16）。

---

## System-Wide Impact

- **Interaction graph:** 托盘上下文装配调度器与分发器；调度器依赖配置、节假日服务与时钟；设置窗口（U6）与自启改变配置/系统状态后触发调度重算。所有跨层交互在 U7 接线处汇聚。
- **Error propagation:** 网络获取失败 → 节假日服务内部退化为缓存/周一至周五，不冒泡到 UI；打开 URL 失败 → 分发器静默记录；配置损坏 → `ConfigStore` 回退默认。主进程在任何数据异常下都不崩溃。
- **State lifecycle risks:** `config.json` 与 `state.json` 分离降低写冲突；写采用原子替换避免半写损坏；轮换指针在列表长度变化时夹取，避免越界。
- **API surface parity:** 无对外 API；唯一外部契约是 holiday-cn 的 JSON 结构，解析需对字段缺失/格式变化容错。
- **Integration coverage:** 单测覆盖纯逻辑（U2/U3/U4）；"到点→动作→轮换持久化"的端到端链路由 U7 接线 + 手动验证保证。
- **Unchanged invariants:** 用户配置结构稳定（枚举字符串化、`HH:mm` 时段），确保跨版本可读。

---

## Risks & Dependencies

| Risk | Mitigation |
|------|------------|
| holiday-cn 接口不可用或格式变更 | 按年缓存 + 离线退化为周一~周五 + 解析容错（字段缺失不崩溃）+ jsDelivr/raw 双 URL 回退 |
| 置顶卡片在个别全屏/游戏场景仍可能被抢焦点或压在下方 | 使用 `WS_EX_NOACTIVATE` + `ShowWithoutActivation` + `TopMost`，发布前在目标环境手测 |
| 自包含单文件体积偏大（约 60–150MB） | 接受（仅占磁盘，不影响运行内存）；不开启易出问题的裁剪 |
| 触发时序跨睡眠/时钟跳跃处理不当 | 单测模拟时钟跳跃，保证"错过只补一次"；重算而非补发历史点 |
| 资源占用与"低占用"目标不符 | 单次定时器替代轮询；发布构建后在目标机实测内存/空闲 CPU 并校准 |
| 本地文件路径当 URL 打开失败 | `UseShellExecute=true`；分发器对异常静默记录，不崩溃 |

依赖：.NET 10 SDK（开发机，已装 10.0.405）；holiday-cn 公开数据源（运行时按年访问）。

---

## Documentation / Operational Notes

- 仓库根建议补一个简短 `README`：构建（`dotnet build`）、运行（`dotnet run --project src/SaveLife`）、发布（`dotnet publish ...`）三条命令与配置文件位置说明（实现阶段补充，不在本计划强制）。
- 配置与缓存位置：`%APPDATA%\SaveLife\`（`config.json`、`state.json`、`holidays\{year}.json`）。
- 首次运行会尝试联网获取当年节假日数据；无网络时自动退化，不阻断使用。

---

## Sources & References

- **Origin document:** [.ai-raw/brainstorms/2026-12-24-windows-workday-reminder-requirements.md](.ai-raw/brainstorms/2026-12-24-windows-workday-reminder-requirements.md)
- 节假日数据源：`holiday-cn`（NateScarlet，MIT）— https://github.com/NateScarlet/holiday-cn ，CDN `https://cdn.jsdelivr.net/gh/NateScarlet/holiday-cn@master/{year}.json`
- .NET 下载：https://dotnet.microsoft.com/download
- 相关代码：无（绿色项目）
