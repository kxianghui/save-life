using System.Drawing;
using System.Drawing.Drawing2D;

namespace SaveLife.UI.Theme;

/// <summary>
/// 共享圆角几何：所有控件的圆角路径与圆角 Region 统一由此生成（DESIGN_TOKENS.md 规则 5）。
/// 禁止各控件手写圆弧。
/// </summary>
internal static class RoundedGeometry
{
    /// <summary>生成圆角矩形路径；半径自动钳制到短边的一半，避免自交。</summary>
    public static GraphicsPath CreateRoundedPath(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        var r = Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2f);
        if (r <= 0f)
        {
            path.AddRectangle(bounds);
            return path;
        }

        var d = r * 2f;
        path.AddArc(bounds.X, bounds.Y, d, d, 180f, 90f);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270f, 90f);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0f, 90f);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90f, 90f);
        path.CloseFigure();
        return path;
    }

    /// <summary>
    /// 生成圆角 Region。Region 使用设备像素，<paramref name="scale"/> 传入 DeviceDpi / 96f，
    /// 使高 DPI 下圆角随缩放放大。
    /// </summary>
    public static Region CreateRoundedRegion(Size size, int radius, float scale)
    {
        var bounds = new RectangleF(0f, 0f, size.Width, size.Height);
        using var path = CreateRoundedPath(bounds, radius * scale);
        return new Region(path);
    }
}
