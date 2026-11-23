using BotanIA.Domain.Entities;

namespace BotanIA.Application.Notifications;

/// <summary>Evalúa si una notificación no urgente debe diferirse por horario tranquilo según la zona horaria del usuario.</summary>
public static class QuietHoursEvaluator
{
    private const string DefaultTimeZoneId = "America/Argentina/Buenos_Aires";

    public static bool ShouldDeferTelegram(
        NotificationPreferences? preferences,
        string? userTimeZoneId,
        string priority,
        DateTimeOffset utcNow) =>
        ShouldDefer(preferences, userTimeZoneId, priority, utcNow);

    public static bool ShouldDefer(
        NotificationPreferences? preferences,
        string? userTimeZoneId,
        string priority,
        DateTimeOffset utcNow)
    {
        if (preferences is null || !preferences.QuietHoursEnabled)
        {
            return false;
        }

        if (preferences.UrgentOverride && string.Equals(priority, "urgent", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var localTime = TimeOnly.FromTimeSpan(ConvertToLocal(utcNow, userTimeZoneId).TimeOfDay);
        var from = preferences.QuietFrom;
        var to = preferences.QuietTo;

        if (from == to)
        {
            return false;
        }

        if (from < to)
        {
            return localTime >= from && localTime < to;
        }

        return localTime >= from || localTime < to;
    }

    private static DateTimeOffset ConvertToLocal(DateTimeOffset utcNow, string? timeZoneId)
    {
        foreach (var candidate in new[] { timeZoneId, DefaultTimeZoneId })
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                continue;
            }

            try
            {
                var tz = TimeZoneInfo.FindSystemTimeZoneById(candidate.Trim());
                return TimeZoneInfo.ConvertTime(utcNow, tz);
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return utcNow.ToOffset(TimeSpan.FromHours(-3));
    }
}
