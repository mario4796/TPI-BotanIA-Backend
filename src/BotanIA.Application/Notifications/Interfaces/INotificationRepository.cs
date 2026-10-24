using BotanIA.Domain.Entities;

namespace BotanIA.Application.Notifications.Interfaces;

public interface INotificationRepository
{
    Task<IReadOnlyList<Notification>> ListByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<Notification?> GetByIdForUserAsync(
        Guid id,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task AddAsync(Notification notification, CancellationToken cancellationToken = default);

    Task<Notification?> FindBySourceAsync(
        Guid userId,
        string sourceType,
        Guid sourceId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, (string PlantName, string? PhotoStorageKey)>> GetPlantContextByIdsAsync(
        IReadOnlyCollection<Guid> plantIds,
        CancellationToken cancellationToken = default);
}
