using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SaveLife.UI.Theme;

/// <summary>
/// 圆角卡片容器（圆角 12）：CardBack 填充 + 1px Border 描边，可选顶部标题（Muted Bold 9）。
/// 用抗锯齿绘制圆角（而非 Region 裁剪），消除圆角/边框的锯齿；
/// 背景取窗体底色 FormBack，使圆角以外区域与窗体同色、过渡平滑。
/// </summary>
internal sealed class CardPanel : Panel
{
    private string _headerText = "";

    public CardPanel()
    {
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
            true);
        BackColor = Tokens.FormBack;
        Font = Tokens.UiFont;
    }

    /// <summary>卡片标题；为空时不绘制。</summary>
    [DefaultValue("")]
    public string HeaderText
    {
        get => _headerText;
        set
        {
            _headerText = value ?? "";
            Invalidate();
        }
    }

    private float DpiScale => DeviceDpi / 96f;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // 圆角卡片：内缩 1px、圆角取 radius-1，抗锯齿填充 + 描边（不再用 Region 裁剪，故无锯齿）。
        var rect = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
        using (var path = RoundedGeometry.CreateRoundedPath(rect, Math.Max(0f, (Tokens.RadiusCard - 1) * DpiScale)))
        using (var brush = new SolidBrush(Tokens.CardBack))
        using (var pen = new Pen(Tokens.Border, 1f))
        {
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }

        if (!string.IsNullOrEmpty(_headerText))
        {
            var headerRect = new Rectangle(Tokens.Lg, Tokens.Sm, Math.Max(0, Width - Tokens.Lg * 2), Tokens.Lg + Tokens.Sm);
            TextRenderer.DrawText(
                g,
                _headerText,
                Tokens.HeaderFont,
                headerRect,
                Tokens.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }

        base.OnPaint(e);
    }
}
