using System.Drawing;
using System.Windows.Forms;

namespace SaveLife.UI.Theme;

/// <summary>
/// 托盘右键菜单的主题渲染器：白底、Border 分隔、HoverBack 选中、Text/DisabledText 文字，
/// 去掉系统默认的蓝色渐变与圆角，和 DESIGN_TOKENS.md 的浅色风格一致。
/// </summary>
internal sealed class ThemeMenuRenderer : ToolStripProfessionalRenderer
{
    public ThemeMenuRenderer()
        : base(new ThemeColorTable())
    {
        RoundedEdges = false;
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item is { Enabled: false } ? Tokens.DisabledText : Tokens.Text;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        using var brush = new SolidBrush(Tokens.CardBack);
        e.Graphics.FillRectangle(brush, e.AffectedBounds);
    }

    private sealed class ThemeColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Tokens.CardBack;
        public override Color ImageMarginGradientBegin => Tokens.CardBack;
        public override Color ImageMarginGradientMiddle => Tokens.CardBack;
        public override Color ImageMarginGradientEnd => Tokens.CardBack;
        public override Color MenuBorder => Tokens.Border;
        public override Color MenuItemBorder => Tokens.Border;
        public override Color MenuItemSelected => Tokens.HoverBack;
        public override Color MenuItemSelectedGradientBegin => Tokens.HoverBack;
        public override Color MenuItemSelectedGradientEnd => Tokens.HoverBack;
        public override Color SeparatorDark => Tokens.Border;
        public override Color SeparatorLight => Tokens.Border;
        public override Color ToolStripBorder => Tokens.Border;
    }
}
