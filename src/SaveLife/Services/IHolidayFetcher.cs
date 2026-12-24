namespace SaveLife.Services;

/// <summary>获取某年节假日原始 JSON 文本的抽象，便于测试替换。</summary>
public interface IHolidayFetcher
{
    /// <summary>获取指定年份的原始 JSON；失败返回 null。</summary>
    Task<string?> FetchYearJsonAsync(int year, CancellationToken cancellationToken = default);
}
