using BotanIA.Application.Plants.Commands;
using BotanIA.Application.Plants.DTOs;

namespace BotanIA.Application.Plants.Interfaces;

public interface ISeedlingLifecycleService
{
    Task<SeedSheetDataDto> CreateSeedAsync(CreateSeedCommand command, CancellationToken cancellationToken = default);
    Task<PlantCatalogItemDto?> ConvertSeedToPlantAsync(Guid seedId, Guid userId, CancellationToken cancellationToken = default);
    Task<bool> ConfirmSeedWateringAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<SeedlingSheetDataDto?> UploadSeedlingPhotoAsync(Guid plantId, Guid userId, Stream imageStream, string contentType, CancellationToken cancellationToken = default);
    Task<bool> SetSeedlingMilestoneAsync(Guid plantId, Guid userId, string milestone, bool completed, CancellationToken cancellationToken = default);
    Task<bool> TransplantPlantAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
}
