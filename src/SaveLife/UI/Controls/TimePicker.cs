using System.Windows;
using System.Windows.Controls;

namespace SaveLife.UI.Controls;

/// <summary>
/// 「小时：分钟」滚轮时间选择器：组合小时列（00–23）与分钟列（00–59），两列各自循环滚动，
/// 选中框固定居中。对外以 <see cref="Time"/> 读写时间，变化时触发 <see cref="TimeChanged"/>。
/// </summary>
public sealed class TimePicker : Control
{
    public static readonly DependencyProperty TimeProperty = DependencyProperty.Register(
        nameof(Time), typeof(TimeOnly), typeof(TimePicker),
        new FrameworkPropertyMetadata(new TimeOnly(9, 0), FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnTimeUpdated));

    /// <summary>用户滚动/点击改变时间后触发。</summary>
    public event EventHandler? TimeChanged;

    private WheelColumn? _hourColumn;
    private WheelColumn? _minuteColumn;
    private bool _syncing;

    static TimePicker()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(TimePicker), new FrameworkPropertyMetadata(typeof(TimePicker)));
    }

    public TimeOnly Time
    {
        get => (TimeOnly)GetValue(TimeProperty);
        set => SetValue(TimeProperty, value);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        if (_hourColumn is not null)
        {
            _hourColumn.SelectedValueChanged -= OnColumnChanged;
        }

        if (_minuteColumn is not null)
        {
            _minuteColumn.SelectedValueChanged -= OnColumnChanged;
        }

        _hourColumn = GetTemplateChild("HourColumn") as WheelColumn;
        _minuteColumn = GetTemplateChild("MinuteColumn") as WheelColumn;

        if (_hourColumn is not null)
        {
            _hourColumn.SelectedValueChanged += OnColumnChanged;
        }

        if (_minuteColumn is not null)
        {
            _minuteColumn.SelectedValueChanged += OnColumnChanged;
        }

        SyncColumnsFromTime();
    }

    private static void OnTimeUpdated(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((TimePicker)d).SyncColumnsFromTime();
    }

    private void SyncColumnsFromTime()
    {
        if (_syncing)
        {
            return;
        }

        _syncing = true;
        try
        {
            _hourColumn?.SetCurrentValue(WheelColumn.SelectedValueProperty, Time.Hour);
            _minuteColumn?.SetCurrentValue(WheelColumn.SelectedValueProperty, Time.Minute);
        }
        finally
        {
            _syncing = false;
        }
    }

    private void OnColumnChanged(object? sender, EventArgs e)
    {
        if (_syncing)
        {
            return;
        }

        var hour = _hourColumn?.SelectedValue ?? Time.Hour;
        var minute = _minuteColumn?.SelectedValue ?? Time.Minute;
        var next = new TimeOnly(hour, minute);
        if (next == Time)
        {
            return;
        }

        _syncing = true;
        try
        {
            SetCurrentValue(TimeProperty, next);
        }
        finally
        {
            _syncing = false;
        }

        TimeChanged?.Invoke(this, EventArgs.Empty);
    }
}
