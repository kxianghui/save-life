using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace SaveLife.UI.Controls;

/// <summary>
/// 字段提示图标：鼠标移入立刻在指针旁浮现小浮框并随指针移动，移出关闭。
/// 无手型光标、无 hover 高亮，纯展示。
/// </summary>
public sealed class InfoTip : Control
{
    private const double OffsetX = 12; // 浮框相对指针的右偏移
    private const double OffsetY = 14; // 浮框相对指针的下偏移

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(InfoTip), new PropertyMetadata(string.Empty, OnTextChanged));

    private Popup? _popup;
    private TextBlock? _textBlock;

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _popup = GetTemplateChild("PART_Popup") as Popup;
        _textBlock = GetTemplateChild("PART_Text") as TextBlock;
        if (_popup != null)
        {
            _popup.PlacementTarget = this;
        }

        UpdateText();
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        if (_popup == null || string.IsNullOrEmpty(Text))
        {
            return;
        }

        UpdatePosition();
        _popup.IsOpen = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_popup?.IsOpen == true)
        {
            UpdatePosition();
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_popup != null)
        {
            _popup.IsOpen = false;
        }
    }

    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((InfoTip)d).UpdateText();

    private void UpdateText()
    {
        if (_textBlock != null)
        {
            _textBlock.Text = Text;
        }
    }

    private void UpdatePosition()
    {
        if (_popup == null)
        {
            return;
        }

        var p = Mouse.GetPosition(this);
        _popup.HorizontalOffset = p.X + OffsetX;
        _popup.VerticalOffset = p.Y + OffsetY;
    }
}
