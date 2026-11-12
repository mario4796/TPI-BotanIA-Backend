using BotanIA.Domain.Entities;

namespace BotanIA.Application.ApiUsage.Interfaces;

public interface IApiUsageRepository
{
    Task IncrementAsync(string apiName, DateOnly date, CancellationToken ct);
    Task<List<ApiUsageDaily>> GetByDateAsync(DateOnly date, CancellationToken ct = default);
}
