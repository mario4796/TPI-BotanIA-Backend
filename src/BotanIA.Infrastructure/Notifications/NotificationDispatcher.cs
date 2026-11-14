using BotanIA.Application.Interfaces;
using BotanIA.Application.Notifications;
using BotanIA.Application.Notifications.DTOs;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Telegram;
using BotanIA.Application.Telegram.DTOs;
using BotanIA.Application.Telegram.Interfaces;
using BotanIA.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BotanIA.Infrastructure.Notifications;

public sealed class NotificationDispatcher(
    IAppUserRepository users,
    INotificationRepository notifications,
    INotificationPreferencesRepository preferencesRepository,
    IPushNotificationService pushService,
    ITelegramBotClient telegramClient,
    IUnitOfWork unitOfWork,
    IOptions<TelegramOptions> telegramOptions,
    TimeProvider clock,
    ILogger<NotificationDispatcher> logger) : INotificationDispatcher
{
    private const int MaxTelegramAttempts = 3;

    public Task DispatchAsync(
        Notification notification,
        string? taskActionType = null,
        CancellationToken cancellationToken = default) =>
        DispatchBatchAsync([new NotificationDispatchItem(notification, taskActionType)], cancellationToken);

    public async Task DispatchBatchAsync(
        IReadOnlyCollection<NotificationDispatchItem> items,
        CancellationToken cancellationToken = default)
    {
        if (items.Count == 0)
        {
            return;
        }

        var userIds = items.Select(i => i.Notification.UserId).Distinct().ToArray();
        var usersById = await users.GetByIdsAsync(userIds, cancellationToken);
        var prefsByUserId = await preferencesRepository.GetByUserIdsAsync(userIds, cancellationToken);
        var now = clock.GetUtcNow();
        var changed = false;

        foreach (var item in items)
        {
            var notification = item.Notification;
            if (!usersById.TryGetValue(notification.UserId, out var user) || user.DisabledAt is not null)
            {
                continue;
            }

            prefsByUserId.TryGetValue(notification.UserId, out var prefs);
            var category = NotificationCategoryMapper.Map(notification, item.TaskActionType);
            var (pushAllowed, telegramAllowed) = ResolveChannelPermissions(user, prefs, category);

            if (pushAllowed && !notification.SentViaPush)
            {
                if (await TrySendPushAsync(notification, cancellationToken))
                {
                    notification.SentViaPush = true;
                    changed = true;
                }
            }

            if (telegramAllowed
                && !notification.SentViaTelegram
                && notification.TelegramAttempts < MaxTelegramAttempts
                && !QuietHoursEvaluator.ShouldDeferTelegram(prefs, user.TimeZone, notification.Priority, now))
            {
                await TrySendTelegramAsync(notification, user, prefs, now, cancellationToken);
                changed = true;
            }
        }

        if (changed)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<int> FlushPendingTelegramAsync(CancellationToken cancellationToken = default)
    {
        if (!telegramOptions.Value.IsConfigured)
        {
            return 0;
        }

        var pending = await notifications.ListPendingTelegramAsync(MaxTelegramAttempts, cancellationToken);
        if (pending.Count == 0)
        {
            return 0;
        }

        var userIds = pending.Select(n => n.UserId).Distinct().ToArray();
        var usersById = await users.GetByIdsAsync(userIds, cancellationToken);
        var prefsByUserId = await preferencesRepository.GetByUserIdsAsync(userIds, cancellationToken);
        var now = clock.GetUtcNow();
        var sentCount = 0;
        var changed = false;

        foreach (var notification in pending)
        {
            if (!usersById.TryGetValue(notification.UserId, out var user)
                || user.DisabledAt is not null
                || !user.TelegramChatId.HasValue)
            {
                continue;
            }

            prefsByUserId.TryGetValue(notification.UserId, out var prefs);
            var category = NotificationCategoryMapper.Map(notification);
            var (_, telegramAllowed) = ResolveChannelPermissions(user, prefs, category);
            if (!telegramAllowed)
            {
                continue;
            }

            if (QuietHoursEvaluator.ShouldDeferTelegram(prefs, user.TimeZone, notification.Priority, now))
            {
                continue;
            }

            if (await TrySendTelegramAsync(notification, user, prefs, now, cancellationToken))
            {
                sentCount++;
            }

            changed = true;
        }

        if (changed)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return sentCount;
    }

    private async Task<bool> TrySendPushAsync(Notification notification, CancellationToken cancellationToken)
    {
        var targetUrl = notification.Kind switch
        {
            "plant" when notification.TargetId.HasValue => $"/ficha/{notification.TargetId}",
            "device" => "/dispositivos",
            _ => "/inicio"
        };

        var message = new PushNotificationMessage(
            Title: notification.Title,
            Body: notification.Body,
            TargetUrl: targetUrl,
            Icon: "/logos/favicon.svg",
            Tag: $"{notification.SourceType}-{notification.SourceId}",
            Priority: notification.Priority);

        try
        {
            var sent = await pushService.SendToUserAsync(notification.UserId, message, cancellationToken);
            return sent > 0;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error enviando notificación push automática para el usuario {UserId}", notification.UserId);
            return false;
        }
    }

    private async Task<bool> TrySendTelegramAsync(
        Notification notification,
        AppUser user,
        NotificationPreferences? prefs,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var settings = telegramOptions.Value;
        if (!settings.IsConfigured || !user.TelegramChatId.HasValue)
        {
            return false;
        }

        var (html, button) = TelegramMessageFormatter.FormatNotification(notification, settings.FrontendBaseUrl);
        var result = await telegramClient.SendMessageAsync(user.TelegramChatId.Value, html, button, cancellationToken);

        if (result.Outcome == TelegramSendOutcome.Sent)
        {
            notification.SentViaTelegram = true;
            notification.TelegramSentAt = now;
            notification.TelegramLastError = null;
            return true;
        }

        notification.TelegramAttempts += 1;
        notification.TelegramLastError = result.ErrorMessage;

        if (result.Outcome == TelegramSendOutcome.BlockedOrNotFound)
        {
            user.TelegramChatId = null;
            user.TelegramUsername = null;
            user.TelegramLinkedAt = null;
            user.UpdatedAt = now;

            if (prefs is not null)
            {
                prefs.TelegramEnabled = false;
                prefs.UpdatedAt = now;
            }
        }

        return false;
    }

    private static (bool PushAllowed, bool TelegramAllowed) ResolveChannelPermissions(
        AppUser user,
        NotificationPreferences? prefs,
        string category)
    {
        var row = prefs?.Categories.FirstOrDefault(c => c.Category == category);
        var defaults = NotificationPreferencesService.DefaultChannelsFor(category);

        var pushAllowed = row?.PushEnabled ?? defaults.Push;
        var telegramCategoryEnabled = row?.TelegramEnabled ?? defaults.Telegram;
        var telegramMasterEnabled = prefs?.TelegramEnabled ?? false;
        var telegramAllowed = user.TelegramChatId.HasValue && telegramMasterEnabled && telegramCategoryEnabled;

        return (pushAllowed, telegramAllowed);
    }
}
