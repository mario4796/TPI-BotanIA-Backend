using BotanIA.Application.Plants.DTOs;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantEvaluationContextBuilder
{
    Task<PlantEvaluationContextDto> BuildAsync(
        Plant plant,
        Species? species,
        PlantPhoto referencePhoto,
        DateTimeOffset currentPhotoDate,
        CancellationToken cancellationToken = default);
}
