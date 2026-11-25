using System.Security.Cryptography;
using System.Text;
using BotanIA.Application.Email;
using BotanIA.Application.Email.DTOs;
using BotanIA.Application.Email.Interfaces;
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
    IEmailSender emailSender,
    IUnitOfWork unitOfWork,
    IOptions<TelegramOptions> telegramOptions,
    IOptions<EmailOptions> emailOptions,
    TimeProvider clock,
    ILogger<NotificationDispatcher> logger) : INotificationDispatcher
{
    private const int MaxTelegramAttempts = 3;
    private const int MaxEmailAttempts = 3;
    private const int UrgentExtraEmailsCeiling = 2;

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
        var emailCandidates = new List<Notification>();

        foreach (var item in items)
        {
            var notification = item.Notification;
            if (!usersById.TryGetValue(notification.UserId, out var user) || user.DisabledAt is not null)
            {
                continue;
            }

            prefsByUserId.TryGetValue(notification.UserId, out var prefs);
            var category = NotificationCategoryMapper.Map(notification, item.TaskActionType);
            var (pushAllowed, telegramAllowed, emailAllowed) = ResolveChannelPermissions(user, prefs, category);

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
                && !QuietHoursEvaluator.ShouldDefer(prefs, user.TimeZone, notification.Priority, now))
            {
                await TrySendTelegramAsync(notification, user, prefs, now, cancellationToken);
                changed = true;
            }

            if (emailAllowed
                && !notification.SentViaEmail
                && notification.EmailAttempts < MaxEmailAttempts
                && !QuietHoursEvaluator.ShouldDefer(prefs, user.TimeZone, notification.Priority, now))
            {
                emailCandidates.Add(notification);
            }
        }

        if (emailCandidates.Count > 0)
        {
            var (_, emailChanged) = await DispatchEmailGroupsAsync(emailCandidates, usersById, now, cancellationToken);
            changed |= emailChanged;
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
                || !user.IsPremium()
                || !user.TelegramChatId.HasValue)
            {
                continue;
            }

            prefsByUserId.TryGetValue(notification.UserId, out var prefs);
            var category = NotificationCategoryMapper.Map(notification);
            var (_, telegramAllowed, _) = ResolveChannelPermissions(user, prefs, category);
            if (!telegramAllowed)
            {
                continue;
            }

            if (QuietHoursEvaluator.ShouldDefer(prefs, user.TimeZone, notification.Priority, now))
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

    public async Task<int> FlushPendingEmailAsync(CancellationToken cancellationToken = default)
    {
        if (!emailOptions.Value.IsConfigured)
        {
            return 0;
        }

        var pending = await notifications.ListPendingEmailAsync(MaxEmailAttempts, cancellationToken);
        if (pending.Count == 0)
        {
            return 0;
        }

        var userIds = pending.Select(n => n.UserId).Distinct().ToArray();
        var usersById = await users.GetByIdsAsync(userIds, cancellationToken);
        var prefsByUserId = await preferencesRepository.GetByUserIdsAsync(userIds, cancellationToken);
        var now = clock.GetUtcNow();
        var eligible = new List<Notification>();

        foreach (var notification in pending)
        {
            if (!usersById.TryGetValue(notification.UserId, out var user)
                || user.DisabledAt is not null
                || string.IsNullOrWhiteSpace(user.Email))
            {
                continue;
            }

            prefsByUserId.TryGetValue(notification.UserId, out var prefs);
            var category = NotificationCategoryMapper.Map(notification);
            var (_, _, emailAllowed) = ResolveChannelPermissions(user, prefs, category);
            if (!emailAllowed || QuietHoursEvaluator.ShouldDefer(prefs, user.TimeZone, notification.Priority, now))
            {
                continue;
            }

            eligible.Add(notification);
        }

        if (eligible.Count == 0)
        {
            return 0;
        }

        var (sentCount, changed) = await DispatchEmailGroupsAsync(eligible, usersById, now, cancellationToken);
        if (changed)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return sentCount;
    }

    private async Task<(int SentNotifications, bool Changed)> DispatchEmailGroupsAsync(
        IReadOnlyList<Notification> candidates,
        IReadOnlyDictionary<Guid, AppUser> usersById,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var settings = emailOptions.Value;
        if (!settings.IsConfigured || candidates.Count == 0)
        {
            return (0, false);
        }

        var groupedByUser = candidates
            .GroupBy(n => n.UserId)
            .ToArray();

        var candidateUserIds = groupedByUser.Select(g => g.Key).ToArray();
        var windowMinutes = Math.Clamp(settings.AntiSpamWindowMinutes, 1, 1440);
        var recentCounts = await notifications.GetRecentEmailCountsByUserIdsAsync(
            candidateUserIds,
            now.AddMinutes(-windowMinutes),
            cancellationToken);

        var maxPerWindow = Math.Clamp(settings.MaxAutomaticEmailsPerWindow, 1, 50);
        var urgentCeiling = maxPerWindow + UrgentExtraEmailsCeiling;
        var sentCount = 0;
        var changed = false;

        foreach (var group in groupedByUser)
        {
            if (!usersById.TryGetValue(group.Key, out var user) || string.IsNullOrWhiteSpace(user.Email))
            {
                continue;
            }

            var batch = group
                .GroupBy(n => n.Id)
                .Select(g => g.First())
                .ToArray();

            var recentSentCount = recentCounts.GetValueOrDefault(group.Key, 0);
            var hasUrgent = batch.Any(n => string.Equals(n.Priority, "urgent", StringComparison.OrdinalIgnoreCase));

            if (recentSentCount >= urgentCeiling || (recentSentCount >= maxPerWindow && !hasUrgent))
            {
                logger.LogInformation(
                    "Envío de email diferido por anti-spam para usuario {UserId} ({RecentCount} correos en {WindowMinutes} min).",
                    group.Key,
                    recentSentCount,
                    windowMinutes);
                continue;
            }

            var (subject, html, text) = EmailNotificationFormatter.FormatDigestNotification(
                batch,
                user.DisplayName,
                settings.FrontendBaseUrl,
                settings.RequireHttpsLinks);

            var idempotencyKey = BuildIdempotencyKey(group.Key, batch);
            var result = await emailSender.SendAsync(
                new EmailMessage(
                    ToEmail: user.Email,
                    Subject: subject,
                    HtmlBody: html,
                    TextBody: text,
                    ToName: user.DisplayName,
                    IdempotencyKey: idempotencyKey),
                cancellationToken);

            switch (result.Outcome)
            {
                case EmailSendOutcome.Sent:
                    foreach (var n in batch)
                    {
                        n.SentViaEmail = true;
                        n.EmailSentAt = now;
                        n.EmailLastError = null;
                    }
                    sentCount += batch.Length;
                    changed = true;
                    break;

                case EmailSendOutcome.PermanentFailure:
                    foreach (var n in batch)
                    {
                        n.EmailAttempts = MaxEmailAttempts;
                        n.EmailLastError = result.ErrorMessage;
                    }
                    changed = true;
                    break;

                case EmailSendOutcome.TransientFailure:
                    foreach (var n in batch)
                    {
                        n.EmailAttempts += 1;
                        n.EmailLastError = result.ErrorMessage;
                    }
                    changed = true;
                    break;

                case EmailSendOutcome.NotConfigured:
                    break;
            }
        }

        return (sentCount, changed);
    }

    private static string BuildIdempotencyKey(Guid userId, IReadOnlyList<Notification> batch)
    {
        if (batch.Count == 1)
        {
            return $"notif-{batch[0].Id:N}-a{batch[0].EmailAttempts + 1}";
        }

        var signature = string.Join(
            "|",
            batch.OrderBy(n => n.Id).Select(n => $"{n.Id:N}:{n.EmailAttempts + 1}"));
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(signature));
        return $"digest-{userId:N}-{Convert.ToHexStringLower(hash)[..24]}";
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

    private static (bool PushAllowed, bool TelegramAllowed, bool EmailAllowed) ResolveChannelPermissions(
        AppUser user,
        NotificationPreferences? prefs,
        string category)
    {
        var row = prefs?.Categories.FirstOrDefault(c => c.Category == category);
        var defaults = NotificationPreferencesService.DefaultChannelsFor(category);

        var pushAllowed = row?.PushEnabled ?? defaults.Push;
        var telegramCategoryEnabled = row?.TelegramEnabled ?? defaults.Telegram;
        var telegramMasterEnabled = prefs?.TelegramEnabled ?? false;
        var telegramAllowed = user.IsPremium() && user.TelegramChatId.HasValue && telegramMasterEnabled && telegramCategoryEnabled;

        var emailCategoryEnabled = row?.EmailEnabled ?? defaults.Email;
        var emailMasterEnabled = prefs?.EmailEnabled ?? true;
        var emailAllowed = !string.IsNullOrWhiteSpace(user.Email) && emailMasterEnabled && emailCategoryEnabled;

        return (pushAllowed, telegramAllowed, emailAllowed);
    }
}
