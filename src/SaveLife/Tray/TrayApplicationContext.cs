using SaveLife.Models;
using SaveLife.Services;
using SaveLife.UI;
using SaveLife.UI.Theme;

namespace SaveLife.Tray;

/// <summary>托盘常驻上下文：装配配置、节假日、调度与动作分发，并提供托盘菜单。</summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly AppPaths _paths;
    private readonly ConfigStore _store;
    private readonly HolidayService _holidays;
    private readonly ActionDispatcher _dispatcher;
    private readonly ReminderScheduler _scheduler;

    // 用于把调度线程的回调 marshal 到 UI 线程（隐藏控件仅提供消息句柄）。
    private readonly Control _anchor = new();

    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _pauseMenuItem;

    // 当前已打开的设置窗口；双击托盘图标期间模态消息循环仍会派发新事件，
    // 用它做重入保护，避免叠开多个设置页。
    private SettingsForm? _settingsForm;

    private AppConfig _config;
    private readonly AppState _state;
    private readonly HttpHolidayFetcher _holidayFetcher;

    private System.Threading.Timer? _dailyTimer;

    public TrayApplicationContext()
    {
        _paths = new AppPaths();
        _paths.EnsureRoot();

        _store = new ConfigStore(_paths);
        _config = _store.LoadConfig();
        _state = _store.LoadState();

        _holidayFetcher = new HttpHolidayFetcher();
        _holidays = new HolidayService(_paths, _holidayFetcher);
        _dispatcher = new ActionDispatcher();
        _scheduler = new ReminderScheduler(_config, _state, () => DateTime.Now, _holidays.IsWorkday);

        _scheduler.ReminderDue += OnReminderDue;
        _scheduler.StateChanged += OnStateChanged;

        _ = _anchor.Handle; // 在 UI 线程强制创建消息句柄，供 BeginInvoke 使用。

        _pauseMenuItem = new ToolStripMenuItem();
        _pauseMenuItem.Click += (_, _) => TogglePause();

        var menu = new ContextMenuStrip
        {
            Renderer = new ThemeMenuRenderer(),
            Font = Tokens.UiFont,
            BackColor = Tokens.CardBack,
            ForeColor = Tokens.Text,
        };
        menu.Items.Add(_pauseMenuItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("设置...", null, (_, _) => OpenSettings()));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("退出", null, (_, _) => ExitApp()));

        _notifyIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "保存生活",
            Visible = true,
            ContextMenuStrip = menu,
        };
        _notifyIcon.DoubleClick += (_, _) => OpenSettings();

        UpdatePauseMenuText();

        _scheduler.Start();
        _ = RefreshHolidaysAsync();

        // 每日校验节假日数据（受损/跨年时补拉），并触发重算；单次唤醒，占用可忽略。
        _dailyTimer = new System.Threading.Timer(_ => _ = RefreshHolidaysAsync(), null, TimeSpan.FromHours(24), TimeSpan.FromHours(24));
    }

    private void OnReminderDue(ReminderItem item) => PostToUi(() => _dispatcher.Dispatch(item, _config));

    private void OnStateChanged() => _store.SaveState(_state);

    private void TogglePause()
    {
        _state.Paused = !_state.Paused;
        _scheduler.SetPaused(_state.Paused);
        UpdatePauseMenuText();
        _store.SaveState(_state);
    }

    private void UpdatePauseMenuText() => _pauseMenuItem.Text = _state.Paused ? "继续" : "暂停";

    private void OpenSettings()
    {
        // 已有设置窗口时（如连续双击托盘图标），激活并前置它，而不是再开一个。
        if (_settingsForm is not null)
        {
            if (_settingsForm.WindowState == FormWindowState.Minimized)
            {
                _settingsForm.WindowState = FormWindowState.Normal;
            }

            _settingsForm.Activate();
            _settingsForm.BringToFront();
            return;
        }

        var form = new SettingsForm(_config, StartupRegistrar.IsEnabled());
        _settingsForm = form;
        try
        {
            if (form.ShowDialog() != DialogResult.OK)
            {
                return;
            }

            _config = form.ResultConfig;
            try
            {
                _store.SaveConfig(_config);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"保存配置失败：{ex.Message}", "保存生活", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            if (!StartupRegistrar.SetEnabled(form.ResultAutoStart))
            {
                MessageBox.Show("无法写入开机自启注册表（可能被系统策略限制）。", "保存生活", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            // 用新配置对象驱动调度重算（不原地修改调度器持有的实例，避免并发读到半更新状态）。
            _scheduler.UpdateConfig(_config);
        }
        finally
        {
            _settingsForm = null;
            form.Dispose();
        }
    }

    private async Task RefreshHolidaysAsync()
    {
        var now = DateTime.Now;
        var years = new List<int> { now.Year };
        if (now.Month >= 11)
        {
            // 年末预取次年，保证跨年后仍有数据。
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
                // 忽略：退化为周一~周五。
            }
        }

        PostToUi(() => _scheduler.RequestRecompute());
    }

    private void PostToUi(Action action)
    {
        try
        {
            if (_anchor.IsHandleCreated)
            {
                _anchor.BeginInvoke(action);
            }
        }
        catch
        {
            // 句柄已释放（退出流程中）：丢弃，避免在无消息循环的线程上创建窗体。
        }
    }

    private void ExitApp()
    {
        _dailyTimer?.Dispose();
        _dailyTimer = null;

        _scheduler.Stop();
        _scheduler.Dispose();

        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _anchor.Dispose();
        _holidayFetcher.Dispose();

        ExitThread();
    }
}
