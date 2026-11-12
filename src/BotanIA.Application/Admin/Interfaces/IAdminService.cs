using BotanIA.Application.Admin.DTOs;

namespace BotanIA.Application.Admin.Interfaces;

public interface IAdminService
{
    Task<AdminUsersResponseDto> GetUsersAsync(CancellationToken cancellationToken = default);

    Task<AdminAccountStatusResult> SetUserEnabledAsync(
        Guid userId,
        Guid actingUserId,
        bool enabled,
        CancellationToken cancellationToken = default);
}
