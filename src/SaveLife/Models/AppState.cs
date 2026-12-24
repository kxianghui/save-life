namespace SaveLife.Models;

/// <summary>运行状态（持久化到 state.json，与用户配置分离）。</summary>
public sealed class AppState
{
    /// <summary>轮换指针：下一次要触发的条目下标。</summary>
    public int CurrentIndex { get; set; }

    /// <summary>是否处于暂停。</summary>
    public bool Paused { get; set; }

    /// <summary>上次成功触发的 UTC 时刻。</summary>
    public DateTime? LastFiredAtUtc { get; set; }
}
