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

    public ConfigStore(AppPaths paths)
    {
        _paths = paths;
    }

    /// <summary>构造带有示例项的默认配置。</summary>
    public static AppConfig CreateDefaultConfig()
    {
        return new AppConfig
        {
            IntervalMinutes = 45,
            WindowStart = "09:00",
            WindowEnd = "18:00",
            PopupAutoCloseSeconds = 0,
            PopupSoundEnabled = true,
            Items = new List<ReminderItem>
            {
                new() { Text = "该起身活动一下了", Action = ReminderAction.Popup },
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
            return config ?? CreateDefaultConfig();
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

    /// <summary>保存运行状态（原子写）。</summary>
    public void SaveState(AppState state)
    {
        _paths.EnsureRoot();
        WriteAtomic(_paths.StateFile, JsonSerializer.Serialize(state, Options));
    }

    private static void WriteAtomic(string path, string content)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tmp = path + ".tmp";
        File.WriteAllText(tmp, content);
        File.Move(tmp, path, overwrite: true);
    }
}
