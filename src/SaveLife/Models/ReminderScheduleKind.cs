namespace SaveLife.Models;

/// <summary>提醒的触发方式。</summary>
public enum ReminderScheduleKind
{
    /// <summary>间隔提醒：在工作日的工作时段内按各自间隔重复触发。</summary>
    Interval,

    /// <summary>定点提醒：每日固定时刻触发，不受工作日与工作时段限制。</summary>
    FixedTime,
}
