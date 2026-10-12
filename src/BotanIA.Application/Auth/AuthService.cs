using BotanIA.Application.Auth.DTOs;
using BotanIA.Application.Users;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Auth;

public class AuthService : IAuthService
{
    private readonly IAppUserRepository _userRepository;
    private readonly IJwtGenerator _jwtGenerator; 
    public AuthService(IAppUserRepository userRepository, IJwtGenerator jwtGenerator)
    {
        _userRepository = userRepository;
        _jwtGenerator = jwtGenerator;
    }

    public async Task<AuthResponseDto?> LoginAsync(LoginRequestDto request, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByEmailAsync(request.Email, cancellationToken);

        if (user == null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            return null;
        }

        string tokenReal = _jwtGenerator.GenerateToken(user.Id, user.Email, user.PlanTier);

        return new AuthResponseDto
        {
            Token = tokenReal,
            User = new AppUserDto
            {
                Id = user.Id,
                Email = user.Email,
                DisplayName = user.DisplayName,
                PlanTier = user.PlanTier,
                TimeZone = user.TimeZone
            }
        };
    }

    public async Task<AuthResponseDto> RegisterAsync(RegisterRequestDto request, CancellationToken cancellationToken = default)
    {
        if (await _userRepository.ExistsByEmailAsync(request.Email, cancellationToken))
        {
            throw new InvalidOperationException("El correo electrónico ya está registrado.");
        }

        string passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);

        var newUser = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = request.Email,
            PasswordHash = passwordHash,
            DisplayName = request.DisplayName,
            PlanTier = "freemium",
            TimeZone = "America/Argentina/Buenos_Aires",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        await _userRepository.AddAsync(newUser, cancellationToken);
        await _userRepository.SaveChangesAsync(cancellationToken);

        string tokenReal = _jwtGenerator.GenerateToken(newUser.Id, newUser.Email, newUser.PlanTier);

        return new AuthResponseDto
        {
            Token = tokenReal,
            User = new AppUserDto
            {
                Id = newUser.Id,
                Email = newUser.Email,
                DisplayName = newUser.DisplayName,
                PlanTier = newUser.PlanTier,
                TimeZone = newUser.TimeZone
            }
        };
    }
}