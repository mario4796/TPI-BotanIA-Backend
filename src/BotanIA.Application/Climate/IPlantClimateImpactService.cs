namespace BotanIA.Application.Climate;

public interface IPlantClimateImpactService
{
    Task<IReadOnlyList<PlantClimateImpactDto>> GetByLocationIdAsync(
        Guid locationId,
        CancellationToken cancellationToken = default);
}
