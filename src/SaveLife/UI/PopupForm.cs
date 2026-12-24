using System.Media;
using System.Runtime.InteropServices;
using SaveLife.UI.Theme;

namespace SaveLife.UI;

/// <summary>
/// 固定样式的提醒卡片：屏幕右下角浮出、始终置顶、不抢占焦点；
/// 默认手动关闭，可选 N 秒后自动关闭，可选轻提示音。
/// 外观为浅色圆角卡片（DESIGN_TOKENS.md 的 CardBack / Border / Text）。
/// 圆角由 Windows 11 DWM 原生绘制（抗锯齿无锯齿），旧系统退化为直角。
/// </summary>
internal sealed class PopupForm : Form
{
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WS_EX_TOOLWINDOW = 0x00000080;

    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;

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

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        TryEnableRoundedCorners();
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

    private void TryEnableRoundedCorners()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            return;
        }

        var pref = DWMWCP_ROUND;
        _ = DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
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
