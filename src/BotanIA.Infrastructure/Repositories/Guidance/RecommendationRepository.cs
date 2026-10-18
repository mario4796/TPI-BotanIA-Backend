using BotanIA.Application.Guidance;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Guidance;

public sealed class RecommendationRepository : IRecommendationRepository
{
    private readonly BotanIADbContext _db;

    public RecommendationRepository(BotanIADbContext db) => _db = db;

    public Task<Recommendation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.Recommendations.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task AddAsync(Recommendation recommendation, CancellationToken cancellationToken = default)
        => await _db.Recommendations.AddAsync(recommendation, cancellationToken);
}
