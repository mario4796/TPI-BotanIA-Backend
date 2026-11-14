namespace BotanIA.Application.Telegram;

public sealed class TelegramOptions
{
    public const string SectionName = "Telegram";

    public bool Enabled { get; set; }
    public string BotToken { get; set; } = string.Empty;
    public string BotUsername { get; set; } = "Botania_alertas_bot";
    public string WebhookSecret { get; set; } = string.Empty;
    public bool UsePolling { get; set; }
    public string FrontendBaseUrl { get; set; } = "http://localhost:4200";
    public int PollingTimeoutSeconds { get; set; } = 25;

    public string NormalizedBotUsername => BotUsername.Trim().TrimStart('@');
    public bool IsConfigured => Enabled && !string.IsNullOrWhiteSpace(BotToken);
}
