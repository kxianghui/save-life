using SaveLife.Models;
using SaveLife.Services;

namespace SaveLife.Tests;

public sealed class ReminderSchedulerTests
{
    private static readonly Func<DateOnly, bool> AllWorkdays = _ => true;

    private static readonly Func<DateOnly, bool> WeekdaysOnly =
        d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);

    private static AppConfig MakeConfig(string start = "09:00", string end = "18:00", int interval = 45, int items = 1)
    {
        var config = new AppConfig { WindowStart = start, WindowEnd = end, IntervalMinutes = interval };
        for (var i = 0; i < items; i++)
        {
            config.Items.Add(new ReminderItem { Text = $"item{i}" });
        }

        return config;
    }

    [Fact]
    public void ComputeNextFire_AtWindowStart_WaitsOneInterval()
    {
        var now = new DateTime(2026, 1, 5, 9, 0, 0); // 周一 09:00
        var next = ReminderScheduler.ComputeNextFire(now, MakeConfig(), AllWorkdays, paused: false);
        Assert.Equal(new DateTime(2026, 1, 5, 9, 45, 0), next);
    }

    [Fact]
    public void ComputeNextFire_JustFired_AdvancesOneInterval()
    {
        var now = new DateTime(2026, 1, 5, 9, 45, 0);
        var next = ReminderScheduler.ComputeNextFire(now, MakeConfig(), AllWorkdays, paused: false);
        Assert.Equal(new DateTime(2026, 1, 5, 10, 30, 0), next);
    }

    [Fact]
    public void ComputeNextFire_BeforeWindow_ReturnsTodaysFirstSlot()
    {
        var now = new DateTime(2026, 1, 5, 8, 0, 0);
        var next = ReminderScheduler.ComputeNextFire(now, MakeConfig(), AllWorkdays, paused: false);
        Assert.Equal(new DateTime(2026, 1, 5, 9, 45, 0), next);
    }

    [Fact]
    public void ComputeNextFire_AfterLastSlot_JumpsToNextWorkdayFirstSlot()
    {
        var now = new DateTime(2026, 1, 5, 17, 30, 0); // 最后槽 17:15 已过
        var next = ReminderScheduler.ComputeNextFire(now, MakeConfig(), AllWorkdays, paused: false);
        Assert.Equal(new DateTime(2026, 1, 6, 9, 45, 0), next);
    }

    [Fact]
    public void ComputeNextFire_NonWorkday_SkipsToNextWorkday()
    {
        var now = new DateTime(2026, 1, 9, 17, 30, 0); // 周五傍晚
        var next = ReminderScheduler.ComputeNextFire(now, MakeConfig(), WeekdaysOnly, paused: false);
        Assert.Equal(new DateTime(2026, 1, 12, 9, 45, 0), next); // 跳过周末到周一
    }

    [Fact]
    public void ComputeNextFire_Paused_ReturnsNull()
    {
        var now = new DateTime(2026, 1, 5, 10, 0, 0);
        Assert.Null(ReminderScheduler.ComputeNextFire(now, MakeConfig(), AllWorkdays, paused: true));
    }

    [Fact]
    public void ComputeNextFire_EmptyItems_ReturnsNull()
    {
        var now = new DateTime(2026, 1, 5, 10, 0, 0);
        Assert.Null(ReminderScheduler.ComputeNextFire(now, MakeConfig(items: 0), AllWorkdays, paused: false));
    }

    [Fact]
    public void ComputeNextFire_ClockJump_ReturnsSingleNextPointNotBackfill()
    {
        // 模拟睡眠后时钟从 10:00 直接跳到 11:30：只给出下一个触发点 12:00，不批量补发。
        var now = new DateTime(2026, 1, 5, 11, 30, 0);
        var next = ReminderScheduler.ComputeNextFire(now, MakeConfig(), AllWorkdays, paused: false);
        Assert.Equal(new DateTime(2026, 1, 5, 12, 0, 0), next);
    }

    [Fact]
    public void ComputeNextFire_WindowShorterThanInterval_NeverFires()
    {
        // 09:00-09:30、间隔 60：首触发 10:00 已越过时段，至少当日不触发。
        var now = new DateTime(2026, 1, 5, 9, 0, 0);
        var next = ReminderScheduler.ComputeNextFire(now, MakeConfig("09:00", "09:30", 60), AllWorkdays, paused: false);
        Assert.Null(next);
    }

    [Theory]
    [InlineData(5, 3, 2)]
    [InlineData(0, 3, 0)]
    [InlineData(-1, 3, 2)]
    [InlineData(7, 3, 1)]
    [InlineData(4, 0, 0)]
    public void ClampIndex_WrapsIntoRange(int current, int count, int expected)
    {
        Assert.Equal(expected, ReminderScheduler.ClampIndex(current, count));
    }
}
