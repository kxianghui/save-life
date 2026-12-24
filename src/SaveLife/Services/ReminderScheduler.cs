using SaveLife.Models;
using Timer = System.Threading.Timer;

namespace SaveLife.Services;

/// <summary>
/// 调度引擎：根据配置、工作日、时段与暂停状态计算下一个触发时刻，
/// 用单次定时器在到点时发出当前轮换项，前移并持久化指针；空闲不轮询。
/// </summary>
public sealed class ReminderScheduler : IDisposable
{
    // 单次定时最长睡 12 小时，之后醒来重算（应对睡眠唤醒后的时钟跳跃，避免错过只补一次被破坏）。
    private static readonly TimeSpan MaxSleep = TimeSpan.FromHours(12);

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

    /// <summary>到点应触发某条提醒（在定时器线程上触发，订阅方需自行 marshal 到 UI 线程）。</summary>
    public event Action<ReminderItem>? ReminderDue;

    /// <summary>轮换指针/上次触发时刻变化，订阅方应持久化状态。</summary>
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

    /// <summary>应用新配置并重算（列表长度变化时夹取指针）。</summary>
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

            if (Config.Items.Count > 0)
            {
                State.CurrentIndex = ClampIndex(State.CurrentIndex, Config.Items.Count);
            }

            var now = _clock();
            _scheduledFor = ComputeNextFire(now, Config, _isWorkday, State.Paused);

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
        ReminderItem? item = null;

        lock (_gate)
        {
            if (!_started || _scheduledFor is null)
            {
                return;
            }

            var now = _clock();
            if (now >= _scheduledFor.Value)
            {
                // 快照配置与列表引用，避免与 UI 线程换表产生 Count/index 不一致（越界）。
                var config = Config;
                var items = config.Items;

                // 到点可能因睡眠唤醒/时钟跳跃而迟到：仅当此刻仍处于“工作日且时段内且未暂停”时才触发，
                // 避免在工作时段外误弹；错过多个点也只补触发一次。
                if (items is { Count: > 0 } && IsFireableMoment(now, config, State.Paused))
                {
                    var index = ClampIndex(State.CurrentIndex, items.Count);
                    item = items[index];
                    State.CurrentIndex = (index + 1) % items.Count;
                    State.LastFiredAtUtc = now.ToUniversalTime();
                }
            }
        }

        if (item is not null)
        {
            try
            {
                ReminderDue?.Invoke(item);
            }
            catch
            {
                // 触发回调异常不影响后续调度。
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

    /// <summary>判断给定时刻当前是否允许触发（工作日 + 时段内 + 未暂停）。</summary>
    private bool IsFireableMoment(DateTime now, AppConfig config, bool paused)
    {
        if (paused)
        {
            return false;
        }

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

    /// <summary>把任意下标夹取到 [0, count) 范围。</summary>
    public static int ClampIndex(int current, int count)
    {
        if (count <= 0)
        {
            return 0;
        }

        var mod = current % count;
        return mod < 0 ? mod + count : mod;
    }

    /// <summary>
    /// 计算下一个触发时刻（纯逻辑）。规则：仅在“工作日且时段内且未暂停且列表非空”时产生触发点；
    /// 触发点锚定在时段起点 + 整数倍间隔（首触发等一个完整间隔）；时段结束/非工作日顺延到下一个工作日。
    /// </summary>
    public static DateTime? ComputeNextFire(DateTime now, AppConfig cfg, Func<DateOnly, bool> isWorkday, bool paused)
    {
        if (paused || cfg.Items.Count == 0 || cfg.IntervalMinutes <= 0)
        {
            return null;
        }

        if (!cfg.TryGetWindow(out var start, out var end))
        {
            return null;
        }

        var interval = TimeSpan.FromMinutes(cfg.IntervalMinutes);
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
