---
title: feat: 新增定点提醒（每日固定时刻，不受工作时段限制）
type: feat
status: completed
date: 2026-12-28
---

# 新增定点提醒（每日固定时刻，不受工作时段限制）

## Summary

在现有“间隔提醒”之外，为每条提醒新增一种独立的“定点提醒”触发方式：用户可为一条提醒指定每日固定时刻（如 `08:30`），到点即触发，且**不受每日工作时段限制**。间隔提醒的既有行为（工作日 + 工作时段内按各自间隔网格触发、不补发）完全保持不变。两种触发方式在同一条目中二选一，共用文案、动作类型（弹窗/网页）、地址、启停、全局弹窗设置与全局暂停。界面沿用当前 Toolbox/Sage 自然配色与圆角风格，不新增视觉体系。

---

## Problem Frame

当前 Save Life 只支持“间隔提醒”：在工作日工作时段内按每条各自的间隔重复触发。用户希望补上“每天某个固定时刻提醒一次”的能力（例如每天早上 8 点半提醒），这类提醒往往位于工作时段之外，因此不应再受工作时段约束。现有调度器把“工作日 + 工作时段”作为全局硬门槛，模型里也没有“触发方式”概念，需要在不破坏间隔提醒语义的前提下引入第二类调度。

---

## Assumptions

*该计划从用户请求直接进入（无上游 brainstorm，LFG pipeline 模式）。以下为计划期做出的推断性取舍，实现与验收以这些为准：*

- **A1 · 定点提醒“每天”触发，同时不受工作日与工作时段限制**：用户示例为“每天早上 8 点半”，且明确“不受工作时间范围限制”。将“工作时间范围”理解为整体工作时段约束（含工作日/节假日与每日起止时段）。定点提醒在**每个自然日**的指定时刻触发。若需恢复“仅工作日”语义，属后续增强。
- **A2 · 全局暂停仍对定点提醒生效**：暂停是用户显式停止所有提醒的全局开关，定点提醒同样遵守；仅“工作日/工作时段”这两个自动约束被定点提醒绕过。
- **A3 · 错过不补发**：程序未运行、休眠、卡顿导致迟到超过既有容忍值（10 秒）时，定点提醒与间隔提醒一样视为错过、丢弃，不在唤醒后补弹。
- **A4 · 每条定点提醒仅设一个每日时刻**：要多个时刻就建多条；不引入“一天多个时刻 / 按周几选择 / 一次性日期”。
- **A5 · 触发方式与动作类型正交**：间隔/定点是“何时触发”，弹窗/打开网页是“触发后做什么”，两者独立组合。

---

## Requirements

- R1. 每条提醒新增“触发方式”维度，取值二选一：`间隔`（既有行为）或 `定点`（每日固定时刻）。旧配置缺省视为 `间隔`，行为不突变。
- R2. 定点提醒在**每个自然日**的指定 `HH:mm` 时刻触发，不受工作日/节假日与每日工作时段限制（Covers A1）。
- R3. 定点提醒仍遵守全局暂停；暂停时不触发，解除后按下一时刻续（Covers A2）。
- R4. 定点提醒错过即丢弃、不补发，与既有“迟到超容忍即丢弃”语义一致（Covers A3）。
- R5. 间隔提醒的全部既有语义（工作日 + 时段内、各自间隔网格、并列同触发、不漂移、不补发）保持不变。
- R6. 多条提醒（含间隔与定点混合）由同一个定时器按“最早到期”统一调度；同一时刻到点的多条一起触发。
- R7. 保存校验：定点条目必须给出合法的 `HH:mm` 时刻；间隔条目仍要求间隔 > 0 且小于工作时段长度；文案非空且不超上限、打开网页需地址等既有逐条校验对两类都保留。
- R8. 设置界面（沿用当前样式设计）能选择触发方式、填写固定时刻，并在列表行上清晰区分定点与间隔。
- R9. 配置读写兼容：新字段可持久化往返；加载旧配置不报错且默认按间隔处理。
- R10. 构建 0 警告 0 错误、测试全绿。

---

## Scope Boundaries

