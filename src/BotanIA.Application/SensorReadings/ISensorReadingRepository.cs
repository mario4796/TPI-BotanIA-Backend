using BotanIA.Domain.Entities;

namespace BotanIA.Application.SensorReadings;

public interface ISensorReadingRepository
{
    Task<SensorReading?> GetByIdAsync(long id, CancellationToken cancellationToken = default);
    Task AddAsync(SensorReading reading, CancellationToken cancellationToken = default);
}