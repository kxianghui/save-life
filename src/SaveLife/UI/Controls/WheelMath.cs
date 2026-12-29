namespace SaveLife.UI.Controls;

/// <summary>滚轮列表的纯数学：在 [minimum, maximum] 区间内按 delta 步进并首尾回绕。</summary>
internal static class WheelMath
{
    public static int Step(int value, int minimum, int maximum, int delta)
    {
        var span = maximum - minimum + 1;
        if (span <= 0)
        {
            return value;
        }

        var offset = (value - minimum + delta) % span;
        if (offset < 0)
        {
            offset += span;
        }

        return minimum + offset;
    }
}
