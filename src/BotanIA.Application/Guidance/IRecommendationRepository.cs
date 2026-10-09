using BotanIA.Domain.Entities;

namespace BotanIA.Application.Guidance;

public interface IRecommendationRepository
{
    Task<Recommendation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(Recommendation recommendation, CancellationToken cancellationToken = default);
}