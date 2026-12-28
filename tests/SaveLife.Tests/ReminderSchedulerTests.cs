using SaveLife.Models;
using SaveLife.Services;

namespace SaveLife.Tests;

public sealed class ReminderSchedulerTests
{
    private static readonly Func<DateOnly, bool> AllWorkdays = _ => true;

    private static readonly Func<DateOnly, bool> WeekdaysOnly =
        d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);

    private static readonly TimeOnly Start = new(9, 0);
    private static readonly TimeOnly End = new(18, 0);

    private static AppConfig ConfigWith(params int[] intervals)
    {
        var config = new AppConfig { WindowStart = "09:00", WindowEnd = "18:00" };
        for (var i = 0; i < intervals.Length; i++)
        {
            config.Items.Add(new ReminderItem { Text = $"item{i}", IntervalMinutes = intervals[i] });
        }

        return config;
    }

    // ---- 单条目网格 ----

    [Fact]
    public void ComputeNextFire_AtWindowStart_WaitsOneInterval()
    {
        var now = new DateTime(2026, 1, 5, 9, 0, 0); // 周一 09:00
        var next = ReminderScheduler.ComputeNextFire(now, 45, Start, End, AllWorkdays);
        Assert.Equal(new DateTime(2026, 1, 5, 9, 45, 0), next);
    }

    [Fact]
    public void ComputeNextFire_JustFired_AdvancesOneInterval()
    {
        var now = new DateTime(2026, 1, 5, 9, 45, 0);
        var next = ReminderScheduler.ComputeNextFire(now, 45, Start, End, AllWorkdays);
        Assert.Equal(new DateTime(2026, 1, 5, 10, 30, 0), next);
    }

    [Fact]
    public void ComputeNextFire_BeforeWindow_ReturnsTodaysFirstSlot()
    {
        var now = new DateTime(2026, 1, 5, 8, 0, 0);
        var next = ReminderScheduler.ComputeNextFire(now, 45, Start, End, AllWorkdays);
        Assert.Equal(new DateTime(2026, 1, 5, 9, 45, 0), next);
    }

    [Fact]
    public void ComputeNextFire_AfterLastSlot_JumpsToNextDayFirstSlot()
    {
        var now = new DateTime(2026, 1, 5, 17, 30, 0); // 最后槽 17:15 已过
        var next = ReminderScheduler.ComputeNextFire(now, 45, Start, End, AllWorkdays);
        Assert.Equal(new DateTime(2026, 1, 6, 9, 45, 0), next);
    }

    [Fact]
    public void ComputeNextFire_NonWorkday_SkipsToNextWorkday()
    {
        var now = new DateTime(2026, 1, 9, 17, 30, 0); // 周五傍晚
        var next = ReminderScheduler.ComputeNextFire(now, 45, Start, End, WeekdaysOnly);
        Assert.Equal(new DateTime(2026, 1, 12, 9, 45, 0), next); // 跳过周末到周一
    }

    [Fact]
    public void ComputeNextFire_ClockJump_ReturnsSingleNextPointNotBackfill()
    {
        // 模拟睡眠后时钟从 10:00 直接跳到 11:30：只给出下一个触发点 12:00，不批量补发。
        var now = new DateTime(2026, 1, 5, 11, 30, 0);
        var next = ReminderScheduler.ComputeNextFire(now, 45, Start, End, AllWorkdays);
        Assert.Equal(new DateTime(2026, 1, 5, 12, 0, 0), next);
    }

    [Fact]
    public void ComputeNextFire_WindowShorterThanInterval_NeverFires()
    {
        // 09:00-09:30、间隔 60：首触发 10:00 已越过时段，当日不触发。
        var now = new DateTime(2026, 1, 5, 9, 0, 0);
        var next = ReminderScheduler.ComputeNextFire(now, 60, Start, new TimeOnly(9, 30), AllWorkdays);
        Assert.Null(next);
    }

    // ---- 独立间隔 / 并列 / 最早 ----

    [Fact]
    public void ComputeNextFire_IndependentIntervals_EachAnchoredToOwnInterval()
    {
        var now = new DateTime(2026, 1, 5, 9, 0, 0);
        Assert.Equal(new DateTime(2026, 1, 5, 9, 30, 0), ReminderScheduler.ComputeNextFire(now, 30, Start, End, AllWorkdays));
        Assert.Equal(new DateTime(2026, 1, 5, 11, 0, 0), ReminderScheduler.ComputeNextFire(now, 120, Start, End, AllWorkdays));
    }

    [Fact]
    public void ComputeEarliestFire_PicksEarliestAcrossItems()
    {
        var now = new DateTime(2026, 1, 5, 9, 0, 0);
        var config = ConfigWith(120, 30);
        Assert.Equal(new DateTime(2026, 1, 5, 9, 30, 0), ReminderScheduler.ComputeEarliestFire(now, config, AllWorkdays, paused: false));
    }

    [Fact]
    public void ComputeEarliestFire_TiedItems_ShareSamePoint()
    {
        var now = new DateTime(2026, 1, 5, 9, 0, 0);
        var config = ConfigWith(60, 60);

        var expected = new DateTime(2026, 1, 5, 10, 0, 0);
        Assert.Equal(expected, ReminderScheduler.ComputeNextFire(now, 60, Start, End, AllWorkdays)); // 两条同网格
        Assert.Equal(expected, ReminderScheduler.ComputeEarliestFire(now, config, AllWorkdays, paused: false));
    }

    // ---- 启停状态 ----

    [Fact]
    public void ComputeEarliestFire_DisabledItems_AreIgnored()
    {
        var now = new DateTime(2026, 1, 5, 9, 0, 0);
        var config = ConfigWith(30, 60);
        config.Items[0].Enabled = false;

        Assert.Equal(new DateTime(2026, 1, 5, 10, 0, 0), ReminderScheduler.ComputeEarliestFire(now, config, AllWorkdays, paused: false));
    }

    [Fact]
    public void ComputeEarliestFire_AllDisabled_ReturnsNull()
    {
        var now = new DateTime(2026, 1, 5, 9, 0, 0);
        var config = ConfigWith(30);
        config.Items[0].Enabled = false;

        Assert.Null(ReminderScheduler.ComputeEarliestFire(now, config, AllWorkdays, paused: false));
    }

    // ---- 定点提醒 ----

    [Fact]
    public void ComputeNextFixedFire_LaterToday_ReturnsToday()
    {
        var now = new DateTime(2026, 1, 5, 8, 0, 0);
        var next = ReminderScheduler.ComputeNextFixedFire(now, "08:30");
        Assert.Equal(new DateTime(2026, 1, 5, 8, 30, 0), next);
    }

    [Fact]
    public void ComputeNextFixedFire_AfterTime_ReturnsTomorrow()
    {
        var now = new DateTime(2026, 1, 5, 9, 0, 0);
        var next = ReminderScheduler.ComputeNextFixedFire(now, "08:30");
        Assert.Equal(new DateTime(2026, 1, 6, 8, 30, 0), next);
    }

    [Fact]
    public void ComputeNextFixedFire_ExactlyAtTime_ReturnsTomorrow()
    {
        var now = new DateTime(2026, 1, 5, 8, 30, 0);
        var next = ReminderScheduler.ComputeNextFixedFire(now, "08:30");
        Assert.Equal(new DateTime(2026, 1, 6, 8, 30, 0), next);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("bad")]
    public void ComputeNextFixedFire_InvalidTime_ReturnsNull(string? time)
    {
        var now = new DateTime(2026, 1, 5, 8, 0, 0);
        Assert.Null(ReminderScheduler.ComputeNextFixedFire(now, time));
    }

    [Fact]
    public void ComputeEarliestFire_FixedTime_IgnoresWorkdayAndWindow()
    {
        // 08:30 在工作时段 09:00-18:00 之外，且 isWorkday 对任何一天都返回 false → 定点仍触发。
        var config = new AppConfig
        {
            WindowStart = "09:00",
            WindowEnd = "18:00",
            Items =
            {
                new ReminderItem { Text = "早间", ScheduleKind = ReminderScheduleKind.FixedTime, TimeOfDay = "08:30" },
            },
        };

        var now = new DateTime(2026, 1, 5, 7, 0, 0);
        var next = ReminderScheduler.ComputeEarliestFire(now, config, _ => false, paused: false);

        Assert.Equal(new DateTime(2026, 1, 5, 8, 30, 0), next);
    }

    [Fact]
    public void ComputeEarliestFire_Mixed_PicksEarliestAcrossKinds()
    {
        var now = new DateTime(2026, 1, 5, 9, 0, 0);

        // 定点 09:15 早于间隔（30 分）的 09:30 → 取 09:15。
        var fixedEarlier = new AppConfig
        {
            WindowStart = "09:00",
            WindowEnd = "18:00",
            Items =
            {
                new ReminderItem { Text = "interval", IntervalMinutes = 30 },
                new ReminderItem { Text = "fixed", ScheduleKind = ReminderScheduleKind.FixedTime, TimeOfDay = "09:15" },
            },
        };
        Assert.Equal(new DateTime(2026, 1, 5, 9, 15, 0), ReminderScheduler.ComputeEarliestFire(now, fixedEarlier, AllWorkdays, paused: false));

        // 定点 10:15 晚于间隔的 09:30 → 取 09:30。
        var fixedLater = new AppConfig
        {
            WindowStart = "09:00",
            WindowEnd = "18:00",
            Items =
            {
                new ReminderItem { Text = "interval", IntervalMinutes = 30 },
                new ReminderItem { Text = "fixed", ScheduleKind = ReminderScheduleKind.FixedTime, TimeOfDay = "10:15" },
            },
        };
        Assert.Equal(new DateTime(2026, 1, 5, 9, 30, 0), ReminderScheduler.ComputeEarliestFire(now, fixedLater, AllWorkdays, paused: false));
    }

    [Fact]
    public void ComputeEarliestFire_FixedTime_TiedWithInterval_ReturnsSamePoint()
    {
        var now = new DateTime(2026, 1, 5, 9, 0, 0);
        var config = new AppConfig
        {
            WindowStart = "09:00",
            WindowEnd = "18:00",
            Items =
            {
                new ReminderItem { Text = "interval", IntervalMinutes = 30 },
                new ReminderItem { Text = "fixed", ScheduleKind = ReminderScheduleKind.FixedTime, TimeOfDay = "09:30" },
            },
        };

        Assert.Equal(new DateTime(2026, 1, 5, 9, 30, 0), ReminderScheduler.ComputeEarliestFire(now, config, AllWorkdays, paused: false));
    }

    [Fact]
    public void ComputeEarliestFire_FixedTime_Paused_ReturnsNull()
    {
        var config = new AppConfig
        {
            WindowStart = "09:00",
            WindowEnd = "18:00",
            Items =
            {
                new ReminderItem { Text = "fixed", ScheduleKind = ReminderScheduleKind.FixedTime, TimeOfDay = "08:30" },
            },
        };

        var now = new DateTime(2026, 1, 5, 7, 0, 0);
        Assert.Null(ReminderScheduler.ComputeEarliestFire(now, config, AllWorkdays, paused: true));
    }

    [Fact]
    public void ComputeEarliestFire_FixedTime_InvalidWindow_StillSchedules()
    {
        var config = new AppConfig
        {
            WindowStart = "bad",
            WindowEnd = "bad",
            Items =
            {
                new ReminderItem { Text = "fixed", ScheduleKind = ReminderScheduleKind.FixedTime, TimeOfDay = "08:30" },
            },
        };

        var now = new DateTime(2026, 1, 5, 7, 0, 0);
        Assert.Equal(new DateTime(2026, 1, 5, 8, 30, 0), ReminderScheduler.ComputeEarliestFire(now, config, AllWorkdays, paused: false));
    }

    [Fact]
    public void ComputeEarliestFire_FixedTime_Disabled_IsIgnored()
    {
        var config = new AppConfig
        {
            WindowStart = "09:00",
            WindowEnd = "18:00",
            Items =
            {
                new ReminderItem { Text = "fixed", ScheduleKind = ReminderScheduleKind.FixedTime, TimeOfDay = "08:30", Enabled = false },
            },
        };

        var now = new DateTime(2026, 1, 5, 7, 0, 0);
        Assert.Null(ReminderScheduler.ComputeEarliestFire(now, config, AllWorkdays, paused: false));
    }

    // ---- 不排期场景 ----

    [Fact]
    public void ComputeEarliestFire_Paused_ReturnsNull()
    {
        var now = new DateTime(2026, 1, 5, 10, 0, 0);
        Assert.Null(ReminderScheduler.ComputeEarliestFire(now, ConfigWith(45), AllWorkdays, paused: true));
    }

    [Fact]
    public void ComputeEarliestFire_EmptyItems_ReturnsNull()
    {
        var now = new DateTime(2026, 1, 5, 10, 0, 0);
        Assert.Null(ReminderScheduler.ComputeEarliestFire(now, ConfigWith(), AllWorkdays, paused: false));
    }

    [Fact]
    public void ComputeEarliestFire_InvalidWindow_ReturnsNull()
    {
        var now = new DateTime(2026, 1, 5, 10, 0, 0);
        var config = ConfigWith(45);
        config.WindowStart = "bad";
        Assert.Null(ReminderScheduler.ComputeEarliestFire(now, config, AllWorkdays, paused: false));
    }

    [Fact]
    public void ComputeNextFire_NonPositiveInterval_ReturnsNull()
    {
        var now = new DateTime(2026, 1, 5, 9, 0, 0);
        Assert.Null(ReminderScheduler.ComputeNextFire(now, 0, Start, End, AllWorkdays));
        Assert.Null(ReminderScheduler.ComputeNextFire(now, -5, Start, End, AllWorkdays));
    }
}