- 不做：定点提醒的“仅工作日/指定星期几/指定日期一次性/一天多个时刻”规则（A1、A4，列为后续增强）。
- 不做：为定点提醒单独设定弹窗样式或单独的暂停开关（沿用全局）。
- 不做：为间隔提醒与定点提醒引入独立的时间窗（工作时段仍只作用于间隔提醒）。
- 不做：调度器可替换计时器/状态机级单测重构（沿用既有“纯函数 + 现有用例”策略）。

### Deferred to Follow-Up Work

- 定点提醒的“工作日限定 / 星期选择 / 一天多时刻 / 一次性日期”扩展：后续迭代（若用户需要，可在此基础上扩展 `ReminderItem` 的定点规则）。
- 调度器计时器可测化重构（延续 `2026-12-24-002` 计划的既有 deferral）：独立后续工作。

---

## Context & Research

### Relevant Code and Patterns

- `src/SaveLife/Models/ReminderItem.cs`：条目模型（`Text`/`Action`/`TargetUrl`/`IntervalMinutes`/`Enabled`/`RequireConfirm`），需扩展触发方式与定点时刻。
- `src/SaveLife/Models/AppConfig.cs`：`TryValidate` 当前对每条强制校验 `IntervalMinutes`，并有 `TryParseWindow`（已支持 `HH:mm`/`H:mm` 解析），定点时刻解析可复用其思路。
- `src/SaveLife/Services/ReminderScheduler.cs`：单定时器调度、`ComputeEarliestFire` 取最早、`ComputeNextFire` 单条网格、`IsFireableMoment`（暂停/工作日/时段）、`IsDueAt`（网格点判定）、`LateTolerance=10s`、`MaxSleep=12h`、锁内计算锁外回调。
- `src/SaveLife/Services/ConfigStore.cs`：`LoadConfig` 归一化与旧配置迁移（当前会为每条 `IntervalMinutes<=0` 回填）。需避免给定点条目强填间隔语义。
- `src/SaveLife/UI/ReminderRowVm.cs`：列表行展示（`IntervalText` 目前固定为 `每 N 分钟`），需按触发方式显示。
- `src/SaveLife/UI/SettingsWindow.xaml` 与 `.xaml.cs`：设置主窗 + 编辑弹框；既有“动作类型”分段选择（`Segmented`/`SegThumb`/`SegmentButton`）、`IntervalBox` 滚轮间隔输入、`InputBox`/`TimePillBox` 样式、`CloneItem`、保存校验与 `CloseModal`。
- `src/SaveLife/Themes/Tokens.xaml`、`Controls.xaml`、`Icons.xaml`：Sage 自然配色、圆角 Token、`SegBack`/`AccentSoft`/`SandSoft` 等；可复用既有分段/输入样式。
- `design/settings-edit.html`：编辑弹框样式稿；本次新增控件沿用其 token 与层级。
- `src/SaveLife/Tray/TrayController.cs`：`GetStatusLine` 依赖 `ComputeEarliestFire`，混合调度后自动受益（无需改）。

### Institutional Learnings

- 无 `.ai-wiki/` 知识库内容。

---

## Key Technical Decisions

- **以显式枚举区分触发方式**：新增 `ReminderScheduleKind { Interval, FixedTime }`，`ReminderItem.ScheduleKind` 默认 `Interval`（枚举 0 值即旧配置缺省值），并新增 `string? TimeOfDay`（`HH:mm`）。相比“用 `IntervalMinutes<=0` 隐含表示定点”的做法，显式枚举更清楚、校验分支更直接、旧配置迁移零成本。
- **定点下次触发是纯日历函数**：`ComputeNextFixedFire(now, timeOfDay)` = 今天该时刻若晚于 `now` 则今天，否则明天；不查 `isWorkday`、不查工作时段。与间隔的 `ComputeNextFire` 并列，由 `ComputeEarliestFire` 对每条按触发方式分别求最早并取最小。
- **到点判定按类型分流**：`OnTick` 中先做全局门（未暂停 ∧ 迟到在容忍内），再对每条：间隔条目沿用 `IsFireableMoment(now)` + `IsDueAt(interval, scheduledFor)`；定点条目仅要求 `scheduledFor` 的时分等于其 `TimeOfDay`（不再要求工作日/时段）。
- **校验按类型分流**：`AppConfig.TryValidate` 仅对 `Interval` 条目保留“间隔 > 0 且 < 时段长度”；对 `FixedTime` 条目校验 `TimeOfDay` 可解析为 `HH:mm`。文案/地址等通用校验保留。
- **迁移不改造定点条目**：`ConfigStore.LoadConfig` 只对 `Interval` 条目回填 `IntervalMinutes`，定点条目不再被强行写入间隔。
- **界面复用既有样式与分段语言**：编辑弹框新增“触发方式”分段（间隔/定点），沿用 `SegBack` 轨道 + `AccentSoft` 选中块 + `SegmentButton`；下方按类型切换“间隔输入”或“时刻输入”。为控制弹框高度不超出 520×600 窗口，新分段采用**标签行内紧凑布局**（标签左、分段右），并轻微收紧相关间距；列表行“提醒间隔胶囊”文案按类型显示 `每 N 分钟` 或 `每天 HH:mm`。
- **定点输入控件**：时刻输入复用既有 `InputBox` 样式（宽 120、居中、`MaxLength=5`），格式提示 `HH:mm`；解析复用/抽取统一的 `HH:mm` 解析函数。

