namespace BotanIA.Application.Admin.DTOs;

public sealed record AdminUsersResponseDto(
    int TotalUsers,
    int EnabledUsers,
    IReadOnlyList<AdminUserDto> Users);
