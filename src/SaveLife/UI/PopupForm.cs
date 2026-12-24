using System.Drawing.Drawing2D;
using System.Media;
using SaveLife.UI.Theme;

namespace SaveLife.UI;

/// <summary>
/// 固定样式的提醒卡片：屏幕右下角浮出、始终置顶、不抢占焦点；
/// 默认手动关闭，可选 N 秒后自动关闭，可选轻提示音。
/// 外观为浅色圆角卡片（DESIGN_TOKENS.md 的 CardBack / Border / Text）。
/// </summary>
internal sealed class PopupForm : Form
{
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WS_EX_TOOLWINDOW = 0x00000080;

    private const int CardWidth = 360;
    private const int CardHeight = 132;
    private const int ScreenMargin = 16;
    private const int StackGap = 8;

    // 复用字体，避免每张卡片泄漏 GDI+ 字体句柄（主题字体为进程级静态，仅创建一次）。
    private static readonly Font CloseFont = new("Segoe UI", 12f, FontStyle.Bold);

    private readonly int _autoCloseSeconds;
    private readonly int _stackIndex;
    private System.Windows.Forms.Timer? _autoCloseTimer;

    public PopupForm(string text, int autoCloseSeconds, bool soundEnabled, int stackIndex = 0)
    {
        _autoCloseSeconds = autoCloseSeconds;
        _stackIndex = stackIndex;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Tokens.CardBack;
        DoubleBuffered = true;
        Font = Tokens.UiFont;
        Size = new Size(CardWidth, CardHeight);
        Padding = new Padding(Tokens.Lg, Tokens.Lg, 44, Tokens.Lg);

        var label = new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            ForeColor = Tokens.Text,
            BackColor = Tokens.CardBack,
            Font = Tokens.PopupTitleFont,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            UseMnemonic = false, // 自定义文案可能含 &，不能当作助记符吞掉。
        };

        var closeButton = new Button
        {
            Text = "×",
            FlatStyle = FlatStyle.Flat,
            Size = new Size(28, 28),
            Location = new Point(CardWidth - 36, 8),
            BackColor = Tokens.CardBack,
            ForeColor = Tokens.Muted,
            Font = CloseFont,
            TabStop = false,
            Cursor = Cursors.Hand,
        };
        closeButton.FlatAppearance.BorderSize = 0;
        closeButton.FlatAppearance.MouseOverBackColor = Tokens.HoverBack;
        closeButton.Click += (_, _) => Close();

        Controls.Add(label);
        Controls.Add(closeButton);

        if (soundEnabled)
        {
            SystemSounds.Asterisk.Play();
        }
    }

    // 置顶但不夺取当前窗口焦点。
    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
            return cp;
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        PositionBottomRight();

        if (_autoCloseSeconds > 0)
        {
            _autoCloseTimer = new System.Windows.Forms.Timer { Interval = _autoCloseSeconds * 1000 };
            _autoCloseTimer.Tick += (_, _) =>
            {
                _autoCloseTimer!.Stop();
                Close();
            };
            _autoCloseTimer.Start();
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ApplyRoundedRegion();
    }

    private float DpiScale => DeviceDpi / 96f;

    private void ApplyRoundedRegion()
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
        base.OnPaint(e);

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // 边框内缩 1px、圆角取 radius-1，避免被圆角 Region 裁切导致四角缺失。
        var borderRect = new RectangleF(0.5f, 0.5f, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
        using var path = RoundedGeometry.CreateRoundedPath(borderRect, (Tokens.RadiusCard - 1) * DpiScale);
        using var pen = new Pen(Tokens.Border, 1f);
        g.DrawPath(pen, path);
    }

    private void PositionBottomRight()
    {
        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
        var x = area.Right - Width - ScreenMargin;
        var y = area.Bottom - Height - ScreenMargin - (_stackIndex * (Height + StackGap));

        // 堆叠过多时钳制在屏幕顶部，至少可见。
        var minY = area.Top + ScreenMargin;
        if (y < minY)
        {
            y = minY;
        }

        Location = new Point(x, y);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _autoCloseTimer?.Dispose();
        }

        base.Dispose(disposing);
    }
}
