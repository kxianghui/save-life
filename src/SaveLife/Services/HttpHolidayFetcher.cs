using System.Net.Http;
using System.Text.Json;

namespace SaveLife.Services;

/// <summary>
/// 通过 holiday-cn 公开数据源获取某年节假日 JSON，jsDelivr 失败或返回非法内容时回退 raw.githubusercontent。
/// </summary>
public sealed class HttpHolidayFetcher : IHolidayFetcher, IDisposable
{
    private static readonly string[] UrlTemplates =
    {
        "https://cdn.jsdelivr.net/gh/NateScarlet/holiday-cn@master/{0}.json",
        "https://raw.githubusercontent.com/NateScarlet/holiday-cn/master/{0}.json",
    };

    private readonly HttpClient _http;
    private readonly bool _ownsClient;

    public HttpHolidayFetcher(HttpClient? http = null)
    {
        _ownsClient = http is null;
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
                if (LooksLikePayload(text))
                {
                    // 仅在正文确为预期结构时采用；否则尝试下一个镜像。
                    return text;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // 尝试下一个 URL。
            }
        }

        return null;
    }

    /// <summary>校验正文是否为含 days 数组的 JSON 对象（防止把 HTML 错误页/限流页当作数据）。</summary>
    private static bool LooksLikePayload(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(text);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("days", out var days)
                && days.ValueKind == JsonValueKind.Array;
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        if (_ownsClient)
        {
            _http.Dispose();
        }
    }
}
