using System.ComponentModel;
using SaveLife.Models;
using SaveLife.UI;

namespace SaveLife.Tests;

public sealed class ReminderRowVmTests
{
    // ---- 定点提醒展示 ----

    [Theory]
    [InlineData("08:30", "每天 08:30")]
    [InlineData(null, "每天 —")]
    [InlineData("  ", "每天 —")]
    public void ScheduleText_FixedTime(string? timeOfDay, string expected)
    {
        var vm = new ReminderRowVm(new ReminderItem
        {
            Text = "定点",
            ScheduleKind = ReminderScheduleKind.FixedTime,
            TimeOfDay = timeOfDay,
        });

        Assert.Equal(expected, vm.ScheduleText);
    }

    // ---- 间隔提醒展示 ----

    [Fact]
    public void ScheduleText_Interval_ShowsMinutes()
    {
        var vm = new ReminderRowVm(new ReminderItem { Text = "间隔", IntervalMinutes = 30 });

        Assert.Equal("每 30 分钟", vm.ScheduleText);
    }

    [Fact]
    public void IsFixed_ReflectsScheduleKind()
    {
        var fixedVm = new ReminderRowVm(new ReminderItem
        {
            Text = "定点",
            ScheduleKind = ReminderScheduleKind.FixedTime,
            TimeOfDay = "08:30",
        });
        var intervalVm = new ReminderRowVm(new ReminderItem
        {
            Text = "间隔",
            ScheduleKind = ReminderScheduleKind.Interval,
            IntervalMinutes = 30,
        });

        Assert.True(fixedVm.IsFixed);
        Assert.False(intervalVm.IsFixed);
    }

    // ---- 刷新通知 ----

    [Fact]
    public void Refresh_RaisesPropertyChanged()
    {
        var vm = new ReminderRowVm(new ReminderItem { Text = "x", IntervalMinutes = 30 });
        string? raisedProperty = null;
        vm.PropertyChanged += (_, e) => raisedProperty = e.PropertyName;

        vm.Refresh();

        Assert.Equal(string.Empty, raisedProperty);
    }
}
