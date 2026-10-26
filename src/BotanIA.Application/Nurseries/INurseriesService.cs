namespace BotanIA.Application.Nurseries;

public interface INurseriesService
{
    Task<NearbyNurseriesDto> GetNearbyAsync(
        Guid userId,
        Guid? locationId,
        CancellationToken cancellationToken = default);

    Task<NurseryReviewsDto> GetReviewsAsync(
        Guid nurseryId,
        CancellationToken cancellationToken = default);
}

