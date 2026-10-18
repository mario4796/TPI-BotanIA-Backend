using BotanIA.Application.Devices;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Devices;

public sealed class DeviceRepository : IDeviceRepository
{
    private readonly BotanIADbContext _db;

    public DeviceRepository(BotanIADbContext db) => _db = db;

    public Task<Device?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.Devices.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task AddAsync(Device device, CancellationToken cancellationToken = default)
        => await _db.Devices.AddAsync(device, cancellationToken);
}