### High-Level Technical Design（方向性指引，非实现规范）

```
每条 ReminderItem
   ├─ ScheduleKind = Interval  ──► ComputeNextFire(now, IntervalMinutes, window, isWorkday)   （工作日+时段网格）
   │                             到点：IsFireableMoment(now) ∧ IsDueAt(interval, scheduledFor)
   └─ ScheduleKind = FixedTime ──► ComputeNextFixedFire(now, TimeOfDay)                        （每日日历时刻，忽略工作日/时段）
                                 到点：scheduledFor 的 HH:mm == TimeOfDay
ComputeEarliestFire(now, cfg, isWorkday, paused) = min(各启用条目按上表求得的下次时刻)
OnTick: 若 !Paused ∧ (now - scheduledFor) <= LateTolerance → 收集所有“到期”条目一起触发
```

---

## Implementation Units

### U1. 数据模型与校验（触发方式 + 定点时刻）

**Goal:** 让每条提醒可表达“间隔 / 定点”两种触发方式并携带定点时刻，同时保证保存校验对两类正确分流、旧配置向后兼容。

**Requirements:** R1, R7, R9

**Dependencies:** 无

**Files:**
- Create: `src/SaveLife/Models/ReminderScheduleKind.cs`
- Modify: `src/SaveLife/Models/ReminderItem.cs`
- Modify: `src/SaveLife/Models/AppConfig.cs`
- Modify: `src/SaveLife/Services/ConfigStore.cs`
- Test: `tests/SaveLife.Tests/ConfigStoreTests.cs`

**Approach:**
- 新增枚举 `ReminderScheduleKind { Interval, FixedTime }`（`Interval` 为 0 值默认）。
- `ReminderItem` 增加 `ReminderScheduleKind ScheduleKind`（默认 `Interval`）与 `string? TimeOfDay`（`HH:mm`，仅定点使用）。
- `AppConfig`：抽取/提供一个 `HH:mm` 时刻解析入口（可让既有 `TryParseWindow` 复用同一逻辑，或新增等价静态方法供模型与调度器共用，避免重复解析代码）。
- `AppConfig.TryValidate`：
  - 仅当 `item.ScheduleKind == Interval` 时执行既有 `IntervalMinutes > 0` 与 `< 时段长度` 校验；
  - 当 `ScheduleKind == FixedTime` 时校验 `item.TimeOfDay` 必须可解析为 `HH:mm`（错误提示如“定点提醒的时刻格式必须为 HH:mm。”）；
  - 保留文案非空/长度、`OpenUrl` 需地址等通用校验。
- `ConfigStore.LoadConfig`：迁移回填间隔时仅处理 `ScheduleKind == Interval` 且 `IntervalMinutes <= 0` 的条目；`Items` 归一与 null 丢弃逻辑不变；定点条目不被强制写间隔。

**Patterns to follow:** 现有 `AppConfig.TryValidate` 的逐条校验结构与错误文案风格；`ConfigStoreTests` 的 round-trip / 迁移 / `[Theory]` 用例写法；`JsonStringEnumConverter` 已在 `ConfigStore.Options` 启用（枚举按字符串持久化，缺失字段回落默认 `Interval`）。

