using System.Diagnostics;
using SaveLife.Models;
using SaveLife.UI;

namespace SaveLife.Services;

/// <summary>按提醒条目的动作类型执行：打开网页/本地文件，或弹出提醒卡片。需在 UI 线程调用。</summary>
public sealed class ActionDispatcher
{
    // 当前显示中的卡片，用于堆叠偏移定位（仅在 UI 线程访问）。
    private readonly List<PopupForm> _openPopups = new();

    public void Dispatch(ReminderItem item, AppConfig config)
    {
        switch (item.Action)
        {
            // 地址缺失的 OpenUrl 回退为弹窗，避免提醒静默消失。
            case ReminderAction.OpenUrl when !string.IsNullOrWhiteSpace(item.TargetUrl):
                OpenUrl(item.TargetUrl!);
                break;

            case ReminderAction.Popup:
            default:
                ShowPopup(item.Text, config);
                break;
        }
    }

    private static void OpenUrl(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch
        {
            // 打开失败（非法地址/无关联程序）静默忽略，不崩溃主进程。
        }
    }

    private void ShowPopup(string text, AppConfig config)
    {
        var form = new PopupForm(text, config.PopupAutoCloseSeconds, config.PopupSoundEnabled, _openPopups.Count);
        _openPopups.Add(form);
        form.FormClosed += (_, _) =>
        {
            _openPopups.Remove(form);
            form.Dispose();
        };
        form.Show();
    }
}
