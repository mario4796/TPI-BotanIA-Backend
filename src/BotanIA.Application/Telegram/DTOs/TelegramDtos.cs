using System.Text.Json.Serialization;

namespace BotanIA.Application.Telegram.DTOs;

public sealed record TelegramLinkResponseDto(
    string Code,
    string BotUsername,
    string DeepLink,
    DateTimeOffset ExpiresAt);

public sealed record TelegramTestResponseDto(
    bool Success,
    string Message);

public sealed record TelegramInlineButton(string Text, string Url);

public enum TelegramSendOutcome
{
    Sent,
    BlockedOrNotFound,
    TransientError,
    NotConfigured
}

public sealed record TelegramSendResult(
    TelegramSendOutcome Outcome,
    string? ErrorMessage = null);

public sealed class TelegramUpdate
{
    [JsonPropertyName("update_id")]
    public long UpdateId { get; set; }

    [JsonPropertyName("message")]
    public TelegramMessage? Message { get; set; }
}

public sealed class TelegramMessage
{
    [JsonPropertyName("message_id")]
    public long MessageId { get; set; }

    [JsonPropertyName("from")]
    public TelegramFromUser? From { get; set; }

    [JsonPropertyName("chat")]
    public TelegramChat Chat { get; set; } = new();

    [JsonPropertyName("text")]
    public string? Text { get; set; }
}

public sealed class TelegramChat
{
    [JsonPropertyName("id")]
    public long Id { get; set; }

    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("username")]
    public string? Username { get; set; }

    [JsonPropertyName("first_name")]
    public string? FirstName { get; set; }
}

public sealed class TelegramFromUser
{
    [JsonPropertyName("id")]
    public long Id { get; set; }

    [JsonPropertyName("username")]
    public string? Username { get; set; }

    [JsonPropertyName("first_name")]
    public string? FirstName { get; set; }
}
