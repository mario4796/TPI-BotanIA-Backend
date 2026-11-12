using BotanIA.Application.ApiUsage.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.ApiUsage;

public class ApiUsageRepository : IApiUsageRepository
{
    private readonly BotanIADbContext _db;

    public ApiUsageRepository(BotanIADbContext db)
    {
        _db = db;
    }

    public async Task IncrementAsync(string apiName, DateOnly date, CancellationToken ct)
    {
        var updated = await _db.ApiUsageDailies
            .Where(x => x.ApiName == apiName && x.Date == date)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(x => x.RequestCount, x => x.RequestCount + 1),
                ct);

        if (updated > 0)
            return;

        try
        {
            _db.ApiUsageDailies.Add(new ApiUsageDaily
            {
                Id = Guid.NewGuid(),
                ApiName = apiName,
                Date = date,
                RequestCount = 1,
            });
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            _db.ChangeTracker.Clear();

            await _db.ApiUsageDailies
                .Where(x => x.ApiName == apiName && x.Date == date)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(x => x.RequestCount, x => x.RequestCount + 1),
                    ct);
        }
    }

    public async Task<List<ApiUsageDaily>> GetByDateAsync(DateOnly date, CancellationToken ct = default)
    {
        return await _db.ApiUsageDailies
            .AsNoTracking()
            .Where(x => x.Date == date)
            .ToListAsync(ct);
    }
}
