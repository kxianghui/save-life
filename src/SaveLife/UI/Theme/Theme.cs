using System.Drawing;

namespace SaveLife.UI.Theme;

/// <summary>
/// 设计 Token 的机器可读常量表，严格对应 <c>DESIGN_TOKENS.md</c> 第 8 节 JSON（Toolbox Light，浅色单主题）。
/// 组件只允许引用此处 token，禁止写死颜色 / 圆角 / 间距 / 字号。
/// 新增 token 时必须同步更新 <c>DESIGN_TOKENS.md</c> 与本文件。
/// 尺寸为 96 DPI 逻辑像素；字体为 pt。
/// </summary>
internal static class Tokens
{
    // ---- 1. 颜色（核心） ----
    public static readonly Color FormBack = Hex(0xF6F8FB);      // 窗口 / 分组区背景
    public static readonly Color CardBack = Hex(0xFFFFFF);      // 卡片 / 输入框 / 列表背景
    public static readonly Color Border = Hex(0xDFE4EB);        // 卡片 / 输入框默认边框
    public static readonly Color BorderHover = Hex(0xC1CAD6);   // 输入框 / 次级按钮 hover 边框
    public static readonly Color Text = Hex(0x1F242C);          // 主文本
    public static readonly Color Muted = Hex(0x6E7784);         // 次要文本（标签 / 表头 / 提示）
    public static readonly Color Accent = Hex(0x2F6BFF);        // 主色（主按钮 / 焦点）
    public static readonly Color AccentHover = Hex(0x1F5BEB);   // 主按钮 hover
    public static readonly Color AccentPressed = Hex(0x174CCD); // 主按钮按下
    public static readonly Color AccentSoft = Hex(0xEAF1FF);    // 选中背景 / hover 背景
    public static readonly Color SelectedBack = Hex(0xEAF1FF);  // 列表选中行
    public static readonly Color HoverBack = Hex(0xF4F7FB);     // 列表 / 按钮 hover
    public static readonly Color DisabledBack = Hex(0xF1F3F6);  // 禁用填充
    public static readonly Color DisabledText = Hex(0xA6ADB8);  // 禁用文字

    // ---- 1.2 实现补充色 ----
    public static readonly Color ControlPressedBack = Hex(0xE8EDF5);         // 次级按钮按下填充
    public static readonly Color FocusRingOnAccent = Color.FromArgb(150, 255, 255, 255); // 主按钮焦点环（白 59%）

    // ---- 2. 圆角 ----
    public const int RadiusControl = 8;
    public const int RadiusCard = 12;

    // ---- 3. 间距 ----
    public const int Xs = 4;
    public const int Sm = 8;
    public const int Md = 12;
    public const int Lg = 16;
    public const int Xl = 24;

    // ---- 3.3 尺寸（本两处界面用到者） ----
    public const int ControlHeight = 32;

    // ---- 5.x 焦点环 ----
    public const int FocusRingInset = 3;
    public const int FocusRingRadius = RadiusControl - FocusRingInset; // = 5

    // ---- 4. 字体（进程级复用，避免 GDI 句柄泄漏） ----
    public static readonly Font UiFont = new("Microsoft YaHei UI", 9f, FontStyle.Regular);
    public static readonly Font HeaderFont = new("Microsoft YaHei UI", 9f, FontStyle.Bold);
    public static readonly Font PopupTitleFont = new("Microsoft YaHei UI", 12f, FontStyle.Bold);

    private static Color Hex(int rgb) =>
        Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
}
