using BotanIA.Application.Plants;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Plants;

public sealed class PlantPhotoRepository : IPlantPhotoRepository
{
    private readonly BotanIADbContext _db;

    public PlantPhotoRepository(BotanIADbContext db) => _db = db;

    public Task<PlantPhoto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.PlantPhotos.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task AddAsync(PlantPhoto photo, CancellationToken cancellationToken = default)
        => await _db.PlantPhotos.AddAsync(photo, cancellationToken);
}
