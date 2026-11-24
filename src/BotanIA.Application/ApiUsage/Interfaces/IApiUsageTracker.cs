namespace BotanIA.Application.ApiUsage;

public interface IApiUsageTracker
{
    Task EnsureWithinLimitAsync(string apiName, CancellationToken ct = default);
    Task RegisterUsageAsync(string apiName, CancellationToken ct);
    Task<List<ApiUsageSummary>> GetUsageSummaryAsync(CancellationToken ct = default);
}
