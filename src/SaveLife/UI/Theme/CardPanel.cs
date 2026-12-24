using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SaveLife.UI.Theme;

/// <summary>
/// 圆角卡片容器（圆角 12）：CardBack 填充 + 1px Border 描边，可选顶部标题（Muted Bold 9）。
/// 用于替代系统 GroupBox，使分组呈现浅色圆角卡片外观。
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
        BackColor = Tokens.CardBack;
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

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateRegion();
    }

    private void UpdateRegion()
    {
        if (Width <= 0 || Height <= 0)
        {
            return;
        }

        var old = Region;
        Region = RoundedGeometry.CreateRoundedRegion(Size, Tokens.RadiusCard, DpiScale);
        old?.Dispose();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // 卡片底色（Region 已裁成圆角，矩形填充即得圆角）
        using (var brush = new SolidBrush(Tokens.CardBack))
        {
            g.FillRectangle(brush, ClientRectangle);
        }

        // 边框内缩 1px、圆角取 radius-1，避免被 Region 裁切导致四角缺失
        var borderRect = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
        using (var path = RoundedGeometry.CreateRoundedPath(borderRect, (Tokens.RadiusCard - 1) * DpiScale))
        using (var pen = new Pen(Tokens.Border, 1f))
        {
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
