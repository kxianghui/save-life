using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace SaveLife.UI.Controls;

/// <summary>
/// 滚轮竖列：在 [Minimum, Maximum] 内循环选取整数。鼠标滚轮（指针悬停即作用）或点击可见行选择，
/// 行内容按首尾循环排列（视口始终被循环序列填满），步进时条带以 TranslateTransform.Y 平滑滑动，
/// 选中行始终落在居中的选中框内；非选中行按距离衰减不透明度。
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
    private int _selectedSeq;   // 选中项在展开的循环序列中的序号（值 = Low + 序号 mod 周期）
    private int _topSeq;        // 条带第 0 行当前承载的序列序号
    private bool _sliding;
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

        // 以 120 为单位换算整步，不足一步的余量保留到后续滚动
        var steps = (int)(_wheelAcc / WheelStepDelta);
        if (steps == 0)
        {
            return;
        }

        _wheelAcc -= steps * WheelStepDelta;
        Advance(steps);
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

        column.CompleteSlide();
        column._selectedSeq = Math.Clamp(column.SelectedValue, low, high) - low;
        column._topSeq = column._selectedSeq - column.HalfRows;
        column.ResetStripOffset();
        column.RefreshRows();
        column.SelectedValueChanged?.Invoke(column, EventArgs.Empty);
    }

    /// <summary>按循环步进 delta 步并更新选中值（滚轮与点击行共用）。</summary>
    private void Advance(int delta)
    {
        var next = WheelMath.Step(SelectedValue, Low, High, delta);
        if (next == SelectedValue)
        {
            return;
        }

        CompleteSlide();
        _selectedSeq += delta;
        _fromUser = true;
        SetCurrentValue(SelectedValueProperty, next);
        _fromUser = false;
        PlayUserTransition(delta);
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

        // 多建一行缓冲行，供滑入/滑出时从视口边缘进入
        for (var i = 0; i < VisibleRows + 1; i++)
        {
            var row = new TextBlock
            {
                TextAlignment = TextAlignment.Center,
                LineHeight = RowHeight,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            };
            _strip.Children.Add(row);
            _rows.Add(row);
        }

        _selectedSeq = Math.Clamp(SelectedValue, Low, High) - Low;
        _topSeq = _selectedSeq - HalfRows;
        _sliding = false;
        ResetStripOffset();
        RefreshRows();
    }

    private void RefreshRows()
    {
        for (var i = 0; i < _rows.Count; i++)
        {
            _rows[i].Text = FormatValue(_topSeq + i);
        }

        UpdateRowVisuals();
    }

    private string FormatValue(int seq)
    {
        var span = High - Low + 1;
        var offset = ((seq % span) + span) % span;
        return (Low + offset).ToString("00", CultureInfo.InvariantCulture);
    }

    private void UpdateRowVisuals()
    {
        if (_accent is null || _text is null)
        {
            return;
        }

        var selectedRow = _selectedSeq - _topSeq;
        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            // 非选中行按距离派生 Text 透明度（±1 = 0.55、±2 = 0.28、更远 = 0），派生值见 DESIGN_TOKENS.md §1.2 派生半透明色
            switch (Math.Abs(i - selectedRow))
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

    private void PlayUserTransition(int delta)
    {
        if (_stripTransform is null)
        {
            _topSeq = _selectedSeq - HalfRows;
            RefreshRows();
            return;
        }

        if (delta == 1)
        {
            // 前进一步：缓冲行从底部滑入视口，滑完后内容整体前移一行并归位
            UpdateRowVisuals();
            AnimateStrip(0, -RowHeight, () =>
            {
                _topSeq += 1;
                RefreshRows();
            });
            return;
        }

        if (delta == -1)
        {
            // 后退一步：先把内容前移一行（条第 0 行承载新的前一行）并上偏一行呈现原画面，再下滑归位
            _topSeq -= 1;
            _stripTransform.BeginAnimation(TranslateTransform.YProperty, null);
            _stripTransform.Y = -RowHeight;
            RefreshRows();
            AnimateStrip(-RowHeight, 0, RefreshRows);
            return;
        }

        // 多步或大跨度：直接定位，不做滑动
        _topSeq = _selectedSeq - HalfRows;
        ResetStripOffset();
        RefreshRows();
    }

    private void AnimateStrip(double from, double to, Action onCompleted)
    {
        if (_stripTransform is null)
        {
            onCompleted();
            return;
        }

        var generation = ++_slideGeneration;
        _sliding = true;
        _stripTransform.BeginAnimation(TranslateTransform.YProperty, null);
        _stripTransform.Y = from;
        var slide = new DoubleAnimation
        {
            From = from,
            To = to,
            Duration = TimeSpan.FromSeconds(SlideSeconds),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        slide.Completed += (_, _) =>
        {
            if (generation != _slideGeneration)
            {
                return;
            }

            _sliding = false;
            _stripTransform.BeginAnimation(TranslateTransform.YProperty, null);
            _stripTransform.Y = 0;
            onCompleted();
        };
        _stripTransform.BeginAnimation(TranslateTransform.YProperty, slide);
    }

    /// <summary>立即结束正在进行的滑动并落到目标位置（连续输入时从稳定态续接）。</summary>
    private void CompleteSlide()
    {
        if (!_sliding)
        {
            return;
        }

        _sliding = false;
        _slideGeneration++;
        ResetStripOffset();
        _topSeq = _selectedSeq - HalfRows;
        RefreshRows();
    }

    private void ResetStripOffset()
    {
        if (_stripTransform is null)
        {
            return;
        }

        _stripTransform.BeginAnimation(TranslateTransform.YProperty, null);
        _stripTransform.Y = 0;
    }
}
