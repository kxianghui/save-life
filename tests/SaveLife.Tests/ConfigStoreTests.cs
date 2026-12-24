using SaveLife.Models;
using SaveLife.Services;

namespace SaveLife.Tests;

public sealed class ConfigStoreTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly AppPaths _paths;
    private readonly ConfigStore _store;

    public ConfigStoreTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "SaveLifeCfg_" + Guid.NewGuid().ToString("N"));
        _paths = new AppPaths(_tempRoot);
        _store = new ConfigStore(_paths);
    }

    [Fact]
    public void SaveConfig_ThenLoad_RoundTripsFieldsAndOrder()
    {
        var config = new AppConfig
        {
            IntervalMinutes = 30,
            WindowStart = "08:30",
            WindowEnd = "17:45",
            PopupAutoCloseSeconds = 10,
            PopupSoundEnabled = false,
            Items = new List<ReminderItem>
            {
                new() { Text = "打开看板", Action = ReminderAction.OpenUrl, TargetUrl = "https://example.com" },
                new() { Text = "喝水", Action = ReminderAction.Popup },
            },
        };

        _store.SaveConfig(config);
        var loaded = _store.LoadConfig();

        Assert.Equal(30, loaded.IntervalMinutes);
        Assert.Equal("08:30", loaded.WindowStart);
        Assert.Equal("17:45", loaded.WindowEnd);
        Assert.Equal(10, loaded.PopupAutoCloseSeconds);
        Assert.False(loaded.PopupSoundEnabled);
        Assert.Equal(2, loaded.Items.Count);
        Assert.Equal("打开看板", loaded.Items[0].Text);
        Assert.Equal(ReminderAction.OpenUrl, loaded.Items[0].Action);
        Assert.Equal("https://example.com", loaded.Items[0].TargetUrl);
        Assert.Equal(ReminderAction.Popup, loaded.Items[1].Action);
    }

    [Fact]
    public void LoadConfig_MissingFile_ReturnsDefaults()
    {
        var loaded = _store.LoadConfig();

        Assert.Equal(45, loaded.IntervalMinutes);
        Assert.Single(loaded.Items);
    }

    [Fact]
    public void LoadConfig_InvalidJson_FallsBackToDefaultsAndCanBeOverwritten()
    {
        Directory.CreateDirectory(_tempRoot);
        File.WriteAllText(_paths.ConfigFile, "{ this is not valid json ");

        var loaded = _store.LoadConfig();
        Assert.Equal(45, loaded.IntervalMinutes);

        // 可被下一次保存覆盖修复
        _store.SaveConfig(new AppConfig
        {
            IntervalMinutes = 20,
            Items = { new ReminderItem { Text = "x" } },
        });

        Assert.Equal(20, _store.LoadConfig().IntervalMinutes);
    }

    [Fact]
    public void SaveState_ThenLoad_RoundTrips()
    {
        var state = new AppState
        {
            CurrentIndex = 3,
            Paused = true,
            LastFiredAtUtc = new DateTime(2026, 12, 24, 2, 0, 0, DateTimeKind.Utc),
        };

        _store.SaveState(state);
        var loaded = _store.LoadState();

        Assert.Equal(3, loaded.CurrentIndex);
        Assert.True(loaded.Paused);
        Assert.Equal(state.LastFiredAtUtc, loaded.LastFiredAtUtc);
    }

    [Fact]
    public void SaveConfig_EmptyItems_LoadsAsEmpty()
    {
        _store.SaveConfig(new AppConfig { Items = new List<ReminderItem>() });

        Assert.Empty(_store.LoadConfig().Items);
    }

    [Theory]
    [InlineData("09:00", "18:00", true)]
    [InlineData("18:00", "09:00", false)]
    [InlineData("bad", "18:00", false)]
    public void TryValidate_WindowRules(string start, string end, bool expected)
    {
        var config = new AppConfig
        {
            WindowStart = start,
            WindowEnd = end,
            Items = { new ReminderItem { Text = "x" } },
        };

        Assert.Equal(expected, config.TryValidate(out _));
    }

    [Fact]
    public void TryValidate_OpenUrlRequiresTarget()
    {
        var config = new AppConfig
        {
            Items = { new ReminderItem { Text = "看板", Action = ReminderAction.OpenUrl, TargetUrl = null } },
        };

        Assert.False(config.TryValidate(out _));

        config.Items[0].TargetUrl = "https://example.com";
        Assert.True(config.TryValidate(out _));
    }

    [Fact]
    public void LoadConfig_NullItems_NormalizesToEmptyList()
    {
        Directory.CreateDirectory(_tempRoot);
        File.WriteAllText(_paths.ConfigFile,
            "{\"IntervalMinutes\":30,\"WindowStart\":\"09:00\",\"WindowEnd\":\"18:00\",\"PopupAutoCloseSeconds\":0,\"PopupSoundEnabled\":true,\"Items\":null}");

        var loaded = _store.LoadConfig();

        Assert.NotNull(loaded.Items);
        Assert.Empty(loaded.Items);
        Assert.Equal(30, loaded.IntervalMinutes);
    }

    [Fact]
    public void TryValidate_IntervalNotShorterThanWindow_IsInvalid()
    {
        var config = new AppConfig
        {
            IntervalMinutes = 600,
            WindowStart = "09:00",
            WindowEnd = "18:00",
            Items = { new ReminderItem { Text = "x" } },
        };

        Assert.False(config.TryValidate(out _));

        config.IntervalMinutes = 45;
        Assert.True(config.TryValidate(out _));
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
        catch
        {
            // 忽略清理失败。
        }
    }
}
