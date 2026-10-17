using BotanIA.Domain.Entities;

namespace BotanIA.Application.Guidance.Interfaces;

public interface IRecommendationRepository
{
    Task<Recommendation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(Recommendation recommendation, CancellationToken cancellationToken = default);
}