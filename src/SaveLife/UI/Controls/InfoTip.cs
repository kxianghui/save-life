using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace SaveLife.UI.Controls;

/// <summary>
/// 字段提示图标：鼠标移入立刻在图标正上方浮现小浮框，移出关闭。
/// Text 含多行时按条目拆分并以圆点项目符号逐条展示。
/// 无手型光标、无 hover 高亮，纯展示。
/// </summary>
public sealed class InfoTip : Control
{
    private const double ShadowInset = 10; // 浮框模板为投影预留的透明边距
    private const double Gap = 6;          // 浮框与图标的间距

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(InfoTip), new PropertyMetadata(string.Empty, OnTextChanged));

    private Popup? _popup;
    private StackPanel? _lines;

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _popup = GetTemplateChild("PART_Popup") as Popup;
        _lines = GetTemplateChild("PART_Lines") as StackPanel;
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
        if (_lines == null)
        {
            return;
        }

        _lines.Children.Clear();
        var items = Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var bullet = items.Length > 1; // 多条提示逐条加圆点，明确是独立条目
        for (var i = 0; i < items.Length; i++)
        {
            _lines.Children.Add(new TextBlock
            {
                Text = bullet ? $"• {items[i]}" : items[i],
                Margin = new Thickness(0, i == 0 ? 0 : 4, 0, 0),
            });
        }
    }

    private CustomPopupPlacement[] Place(Size popupSize, Size targetSize, Point offset)
    {
        // 回调中的 popupSize 为浮框卡片尺寸；PopUpRoot 四周另含 ShadowInset 透明边距
        var x = (targetSize.Width - popupSize.Width) / 2 - ShadowInset;
        var y = -Gap - popupSize.Height - ShadowInset;
        return [new CustomPopupPlacement(new Point(x, y), PopupPrimaryAxis.Horizontal)];
    }
}
