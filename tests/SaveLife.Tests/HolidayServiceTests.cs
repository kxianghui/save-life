using SaveLife.Services;

namespace SaveLife.Tests;

public sealed class HolidayServiceTests : IDisposable
{
    private readonly string _root;
    private readonly AppPaths _paths;

    // 2026-01-01 元旦(假)、2026-01-10 周六调休上班、2026-01-05 普通周一、2026-01-11 普通周日。
    private const string Json2026 = """
    {
      "year": 2026,
      "days": [
        { "name": "元旦", "date": "2026-01-01", "isOffDay": true },
        { "name": "春节调休上班", "date": "2026-01-10", "isOffDay": false }
      ]
    }
    """;

    public HolidayServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "SaveLifeHoliday_" + Guid.NewGuid().ToString("N"));
        _paths = new AppPaths(_root);
        _paths.EnsureRoot();
    }

    private sealed class FakeFetcher : IHolidayFetcher
    {
        private readonly string? _json;

        public FakeFetcher(string? json) => _json = json;

        public int Calls { get; private set; }

        public Task<string?> FetchYearJsonAsync(int year, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(_json);
        }
    }

    private async Task<HolidayService> LoadedAsync(string? json = Json2026, int year = 2026)
    {
        var service = new HolidayService(_paths, new FakeFetcher(json));
        await service.EnsureYearLoadedAsync(year);
        return service;
    }

    [Fact]
    public async Task IsWorkday_StatutoryHoliday_ReturnsFalse()
    {
        var service = await LoadedAsync();
        Assert.False(service.IsWorkday(new DateOnly(2026, 1, 1)));
    }

    [Fact]
    public async Task IsWorkday_MakeupWorkdayOnWeekend_ReturnsTrue()
    {
        var service = await LoadedAsync();
        Assert.True(service.IsWorkday(new DateOnly(2026, 1, 10)));
    }

    [Fact]
    public async Task IsWorkday_UnlistedWeekday_ReturnsTrue()
    {
        var service = await LoadedAsync();
        Assert.True(service.IsWorkday(new DateOnly(2026, 1, 5)));
    }

    [Fact]
    public async Task IsWorkday_UnlistedWeekend_ReturnsFalse()
    {
        var service = await LoadedAsync();
        Assert.False(service.IsWorkday(new DateOnly(2026, 1, 11)));
    }

    [Fact]
    public async Task EnsureYearLoaded_UsesCacheAndSkipsFetch()
    {
        // 预置缓存，fetch 应不被调用。
        File.WriteAllText(_paths.HolidayFile(2026), Json2026);
        var fetcher = new FakeFetcher(json: "{}");
        var service = new HolidayService(_paths, fetcher);

        await service.EnsureYearLoadedAsync(2026);

        Assert.Equal(0, fetcher.Calls);
        Assert.False(service.IsWorkday(new DateOnly(2026, 1, 1)));
    }

    [Fact]
    public async Task FetchFails_NoCache_FallsBackToMondayToFriday()
    {
        var service = new HolidayService(_paths, new FakeFetcher(null));

        await service.EnsureYearLoadedAsync(2026);

        Assert.False(service.IsWorkday(new DateOnly(2026, 1, 11))); // 周日 -> 非工作日
        Assert.True(service.IsWorkday(new DateOnly(2026, 1, 5)));   // 周一 -> 工作日
    }

    [Fact]
    public async Task FetchFails_WithCache_UsesCache()
    {
        File.WriteAllText(_paths.HolidayFile(2026), Json2026);
        var service = new HolidayService(_paths, new FakeFetcher(null));

        await service.EnsureYearLoadedAsync(2026);

        Assert.False(service.IsWorkday(new DateOnly(2026, 1, 1))); // 命中缓存里的法定假日
    }

    [Fact]
    public async Task InvalidJson_FallsBackToMondayToFriday()
    {
        var service = new HolidayService(_paths, new FakeFetcher("not a json"));

        await service.EnsureYearLoadedAsync(2026);

        Assert.True(service.IsWorkday(new DateOnly(2026, 1, 5)));
        Assert.False(service.IsWorkday(new DateOnly(2026, 1, 11)));
    }

    [Fact]
    public async Task CrossYear_EachYearRequestedAtMostOnce()
    {
        var fetcher = new FakeFetcher("""{ "days": [] }""");
        var service = new HolidayService(_paths, fetcher);

        await service.EnsureYearLoadedAsync(2026);
        await service.EnsureYearLoadedAsync(2026); // 命中内存，不再请求
        await service.EnsureYearLoadedAsync(2027);
        await service.EnsureYearLoadedAsync(2027); // 命中内存

        Assert.Equal(2, fetcher.Calls);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // 忽略清理失败。
        }
    }
}
