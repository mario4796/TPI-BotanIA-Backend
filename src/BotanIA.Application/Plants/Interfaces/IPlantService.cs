namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantService
{
    Task<IReadOnlyList<PlantSummaryDto>> GetMyPlantsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<PlantDetailDto?> GetPlantDetailAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<PlantDetailDto> CreatePlantAsync(CreatePlantCommand command, CancellationToken cancellationToken = default);
    Task<SeedSheetDataDto> CreateSeedAsync(CreateSeedCommand command, CancellationToken cancellationToken = default);
    Task<bool> ConfirmSeedWateringAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PlantCatalogItemDto>> GetCatalogAsync(Guid userId, CancellationToken cancellationToken = default, Guid? locationId = null);
    Task<object?> GetSheetByIdAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<PlantSheetDataDto?> GetPlantSheetByIdAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<SeedSheetDataDto?> GetSeedSheetByIdAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<PlantCatalogItemDto?> ConvertSeedToPlantAsync(Guid seedId, Guid userId, CancellationToken cancellationToken = default);
    Task<bool> TransplantPlantAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<ArchivePlantResult> ArchivePlantAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default);
    Task<UnarchivePlantResult> UnarchivePlantAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default);
    Task<SeedlingSheetDataDto?> UploadSeedlingPhotoAsync(Guid plantId, Guid userId, Stream imageStream, string contentType, CancellationToken cancellationToken = default);
    Task<PlantComparisonDiagnosisDto?> DiagnoseByPhotoComparisonAsync(
        Guid plantId,
        Guid userId,
        Stream currentPhoto,
        string contentType,
        CancellationToken cancellationToken = default);
    Task<bool> ArchivePhotoAsync(
        Guid plantId,
        Guid photoId,
        Guid userId,
        CancellationToken cancellationToken = default);
    Task<bool> DeletePhotoAsync(
        Guid plantId,
        Guid photoId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PlantTaskListItemDto>> GetTasksAsync(
       Guid userId,
       DateTimeOffset? from,
       DateTimeOffset? to,
       CancellationToken cancellationToken = default);
    Task<PlantTaskDto?> CreateTaskAsync(
       Guid plantId,
       Guid userId,
       CreatePlantTaskCommand command,
       CancellationToken cancellationToken = default);
    Task<PlantTaskDto?> CompleteDiagnosisTaskAsync(
        Guid plantId,
        Guid taskId,
        Guid userId,
        CancellationToken cancellationToken = default);
    Task<WateringResultDto?> RecordWateringAsync(
        Guid plantId,
        Guid userId,
        Guid? taskId,
        bool watered,
        decimal? amount,
        string? unit,
        string? notes,
        CancellationToken cancellationToken = default);
    Task<bool> SetSeedlingMilestoneAsync(
        Guid plantId,
        Guid userId,
        string milestone,
        bool completed,
        CancellationToken cancellationToken = default);
    Task<bool> RegisterTransplantAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default);
}
