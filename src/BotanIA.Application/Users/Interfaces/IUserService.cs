using BotanIA.Application.Users.DTOs;

namespace BotanIA.Application.Users.Interfaces;

public interface IUserService
{
    Task<UserProfileDto?> GetProfileAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<UserProfileDto?> UpdateProfileAsync(Guid userId, UpdateUserProfileDto request, CancellationToken cancellationToken = default);
}
