using System.Globalization;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Notifications.DTOs;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Plans;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Notifications;

public sealed class NotificationPreferencesService(
    IAppUserRepository users,
    INotificationPreferencesRepository preferencesRepository,
    IUnitOfWork unitOfWork) : INotificationPreferencesService
{
    private static readonly HashSet<string> ValidCategories = new(NotificationCategories.All, StringComparer.Ordinal);

    public async Task<NotificationPreferencesDto?> GetMineAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (user is null || user.DisabledAt is not null)
        {
            return null;
        }

        var prefs = await preferencesRepository.GetByUserIdAsync(userId, cancellationToken);
        return ToDto(user, prefs);
    }

    public async Task<NotificationPreferencesDto?> UpdateMineAsync(
        Guid userId,
        UpdateNotificationPreferencesDto request,
        CancellationToken cancellationToken = default)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (user is null || user.DisabledAt is not null)
        {
            return null;
        }

        if (!TryParseTime(request.QuietFrom, out var quietFrom) || !TryParseTime(request.QuietTo, out var quietTo))
        {
            throw new InvalidOperationException("El formato del horario tranquilo debe ser HH:mm.");
        }

        var isPremium = user.IsPremium();
        if (!isPremium && request.TelegramEnabled)
        {
            throw new PremiumFeatureRequiredException(
                PlanFeatures.Telegram,
                "Las alertas por Telegram son exclusivas del Plan Premium.");
        }

        var now = DateTimeOffset.UtcNow;
        var prefs = await preferencesRepository.GetByUserIdAsync(userId, cancellationToken);
        if (prefs is null)
        {
            prefs = CreateDefaultEntity(userId, now);
            await preferencesRepository.AddAsync(prefs, cancellationToken);
        }

        prefs.TelegramEnabled = isPremium && user.TelegramChatId.HasValue && request.TelegramEnabled;
        prefs.EmailEnabled = request.EmailEnabled;
        prefs.QuietHoursEnabled = request.QuietHoursEnabled;
        prefs.QuietFrom = quietFrom;
        prefs.QuietTo = quietTo;
        prefs.UrgentOverride = request.UrgentOverride;
        prefs.UpdatedAt = now;

        EnsureAllCategoryRows(prefs, now);

        var requestedByCategory = new Dictionary<string, NotificationCategoryPreferenceDto>(StringComparer.Ordinal);
        foreach (var item in request.Categories ?? [])
        {
            var category = item.Category?.Trim();
            if (string.IsNullOrEmpty(category) || !ValidCategories.Contains(category))
            {
                throw new InvalidOperationException($"Categoría de notificación inválida: '{item.Category}'.");
            }

            requestedByCategory[category] = item;
        }

        foreach (var row in prefs.Categories)
        {
            if (requestedByCategory.TryGetValue(row.Category, out var incoming))
            {
                row.PushEnabled = incoming.PushEnabled;
                row.EmailEnabled = incoming.EmailEnabled;
                if (isPremium)
                {
                    row.TelegramEnabled = incoming.TelegramEnabled;
                }
                row.UpdatedAt = now;
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(user, prefs);
    }

    public static NotificationPreferences CreateDefaultEntity(Guid userId, DateTimeOffset now)
    {
        var entity = new NotificationPreferences
        {
            UserId = userId,
            TelegramEnabled = false,
            EmailEnabled = true,
            QuietHoursEnabled = true,
            QuietFrom = new TimeOnly(22, 0),
            QuietTo = new TimeOnly(8, 0),
            UrgentOverride = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        EnsureAllCategoryRows(entity, now);
        return entity;
    }

    public static void EnsureAllCategoryRows(NotificationPreferences entity, DateTimeOffset now)
    {
        var existing = entity.Categories.ToDictionary(c => c.Category, StringComparer.Ordinal);
        foreach (var category in NotificationCategories.All)
        {
            if (!existing.ContainsKey(category))
            {
                var defaults = DefaultChannelsFor(category);
                entity.Categories.Add(new NotificationCategoryPreference
                {
                    Id = Guid.NewGuid(),
                    UserId = entity.UserId,
                    Category = category,
                    PushEnabled = defaults.Push,
                    EmailEnabled = defaults.Email,
                    TelegramEnabled = defaults.Telegram,
                    UpdatedAt = now
                });
            }
        }
    }

    public static (bool Push, bool Email, bool Telegram) DefaultChannelsFor(string category) => category switch
    {
        NotificationCategories.Weather => (true, true, false),
        NotificationCategories.PlantRisks => (true, false, false),
        NotificationCategories.Watering => (true, false, false),
        NotificationCategories.Maintenance => (true, true, false),
        NotificationCategories.Sensors => (true, true, false),
        NotificationCategories.WeeklySummary => (false, true, false),
        _ => (true, false, false)
    };

    public static NotificationPreferencesDto ToDto(AppUser user, NotificationPreferences? prefs)
    {
        var quietFrom = prefs?.QuietFrom ?? new TimeOnly(22, 0);
        var quietTo = prefs?.QuietTo ?? new TimeOnly(8, 0);
        var byCategory = prefs?.Categories.ToDictionary(c => c.Category, StringComparer.Ordinal)
                         ?? new Dictionary<string, NotificationCategoryPreference>(StringComparer.Ordinal);

        var categories = NotificationCategories.All
            .Select(category =>
            {
                if (byCategory.TryGetValue(category, out var row))
                {
                    return new NotificationCategoryPreferenceDto(
                        category,
                        row.PushEnabled,
                        row.EmailEnabled,
                        row.TelegramEnabled);
                }

                var defaults = DefaultChannelsFor(category);
                return new NotificationCategoryPreferenceDto(category, defaults.Push, defaults.Email, defaults.Telegram);
            })
            .ToArray();

        return new NotificationPreferencesDto(
            user.TelegramChatId.HasValue,
            user.TelegramUsername,
            user.IsPremium() && user.TelegramChatId.HasValue && (prefs?.TelegramEnabled ?? false),
            prefs?.EmailEnabled ?? true,
            prefs?.QuietHoursEnabled ?? true,
            quietFrom.ToString("HH:mm", CultureInfo.InvariantCulture),
            quietTo.ToString("HH:mm", CultureInfo.InvariantCulture),
            prefs?.UrgentOverride ?? true,
            categories);
    }

    private static bool TryParseTime(string? value, out TimeOnly time)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            time = default;
            return false;
        }

        return TimeOnly.TryParseExact(
            value.Trim(),
            ["HH:mm", "H:mm", "HH:mm:ss"],
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out time);
    }
}
