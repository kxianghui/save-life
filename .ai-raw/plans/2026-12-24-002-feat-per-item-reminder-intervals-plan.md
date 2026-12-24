---
title: feat: 每条提醒独立节奏改造
type: feat
status: active
date: 2026-12-24
origin: .ai-raw/brainstorms/2026-12-24-per-item-reminder-intervals-requirements.md
---

# 每条提醒独立节奏改造

## Summary

把“全局单一间隔 + 按顺序轮换”的提醒机制改造为**每条提醒带自己的间隔、各自独立计时、可同时到点**。稳态下每条按自身间隔在工作时段内重复；仅在“运行 ∧ 工作日 ∧ 时段内 ∧ 未暂停”时触发；错过（休眠 / 关闭 / 暂停 / 时段外 / 非工作日）一律丢弃、不补发。工作日判定、全局工作时段、全局暂停、弹窗样式保持不变。

## Problem Frame

现机制所有条目共用一个固定间隔并轮流触发，无法表达“这条每 30 分钟、那条每 2 小时”的诉求（原需求将其列为范围外）。用户实际使用后确认这是核心偏差，需要每条独立节奏。

## Key Technical Decisions

- **稳态用“每工作日从时段起点按其自身间隔的整数倍”的网格计算每条的下次触发**，等价于“约每 N 分钟一次”，且天然满足“绝不补发 + 不漂移”：计算只返回严格晚于当前时刻的网格点，睡眠 / 关闭跨过的点被自然跳过。（see origin: `.ai-raw/brainstorms/2026-12-24-per-item-reminder-intervals-requirements.md` Key Decisions）
- **单定时器 + 每条网格求最早**：调度器为所有条目分别算下次网格点，取最小值上单一 `System.Threading.Timer`；到点时把“与该最早值并列”的所有条目一起触发（实现同时到点）。避免每条一个 Timer 的资源开销。
- **迟到丢弃阈值**：到点若因休眠等原因迟到达到或超过一个最小间隔，视为错过、不补发，直接重算下一个网格点。
- **旧全局间隔字段仅作迁移来源**：加载旧配置时为缺失间隔的条目提供初值；界面不再暴露。

## Requirements Trace

- R1, R2, R6 → U2（每条独立网格、并列同触发、不漂移）
- R3, R4 → U2（仅可触发时刻触发；迟到丢弃不补发）
- R5 → U2、U3（启动 / 新增后从“间隔”后首触发；新增条目间隔默认值）
- R7, R8, R9 → U2（复用既有工作日 / 时段 / 暂停 / 弹窗，不改）
- R10 → U1（逐条间隔校验）
- R11 → U1（旧配置迁移）
- R12 → U3（移除全局间隔控件，条目内编辑）
- AE1–AE7 → U4 测试场景

---

## Implementation Units

### U1. 模型与校验改造

**Goal:** 让每条提醒携带自己的间隔，并保证加载旧配置时平滑迁移、保存时逐条校验。

**Requirements:** R10, R11

**Dependencies:** 无

**Files:**
- `src/SaveLife/Models/ReminderItem.cs`（修改）
- `src/SaveLife/Models/AppConfig.cs`（修改）
- `src/SaveLife/Services/ConfigStore.cs`（修改）
- `tests/SaveLife.Tests/ConfigStoreTests.cs`（修改）

**Approach:**
- `ReminderItem` 增加 `int IntervalMinutes`，默认 `0` 作为“未设置”哨兵；新增 `string Id`（默认新 Guid，供调度器在同一次运行内标识条目，避免编辑 / 重排错配）。
- `AppConfig.TryValidate`：移除单一 `IntervalMinutes` 的“小于时段长度”全局断��，改为**对每条**校验 `IntervalMinutes > 0` 且 `< 时段长度`；保留文案非空、OpenUrl 需地址的逐条校验。
- `ConfigStore.LoadConfig`：反序列化后做**迁移归一**——任一条目 `IntervalMinutes <= 0` 时，用旧 `AppConfig.IntervalMinutes`（>0 时）否则 45 填充；`Items` 为 null 仍归一为空列表。旧字段 `AppConfig.IntervalMinutes` 保留仅作迁移来源。
- `AppConfig.IntervalMinutes` 保留默认 45（迁移 / 新条目默认来源），不再参与调度。

**Patterns to follow:** 现有 `AppConfig.TryValidate` 结构与 `ConfigStore.LoadConfig` 的归一化写法；`ConfigStoreTests` 既有用例命名风格。

