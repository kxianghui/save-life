using System.Diagnostics;
using SaveLife.Models;
using SaveLife.UI;

namespace SaveLife.Services;

/// <summary>按提醒条目的动作类型执行：打开网页/本地文件，或弹出提醒卡片。需在 UI 线程调用。</summary>
public sealed class ActionDispatcher
{
    public void Dispatch(ReminderItem item, AppConfig config)
    {
        switch (item.Action)
        {
            case ReminderAction.OpenUrl:
                OpenUrl(item.TargetUrl);
                break;

            case ReminderAction.Popup:
            default:
                ShowPopup(item.Text, config);
                break;
        }
    }

    private static void OpenUrl(string? target)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch
        {
            // 打开失败（非法地址/无关联程序）静默忽略，不崩溃主进程。
        }
    }

    private static void ShowPopup(string text, AppConfig config)
    {
        var form = new PopupForm(text, config.PopupAutoCloseSeconds, config.PopupSoundEnabled);
        form.FormClosed += (_, _) => form.Dispose();
        form.Show();
    }
}
