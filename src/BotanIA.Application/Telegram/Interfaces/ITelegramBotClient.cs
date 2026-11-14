using BotanIA.Application.Telegram.DTOs;

namespace BotanIA.Application.Telegram.Interfaces;

public interface ITelegramBotClient
{
    Task<TelegramSendResult> SendMessageAsync(
        long chatId,
        string htmlText,
        TelegramInlineButton? button = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TelegramUpdate>> GetUpdatesAsync(
        long? offset,
        int timeoutSeconds,
        CancellationToken cancellationToken = default);

    Task<bool> SetMyCommandsAsync(CancellationToken cancellationToken = default);

    Task<bool> DeleteWebhookAsync(CancellationToken cancellationToken = default);
}
