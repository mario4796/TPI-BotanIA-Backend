using BotanIA.Application.Telegram.DTOs;

namespace BotanIA.Application.Telegram.Interfaces;

public interface ITelegramService
{
    Task<TelegramLinkResponseDto?> GenerateLinkAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> UnlinkAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<TelegramTestResponseDto> SendTestMessageAsync(Guid userId, CancellationToken cancellationToken = default);
    Task ProcessUpdateAsync(TelegramUpdate update, CancellationToken cancellationToken = default);
}
