using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using SaveLife.Models;

namespace SaveLife.Services;

/// <summary>
/// 配置与运行状态的本地读写：读失败回退默认，写采用原子替换。
/// </summary>
public sealed class ConfigStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly AppPaths _paths;
    private readonly object _writeGate = new();

    public ConfigStore(AppPaths paths)
    {
        _paths = paths;
    }

    /// <summary>构造带有示例项的默认配置。</summary>
    public static AppConfig CreateDefaultConfig()
    {
        return new AppConfig
        {
            IntervalMinutes = 30,
            WindowStart = "08:30",
            WindowEnd = "17:30",
            PopupAutoCloseSeconds = 0,
            PopupSoundEnabled = false,
            HolidayCheckEnabled = true,
            Items = new List<ReminderItem>
            {
                new() { Text = "该起身活动一下了", Action = ReminderAction.Popup, IntervalMinutes = 30 },
            },
        };
    }

    /// <summary>加载用户配置；文件缺失或损坏时返回默认配置。</summary>
    public AppConfig LoadConfig()
    {
        try
        {
            if (!File.Exists(_paths.ConfigFile))
            {
                return CreateDefaultConfig();
            }

            var json = File.ReadAllText(_paths.ConfigFile);
            var config = JsonSerializer.Deserialize<AppConfig>(json, Options);
            if (config is null)
            {
                return CreateDefaultConfig();
            }

            // 显式 "Items": null 反序列化为 null，需归一化，避免下游空引用。
            if (config.Items is null)
            {
                config.Items = new List<ReminderItem>();
            }

            // 丢弃反序列化产生的 null 元素（如 "Items":[null,...]），避免迁移与调度遇到空引用。
            config.Items.RemoveAll(static item => item is null);

            // 迁移旧配置：仅对尚未设置独立间隔的间隔条目，用旧全局间隔（>0 时）否则默认 45 填充；定点条目无需间隔。
            var fallbackInterval = config.IntervalMinutes > 0 ? config.IntervalMinutes : 45;
            foreach (var item in config.Items)
            {
                if (item.ScheduleKind == ReminderScheduleKind.Interval && item.IntervalMinutes <= 0)
                {
                    item.IntervalMinutes = fallbackInterval;
                }
            }

            return config;
        }
        catch
        {
            return CreateDefaultConfig();
        }
    }

    /// <summary>保存用户配置（原子写）。</summary>
    public void SaveConfig(AppConfig config)
    {
        _paths.EnsureRoot();
        WriteAtomic(_paths.ConfigFile, JsonSerializer.Serialize(config, Options));
    }

    /// <summary>加载运行状态；文件缺失或损坏时返回默认状态。</summary>
    public AppState LoadState()
    {
        try
        {
            if (!File.Exists(_paths.StateFile))
            {
                return new AppState();
            }

            var json = File.ReadAllText(_paths.StateFile);
            return JsonSerializer.Deserialize<AppState>(json, Options) ?? new AppState();
        }
        catch
        {
            return new AppState();
        }
    }

    /// <summary>保存运行状态（原子写）。为避免崩溃，写入失败时静默忽略。</summary>
    public void SaveState(AppState state)
    {
        try
        {
            _paths.EnsureRoot();
            WriteAtomic(_paths.StateFile, JsonSerializer.Serialize(state, Options));
        }
        catch
        {
            // 运行状态为尽力而为的持久化，失败不影响提醒功能。
        }
    }

    private void WriteAtomic(string path, string content)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        // 串行化同一实例的写入，且每次用独立临时文件名，避免并发写同一 .tmp 冲突。
        lock (_writeGate)
        {
            var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(tmp, content);
                File.Move(tmp, path, overwrite: true);
            }
            finally
            {
                if (File.Exists(tmp))
                {
                    try
                    {
                        File.Delete(tmp);
                    }
                    catch
                    {
                        // 忽略清理失败。
                    }
                }
            }
        }
    }
}
