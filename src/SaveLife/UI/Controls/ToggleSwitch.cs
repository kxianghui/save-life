using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace SaveLife.UI.Controls;

/// <summary>
/// 开关：40x23 胶囊轨道 + 18 圆点，状态切换时圆点带轻微回弹滑动（对应样式稿的
/// <c>transition: left .18s cubic-bezier(.3, 1.2, .6, 1)</c>）。初始状态/主题应用时不做动画。
/// </summary>
public sealed class ToggleSwitch : ToggleButton
{
    private const double KnobTravel = 17; // 40 - 2.5*2 - 18

    private SquircleBorder? _track;
    private TranslateTransform? _knob;
    private bool _applied;

    static ToggleSwitch()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(ToggleSwitch), new FrameworkPropertyMetadata(typeof(ToggleSwitch)));
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _track = GetTemplateChild("Track") as SquircleBorder;
        _knob = (GetTemplateChild("Knob") as System.Windows.Shapes.Ellipse)?.RenderTransform as TranslateTransform;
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

        var target = on ? KnobTravel : 0d;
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
