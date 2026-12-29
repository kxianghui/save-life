using SaveLife.UI.Controls;

namespace SaveLife.Tests;

public sealed class WheelMathTests
{
    [Theory]
    [InlineData(15, 0, 23, 1, 16)]
    [InlineData(15, 0, 23, -1, 14)]
    public void Step_WithinRange_MovesOneRow(int value, int min, int max, int delta, int expected)
    {
        Assert.Equal(expected, WheelMath.Step(value, min, max, delta));
    }

    [Theory]
    [InlineData(23, 0, 23, 1, 0)]
    [InlineData(0, 0, 23, -1, 23)]
    public void Step_HourBounds_WrapAround(int value, int min, int max, int delta, int expected)
    {
        Assert.Equal(expected, WheelMath.Step(value, min, max, delta));
    }

    [Theory]
    [InlineData(59, 0, 59, 1, 0)]
    [InlineData(0, 0, 59, -1, 59)]
    public void Step_MinuteBounds_WrapAround(int value, int min, int max, int delta, int expected)
    {
        Assert.Equal(expected, WheelMath.Step(value, min, max, delta));
    }

    [Theory]
    [InlineData(10, 0, 23, 0, 10)]
    [InlineData(0, 0, 23, 25, 1)]
    [InlineData(0, 0, 59, -60, 0)]
    [InlineData(23, 0, 23, -25, 22)]
    public void Step_ZeroOrLargeDelta_NormalizesIntoRange(int value, int min, int max, int delta, int expected)
    {
        Assert.Equal(expected, WheelMath.Step(value, min, max, delta));
    }

    [Theory]
    [InlineData(1, 1, 12, -1, 12)]
    [InlineData(12, 1, 12, 1, 1)]
    [InlineData(5, 5, 5, 3, 5)]
    public void Step_NonZeroMinimumAndSingleValue_RangeRespected(int value, int min, int max, int delta, int expected)
    {
        Assert.Equal(expected, WheelMath.Step(value, min, max, delta));
    }

    [Fact]
    public void Step_EmptyRange_ReturnsValue()
    {
        Assert.Equal(5, WheelMath.Step(5, 0, -1, 1));
    }
}
