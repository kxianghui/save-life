using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace SaveLife.UI.Controls;

/// <summary>
/// 连续圆角容器（Apple 风格 squircle）：属性与 <see cref="Border"/> 对齐（Content 即 Child），
/// 圆角使用超椭圆曲线而非正圆弧，使直线边与圆角的衔接处曲率平滑归零，过渡更自然。
/// 半径达到短边一半（胶囊）时退化为标准半圆端。
/// </summary>
[ContentProperty(nameof(Child))]
public sealed class SquircleBorder : Decorator
{
    // 超椭圆指数：2 = 正圆弧，越大越接近方角；4 为常见 squircle 观感。
    private const double CornerExponent = 4.0;
    private const int CornerSegments = 16;

    public static readonly DependencyProperty BackgroundProperty = DependencyProperty.Register(
        nameof(Background), typeof(Brush), typeof(SquircleBorder),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BorderBrushProperty = DependencyProperty.Register(
        nameof(BorderBrush), typeof(Brush), typeof(SquircleBorder),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BorderThicknessProperty = DependencyProperty.Register(
        nameof(BorderThickness), typeof(Thickness), typeof(SquircleBorder),
        new FrameworkPropertyMetadata(default(Thickness),
            FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.Register(
        nameof(CornerRadius), typeof(double), typeof(SquircleBorder),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PaddingProperty = DependencyProperty.Register(
        nameof(Padding), typeof(Thickness), typeof(SquircleBorder),
        new FrameworkPropertyMetadata(default(Thickness), FrameworkPropertyMetadataOptions.AffectsMeasure));

    private Geometry? _fillGeometry;
    private Geometry? _strokeGeometry;
    private double _cachedWidth;
    private double _cachedHeight;
    private double _cachedRadius;
    private double _cachedThickness;

    public Brush? Background
    {
        get => (Brush?)GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    public Brush? BorderBrush
    {
        get => (Brush?)GetValue(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    public Thickness BorderThickness
    {
        get => (Thickness)GetValue(BorderThicknessProperty);
        set => SetValue(BorderThicknessProperty, value);
    }

    public double CornerRadius
    {
        get => (double)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    public Thickness Padding
    {
        get => (Thickness)GetValue(PaddingProperty);
        set => SetValue(PaddingProperty, value);
    }

    protected override Size MeasureOverride(Size constraint)
    {
        var border = BorderThickness;
        var padding = Padding;
        var chromeWidth = border.Left + border.Right + padding.Left + padding.Right;
        var chromeHeight = border.Top + border.Bottom + padding.Top + padding.Bottom;

        if (Child is null)
        {
            return new Size(
                Math.Min(chromeWidth, constraint.Width),
                Math.Min(chromeHeight, constraint.Height));
        }

        Child.Measure(new Size(
            Math.Max(0, constraint.Width - chromeWidth),
            Math.Max(0, constraint.Height - chromeHeight)));

        var desired = Child.DesiredSize;
        return new Size(
            Math.Min(constraint.Width, desired.Width + chromeWidth),
            Math.Min(constraint.Height, desired.Height + chromeHeight));
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        if (Child is not null)
        {
            var border = BorderThickness;
            var padding = Padding;
            var x = border.Left + padding.Left;
            var y = border.Top + padding.Top;
            var width = Math.Max(0, arrangeSize.Width - x - border.Right - padding.Right);
            var height = Math.Max(0, arrangeSize.Height - y - border.Bottom - padding.Bottom);
            Child.Arrange(new Rect(x, y, width, height));
        }

        return arrangeSize;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        EnsureGeometries(width, height);

        if (Background is { } background && _fillGeometry is not null)
        {
            dc.DrawGeometry(background, null, _fillGeometry);
        }

        // 本工程圆角容器边框均为均匀宽度，取 Left 即可。
        var thickness = BorderThickness.Left;
        if (BorderBrush is { } borderBrush && thickness > 0 && _strokeGeometry is not null)
        {
            dc.DrawGeometry(null, new Pen(borderBrush, thickness), _strokeGeometry);
        }
    }

    private void EnsureGeometries(double width, double height)
    {
        var radius = Math.Max(0, CornerRadius);
        var thickness = BorderThickness.Left;
        if (_fillGeometry is not null
            && _cachedWidth == width
            && _cachedHeight == height
            && _cachedRadius == radius
            && _cachedThickness == thickness)
        {
            return;
        }

        _fillGeometry = BuildGeometry(0, 0, width, height, radius);
        if (thickness > 0)
        {
            var inset = thickness / 2;
            _strokeGeometry = BuildGeometry(
                inset, inset, width - thickness, height - thickness, Math.Max(0, radius - inset));
        }
        else
        {
            _strokeGeometry = null;
        }

        _cachedWidth = width;
        _cachedHeight = height;
        _cachedRadius = radius;
        _cachedThickness = thickness;
    }

    private static Geometry BuildGeometry(double x, double y, double width, double height, double radius)
    {
        var w = Math.Max(0, width);
        var h = Math.Max(0, height);
        var right = x + w;
        var bottom = y + h;
        var r = Math.Min(radius, Math.Min(w, h) / 2);

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(x + r, y), true, true);

            if (r <= 0.01)
            {
                ctx.LineTo(new Point(right, y), true, false);
                ctx.LineTo(new Point(right, bottom), true, false);
                ctx.LineTo(new Point(x, bottom), true, false);
            }
            else
            {
                // 半径达到短边一半时是胶囊，保持标准半圆端；否则用超椭圆连续圆角。
                var exponent = r >= Math.Min(w, h) / 2 - 0.01 ? 2.0 : CornerExponent;

                ctx.LineTo(new Point(right - r, y), true, false);
                AppendCorner(ctx, right, y, -1, 1, r, exponent, reversed: false);

                ctx.LineTo(new Point(right, bottom - r), true, false);
                AppendCorner(ctx, right, bottom, -1, -1, r, exponent, reversed: true);

                ctx.LineTo(new Point(x + r, bottom), true, false);
                AppendCorner(ctx, x, bottom, 1, -1, r, exponent, reversed: false);

                ctx.LineTo(new Point(x, y + r), true, false);
                AppendCorner(ctx, x, y, 1, 1, r, exponent, reversed: true);
            }
        }

        geometry.Freeze();
        return geometry;
    }

    /// <summary>
    /// 追加一个超椭圆圆角：局部坐标以角点为原点，从 (r, 0) 过渡到 (0, r)，
    /// 用 (sx, sy) 映射到对应象限；reversed 表示反向遍历（用于顺时针闭合路径）。
    /// </summary>
    private static void AppendCorner(
        StreamGeometryContext ctx,
        double apexX,
        double apexY,
        double sx,
        double sy,
        double radius,
        double exponent,
        bool reversed)
    {
        for (var i = 0; i <= CornerSegments; i++)
        {
            var t = (double)i / CornerSegments;
            if (reversed)
            {
                t = 1 - t;
            }

            var angle = t * Math.PI / 2;
            var offsetX = radius - radius * Math.Pow(Math.Sin(angle), 2 / exponent);
            var offsetY = radius - radius * Math.Pow(Math.Cos(angle), 2 / exponent);
            ctx.LineTo(new Point(apexX + sx * offsetX, apexY + sy * offsetY), true, false);
        }
    }
}
