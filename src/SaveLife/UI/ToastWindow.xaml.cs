using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using SaveLife.Models;

namespace SaveLife.UI;

/// <summary>
/// 桌面通知弹框（无边框圆角卡片）：屏幕右下角浮出、始终置顶、不抢占焦点；可 N 秒后自动关闭，可播提示音。
/// 三种形态（对应 design/popup.html 与 design/popup-web.html）：
/// 弹窗提醒（绿）、网页提醒·需点击确认（沙色 + 地址 + 「打开网页」按钮）、网页提醒·自动打开（沙色，仅文案）。
/// </summary>
public sealed partial class ToastWindow : Window
{
    private const int GwlExStyle = -20;
    private const int WsExNoActivate = 0x08000000;
    private const int WsExToolWindow = 0x00000080;

    private const double ShadowMargin = 28;
    private const double ScreenMargin = 16;
    private const double StackGap = 8;

    private readonly int _stackIndex;
    private readonly int _autoCloseSeconds;
    private string? _url;
    private DispatcherTimer? _autoCloseTimer;

    private ToastWindow(
        string kicker,
        string text,
        string? url,
        bool showUrl,
        bool showOpenButton,
        bool isWeb,
        int cardWidth,
        AppConfig config,
        int stackIndex)
    {
        InitializeComponent();

        _stackIndex = stackIndex;
        _autoCloseSeconds = config.PopupAutoCloseSeconds;
        _url = showOpenButton ? url : null;

        Card.Width = cardWidth;
        Kicker.Text = kicker;
        Message.Text = text;

        if (isWeb)
        {
            IconBox.Background = (Brush)FindResource("SandSoft");
            ToastIcon.Foreground = (Brush)FindResource("SandFore");
            ToastIcon.Data = (Geometry)FindResource("IcoGlobe");
        }
        else
        {
            IconBox.Background = (Brush)FindResource("AccentSoft");
            ToastIcon.Foreground = (Brush)FindResource("Accent");
            ToastIcon.Data = (Geometry)FindResource("IcoBell");
            ToastIcon.StrokeThickness = 1.7;
        }

        if (showUrl)
        {
            UrlText.Text = url ?? "";
            UrlRow.Visibility = Visibility.Visible;
        }

        if (showOpenButton)
        {
            Foot.Visibility = Visibility.Visible;
        }

        if (config.PopupSoundEnabled)
        {
            System.Media.SystemSounds.Asterisk.Play();
        }

        Loaded += (_, _) => PositionBottomRight();
        SizeChanged += (_, _) => PositionBottomRight();
    }

    public static ToastWindow CreatePopup(string text, AppConfig config, int stackIndex) =>
        new("Save Life · 提醒", text, url: null, showUrl: false, showOpenButton: false, isWeb: false,
            cardWidth: 384, config, stackIndex);

    public static ToastWindow CreateWebConfirm(string text, string url, AppConfig config, int stackIndex) =>
        new("Save Life · 网页提醒", text, url, showUrl: true, showOpenButton: true, isWeb: true,
            cardWidth: 400, config, stackIndex);

    public static ToastWindow CreateWebAuto(string text, AppConfig config, int stackIndex) =>
        new("Save Life · 网页提醒", text, url: null, showUrl: false, showOpenButton: false, isWeb: true,
            cardWidth: 400, config, stackIndex);

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        // 置顶但不夺取焦点，且不出现在 Alt+Tab / 任务栏。
        var hwnd = new WindowInteropHelper(this).Handle;
        var exStyle = GetWindowLong(hwnd, GwlExStyle);
        SetWindowLong(hwnd, GwlExStyle, exStyle | WsExNoActivate | WsExToolWindow);
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);

        if (_autoCloseSeconds > 0)
        {
            _autoCloseTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(_autoCloseSeconds) };
            _autoCloseTimer.Tick += (_, _) =>
            {
                _autoCloseTimer!.Stop();
                Close();
            };
            _autoCloseTimer.Start();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _autoCloseTimer?.Stop();
        _autoCloseTimer = null;
        base.OnClosed(e);
    }

    private void PositionBottomRight()
    {
        if (ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        var area = SystemParameters.WorkArea;
        var cardWidth = ActualWidth - ShadowMargin * 2;
        var cardHeight = ActualHeight - ShadowMargin * 2;

        // 卡片（不含投影边距）距主屏工作区右下角 16px，按打开顺序向上堆叠。
        var x = area.Right - ScreenMargin - cardWidth - ShadowMargin;
        var y = area.Bottom - ScreenMargin - cardHeight - ShadowMargin - (_stackIndex * (cardHeight + StackGap));

        var minY = area.Top - ShadowMargin;
        if (y < minY)
        {
            y = minY;
        }

        Left = x;
        Top = y;
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnOpenClick(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_url))
        {
            Services.ActionDispatcher.OpenUrl(_url);
        }

        Close();
    }

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
}
