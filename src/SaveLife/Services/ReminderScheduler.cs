using SaveLife.Models;
using Timer = System.Threading.Timer;

namespace SaveLife.Services;

/// <summary>
/// 调度引擎：每条提醒按自身间隔“在工作时段起点对齐的网格”上独立计时，
/// 取所有条目中最早的到点时刻上单一定时器；到点时并列到点的条目一起触发。
/// 仅在“程序运行 ∧ 工作日 ∧ 时段内 ∧ 未暂停”时触发；迟到达到或超过该条间隔视为错过、丢弃不补发。
/// </summary>
public sealed class ReminderScheduler : IDisposable
{
    // 单次定时最长睡 12 小时，之后醒来重算（应对睡眠唤醒后的时钟跳跃，丢弃错过的点而非补发）。
    private static readonly TimeSpan MaxSleep = TimeSpan.FromHours(12);

    // 准点容忍：正常到点时定时器仅毫秒级延迟；迟到超过该值说明期间程序无法通知（休眠/卡顿等），视为错过、整批丢弃。
    private static readonly TimeSpan LateTolerance = TimeSpan.FromSeconds(10);

    private readonly Func<DateTime> _clock;
    private readonly Func<DateOnly, bool> _isWorkday;
    private readonly object _gate = new();

    private Timer? _timer;
    private DateTime? _scheduledFor;
    private bool _started;

    public ReminderScheduler(AppConfig config, AppState state, Func<DateTime> clock, Func<DateOnly, bool> isWorkday)
    {
        Config = config;
        State = state;
        _clock = clock;
        _isWorkday = isWorkday;
    }

    public AppConfig Config { get; private set; }

    public AppState State { get; }

    /// <summary>某个条目到点应触发（在定时器线程上触发，订阅方需自行 marshal 到 UI 线程）。</summary>
    public event Action<ReminderItem>? ReminderDue;

    /// <summary>上次触发时刻变化，订阅方应持久化状态。</summary>
    public event Action? StateChanged;

    public void Start()
    {
        lock (_gate)
        {
            _started = true;
        }

        ScheduleNext();
    }

    public void Stop()
    {
        lock (_gate)
        {
            _started = false;
            _timer?.Change(Timeout.Infinite, Timeout.Infinite);
        }
    }

    /// <summary>应用新配置并重算（按新间隔重新求最早网格点）。</summary>
    public void UpdateConfig(AppConfig config)
    {
        lock (_gate)
        {
            Config = config;
        }

        ScheduleNext();
    }

    /// <summary>设置暂停并重算（暂停时不排触发）。</summary>
    public void SetPaused(bool paused)
    {
        lock (_gate)
        {
            State.Paused = paused;
        }

        ScheduleNext();
    }

    /// <summary>外部状态变化（如恢复唤醒）后请求重算。</summary>
    public void RequestRecompute() => ScheduleNext();

