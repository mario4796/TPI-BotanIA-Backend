using BotanIA.Application.Plants.DTOs;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantTimelineRepository
{
    Task<Plant?> GetOwnedPlantAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> HasRegistrationAssessmentAsync(
        Guid plantId,
        CancellationToken cancellationToken = default);

    Task<PlantPhoto?> GetLatestActiveProfilePhotoAsync(
        Guid plantId,
        CancellationToken cancellationToken = default);

    Task TryAddRegistrationAssessmentAsync(
        HealthAssessment assessment,
        CancellationToken cancellationToken = default);

    Task<PlantTimelineSourceData> GetSourceDataAsync(
        Plant plant,
        CancellationToken cancellationToken = default);

    Task<bool> AssessmentExistsForOwnedPlantAsync(
        Guid plantId,
        Guid assessmentId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<string?> GetUserDisplayNameAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task AddObservationAsync(
        PlantObservation observation,
        CancellationToken cancellationToken = default);
}
