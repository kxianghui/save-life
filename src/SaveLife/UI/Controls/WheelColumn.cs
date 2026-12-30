using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace SaveLife.UI.Controls;

/// <summary>
/// 滚轮竖列：在 [Minimum, Maximum] 内循环选取整数。鼠标滚轮（指针悬停即作用）或点击可见行选择，
/// 行内容按首尾循环排列（视口始终被循环序列填满），选中行始终落在居中的选中框内；
/// 非选中行按距离衰减不透明度。滚动时以连续位置驱动条带平移，连续输入从当前视觉位置续接。
/// </summary>
public sealed class WheelColumn : Control
{
    private const double WheelStepDelta = 120; // 一个物理刻度 = 一步；细粒度增量累积后余量保留
    private const long SettleMs = 220;           // 停顿后清空累积量
    private const double SlideSeconds = 0.18;    // 单步滑动时长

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

    // 当前视口中心对应的连续序列位置（整数 = 某一行居中，小数部分 = 滑动中的行内偏移）
    private static readonly DependencyProperty ViewPositionProperty = DependencyProperty.Register(
        "ViewPosition", typeof(double), typeof(WheelColumn), new PropertyMetadata(0.0, OnViewPositionChanged));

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
    private int _selectedSeq;   // 选中项在展开的循环序列中的序号（值 = Low + 序号 mod 周期）
    private int _baseSeq;       // 条带第 0 行对应的整数序列序号（= floor(ViewPosition) - HalfRows）
    private int _slideGeneration;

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

    private int HalfRows => VisibleRows / 2;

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

        // 以 120 为单位换算整步，不足一步的余量保留到后续滚动；
        // 滚轮向下（Delta < 0）对应下一行（数值增大），向上对应上一行（数值减小）。
        var steps = (int)(_wheelAcc / WheelStepDelta);
        if (steps == 0)
        {
            return;
        }

        _wheelAcc -= steps * WheelStepDelta;
        Advance(-steps);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);

        // 点击可见行：把选中项按循环步进到该行
        var centerY = ActualHeight / 2;
        var deltaRows = (int)Math.Round((e.GetPosition(this).Y - centerY) / RowHeight);
        if (deltaRows == 0)
        {
            return;
        }

        Advance(deltaRows);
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
        if (column._silent || column._fromUser)
        {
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

        column._selectedSeq = Math.Clamp(column.SelectedValue, low, high) - low;
        column.SnapTo(column._selectedSeq);
        column.SelectedValueChanged?.Invoke(column, EventArgs.Empty);
    }

    private static void OnViewPositionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((WheelColumn)d).UpdateView((double)e.NewValue);
    }

    /// <summary>按循环步进 delta 步并更新选中值（滚轮与点击行共用）。</summary>
    private void Advance(int delta)
    {
        var next = WheelMath.Step(SelectedValue, Low, High, delta);
        if (next == SelectedValue)
        {
            return;
        }

        _selectedSeq += delta;
        _fromUser = true;
        SetCurrentValue(SelectedValueProperty, next);
        _fromUser = false;
        AnimateToSelected();
        SelectedValueChanged?.Invoke(this, EventArgs.Empty);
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

        // 多建一行缓冲行，供滑动时从视口边缘进入；每行用固定高度容器使文字垂直居中
        for (var i = 0; i < VisibleRows + 1; i++)
        {
            var cell = new Grid { Height = RowHeight };
            var row = new TextBlock
            {
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            cell.Children.Add(row);
            _strip.Children.Add(cell);
            _rows.Add(row);
        }

        _selectedSeq = Math.Clamp(SelectedValue, Low, High) - Low;
        _baseSeq = _selectedSeq;
        RefreshRows();
        SnapTo(_selectedSeq);
    }

    private void RefreshRows()
    {
        var firstSeq = _baseSeq - HalfRows;
        for (var i = 0; i < _rows.Count; i++)
        {
            _rows[i].Text = FormatValue(firstSeq + i);
        }
    }

    private string FormatValue(int seq)
    {
        var span = High - Low + 1;
        var offset = ((seq % span) + span) % span;
        return (Low + offset).ToString("00", CultureInfo.InvariantCulture);
    }

    /// <summary>按连续位置刷新文案窗口、透明度与条带偏移；位置跨过整数时整体前移/后移一行。</summary>
    private void UpdateView(double pos)
    {
        if (_rows.Count == 0)
        {
            return;
        }

        var baseSeq = (int)Math.Floor(pos);
        if (baseSeq != _baseSeq)
        {
            _baseSeq = baseSeq;
            RefreshRows();
        }

        ApplyRowVisuals(pos);
        UpdateStripOffset(pos);
    }

    private void ApplyRowVisuals(double pos)
    {
        if (_accent is null || _text is null)
        {
            return;
        }

        var firstSeq = _baseSeq - HalfRows;
        // 离当前视口中心最近的一行作为选中行高亮（滑动过半时高亮交给下一行）
        var centerRow = (int)Math.Floor(pos + 0.5) - firstSeq;
        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            var distance = Math.Abs(firstSeq + i - pos);
            // 非选中行按距离派生 Text 透明度（±1 = 0.55、±2 = 0.28、更远 = 0），派生值见 DESIGN_TOKENS.md §1.2 派生半透明色
            double opacity;
            if (distance <= 1)
            {
                opacity = 1 - 0.45 * distance;
            }
            else if (distance <= 2)
            {
                opacity = 0.55 - 0.27 * (distance - 1);
            }
            else if (distance < 3)
            {
                opacity = 0.28 * (3 - distance);
            }
            else
            {
                opacity = 0;
            }

            if (i == centerRow)
            {
                row.Foreground = _accent;
                row.FontWeight = FontWeights.SemiBold;
            }
            else
            {
                row.Foreground = _text;
                row.FontWeight = FontWeights.Normal;
            }

            row.Opacity = opacity;
        }
    }

    private void UpdateStripOffset(double pos)
    {
        if (_stripTransform is null)
        {
            return;
        }

        var frac = pos - Math.Floor(pos);
        _stripTransform.Y = -frac * RowHeight;
    }

    /// <summary>从当前视觉位置滑动到选中目标；中途再次输入时直接续接新目标。</summary>
    private void AnimateToSelected()
    {
        var target = (double)_selectedSeq;
        var current = (double)GetValue(ViewPositionProperty);
        var distance = Math.Abs(target - current);
        if (distance < 0.001)
        {
            SnapTo(_selectedSeq);
            return;
        }

        // 单步 0.18s，跨多步时按行数略增时长（上限 0.30s）
        var seconds = SlideSeconds + 0.06 * Math.Min(Math.Max(distance - 1, 0), 2);
        var generation = ++_slideGeneration;
        var slide = new DoubleAnimation
        {
            From = current,
            To = target,
            Duration = TimeSpan.FromSeconds(seconds),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        slide.Completed += (_, _) =>
        {
            if (generation != _slideGeneration)
            {
                return;
            }

            SetValue(ViewPositionProperty, target);
            BeginAnimation(ViewPositionProperty, null);
            UpdateView(target);
        };
        BeginAnimation(ViewPositionProperty, slide);
    }

    /// <summary>立即跳到目标位置并取消进行中的滑动（外部赋值时使用）。</summary>
    private void SnapTo(int seq)
    {
        _slideGeneration++;
        SetValue(ViewPositionProperty, (double)seq);
        BeginAnimation(ViewPositionProperty, null);
        UpdateView(seq);
    }
}
