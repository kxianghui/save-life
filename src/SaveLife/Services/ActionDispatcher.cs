using System.Diagnostics;
using SaveLife.Models;
using SaveLife.UI;

namespace SaveLife.Services;

/// <summary>
/// 按提醒条目的动作类型执行：弹窗提醒，或网页提醒（需点击确认时弹框按钮打开；否则到点自动打开并仅显示文案）。
/// 需在 UI 线程调用。
/// </summary>
public sealed class ActionDispatcher
{
    // 当前显示中的弹框，用于堆叠偏移定位（仅在 UI 线程访问）。
    private readonly List<ToastWindow> _openToasts = new();

    public void Dispatch(ReminderItem item, AppConfig config)
    {
        switch (item.Action)
        {
            // 地址缺失的 OpenUrl 回退为弹窗，避免提醒静默消失。
            case ReminderAction.OpenUrl when !string.IsNullOrWhiteSpace(item.TargetUrl):
                if (item.RequireConfirm)
                {
                    ShowToast(ToastWindow.CreateWebConfirm(item.Text, item.TargetUrl!, config, _openToasts.Count));
                }
                else
                {
                    OpenUrl(item.TargetUrl!);
                    ShowToast(ToastWindow.CreateWebAuto(item.Text, config, _openToasts.Count));
                }

                break;

            case ReminderAction.Popup:
            default:
                ShowToast(ToastWindow.CreatePopup(item.Text, config, _openToasts.Count));
                break;
        }
    }

    internal static void OpenUrl(string target)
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

    private void ShowToast(ToastWindow toast)
    {
        _openToasts.Add(toast);
        toast.Closed += (_, _) => _openToasts.Remove(toast);
        toast.Show();
    }
}
