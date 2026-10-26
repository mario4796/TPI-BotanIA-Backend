namespace BotanIA.Application.Climate.Interfaces;

public interface IPlantClimateImpactService
{
    Task<IReadOnlyList<PlantClimateImpactDto>> GetByLocationIdAsync(
        Guid locationId, 
        Guid userId,
        CancellationToken cancellationToken = default);
}
