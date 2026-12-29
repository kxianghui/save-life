using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace SaveLife.UI.Controls;

/// <summary>
/// 开关：默认 40x23 胶囊轨道 + 18 圆点（编辑弹框的确认开关使用 40x28 变体模板），状态切换时圆点带轻微回弹滑动
/// （对应样式稿的 <c>transition: left .18s cubic-bezier(.3, 1.2, .6, 1)</c>）。初始状态/主题应用时不做动画。
/// </summary>
public sealed class ToggleSwitch : ToggleButton
{
    private const double KnobTravel = 17; // 40 - 2.5*2 - 18

    private SquircleBorder? _track;
    private TranslateTransform? _knob;
    private double _knobTravel = KnobTravel;
    private bool _applied;

    static ToggleSwitch()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(ToggleSwitch), new FrameworkPropertyMetadata(typeof(ToggleSwitch)));
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _track = GetTemplateChild("Track") as SquircleBorder;
        var knobShape = GetTemplateChild("Knob") as System.Windows.Shapes.Ellipse;
        _knob = knobShape?.RenderTransform as TranslateTransform;
        // 行程 = 轨道宽 - 圆点宽 - 左右边距（取自模板尺寸，兼容不同规格的开关模板）。
        _knobTravel = _track is not null && knobShape is not null
                && !double.IsNaN(_track.Width) && !double.IsNaN(knobShape.Width)
            ? _track.Width - knobShape.Width - knobShape.Margin.Left * 2
            : KnobTravel;
        _applied = true;
        ApplyState(animate: false);
    }

    protected override void OnChecked(RoutedEventArgs e)
    {
        base.OnChecked(e);
        if (_applied)
        {
            ApplyState(animate: true);
        }
    }

    protected override void OnUnchecked(RoutedEventArgs e)
    {
        base.OnUnchecked(e);
        if (_applied)
        {
            ApplyState(animate: true);
        }
    }

    private void ApplyState(bool animate)
    {
        var on = IsChecked == true;
        if (_track is not null)
        {
            _track.Background = (Brush)FindResource(on ? "Accent" : "ToggleOff");
        }

        if (_knob is null)
        {
            return;
        }

        var target = on ? _knobTravel : 0d;
        _knob.BeginAnimation(TranslateTransform.XProperty, null);
        if (animate)
        {
            var slide = new DoubleAnimation(target, TimeSpan.FromSeconds(0.18))
            {
                EasingFunction = new BackEase { Amplitude = 0.25, EasingMode = EasingMode.EaseOut },
            };
            _knob.BeginAnimation(TranslateTransform.XProperty, slide);
        }
        else
        {
            _knob.X = target;
        }
    }
}
