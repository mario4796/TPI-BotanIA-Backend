using BotanIA.Application.Locations;
using BotanIA.Application.Users.DTOs;
using BotanIA.Application.Users.Interfaces;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Users;

public class UserService : IUserService
{
    private readonly IAppUserRepository _userRepository;
    private readonly ILocationRepository? _locationRepository;

    public UserService(
        IAppUserRepository userRepository,
        ILocationRepository? locationRepository = null)
    {
        _userRepository = userRepository;
        _locationRepository = locationRepository;
    }

    public async Task<UserProfileDto?> GetProfileAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is null || user.DisabledAt is not null)
        {
            return null;
        }

        Location? defaultLocation = null;
        if (_locationRepository is not null)
        {
            var locations = await _locationRepository.ListByOwnerAsync(userId, cancellationToken);
            defaultLocation = locations.FirstOrDefault(x => x.IsDefault) ?? locations.FirstOrDefault();
        }

        return MapToProfileDto(user, defaultLocation);
    }

    public async Task<UserProfileDto?> UpdateProfileAsync(
        Guid userId,
        UpdateUserProfileDto request,
        CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is null || user.DisabledAt is not null)
        {
            return null;
        }

        var composedName = $"{request.FirstName?.Trim()} {request.LastName?.Trim()}".Trim();
        var displayName = !string.IsNullOrWhiteSpace(request.DisplayName)
            ? request.DisplayName.Trim()
            : composedName;

        if (string.IsNullOrWhiteSpace(displayName))
        {
            throw new InvalidOperationException("El nombre del usuario no puede estar vacío.");
        }

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var normalizedEmail = request.Email.Trim();
            if (!string.Equals(user.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase))
            {
                var existing = await _userRepository.GetByEmailAsync(normalizedEmail, cancellationToken);
                if (existing is not null && existing.Id != user.Id)
                {
                    throw new InvalidOperationException("El correo electrónico ya está registrado.");
                }

                user.Email = normalizedEmail;
            }
        }

        user.DisplayName = displayName;
        user.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        user.BirthDate = request.BirthDate;

        if (!string.IsNullOrWhiteSpace(request.TemperatureUnit))
        {
            user.TemperatureUnit = NormalizeTemperatureUnit(request.TemperatureUnit);
        }

        Location? targetLocation = null;
        if (_locationRepository is not null)
        {
            var locations = await _locationRepository.ListByOwnerAsync(userId, cancellationToken);
            targetLocation = (request.LocationId.HasValue
                ? locations.FirstOrDefault(x => x.Id == request.LocationId.Value)
                : null)
                ?? locations.FirstOrDefault(x => x.IsDefault)
                ?? locations.FirstOrDefault();

            if (targetLocation is not null && !string.IsNullOrWhiteSpace(request.LocationName))
            {
                var locationName = request.LocationName.Trim();
                if (!string.Equals(targetLocation.Name, locationName, StringComparison.Ordinal))
                {
                    if (locations.Any(x => x.Id != targetLocation.Id && string.Equals(x.Name, locationName, StringComparison.OrdinalIgnoreCase)))
                    {
                        throw new InvalidOperationException("Ya existe un domicilio activo con ese nombre.");
                    }

                    targetLocation.Name = locationName;
                    targetLocation.UpdatedAt = DateTimeOffset.UtcNow;
                }
            }
        }

        user.UpdatedAt = DateTimeOffset.UtcNow;
        await _userRepository.SaveChangesAsync(cancellationToken);

        return MapToProfileDto(user, targetLocation);
    }

    private static string NormalizeTemperatureUnit(string unit)
    {
        var lower = unit.Trim().ToLowerInvariant();
        if (lower.Contains("fahrenheit") || lower == "f")
        {
            return "fahrenheit";
        }

        return "celsius";
    }

    private static UserProfileDto MapToProfileDto(AppUser user, Location? location)
    {
        var (firstName, lastName) = SplitDisplayName(user.DisplayName);

        return new UserProfileDto
        {
            Id = user.Id,
            Email = user.Email,
            DisplayName = user.DisplayName,
            FirstName = firstName,
            LastName = lastName,
            Phone = user.Phone,
            BirthDate = user.BirthDate,
            AvatarUrl = user.AvatarUrl,
            TemperatureUnit = string.IsNullOrWhiteSpace(user.TemperatureUnit) ? "celsius" : user.TemperatureUnit,
            PlanTier = user.PlanTier,
            Role = user.Role,
            TimeZone = user.TimeZone,
            TelegramLinked = user.TelegramChatId.HasValue,
            TelegramUsername = user.TelegramUsername,
            TelegramLinkedAt = user.TelegramLinkedAt,
            LocationName = location?.Name,
            City = location?.City,
            Province = location?.Province,
            ProvinceGeorefId = location?.ProvinceGeorefId,
            LocalityGeorefId = location?.LocalityGeorefId
        };
    }

    private static (string FirstName, string LastName) SplitDisplayName(string? displayName)
    {
        var trimmed = displayName?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(trimmed))
        {
            return (string.Empty, string.Empty);
        }

        var spaceIndex = trimmed.IndexOf(' ');
        if (spaceIndex < 0)
        {
            return (trimmed, string.Empty);
        }

        return (trimmed[..spaceIndex].Trim(), trimmed[(spaceIndex + 1)..].Trim());
    }
}
