using BotanIA.Application.Locations;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants.Services;

internal static class PlantSetupHelper
{
    public static async Task<Location> ValidateLocationAndAreaAsync(
        ILocationRepository locationRepository,
        ILocationAreaRepository locationAreaRepository,
        Guid locationId,
        Guid? locationAreaId,
        Guid ownerUserId,
        CancellationToken cancellationToken)
    {
        var location = await locationRepository.GetByIdAndOwnerAsync(
            locationId,
            ownerUserId,
            cancellationToken);

        if (location is null)
        {
            throw new InvalidOperationException("El domicilio seleccionado no existe o no pertenece al usuario.");
        }

        if (locationAreaId.HasValue)
        {
            var areas = await locationAreaRepository.GetAllByLocationIdAndUserIdAsync(
                location.Id,
                ownerUserId,
                cancellationToken);

            if (!areas.Any(area => area.Id == locationAreaId.Value))
            {
                throw new InvalidOperationException("El ambiente seleccionado no pertenece al domicilio.");
            }
        }

        return location;
    }

    public static string? NormalizeUnidentified(string? scientificName)
    {
        var value = scientificName?.Trim();
        if (string.IsNullOrWhiteSpace(value) ||
            value.Equals("Sin identificar", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return value;
    }

    public static int? NormalizeWateringInterval(int? intervalHours) =>
        intervalHours is >= 6 and <= 720 ? intervalHours : null;

    public static string? NormalizeWateringDemand(string? demand) =>
        demand?.Trim().ToLowerInvariant() switch
        {
            "baja" or "low" => "low",
            "media" or "medium" => "medium",
            "alta" or "high" => "high",
            "desconocida" or "unknown" => "unknown",
            _ => null
        };
}
