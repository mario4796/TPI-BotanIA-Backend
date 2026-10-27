using BotanIA.Application.Notifications.DTOs;

namespace BotanIA.Application.Notifications.Interfaces;

public interface IPushNotificationService
{
    /// <summary>
    /// Envía una notificación Web Push a todos los navegadores/dispositivos registrados de un usuario.
    /// Retorna la cantidad de envíos exitosos.
    /// </summary>
    Task<int> SendToUserAsync(Guid userId, PushNotificationMessage message, CancellationToken cancellationToken = default);

    /// <summary>
    /// Envía una notificación Web Push en lote a múltiples usuarios.
    /// Retorna la cantidad total de envíos exitosos.
    /// </summary>
    Task<int> SendToUsersAsync(IEnumerable<Guid> userIds, PushNotificationMessage message, CancellationToken cancellationToken = default);
}
