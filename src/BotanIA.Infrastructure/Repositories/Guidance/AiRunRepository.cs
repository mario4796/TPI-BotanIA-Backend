using BotanIA.Application.Guidance;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Guidance;

public sealed class AiRunRepository : IAiRunRepository
{
    private readonly BotanIADbContext _db;

    public AiRunRepository(BotanIADbContext db) => _db = db;

    public Task<AiRun?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.AiRuns.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task AddAsync(AiRun run, CancellationToken cancellationToken = default)
        => await _db.AiRuns.AddAsync(run, cancellationToken);
}
