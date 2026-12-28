using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SaveLife.Models;
using SaveLife.UI.Controls;

namespace SaveLife.UI;

/// <summary>
/// 设置窗口（对应 design/settings.html 与 design/settings-edit.html）：
/// 基础设置、提醒列表、开机自启，以及叠在其上的「编辑/添加提醒」弹框。
/// </summary>
public sealed partial class SettingsWindow : Window
{
    private const double UrlFieldMaxHeight = 220;
    private const int AutoCloseStep = 1;
    private const int AutoCloseMax = 60;

    private static readonly KeySpline ThumbSpline = new(0.30, 1.28, 0.56, 1); // 轻微回弹
    private static readonly KeySpline EaseSpline = new(0.25, 0.1, 0.25, 1);   // CSS ease

    private readonly ObservableCollection<ReminderRowVm> _rows;
    private readonly int _legacyInterval;
    private int _autoCloseSeconds;

    private int _editingIndex = -1;

    // 动作类型分段选择的状态
    private readonly SolidColorBrush _popupBrush;
    private readonly SolidColorBrush _webBrush;
    private bool _isWeb;
    private Color _thumbColor;
    private Color _popupColor;
    private Color _webColor;
    private double _thumbX;
    private bool _thumbAnimating;
    private int _segGen;

    private int _urlAnimGen;

    // 确认/提示弹框的结果（仅在 UI 线程访问）。
    private TaskCompletionSource<bool>? _dialogResult;

    public SettingsWindow(AppConfig config, bool paused, bool autoStartEnabled)
    {
        InitializeComponent();

        _legacyInterval = config.IntervalMinutes;
        _rows = new ObservableCollection<ReminderRowVm>(config.Items.Select(i => new ReminderRowVm(CloneItem(i))));
        ReminderList.ItemsSource = _rows;

        WindowStartBox.Text = config.WindowStart;
        WindowEndBox.Text = config.WindowEnd;
        SoundToggle.IsChecked = config.PopupSoundEnabled;
        AutoStartToggle.IsChecked = autoStartEnabled;
        _autoCloseSeconds = Math.Clamp(config.PopupAutoCloseSeconds, 0, AutoCloseMax);
        UpdateAutoCloseText();

        StatusText.Text = paused ? "已暂停" : "运行中";
        StatusDot.Fill = (Brush)FindResource(paused ? "Muted" : "Success");

        var mutedColor = (Color)FindResource("MutedColor");
        _popupBrush = new SolidColorBrush(mutedColor);
        _webBrush = new SolidColorBrush(mutedColor);
        SegPopupText.Foreground = _popupBrush;
        SegPopupIcon.Foreground = _popupBrush;
        SegWebText.Foreground = _webBrush;
        SegWebIcon.Foreground = _webBrush;
        _popupColor = mutedColor;
        _webColor = mutedColor;
        _thumbColor = (Color)FindResource("AccentSoftColor");
        SegThumbBrush.Color = _thumbColor;
    }

    /// <summary>保存后的新配置（仅当 <see cref="Saved"/> 为 true 时有效）。</summary>
    public AppConfig? ResultConfig { get; private set; }

    /// <summary>保存后的开机自启设置。</summary>
    public bool ResultAutoStart { get; private set; }

    /// <summary>用户是否点击了保存。</summary>
    public bool Saved { get; private set; }

    private static ReminderItem CloneItem(ReminderItem source) => new()
    {
        Text = source.Text,
        Action = source.Action,
        TargetUrl = source.TargetUrl,
        IntervalMinutes = source.IntervalMinutes,
        Enabled = source.Enabled,
        RequireConfirm = source.RequireConfirm,
    };

    // ===== 窗口级交互 =====

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
        {
            return;
        }

        e.Handled = true;
        if (DialogCard.Visibility == Visibility.Visible)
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

