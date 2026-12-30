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
    public void SaveConfig_ThenLoad_RoundTripsFieldsAndPerItemIntervals()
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
                new() { Text = "打开看板", Action = ReminderAction.OpenUrl, TargetUrl = "https://example.com", IntervalMinutes = 30 },
                new() { Text = "喝水", Action = ReminderAction.Popup, IntervalMinutes = 60 },
            },
        };

        _store.SaveConfig(config);
        var loaded = _store.LoadConfig();

        Assert.Equal("08:30", loaded.WindowStart);
        Assert.Equal("17:45", loaded.WindowEnd);
        Assert.Equal(10, loaded.PopupAutoCloseSeconds);
        Assert.False(loaded.PopupSoundEnabled);
        Assert.Equal(2, loaded.Items.Count);
        Assert.Equal("打开看板", loaded.Items[0].Text);
        Assert.Equal(ReminderAction.OpenUrl, loaded.Items[0].Action);
        Assert.Equal("https://example.com", loaded.Items[0].TargetUrl);
        Assert.Equal(30, loaded.Items[0].IntervalMinutes);
        Assert.Equal(ReminderAction.Popup, loaded.Items[1].Action);
        Assert.Equal(60, loaded.Items[1].IntervalMinutes);
    }

    [Fact]
    public void LoadConfig_MissingFile_ReturnsDefaults()
    {
        var loaded = _store.LoadConfig();

        Assert.Single(loaded.Items);
        Assert.Equal(30, loaded.Items[0].IntervalMinutes);
    }

    [Fact]
    public void LoadConfig_InvalidJson_FallsBackToDefaultsAndCanBeOverwritten()
    {
        Directory.CreateDirectory(_tempRoot);
        File.WriteAllText(_paths.ConfigFile, "{ this is not valid json ");

        var loaded = _store.LoadConfig();
        Assert.Single(loaded.Items);

        // 可被下一次保存覆盖修复
        _store.SaveConfig(new AppConfig
        {
            Items = { new ReminderItem { Text = "x", IntervalMinutes = 20 } },
        });

        Assert.Equal(20, _store.LoadConfig().Items[0].IntervalMinutes);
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

    // ---- 旧配置迁移 ----

    [Fact]
    public void LoadConfig_LegacyGlobalInterval_FillsPerItemIntervals()
    {
        Directory.CreateDirectory(_tempRoot);
        File.WriteAllText(_paths.ConfigFile,
            "{\"IntervalMinutes\":30,\"WindowStart\":\"09:00\",\"WindowEnd\":\"18:00\",\"Items\":[" +
            "{\"Text\":\"a\",\"Action\":\"Popup\"},{\"Text\":\"b\",\"Action\":\"Popup\"}]}");

        var loaded = _store.LoadConfig();

        Assert.Equal(2, loaded.Items.Count);
        Assert.All(loaded.Items, i => Assert.Equal(30, i.IntervalMinutes));
    }

    [Fact]
    public void LoadConfig_MissingIntervalFields_DefaultsTo45()
    {
        Directory.CreateDirectory(_tempRoot);
        File.WriteAllText(_paths.ConfigFile,
            "{\"WindowStart\":\"09:00\",\"WindowEnd\":\"18:00\",\"Items\":[{\"Text\":\"a\",\"Action\":\"Popup\"}]}");

        var loaded = _store.LoadConfig();

        Assert.Equal(45, loaded.Items[0].IntervalMinutes);
    }

    [Fact]
    public void LoadConfig_MixedItemIntervals_BackfillsOnlyUnset()
    {
        Directory.CreateDirectory(_tempRoot);
        File.WriteAllText(_paths.ConfigFile,
            "{\"IntervalMinutes\":30,\"WindowStart\":\"09:00\",\"WindowEnd\":\"18:00\",\"Items\":[" +
            "{\"Text\":\"a\",\"Action\":\"Popup\",\"IntervalMinutes\":90},{\"Text\":\"b\",\"Action\":\"Popup\"}]}");

        var loaded = _store.LoadConfig();

        Assert.Equal(90, loaded.Items[0].IntervalMinutes); // 已设置（>0）的保留
        Assert.Equal(30, loaded.Items[1].IntervalMinutes); // 未设置的用旧全局值
    }

    [Fact]
    public void LoadConfig_GlobalIntervalNonPositive_DefaultsPerItemTo45()
    {
        Directory.CreateDirectory(_tempRoot);
        File.WriteAllText(_paths.ConfigFile,
            "{\"IntervalMinutes\":0,\"WindowStart\":\"09:00\",\"WindowEnd\":\"18:00\",\"Items\":[{\"Text\":\"a\",\"Action\":\"Popup\"}]}");

        var loaded = _store.LoadConfig();

        Assert.Equal(45, loaded.Items[0].IntervalMinutes);
    }

    [Fact]
    public void LoadConfig_NullItemElement_IsDropped()
    {
        Directory.CreateDirectory(_tempRoot);
        File.WriteAllText(_paths.ConfigFile,
            "{\"WindowStart\":\"09:00\",\"WindowEnd\":\"18:00\",\"Items\":[null,{\"Text\":\"a\",\"Action\":\"Popup\",\"IntervalMinutes\":30}]}");

        var loaded = _store.LoadConfig();

        Assert.Single(loaded.Items);
        Assert.Equal(30, loaded.Items[0].IntervalMinutes);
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
    }

    // ---- 逐条校验 ----

    [Fact]
    public void TryValidate_EmptyItems_IsValid()
    {
        var config = new AppConfig();

        Assert.True(config.TryValidate(out _));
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
            Items = { new ReminderItem { Text = "x", IntervalMinutes = 45 } },
        };

        Assert.Equal(expected, config.TryValidate(out _));
    }

    [Fact]
    public void TryValidate_OpenUrlRequiresTarget()
    {
        var config = new AppConfig
        {
            Items = { new ReminderItem { Text = "看板", Action = ReminderAction.OpenUrl, TargetUrl = null, IntervalMinutes = 45 } },
        };

        Assert.False(config.TryValidate(out _));

        config.Items[0].TargetUrl = "https://example.com";
        Assert.True(config.TryValidate(out _));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void TryValidate_NonPositiveInterval_IsInvalid(int interval)
    {
        var config = new AppConfig
        {
            Items = { new ReminderItem { Text = "x", IntervalMinutes = interval } },
        };

        Assert.False(config.TryValidate(out _));
    }

    [Fact]
    public void TryValidate_IntervalNotShorterThanWindow_IsInvalid()
    {
        // 时段 09:00-18:00 长 540 分钟；间隔 600 不小于时段长度 → 拒绝，45 合法。
        var config = new AppConfig
        {
            WindowStart = "09:00",
            WindowEnd = "18:00",
            Items = { new ReminderItem { Text = "x", IntervalMinutes = 600 } },
        };

        Assert.False(config.TryValidate(out _));

        config.Items[0].IntervalMinutes = 45;
        Assert.True(config.TryValidate(out _));
    }

    [Fact]
    public void TryValidate_IntervalEqualsWindowLength_IsInvalid()
    {
        // 时段 09:00-18:00 长 540；间隔恰好等于时段长度也不允许（>= 边界）。
        var config = new AppConfig
        {
            WindowStart = "09:00",
            WindowEnd = "18:00",
            Items = { new ReminderItem { Text = "x", IntervalMinutes = 540 } },
        };

        Assert.False(config.TryValidate(out _));
    }

    [Fact]
    public void LoadConfig_MissingEnabledAndRequireConfirm_DefaultsTrue()
    {
        Directory.CreateDirectory(_tempRoot);
        File.WriteAllText(_paths.ConfigFile,
            "{\"WindowStart\":\"09:00\",\"WindowEnd\":\"18:00\",\"Items\":[{\"Text\":\"a\",\"Action\":\"OpenUrl\",\"TargetUrl\":\"https://example.com\",\"IntervalMinutes\":30}]}");

        var loaded = _store.LoadConfig();

        Assert.True(loaded.Items[0].Enabled);
        Assert.True(loaded.Items[0].RequireConfirm);
    }

    [Fact]
    public void SaveConfig_ThenLoad_RoundTripsEnabledAndRequireConfirm()
    {
        _store.SaveConfig(new AppConfig
        {
            Items =
            {
                new ReminderItem
                {
                    Text = "a",
                    Action = ReminderAction.OpenUrl,
                    TargetUrl = "https://example.com",
                    IntervalMinutes = 30,
                    Enabled = false,
                    RequireConfirm = false,
                },
            },
        });

        var loaded = _store.LoadConfig();

        Assert.False(loaded.Items[0].Enabled);
        Assert.False(loaded.Items[0].RequireConfirm);
    }

    [Fact]
    public void TryValidate_TextLengthBoundary()
    {
        var config = new AppConfig
        {
            Items = { new ReminderItem { Text = new string('字', ReminderItem.TextMaxLength), IntervalMinutes = 45 } },
        };

        Assert.True(config.TryValidate(out _));

        config.Items[0].Text = new string('字', ReminderItem.TextMaxLength + 1);
        Assert.False(config.TryValidate(out _));
    }

    [Fact]
    public void TryValidate_SecondItemInvalid_IsInvalid()
    {
        var config = new AppConfig
        {
            Items =
            {
                new ReminderItem { Text = "ok", IntervalMinutes = 45 },
                new ReminderItem { Text = "bad", IntervalMinutes = 0 },
            },
        };

        Assert.False(config.TryValidate(out _));
    }

    // ---- 定点提醒 ----

    [Fact]
    public void SaveConfig_ThenLoad_RoundTripsScheduleKindAndTimeOfDay()
    {
        _store.SaveConfig(new AppConfig
        {
            Items =
            {
                new ReminderItem { Text = "间隔", IntervalMinutes = 30, ScheduleKind = ReminderScheduleKind.Interval },
                new ReminderItem { Text = "定点", ScheduleKind = ReminderScheduleKind.FixedTime, TimeOfDay = "08:30" },
            },
        });

        var loaded = _store.LoadConfig();

        Assert.Equal(ReminderScheduleKind.Interval, loaded.Items[0].ScheduleKind);
        Assert.Null(loaded.Items[0].TimeOfDay);
        Assert.Equal(ReminderScheduleKind.FixedTime, loaded.Items[1].ScheduleKind);
        Assert.Equal("08:30", loaded.Items[1].TimeOfDay);
    }

    [Fact]
    public void TryValidate_FixedTime_AllowsZeroIntervalAndOutsideWindow()
    {
        // 定点 08:30 落在工作时段 09:00-18:00 之外，且未设置间隔 → 仍合法。
        var config = new AppConfig
        {
            WindowStart = "09:00",
            WindowEnd = "18:00",
            Items =
            {
                new ReminderItem
                {
                    Text = "早间提醒",
                    ScheduleKind = ReminderScheduleKind.FixedTime,
                    TimeOfDay = "08:30",
                    IntervalMinutes = 0,
                },
            },
        };

        Assert.True(config.TryValidate(out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("bad")]
    [InlineData("25:99")]
    public void TryValidate_FixedTime_InvalidTime_IsInvalid(string? time)
    {
        var config = new AppConfig
        {
            Items =
            {
                new ReminderItem
                {
                    Text = "定点",
                    ScheduleKind = ReminderScheduleKind.FixedTime,
                    TimeOfDay = time,
                },
            },
        };

        Assert.False(config.TryValidate(out _));
    }

    [Fact]
    public void TryValidate_FixedTime_IntervalStillIrrelevantAndTextRequired()
    {
        var config = new AppConfig
        {
            Items =
            {
                new ReminderItem
                {
                    Text = "",
                    ScheduleKind = ReminderScheduleKind.FixedTime,
                    TimeOfDay = "08:30",
                },
            },
        };

        Assert.False(config.TryValidate(out _));
    }

    [Fact]
    public void LoadConfig_MissingScheduleKind_DefaultsToInterval()
    {
        Directory.CreateDirectory(_tempRoot);
        File.WriteAllText(_paths.ConfigFile,
            "{\"WindowStart\":\"09:00\",\"WindowEnd\":\"18:00\",\"Items\":[{\"Text\":\"a\",\"Action\":\"Popup\",\"IntervalMinutes\":30}]}");

        var loaded = _store.LoadConfig();

        Assert.Equal(ReminderScheduleKind.Interval, loaded.Items[0].ScheduleKind);
    }

    [Fact]
    public void LoadConfig_FixedTimeItem_IsNotBackfilledWithInterval()
    {
        Directory.CreateDirectory(_tempRoot);
        File.WriteAllText(_paths.ConfigFile,
            "{\"IntervalMinutes\":30,\"WindowStart\":\"09:00\",\"WindowEnd\":\"18:00\",\"Items\":[" +
            "{\"Text\":\"a\",\"Action\":\"Popup\",\"ScheduleKind\":\"FixedTime\",\"TimeOfDay\":\"08:30\"}]}");

        var loaded = _store.LoadConfig();

        Assert.Equal(ReminderScheduleKind.FixedTime, loaded.Items[0].ScheduleKind);
        Assert.Equal("08:30", loaded.Items[0].TimeOfDay);
        Assert.Equal(0, loaded.Items[0].IntervalMinutes);
    }

    // ---- 每条提醒的弹框自动关闭 ----

    [Fact]
    public void LoadConfig_MissingItemPopupAutoClose_DefaultsToMinusOne()
    {
        Directory.CreateDirectory(_tempRoot);
        File.WriteAllText(_paths.ConfigFile,
            "{\"WindowStart\":\"09:00\",\"WindowEnd\":\"18:00\",\"Items\":[{\"Text\":\"a\",\"Action\":\"Popup\",\"IntervalMinutes\":30}]}");

        var loaded = _store.LoadConfig();

        Assert.Equal(-1, loaded.Items[0].PopupAutoCloseSeconds);
        Assert.True(loaded.Items[0].Enabled);
        Assert.True(loaded.Items[0].RequireConfirm);
    }

    [Fact]
    public void SaveConfig_ThenLoad_RoundTripsItemPopupAutoClose()
    {
        _store.SaveConfig(new AppConfig
        {
            Items =
            {
                new ReminderItem { Text = "a", IntervalMinutes = 30, PopupAutoCloseSeconds = -1 },
                new ReminderItem { Text = "b", IntervalMinutes = 30, PopupAutoCloseSeconds = 0 },
                new ReminderItem { Text = "c", IntervalMinutes = 30, PopupAutoCloseSeconds = 30 },
            },
        });

        var loaded = _store.LoadConfig();

        Assert.Equal(-1, loaded.Items[0].PopupAutoCloseSeconds);
        Assert.Equal(0, loaded.Items[1].PopupAutoCloseSeconds);
        Assert.Equal(30, loaded.Items[2].PopupAutoCloseSeconds);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(60)]
    public void TryValidate_ItemAutoCloseBoundary_IsValid(int seconds)
    {
        var config = new AppConfig
        {
            Items = { new ReminderItem { Text = "x", IntervalMinutes = 45, PopupAutoCloseSeconds = seconds } },
        };

        Assert.True(config.TryValidate(out _));
    }

    [Theory]
    [InlineData(-2)]
    [InlineData(61)]
    public void TryValidate_ItemAutoCloseOutOfRange_IsInvalid(int seconds)
    {
        var config = new AppConfig
        {
            Items = { new ReminderItem { Text = "x", IntervalMinutes = 45, PopupAutoCloseSeconds = seconds } },
        };

        Assert.False(config.TryValidate(out var error));
        Assert.NotNull(error);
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
