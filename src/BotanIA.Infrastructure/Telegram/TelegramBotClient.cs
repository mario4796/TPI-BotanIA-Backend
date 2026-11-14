using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BotanIA.Application.Telegram;
using BotanIA.Application.Telegram.DTOs;
using BotanIA.Application.Telegram.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BotanIA.Infrastructure.Telegram;

public sealed class TelegramBotClient(
    HttpClient httpClient,
    IOptions<TelegramOptions> options,
    ILogger<TelegramBotClient> logger) : ITelegramBotClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<TelegramSendResult> SendMessageAsync(
        long chatId,
        string htmlText,
        TelegramInlineButton? button = null,
        CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (!settings.IsConfigured)
        {
            return new TelegramSendResult(TelegramSendOutcome.NotConfigured, "Telegram bot no configurado.");
        }

        var payload = new Dictionary<string, object?>
        {
            ["chat_id"] = chatId,
            ["text"] = htmlText,
            ["parse_mode"] = "HTML",
            ["disable_web_page_preview"] = true
        };

        if (button is not null)
        {
            payload["reply_markup"] = new
            {
                inline_keyboard = new[]
                {
                    new[] { new { text = button.Text, url = button.Url } }
                }
            };
        }

        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                BuildMethodUrl(settings.BotToken, "sendMessage"),
                payload,
                JsonOptions,
                cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                return new TelegramSendResult(TelegramSendOutcome.Sent);
            }

            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            var apiError = TryParseErrorDescription(errorBody);

            if (response.StatusCode == HttpStatusCode.Forbidden
                || (response.StatusCode == HttpStatusCode.BadRequest
                    && apiError.Contains("chat not found", StringComparison.OrdinalIgnoreCase)))
            {
                logger.LogWarning("Telegram chat {ChatId} bloqueado o inexistente: {Error}", chatId, apiError);
                return new TelegramSendResult(TelegramSendOutcome.BlockedOrNotFound, apiError);
            }

            logger.LogWarning(
                "Error HTTP {StatusCode} enviando mensaje Telegram a {ChatId}: {Error}",
                (int)response.StatusCode,
                chatId,
                apiError);
            return new TelegramSendResult(TelegramSendOutcome.TransientError, apiError);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Error de red enviando mensaje Telegram a {ChatId}", chatId);
            return new TelegramSendResult(TelegramSendOutcome.TransientError, ex.Message);
        }
    }

    public async Task<IReadOnlyList<TelegramUpdate>> GetUpdatesAsync(
        long? offset,
        int timeoutSeconds,
        CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (!settings.IsConfigured)
        {
            return [];
        }

        var query = $"?timeout={Math.Clamp(timeoutSeconds, 0, 50)}&allowed_updates=[\"message\"]";
        if (offset.HasValue)
        {
            query += $"&offset={offset.Value}";
        }

        using var response = await httpClient.GetAsync(
            BuildMethodUrl(settings.BotToken, "getUpdates") + query,
            cancellationToken);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning(
                "Error HTTP {StatusCode} en getUpdates de Telegram: {Error}",
                (int)response.StatusCode,
                TryParseErrorDescription(body));
            return [];
        }

        var envelope = JsonSerializer.Deserialize<TelegramApiResponse<List<TelegramUpdate>>>(body, JsonOptions);
        return envelope is { Ok: true, Result: not null } ? envelope.Result : [];
    }

    public async Task<bool> SetMyCommandsAsync(CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (!settings.IsConfigured)
        {
            return false;
        }

        var payload = new
        {
            commands = new[]
            {
                new { command = "estado", description = "Resumen de tus plantas, alertas y clima" },
                new { command = "misplantas", description = "Lista de tus plantas registradas" },
                new { command = "desvincular", description = "Desconectar tu cuenta de BotanIA" },
                new { command = "ayuda", description = "Ver comandos disponibles" }
            }
        };

        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                BuildMethodUrl(settings.BotToken, "setMyCommands"),
                payload,
                JsonOptions,
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadAsStringAsync(cancellationToken);
                logger.LogWarning("setMyCommands respondió HTTP {StatusCode}: {Error}", (int)response.StatusCode, TryParseErrorDescription(err));
            }
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "No se pudieron registrar los comandos del bot en Telegram.");
            return false;
        }
    }

    public async Task<bool> DeleteWebhookAsync(CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (!settings.IsConfigured)
        {
            return false;
        }

        try
        {
            using var response = await httpClient.PostAsync(
                BuildMethodUrl(settings.BotToken, "deleteWebhook?drop_pending_updates=false"),
                content: null,
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadAsStringAsync(cancellationToken);
                logger.LogWarning("deleteWebhook respondió HTTP {StatusCode}: {Error}", (int)response.StatusCode, TryParseErrorDescription(err));
            }
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "No se pudo limpiar webhook previo antes de iniciar polling.");
            return false;
        }
    }

    private static string BuildMethodUrl(string botToken, string method) =>
        $"https://api.telegram.org/bot{botToken.Trim()}/{method}";

    private static string TryParseErrorDescription(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return "Respuesta vacía de Telegram.";
        }

        try
        {
            var err = JsonSerializer.Deserialize<TelegramApiResponse<object>>(body, JsonOptions);
            return string.IsNullOrWhiteSpace(err?.Description) ? body : err.Description;
        }
        catch (JsonException)
        {
            return body;
        }
    }

    private sealed class TelegramApiResponse<T>
    {
        [JsonPropertyName("ok")]
        public bool Ok { get; set; }

        [JsonPropertyName("result")]
        public T? Result { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }
    }
}
