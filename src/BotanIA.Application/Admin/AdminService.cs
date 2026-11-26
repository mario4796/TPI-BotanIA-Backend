using BotanIA.Application.Admin.DTOs;
using BotanIA.Application.Admin.Interfaces;
using BotanIA.Application.Users.Interfaces;

namespace BotanIA.Application.Admin;

public sealed class AdminService(IAppUserRepository userRepository) : IAdminService
{
    public async Task<AdminUsersResponseDto> GetUsersAsync(CancellationToken cancellationToken = default)
    {
        var users = await userRepository.GetAllAsync(cancellationToken);

        return new AdminUsersResponseDto(
            users.Count,
            users.Count(user => user.DisabledAt is null),
            users.Select(user => new AdminUserDto(
                user.Id,
                user.Email,
                user.DisplayName,
                user.Role,
                user.EffectivePlanTier(),
                user.CreatedAt,
                user.DisabledAt)).ToArray());
    }

    public async Task<AdminAccountStatusResult> SetUserEnabledAsync(
        Guid userId,
        Guid actingUserId,
        bool enabled,
        CancellationToken cancellationToken = default)
    {
        if (!enabled && userId == actingUserId)
        {
            return AdminAccountStatusResult.CannotDisableSelf;
        }

        return await userRepository.SetEnabledAsync(userId, enabled, cancellationToken);
    }
}
