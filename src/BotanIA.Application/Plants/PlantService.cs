using BotanIA.Application.Devices.Interfaces;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Locations;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Application.Plants.Services;

namespace BotanIA.Application.Plants;

public sealed class PlantService : IPlantService
{
    private readonly IPlantCatalogQueryService _catalogQueryService;
    private readonly IPlantLifecycleService _lifecycleService;
    private readonly ISeedlingLifecycleService _seedlingLifecycleService;
    private readonly IPlantCareTaskService _careTaskService;
    private readonly IPlantDiagnosisService _diagnosisService;
    private readonly IPlantPhotoService _photoService;

    public PlantService(
        IPlantCatalogQueryService catalogQueryService,
        IPlantLifecycleService lifecycleService,
        ISeedlingLifecycleService seedlingLifecycleService,
        IPlantCareTaskService careTaskService,
        IPlantDiagnosisService diagnosisService,
        IPlantPhotoService photoService)
    {
        _catalogQueryService = catalogQueryService;
        _lifecycleService = lifecycleService;
        _seedlingLifecycleService = seedlingLifecycleService;
        _careTaskService = careTaskService;
        _diagnosisService = diagnosisService;
        _photoService = photoService;
    }

    public PlantService(
        IPlantRepository plantRepository,
        ISpeciesRepository speciesRepository,
        ILocationRepository locationRepository,
        ILocationAreaRepository locationAreaRepository,
        IPlantPhotoRepository plantPhotoRepository,
        IPlantPhotoStorage plantPhotoStorage,
        IDevicePlantAssignmentRepository devicePlantAssignmentRepository,
        IPlantTaskRepository plantTaskRepository,
        IAiRunRepository aiRunRepository,
        IHealthAssessmentRepository healthAssessmentRepository,
        IPlantImageAnalyzer plantImageAnalyzer,
        IUnitOfWork unitOfWork,
        ICareEventRepository careEventRepository,
        INotificationRepository notificationRepository)
        : this(
            new PlantCatalogQueryService(plantRepository),
            new PlantLifecycleService(plantRepository, speciesRepository, locationRepository, locationAreaRepository, plantPhotoRepository, plantPhotoStorage, devicePlantAssignmentRepository, plantTaskRepository, aiRunRepository, unitOfWork),
            new SeedlingLifecycleService(plantRepository, speciesRepository, locationRepository, locationAreaRepository, plantPhotoRepository, plantPhotoStorage, plantTaskRepository, notificationRepository, unitOfWork),
            new PlantCareTaskService(plantRepository, plantTaskRepository, careEventRepository, notificationRepository, unitOfWork),
            new PlantDiagnosisService(plantRepository, speciesRepository, plantPhotoRepository, plantPhotoStorage, aiRunRepository, healthAssessmentRepository, plantImageAnalyzer, unitOfWork),
            new PlantPhotoService(plantRepository, plantPhotoRepository, plantPhotoStorage, unitOfWork))
    {
    }

    public Task<IReadOnlyList<PlantSummaryDto>> GetMyPlantsAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        _catalogQueryService.GetMyPlantsAsync(userId, cancellationToken);

    public Task<PlantDetailDto?> GetPlantDetailAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        _catalogQueryService.GetPlantDetailAsync(plantId, userId, cancellationToken);

    public Task<IReadOnlyList<PlantCatalogItemDto>> GetCatalogAsync(
        Guid userId,
        CancellationToken cancellationToken = default,
        Guid? locationId = null) =>
        _catalogQueryService.GetCatalogAsync(userId, cancellationToken, locationId);

    public Task<object?> GetSheetByIdAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        _catalogQueryService.GetSheetByIdAsync(plantId, userId, cancellationToken);

    public Task<PlantSheetDataDto?> GetPlantSheetByIdAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        _catalogQueryService.GetPlantSheetByIdAsync(plantId, userId, cancellationToken);

    public Task<SeedSheetDataDto?> GetSeedSheetByIdAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        _catalogQueryService.GetSeedSheetByIdAsync(plantId, userId, cancellationToken);

    public Task<PlantDetailDto> CreatePlantAsync(
        CreatePlantCommand command,
        CancellationToken cancellationToken = default) =>
        _lifecycleService.CreatePlantAsync(command, cancellationToken);

    public Task<ArchivePlantResult> ArchivePlantAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        _lifecycleService.ArchivePlantAsync(plantId, userId, cancellationToken);

    public Task<UnarchivePlantResult> UnarchivePlantAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        _lifecycleService.UnarchivePlantAsync(plantId, userId, cancellationToken);

    public Task<SeedSheetDataDto> CreateSeedAsync(
        CreateSeedCommand command,
        CancellationToken cancellationToken = default) =>
        _seedlingLifecycleService.CreateSeedAsync(command, cancellationToken);

    public Task<bool> ConfirmSeedWateringAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        _seedlingLifecycleService.ConfirmSeedWateringAsync(plantId, userId, cancellationToken);

    public Task<PlantCatalogItemDto?> ConvertSeedToPlantAsync(
        Guid seedId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        _seedlingLifecycleService.ConvertSeedToPlantAsync(seedId, userId, cancellationToken);

    public Task<bool> TransplantPlantAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        _seedlingLifecycleService.TransplantPlantAsync(plantId, userId, cancellationToken);

    public Task<SeedlingSheetDataDto?> UploadSeedlingPhotoAsync(
        Guid plantId,
        Guid userId,
        Stream imageStream,
        string contentType,
        CancellationToken cancellationToken = default) =>
        _seedlingLifecycleService.UploadSeedlingPhotoAsync(plantId, userId, imageStream, contentType, cancellationToken);

    public Task<bool> SetSeedlingMilestoneAsync(
        Guid plantId,
        Guid userId,
        string milestone,
        bool completed,
        CancellationToken cancellationToken = default) =>
        _seedlingLifecycleService.SetSeedlingMilestoneAsync(plantId, userId, milestone, completed, cancellationToken);

    public Task<IReadOnlyList<PlantTaskListItemDto>> GetTasksAsync(
        Guid userId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken = default) =>
        _careTaskService.GetTasksAsync(userId, from, to, cancellationToken);

    public Task<PlantTaskDto?> CompleteDiagnosisTaskAsync(
        Guid plantId,
        Guid taskId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        _careTaskService.CompleteDiagnosisTaskAsync(plantId, taskId, userId, cancellationToken);

    public Task<WateringResultDto?> RecordWateringAsync(
        Guid plantId,
        Guid userId,
        Guid? taskId,
        bool watered,
        decimal? amount,
        string? unit,
        string? notes,
        CancellationToken cancellationToken = default) =>
        _careTaskService.RecordWateringAsync(plantId, userId, taskId, watered, amount, unit, notes, cancellationToken);

    public Task<PlantComparisonDiagnosisDto?> DiagnoseByPhotoComparisonAsync(
        Guid plantId,
        Guid userId,
        Stream currentPhoto,
        string contentType,
        CancellationToken cancellationToken = default) =>
        _diagnosisService.DiagnoseByPhotoComparisonAsync(plantId, userId, currentPhoto, contentType, cancellationToken);

    public Task<bool> ArchivePhotoAsync(
        Guid plantId,
        Guid photoId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        _photoService.ArchivePhotoAsync(plantId, photoId, userId, cancellationToken);

    public Task<bool> DeletePhotoAsync(
        Guid plantId,
        Guid photoId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        _photoService.DeletePhotoAsync(plantId, photoId, userId, cancellationToken);
}