**Test scenarios:**
- 保存含不同间隔的条目后加载，间隔逐条保留（round-trip）。
- `TryValidate`：某条间隔为 0 或负 → 拒绝；某条间隔 ≥ 时段长度 → 拒绝；全部合法 → 通过。
- 迁移：构造只含旧 `IntervalMinutes=30`、条目无 `IntervalMinutes` 的 JSON → 加载后每条间隔为 30；`IntervalMinutes` 缺省 → 每条为 45。
- `Items:null` 仍归一为空列表（既有用例保持通过）。

**Verification:** 上述场景单测通过；`dotnet build` 无警告。

---

### U2. 调度器改为“每条独立网格 + 并列同触发 + 迟到丢弃”

**Goal:** 用单一定时器驱动每条各自的网格，取最早者触发；并列者同时触发；迟到超过一个最小间隔则丢弃不补发。

**Requirements:** R1, R2, R3, R4, R5, R6, R7, R8, R9

**Dependencies:** U1

**Files:**
- `src/SaveLife/Services/ReminderScheduler.cs`（修改）
- `src/SaveLife/Tray/TrayApplicationContext.cs`（如接口不变则仅确认；`ReminderDue` 仍逐条回调）
- `tests/SaveLife.Tests/ReminderSchedulerTests.cs`（修改 + 新增）

**Approach:**
- 用纯函数 `ComputeNextFire(DateTime now, int intervalMinutes, TimeOnly start, TimeOnly end, Func<DateOnly,bool> isWorkday)`：对每个工作日、`时段起点 + k*间隔`（k≥1、< 时段终点）取严格晚于 `now` 的最早点；最多向后看 400 天。等价于现有网格逻辑，但间隔改为按条目传入。
- `ScheduleNext`：快照当前条目；分别计算每条的下次网格点，取**最小到期时刻**与“并列该时刻的条目集合”，上单一 Timer（仍然 `Min(到期-now, 12h)`）。无条目 / 暂停 / 时段非法 → 不排期。
- `OnTick`：`now >= 到期` 时——仅当 `IsFireableMoment(now)`（工作日 ∧ 时段内 ∧ 未暂停）且 `now - 到期 < 最小间隔` 才触发；否则视为错过、丢弃。触发时对并列集合逐条 `ReminderDue`，随后 `StateChanged` 一次，再 `ScheduleNext`。触发逻辑不在持锁下调用外部回调（沿用现有“先算后回调”结构）。
- 移除 `AppState.CurrentIndex` 轮换指针语义（改为不参与调度；字段可保留以免破坏旧 state.json，忽略即可）；`Paused` 继续由 `AppState` 承担。`ReminderDue` / `StateChanged` 事件签名不变，托盘侧装配基本不动。
- 保留 `MaxSleep=12h` 定期重算，睡眠唤醒后靠“迟到丢弃”逻辑不补发。

**Patterns to follow:** 现有 `ReminderScheduler` 的 `_gate` 加锁、`ScheduleNext`/`OnTick`/`IsFireableMoment` 结构与“锁内计算、锁外回调”、`MaxSleep` 上限。

**Test scenarios:**
- 独立间隔：A 间隔 30、B 间隔 120，`now=某工作日 09:00` → A 下次 09:30、B 下次 11:00（`ComputeNextFire` 分别验证）。
- 并列同触发：A、B 间隔都为 60、起点 09:00 → 二者下次都 10:00（判定并列集合含两条）。
- 时段外 / 非工作日：`isWorkday` 对当天返回 false → 下次落到下一工作日；`now` 在时段后 → 次网格点落到下一工作日。
- 迟到丢弃（Covers AE2/AE3）：设到期 10:30、最小间隔 30，tick 于 11:00（迟到=30≥间隔）→ 不触发；tick 于 10:31（迟到<间隔）→ 触发一次。
- 暂停：`Paused=true` → 不排期；解除后从当前时刻下一网格点续。
- 启动 / 新增（Covers R5/AE5）：`Start` 于 09:10、间隔 45 → 下次 09:45；新增条目从其插入时刻起算下一网格点。
- 不补发风暴：同一 late tick 只触发一次（并列集合各一次），不批量补多个历史点。
- 空列表 / 非法时段 → 不排期，不崩溃。

**Verification:** 上述单测通过；调度器不再引用轮换指针。

---

### U3. 设置界面：移除全局间隔，条目内编辑

**Goal:** 让用户在“新增 / 编辑条目”对话框里逐条设置间隔；主设置界面不再有全局间隔控件。

**Requirements:** R12, R5

**Dependencies:** U1

