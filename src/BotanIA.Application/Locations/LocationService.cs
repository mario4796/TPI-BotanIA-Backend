using BotanIA.Application.Interfaces;
using BotanIA.Application.Plans.Interfaces;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Locations;

public sealed class LocationService(
    ILocationRepository locations,
    IGeographyProvider geography,
    IUnitOfWork unitOfWork,
    IPlanEntitlementService? planEntitlements = null) : ILocationService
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
        var name = ValidateName(request.Name);

        if (planEntitlements is not null)
        {
            await planEntitlements.EnsureCanCreateLocationAsync(userId, cancellationToken);
        }

        if (await locations.GetByOwnerAndNameAsync(userId, name, cancellationToken) is not null)
        {
            throw new InvalidOperationException("Ya existe un domicilio activo con ese nombre.");
        }

        var locality = await ResolveLocalityAsync(request.ProvinceId, request.LocalityId, cancellationToken);
        var existing = await locations.ListByOwnerAsync(userId, cancellationToken);
        var makeDefault = request.IsDefault || existing.Count == 0;
        if (makeDefault)
        {
            ClearOtherDefaults(existing, exceptId: null);
        }

        var location = Build(userId, name, locality, makeDefault);
        await locations.AddAsync(location, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(location);
    }

    public async Task<LocationDto?> UpdateAsync(
        Guid locationId,
        Guid userId,
        UpdateLocationRequest request,
        CancellationToken cancellationToken = default)
    {
        var location = await locations.GetByIdAndOwnerAsync(locationId, userId, cancellationToken);
        if (location is null)
        {
            return null;
        }

        var name = ValidateName(request.Name);
        var existingWithName = await locations.GetByOwnerAndNameAsync(userId, name, cancellationToken);
        if (existingWithName is not null && existingWithName.Id != location.Id)
        {
            throw new InvalidOperationException("Ya existe un domicilio activo con ese nombre.");
        }

        var locality = await ResolveLocalityAsync(request.ProvinceId, request.LocalityId, cancellationToken);

        if (request.IsDefault && !location.IsDefault)
        {
            var existing = await locations.ListByOwnerAsync(userId, cancellationToken);
            ClearOtherDefaults(existing, exceptId: location.Id);
            location.IsDefault = true;
        }

        location.Name = name;
        location.ProvinceGeorefId = locality.ProvinceId;
        location.Province = locality.ProvinceName;
        location.LocalityGeorefId = locality.Id;
        location.City = locality.Name;
        location.Latitude = locality.Latitude;
        location.Longitude = locality.Longitude;
        location.UpdatedAt = DateTimeOffset.UtcNow;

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

    private static string ValidateName(string name)
    {
        var trimmed = name.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            throw new InvalidOperationException("Ingresá un nombre para el domicilio.");
        }

        return trimmed;
    }

    private async Task<LocalityDto> ResolveLocalityAsync(
        string provinceId,
        string localityId,
        CancellationToken cancellationToken) =>
        await geography.GetLocalityAsync(provinceId, localityId, cancellationToken)
            ?? throw new InvalidOperationException("La localidad seleccionada no pertenece a la provincia indicada.");

    private static void ClearOtherDefaults(IReadOnlyList<Location> existing, Guid? exceptId)
    {
        foreach (var current in existing.Where(x => x.IsDefault && x.Id != exceptId))
        {
            current.IsDefault = false;
            current.UpdatedAt = DateTimeOffset.UtcNow;
        }
    }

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
