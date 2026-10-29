namespace BotanIA.Application.Plants.DTOs;

public record PlantCatalogItemDto(
    Guid Id,
    string Name,
    string ScientificName,
    string Location,
    string Status,
    decimal? Moisture,
    string NextWatering,
    string Category,
    string Image,
    string Alt,
    string LifecycleStage,
    Guid? LocationId = null,
    Guid? LocationAreaId = null
);

