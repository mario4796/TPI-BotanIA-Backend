using BotanIA.Application.ApiUsage.Interfaces;
using Microsoft.Extensions.Options;

namespace BotanIA.Application.ApiUsage;

public class ApiUsageTracker : IApiUsageTracker
{   
    private readonly IApiUsageRepository _apiUsageRepository;
    private readonly ApiLimitsOptions _limits;

    public ApiUsageTracker(
        IApiUsageRepository apiUsageRepository,
        IOptions<ApiLimitsOptions> limitsOptions)
    {
        _apiUsageRepository = apiUsageRepository;
        _limits = limitsOptions.Value;
    }

    public Task RegisterUsageAsync(string apiName, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return _apiUsageRepository.IncrementAsync(apiName, today, ct);
    }

    public async Task<List<ApiUsageSummary>> GetUsageSummaryAsync(CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var records = await _apiUsageRepository.GetByDateAsync(today, ct);
        var usageByApi = records.ToDictionary(r => r.ApiName, r => r.RequestCount, StringComparer.OrdinalIgnoreCase);

        return
        [
            new ApiUsageSummary("OpenWeather", usageByApi.GetValueOrDefault("OpenWeather", 0), _limits.OpenWeather, today),
            new ApiUsageSummary("PlantNet", usageByApi.GetValueOrDefault("PlantNet", 0), _limits.PlantNet, today)
        ];
    }
}
