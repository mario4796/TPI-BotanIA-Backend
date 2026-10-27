using System.Net;
using System.Text.Json;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Notifications.DTOs;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WebPush;

namespace BotanIA.Infrastructure.Notifications;

public sealed class WebPushNotificationService : IPushNotificationService
{
    private readonly IPushSubscriptionRepository _subscriptionRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IOptions<VapidOptions> _vapidOptions;
    private readonly ILogger<WebPushNotificationService> _logger;

    public WebPushNotificationService(
        IPushSubscriptionRepository subscriptionRepository,
        IUnitOfWork unitOfWork,
        IOptions<VapidOptions> vapidOptions,
        ILogger<WebPushNotificationService> logger)
    {
        _subscriptionRepository = subscriptionRepository;
        _unitOfWork = unitOfWork;
        _vapidOptions = vapidOptions;
        _logger = logger;
    }

    public async Task<int> SendToUserAsync(
        Guid userId,
        PushNotificationMessage message,
        CancellationToken cancellationToken = default)
    {
        var subscriptions = await _subscriptionRepository.ListByUserIdAsync(userId, cancellationToken);
        if (subscriptions.Count == 0)
        {
            _logger.LogInformation("El usuario {UserId} no tiene suscripciones push activas.", userId);
            return 0;
        }

        return await SendToSubscriptionsAsync(subscriptions, message, cancellationToken);
    }

    public async Task<int> SendToUsersAsync(
        IEnumerable<Guid> userIds,
        PushNotificationMessage message,
        CancellationToken cancellationToken = default)
    {
        var subscriptions = await _subscriptionRepository.ListByUserIdsAsync(userIds, cancellationToken);
        if (subscriptions.Count == 0)
        {
            return 0;
        }

        return await SendToSubscriptionsAsync(subscriptions, message, cancellationToken);
    }

    private async Task<int> SendToSubscriptionsAsync(
        IReadOnlyList<BotanIA.Domain.Entities.PushSubscription> subscriptions,
        PushNotificationMessage message,
        CancellationToken cancellationToken)
    {
        var vapid = _vapidOptions.Value;
        if (string.IsNullOrWhiteSpace(vapid.PublicKey) || string.IsNullOrWhiteSpace(vapid.PrivateKey))
        {
            _logger.LogWarning("VAPID keys no están configuradas. No se enviará la notificación push.");
            return 0;
        }

        var vapidDetails = new VapidDetails(vapid.Subject, vapid.PublicKey, vapid.PrivateKey);
        var webPushClient = new WebPushClient();

        var payload = JsonSerializer.Serialize(new
        {
            title = message.Title,
            body = message.Body,
            icon = message.Icon,
            badge = message.Badge,
            tag = message.Tag,
            data = new
            {
                url = message.TargetUrl
            },
            priority = message.Priority
        });

        int successCount = 0;
        bool hasRemovals = false;

        foreach (var sub in subscriptions)
        {
            if (cancellationToken.IsCancellationRequested) break;

            try
            {
                var pushSubscription = new WebPush.PushSubscription(sub.Endpoint, sub.P256dh, sub.Auth);
                await webPushClient.SendNotificationAsync(pushSubscription, payload, vapidDetails, cancellationToken);
                sub.LastUsedAt = DateTimeOffset.UtcNow;
                successCount++;
            }
            catch (WebPushException ex)
            {
                _logger.LogWarning(ex, "Fallo al enviar notificación push al endpoint {Endpoint}. StatusCode: {StatusCode}", sub.Endpoint, ex.StatusCode);

                // 404 Not Found o 410 Gone indican que la suscripción expiró o el usuario revocó permisos
                if (ex.StatusCode == HttpStatusCode.Gone || ex.StatusCode == HttpStatusCode.NotFound)
                {
                    _logger.LogInformation("Eliminando suscripción push caduca o revocada para el endpoint {Endpoint}", sub.Endpoint);
                    await _subscriptionRepository.DeleteAsync(sub, cancellationToken);
                    hasRemovals = true;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado enviando notificación push al endpoint {Endpoint}", sub.Endpoint);
            }
        }

        if (hasRemovals || successCount > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return successCount;
    }
}