**Test scenarios:**
- Happy path：保存含一个 `Interval` 条目与一个 `FixedTime`（`TimeOfDay="08:30"`）条目的配置再加载，触发方式与时刻逐条保留（round-trip）。
- Edge case：`FixedTime` 条目的 `IntervalMinutes=0`、且时刻在工作时段之外（如 `08:30` 落在 09:00–18:00 之外）→ `TryValidate` 通过。
- Error path：`FixedTime` 条目 `TimeOfDay` 为 `"bad"`/空 → `TryValidate` 拒绝；改为 `"08:30"` 通过。
- Error path：`Interval` 条目保留既有规则——间隔 `0`/负值、或 `>= 时段长度` → 拒绝（既有用例保持通过）。
- Edge case：加载不含 `ScheduleKind` 字段的旧配置 JSON → 反序列化为 `Interval`，并按旧规则回填间隔（既有迁移用例保持通过）。
- Edge case：旧配置中某条显式 `ScheduleKind="FixedTime"` 但无 `IntervalMinutes` → 加载后不被迁移回填间隔，仍为定点。

**Verification:** 上述场景单测通过；`dotnet build` 无新增警告。

---

### U2. 调度器支持定点提醒（混合调度 + 分流到点判定）

**Goal:** 让单定时器调度同时服务间隔与定点两类条目：定点按每日固定时刻（忽略工作日/工作时段）参与“取最早”，到点时与同刻条目一起触发；间隔语义不变。

**Requirements:** R2, R3, R4, R5, R6

**Dependencies:** U1

**Files:**
- Modify: `src/SaveLife/Services/ReminderScheduler.cs`
- Test: `tests/SaveLife.Tests/ReminderSchedulerTests.cs`

**Approach:**
- 新增纯函数 `ComputeNextFixedFire(DateTime now, string timeOfDay)`：解析 `HH:mm`；候选=当天该时刻，若 `<= now` 则取次日该时刻；忽略 `isWorkday` 与工作时段；解析失败返回 null。
- `ComputeEarliestFire(now, cfg, isWorkday, paused)`：`paused` 或空列表仍返回 null；不再因“工作时段非法”整体短路——对每个启用条目按类型求下次时刻：`Interval` 需有效工作时段并用 `ComputeNextFire`，`FixedTime` 用 `ComputeNextFixedFire`；取最小。工作时段非法时仅跳过间隔条目、定点仍可排期。
- `OnTick`：保留 `now >= scheduledFor` 与 `now - scheduledFor <= LateTolerance` 门，以及“未暂停”门；随后对每条：`Interval` 沿用 `IsFireableMoment(now,cfg)` 与 `IsDueAt(interval, scheduledFor,cfg)`（工作日 + 时段 + 网格）；`FixedTime` 判定 `scheduledFor` 的 `HH:mm` 是否等于该条 `TimeOfDay`（不查工作日/时段）。到点条目收集后锁外逐条 `ReminderDue`、`StateChanged` 一次、再 `ScheduleNext`。
- 保持 `MaxSleep=12h`、`_gate` 加锁、锁内计算锁外回调、并列同触发、不补发等既有不变量。
- 无需改动 `TrayController`：`GetStatusLine` 通过 `ComputeEarliestFire` 自动反映定点下一次触发。

**Patterns to follow:** 现有 `ReminderScheduler` 的 `ComputeNextFire` / `ComputeEarliestFire` / `OnTick` / `IsFireableMoment` / `IsDueAt` 结构与纯函数可测风格。

**Test scenarios:**
- Happy path：定点 `08:30`，`now=某日 08:00` → 下次为当天 08:30；`now=某日 09:00` → 下次为次日 08:30。
- Happy path（Covers R2）：`isWorkday` 对当天返回 false、且 `08:30` 在工作时段 09:00–18:00 之外 → `ComputeNextFixedFire` 与 `ComputeEarliestFire` 仍给出当天/次日 08:30。
- Edge case：`TimeOfDay` 非法（`"bad"`/空）→ `ComputeNextFixedFire` 返回 null，不排该条期。
- Integration：配置同时含间隔条目（30 分）与定点条目（次日 08:30）→ `ComputeEarliestFire` 取两者中较早者；当两者同刻（如间隔条目的网格点恰为某固定时刻）→ 返回该共同时刻。
- Edge case：暂停时 `ComputeEarliestFire` 返回 null（定点不例外）。
- Edge case：工作时段非法但存在启用定点条目 → `ComputeEarliestFire` 仍返回定点下次时刻（间隔条目被跳过）。
- Regression：现有间隔网格 / 并列 / 跨日 / 非工作日跳过 / 迟到相关用例全部保持通过。

