using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SaveLife.UI.Controls;

/// <summary>
/// 间隔输入框：支持直接键入数字，以及鼠标滚轮调节（累积阈值 + 停顿迟滞 + 惯性跟随）。
/// 对应样式稿的 wheel 逻辑：滚轮累积超过阈值才步进一格，停顿 220ms 后清空累积量，
/// 数值以 0.16 的系数逐帧跟随目标值（惯性滑行）。
/// 当 <see cref="Minimum"/> 为负数时允许输入前导负号（如弹框自动关闭的 -1–60）。
/// </summary>
public sealed class IntervalBox : TextBox
{
    private const double WheelStepThreshold = 40; // 累积超过阈值才走一格：轻滑/误触不改变数值
    private const long SettleMs = 220;            // 停顿后清空累积量：再次滚动需重新累积
    private const double Follow = 0.16;           // 惯性跟随系数

    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(
        nameof(Minimum), typeof(int), typeof(IntervalBox), new PropertyMetadata(1));

    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(int), typeof(IntervalBox), new PropertyMetadata(600));

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(int), typeof(IntervalBox),
        new FrameworkPropertyMetadata(45, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

    private double _wheelAcc;
    private long _lastWheelTicks;
    private int _target = 45;
    private double _shown = 45;
    private bool _animating;
    private bool _updatingText;
    private bool _internalChange;

    public IntervalBox()
    {
        Text = "45";
        PreviewMouseWheel += OnPreviewMouseWheel;
        PreviewTextInput += OnPreviewTextInput;
        TextChanged += OnTextChanged;
        LostFocus += OnFocusLost;
        // 点击非聚焦控件时窗口会调用 Keyboard.ClearFocus()，此时只有键盘焦点离开（逻辑焦点不变）
        LostKeyboardFocus += OnFocusLost;
        DataObject.AddPastingHandler(this, OnPasting);
    }

    public int Minimum
    {
        get => (int)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public int Maximum
    {
        get => (int)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public int Value
    {
        get => (int)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var box = (IntervalBox)d;
        if (!box._internalChange)
        {
            box.SnapTo((int)e.NewValue);
        }
    }

    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;

        var now = Environment.TickCount64;
        if (now - _lastWheelTicks > SettleMs)
        {
            _wheelAcc = 0;
        }

        _lastWheelTicks = now;
        _wheelAcc += e.Delta;

        // 累积超过阈值才走一格：轻滑/误触不改变数值
        if (Math.Abs(_wheelAcc) >= WheelStepThreshold)
        {
            var step = _wheelAcc > 0 ? 1 : -1; // 上滚 +1，下滚 -1
            _wheelAcc = 0;
            _target = Math.Clamp(_target + step, Minimum, Maximum);
            _internalChange = true;
            SetCurrentValue(ValueProperty, _target);
            _internalChange = false;
            StartAnimation();
        }
    }

    private NumberStyles ParseStyles => Minimum < 0 ? NumberStyles.AllowLeadingSign : NumberStyles.None;

    private void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        // 仅允许数字；Minimum 为负数时额外允许在文本开头输入一个负号
        foreach (var ch in e.Text)
        {
            if (char.IsAsciiDigit(ch))
            {
                continue;
            }

            if (ch == '-' && Minimum < 0 && Text.Length == 0)
            {
                continue;
            }

            e.Handled = true;
            return;
        }
    }

    private void OnPasting(object sender, DataObjectPastingEventArgs e)
    {
        if (e.DataObject.GetDataPresent(typeof(string))
            && e.DataObject.GetData(typeof(string)) is string text
            && int.TryParse(text, ParseStyles, CultureInfo.InvariantCulture, out _))
        {
            return;
        }

        e.CancelCommand();
    }

    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_updatingText)
        {
            return;
        }

        // 允许直接键入：键入的数字立即成为目标值并停止惯性动画
        if (int.TryParse(Text, ParseStyles, CultureInfo.InvariantCulture, out var parsed))
        {
            StopAnimation();
            _target = Math.Clamp(parsed, Minimum, Maximum);
            _shown = _target;
            _internalChange = true;
            SetCurrentValue(ValueProperty, _target);
            _internalChange = false;
        }
    }

    private void OnFocusLost(object sender, RoutedEventArgs e) => Commit();

    /// <summary>校验当前文本：为空或不在 [Minimum, Maximum] 范围内时回退到最小值并回显。</summary>
    public void Commit()
    {
        var valid = int.TryParse(Text, ParseStyles, CultureInfo.InvariantCulture, out var parsed)
            && parsed >= Minimum && parsed <= Maximum;
        SnapTo(valid ? parsed : Minimum);
    }

    private void SnapTo(int value)
    {
        StopAnimation();
        _target = Math.Clamp(value, Minimum, Maximum);
        _shown = _target;
        _internalChange = true;
        SetCurrentValue(ValueProperty, _target);
        _internalChange = false;
        SetText(_target.ToString(CultureInfo.InvariantCulture));
    }

    private void StartAnimation()
    {
        if (_animating)
        {
            return;
        }

        _animating = true;
        CompositionTarget.Rendering += OnRendering;
    }

    private void StopAnimation()
    {
        if (!_animating)
        {
            return;
        }

        _animating = false;
        CompositionTarget.Rendering -= OnRendering;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        var diff = _target - _shown;
        if (Math.Abs(diff) < 0.05)
        {
            StopAnimation();
            _shown = _target;
            SetText(_target.ToString(CultureInfo.InvariantCulture));
            return;
        }

        _shown += diff * Follow; // 惯性跟随
        SetText(Math.Round(_shown).ToString(CultureInfo.InvariantCulture));
    }

    private void SetText(string text)
    {
        _updatingText = true;
        if (Text != text)
        {
            Text = text;
        }

        _updatingText = false;
    }
}
