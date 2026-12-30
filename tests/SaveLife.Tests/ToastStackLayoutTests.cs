using SaveLife.UI;

namespace SaveLife.Tests;

public sealed class ToastStackLayoutTests
{
    [Fact]
    public void ComputeCardTops_TwoDifferentHeights_StacksBottomUpWithGap()
    {
        var tops = ToastStackLayout.ComputeCardTops(
            cardHeights: [114, 184], workAreaBottom: 1080, screenMargin: 16, gap: 8, minTop: 0);

        Assert.Equal(950, tops[0]);
        Assert.Equal(758, tops[1]);
        // 第二张卡片底边 758 + 184 = 942，与第一张顶边 950 间距恰为 8，不重叠。
        Assert.Equal(8, tops[0] - (tops[1] + 184));
    }

    [Fact]
    public void ComputeCardTops_ThreeEqualHeights_EachSeparatedByGap()
    {
        var tops = ToastStackLayout.ComputeCardTops(
            cardHeights: [114, 114, 114], workAreaBottom: 1080, screenMargin: 16, gap: 8, minTop: 0);

        Assert.Equal(3, tops.Length);
        Assert.Equal(950, tops[0]);
        Assert.Equal(828, tops[1]);
        Assert.Equal(706, tops[2]);
        Assert.Equal(8, tops[0] - (tops[1] + 114));
        Assert.Equal(8, tops[1] - (tops[2] + 114));
    }

    [Fact]
    public void ComputeCardTops_AfterMiddleToastClosed_RemainingCardsReflowWithoutGap()
    {
        // 中间弹框关闭前：自底向上依次为 [114, 184, 114]，中间 184 被移除后剩余卡片需下移补位。
        var before = ToastStackLayout.ComputeCardTops(
            cardHeights: [114, 184, 114], workAreaBottom: 1080, screenMargin: 16, gap: 8, minTop: 0);

        var after = ToastStackLayout.ComputeCardTops(
            cardHeights: [114, 114], workAreaBottom: 1080, screenMargin: 16, gap: 8, minTop: 0);

        Assert.Equal(950, before[0]);
        Assert.Equal(758, before[1]);
        Assert.Equal(636, before[2]);

        Assert.Equal(2, after.Length);
        Assert.Equal(950, after[0]);
        Assert.Equal(828, after[1]);
        // 底部卡片间距恰为 8，无空洞、无重叠。
        Assert.Equal(8, after[0] - (after[1] + 114));
        // 顶部卡片下移补位：after[1] (828) 大于原底部卡片 before[2] (636)。
        Assert.True(after[1] > before[2]);
    }

    [Fact]
    public void ComputeCardTops_OverflowClampsToMinTopWithoutThrowing()
    {
        var tops = ToastStackLayout.ComputeCardTops(
            cardHeights: [600, 600, 600], workAreaBottom: 1080, screenMargin: 16, gap: 8, minTop: 100);

        Assert.Equal(3, tops.Length);
        Assert.Equal(464, tops[0]);
        Assert.Equal(100, tops[1]);
        Assert.Equal(100, tops[2]);
        Assert.All(tops, top => Assert.True(top >= 100));
    }

    [Fact]
    public void ComputeCardTops_EmptyHeights_ReturnsEmptyArray()
    {
        var tops = ToastStackLayout.ComputeCardTops([], workAreaBottom: 1080, screenMargin: 16, gap: 8, minTop: 0);

        Assert.Empty(tops);
    }

    [Fact]
    public void ComputeCardTops_ZeroHeightCard_DoesNotAffectOtherSpacing()
    {
        var tops = ToastStackLayout.ComputeCardTops(
            cardHeights: [114, 0, 114], workAreaBottom: 1080, screenMargin: 16, gap: 8, minTop: 0);

        Assert.Equal(950, tops[0]);
        Assert.Equal(942, tops[1]);
        Assert.Equal(820, tops[2]);
        Assert.Equal(8, tops[0] - (tops[1] + 0));
        Assert.Equal(8, tops[1] - (tops[2] + 114));
    }
}
