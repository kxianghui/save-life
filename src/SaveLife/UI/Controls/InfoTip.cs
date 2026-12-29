using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace SaveLife.UI.Controls;

/// <summary>
/// 字段提示图标：鼠标移入立刻在图标正下方浮现小浮框，移出关闭。
/// 无手型光标、无 hover 高亮，纯展示。
/// </summary>
public sealed class InfoTip : Control
{
    private const double ShadowInset = 10; // 浮框模板为投影预留的透明边距
    private const double Gap = 6;          // 浮框与图标的间距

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
            _popup.CustomPopupPlacementCallback = Place;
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

        _popup.IsOpen = true;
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

    private CustomPopupPlacement[] Place(Size popupSize, Size targetSize, Point offset)
    {
        // 回调中的 popupSize 为浮框卡片尺寸；PopUpRoot 四周另含 ShadowInset 透明边距
        var x = (targetSize.Width - popupSize.Width) / 2 - ShadowInset;
        var y = targetSize.Height + Gap - ShadowInset;
        return [new CustomPopupPlacement(new Point(x, y), PopupPrimaryAxis.Horizontal)];
    }
}
