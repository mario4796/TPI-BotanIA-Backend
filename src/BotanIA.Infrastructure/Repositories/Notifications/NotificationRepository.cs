using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories;

public sealed class NotificationRepository : INotificationRepository
{
    private readonly BotanIADbContext _db;

    public NotificationRepository(BotanIADbContext db) => _db = db;

    public async Task<IReadOnlyList<Notification>> ListByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _db.Notifications
            .Where(n => n.UserId == userId && n.ResolvedAt == null)
            .OrderByDescending(n => n.Priority == "urgent") // Primero las urgentes
            .ThenByDescending(n => n.CreatedAt)             // Luego las más nuevas
            .Take(100)
            .ToListAsync(cancellationToken);
    }

    public async Task<Notification?> GetByIdForUserAsync(Guid id, Guid userId, CancellationToken cancellationToken = default)
    {
        return await _db.Notifications
            .FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId && n.ResolvedAt == null, cancellationToken);
    }

    public async Task<Notification?> FindBySourceAsync(Guid userId, string sourceType, Guid sourceId, CancellationToken cancellationToken = default)
    {
        return await _db.Notifications
            .FirstOrDefaultAsync(n => n.UserId == userId && n.SourceType == sourceType && n.SourceId == sourceId, cancellationToken);
    }

    public async Task AddAsync(Notification notification, CancellationToken cancellationToken = default)
    {
        await _db.Notifications.AddAsync(notification, cancellationToken);
    }

    public async Task<IReadOnlyList<Notification>> ListPendingTelegramAsync(
        int maxAttempts,
        CancellationToken cancellationToken = default)
    {
        return await (
            from n in _db.Notifications
            join u in _db.Users on n.UserId equals u.Id
            where n.ResolvedAt == null
                  && !n.SentViaTelegram
                  && n.TelegramAttempts < maxAttempts
                  && u.TelegramChatId != null
                  && u.DisabledAt == null
            orderby n.Priority == "urgent" descending, n.CreatedAt ascending
            select n
        ).Take(100).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Notification>> ListPendingEmailAsync(
        int maxAttempts,
        CancellationToken cancellationToken = default)
    {
        return await (
            from n in _db.Notifications
            join u in _db.Users on n.UserId equals u.Id
            where n.ResolvedAt == null
                  && !n.SentViaEmail
                  && n.EmailAttempts < maxAttempts
                  && u.Email != null
                  && u.Email.Trim() != string.Empty
                  && u.DisabledAt == null
            orderby n.Priority == "urgent" descending, n.CreatedAt ascending
            select n
        ).Take(100).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, int>> GetRecentEmailCountsByUserIdsAsync(
        IReadOnlyCollection<Guid> userIds,
        DateTimeOffset sinceUtc,
        CancellationToken cancellationToken = default)
    {
        if (userIds.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        var rows = await _db.Notifications
            .Where(n => userIds.Contains(n.UserId)
                        && n.SentViaEmail
                        && n.EmailSentAt != null
                        && n.EmailSentAt >= sinceUtc)
            .Select(n => new { n.UserId, n.EmailSentAt })
            .ToListAsync(cancellationToken);

        return rows
            .GroupBy(x => x.UserId)
            .ToDictionary(
                g => g.Key,
                g => g.Select(x => x.EmailSentAt).Distinct().Count());
    }

    public async Task<IReadOnlyDictionary<Guid, PlantNotificationContext>> GetPlantContextByIdsAsync(
       IReadOnlyCollection<Guid> plantIds,
        CancellationToken cancellationToken = default)
    {
        var plantsInfo = await (
            from p in _db.Plants
            where plantIds.Contains(p.Id)
            let photo = _db.PlantPhotos
                .Where(ph => ph.PlantId == p.Id && ph.ArchivedAt == null)
                .OrderByDescending(ph => ph.CapturedAt ?? ph.CreatedAt)
                .Select(ph => ph.StorageKey)
                .FirstOrDefault()
            select new { p.Id, p.Name, PhotoKey = photo }
        ).ToDictionaryAsync(
            x => x.Id,
            x => new PlantNotificationContext(x.Name, x.PhotoKey),
            cancellationToken
        );

        return plantsInfo;
    }
    public async Task ResolveTaskNotificationAsync(
        Guid taskId,
        DateTimeOffset resolvedAt,
        CancellationToken cancellationToken = default)
    {
        var notifications = await _db.Notifications
            .Where(notification =>
                notification.SourceType == "task"
                && notification.SourceId == taskId
                && notification.ResolvedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var notification in notifications)
        {
            notification.ResolvedAt = resolvedAt;
        }
        if (notifications.Count > 0)
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
    }
}