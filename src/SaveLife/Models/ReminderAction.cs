namespace SaveLife.Models;

/// <summary>提醒动作类型。</summary>
public enum ReminderAction
{
    /// <summary>用默认浏览器/外壳打开指定地址（网页或本地文件/页面）。</summary>
    OpenUrl,

    /// <summary>弹出置顶提醒卡片显示文案。</summary>
    Popup,
}
