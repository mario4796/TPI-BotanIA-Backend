using BotanIA.Application.Plants.DTOs;

namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantTimelineService
{
    Task<PlantTimelineDto?> GetAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);

    Task<PlantTimelineObservationDto?> AddObservationAsync(
        Guid plantId,
        Guid assessmentId,
        Guid userId,
        string text,
        CancellationToken cancellationToken = default);

    Task<PlantTimelinePdfExportResult> ExportPdfAsync(
        Guid plantId,
        Guid userId,
        string? filter = null,
        CancellationToken cancellationToken = default);
}