**Verification:** 上述单测通过；调度器对两类条目均能求出正确下次触发并保持不补发。

---

### U3. 设置界面：触发方式选择、定点时刻输入与列表展示

**Goal:** 在现有样式下让用户为每条提醒选择“间隔/定点”并填写固定时刻，列表行清晰区分两类；保存后写入新模型字段。

**Requirements:** R8, R9

**Dependencies:** U1

**Files:**
- Modify: `src/SaveLife/UI/ReminderRowVm.cs`
- Modify: `src/SaveLife/UI/SettingsWindow.xaml`
- Modify: `src/SaveLife/UI/SettingsWindow.xaml.cs`

**Approach:**
- `ReminderRowVm`：暴露 `IsFixed`（`ScheduleKind == FixedTime`）；将触发节奏展示属性按类型输出（`Interval` → `每 {N} 分钟`，`FixedTime` → `每天 {TimeOfDay}`），并同步更新 `ReminderRowTemplate` 绑定。
- 编辑弹框 XAML：
  - 新增“触发方式”标签行：左侧标签、右侧紧凑分段（`SegBack` 轨道 + `AccentSoft` 选中块 + 两个 `SegmentButton`：`间隔` / `定点`），高度约 30，静态切换（不必复刻动作分段的回弹动画，以降低对既有动画代码的侵入）。
  - 下方条件区：`间隔` 时显示既有 `IntervalBox` + `分钟`；`定点` 时显示时刻输入（复用 `InputBox` 样式，宽 120、`TextAlignment=Center`、`MaxLength=5`）+ 提示 `每天 HH:mm 提醒 · 不受工作时段限制`。把原“在工作时段内重复提醒 · 可用滚轮调节”提示移到间隔输入下方，避免标签行拥挤。
  - 适度收紧弹框内边距/间距，确保“动作=打开网页”等最坏组合下弹框不超出 600 高度窗口（实现期在 520×600 下目视核对）。
- `SettingsWindow.xaml.cs`：
  - `CloneItem` 复制 `ScheduleKind` 与 `TimeOfDay`。
  - `OpenModal` 依据条目类型初始化触发方式分段与时刻/间隔输入；`OnAddItemClick` 新建默认 `Interval`、间隔 45（保持既有默认）。
  - `OnModalSaveClick`：读取触发方式；`Interval` 时写 `IntervalMinutes` 并清空/忽略定点时刻；`FixedTime` 时解析时刻（合法则规范化为 `HH:mm`，非法 `ShowWarning` 并中止），并据此写入 `TimeOfDay`。
  - 新增分段切换与字段显隐事件处理（静态设置 `Grid.Column`/可见性/文字色），沿用既有 `_isWeb` 类似的布尔状态字段。

**Patterns to follow:** 既有“动作类型”分段选择（`Segmented`/`SegThumb`/`SegBack`/`SegmentButton`）、`SetUrlFieldVisible` 的显隐切换、`OpenModal`/`OnModalSaveClick`/`CloneItem` 结构、`InputBox`/`TimePillBox` 样式与 `Icons.xaml` 既有图标。

**Test scenarios:** `Test expectation: none -- 纯 UI 布局与交互接线；模型与校验逻辑由 U1、调度由 U2 的单测覆盖，界面在 U4 冒烟核对`。

**Verification:** 打开编辑弹框可切换“间隔/定点”；定点可填 `HH:mm` 并保存；列表行分别显示 `每 N 分钟` 与 `每天 HH:mm`；合法/非法时刻的保存行为符合 R7。

---

### U4. 构建、测试与冒烟验证

**Goal:** 确认整体可编译、既有与新增测试全绿、程序可运行且定点提醒行为符合预期。

