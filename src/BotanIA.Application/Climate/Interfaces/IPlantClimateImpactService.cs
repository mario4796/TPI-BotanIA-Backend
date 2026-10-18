namespace BotanIA.Application.Climate.Interfaces;

public interface IPlantClimateImpactService
{
    Task<IReadOnlyList<PlantClimateImpactDto>> GetByLocationIdAsync(
        Guid locationId,
        CancellationToken cancellationToken = default);
}
