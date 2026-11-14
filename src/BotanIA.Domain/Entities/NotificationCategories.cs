namespace BotanIA.Domain.Entities;

/// <summary>Categorías válidas de preferencias de notificación alineadas con el esquema SQL.</summary>
public static class NotificationCategories
{
    public const string Weather = "weather";
    public const string PlantRisks = "plant_risks";
    public const string Watering = "watering";
    public const string Maintenance = "maintenance";
    public const string Sensors = "sensors";
    public const string WeeklySummary = "weekly_summary";

    public static readonly IReadOnlyList<string> All =
    [
        Weather,
        PlantRisks,
        Watering,
        Maintenance,
        Sensors,
        WeeklySummary
    ];
}
