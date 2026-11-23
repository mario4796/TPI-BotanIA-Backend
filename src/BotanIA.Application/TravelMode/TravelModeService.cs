using System;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using BotanIA.Application.Locations;
using BotanIA.Application.TravelMode.DTOs;
using BotanIA.Application.TravelMode.Exceptions;
using BotanIA.Application.TravelMode.Interfaces;
using TravelModeEntity = BotanIA.Domain.Entities.TravelMode;

namespace BotanIA.Application.TravelMode;

using TravelMode = global::BotanIA.Domain.Entities.TravelMode;

public class TravelModeService : ITravelModeService
{
    private readonly ITravelModeRepository _travelModeRepository;
    private readonly ILocationRepository _locationRepository;

    public TravelModeService(
        ITravelModeRepository travelModeRepository,
        ILocationRepository locationRepository)
    {
        _travelModeRepository = travelModeRepository;
        _locationRepository = locationRepository;
    }

    public async Task<TravelModeDto> StartAsync(Guid userId, Guid locationId, int days, CancellationToken ct = default)
    {
        if (days <= 0)
        {
            throw new InvalidOperationException("La cantidad de días debe ser mayor a 0.");
        }

        var location = await _locationRepository.GetByIdAndOwnerAsync(locationId, userId, ct);
        if (location is null)
        {
            throw new InvalidOperationException("El domicilio especificado no existe o no pertenece al usuario.");
        }

        var activeExisting = await _travelModeRepository.GetActiveByLocationAsync(locationId, ct);
        if (activeExisting.Any())
        {
            throw new ActiveTravelModeAlreadyExistsException("Ya existe un modo viaje activo para este domicilio.");
        }

        var token = GenerateSecureToken();
        var startedAt = DateTimeOffset.UtcNow;
        var endsAt = startedAt.AddDays(days);

        var travelMode = new TravelModeEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            LocationId = locationId,
            Token = token,
            StartedAt = startedAt,
            EndsAt = endsAt,
            RevokedAt = null
        };

        await _travelModeRepository.CreateAsync(travelMode, ct);

        return MapToDto(travelMode);
    }

    public async Task<TravelModeDto?> GetActiveAsync(Guid userId, Guid locationId, CancellationToken ct = default)
    {
        var location = await _locationRepository.GetByIdAndOwnerAsync(locationId, userId, ct);
        if (location is null)
        {
            throw new InvalidOperationException("El domicilio especificado no existe o no pertenece al usuario.");
        }

        var activeModes = await _travelModeRepository.GetActiveByLocationAsync(locationId, ct);
        var active = activeModes.FirstOrDefault();

        return active is null ? null : MapToDto(active);
    }

    public async Task CancelAsync(Guid userId, Guid travelModeId, CancellationToken ct = default)
    {
        var travelMode = await _travelModeRepository.GetByIdAsync(travelModeId, ct);
        if (travelMode is null)
        {
            throw new KeyNotFoundException("El modo viaje especificado no existe.");
        }

        if (travelMode.UserId != userId)
        {
            throw new UnauthorizedAccessException("El modo viaje no pertenece al usuario autenticado.");
        }

        if (travelMode.RevokedAt is null)
        {
            await _travelModeRepository.RevokeAsync(travelModeId, ct);
        }
    }

    public async Task<TravelMode> ValidateTokenAsync(string token, CancellationToken ct = default)
    {
        var travelMode = await _travelModeRepository.GetByTokenAsync(token, ct);
        if (travelMode is null)
        {
            throw new KeyNotFoundException("El modo viaje especificado no existe.");
        }

        if (travelMode.RevokedAt is not null)
        {
            throw new InvalidOperationException("El acceso al modo viaje ha sido revocado.");
        }

        var now = DateTimeOffset.UtcNow;
        if (now < travelMode.StartedAt || now > travelMode.EndsAt)
        {
            throw new InvalidOperationException("El modo viaje ha vencido o todavía no está activo.");
        }

        return travelMode;
    }

    private static string GenerateSecureToken()
    {
        var randomBytes = RandomNumberGenerator.GetBytes(16);
        return $"{Guid.NewGuid():N}{Convert.ToHexString(randomBytes).ToLowerInvariant()}";
    }

    private static TravelModeDto MapToDto(TravelModeEntity entity)
    {
        var now = DateTimeOffset.UtcNow;
        var isActive = entity.RevokedAt is null && entity.EndsAt > now;
        var link = $"/travel-mode/caregiver?token={entity.Token}";

        return new TravelModeDto(
            entity.Id,
            entity.LocationId,
            entity.Token,
            link,
            entity.StartedAt,
            entity.EndsAt,
            entity.RevokedAt,
            isActive
        );
    }
}
