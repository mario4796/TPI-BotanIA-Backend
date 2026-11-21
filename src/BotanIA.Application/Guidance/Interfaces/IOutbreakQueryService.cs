using BotanIA.Application.Guidance.DTOs;

namespace BotanIA.Application.Guidance.Interfaces;

public interface IOutbreakQueryService
{
    Task<ActiveOutbreaksQueryResult> GetActiveForLocationAsync(
        Guid? locationId,
        Guid userId,
        CancellationToken cancellationToken = default);
}
