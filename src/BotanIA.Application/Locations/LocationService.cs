using BotanIA.Application.Interfaces;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Locations;

public sealed class LocationService(
    ILocationRepository locations,
    IGeographyProvider geography,
    IUnitOfWork unitOfWork) : ILocationService
{
    public async Task<IReadOnlyList<LocationDto>> GetMineAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        (await locations.ListByOwnerAsync(userId, cancellationToken)).Select(ToDto).ToArray();

    public async Task<LocationDto?> GetOwnedAsync(
        Guid locationId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var location = await locations.GetByIdAndOwnerAsync(locationId, userId, cancellationToken);
        return location is null ? null : ToDto(location);
    }

    public async Task<LocationDto> CreateAsync(
        Guid userId,
        CreateLocationRequest request,
        CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidOperationException("Ingresá un nombre para el domicilio.");
        }

        if (await locations.GetByOwnerAndNameAsync(userId, name, cancellationToken) is not null)
        {
            throw new InvalidOperationException("Ya existe un domicilio activo con ese nombre.");
        }

        var locality = await geography.GetLocalityAsync(request.ProvinceId, request.LocalityId, cancellationToken)
            ?? throw new InvalidOperationException("La localidad seleccionada no pertenece a la provincia indicada.");
        var existing = await locations.ListByOwnerAsync(userId, cancellationToken);
        var makeDefault = request.IsDefault || existing.Count == 0;
        if (makeDefault)
        {
            foreach (var current in existing.Where(x => x.IsDefault))
            {
                current.IsDefault = false;
                current.UpdatedAt = DateTimeOffset.UtcNow;
            }
        }

        var location = Build(userId, name, locality, makeDefault);
        await locations.AddAsync(location, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(location);
    }

    public async Task<bool> SetDefaultAsync(
        Guid locationId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var selected = await locations.GetByIdAndOwnerAsync(locationId, userId, cancellationToken);
        if (selected is null) return false;

        var all = await locations.ListByOwnerAsync(userId, cancellationToken);
        foreach (var location in all)
        {
            location.IsDefault = location.Id == selected.Id;
            location.UpdatedAt = DateTimeOffset.UtcNow;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    public static Location Build(Guid userId, string name, LocalityDto locality, bool isDefault) => new()
    {
        OwnerUserId = userId,
        Name = name.Trim(),
        ProvinceGeorefId = locality.ProvinceId,
        Province = locality.ProvinceName,
        LocalityGeorefId = locality.Id,
        City = locality.Name,
        Latitude = locality.Latitude,
        Longitude = locality.Longitude,
        CountryCode = "AR",
        TimeZone = "America/Argentina/Buenos_Aires",
        IsDefault = isDefault
    };

    private static LocationDto ToDto(Location location) => new(
        location.Id,
        location.Name,
        location.ProvinceGeorefId,
        location.Province,
        location.LocalityGeorefId,
        location.City,
        location.Latitude,
        location.Longitude,
        location.TimeZone,
        location.IsDefault);
}
