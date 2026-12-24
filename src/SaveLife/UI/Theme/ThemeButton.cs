using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SaveLife.UI.Theme;

internal enum ThemeButtonKind
{
    /// <summary>主操作：Accent 填充、白色文字。</summary>
    Primary,

    /// <summary>次级操作：白底、Border 描边、Text 文字。</summary>
    Secondary,
}

/// <summary>
/// 圆角主题按钮（圆角 8）：主 / 次两种外观，离散展示 Default / Hover / Pressed / Disabled / Focus 状态。
/// 继承 <see cref="Button"/> 以保留键盘、助记符、<see cref="Button.DialogResult"/> 与 AcceptButton / CancelButton 行为。
/// </summary>
internal sealed class ThemeButton : Button
{
    private bool _hover;
    private bool _pressed;
    private ThemeButtonKind _kind = ThemeButtonKind.Secondary;

    public ThemeButton()
    {
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
            true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = Tokens.CardBack;
        Font = Tokens.UiFont;
        Cursor = Cursors.Hand;
    }

    [DefaultValue(ThemeButtonKind.Secondary)]
    public ThemeButtonKind Kind
    {
        get => _kind;
        set
        {
            if (_kind == value)
            {
                return;
            }

            _kind = value;
            Invalidate();
        }
    }

    /// <summary>
    /// 按钮所落表面的底色：默认白色（卡片内）。放在窗体底色上的按钮需设为 FormBack，
    /// 使圆角以外区域与按钮所在表面同色，从而抗锯齿圆角无缝、无锯齿。
    /// </summary>
    [DefaultValue(typeof(Color), "White")]
    public Color SurfaceColor
    {
        get => BackColor;
        set
        {
            if (BackColor == value)
            {
                return;
            }

            BackColor = value;
            Invalidate();
        }
    }

    private float DpiScale => DeviceDpi / 96f;

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hover = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = false;
        _pressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        base.OnMouseDown(mevent);
        if (mevent.Button == MouseButtons.Left)
        {
            _pressed = true;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        base.OnMouseUp(mevent);
        if (mevent.Button == MouseButtons.Left)
        {
            _pressed = false;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // 先用表面色铺满整块，避免双缓冲未清除的像素在抗锯齿圆角边缘渗出成黑色阴影。
        g.Clear(BackColor);

        var rect = new Rectangle(0, 0, Math.Max(0, Width - 1), Math.Max(0, Height - 1));

        Color fill;
        Color border;
        Color fore;
        if (!Enabled)
        {
            fill = Tokens.DisabledBack;
            border = Tokens.Border;
            fore = Tokens.DisabledText;
        }
        else if (_kind == ThemeButtonKind.Primary)
        {
            fill = _pressed ? Tokens.AccentPressed : _hover ? Tokens.AccentHover : Tokens.Accent;
            border = fill;
            fore = Color.White;
        }
        else
        {
            fill = _pressed ? Tokens.ControlPressedBack : _hover ? Tokens.HoverBack : Tokens.CardBack;
            border = _hover ? Tokens.BorderHover : Tokens.Border;
            fore = Tokens.Text;
        }

        using (var path = RoundedGeometry.CreateRoundedPath(rect, Tokens.RadiusControl * DpiScale))
        using (var brush = new SolidBrush(fill))
        using (var pen = new Pen(border, 1f))
        {
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }

        var textRect = new Rectangle(Tokens.Sm, 0, Math.Max(0, Width - Tokens.Sm * 2), Height);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            fore,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

        if (Focused && ShowFocusCues)
        {
            var ring = Rectangle.Inflate(rect, -Tokens.FocusRingInset, -Tokens.FocusRingInset);
            var ringColor = _kind == ThemeButtonKind.Primary ? Tokens.FocusRingOnAccent : Tokens.Accent;
            using var ringPath = RoundedGeometry.CreateRoundedPath(ring, Tokens.FocusRingRadius * DpiScale);
            using var ringPen = new Pen(ringColor, 1f);
            g.DrawPath(ringPen, ringPath);
        }
    }
}
