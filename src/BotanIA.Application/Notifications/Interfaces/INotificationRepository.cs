using BotanIA.Domain.Entities;

namespace BotanIA.Application.Notifications.Interfaces;

public interface INotificationRepository
{
    Task<IReadOnlyList<Notification>> ListByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<Notification?> GetByIdForUserAsync(Guid id, Guid userId, CancellationToken cancellationToken = default);
    Task<Notification?> FindBySourceAsync(Guid userId, string sourceType, Guid sourceId, CancellationToken cancellationToken = default);
    Task AddAsync(Notification notification, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Notification>> ListPendingTelegramAsync(int maxAttempts, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Notification>> ListPendingEmailAsync(int maxAttempts, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<Guid, int>> GetRecentEmailCountsByUserIdsAsync(
        IReadOnlyCollection<Guid> userIds,
        DateTimeOffset sinceUtc,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<Guid, PlantNotificationContext>> GetPlantContextByIdsAsync(
        IReadOnlyCollection<Guid> plantIds, CancellationToken cancellationToken = default);
    Task ResolveTaskNotificationAsync(
       Guid taskId,
       DateTimeOffset resolvedAt,
       CancellationToken cancellationToken = default);
}

// Record auxiliar para traer la info de las plantas
public record PlantNotificationContext(string PlantName, string? PhotoStorageKey);