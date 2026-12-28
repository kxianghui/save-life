using System.ComponentModel;
using SaveLife.Models;

namespace SaveLife.UI;

/// <summary>提醒列表行的展示模型：包装 <see cref="ReminderItem"/>，提供徽章、间隔、启停等展示属性。</summary>
public sealed class ReminderRowVm : INotifyPropertyChanged
{
    public ReminderRowVm(ReminderItem item)
    {
        Item = item;
    }

    public ReminderItem Item { get; }

    public string Text => Item.Text;

    public bool IsWeb => Item.Action == ReminderAction.OpenUrl;

    public bool IsFixed => Item.ScheduleKind == ReminderScheduleKind.FixedTime;

    public string BadgeText => IsWeb ? "网页" : "弹窗";

    public string ScheduleText => IsFixed
        ? $"每天 {(string.IsNullOrWhiteSpace(Item.TimeOfDay) ? "—" : Item.TimeOfDay)}"
        : $"每 {Item.IntervalMinutes} 分钟";

    public bool Enabled => Item.Enabled;

    public string StateToolTip => Enabled ? "启用中（点击停用）" : "已停用（点击启用）";

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>通知所有绑定属性刷新（文本、徽章、间隔、启用状态可能同时变化）。</summary>
    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}
