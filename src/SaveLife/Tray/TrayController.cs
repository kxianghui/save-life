using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using SaveLife.Models;
using SaveLife.Services;
using SaveLife.UI;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;
using Timer = System.Threading.Timer;
using WindowState = System.Windows.WindowState;

namespace SaveLife.Tray;

/// <summary>托盘常驻控制器：装配配置、节假日、调度与动作分发，提供托盘图标、自绘托盘菜单与设置窗口。</summary>
internal sealed class TrayController : IDisposable
{
    private readonly AppPaths _paths;
    private readonly ConfigStore _store;
    private readonly HolidayService _holidays;
    private readonly HttpHolidayFetcher _holidayFetcher;
    private readonly ActionDispatcher _dispatcher;
    private readonly ReminderScheduler _scheduler;
    private readonly NotifyIcon _notifyIcon;

    private AppConfig _config;
    private readonly AppState _state;
    private Timer? _dailyTimer;

    private TrayMenuWindow? _trayMenu;
    private SettingsWindow? _settingsWindow;
    private bool _disposed;

    public TrayController()
    {
        _paths = new AppPaths();
        _paths.EnsureRoot();

        _store = new ConfigStore(_paths);
        _config = _store.LoadConfig();
        _state = _store.LoadState();

        _holidayFetcher = new HttpHolidayFetcher();
        _holidays = new HolidayService(_paths, _holidayFetcher);
        _dispatcher = new ActionDispatcher();
        _scheduler = new ReminderScheduler(_config, _state, () => DateTime.Now, IsEffectiveWorkday);

        _scheduler.ReminderDue += OnReminderDue;
        _scheduler.StateChanged += OnStateChanged;

        _notifyIcon = new NotifyIcon
        {
            Icon = LoadTrayIcon(),
            Text = "Save Life",
            Visible = true,
        };
        _notifyIcon.MouseUp += OnNotifyIconMouseUp;
        _notifyIcon.DoubleClick += (_, _) => OpenSettings();

        _scheduler.Start();
        _ = RefreshHolidaysAsync();

        // 每天校验节假日数据（跨年/变更时自动加载新一年数据并重算）；后台线程唤醒，占用可忽略。
        _dailyTimer = new Timer(_ => _ = RefreshHolidaysAsync(), null, TimeSpan.FromHours(24), TimeSpan.FromHours(24));
    }

    public event EventHandler? ExitRequested;

    /// <summary>从嵌入资源加载托盘图标；失败时回退系统默认图标。</summary>
    private static Icon LoadTrayIcon()
    {
        try
        {
            using var stream = typeof(TrayController).Assembly.GetManifestResourceStream("SaveLife.Assets.app.ico");
            if (stream is not null)
            {
                return new Icon(stream, System.Windows.Forms.SystemInformation.SmallIconSize);
            }
        }
        catch
        {
            // 图标资源缺失时回退系统默认图标。
        }

        return SystemIcons.Application;
    }

    private void OnReminderDue(ReminderItem item) => PostToUi(() => _dispatcher.Dispatch(item, _config));

    /// <summary>生效的工作日判定：关闭节假日判断后，每天都视为工作日。</summary>
    private bool IsEffectiveWorkday(DateOnly date) =>
        !_config.HolidayCheckEnabled || _holidays.IsWorkday(date);

    private void OnStateChanged() => _store.SaveState(_state);

    private void OnNotifyIconMouseUp(object? sender, System.Windows.Forms.MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right)
        {
            return;
        }

