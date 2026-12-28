using System.IO;

namespace SaveLife.Services;

/// <summary>应用数据目录与文件路径（默认 %APPDATA%\SaveLife）。</summary>
public sealed class AppPaths
{
    public AppPaths(string? root = null)
    {
        Root = string.IsNullOrWhiteSpace(root)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SaveLife")
            : root;
    }

    /// <summary>数据根目录。</summary>
    public string Root { get; }

    /// <summary>用户配置文件。</summary>
    public string ConfigFile => Path.Combine(Root, "config.json");

    /// <summary>运行状态文件。</summary>
    public string StateFile => Path.Combine(Root, "state.json");

    /// <summary>节假日缓存目录。</summary>
    public string HolidaysDir => Path.Combine(Root, "holidays");

    /// <summary>某年的节假日缓存文件。</summary>
    public string HolidayFile(int year) => Path.Combine(HolidaysDir, $"{year}.json");

    /// <summary>确保根目录与缓存目录存在。</summary>
    public void EnsureRoot()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(HolidaysDir);
    }
}
