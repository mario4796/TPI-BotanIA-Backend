using BotanIA.Application.Plants.DTOs;

namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantDiagnosisService
{
    Task<PlantComparisonDiagnosisDto?> DiagnoseByPhotoComparisonAsync(
        Guid plantId,
        Guid userId,
        Stream currentPhoto,
        string contentType,
        CancellationToken cancellationToken = default);
}
