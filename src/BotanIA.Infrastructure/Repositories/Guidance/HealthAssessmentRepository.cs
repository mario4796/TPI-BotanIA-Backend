using BotanIA.Application.Guidance;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Guidance;

public sealed class HealthAssessmentRepository : IHealthAssessmentRepository
{
    private readonly BotanIADbContext _db;

    public HealthAssessmentRepository(BotanIADbContext db) => _db = db;

    public Task<HealthAssessment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.HealthAssessments.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task AddAsync(HealthAssessment assessment, CancellationToken cancellationToken = default)
        => await _db.HealthAssessments.AddAsync(assessment, cancellationToken);
}
