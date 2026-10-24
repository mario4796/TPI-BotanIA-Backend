using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Notifications;

public sealed class NotificationRepository : INotificationRepository
{
    private readonly BotanIADbContext _db;

    public NotificationRepository(BotanIADbContext db) => _db = db;

    public async Task<IReadOnlyList<Notification>> ListByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await _db.Notifications
            .Where(notification => notification.UserId == userId && notification.ResolvedAt == null)
            .OrderByDescending(notification => notification.Priority == "urgent")
            .ThenByDescending(notification => notification.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public Task<Notification?> GetByIdForUserAsync(
        Guid id,
        Guid userId,
        CancellationToken cancellationToken = default)
        => _db.Notifications.FirstOrDefaultAsync(
            notification => notification.Id == id && notification.UserId == userId,
            cancellationToken);

    public async Task AddAsync(Notification notification, CancellationToken cancellationToken = default)
        => await _db.Notifications.AddAsync(notification, cancellationToken);

    public Task<Notification?> FindBySourceAsync(
        Guid userId,
        string sourceType,
        Guid sourceId,
        CancellationToken cancellationToken = default)
        => _db.Notifications.FirstOrDefaultAsync(
            notification => notification.UserId == userId
                            && notification.SourceType == sourceType
                            && notification.SourceId == sourceId,
            cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, (string PlantName, string? PhotoStorageKey)>> GetPlantContextByIdsAsync(
        IReadOnlyCollection<Guid> plantIds,
        CancellationToken cancellationToken = default)
    {
        if (plantIds.Count == 0)
        {
            return new Dictionary<Guid, (string PlantName, string? PhotoStorageKey)>();
        }

        var rows = await (
            from plant in _db.Plants
            where plantIds.Contains(plant.Id)
            select new
            {
                plant.Id,
                plant.Name,
                PhotoStorageKey = _db.PlantPhotos
                    .Where(p => p.PlantId == plant.Id && p.ArchivedAt == null)
                    .OrderByDescending(p => p.CapturedAt ?? p.CreatedAt)
                    .Select(p => p.StorageKey)
                    .FirstOrDefault()
            }
        ).ToListAsync(cancellationToken);

        return rows.ToDictionary(r => r.Id, r => (r.Name, (string?)r.PhotoStorageKey));
    }
}
