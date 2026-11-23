using System.Globalization;
using BotanIA.Application.Plants;
using BotanIA.Domain.Entities;

namespace BotanIA.Infrastructure.Repositories.Plants;

internal static class PlantReadMappers
{
    internal sealed record CatalogProjection(
        Plant Plant,
        Species? Species,
        Location? Location,
        PlantPhoto? Photo,
        string? Health,
        DateTimeOffset? NextWateringDate,
        decimal? MoistureReading);

    internal static PlantCatalogItemDto ToCatalogItemDto(CatalogProjection item) => new(
        Id: item.Plant.Id,
        Name: item.Plant.Name,
        ScientificName: item.Species?.ScientificName ?? item.Species?.CommonName ?? item.Plant.Name,
        Location: item.Location?.Name ?? "General",
        Status: MapHealthStatus(item.Health),
        Moisture: item.MoistureReading,
        NextWatering: item.NextWateringDate.HasValue
            ? item.NextWateringDate.Value.ToString("O")
            : "En 2 días",
        Category: MapCategory(item.Species?.Category),
        Image: item.Photo?.StorageKey ?? "demo/plants/default.jpg",
        Alt: item.Photo?.AltText ?? item.Plant.Name,
        LifecycleStage: item.Plant.LifecycleStage,
        LocationId: item.Plant.LocationId,
        LocationAreaId: item.Plant.LocationAreaId);

    internal static CalendarioItemDto ToCalendarioItemDto(
        Guid id,
        DateTimeOffset? dueAt,
        string title,
        string actionType,
        string status,
        DateTime todayUtc,
        string dateFormat,
        CultureInfo? culture = null,
        bool hasCareNote = false) => new(
        id,
        dueAt.HasValue ? dueAt.Value.ToString(dateFormat, culture) : "Pendiente",
        title,
        status is "completed" or "skipped" ? "#4CAF50" : "#2196F3",
        dueAt.HasValue && dueAt.Value.UtcDateTime.Date == todayUtc,
        actionType,
        status,
        dueAt,
        hasCareNote);

    internal static SeedlingDevelopmentDto BuildSeedlingDevelopment(Plant plant) => new(
        plant.CotyledonsUnfoldedAt.HasValue,
        plant.TrueLeavesAppearedAt.HasValue,
        plant.StemHardenedAt.HasValue,
        plant.SeedlingStartedAt.HasValue
            ? Math.Max(0, 15 - (int)(DateTimeOffset.UtcNow - plant.SeedlingStartedAt.Value).TotalDays)
            : null,
        plant.TransplantedAt);

    internal static string MapHealthStatus(string? status) => status?.ToLowerInvariant() switch
    {
        "healthy" => "Saludable",
        "recovering" => "Recuperándose",
        "stable" => "Estable",
        "mild_stress" => "Atender",
        "worsening" => "Empeorando",
        "critical" => "Crítico",
        _ => "Sin diagnóstico"
    };

    internal static string MapCategory(string? category)
    {
        if (string.IsNullOrWhiteSpace(category)) return "Otras";
        if (category.Contains("Aromát", StringComparison.OrdinalIgnoreCase)) return "Aromáticas";
        if (category.Contains("Suculen", StringComparison.OrdinalIgnoreCase)) return "Suculentas";
        if (category.Contains("Flor", StringComparison.OrdinalIgnoreCase)) return "Flores";
        if (category.Contains("Vegetal", StringComparison.OrdinalIgnoreCase)) return "Vegetales";
        return "Otras";
    }
}
