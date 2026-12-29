using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace SaveLife.UI.Controls;

/// <summary>
/// 滚轮竖列：在 [Minimum, Maximum] 内循环选取整数。鼠标滚轮（指针悬停即作用）或点击可见行选择，
/// 列表条带以 TranslateTransform.Y 平滑滑动，选中行始终落在居中的选中框内；非选中行按距离衰减不透明度。
/// </summary>
public sealed class WheelColumn : Control
{
    private const double WheelStepDelta = 120; // 一个物理刻度 = 一步；细粒度增量累积后余量保留
    private const long SettleMs = 220;           // 停顿后清空累积量
    private const double SlideSeconds = 0.18;    // 列表滑动时长

    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(
        nameof(Minimum), typeof(int), typeof(WheelColumn), new PropertyMetadata(0, OnRangeChanged));

    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(int), typeof(WheelColumn), new PropertyMetadata(23, OnRangeChanged));

    public static readonly DependencyProperty SelectedValueProperty = DependencyProperty.Register(
        nameof(SelectedValue), typeof(int), typeof(WheelColumn),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedValueUpdated));

    public static readonly DependencyProperty RowHeightProperty = DependencyProperty.Register(
        nameof(RowHeight), typeof(double), typeof(WheelColumn), new PropertyMetadata(32.0, OnLayoutChanged));

    public static readonly DependencyProperty VisibleRowsProperty = DependencyProperty.Register(
        nameof(VisibleRows), typeof(int), typeof(WheelColumn), new PropertyMetadata(5, OnLayoutChanged));

    /// <summary>选中值变化后触发（滚轮、点击行或外部赋值均会触发）。</summary>
    public event EventHandler? SelectedValueChanged;

    private Grid? _viewport;
    private StackPanel? _strip;
    private TranslateTransform? _stripTransform;
    private readonly List<TextBlock> _rows = new();
    private Brush? _accent;
    private Brush? _text;
    private double _wheelAcc;
    private long _lastWheelTicks;
    private bool _fromUser;
    private bool _silent;

    static WheelColumn()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(WheelColumn), new FrameworkPropertyMetadata(typeof(WheelColumn)));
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

    public int SelectedValue
    {
        get => (int)GetValue(SelectedValueProperty);
        set => SetValue(SelectedValueProperty, value);
    }

    public double RowHeight
    {
        get => (double)GetValue(RowHeightProperty);
        set => SetValue(RowHeightProperty, value);
    }

    public int VisibleRows
    {
        get => (int)GetValue(VisibleRowsProperty);
        set => SetValue(VisibleRowsProperty, value);
    }

    private int Low => Math.Min(Minimum, Maximum);

    private int High => Math.Max(Minimum, Maximum);

    private int SelectedIndex => Math.Clamp(SelectedValue, Low, High) - Low;

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _viewport = GetTemplateChild("Viewport") as Grid;
        _strip = GetTemplateChild("Strip") as StackPanel;
        _stripTransform = _strip?.RenderTransform as TranslateTransform;
        _accent = (Brush)FindResource("Accent");
        _text = (Brush)FindResource("Text");
        ApplyViewportSize();
        BuildRows();
    }

    // 滚轮直接作用在当前悬停的列上，不要求该列获得键盘焦点
    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        base.OnPreviewMouseWheel(e);
        e.Handled = true;

        var now = Environment.TickCount64;
        if (now - _lastWheelTicks > SettleMs)
        {
            _wheelAcc = 0;
        }

        _lastWheelTicks = now;
        _wheelAcc += e.Delta;

        // 以 120 为单位换算整步，不足一步的余量保留到后续滚动
        var steps = (int)(_wheelAcc / WheelStepDelta);
        if (steps == 0)
        {
            return;
        }

        _wheelAcc -= steps * WheelStepDelta;
        var next = WheelMath.Step(SelectedValue, Low, High, steps);
        if (next == SelectedValue)
        {
            return;
        }

        _fromUser = true;
        SetCurrentValue(SelectedValueProperty, next);
        _fromUser = false;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);

        // 点击可见行：把选中项跳到该行
        var centerY = ActualHeight / 2;
        var deltaRows = (int)Math.Round((e.GetPosition(this).Y - centerY) / RowHeight);
        var index = SelectedIndex + deltaRows;
        if (deltaRows == 0 || index < 0 || index >= _rows.Count)
        {
            return;
        }

        _fromUser = true;
        SetCurrentValue(SelectedValueProperty, Low + index);
        _fromUser = false;
    }

    private static void OnRangeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var column = (WheelColumn)d;
        var low = column.Low;
        var high = column.High;
        if (column.SelectedValue < low || column.SelectedValue > high)
        {
            column._silent = true;
            column.SetCurrentValue(SelectedValueProperty, Math.Clamp(column.SelectedValue, low, high));
            column._silent = false;
        }

        column.BuildRows();
    }

    private static void OnLayoutChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var column = (WheelColumn)d;
        column.ApplyViewportSize();
        column.BuildRows();
    }

    private static void OnSelectedValueUpdated(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var column = (WheelColumn)d;
        if (column._silent)
        {
            return;
        }

        if (column._fromUser)
        {
            column.UpdateRowVisuals();
            column.SlideToSelected(animate: true);
            column.SelectedValueChanged?.Invoke(column, EventArgs.Empty);
            return;
        }

        // 外部赋值（TimePicker / 绑定）：越界时钳制回区间并直接定位，不做滑动
        var low = column.Low;
        var high = column.High;
        var value = column.SelectedValue;
        if (value < low || value > high)
        {
            column._silent = true;
            column.SetCurrentValue(SelectedValueProperty, Math.Clamp(value, low, high));
            column._silent = false;
        }

        column.UpdateRowVisuals();
        column.SlideToSelected(animate: false);
        column.SelectedValueChanged?.Invoke(column, EventArgs.Empty);
    }

    private void ApplyViewportSize()
    {
        if (_viewport is not null)
        {
            _viewport.Height = RowHeight * VisibleRows;
        }
    }

    private void BuildRows()
    {
        if (_strip is null)
        {
            return;
        }

        _strip.Children.Clear();
        _rows.Clear();

        var count = High - Low + 1;
        for (var i = 0; i < count; i++)
        {
            var row = new TextBlock
            {
                Text = (Low + i).ToString("00", CultureInfo.InvariantCulture),
                TextAlignment = TextAlignment.Center,
                LineHeight = RowHeight,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            };
            _strip.Children.Add(row);
            _rows.Add(row);
        }

        UpdateRowVisuals();
        SlideToSelected(animate: false);
    }

    private void UpdateRowVisuals()
    {
        if (_accent is null || _text is null)
        {
            return;
        }

        var selected = SelectedIndex;
        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            // 非选中行按距离派生 Text 透明度（±1 = 0.55、±2 = 0.28、更远 = 0），派生值见 DESIGN_TOKENS.md §1.2 派生半透明色
            switch (Math.Abs(i - selected))
            {
                case 0:
                    row.Foreground = _accent;
                    row.FontWeight = FontWeights.SemiBold;
                    row.Opacity = 1;
                    break;
                case 1:
                    row.Foreground = _text;
                    row.FontWeight = FontWeights.Normal;
                    row.Opacity = 0.55;
                    break;
                case 2:
                    row.Foreground = _text;
                    row.FontWeight = FontWeights.Normal;
                    row.Opacity = 0.28;
                    break;
                default:
                    row.Opacity = 0;
                    break;
            }
        }
    }

    private void SlideToSelected(bool animate)
    {
        if (_stripTransform is null)
        {
            return;
        }

        // 条带垂直居中放置，把选中行顶边平移到选中框顶边（视口中心 - 半行高）
        var target = ((_rows.Count - 1) / 2.0 - SelectedIndex) * RowHeight;
        var current = _stripTransform.Y;

        _stripTransform.BeginAnimation(TranslateTransform.YProperty, null);
        if (!animate)
        {
            _stripTransform.Y = target;
            return;
        }

        var slide = new DoubleAnimation
        {
            From = current, // 连续滚动从当前视觉位置续接，不跳变
            To = target,
            Duration = TimeSpan.FromSeconds(SlideSeconds),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        _stripTransform.BeginAnimation(TranslateTransform.YProperty, slide);
    }
}
