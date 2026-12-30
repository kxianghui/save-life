using System.Diagnostics;
using System.Windows;
using SaveLife.Models;
using SaveLife.UI;

namespace SaveLife.Services;

/// <summary>
/// 按提醒条目的动作类型执行：弹窗提醒，或网页提醒（需点击确认时弹框按钮打开；否则到点自动打开并仅显示文案）。
/// 并统一负责当前弹框的堆叠排版。需在 UI 线程调用。
/// </summary>
public sealed class ActionDispatcher
{
    private const double ScreenMargin = 16;
    private const double StackGap = 8;

    // 当前显示中的弹框，顺序即堆叠顺序（旧 → 新，自下而上）；仅在 UI 线程访问。
    private readonly List<ToastWindow> _openToasts = new();

    public void Dispatch(ReminderItem item, AppConfig config)
    {
        // 条目值 >= 0 时优先，-1 时沿用基础设置。
        var autoCloseSeconds = item.ResolveAutoCloseSeconds(config.PopupAutoCloseSeconds);
        switch (item.Action)
        {
            // 地址缺失的 OpenUrl 回退为弹窗，避免提醒静默消失。
            case ReminderAction.OpenUrl when !string.IsNullOrWhiteSpace(item.TargetUrl):
                if (item.RequireConfirm)
                {
                    ShowToast(ToastWindow.CreateWebConfirm(item.Text, item.TargetUrl!, config, autoCloseSeconds));
                }
                else
                {
                    OpenUrl(item.TargetUrl!);
                    ShowToast(ToastWindow.CreateWebAuto(item.Text, config, autoCloseSeconds));
                }

                break;

            case ReminderAction.Popup:
            default:
                ShowToast(ToastWindow.CreatePopup(item.Text, config, autoCloseSeconds));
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
        toast.SizeChanged += (_, _) => LayoutToasts();
        toast.Closed += (_, _) =>
        {
            _openToasts.Remove(toast);
            LayoutToasts();
        };
        toast.Show();
        LayoutToasts();
    }

    /// <summary>按各弹框实际卡片高度自工作区右下角向上重新排版，避免混排或关闭后留空/重叠。</summary>
    private void LayoutToasts()
    {
        if (_openToasts.Count == 0)
        {
            return;
        }

        var area = SystemParameters.WorkArea;
        var heights = _openToasts.Select(t => t.CardHeight).ToList();
        var tops = ToastStackLayout.ComputeCardTops(heights, area.Bottom, ScreenMargin, StackGap, area.Top);
        for (var i = 0; i < _openToasts.Count; i++)
        {
            var toast = _openToasts[i];
            // 投影只保留在最下方卡片（i == 0），堆叠时避免上层投影压在下层卡片顶部
            toast.SetShadowVisible(i == 0);
            toast.PlaceCardAt(area.Right - ScreenMargin - toast.CardWidth, tops[i]);
        }
    }
}
