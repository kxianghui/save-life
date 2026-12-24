using System.Drawing;
using SaveLife.UI.Theme;

namespace SaveLife.Tests;

public sealed class ThemeGeometryTests
{
    [Fact]
    public void CreateRoundedPath_PreservesBounds()
    {
        using var path = RoundedGeometry.CreateRoundedPath(new RectangleF(0, 0, 100, 40), 8f);

        var bounds = path.GetBounds();
        Assert.Equal(0f, bounds.X, 1);
        Assert.Equal(0f, bounds.Y, 1);
        Assert.Equal(100f, bounds.Width, 1);
        Assert.Equal(40f, bounds.Height, 1);
    }

    [Fact]
    public void CreateRoundedPath_ClampsRadiusLargerThanHalfShortSide()
    {
        // 半径 50 超过 20x20 短边的一半（10），应钳制为半圆而不抛异常，边界仍等于矩形。
        using var path = RoundedGeometry.CreateRoundedPath(new RectangleF(0, 0, 20, 20), 50f);

        var bounds = path.GetBounds();
        Assert.Equal(20f, bounds.Width, 1);
        Assert.Equal(20f, bounds.Height, 1);
    }

    [Fact]
    public void CreateRoundedPath_NonPositiveRadiusFallsBackToRectangle()
    {
        using var path = RoundedGeometry.CreateRoundedPath(new RectangleF(0, 0, 30, 10), 0f);

        var bounds = path.GetBounds();
        Assert.Equal(30f, bounds.Width, 1);
        Assert.Equal(10f, bounds.Height, 1);
    }

    [Theory]
    [InlineData(1.0f)]
    [InlineData(1.5f)]
    public void CreateRoundedRegion_ProducesRegionMatchingSize(float scale)
    {
        using var region = RoundedGeometry.CreateRoundedRegion(new Size(100, 40), 8, scale);

        Assert.NotNull(region);
        using var g = Graphics.FromHwnd(IntPtr.Zero);
        var bounds = region.GetBounds(g);
        Assert.Equal(0f, bounds.X, 1);
        Assert.Equal(0f, bounds.Y, 1);
        Assert.Equal(100f, bounds.Width, 1);
        Assert.Equal(40f, bounds.Height, 1);
    }
}
