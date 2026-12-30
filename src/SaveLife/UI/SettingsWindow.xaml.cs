using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SaveLife.Models;
using SaveLife.Services;
using SaveLife.Tray;
using SaveLife.UI.Controls;

namespace SaveLife.UI;

/// <summary>
/// 设置窗口（对应 design/settings.html 与 design/settings-edit.html）：
/// 基础设置、提醒列表、开机自启，以及叠在其上的「编辑/添加提醒」弹框。
/// </summary>
public sealed partial class SettingsWindow : Window
{
    private const int AutoCloseMax = 60;
    // 折叠基础设置后，提醒列表自适应的上限由 4 行增至 5 行（行高 46 + 行距 2）
    private const double CollapsedListExtraHeight = 48;

    // 状态圆点光晕：运行中 Success @ 16%、已暂停 Muted @ 16%（派生半透明色，见 DESIGN_TOKENS.md §1.2）
    private static readonly SolidColorBrush RunningHaloBrush = new(Color.FromArgb(0x29, 0x3E, 0x8E, 0x5A));
    private static readonly SolidColorBrush PausedHaloBrush = new(Color.FromArgb(0x29, 0x73, 0x79, 0x6F));

    private static readonly KeySpline ThumbSpline = new(0.30, 1.28, 0.56, 1); // 轻微回弹
    private static readonly KeySpline EaseSpline = new(0.25, 0.1, 0.25, 1);   // CSS ease

    private readonly ObservableCollection<ReminderRowVm> _rows;
    private readonly Action<List<ReminderItem>> _itemsChanged;
    private readonly Action<AppConfig> _settingsSaved;
    private readonly Func<bool> _togglePause;
    private readonly double _expandedListMaxHeight;
    private bool _paused;
    private double _windowMinutes;
    private readonly int _legacyInterval;

    private int _editingIndex = -1;

    // 动作类型分段选择的状态
    private readonly SolidColorBrush _popupBrush;
    private readonly SolidColorBrush _webBrush;
    private bool _isWeb;
    private bool _isFixed;
    private Color _thumbColor;
    private Color _popupColor;
    private Color _webColor;
    private double _thumbX;
    private bool _thumbAnimating;
    private int _segGen;

    // 触发方式分段选择的状态
    private readonly SolidColorBrush _intervalBrush;
    private readonly SolidColorBrush _fixedBrush;
    private Color _intervalColor;
    private Color _fixedColor;
    private int _scheduleGen;

    // 确认/提示弹框的结果（仅在 UI 线程访问）。
    private TaskCompletionSource<bool>? _dialogResult;

    public SettingsWindow(AppConfig config, bool paused, bool autoStartEnabled,
        Action<List<ReminderItem>> itemsChanged, Action<AppConfig> settingsSaved, Func<bool> togglePause)
    {
        InitializeComponent();

        _itemsChanged = itemsChanged;
        _settingsSaved = settingsSaved;
        _togglePause = togglePause;
        _paused = paused;
        _windowMinutes = config.TryGetWindow(out var start, out var end) ? (end - start).TotalMinutes : 0;
        _legacyInterval = config.IntervalMinutes;
        _rows = new ObservableCollection<ReminderRowVm>(config.Items.Select(i => new ReminderRowVm(CloneItem(i))));
        ReminderList.ItemsSource = _rows;
        _expandedListMaxHeight = ReminderScroll.MaxHeight;

        WindowStartPill.Content = config.WindowStart;
        WindowEndPill.Content = config.WindowEnd;
        PickerControl.TimeChanged += OnPickerTimeChanged;
        SoundToggle.IsChecked = config.PopupSoundEnabled;
        HolidayToggle.IsChecked = config.HolidayCheckEnabled;
        AutoStartToggle.IsChecked = autoStartEnabled;
        AutoCloseInput.Value = Math.Clamp(config.PopupAutoCloseSeconds, 0, AutoCloseMax);

        ApplyPausedState();

        var mutedColor = (Color)FindResource("MutedColor");
        _popupBrush = new SolidColorBrush(mutedColor);
        _webBrush = new SolidColorBrush(mutedColor);
        SegPopupText.Foreground = _popupBrush;
        SegPopupIcon.Foreground = _popupBrush;
        SegWebText.Foreground = _webBrush;
        SegWebIcon.Foreground = _webBrush;
        _popupColor = mutedColor;
        _webColor = mutedColor;
        _intervalBrush = new SolidColorBrush(mutedColor);
        _fixedBrush = new SolidColorBrush(mutedColor);
        SegIntervalText.Foreground = _intervalBrush;
        SegFixedText.Foreground = _fixedBrush;
        _intervalColor = mutedColor;
        _fixedColor = mutedColor;
        _thumbColor = (Color)FindResource("AccentSoftColor");
        SegThumbBrush.Color = _thumbColor;
    }

