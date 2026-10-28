using BotanIA.Application.Interfaces;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Locations;

public sealed class LocationAreaService(
    ILocationAreaRepository areas,
    ILocationRepository locations,
    IUnitOfWork unitOfWork) : ILocationAreaService
{
    public async Task<IReadOnlyList<LocationAreaDto>> GetMineByLocationAsync(
        Guid locationId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (await locations.GetByIdAndOwnerAsync(locationId, userId, cancellationToken) is null)
        {
            return [];
        }

        var result = await areas.GetAllByLocationIdAndUserIdAsync(locationId, userId, cancellationToken);
        return result.OrderBy(area => area.Name).Select(ToDto).ToArray();
    }

    public async Task<LocationAreaDto> CreateAsync(
        Guid locationId,
        Guid userId,
        CreateLocationAreaRequest request,
        CancellationToken cancellationToken = default)
    {
        if (await locations.GetByIdAndOwnerAsync(locationId, userId, cancellationToken) is null)
        {
            throw new InvalidOperationException("El domicilio seleccionado no existe o no pertenece al usuario.");
        }

        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidOperationException("Ingresá un nombre para el ambiente.");
        }

        if (await areas.GetByNameAndLocationAsync(locationId, name, cancellationToken) is not null)
        {
            throw new InvalidOperationException("Ya existe un ambiente activo con ese nombre.");
        }

        var area = new LocationArea
        {
            LocationId = locationId,
            Name = name,
            AreaType = Normalize(request.AreaType),
            Exposure = Normalize(request.Exposure),
        };

        await areas.AddAsync(area, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(area);
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();

    private static LocationAreaDto ToDto(LocationArea area) =>
        new(area.Id, area.LocationId, area.Name, area.AreaType, area.Exposure);
}
