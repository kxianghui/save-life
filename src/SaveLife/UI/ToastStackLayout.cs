namespace SaveLife.UI;

/// <summary>
/// 弹框堆叠排版纯计算：按实际卡片高度自工作区底部向上依次排列，返回每张卡片左上角 Y（卡片坐标，不含投影留白）。
/// </summary>
internal static class ToastStackLayout
{
    /// <summary>
    /// 计算每张卡片的顶部 Y 坐标。列表顺序即堆叠顺序（旧 → 新，自下而上），
    /// 靠上的卡片超出 <paramref name="minTop"/> 时钳制到 <paramref name="minTop"/>。
    /// </summary>
    public static double[] ComputeCardTops(
        IReadOnlyList<double> cardHeights,
        double workAreaBottom,
        double screenMargin,
        double gap,
        double minTop)
    {
        var tops = new double[cardHeights.Count];
        var bottom = workAreaBottom - screenMargin;
        for (var i = 0; i < cardHeights.Count; i++)
        {
            var top = bottom - cardHeights[i];
            tops[i] = top < minTop ? minTop : top;
            bottom = tops[i] - gap;
        }

        return tops;
    }
}
