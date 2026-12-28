namespace SaveLife.Models;

/// <summary>提醒列表中的一条。</summary>
public sealed class ReminderItem
{
    /// <summary>文案字数上限：适配固定宽度的通知弹框（约两行中文）。</summary>
    public const int TextMaxLength = 24;

    /// <summary>提醒文案。</summary>
    public string Text { get; set; } = "";

    /// <summary>动作类型。</summary>
    public ReminderAction Action { get; set; } = ReminderAction.Popup;

    /// <summary>目标地址，仅 <see cref="ReminderAction.OpenUrl"/> 需要。</summary>
    public string? TargetUrl { get; set; }

    /// <summary>本条提醒的触发间隔（分钟）；&lt;= 0 表示未设置，加载旧配置时按迁移规则填充。</summary>
    public int IntervalMinutes { get; set; }

    /// <summary>是否启用；停用的条目不参与调度（默认启用，旧配置缺省字段时为 true）。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>打开网页前是否需要点击确认（默认 true：弹框显示「打开网页」按钮；false：到点自动打开）。</summary>
    public bool RequireConfirm { get; set; } = true;
}
