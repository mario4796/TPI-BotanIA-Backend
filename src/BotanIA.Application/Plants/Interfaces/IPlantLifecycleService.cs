using BotanIA.Application.Plants.Commands;
using BotanIA.Application.Plants.DTOs;

namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantLifecycleService
{
    Task<PlantDetailDto> CreatePlantAsync(CreatePlantCommand command, CancellationToken cancellationToken = default);
    Task<ArchivePlantResult> ArchivePlantAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<UnarchivePlantResult> UnarchivePlantAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
}
