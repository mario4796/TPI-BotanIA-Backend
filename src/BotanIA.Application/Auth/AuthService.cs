using System.Security.Cryptography;
using System.Text;
using BotanIA.Application.Auth.DTOs;
using BotanIA.Application.Auth.Validators;
using BotanIA.Application.Email;
using BotanIA.Application.Email.DTOs;
using BotanIA.Application.Email.Interfaces;
using BotanIA.Application.Locations;
using BotanIA.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BotanIA.Application.Auth;

public class AuthService : IAuthService
{
    private static readonly TimeSpan ResetTokenTtl = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan ResetAntiSpamWindow = TimeSpan.FromMinutes(15);
    private const int MaxResetRequestsPerWindow = 3;

    private readonly IAppUserRepository _userRepository;
    private readonly IJwtGenerator _jwtGenerator;
    private readonly ILocationRepository? _locationRepository;
    private readonly IGeographyProvider? _geographyProvider;
    private readonly IPasswordResetTokenRepository? _passwordResetTokens;
    private readonly IEmailSender? _emailSender;
    private readonly IOptions<EmailOptions>? _emailOptions;
    private readonly TimeProvider _clock;
    private readonly ILogger<AuthService>? _logger;

    public AuthService(
        IAppUserRepository userRepository,
        IJwtGenerator jwtGenerator,
        ILocationRepository? locationRepository = null,
        IGeographyProvider? geographyProvider = null,
        IPasswordResetTokenRepository? passwordResetTokens = null,
        IEmailSender? emailSender = null,
        IOptions<EmailOptions>? emailOptions = null,
        TimeProvider? clock = null,
        ILogger<AuthService>? logger = null)
    {
        _userRepository = userRepository;
        _jwtGenerator = jwtGenerator;
        _locationRepository = locationRepository;
        _geographyProvider = geographyProvider;
        _passwordResetTokens = passwordResetTokens;
        _emailSender = emailSender;
        _emailOptions = emailOptions;
        _clock = clock ?? TimeProvider.System;
        _logger = logger;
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

        var now = _clock.GetUtcNow();
        var effectiveTier = user.EffectivePlanTier(now);
        string tokenReal = _jwtGenerator.GenerateToken(user.Id, user.Email, effectiveTier, user.Role);

        return new AuthResponseDto
        {
            Token = tokenReal,
            User = MapToDto(user, now)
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

    public async Task RecoverPasswordAsync(string email, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return;
        }

        var settings = _emailOptions?.Value;
        if (_passwordResetTokens is null || _emailSender is null || settings is null || !settings.IsConfigured)
        {
            _logger?.LogWarning("Solicitud de recuperación de contraseña recibida pero el envío por email no está configurado.");
            return;
        }

        var user = await _userRepository.GetByEmailAsync(email.Trim(), cancellationToken);
        if (user is null || user.DisabledAt is not null)
        {
            return;
        }

        var now = _clock.GetUtcNow();
        var recentCount = await _passwordResetTokens.CountRecentForUserAsync(
            user.Id,
            now.Subtract(ResetAntiSpamWindow),
            cancellationToken);
        if (recentCount >= MaxResetRequestsPerWindow)
        {
            _logger?.LogInformation("Recuperación de contraseña limitada por anti-spam para usuario {UserId}.", user.Id);
            return;
        }

        var rawToken = GenerateUrlSafeToken();
        var formatted = EmailAuthFormatter.FormatPasswordResetEmail(
            user.DisplayName,
            rawToken,
            settings.FrontendBaseUrl,
            ResetTokenTtl,
            settings.RequireHttpsLinks);

        if (formatted is null)
        {
            _logger?.LogWarning("No se pudo construir la URL de recuperación de contraseña; revisar Email:FrontendBaseUrl.");
            return;
        }

        await _passwordResetTokens.InvalidateActiveForUserAsync(user.Id, now, cancellationToken);

        var tokenEntity = new PasswordResetToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = HashToken(rawToken),
            CreatedAt = now,
            ExpiresAt = now.Add(ResetTokenTtl)
        };

        await _passwordResetTokens.AddAsync(tokenEntity, cancellationToken);
        await _userRepository.SaveChangesAsync(cancellationToken);

        var (subject, html, text) = formatted.Value;
        var sendResult = await _emailSender.SendAsync(
            new EmailMessage(
                ToEmail: user.Email,
                Subject: subject,
                HtmlBody: html,
                TextBody: text,
                ToName: user.DisplayName,
                IdempotencyKey: $"pwd-reset-{tokenEntity.Id:N}"),
            cancellationToken);

        if (sendResult.Outcome != EmailSendOutcome.Sent)
        {
            _logger?.LogWarning(
                "No se pudo enviar el correo de recuperación para usuario {UserId}: {Outcome} {Error}",
                user.Id,
                sendResult.Outcome,
                sendResult.ErrorMessage);
        }
    }

    public async Task<bool> ResetPasswordAsync(ResetPasswordRequestDto request, CancellationToken cancellationToken = default)
    {
        if (_passwordResetTokens is null || string.IsNullOrWhiteSpace(request.Token))
        {
            return false;
        }

        if (!string.Equals(request.NewPassword, request.ConfirmPassword, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Las contraseñas no coinciden.");
        }

        var (isValid, errorMessage) = PasswordValidator.Validate(request.NewPassword);
        if (!isValid)
        {
            throw new InvalidOperationException(errorMessage ?? "La contraseña no cumple los requisitos mínimos.");
        }

        var now = _clock.GetUtcNow();
        var tokenHash = HashToken(request.Token.Trim());
        var token = await _passwordResetTokens.GetByTokenHashAsync(tokenHash, cancellationToken);
        if (token is null || token.UsedAt is not null || token.ExpiresAt <= now)
        {
            return false;
        }

        var user = await _userRepository.GetByIdAsync(token.UserId, cancellationToken);
        if (user is null || user.DisabledAt is not null)
        {
            return false;
        }

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        user.UpdatedAt = now;
        token.UsedAt = now;

        await _passwordResetTokens.InvalidateActiveForUserAsync(user.Id, now, cancellationToken);
        await _userRepository.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static string GenerateUrlSafeToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string HashToken(string rawToken)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexStringLower(hash);
    }

    private static AppUserDto MapToDto(AppUser user, DateTimeOffset? utcNow = null) => new()
    {
        Id = user.Id,
        Email = user.Email,
        DisplayName = user.DisplayName,
        Phone = user.Phone,
        BirthDate = user.BirthDate,
        AvatarUrl = user.AvatarUrl,
        TemperatureUnit = user.TemperatureUnit,
        PlanTier = user.EffectivePlanTier(utcNow),
        Role = user.Role,
        TimeZone = user.TimeZone
    };
}
