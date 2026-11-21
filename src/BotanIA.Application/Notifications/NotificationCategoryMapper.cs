using BotanIA.Domain.Entities;

namespace BotanIA.Application.Notifications;

/// <summary>Asigna una notificación del inbox a su categoría de preferencias.</summary>
public static class NotificationCategoryMapper
{
    public static string Map(Notification notification, string? taskActionType = null)
    {
        return notification.SourceType switch
        {
            "weather" => NotificationCategories.Weather,
            "sensor" => NotificationCategories.Sensors,
            "diagnosis" => NotificationCategories.PlantRisks,
            "outbreak" => NotificationCategories.PlantRisks,
            "task" => MapTaskCategory(notification, taskActionType),
            _ => NotificationCategories.PlantRisks
        };
    }

    private static string MapTaskCategory(Notification notification, string? taskActionType)
    {
        if (string.Equals(taskActionType, "climate", StringComparison.OrdinalIgnoreCase)
            || notification.Icon == "cloud")
        {
            return NotificationCategories.Weather;
        }

        if (string.Equals(taskActionType, "diagnosis", StringComparison.OrdinalIgnoreCase)
            || notification.Icon == "health_and_safety")
        {
            return NotificationCategories.PlantRisks;
        }

        if (string.Equals(taskActionType, "water", StringComparison.OrdinalIgnoreCase)
            || notification.Icon == "water_drop"
            || notification.Title.Contains("riego", StringComparison.OrdinalIgnoreCase))
        {
            return NotificationCategories.Watering;
        }

        return NotificationCategories.Maintenance;
    }
}
