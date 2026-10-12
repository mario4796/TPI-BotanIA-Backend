namespace BotanIA.Application.Plants;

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
    string Alt
);

