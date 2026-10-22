namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantService
{
    Task<IReadOnlyList<PlantSummaryDto>> GetMyPlantsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<PlantDetailDto?> GetPlantDetailAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<PlantDetailDto> CreatePlantAsync(CreatePlantCommand command, CancellationToken cancellationToken = default);
    Task<SeedSheetDataDto> CreateSeedAsync(CreateSeedCommand command, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PlantCatalogItemDto>> GetCatalogAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<object?> GetSheetByIdAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<PlantSheetDataDto?> GetPlantSheetByIdAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<SeedSheetDataDto?> GetSeedSheetByIdAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<PlantCatalogItemDto?> ConvertSeedToPlantAsync(Guid seedId, Guid userId, CancellationToken cancellationToken = default);
    Task<bool> TransplantPlantAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<SeedlingSheetDataDto?> UploadSeedlingPhotoAsync(Guid plantId, Guid userId, Stream imageStream, string contentType, CancellationToken cancellationToken = default);
    Task<ArchivePlantResult> ArchivePlantAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<UnarchivePlantResult> UnarchivePlantAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
}
