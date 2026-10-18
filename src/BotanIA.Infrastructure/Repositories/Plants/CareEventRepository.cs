using BotanIA.Application.Plants;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Plants;

public sealed class CareEventRepository : ICareEventRepository
{
    private readonly BotanIADbContext _db;

    public CareEventRepository(BotanIADbContext db) => _db = db;

    public Task<CareEvent?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.CareEvents.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task AddAsync(CareEvent careEvent, CancellationToken cancellationToken = default)
        => await _db.CareEvents.AddAsync(careEvent, cancellationToken);
}