    private void ScheduleNext()
    {
        lock (_gate)
        {
            if (!_started)
            {
                return;
            }

            var now = _clock();
            _scheduledFor = ComputeEarliestFire(now, Config, _isWorkday, State.Paused);

            _timer ??= new Timer(OnTick, null, Timeout.Infinite, Timeout.Infinite);

            if (_scheduledFor is null)
            {
                _timer.Change(Timeout.Infinite, Timeout.Infinite);
                return;
            }

            var due = _scheduledFor.Value - now;
            if (due < TimeSpan.Zero)
            {
                due = TimeSpan.Zero;
            }
            else if (due > MaxSleep)
            {
                due = MaxSleep;
            }

            _timer.Change(due, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnTick(object? state)
    {
        List<ReminderItem>? fired = null;

        lock (_gate)
        {
            if (!_started || _scheduledFor is null)
            {
                return;
            }

            var scheduledFor = _scheduledFor.Value;
            // 领取本次到点：先清空，避免并发/重入的 OnTick 观测到同一到点而重复触发。
            _scheduledFor = null;

            var now = _clock();
            if (now >= scheduledFor)
            {
                // 快照配置与列表引用，避免与 UI 线程换表产生不一致。
                var config = Config;
                var items = config.Items;

                // 硬规则：仅当“程序运行 ∧ 未暂停”且基本准点（迟到不超过容忍值）时才触发；
                // 迟到超过容忍值意味着期间程序无法通知（休眠/卡顿等），视为错过、整批丢弃、不补发。
                // 间隔条目还须“工作日 ∧ 时段内”；定点条目只受全局暂停约束（每日固定时刻、忽略工作日与时段）。
                if (items is { Count: > 0 }
                    && now - scheduledFor <= LateTolerance
                    && !State.Paused)
                {
                    var intervalMomentOk = IsFireableMoment(now, config);
                    var dueTime = TimeOnly.FromDateTime(scheduledFor);

                    foreach (var item in items)
                    {
                        if (!item.Enabled)
                        {
                            continue;
                        }

                        if (item.ScheduleKind == ReminderScheduleKind.FixedTime)
                        {
                            if (IsFixedDueAt(item.TimeOfDay, dueTime))
                            {
                                (fired ??= new List<ReminderItem>()).Add(item);
                            }
                        }
                        else if (intervalMomentOk && IsDueAt(item.IntervalMinutes, scheduledFor, config))
                        {
                            (fired ??= new List<ReminderItem>()).Add(item);
                        }
                    }

                    if (fired is not null)
                    {
                        State.LastFiredAtUtc = now.ToUniversalTime();
                    }
                }
            }
        }

        if (fired is not null)
        {
            foreach (var item in fired)
            {
                try
                {
                    ReminderDue?.Invoke(item);
                }
                catch
                {
                    // 单个触发回调异常不影响同批其他条目与后续调度。
                }
            }

            try
            {
                StateChanged?.Invoke();
            }
            catch
            {
                // 持久化回调异常不影响后续调度。
            }
        }

        // 无论是否到点（含提前唤醒），都按当前时刻重算下一个触发点。
        ScheduleNext();
    }

    /// <summary>判断给定时刻当前是否允许间隔条目触发（工作日 + 时段内，不含暂停判定）。</summary>
    private bool IsFireableMoment(DateTime now, AppConfig config)
    {
        if (!_isWorkday(DateOnly.FromDateTime(now.Date)))
        {
            return false;
        }

        if (!config.TryGetWindow(out var start, out var end))
        {
            return false;
        }

        var time = TimeOnly.FromDateTime(now);
        return time >= start && time < end;
    }

    /// <summary>判断给定时刻的时分是否等于定点条目的每日触发时刻。</summary>
    private static bool IsFixedDueAt(string? timeOfDay, TimeOnly due) =>
        AppConfig.TryParseTime(timeOfDay, out var target) && target == due;

    /// <summary>判断给定时刻是否是某个条目（按其间隔）在工作时段内的网格点。</summary>
    private bool IsDueAt(int intervalMinutes, DateTime due, AppConfig config)
    {
        if (intervalMinutes <= 0)
        {
            return false;
        }

        if (!config.TryGetWindow(out var start, out var end))
        {
            return false;
        }

        if (!_isWorkday(DateOnly.FromDateTime(due.Date)))
        {
            return false;
        }

        var windowStart = due.Date + start.ToTimeSpan();
        var windowEnd = due.Date + end.ToTimeSpan();
        if (due <= windowStart || due >= windowEnd)
        {
            return false;
        }

        var intervalTicks = TimeSpan.FromMinutes(intervalMinutes).Ticks;
        return (due - windowStart).Ticks % intervalTicks == 0;
    }

    /// <summary>求所有条目中最早的下次触发点；无条目 / 暂停时返回 null。</summary>
    public static DateTime? ComputeEarliestFire(DateTime now, AppConfig cfg, Func<DateOnly, bool> isWorkday, bool paused)
    {
        if (paused || cfg.Items.Count == 0)
        {
            return null;
        }

        var hasWindow = cfg.TryGetWindow(out var start, out var end);

        DateTime? earliest = null;
        foreach (var item in cfg.Items)
        {
            if (!item.Enabled)
            {
                continue;
            }

            DateTime? next;
            if (item.ScheduleKind == ReminderScheduleKind.FixedTime)
            {
                next = ComputeNextFixedFire(now, item.TimeOfDay);
            }
            else
            {
                next = hasWindow ? ComputeNextFire(now, item.IntervalMinutes, start, end, isWorkday) : null;
            }

            if (next is not null && (earliest is null || next < earliest))
            {
                earliest = next;
            }
        }

        return earliest;
    }

    /// <summary>
    /// 计算定点条目的下次触发时刻（纯逻辑）。规则：每个自然日的该时刻触发一次，不查工作日与工作时段；
    /// 仅返回严格晚于 now 的最近时刻；时刻解析失败返回 null。
    /// </summary>
    public static DateTime? ComputeNextFixedFire(DateTime now, string? timeOfDay)
    {
        if (!AppConfig.TryParseTime(timeOfDay, out var time))
        {
            return null;
        }

        var candidate = now.Date + time.ToTimeSpan();
        if (candidate <= now)
        {
            candidate = now.Date.AddDays(1) + time.ToTimeSpan();
        }

        return candidate;
    }

    /// <summary>
    /// 计算某条目在给定间隔下的下次触发时刻（纯逻辑）。规则：仅在“工作日且时段内”产生触发点；
    /// 触发点锚定在时段起点 + 整数倍间隔（首触发等一个完整间隔），严格晚于 now；时段结束/非工作日顺延到下一个工作日。
    /// </summary>
    public static DateTime? ComputeNextFire(DateTime now, int intervalMinutes, TimeOnly start, TimeOnly end, Func<DateOnly, bool> isWorkday)
    {
        if (intervalMinutes <= 0)
        {
            return null;
        }

        var interval = TimeSpan.FromMinutes(intervalMinutes);
        var today = now.Date;

        for (var offset = 0; offset <= 400; offset++)
        {
            var day = today.AddDays(offset);
            if (!isWorkday(DateOnly.FromDateTime(day)))
            {
                continue;
            }

            var windowStart = day + start.ToTimeSpan();
            var windowEnd = day + end.ToTimeSpan();

            for (var t = windowStart + interval; t < windowEnd; t += interval)
            {
                if (t > now)
                {
                    return t;
                }
            }
        }

        return null;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _started = false;
            _timer?.Dispose();
            _timer = null;
        }
    }
}
