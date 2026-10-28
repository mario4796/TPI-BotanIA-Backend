using BotanIA.Application.Nurseries;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Nurseries;

public sealed class NurseryRepository(BotanIADbContext db) : INurseryRepository
{
    public async Task<IReadOnlyList<Nursery>> ListActiveAsync(CancellationToken cancellationToken = default) =>
        await db.Nurseries
            .AsNoTracking()
            .Include(nursery => nursery.Reviews)
            .Where(nursery => nursery.ArchivedAt == null)
            .ToListAsync(cancellationToken);

    public Task<Nursery?> GetActiveByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Nurseries
            .AsNoTracking()
            .Include(nursery => nursery.Reviews)
            .FirstOrDefaultAsync(
                nursery => nursery.Id == id && nursery.ArchivedAt == null,
                cancellationToken);
}