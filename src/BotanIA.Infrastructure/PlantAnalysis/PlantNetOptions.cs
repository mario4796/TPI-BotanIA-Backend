namespace BotanIA.Infrastructure.PlantAnalysis;

public sealed class PlantNetOptions
{
    public const string SectionName = "PlantNet";

    public string BaseUrl { get; set; } = "https://my-api.plantnet.org/";

    public string ApiKey { get; set; } = string.Empty;

    public int TimeoutSeconds { get; set; } = 30;
}
