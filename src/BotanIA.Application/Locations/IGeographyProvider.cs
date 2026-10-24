namespace BotanIA.Application.Locations;

public interface IGeographyProvider
{
    Task<IReadOnlyList<ProvinceDto>> GetProvincesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<LocalityDto>> GetLocalitiesAsync(string provinceId, CancellationToken cancellationToken = default);
    Task<LocalityDto?> GetLocalityAsync(string provinceId, string localityId, CancellationToken cancellationToken = default);
}
