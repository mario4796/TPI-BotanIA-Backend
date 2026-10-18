using BotanIA.Application.SensorReadings;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.SensorReadings;

public sealed class SensorReadingRepository : ISensorReadingRepository
{
    private readonly BotanIADbContext _db;

    public SensorReadingRepository(BotanIADbContext db) => _db = db;

    public Task<SensorReading?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
        => _db.SensorReadings.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task AddAsync(SensorReading reading, CancellationToken cancellationToken = default)
        => await _db.SensorReadings.AddAsync(reading, cancellationToken);
}
