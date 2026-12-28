using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace SaveLife.UI;

/// <summary>托盘右键菜单（自绘圆角卡片，对应 design/tray-menu.html）。点击外部自动关闭。</summary>
public sealed partial class TrayMenuWindow : Window
{
    private const double ShadowMargin = 24;
    private const double ScreenEdgeMargin = 8;
    private const uint MonitorDefaultToNearest = 2;

    private readonly Action _onPause;
    private readonly Action _onSettings;
    private readonly Action _onExit;
    private bool _closing;

    public TrayMenuWindow(bool paused, string statusLine, Action onPause, Action onSettings, Action onExit)
    {
        InitializeComponent();

        _onPause = onPause;
        _onSettings = onSettings;
        _onExit = onExit;

        PauseText.Text = paused ? "继续" : "暂停";
        PauseIcon.Data = (Geometry)FindResource(paused ? "IcoPlay" : "IcoPause");
        StatusText.Text = statusLine;
        StatusDot.Fill = (Brush)FindResource(paused ? "Muted" : "Success");

        Loaded += (_, _) => PositionNearTray();
    }

    private void PositionNearTray()
    {
        // 与系统右键菜单一致：以光标（即托盘图标位置）为锚点向左上方展开，
        // 并约束在光标所在显示器的工作区内，兼容多屏与不同任务栏位置。
        var cardWidth = ActualWidth - ShadowMargin * 2;
        var cardHeight = ActualHeight - ShadowMargin * 2;

        double cardLeft;
        double cardTop;
        if (TryGetCursorWorkArea(out var cursor, out var workLeft, out var workTop, out var workRight, out var workBottom))
        {
            var maxLeft = workRight - ScreenEdgeMargin - cardWidth;
            var maxTop = workBottom - ScreenEdgeMargin - cardHeight;
            cardLeft = Math.Max(workLeft + ScreenEdgeMargin, Math.Min(cursor.X - cardWidth, maxLeft));
            cardTop = Math.Max(workTop + ScreenEdgeMargin, Math.Min(cursor.Y - cardHeight, maxTop));
        }
        else
        {
            var area = SystemParameters.WorkArea;
            cardLeft = area.Right - ScreenEdgeMargin - cardWidth;
            cardTop = area.Bottom - ScreenEdgeMargin - cardHeight;
        }

        Left = cardLeft - ShadowMargin;
        Top = cardTop - ShadowMargin;

        Activate();
        Focus();
    }

    private bool TryGetCursorWorkArea(out Point cursor, out double left, out double top, out double right, out double bottom)
    {
        cursor = default;
        left = top = right = bottom = 0;

        if (!GetCursorPos(out var pt))
        {
            return false;
        }

        var monitor = MonitorFromPoint(pt, MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero)
        {
            return false;
        }

        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info))
        {
            return false;
        }

        cursor = DeviceToDip(new Point(pt.X, pt.Y));
        var tl = DeviceToDip(new Point(info.Work.Left, info.Work.Top));
        var br = DeviceToDip(new Point(info.Work.Right, info.Work.Bottom));
        left = tl.X;
        top = tl.Y;
        right = br.X;
        bottom = br.Y;
        return true;
    }

    private Point DeviceToDip(Point devicePoint)
    {
        var source = PresentationSource.FromVisual(this);
        return source?.CompositionTarget is { } target
            ? target.TransformFromDevice.Transform(devicePoint)
            : devicePoint;
    }

    private void OnDeactivated(object? sender, EventArgs e) => CloseOnce();

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            CloseOnce();
        }
    }

    private void OnPauseClick(object sender, RoutedEventArgs e)
    {
        CloseOnce();
        _onPause();
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        CloseOnce();
        _onSettings();
    }

    private void OnExitClick(object sender, RoutedEventArgs e)
    {
        CloseOnce();
        _onExit();
    }

    /// <summary>
    /// 关闭窗口。窗口关闭过程中系统会同步引发 Deactivated（再次调用 Close 会抛
    /// InvalidOperationException 并打断后续退出逻辑），因此用标志位保证只关闭一次。
    /// </summary>
    private void CloseOnce()
    {
        if (_closing)
        {
            return;
        }

        _closing = true;
        Close();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point32
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect32
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect32 Monitor;
        public Rect32 Work;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point32 point);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(Point32 point, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
}
