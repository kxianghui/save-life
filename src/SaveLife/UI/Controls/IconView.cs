using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SaveLife.UI.Controls;

/// <summary>
/// 线条图标：按 24x24 viewBox 等比绘制几何路径，颜色跟随 Foreground，线宽随尺寸等比缩放
/// （与样式稿中的内联 SVG 渲染一致）。
/// </summary>
public sealed class IconView : Control
{
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
        nameof(Data), typeof(Geometry), typeof(IconView), new PropertyMetadata(null));

    public static readonly DependencyProperty StrokeThicknessProperty = DependencyProperty.Register(
        nameof(StrokeThickness), typeof(double), typeof(IconView), new PropertyMetadata(1.7));

    static IconView()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(IconView), new FrameworkPropertyMetadata(typeof(IconView)));
    }

    public Geometry? Data
    {
        get => (Geometry?)GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public double StrokeThickness
    {
        get => (double)GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }
}
