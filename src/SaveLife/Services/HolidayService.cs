using System.Globalization;
using System.IO;
using System.Text.Json;

namespace SaveLife.Services;

/// <summary>
/// 按年获取/缓存中国法定节假日数据，并提供 <see cref="IsWorkday(DateOnly)"/> 判定。
/// 数据缺失时退化为“周一至周五为工作日”。
/// </summary>
public sealed class HolidayService
{
    private readonly AppPaths _paths;
    private readonly IHolidayFetcher _fetcher;
    private readonly Dictionary<int, Dictionary<DateOnly, bool>> _years = new();
    private readonly object _gate = new();

    public HolidayService(AppPaths paths, IHolidayFetcher fetcher)
    {
        _paths = paths;
        _fetcher = fetcher;
    }

    /// <summary>
    /// 确保某年数据已加载：优先内存，其次缓存文件，最后联网获取并写缓存。
    /// 获取失败或数据无效时不报错（<see cref="IsWorkday"/> 将退化为周一~周五）。
    /// </summary>
    public async Task EnsureYearLoadedAsync(int year, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (_years.ContainsKey(year))
            {
                return;
            }
        }

        if (TryLoadFromCache(year))
        {
            return;
        }

        string? json;
        try
        {
            json = await _fetcher.FetchYearJsonAsync(year, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            json = null;
        }

        if (string.IsNullOrWhiteSpace(json))
        {
            return;
        }

        var parsed = Parse(json);
        if (parsed is null)
        {
            return;
        }

        lock (_gate)
        {
            _years[year] = parsed;
        }

        TrySaveCache(year, json);
    }

    /// <summary>判定某日是否为工作日。</summary>
    public bool IsWorkday(DateOnly date)
    {
        var map = GetLoadedYear(date.Year);
        if (map is null)
        {
            return IsWeekday(date.DayOfWeek);
        }

        return map.TryGetValue(date, out var isOffDay) ? !isOffDay : IsWeekday(date.DayOfWeek);
    }

    private static bool IsWeekday(DayOfWeek dayOfWeek)
        => dayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);

    /// <summary>
    /// 在锁内取到某年的只读映射引用。返回后对该映射只读访问是安全的
    /// （映射在发布到 _years 前已构建完毕、之后不再修改）。
    /// </summary>
    private Dictionary<DateOnly, bool>? GetLoadedYear(int year)
    {
        lock (_gate)
        {
            if (_years.TryGetValue(year, out var map))
            {
                return map;
            }
        }

        if (!TryLoadFromCache(year))
        {
            return null;
        }

        lock (_gate)
        {
            return _years.TryGetValue(year, out var loaded) ? loaded : null;
        }
    }

    private bool TryLoadFromCache(int year)
    {
        try
        {
            var file = _paths.HolidayFile(year);
            if (!File.Exists(file))
            {
                return false;
            }

            var parsed = Parse(File.ReadAllText(file));
            if (parsed is null)
            {
                return false;
            }

            lock (_gate)
            {
                _years[year] = parsed;
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    private void TrySaveCache(int year, string json)
    {
        try
        {
            _paths.EnsureRoot();
            var path = _paths.HolidayFile(year);
            var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            // 缓存写入失败不影响本次判定（内存中已加载）。
        }
    }

    /// <summary>解析 holiday-cn 的 { days: [{ date, isOffDay }] } 结构，容错字段缺失。</summary>
    internal static Dictionary<DateOnly, bool>? Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (!doc.RootElement.TryGetProperty("days", out var days) || days.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var result = new Dictionary<DateOnly, bool>();
            foreach (var day in days.EnumerateArray())
            {
                if (day.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                if (!day.TryGetProperty("date", out var dateEl) || dateEl.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                if (!day.TryGetProperty("isOffDay", out var offEl)
                    || (offEl.ValueKind != JsonValueKind.True && offEl.ValueKind != JsonValueKind.False))
                {
                    continue;
                }

                if (!DateOnly.TryParseExact(dateEl.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                {
                    continue;
                }

                result[date] = offEl.GetBoolean();
            }

            return result;
        }
        catch
        {
            return null;
        }
    }
}
