namespace BotanIA.Application.ApiUsage;

public interface IApiUsageTracker
{
    Task RegisterUsageAsync(string apiName, CancellationToken ct);
    Task<List<ApiUsageSummary>> GetUsageSummaryAsync(CancellationToken ct = default);
}
