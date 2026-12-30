using System.Globalization;

namespace SaveLife.Models;

/// <summary>用户配置（持久化到 config.json）。</summary>
public sealed class AppConfig
{
    /// <summary>旧的全局固定间隔（分钟）；仅作旧配置迁移来源，不再参与调度。</summary>
    public int IntervalMinutes { get; set; } = 45;

    /// <summary>每日工作时段开始，"HH:mm"。</summary>
    public string WindowStart { get; set; } = "08:30";

    /// <summary>每日工作时段结束，"HH:mm"。</summary>
    public string WindowEnd { get; set; } = "17:30";

    /// <summary>弹窗卡片自动关闭秒数；0 表示不自动关闭、需手动关闭。</summary>
    public int PopupAutoCloseSeconds { get; set; } = 0;

    /// <summary>弹窗卡片是否播放轻提示音。</summary>
    public bool PopupSoundEnabled { get; set; } = false;

    /// <summary>是否按法定节假日/调休判断工作日；关闭后每天（时段内）都提醒。</summary>
    public bool HolidayCheckEnabled { get; set; } = true;

    /// <summary>提醒列表，有序。</summary>
    public List<ReminderItem> Items { get; set; } = new();

    /// <summary>解析工作时段起止。</summary>
    public bool TryGetWindow(out TimeOnly start, out TimeOnly end)
    {
        start = default;
        end = default;
        return TryParseWindow(WindowStart, out start) && TryParseWindow(WindowEnd, out end);
    }

    private static readonly string[] TimeFormats = ["HH:mm", "H:mm"];

    /// <summary>解析 "HH:mm" 或 "H:mm" 形式的时间。</summary>
    public static bool TryParseTime(string? text, out TimeOnly value)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            value = default;
            return false;
        }

        return TimeOnly.TryParseExact(text, TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out value)
            || TimeOnly.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
    }

    /// <summary>解析工作时段起止时刻（与 <see cref="TryParseTime"/> 同一规则）。</summary>
    public static bool TryParseWindow(string? text, out TimeOnly value) => TryParseTime(text, out value);

    /// <summary>校验配置是否合法；不合法时给出错误信息。</summary>
    public bool TryValidate(out string? error)
    {
        if (!TryParseWindow(WindowStart, out var start) || !TryParseWindow(WindowEnd, out var end))
        {
            error = "工作时段格式必须为 HH:mm。";
            return false;
        }

        if (start >= end)
        {
            error = "工作时段结束必须晚于开始。";
            return false;
        }

        // 首触发在“时段开始 + 间隔”；若某条间隔不小于时段长度，该条将永远不会触发。
        var windowLength = (end - start).TotalMinutes;

        foreach (var item in Items)
        {
            if (string.IsNullOrWhiteSpace(item.Text))
            {
                error = "每条提醒的文案不能为空。";
                return false;
            }

            if (item.Text.Length > ReminderItem.TextMaxLength)
            {
                error = $"每条提醒的文案不能超过 {ReminderItem.TextMaxLength} 个字。";
                return false;
            }

            if (item.PopupAutoCloseSeconds < ReminderItem.AutoCloseMin
                || item.PopupAutoCloseSeconds > ReminderItem.AutoCloseMax)
            {
                error = $"每条提醒的弹框自动关闭必须在 {ReminderItem.AutoCloseMin}–{ReminderItem.AutoCloseMax} 秒之间（-1 表示沿用基础设置）。";
                return false;
            }

            if (item.ScheduleKind == ReminderScheduleKind.FixedTime)
            {
                if (!TryParseTime(item.TimeOfDay, out _))
                {
                    error = "定点提醒的时刻格式必须为 HH:mm。";
                    return false;
                }
            }
            else
            {
                if (item.IntervalMinutes <= 0)
                {
                    error = "每条提醒的间隔必须大于 0 分钟。";
                    return false;
                }

                if (item.IntervalMinutes > ReminderItem.IntervalMaxMinutes)
                {
                    error = $"每条提醒的间隔不能超过 {ReminderItem.IntervalMaxMinutes} 分钟。";
                    return false;
                }

                if (item.IntervalMinutes >= windowLength)
                {
                    error = "每条提醒的间隔必须小于工作时段长度。";
                    return false;
                }
            }

            if (item.Action == ReminderAction.OpenUrl && string.IsNullOrWhiteSpace(item.TargetUrl))
            {
                error = "“打开网页”的提醒必须填写地址。";
                return false;
            }
        }

        error = null;
        return true;
    }
}