**Files:**
- `src/SaveLife/UI/SettingsForm.cs`（修改）
- `tests/SaveLife.Tests/ConfigStoreTests.cs`（如涉及默认值断言）

**Approach:**
- 移除“基本设置”分组里的“提醒间隔（分钟）”`NumericUpDown` 及其标签、以及保存时对全局间隔的读取。
- `ItemEditorForm` 增加“间隔（分钟）”`NumericUpDown`（1–600，默认 45 或沿用被编辑条目的值），`Result` 填回 `IntervalMinutes`；`Clone` 一并复制 `Id` 与 `IntervalMinutes`。
- 列表视图可考虑增加“间隔”列（展示每条分钟数）——低成本增强，便于核对；若列为实现期小调整，按需加。
- `Save()` 组装的 `AppConfig` 不再设全局 `IntervalMinutes` 为界面上不存在的控件值；保留字段默认即可（迁移来源）。

**Patterns to follow:** 现有 `ItemEditorForm` 控件布局与 `NumericUpDown` 用法、`Clone` 辅助方法、`MakeLabel` 等。

**Test scenarios:** 主要靠手动 / 冒烟；核心校验逻辑在 U1/U4 覆盖。`Test expectation: none -- 纯 UI 布局改动，行为由 U1 校验与 U4 调度测试覆盖`。

**Verification:** 打开设置不再有全局间隔控件；新增条目可填间隔；保存后配置文件里每条含各自间隔。

---

### U4. 测试更新与补充

**Goal:** 让测试套件覆盖新模型、逐条校验、迁移、独立调度与丢弃语义。

**Requirements:** R1–R11（测试佐证）；Covers AE1–AE7

**Dependencies:** U1, U2

**Files:**
- `tests/SaveLife.Tests/ConfigStoreTests.cs`（修改）
- `tests/SaveLife.Tests/ReminderSchedulerTests.cs`（修改 + 新增）

**Approach:**
- 修正既有用例：凡是构造 `ReminderItem`/`AppConfig` 的，补齐 `IntervalMinutes`；移除对旧“全局间隔”语义的断言，改为逐条断言。
- 新增 `ComputeNextFire` 的独立 / 并列 / 跨日 / 时段外 / 迟到阈值场景（见 U2 测试场景）。
- 新增迁移用例（见 U1）。

**Patterns to follow:** 现有 `[Fact]` / `[Theory]`、`FakeFetcher`、注入 `Func<DateTime>` 时钟与 `Func<DateOnly,bool>` 工作日的做法。

**Test scenarios:** 即 U1、U2 所列全部场景；确保 34 条既有测试全部迁移后仍绿，并新增上述用例。

**Verification:** `dotnet test` 全绿。

---

### U5. 构建、测试与冒烟验证

**Goal:** 确认整体无回归、可运行。

**Requirements:** Success Criteria

**Dependencies:** U1–U4

**Files:** 无源码改动（仅验证）

**Approach:**
- `dotnet build`（Debug 与 Release）零警告零错误。
- `dotnet test` 全绿。
- 启动 `SaveLife.exe` 冒烟：进程常驻、托盘出现；手动核对不再有全局间隔控件。

**Test expectation: none -- 验证性单元，产出为命令结果与人工冒烟结论**。

**Verification:** 构建 0/0、测试全绿、冒烟进程存活后清理。

---

## Risks

- **行为语义**：用户曾选“从上次触发滚动”，本计划实现为“每工作日时段网格”。稳态触发时刻一致，但“中午新增条目”时网格会吸附到整点而非“当前+间隔”。已在 Key Decisions 记录，验收时向用户说明并可微调。
- **状态兼容**：旧 `state.json` 的 `CurrentIndex` 语义废弃；实现需保证读取旧文件不报错（忽略该字段）。
- **并发**：配置在设置保存时整体替换，调度器需沿用“锁内快照 + 锁外回调”，避免读到半更新列表。

## Scope Boundaries

- 不做：每条的独立工作时段 / 独立弹窗样式 / 独立暂停（仍全局）。
- 不做：指定时刻调度、跨重启保持进度、随机抖动、权重 / 优先级、条目依赖。
- 不做：为调度器引入可替换 Timer 抽象以做状态机级单测（沿用现有“纯函数 + 集成冒烟”策略；OCR 评审 [8] 仍作为后续可选增强）。

## Deferred to Follow-Up Work

- 调度器计时器可测化重构（注入可替换调度抽象），以便对 `Start`/`SetPaused`/tick 做状态机级单测。
- 列表视图“间隔”列等低成本 UI 增强（实现期视情况顺带）。