        ShowTrayMenu();
    }

    private void ShowTrayMenu()
    {
        if (_disposed)
        {
            return;
        }

        CloseTrayMenu();
        var menu = new TrayMenuWindow(_state.Paused, GetStatusLine(), TogglePause, OpenSettings, Exit);
        _trayMenu = menu;
        menu.Closed += (_, _) =>
        {
            if (ReferenceEquals(_trayMenu, menu))
            {
                _trayMenu = null;
            }
        };
        menu.Show();
    }

    private void CloseTrayMenu()
    {
        if (_trayMenu is { IsVisible: true } menu)
        {
            menu.Close();
        }

        _trayMenu = null;
    }

    private string GetStatusLine()
    {
        if (_state.Paused)
        {
            return "已暂停";
        }

        var now = DateTime.Now;
        var next = ReminderScheduler.ComputeEarliestFire(now, _config, IsEffectiveWorkday, paused: false);
        if (next is null)
        {
            return "运行中";
        }

        var time = next.Value.ToString("HH:mm", CultureInfo.InvariantCulture);
        return next.Value.Date == now.Date
            ? $"运行中 · 下次提醒 {time}"
            : $"运行中 · 下次提醒 {next.Value.Month}/{next.Value.Day} {time}";
    }

    private void TogglePause()
    {
        _state.Paused = !_state.Paused;
        _scheduler.SetPaused(_state.Paused);
        _store.SaveState(_state);
    }

    private bool TogglePauseAndReadState()
    {
        TogglePause();
        return _state.Paused;
    }

    private void OpenSettings()
    {
        if (_disposed)
        {
            return;
        }

        if (_settingsWindow is not null)
        {
            if (_settingsWindow.WindowState == WindowState.Minimized)
            {
                _settingsWindow.WindowState = WindowState.Normal;
            }

            _settingsWindow.Activate();
            return;
        }

        var window = new SettingsWindow(_config, _state.Paused, StartupRegistrar.IsEnabled(), OnItemsChanged, OnSettingsSaved, TogglePauseAndReadState);
        _settingsWindow = window;
        try
        {
            window.ShowDialog();
        }
        finally
        {
            _settingsWindow = null;
        }
    }

    /// <summary>提醒列表变更即时生效：写回内存配置、持久化并重算调度。</summary>
    private void OnItemsChanged(List<ReminderItem> items)
    {
        _config.Items = items;
        SaveConfigAndUpdateScheduler();
    }

    /// <summary>基础设置点击保存后即时生效（不关闭设置窗口）。</summary>
    private void OnSettingsSaved(AppConfig config)
    {
        _config = config;
        SaveConfigAndUpdateScheduler();
    }

    private void SaveConfigAndUpdateScheduler()
    {
        try
        {
            _store.SaveConfig(_config);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"保存配置失败：{ex.Message}", "Save Life", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
        }

        // 应用新配置并重算（按新间隔重新求最早网格点）。
        _scheduler.UpdateConfig(_config);
    }

    private async Task RefreshHolidaysAsync()
    {
        var now = DateTime.Now;
        var years = new List<int> { now.Year };
        if (now.Month >= 11)
        {
            // 年末预取次年，保证元旦后仍有数据。
            years.Add(now.Year + 1);
        }

        foreach (var year in years)
        {
            try
            {
                await _holidays.EnsureYearLoadedAsync(year).ConfigureAwait(false);
            }
            catch
            {
                // 失败时退化为周一~周五。
            }
        }

        PostToUi(() => _scheduler.RequestRecompute());
    }

    private void PostToUi(Action action)
    {
        try
        {
            if (_disposed)
            {
                return;
            }

            var app = Application.Current;
            if (app is null)
            {
                return;
            }

            if (app.CheckAccess())
            {
                action();
            }
            else
            {
                app.Dispatcher.BeginInvoke(action);
            }
        }
        catch
        {
            // 窗口已关闭或退出过程中：忽略，避免在定时器线程上抛异常。
        }
    }

    private void Exit()
    {
        if (_disposed)
        {
            return;
        }

        Dispose();
        ExitRequested?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _dailyTimer?.Dispose();
        _dailyTimer = null;

        _scheduler.Stop();
        _scheduler.Dispose();

        CloseTrayMenu();
        if (_settingsWindow is { IsVisible: true } settings)
        {
            settings.Close();
        }

        _settingsWindow = null;

        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _holidayFetcher.Dispose();
    }
}
