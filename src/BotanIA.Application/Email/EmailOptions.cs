namespace BotanIA.Application.Email;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public bool Enabled { get; set; }
    public string BaseUrl { get; set; } = "https://api.resend.com";
    public string ApiKey { get; set; } = string.Empty;
    public string FromAddress { get; set; } = string.Empty;
    public string FromName { get; set; } = "BotanIA";
    public string FrontendBaseUrl { get; set; } = "http://localhost:4200";
    public int TimeoutSeconds { get; set; } = 15;
    public int MaxAutomaticEmailsPerWindow { get; set; } = 3;
    public int AntiSpamWindowMinutes { get; set; } = 60;
    public bool RequireHttpsLinks { get; set; } = true;

    public bool IsConfigured =>
        Enabled
        && !string.IsNullOrWhiteSpace(ApiKey)
        && !string.IsNullOrWhiteSpace(FromAddress)
        && !string.IsNullOrWhiteSpace(BaseUrl);
}
