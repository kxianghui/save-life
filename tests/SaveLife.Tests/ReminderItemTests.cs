using SaveLife.Models;

namespace SaveLife.Tests;

public sealed class ReminderItemTests
{
    [Fact]
    public void NewItem_PopupAutoCloseSeconds_DefaultsToMinusOne()
    {
        Assert.Equal(-1, new ReminderItem().PopupAutoCloseSeconds);
    }

    [Theory]
    [InlineData(-1, 10, 10)]
    [InlineData(0, 10, 0)]
    [InlineData(30, 10, 30)]
    [InlineData(60, 0, 60)]
    [InlineData(-1, 0, 0)]
    public void ResolveAutoCloseSeconds_ItemValueOverridesGlobalOtherwiseInherits(
        int itemSeconds, int globalSeconds, int expected)
    {
        var item = new ReminderItem { PopupAutoCloseSeconds = itemSeconds };

        Assert.Equal(expected, item.ResolveAutoCloseSeconds(globalSeconds));
    }
}
