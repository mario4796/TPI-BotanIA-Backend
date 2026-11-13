using BotanIA.Application.Auth.DTOs;
using BotanIA.Application.Users;
using BotanIA.Application.Locations;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Auth;

public class AuthService : IAuthService
{
    private readonly IAppUserRepository _userRepository;
    private readonly IJwtGenerator _jwtGenerator; 
    private readonly ILocationRepository? _locationRepository;
    private readonly IGeographyProvider? _geographyProvider;

    public AuthService(
        IAppUserRepository userRepository,
        IJwtGenerator jwtGenerator,
        ILocationRepository? locationRepository = null,
        IGeographyProvider? geographyProvider = null)
    {
        _userRepository = userRepository;
        _jwtGenerator = jwtGenerator;
        _locationRepository = locationRepository;
        _geographyProvider = geographyProvider;
    }

    public async Task<AuthResponseDto?> LoginAsync(LoginRequestDto request, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByEmailAsync(request.Email, cancellationToken);

        if (user == null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            return null;
        }

        if (user.DisabledAt is not null)
        {
            throw new AccountSuspendedException();
        }

        string tokenReal = _jwtGenerator.GenerateToken(user.Id, user.Email, user.PlanTier, user.Role);

        return new AuthResponseDto
        {
            Token = tokenReal,
            User = MapToDto(user)
        };
    }

    public async Task<AuthResponseDto> RegisterAsync(RegisterRequestDto request, CancellationToken cancellationToken = default)
    {
        if (await _userRepository.ExistsByEmailAsync(request.Email, cancellationToken))
        {
            throw new InvalidOperationException("El correo electrónico ya está registrado.");
        }

        string passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);

        var locationName = request.LocationName.Trim();
        if (string.IsNullOrWhiteSpace(locationName))
        {
            throw new InvalidOperationException("Ingresá un nombre para tu domicilio.");
        }

        var locality = await (_geographyProvider
            ?? throw new InvalidOperationException("El servicio de localidades no está configurado."))
            .GetLocalityAsync(
            request.ProvinceId,
            request.LocalityId,
            cancellationToken) ?? throw new InvalidOperationException(
                "La localidad seleccionada no pertenece a la provincia indicada.");

        var newUser = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = request.Email,
            PasswordHash = passwordHash,
            DisplayName = request.DisplayName,
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            BirthDate = request.BirthDate,
            TemperatureUnit = "celsius",
            PlanTier = "freemium",
            TimeZone = "America/Argentina/Buenos_Aires",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        await _userRepository.AddAsync(newUser, cancellationToken);
        await (_locationRepository
            ?? throw new InvalidOperationException("El repositorio de domicilios no está configurado."))
            .AddAsync(
            LocationService.Build(newUser.Id, locationName, locality, isDefault: true),
            cancellationToken);
        await _userRepository.SaveChangesAsync(cancellationToken);

        string tokenReal = _jwtGenerator.GenerateToken(newUser.Id, newUser.Email, newUser.PlanTier, newUser.Role);

        return new AuthResponseDto
        {
            Token = tokenReal,
            User = MapToDto(newUser)
        };
    }

    private static AppUserDto MapToDto(AppUser user) => new()
    {
        Id = user.Id,
        Email = user.Email,
        DisplayName = user.DisplayName,
        Phone = user.Phone,
        BirthDate = user.BirthDate,
        AvatarUrl = user.AvatarUrl,
        TemperatureUnit = user.TemperatureUnit,
        PlanTier = user.PlanTier,
        Role = user.Role,
        TimeZone = user.TimeZone
    };
}