    private void OnHeaderMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed)
        {
            return;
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

    private void OnAutoCloseMinusClick(object sender, RoutedEventArgs e)
    {
        _autoCloseSeconds = Math.Max(0, _autoCloseSeconds - AutoCloseStep);
        UpdateAutoCloseText();
    }

    private void OnAutoClosePlusClick(object sender, RoutedEventArgs e)
    {
        _autoCloseSeconds = Math.Min(AutoCloseMax, _autoCloseSeconds + AutoCloseStep);
        UpdateAutoCloseText();
    }

    private void UpdateAutoCloseText() =>
        AutoCloseValue.Text = _autoCloseSeconds.ToString(CultureInfo.InvariantCulture);

    private void OnHeaderCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnCancelClick(object sender, RoutedEventArgs e) => Close();

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        var startText = WindowStartBox.Text.Trim();
        var endText = WindowEndBox.Text.Trim();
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
            PopupAutoCloseSeconds = _autoCloseSeconds,
            PopupSoundEnabled = SoundToggle.IsChecked == true,
            Items = _rows.Select(row => CloneItem(row.Item)).ToList(),
        };

        if (!result.TryValidate(out var error))
        {
            ShowWarning(error!);
            return;
        }

        ResultConfig = result;
        ResultAutoStart = AutoStartToggle.IsChecked == true;
        Saved = true;
        Close();
    }

    private void ShowWarning(string message) =>
        _ = ShowDialogAsync("提示", message, "知道了", showCancel: false, danger: false);

    private void OnAboutClick(object sender, RoutedEventArgs e)
    {
        var version = typeof(App).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
        var message =
            "工作间隙，起身休息一下。\n\n" +
            $"版本：{version}\n" +
            "开发者：xianghui\n" +
            "开源协议：MIT License\n" +
            "节假日数据：holiday-cn（NateScarlet）";
        _ = ShowDialogAsync("关于 Save Life", message, "知道了", showCancel: false, danger: false);
    }

    // ===== 提醒列表 =====

    private void OnAddItemClick(object sender, RoutedEventArgs e) =>
        OpenModal(-1, new ReminderItem { IntervalMinutes = 45, Enabled = true, RequireConfirm = true });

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
        }
    }

    // ===== 确认 / 提示弹框 =====

    private async Task<bool> ShowDialogAsync(string title, string message, string confirmText, bool showCancel, bool danger)
    {
        _dialogResult?.TrySetResult(false);

        var tcs = new TaskCompletionSource<bool>();
        _dialogResult = tcs;

        DialogTitle.Text = title;
        DialogMessage.Text = message;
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
        CompleteDialog(false);
        base.OnClosed(e);
    }

    private void OnToggleItemClick(object sender, RoutedEventArgs e)
    {
        var vm = (ReminderRowVm)((Button)sender).DataContext;
        vm.Item.Enabled = !vm.Item.Enabled;
        vm.Refresh();
    }

    // ===== 编辑提醒弹框 =====

    private void OpenModal(int index, ReminderItem item)
    {
        _editingIndex = index;
        ModalTitle.Text = index < 0 ? "添加提醒" : "编辑提醒";

        TextInputBox.Text = item.Text;
        UpdateTextCounter();
        UrlInput.Text = item.TargetUrl ?? "";
        ConfirmToggle.IsChecked = item.RequireConfirm;
        IntervalInput.Value = item.IntervalMinutes > 0 ? item.IntervalMinutes : 45;

        var web = item.Action == ReminderAction.OpenUrl;
        Scrim.Visibility = Visibility.Visible;
        ModalCard.Visibility = Visibility.Visible;
        SetSegment(web, animate: false);
        SetUrlFieldVisible(web, animate: false);

        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            TextInputBox.Focus();
            TextInputBox.CaretIndex = TextInputBox.Text.Length;
        }));
    }

    private void CloseModal()
    {
        _editingIndex = -1;
        Scrim.Visibility = Visibility.Collapsed;
        ModalCard.Visibility = Visibility.Collapsed;
    }

    private void OnModalCloseClick(object sender, RoutedEventArgs e) => CloseModal();

    private void OnModalSaveClick(object sender, RoutedEventArgs e)
    {
        var text = TextInputBox.Text.Trim();
        if (text.Length == 0)
        {
            ShowWarning("请输入提醒文案。");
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

        var isNew = _editingIndex < 0;
        var target = isNew ? new ReminderItem() : _rows[_editingIndex].Item;
        target.Text = text;
        target.Action = _isWeb ? ReminderAction.OpenUrl : ReminderAction.Popup;
        target.TargetUrl = _isWeb ? url : null;
        target.RequireConfirm = ConfirmToggle.IsChecked == true;
        target.IntervalMinutes = Math.Clamp(IntervalInput.Value, 1, 600);

        if (isNew)
        {
            _rows.Add(new ReminderRowVm(target));
        }
        else
        {
            _rows[_editingIndex].Refresh();
        }

        CloseModal();
    }

    private void OnTextInputChanged(object sender, TextChangedEventArgs e) => UpdateTextCounter();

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
        SetUrlFieldVisible(expand: false, animate: true);
    }

    private void OnSegWebClick(object sender, RoutedEventArgs e)
    {
        if (_isWeb)
        {
            return;
        }

        SetSegment(web: true, animate: true);
        SetUrlFieldVisible(expand: true, animate: true);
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

        AnimateBrush(SegThumbBrush, thumbFrom, thumbTo, TimeSpan.FromSeconds(0.20), TimeSpan.FromSeconds(0.06), spline: null, gen);
        AnimateBrush(_popupBrush, popupFrom, popupTo, TimeSpan.FromSeconds(0.18), TimeSpan.FromSeconds(0.07), EaseSpline, gen);
        AnimateBrush(_webBrush, webFrom, webTo, TimeSpan.FromSeconds(0.18), TimeSpan.FromSeconds(0.07), EaseSpline, gen);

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

    private void AnimateBrush(SolidColorBrush brush, Color from, Color to, TimeSpan duration, TimeSpan delay, KeySpline? spline, int gen)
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
            if (gen != _segGen)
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

    // ===== 地址字段：展开 / 收起（带延迟） =====

    private void SetUrlFieldVisible(bool expand, bool animate)
    {
        var gen = ++_urlAnimGen;
        var fullMargin = new Thickness(0, 0, 0, 16);
        var collapsedMargin = new Thickness(0);

        UrlField.BeginAnimation(UIElement.OpacityProperty, null);
        UrlField.BeginAnimation(FrameworkElement.MaxHeightProperty, null);
        UrlField.BeginAnimation(FrameworkElement.MarginProperty, null);

        if (!animate)
        {
            UrlField.Visibility = expand ? Visibility.Visible : Visibility.Collapsed;
            UrlField.Opacity = expand ? 1 : 0;
            UrlField.MaxHeight = expand ? UrlFieldMaxHeight : 0;
            UrlField.Margin = expand ? fullMargin : collapsedMargin;
            UrlField.IsHitTestVisible = expand;
            return;
        }

        // 延迟期间停留在起始状态；动画结束后再落到终态（对应 CSS transition delay）。
        if (expand)
        {
            UrlField.Visibility = Visibility.Visible;
            UrlField.IsHitTestVisible = true;
            UrlField.Opacity = 0;
            UrlField.MaxHeight = 0;
            UrlField.Margin = collapsedMargin;
        }
        else
        {
            UrlField.Opacity = 1;
            UrlField.MaxHeight = UrlFieldMaxHeight;
            UrlField.Margin = fullMargin;
            UrlField.IsHitTestVisible = false;
        }

        var delay = TimeSpan.FromSeconds(0.07);
        var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
        var opacity = new DoubleAnimation(expand ? 0 : 1, expand ? 1 : 0, TimeSpan.FromSeconds(0.22))
        {
            BeginTime = delay,
            EasingFunction = ease,
        };
        var maxHeight = new DoubleAnimation(expand ? 0 : UrlFieldMaxHeight, expand ? UrlFieldMaxHeight : 0, TimeSpan.FromSeconds(0.28))
        {
            BeginTime = delay,
            EasingFunction = ease,
        };
        var margin = new ThicknessAnimation(expand ? collapsedMargin : fullMargin, expand ? fullMargin : collapsedMargin, TimeSpan.FromSeconds(0.28))
        {
            BeginTime = delay,
            EasingFunction = ease,
        };

        maxHeight.Completed += (_, _) =>
        {
            if (gen != _urlAnimGen)
            {
                return;
            }

            UrlField.BeginAnimation(UIElement.OpacityProperty, null);
            UrlField.BeginAnimation(FrameworkElement.MaxHeightProperty, null);
            UrlField.BeginAnimation(FrameworkElement.MarginProperty, null);
            if (expand)
            {
                UrlField.Opacity = 1;
                UrlField.MaxHeight = UrlFieldMaxHeight;
                UrlField.Margin = fullMargin;
                UrlField.IsHitTestVisible = true;
            }
            else
            {
                UrlField.Visibility = Visibility.Collapsed;
                UrlField.Opacity = 0;
                UrlField.MaxHeight = 0;
                UrlField.Margin = collapsedMargin;
                UrlField.IsHitTestVisible = false;
            }
        };

        UrlField.BeginAnimation(UIElement.OpacityProperty, opacity);
        UrlField.BeginAnimation(FrameworkElement.MaxHeightProperty, maxHeight);
        UrlField.BeginAnimation(FrameworkElement.MarginProperty, margin);
    }
}
