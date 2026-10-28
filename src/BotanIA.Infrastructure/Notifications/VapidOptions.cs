namespace BotanIA.Infrastructure.Notifications;

public class VapidOptions
{
    public const string SectionName = "Vapid";

    public string Subject { get; set; } = "mailto:soporte@botania.com";
    public string PublicKey { get; set; } = null!;
    public string PrivateKey { get; set; } = null!;
}
