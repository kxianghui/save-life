namespace SaveLife.Services;

/// <summary>
/// 通过 holiday-cn 公开数据源获取某年节假日 JSON，jsDelivr 失败时回退 raw.githubusercontent。
/// </summary>
public sealed class HttpHolidayFetcher : IHolidayFetcher
{
    private static readonly string[] UrlTemplates =
    {
        "https://cdn.jsdelivr.net/gh/NateScarlet/holiday-cn@master/{0}.json",
        "https://raw.githubusercontent.com/NateScarlet/holiday-cn/master/{0}.json",
    };

    private readonly HttpClient _http;

    public HttpHolidayFetcher(HttpClient? http = null)
    {
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
    }

    public async Task<string?> FetchYearJsonAsync(int year, CancellationToken cancellationToken = default)
    {
        foreach (var template in UrlTemplates)
        {
            try
            {
                var url = string.Format(template, year);
                using var response = await _http.GetAsync(url, cancellationToken).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    continue;
                }

                var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(text))
                {
                    return text;
                }
            }
            catch
            {
                // 尝试下一个 URL。
            }
        }

        return null;
    }
}
