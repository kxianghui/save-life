namespace SaveLife.Models;

/// <summary>提醒列表中的一条。</summary>
public sealed class ReminderItem
{
    /// <summary>文案字数上限：适配固定宽度的通知弹框（约两行中文）。</summary>
    public const int TextMaxLength = 24;

    /// <summary>间隔提醒的最大间隔（分钟）。</summary>
    public const int IntervalMaxMinutes = 360;

    /// <summary>弹框自动关闭秒数最小值：-1 表示不单独设置、沿用基础设置。</summary>
    public const int AutoCloseMin = -1;

    /// <summary>弹框自动关闭秒数最大值（秒）。</summary>
    public const int AutoCloseMax = 60;

    /// <summary>提醒文案。</summary>
    public string Text { get; set; } = "";

    /// <summary>动作类型。</summary>
    public ReminderAction Action { get; set; } = ReminderAction.Popup;

    /// <summary>目标地址，仅 <see cref="ReminderAction.OpenUrl"/> 需要。</summary>
    public string? TargetUrl { get; set; }

    /// <summary>触发方式：间隔（默认）或定点。</summary>
    public ReminderScheduleKind ScheduleKind { get; set; } = ReminderScheduleKind.Interval;

    /// <summary>本条提醒的触发间隔（分钟）；仅间隔提醒使用，&lt;= 0 表示未设置，加载旧配置时按迁移规则填充。</summary>
    public int IntervalMinutes { get; set; }

    /// <summary>定点提醒的每日触发时刻，"HH:mm"；仅定点提醒使用。</summary>
    public string? TimeOfDay { get; set; }

    /// <summary>是否启用；停用的条目不参与调度（默认启用，旧配置缺省字段时为 true）。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>打开网页前是否需要点击确认（默认 true：弹框显示「打开网页」按钮；false：到点自动打开）。</summary>
    public bool RequireConfirm { get; set; } = true;

    /// <summary>
    /// 本条提醒的弹框自动关闭秒数：-1 表示不单独设置、沿用基础设置（旧配置缺省默认），
    /// 0 表示不自动关闭，1–60 为秒数。
    /// </summary>
    public int PopupAutoCloseSeconds { get; set; } = AutoCloseMin;

    /// <summary>解析生效的自动关闭秒数：条目值 &gt;= 0 时优先，否则沿用基础设置。</summary>
    public int ResolveAutoCloseSeconds(int globalSeconds) =>
        PopupAutoCloseSeconds >= 0 ? PopupAutoCloseSeconds : globalSeconds;
}
