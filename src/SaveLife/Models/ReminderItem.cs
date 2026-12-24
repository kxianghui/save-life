namespace SaveLife.Models;

/// <summary>提醒列表中的一条。</summary>
public sealed class ReminderItem
{
    /// <summary>提醒文案。</summary>
    public string Text { get; set; } = "";

    /// <summary>动作类型。</summary>
    public ReminderAction Action { get; set; } = ReminderAction.Popup;

    /// <summary>目标地址，仅 <see cref="ReminderAction.OpenUrl"/> 需要。</summary>
    public string? TargetUrl { get; set; }
}