**Requirements:** R5, R10

**Dependencies:** U1, U2, U3

**Files:** 无源码改动（仅验证）

**Approach:**
- `dotnet build`（Debug 与 Release）0 警告 0 错误；`dotnet test` 全绿（既有用例 + U1/U2 新增用例）。
- 启动 `SaveLife.exe` 冒烟：打开设置 → 添加一条“定点”提醒（如 `08:30`）保存 → 核对列表显示 `每天 08:30`；核对间隔提醒仍按既有方式展示与触发；确认编辑弹框在“打开网页”最坏组合下不超出窗口；退出并清理进程。

**Test expectation:** `Test expectation: none -- 验证性单元，产出为命令结果与人工冒烟结论`。

**Verification:** 构建 0/0、测试全绿、冒烟通过。

---

## System-Wide Impact

- **Interaction graph:** `AppConfig.TryValidate` 与 `ConfigStore.LoadConfig` 影响所有配置读写；`ReminderScheduler.ComputeEarliestFire` 被 `TrayController.GetStatusLine` 复用；`SettingsWindow` 的编辑弹框与 `ReminderRowVm` 影响设置界面展示。
- **Error propagation:** 定点时刻解析失败在保存校验阶段即阻断并提示；调度器中解析失败返回 null（跳过该条），不抛异常、不影响其他条目。
- **State lifecycle risks:** 沿用“锁内快照配置 + 锁外回调”；混合调度只改变“求最早”与“到点分流”，不引入新持久化状态；`AppState` 不变。
- **API surface parity:** `ComputeEarliestFire` 方法签名保持不变（内部支持两类条目），托盘状态行自动兼容。
- **Unchanged invariants:** 间隔提醒的工作日/工作时段/网格/并列/不补发、`MaxSleep=12h`、`LateTolerance=10s`、全局暂停、弹窗与动作分发、配置原子写与状态持久化均不变。

---

## Risks & Dependencies

| Risk | Mitigation |
|------|------------|
| 定点提醒绕过工作日可能不符部分用户预期（A1） | 在 Assumptions 明确记录；如后续需要“仅工作日/指定星期”，作为后续增强扩展定点规则 |
| 编辑弹框新增分段导致 520×600 内高度溢出（尤其“打开网页”+确认行） | 采用标签行内紧凑分段并收紧间距；U4 冒烟在窗口尺寸下核对 |
| 旧配置反序列化/迁移把定点条目误当间隔回填 | 迁移仅处理 `ScheduleKind==Interval` 条目；U1 增加“缺省字段回落 Interval”与“定点条目不被回填”用例 |
| 解析与校验逻辑在模型/调度器重复 | 抽取/复用统一 `HH:mm` 解析入口，避免两处分歧 |
| 改动触及既有动效代码带来回归 | 新分段采用静态切换，不修改动作类型分段的既有动画实现 |

---

## Open Questions

### Resolved During Planning

- 定点提醒是否受工作日/节假日限制？→ 否（A1，每日触发）。
- 是否受全局暂停影响？→ 是（A2）。
- 缺失/延迟触发是否补发？→ 否（A3）。
- 每条定点可设几个时刻？→ 一个（A4）。

### Deferred to Implementation

- 编辑弹框新分段的精确高度/间距取值与最坏组合是否恰好不溢出：实现期在 520×600 实测微调（方向已定：标签行内紧凑分段）。
- 复用 `TryParseWindow` 还是新增独立 `HH:mm` 解析函数：实现期按最简改动决定（对外行为一致）。

---

## Sources & References

- 相关代码：`src/SaveLife/Services/ReminderScheduler.cs`、`src/SaveLife/Models/ReminderItem.cs`、`src/SaveLife/Models/AppConfig.cs`、`src/SaveLife/Services/ConfigStore.cs`、`src/SaveLife/UI/SettingsWindow.xaml(.cs)`、`src/SaveLife/UI/ReminderRowVm.cs`
- 样式参考：`design/settings-edit.html`、`src/SaveLife/Themes/Tokens.xaml`、`src/SaveLife/Themes/Controls.xaml`
- 既有计划：`.ai-raw/plans/2026-12-24-002-feat-per-item-reminder-intervals-plan.md`