    private static ReminderItem CloneItem(ReminderItem source) => new()
    {
        Text = source.Text,
        Action = source.Action,
        TargetUrl = source.TargetUrl,
        ScheduleKind = source.ScheduleKind,
        IntervalMinutes = source.IntervalMinutes,
        TimeOfDay = source.TimeOfDay,
        Enabled = source.Enabled,
        RequireConfirm = source.RequireConfirm,
        PopupAutoCloseSeconds = source.PopupAutoCloseSeconds,
    };

    // ===== 窗口级交互 =====

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
        {
            return;
        }

        e.Handled = true;
        if (PickerLayer.Visibility == Visibility.Visible)
        {
            CloseTimePicker();
        }
        else if (DialogCard.Visibility == Visibility.Visible)
        {
            CompleteDialog(false);
        }
        else if (ModalCard.Visibility == Visibility.Visible)
        {
            CloseModal();
        }
        else
        {
            Close();
        }
    }

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseDown(e);

        // 点击当前获得键盘焦点的输入框之外任意位置时，让输入框失去焦点
        // （大部分按钮/开关等控件 Focusable=False，WPF 默认不会因点击它们转移键盘焦点）
        if (Keyboard.FocusedElement is FrameworkElement focused)
        {
            var point = e.GetPosition(focused);
            var insideFocused = point.X >= 0 && point.Y >= 0
                && point.X <= focused.ActualWidth && point.Y <= focused.ActualHeight;
            if (!insideFocused)
            {
                Keyboard.ClearFocus();
            }
        }
    }

    private void OnHeaderMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed)
        {
            return;
        }

        // 弹框打开时不做窗口拖动（点击遮罩不应拖走设置窗口）。
        if (Scrim.Visibility == Visibility.Visible || DialogScrim.Visibility == Visibility.Visible)
        {
            return;
        }

        // 仅顶部标题栏带（含四周圆角留白）可拖动窗口。
        var headerBottom = HeaderBar.TranslatePoint(new Point(0, HeaderBar.ActualHeight), this).Y;
        if (e.GetPosition(this).Y > headerBottom)
        {
            return;
        }

        // 标题栏内的按钮（如关闭按钮）不触发拖动。
        for (var d = e.OriginalSource as DependencyObject; d is not null; d = GetParent(d))
        {
            if (d is System.Windows.Controls.Primitives.ButtonBase)
            {
                return;
            }
        }

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // 鼠标已松开时忽略。
        }
    }

    private static DependencyObject? GetParent(DependencyObject source) =>
        source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);

    private void OnHeaderCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnPauseToggleClick(object sender, RoutedEventArgs e)
    {
        _paused = _togglePause();
        ApplyPausedState();
    }

    /// <summary>按暂停状态刷新标题栏状态胶囊与暂停/继续切换按钮。</summary>
    private void ApplyPausedState()
    {
        StatusText.Text = _paused ? "已暂停" : "运行中";
        StatusDot.Fill = (Brush)FindResource(_paused ? "Muted" : "Success");
        StatusHalo.Fill = _paused ? PausedHaloBrush : RunningHaloBrush;
        StatusPill.Background = (Brush)FindResource(_paused ? "HoverBack" : "AccentSoft");
        StatusText.Foreground = (Brush)FindResource(_paused ? "Muted" : "Accent");
        PauseToggleText.Text = _paused ? "继续" : "暂停";
        PauseToggleIcon.Data = (Geometry)FindResource(_paused ? "IcoPlay" : "IcoPause");
        PauseToggleButton.ToolTip = _paused ? "继续提醒" : "暂停提醒";
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => Close();

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        AutoCloseInput.Commit();

        var startText = ((WindowStartPill.Content as string) ?? "").Trim();
        var endText = ((WindowEndPill.Content as string) ?? "").Trim();
        if (!AppConfig.TryParseWindow(startText, out var start) || !AppConfig.TryParseWindow(endText, out var end))
        {
            ShowWarning("工作时段格式必须为 HH:mm。");
            return;
        }

        var result = new AppConfig
        {
            IntervalMinutes = _legacyInterval,
            WindowStart = start.ToString("HH:mm", CultureInfo.InvariantCulture),
            WindowEnd = end.ToString("HH:mm", CultureInfo.InvariantCulture),
            PopupAutoCloseSeconds = Math.Clamp(AutoCloseInput.Value, 0, AutoCloseMax),
            PopupSoundEnabled = SoundToggle.IsChecked == true,
            HolidayCheckEnabled = HolidayToggle.IsChecked == true,
            Items = _rows.Select(row => CloneItem(row.Item)).ToList(),
        };

        if (!result.TryValidate(out var error))
        {
            ShowWarning(error!);
            return;
        }

        _windowMinutes = (end - start).TotalMinutes;
        _settingsSaved(result);
        _ = ShowDialogAsync("保存成功", "设置已保存并生效。", "知道了", showCancel: false, danger: false);
    }

    private void OnAutoStartToggleClick(object sender, RoutedEventArgs e)
    {
        var enabled = AutoStartToggle.IsChecked == true;
        if (StartupRegistrar.SetEnabled(enabled))
        {
            return;
        }

        // 写入失败时回退开关状态，避免界面与实际不一致。
        AutoStartToggle.IsChecked = !enabled;
        System.Windows.MessageBox.Show("无法写入开机自启注册表（可能被系统策略限制）。", "Save Life",
            MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void OnAdvancedToggleClick(object sender, RoutedEventArgs e)
    {
        var expanded = AdvancedSection.Visibility != Visibility.Visible;
        AdvancedSection.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        // 展开时列表上限 4 行；收起基础设置后列表多容纳 1 行，窗口高度随内容自适应
        ReminderScroll.MaxHeight = expanded ? _expandedListMaxHeight : _expandedListMaxHeight + CollapsedListExtraHeight;
        AdvancedChevronRotate.Angle = expanded ? 180 : 0;
        AdvancedToggleButton.ToolTip = expanded ? "收起" : "更多设置";
    }

    private void ShowWarning(string message) =>
        _ = ShowDialogAsync("提示", message, "知道了", showCancel: false, danger: false);

    private void OnAboutClick(object sender, RoutedEventArgs e)
    {
        var version = typeof(App).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
        var developerLink = CreateLink("xianghui", "https://github.com/kxianghui/save-life");
        var sourceLink = CreateLink("holiday-cn（NateScarlet）", "https://github.com/NateScarlet/holiday-cn");
        Inline[] inlines =
        [
            new Run("工作间隙，起身休息一下。"),
            new LineBreak(),
            new LineBreak(),
            new Run($"版本：{version}"),
            new LineBreak(),
            new Run("开发者："),
            developerLink,
            new LineBreak(),
            new Run("节假日数据："),
            sourceLink,
        ];
        _ = ShowDialogAsync("关于 Save Life", string.Empty, "知道了", showCancel: false, danger: false, inlines);
    }

    private Hyperlink CreateLink(string text, string url)
    {
        var link = new Hyperlink(new Run(text))
        {
            NavigateUri = new Uri(url),
            Foreground = (Brush)FindResource("Accent"),
            TextDecorations = TextDecorations.Underline,
            Cursor = Cursors.Hand,
        };
        link.RequestNavigate += (_, args) =>
        {
            ActionDispatcher.OpenUrl(args.Uri.AbsoluteUri);
            args.Handled = true;
        };
        return link;
    }

    // ===== 提醒列表 =====

    private void OnAddItemClick(object sender, RoutedEventArgs e) =>
        OpenModal(-1, new ReminderItem { IntervalMinutes = 30, Enabled = true, RequireConfirm = true });

    private void OnEditItemClick(object sender, RoutedEventArgs e)
    {
        var vm = (ReminderRowVm)((Button)sender).DataContext;
        OpenModal(_rows.IndexOf(vm), CloneItem(vm.Item));
    }

    private async void OnDeleteItemClick(object sender, RoutedEventArgs e)
    {
        var vm = (ReminderRowVm)((Button)sender).DataContext;
        var confirmed = await ShowDialogAsync("删除提醒", $"确定删除提醒「{vm.Text}」吗？", "删除", showCancel: true, danger: true);
        if (confirmed)
        {
            _rows.Remove(vm);
            NotifyItemsChanged();
        }
    }

    /// <summary>提醒列表变更后立即应用并持久化（不依赖设置页的保存按钮）。</summary>
    private void NotifyItemsChanged() =>
        _itemsChanged(_rows.Select(row => CloneItem(row.Item)).ToList());

    // ===== 确认 / 提示弹框 =====

    private async Task<bool> ShowDialogAsync(string title, string message, string confirmText, bool showCancel, bool danger,
        Inline[]? inlines = null)
    {
        CloseTimePicker();
        _dialogResult?.TrySetResult(false);

        var tcs = new TaskCompletionSource<bool>();
        _dialogResult = tcs;

        DialogTitle.Text = title;
        DialogMessage.Inlines.Clear();
        if (inlines != null)
        {
            foreach (var inline in inlines)
            {
                DialogMessage.Inlines.Add(inline);
            }
        }
        else
        {
            DialogMessage.Text = message;
        }
        DialogCancelButton.Visibility = showCancel ? Visibility.Visible : Visibility.Collapsed;
        DialogConfirmButton.Content = confirmText;
        DialogConfirmButton.Style = (Style)FindResource(danger ? "DangerButton" : "PrimaryButton");
        DialogScrim.Visibility = Visibility.Visible;
        DialogCard.Visibility = Visibility.Visible;

        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => DialogConfirmButton.Focus()));

        var result = await tcs.Task;
        DialogScrim.Visibility = Visibility.Collapsed;
        DialogCard.Visibility = Visibility.Collapsed;
        if (ReferenceEquals(_dialogResult, tcs))
        {
            _dialogResult = null;
        }

        return result;
    }

    private void OnDialogConfirmClick(object sender, RoutedEventArgs e) => CompleteDialog(true);

    private void OnDialogCancelClick(object sender, RoutedEventArgs e) => CompleteDialog(false);

    private void CompleteDialog(bool result) => _dialogResult?.TrySetResult(result);

    protected override void OnClosed(EventArgs e)
    {
        CloseTimePicker();
        CompleteDialog(false);
        base.OnClosed(e);
    }

    private void OnToggleItemClick(object sender, RoutedEventArgs e)
    {
        var vm = (ReminderRowVm)((Button)sender).DataContext;
        vm.Item.Enabled = !vm.Item.Enabled;
        vm.Refresh();
        NotifyItemsChanged();
    }

    // ===== 编辑提醒弹框 =====

    private void OpenModal(int index, ReminderItem item)
    {
        CloseTimePicker();
        _editingIndex = index;
        ModalTitle.Text = index < 0 ? "添加提醒" : "编辑提醒";

        TextInputBox.Text = item.Text;
        TextInputBox.Tag = null;
        UpdateTextCounter();
        UrlInput.Text = item.TargetUrl ?? "";
        ConfirmToggle.IsChecked = item.RequireConfirm;
        IntervalInput.Value = item.IntervalMinutes > 0 ? item.IntervalMinutes : 30;
        ModalAutoCloseInput.Value = Math.Clamp(item.PopupAutoCloseSeconds, ReminderItem.AutoCloseMin, ReminderItem.AutoCloseMax);
        TimePill.Content = AppConfig.TryParseTime(item.TimeOfDay, out var fixedTime)
            ? fixedTime.ToString("HH:mm", CultureInfo.InvariantCulture)
            : "08:30";
        SetScheduleKind(item.ScheduleKind == ReminderScheduleKind.FixedTime);

        var web = item.Action == ReminderAction.OpenUrl;
        Scrim.Visibility = Visibility.Visible;
        ModalCard.Visibility = Visibility.Visible;
        UpdateModalMinHeight();
        SetSegment(web, animate: false);
        SetUrlFieldVisible(web);

        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            TextInputBox.Focus();
            TextInputBox.CaretIndex = TextInputBox.Text.Length;
        }));
    }

    private void CloseModal()
    {
        CloseTimePicker();
        _editingIndex = -1;
        Scrim.Visibility = Visibility.Collapsed;
        ModalCard.Visibility = Visibility.Collapsed;
        UpdateModalMinHeight();
    }

    // 窗口高度随内容自适应，提醒少时可能比编辑弹框矮；编辑弹框显示期间用 MinHeight 撑到最大高度，避免弹框被裁切
    private void UpdateModalMinHeight() =>
        MinHeight = ModalCard.Visibility == Visibility.Visible ? MaxHeight : 0;

    private void OnModalCloseClick(object sender, RoutedEventArgs e) => CloseModal();

    private void OnModalSaveClick(object sender, RoutedEventArgs e)
    {
        IntervalInput.Commit();
        ModalAutoCloseInput.Commit();

        var text = TextInputBox.Text.Trim();
        if (text.Length == 0)
        {
            TextInputBox.Tag = "Error";
            TextInputBox.Focus();
            return;
        }

        if (text.Length > ReminderItem.TextMaxLength)
        {
            ShowWarning($"文案不能超过 {ReminderItem.TextMaxLength} 个字。");
            TextInputBox.Focus();
            return;
        }

        var url = UrlInput.Text.Trim();
        if (_isWeb && url.Length == 0)
        {
            ShowWarning("“打开网页”的提醒必须填写地址。");
            UrlInput.Focus();
            return;
        }

        string? timeOfDay = null;
        if (_isFixed)
        {
            if (!AppConfig.TryParseTime(TimePill.Content as string, out var parsedTime))
            {
                ShowWarning("定点提醒的时刻格式必须为 HH:mm。");
                return;
            }

            timeOfDay = parsedTime.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        var interval = _isFixed ? 0 : Math.Clamp(IntervalInput.Value, 1, ReminderItem.IntervalMaxMinutes);
        if (!_isFixed && _windowMinutes > 0 && interval >= _windowMinutes)
        {
            ShowWarning("每条提醒的间隔必须小于工作时段长度。");
            IntervalInput.Focus();
            return;
        }

        var isNew = _editingIndex < 0;
        var target = isNew ? new ReminderItem() : _rows[_editingIndex].Item;
        target.Text = text;
        target.Action = _isWeb ? ReminderAction.OpenUrl : ReminderAction.Popup;
        target.TargetUrl = _isWeb ? url : null;
        target.RequireConfirm = ConfirmToggle.IsChecked == true;
        target.ScheduleKind = _isFixed ? ReminderScheduleKind.FixedTime : ReminderScheduleKind.Interval;
        target.TimeOfDay = timeOfDay;
        target.PopupAutoCloseSeconds = Math.Clamp(ModalAutoCloseInput.Value, ReminderItem.AutoCloseMin, ReminderItem.AutoCloseMax);
        if (!_isFixed)
        {
            target.IntervalMinutes = interval;
        }

        if (isNew)
        {
            _rows.Add(new ReminderRowVm(target));
        }
        else
        {
            _rows[_editingIndex].Refresh();
        }

        NotifyItemsChanged();
        CloseModal();
    }

    private void OnTextInputChanged(object sender, TextChangedEventArgs e)
    {
        if (TextInputBox.Text.Trim().Length > 0)
        {
            TextInputBox.Tag = null;
        }

        UpdateTextCounter();
    }

    private void UpdateTextCounter()
    {
        if (TextCounter is null || TextPlaceholder is null)
        {
            return;
        }

        var length = TextInputBox.Text.Length;
        TextCounter.Text = $"{length} / {ReminderItem.TextMaxLength}";
        var atLimit = length >= ReminderItem.TextMaxLength;
        TextCounter.Foreground = (Brush)FindResource(atLimit ? "Accent" : "Muted");
        TextCounter.FontWeight = atLimit ? FontWeights.SemiBold : FontWeights.Normal;
        TextPlaceholder.Visibility = length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // ===== 动作类型：分段选择（滑块回弹 + 颜色延迟切换） =====

    private void OnSegPopupClick(object sender, RoutedEventArgs e)
    {
        if (!_isWeb)
        {
            return;
        }

        SetSegment(web: false, animate: true);
        SetUrlFieldVisible(false);
    }

    private void OnSegWebClick(object sender, RoutedEventArgs e)
    {
        if (_isWeb)
        {
            return;
        }

        SetSegment(web: true, animate: true);
        SetUrlFieldVisible(true);
    }

    private void OnSegGridSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var half = SegGrid.ActualWidth / 2;
        if (half <= 0)
        {
            return;
        }

        SegThumb.Width = half;
        if (!_thumbAnimating)
        {
            _thumbX = _isWeb ? half : 0;
            SegThumbTransform.BeginAnimation(TranslateTransform.XProperty, null);
            SegThumbTransform.X = _thumbX;
        }
    }

    private void SetSegment(bool web, bool animate)
    {
        _isWeb = web;
        SegPopupText.FontWeight = web ? FontWeights.Normal : FontWeights.SemiBold;
        SegWebText.FontWeight = web ? FontWeights.SemiBold : FontWeights.Normal;

        var thumbTo = (Color)FindResource(web ? "SandSoftColor" : "AccentSoftColor");
        var popupTo = (Color)FindResource(web ? "MutedColor" : "AccentColor");
        var webTo = (Color)FindResource(web ? "SandForeColor" : "MutedColor");

        var thumbFrom = _thumbColor;
        var popupFrom = _popupColor;
        var webFrom = _webColor;
        _thumbColor = thumbTo;
        _popupColor = popupTo;
        _webColor = webTo;

        var gen = ++_segGen;
        if (!animate)
        {
            _thumbAnimating = false;
            ApplyBrush(SegThumbBrush, thumbTo);
            ApplyBrush(_popupBrush, popupTo);
            ApplyBrush(_webBrush, webTo);
            SnapThumbX();
            return;
        }

        AnimateBrush(SegThumbBrush, thumbFrom, thumbTo, TimeSpan.FromSeconds(0.20), TimeSpan.FromSeconds(0.06), spline: null, gen, () => _segGen);
        AnimateBrush(_popupBrush, popupFrom, popupTo, TimeSpan.FromSeconds(0.18), TimeSpan.FromSeconds(0.07), EaseSpline, gen, () => _segGen);
        AnimateBrush(_webBrush, webFrom, webTo, TimeSpan.FromSeconds(0.18), TimeSpan.FromSeconds(0.07), EaseSpline, gen, () => _segGen);

        var half = SegGrid.ActualWidth / 2;
        if (half <= 0)
        {
            return;
        }

        SegThumb.Width = half;
        var target = web ? half : 0;
        var from = _thumbX;
        _thumbX = target;
        _thumbAnimating = true;

        var slide = new DoubleAnimationUsingKeyFrames
        {
            BeginTime = TimeSpan.FromSeconds(0.02),
            FillBehavior = FillBehavior.HoldEnd,
        };
        slide.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        slide.KeyFrames.Add(new SplineDoubleKeyFrame(target, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.32)), ThumbSpline));
        slide.Completed += (_, _) =>
        {
            if (gen != _segGen)
            {
                return;
            }

            _thumbAnimating = false;
            SegThumbTransform.BeginAnimation(TranslateTransform.XProperty, null);
            SegThumbTransform.X = target;
        };
        SegThumbTransform.BeginAnimation(TranslateTransform.XProperty, slide);
    }

    private static void ApplyBrush(SolidColorBrush brush, Color color)
    {
        brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
        brush.Color = color;
    }

    private void AnimateBrush(SolidColorBrush brush, Color from, Color to, TimeSpan duration, TimeSpan delay, KeySpline? spline, int gen, Func<int> currentGen)
    {
        ColorAnimationBase animation;
        if (spline is null)
        {
            animation = new ColorAnimation(from, to, duration)
            {
                BeginTime = delay,
                FillBehavior = FillBehavior.HoldEnd,
            };
        }
        else
        {
            var keyFrames = new ColorAnimationUsingKeyFrames
            {
                BeginTime = delay,
                FillBehavior = FillBehavior.HoldEnd,
            };
            keyFrames.KeyFrames.Add(new DiscreteColorKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            keyFrames.KeyFrames.Add(new SplineColorKeyFrame(to, KeyTime.FromTimeSpan(duration), spline));
            animation = keyFrames;
        }

        animation.Completed += (_, _) =>
        {
            if (gen != currentGen())
            {
                return;
            }

            brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
            brush.Color = to;
        };
        brush.BeginAnimation(SolidColorBrush.ColorProperty, animation);
    }

    private void SnapThumbX()
    {
        var half = SegGrid.ActualWidth / 2;
        if (half <= 0)
        {
            return;
        }

        SegThumb.Width = half;
        _thumbX = _isWeb ? half : 0;
        SegThumbTransform.BeginAnimation(TranslateTransform.XProperty, null);
        SegThumbTransform.X = _thumbX;
    }

    // ===== 触发方式：间隔 / 定点（动效与动作类型分段一致） =====

    private void OnSegIntervalClick(object sender, RoutedEventArgs e) => SetScheduleKind(fixedTime: false, animate: true);

    private void OnSegFixedClick(object sender, RoutedEventArgs e) => SetScheduleKind(fixedTime: true, animate: true);

    private void SetScheduleKind(bool fixedTime, bool animate = false)
    {
        if (!fixedTime)
        {
            CloseTimePicker();
        }

        _isFixed = fixedTime;

        SegIntervalText.FontWeight = fixedTime ? FontWeights.Normal : FontWeights.SemiBold;
        SegFixedText.FontWeight = fixedTime ? FontWeights.SemiBold : FontWeights.Normal;

        var intervalTo = (Color)FindResource(fixedTime ? "MutedColor" : "AccentColor");
        var fixedTo = (Color)FindResource(fixedTime ? "AccentColor" : "MutedColor");
        var intervalFrom = _intervalColor;
        var fixedFrom = _fixedColor;
        _intervalColor = intervalTo;
        _fixedColor = fixedTo;

        var gen = ++_scheduleGen;
        if (!animate)
        {
            ApplyBrush(_intervalBrush, intervalTo);
            ApplyBrush(_fixedBrush, fixedTo);
            SnapScheduleThumbX(fixedTime);
        }
        else
        {
            AnimateBrush(_intervalBrush, intervalFrom, intervalTo, TimeSpan.FromSeconds(0.18), TimeSpan.FromSeconds(0.07), EaseSpline, gen, () => _scheduleGen);
            AnimateBrush(_fixedBrush, fixedFrom, fixedTo, TimeSpan.FromSeconds(0.18), TimeSpan.FromSeconds(0.07), EaseSpline, gen, () => _scheduleGen);
            AnimateScheduleThumb(fixedTime, gen);
        }

        IntervalField.Visibility = fixedTime ? Visibility.Collapsed : Visibility.Visible;
        FixedField.Visibility = fixedTime ? Visibility.Visible : Visibility.Collapsed;
    }

    private double ScheduleHalfWidth()
    {
        // 模态框折叠时 ActualWidth 为 0，回退到 XAML 固定宽度 112
        var width = ScheduleSegGrid.ActualWidth > 0 ? ScheduleSegGrid.ActualWidth : ScheduleSegGrid.Width;
        return width / 2;
    }

    private void SnapScheduleThumbX(bool fixedTime)
    {
        var half = ScheduleHalfWidth();
        if (half <= 0)
        {
            return;
        }

        ScheduleThumb.Width = half;
        ScheduleThumbTransform.BeginAnimation(TranslateTransform.XProperty, null);
        ScheduleThumbTransform.X = fixedTime ? half : 0;
    }

    private void AnimateScheduleThumb(bool fixedTime, int gen)
    {
        var half = ScheduleHalfWidth();
        if (half <= 0)
        {
            return;
        }

        ScheduleThumb.Width = half;
        var from = ScheduleThumbTransform.X;
        var target = fixedTime ? half : 0;
        var slide = new DoubleAnimationUsingKeyFrames
        {
            BeginTime = TimeSpan.FromSeconds(0.02),
            FillBehavior = FillBehavior.HoldEnd,
        };
        slide.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        slide.KeyFrames.Add(new SplineDoubleKeyFrame(target, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.32)), ThumbSpline));
        slide.Completed += (_, _) =>
        {
            if (gen != _scheduleGen)
            {
                return;
            }

            ScheduleThumbTransform.BeginAnimation(TranslateTransform.XProperty, null);
            ScheduleThumbTransform.X = target;
        };
        ScheduleThumbTransform.BeginAnimation(TranslateTransform.XProperty, slide);
    }

    // ===== 地址字段：显隐切换 =====

    private void SetUrlFieldVisible(bool visible) =>
        UrlField.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

    // ===== 时间选择器浮层（工作时段 / 定点时刻共用） =====

    private const string PickerOpenTag = "Open";

    private enum PickerTarget
    {
        None,
        WorkStart,
        WorkEnd,
        FixedTime,
    }

    private PickerTarget _pickerTarget = PickerTarget.None;

    private void OnWorkStartPillClick(object sender, RoutedEventArgs e) =>
        OpenPickerForPill((Button)sender, PickerTarget.WorkStart, "08:30");

    private void OnWorkEndPillClick(object sender, RoutedEventArgs e) =>
        OpenPickerForPill((Button)sender, PickerTarget.WorkEnd, "17:30");

    private void OnFixedTimePillClick(object sender, RoutedEventArgs e) =>
        OpenPickerForPill((Button)sender, PickerTarget.FixedTime, "08:30");

    private void OpenPickerForPill(Button pill, PickerTarget target, string fallback)
    {
        if (!AppConfig.TryParseTime((pill.Content as string)?.Trim(), out var time))
        {
            AppConfig.TryParseTime(fallback, out time);
        }

        OpenTimePicker(pill, target, time);
    }

    private void OpenTimePicker(Button pill, PickerTarget target, TimeOnly time)
    {
        CloseTimePicker();
        _pickerTarget = target;
        PickerControl.Time = time;
        PickerLayer.Visibility = Visibility.Visible;
        PickerLayer.UpdateLayout();
        PositionPicker(pill);
        pill.Tag = PickerOpenTag;
    }

    private void CloseTimePicker()
    {
        if (_pickerTarget == PickerTarget.None)
        {
            return;
        }

        var pill = GetPickerPill(_pickerTarget);
        if (pill is not null)
        {
            pill.Tag = null;
        }

        _pickerTarget = PickerTarget.None;
        PickerLayer.Visibility = Visibility.Collapsed;
    }

    private Button? GetPickerPill(PickerTarget target) => target switch
    {
        PickerTarget.WorkStart => WindowStartPill,
        PickerTarget.WorkEnd => WindowEndPill,
        PickerTarget.FixedTime => TimePill,
        _ => null,
    };

    private void PositionPicker(Button pill)
    {
        const double margin = 10;
        const double gap = 6;

        var origin = pill.TranslatePoint(new Point(0, 0), this);
        var width = PickerControl.ActualWidth;
        var height = PickerControl.ActualHeight;

        // 水平：与触发胶囊居中对齐，并钳制在窗口内
        var x = origin.X + (pill.ActualWidth - width) / 2;
        x = Math.Clamp(x, margin, Math.Max(margin, ActualWidth - width - margin));

        // 垂直：默认在胶囊下方，下方放不下时翻到上方
        var y = origin.Y + pill.ActualHeight + gap;
        if (y + height > ActualHeight - margin)
        {
            y = origin.Y - height - gap;
        }

        y = Math.Clamp(y, margin, Math.Max(margin, ActualHeight - height - margin));
        PickerControl.Margin = new Thickness(x, y, 0, 0);
    }

    private void OnPickerOutsideClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        CloseTimePicker();
    }

    private void OnPickerCardClick(object sender, MouseButtonEventArgs e) => e.Handled = true;

    private void OnPickerTimeChanged(object? sender, EventArgs e)
    {
        var pill = GetPickerPill(_pickerTarget);
        if (pill is not null)
        {
            pill.Content = PickerControl.Time.ToString("HH:mm", CultureInfo.InvariantCulture);
        }
    }
}
